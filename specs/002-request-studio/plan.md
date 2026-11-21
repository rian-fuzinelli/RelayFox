# Plano técnico — 002 Request Studio

**Spec:** [spec.md](spec.md) · **Constituição:** 1.1.0 · **Data:** 2026-11-21

## Resumo
Um novo módulo `Workspaces` cria e valida workspaces e expõe o contrato `IWorkspaceAccess`. O módulo `Requests` traz as slices de execução, histórico e requisições salvas. A execução usa um `HttpClient` nomeado (`RelayFox.Outbound`) sobre um `SocketsHttpHandler`. O `ConnectCallback` desse handler resolve o DNS, valida **todos** os IPs contra o `DestinationPolicy` e conecta ao IP validado. Redirects são seguidos manualmente, e cada salto é revalidado. Toda execução vira um `RequestExecution` no PostgreSQL (bodies em `bytea`, headers e redirects em `jsonb`) e publica `RequestExecuted`.

## Contexto técnico
Mesma stack da spec 001. Não entra nenhum pacote novo: `IHttpClientFactory` e `SocketsHttpHandler` fazem parte do runtime.

## Constitution Check (antes do design)
| Princípio | Status | Observação |
|---|---|---|
| I. Stack | ✅ | Nenhuma tecnologia nova. |
| II. Vertical Slices | ⚠️→✅ | O Workspace é transversal: a emenda **1.1.0** adiciona o módulo `Workspaces`, acessado por contrato. O `BodyFormatDetector` e o cursor, hoje em `Webhooks`, seriam importados por `Requests`, o que é proibido. Por isso eles **migram para `Shared/`** (refatoração sem mudar comportamento). |
| III. Clean Code | ✅ | |
| IV. Result Pattern | ✅ | Falhas de transporte **não** são exceptions de fluxo: o executor converte `HttpRequestException`/`SocketException`/timeout em `ExecutionOutcome` na borda. Erros de domínio (workspace e requisição salva inexistentes) usam `Result`. |
| V. FluentValidation | ✅ | `ExecuteRequestValidator` (URL, método, headers, body/encoding, timeout) e `SavedRequestValidator`. |
| VI. Testes | ✅ | Servidor-alvo Kestrel real no próprio teste, mais `TcpListener` para provar que não houve conexão (SC-002). |
| VII. Gate | ✅ | |

## Estrutura de pastas
```
Shared/
  Http/BodyFormat.cs               ← movido de Modules/Webhooks/Domain (namespace Shared.Http)
  Pagination/KeysetCursor.cs       ← EventCursor generalizado (Webhooks passa a usar este)
  Security/SecureToken.cs          ← gerador/validador de 43 caracteres Base64Url (InboxToken e WorkspaceToken delegam)
Modules/Workspaces/
  Contracts/IWorkspaceAccess.cs    Task<Result<WorkspaceRef>> ResolveAsync(token, ct); WorkspaceRef(Guid Id, string Token)
  Domain/Workspace.cs, WorkspaceToken.cs, WorkspaceErrors.cs
  Persistence/WorkspaceConfiguration.cs
  Features/CreateWorkspace/, GetWorkspace/
  WorkspaceAccess.cs               implementação interna do contrato
  WorkspacesModule.cs
Modules/Requests/
  Contracts/RequestExecuted.cs
  Domain/
    HttpRequestSpec.cs             método, URL, headers, query, body, content-type, follow redirects, timeout (value object)
    SavedRequest.cs, RequestExecution.cs, ExecutionOutcome.cs, ResponseSnapshot.cs, RedirectHop.cs
    SensitiveHeaderMasker.cs, RequestErrors.cs
  Outbound/
    DestinationPolicy.cs           regras de IP bloqueado + allowlist (puro, testável)
    GuardedConnectCallback.cs      DNS → valida → conecta ao IP validado; lança BlockedDestinationException (privada da borda)
    OutboundRequestExecutor.cs     monta HttpRequestMessage, segue redirects, aplica timeout e limite, mapeia falhas → outcome
    OutboundHttpOptions.cs
  Persistence/SavedRequestConfiguration.cs, RequestExecutionConfiguration.cs
  Features/
    ExecuteRequest/                POST /api/workspaces/{token}/executions
    ListExecutions/, GetExecution/
    CreateSavedRequest/, ListSavedRequests/, GetSavedRequest/, UpdateSavedRequest/, DeleteSavedRequest/
    ExecuteSavedRequest/           POST .../requests/{id}/execute
  RequestsModule.cs
tests/
  RelayFox.UnitTests/Requests/     DestinationPolicy, SensitiveHeaderMasker, validators, HttpRequestSpec
  RelayFox.IntegrationTests/
    Infrastructure/TargetServer.cs Kestrel em 127.0.0.1:0 (/echo, /status/{code}, /delay/{ms}, /redirect, /bytes/{n}, /gzip)
    Requests/*Tests.cs
```

## Design: execução segura
1. **Validação** (FluentValidation): URL absoluta `http`/`https` com host; método na lista; nomes de header válidos; `bodyEncoding` igual a `text` ou `base64` (base64 válido); body de até 1 MB; `timeoutMs` entre 1 e `MaxTimeout`.
2. **Normalização do host.** O `Uri` já normaliza `http://2130706433` para `127.0.0.1` e octal/hex. IPs literais vão direto para a policy.
3. **`DestinationPolicy.IsAllowed(IPAddress)`.** Converte IPv4 mapeado em IPv6 para IPv4 e bloqueia:
   - loopback, `0.0.0.0/8`, `10/8`, `172.16/12`, `192.168/16`, `100.64/10` (CGNAT), `169.254/16` (inclui o metadata `169.254.169.254`), `224/4`, `240/4` e broadcast;
   - IPv6: `::/128`, `::1`, `fc00::/7`, `fe80::/10`, `ff00::/8`, `64:ff9b::/96` (quando embute um IPv4 bloqueado) e `2001:db8::/32`.
   A allowlist (`Requests:Outbound:AllowedNetworks`, em CIDR, e `AllowedHosts`) tem precedência.
4. **`ConnectCallback`.** `Dns.GetHostAddressesAsync(host)`. Se **qualquer** IP for bloqueado, a conexão é bloqueada, mesmo que o host também tenha IPs públicos. Senão, conecta via `Socket.ConnectAsync(firstAllowedIp, port)`. Assim, o IP validado é o próprio IP da conexão, o que evita DNS rebinding.
5. **Redirects.** `AllowAutoRedirect = false`. O executor segue 301/302/303/307/308 até `MaxRedirects`; 303 (e 301/302 em POST) viram GET sem body. Cada salto passa de novo pelo callback e é gravado em `redirects[]`. Acima do limite → `too_many_redirects`.
6. **Timeout.** `CancellationTokenSource.CreateLinkedTokenSource(requestAborted)` com `CancelAfter(timeout, timeProvider)`. Se o cancelamento veio do timeout → outcome `timeout`. Se veio do cliente → propaga `OperationCanceledException`, e nada é gravado (conforme a spec).
7. **Leitura da resposta.** `HttpCompletionOption.ResponseHeadersRead`; leitura limitada a `MaxResponseBodyBytes`, com `truncated` quando passa. `AutomaticDecompression = All`; o `Content-Encoding` original é guardado em `responseContentEncoding`.
8. **Mapeamento de falhas** (`ExecutionOutcome`): `success`, `timeout`, `dns` (`SocketError.HostNotFound`/`NoData`), `connection_refused`, `tls` (`AuthenticationException`), `blocked_destination`, `too_many_redirects`, `network` (o resto).
9. **Duração.** `TimeProvider.GetTimestamp()` e `GetElapsedTime`.
10. **Gravação.** Request snapshot com `SensitiveHeaderMasker` (o valor vira `***`) e response snapshot; publica `RequestExecuted`. A resposta HTTP é `201` com o detalhe da execução, **qualquer que seja o outcome**: o recurso "execução" foi criado. 400 apenas para validação, 404 para workspace ou requisição salva inexistente.

## Erros (Result → HTTP)
| Error | Código | HTTP |
|---|---|---|
| `WorkspaceErrors.NotFound` | `workspaces.not_found` | 404 |
| `RequestErrors.SavedRequestNotFound` | `requests.saved_request_not_found` | 404 |
| `RequestErrors.ExecutionNotFound` | `requests.execution_not_found` | 404 |
| Validation | `validation` | 400 |

## Configuração
```json
"Requests": {
  "Outbound": {
    "DefaultTimeoutMs": 30000, "MaxTimeoutMs": 120000, "MaxRedirects": 5,
    "MaxRequestBodyBytes": 1048576, "MaxResponseBodyBytes": 5242880,
    "AllowedNetworks": [], "AllowedHosts": [],
    "SensitiveHeaders": ["Authorization", "Cookie", "Proxy-Authorization", "X-Api-Key"]
  }
}
```

## SignalR
Não é necessário nesta feature. A execução é síncrona (request/response) e a spec não pede tempo real. `RequestExecuted` deixa o caminho aberto para a Timeline transmitir depois.

## Testes (mapeados aos FRs)
- **Unitários:**
  - `DestinationPolicy`: theory com cerca de 30 IPs (bloqueados e permitidos, IPv4 mapeado, NAT64, allowlist CIDR);
  - `SensitiveHeaderMasker`;
  - validators (URL relativa, `ftp:`, `file:`, base64 inválido, timeout fora da faixa);
  - `HttpRequestSpec` (montagem da query).
- **Integração:**
  - `TargetServer` no loopback, com a factory de teste colocando `127.0.0.1/32` na allowlist;
  - execução por método (FR-003) e eco fiel de headers, query e body (base64 binário);
  - status 2xx/4xx/5xx viram `success` (o status HTTP não é falha de transporte);
  - redirect seguido com cadeia gravada, `followRedirects=false` e `too_many_redirects`;
  - redirect para `169.254.169.254` e para `[::1]` → `blocked_destination`;
  - **SC-002:** `TcpListener` em `[::1]:porta` e execução contra ele → bloqueado, com `listener.Pending() == false`;
  - URLs `http://10.0.0.1`, `http://[::ffff:10.0.0.1]` e `http://localhost:porta` → bloqueadas (`localhost` resolve também para `::1`, que não está na allowlist);
  - timeout com `/delay/2000` e `timeoutMs=300` → `timeout`;
  - host `.invalid` → `dns`; porta fechada no loopback permitido → `connection_refused`;
  - body acima do limite (factory com limite de 64 KB) → `truncated`;
  - gzip descomprimido;
  - headers sensíveis mascarados no histórico;
  - histórico paginado e ordenado; detalhe com `bodyFormat`;
  - CRUD de requisições salvas e isolamento entre workspaces (404);
  - executar uma requisição salva grava `savedRequestId`;
  - `RequestExecuted` publicado.

## Constitution Check (depois do design)
Sem violações, depois da emenda 1.1.0 e da movimentação de `BodyFormat`, cursor e token para `Shared/`. Exceção consciente: o `GuardedConnectCallback` lança uma exception interna para abortar a conexão, porque essa é a única forma que o `SocketsHttpHandler` oferece. Ela é capturada no próprio executor e convertida em `ExecutionOutcome.BlockedDestination`, sem vazar como fluxo de controle para fora da borda.

## Próximo passo
`/spec-pattern-tasks`
