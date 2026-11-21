# Tasks — 002 Request Studio

**Fontes:** [spec.md](spec.md) · [plan.md](plan.md) · [data-model.md](data-model.md) · [contracts/](contracts/)

**Formato:** `- [ ] Txxx [P?] [USx?] descrição — caminho`. US1 = executar, US2 = histórico, US3 = requisições salvas.

**Pronto (vale para toda tarefa):** o critério da tarefa é atendido **e** `dotnet build RelayFox.API.slnx` e `dotnet test --solution RelayFox.API.slnx` estão verdes.

As fases seguem a estrutura obrigatória da skill, adaptada a esta feature (fase da skill → equivalente aqui).

## Fase 1 — Setup (configuração)
- [x] T001 Adicionar a seção `Requests:Outbound` aos appsettings (padrões do plano; allowlist vazia) — `appsettings.json`.
- [x] T002 Criar `OutboundHttpOptions` (DataAnnotations + validação `Default ≤ Max`, CIDRs da allowlist parseáveis) com ValidateOnStart, e testes unitários das regras — `Modules/Requests/Outbound/OutboundHttpOptions.cs`, `tests/RelayFox.UnitTests/Requests/OutboundHttpOptionsTests.cs`.

## Fase 2 — Shared (refatorações para reuso entre módulos)
- [x] T003 Mover `BodyFormat`/`BodyFormatDetector` para `Shared/Http` (namespace `RelayFox.Api.Shared.Http`), atualizar o Webhooks e mover os testes. *Pronto:* os testes existentes passam sem mudar asserções — `Shared/Http/BodyFormat.cs`, `tests/RelayFox.UnitTests/Shared/BodyFormatDetectorTests.cs`.
- [x] T004 Mover o renderer de body (JSON indentado, texto, binário → null) do GetEvent para `Shared/Http/BodyRenderer.cs` — `Shared/Http/BodyRenderer.cs`, `Modules/Webhooks/Features/GetEvent/GetEvent.cs`.
- [x] T005 Generalizar `EventCursor` como `KeysetCursor(DateTimeOffset, Guid)` em `Shared/Pagination`; o Webhooks passa a usá-lo; mover os testes — `Shared/Pagination/KeysetCursor.cs`, `tests/RelayFox.UnitTests/Shared/KeysetCursorTests.cs`.
- [x] T006 Extrair `SecureToken` (gera e valida 43 caracteres Base64Url); `InboxToken` passa a delegar; testes do `SecureToken` — `Shared/Security/SecureToken.cs`, `tests/RelayFox.UnitTests/Shared/SecureTokenTests.cs`.

## Fase 3 — Domínio
- [x] T007 [P] Criar `Workspace`, `WorkspaceToken` e `WorkspaceErrors` e os testes unitários — `Modules/Workspaces/Domain/`, `tests/RelayFox.UnitTests/Workspaces/WorkspaceTests.cs`.
- [x] T008 [P] [US1] Criar `HttpRequestSpec` (value object; `BuildUri()` mescla a query da URL com `Query`, preservando chaves repetidas) e os testes — `Modules/Requests/Domain/HttpRequestSpec.cs`, `tests/RelayFox.UnitTests/Requests/HttpRequestSpecTests.cs`.
- [x] T009 [P] [US1] Criar `ExecutionOutcome` (com conversão para snake_case), `ResponseSnapshot`, `RedirectHop` e `RequestErrors` — `Modules/Requests/Domain/`.
- [x] T010 [US2] Criar `SensitiveHeaderMasker` (case-insensitive, lista configurável, valor `***`) e os testes — `Modules/Requests/Domain/SensitiveHeaderMasker.cs`, `tests/RelayFox.UnitTests/Requests/SensitiveHeaderMaskerTests.cs`.
- [x] T011 [US1] Criar `RequestExecution` (factories `Succeeded(...)` e `Failed(outcome, message, ...)`, com o request mascarado) e os testes — `Modules/Requests/Domain/RequestExecution.cs`, `tests/RelayFox.UnitTests/Requests/RequestExecutionTests.cs`.
- [x] T012 [US3] Criar `SavedRequest` (`Create`, `Update`, nome de 1 a 200 caracteres, `UpdatedAt` via TimeProvider) e os testes — `Modules/Requests/Domain/SavedRequest.cs`, `tests/RelayFox.UnitTests/Requests/SavedRequestTests.cs`.

## Fase 4 — EF Core e Migrations
- [x] T013 Criar `WorkspaceConfiguration` (schema `workspaces`, token único) — `Modules/Workspaces/Persistence/WorkspaceConfiguration.cs`.
- [x] T014 [US1] Criar `RequestExecutionConfiguration` (schema `requests`; `HttpRequestSpec` e `ResponseSnapshot` como complex types com prefixo; jsonb e bytea; outcome como string; índice `(WorkspaceId, StartedAt desc, Id desc)`) — `Modules/Requests/Persistence/RequestExecutionConfiguration.cs`.
- [x] T015 [US3] Criar `SavedRequestConfiguration` (índice `(WorkspaceId, Name)`) — `Modules/Requests/Persistence/SavedRequestConfiguration.cs`.
- [x] T016 Extrair os converters/comparers JSON compartilhados (multi-value dictionary) para `Shared/Persistence/JsonColumn.cs`; o Webhooks passa a usá-los — `Shared/Persistence/JsonColumn.cs`, `Modules/Webhooks/Persistence/CapturedEventConfiguration.cs`.
- [x] T017 Gerar a migration `AddWorkspacesAndRequests`. *Pronto:* o snapshot não altera as tabelas de `webhooks` — `Shared/Persistence/Migrations/`.
- [x] T018 Teste de integração de persistência: round-trip de Workspace, SavedRequest e RequestExecution (body binário, headers multi-valor, response nula em caso de falha, redirects) — `tests/RelayFox.IntegrationTests/Requests/PersistenceTests.cs`.

## Fase 5 — Criação de workspace (equivale ao "endpoint de criação")
- [x] T019 Criar as slices CreateWorkspace e GetWorkspace (com savedRequestCount e executionCount), `WorkspacesModule` e o registro no `Program` — `Modules/Workspaces/Features/`, `Modules/Workspaces/WorkspacesModule.cs`, `Program.cs`.
- [x] T020 Criar o contrato `IWorkspaceAccess` + `WorkspaceRef` e a implementação `WorkspaceAccess` (token malformado → NotFound sem consultar o banco) — `Modules/Workspaces/Contracts/`, `Modules/Workspaces/WorkspaceAccess.cs`.
- [x] T021 Testes de integração: 201 + Location, GET 200, 404 para inexistente e malformado — `tests/RelayFox.IntegrationTests/Workspaces/WorkspaceTests.cs`.

## Fase 6 — Execução de requisições (equivale à "captura"; núcleo da feature)
- [x] T022 [P] [US1] Criar `DestinationPolicy` (ranges bloqueados de IPv4 e IPv6, IPv4 mapeado, NAT64, allowlist CIDR/host com precedência) com theory de cerca de 30 casos — `Modules/Requests/Outbound/DestinationPolicy.cs`, `tests/RelayFox.UnitTests/Requests/DestinationPolicyTests.cs`.
- [x] T023 [US1] Criar o `GuardedConnectCallback` (DNS → valida todos os IPs → `Socket.ConnectAsync` no IP validado) e registrar o `HttpClient` nomeado `RelayFox.Outbound` (AllowAutoRedirect=false, AutomaticDecompression=All, UseCookies=false) — `Modules/Requests/Outbound/GuardedConnectCallback.cs`, `Modules/Requests/RequestsModule.cs`.
- [x] T024 [US1] Criar o `TargetServer` de teste (Kestrel em 127.0.0.1:0 com /echo, /status/{code}, /delay/{ms}, /redirect, /bytes/{n}, /gzip) e incluir `127.0.0.1/32` na allowlist da factory, com `MaxResponseBodyBytes` de 64 KB — `tests/RelayFox.IntegrationTests/Infrastructure/TargetServer.cs`, `RelayFoxApiFactory.cs`.
- [x] T025 [US1] Criar o `OutboundRequestExecutor`: monta a mensagem (headers de request vs. de content, body text/base64), timeout com linked CTS + TimeProvider, leitura limitada com `truncated`, cadeia manual de redirects (303 → GET), mapeamento de exceptions → `ExecutionOutcome`, duração via TimeProvider — `Modules/Requests/Outbound/OutboundRequestExecutor.cs`.
- [x] T026 [US1] Criar a slice ExecuteRequest (`ExecuteRequestValidator`: URL absoluta http/https, método, nomes de header, base64, limite de body e timeoutMs; handler: IWorkspaceAccess → executor → `RequestExecution` → gravação → `RequestExecuted` best-effort → 201 `ExecutionDetail`) e a slice de mapeamento `ExecutionDetailMapper` — `Modules/Requests/Features/ExecuteRequest/`, `Modules/Requests/Contracts/RequestExecuted.cs`.
- [x] T027 [P] [US1] Testes unitários do `ExecuteRequestValidator` (relativa, `ftp:`, `file:`, sem host, método inválido, base64 inválido, timeout fora da faixa) — `tests/RelayFox.UnitTests/Requests/ExecuteRequestValidatorTests.cs`.
- [x] T028 [US1] Testes de integração do caminho feliz: theory com os 7 métodos; eco fiel de headers multi-valor, query mesclada e body texto/binário; 404/500 do destino → `success` com o status gravado; gzip descomprimido com `contentEncoding`; HEAD/204 → body vazio — `tests/RelayFox.IntegrationTests/Requests/ExecuteRequestTests.cs`.
- [x] T029 [US1] Testes de integração de falhas: `/delay/2000` com `timeoutMs=300` → `timeout`; `*.invalid` → `dns`; porta fechada no loopback permitido → `connection_refused`; resposta acima de 64 KB → `truncated`; redirect seguido com cadeia gravada; `followRedirects=false`; 6 redirects → `too_many_redirects` — `tests/RelayFox.IntegrationTests/Requests/ExecuteRequestFailureTests.cs`.
- [x] T030 [US1] Testes de integração de SSRF (SC-002): `TcpListener` em `[::1]` → `blocked_destination` e `Pending()==false`; `http://10.0.0.1`, `http://[::ffff:10.0.0.1]`, `http://169.254.169.254`, `http://localhost:{porta}` e `http://2130706433` bloqueados; redirect de `/redirect?to=http://169.254.169.254/` bloqueado e gravado — `tests/RelayFox.IntegrationTests/Requests/DestinationBlockingTests.cs`.
- [x] T031 [US1] Testes de `RequestExecuted` publicado (sucesso e bloqueio) e de execução em workspace inexistente → 404 — `tests/RelayFox.IntegrationTests/Requests/RequestExecutedTests.cs`.

## Fase 7 — Histórico (equivale à "consulta de eventos")
- [x] T032 [US2] Criar a slice ListExecutions (KeysetCursor, limit de 1 a 200, mais recente primeiro) — `Modules/Requests/Features/ListExecutions/`.
- [x] T033 [US2] Criar a slice GetExecution (`ExecutionDetail` com bodyFormat de request e de response via Shared/Http; 404 para outro workspace) — `Modules/Requests/Features/GetExecution/`.
- [x] T034 [US2] Testes de integração do histórico: ordem, paginação de 60 itens com limit 25, cursor inválido → 400, detalhe igual ao retorno do POST, `Authorization` mascarado no histórico, isolamento entre workspaces — `tests/RelayFox.IntegrationTests/Requests/ExecutionHistoryTests.cs`.

## Fase 8 — Requisições salvas (substitui a fase de SignalR: a spec 002 não tem tempo real, ver contracts/events.md)
- [x] T035 [US3] Criar as slices CreateSavedRequest e UpdateSavedRequest (`SavedRequestValidator` compõe o `ExecuteRequestValidator` + nome) — `Modules/Requests/Features/CreateSavedRequest/`, `UpdateSavedRequest/`.
- [x] T036 [US3] Criar as slices ListSavedRequests (ordem por nome), GetSavedRequest e DeleteSavedRequest (204) — `Modules/Requests/Features/`.
- [x] T037 [US3] Criar a slice ExecuteSavedRequest (reaproveita o handler de execução com `savedRequestId`) — `Modules/Requests/Features/ExecuteSavedRequest/`.
- [x] T038 [US3] Testes de integração: CRUD completo; edição não altera execuções antigas; requisição salva mantém `Authorization` original enquanto o histórico mascara; execução de salva grava `savedRequestId`; salva de outro workspace → 404; salva excluída → 404 no execute — `tests/RelayFox.IntegrationTests/Requests/SavedRequestTests.cs`.

## Fase 9 — Testes finais e polish
- [x] T039 Teste ponta a ponta: criar workspace → salvar requisição → executar → listar histórico → abrir detalhe → excluir a salva → o histórico permanece — `tests/RelayFox.IntegrationTests/Requests/RequestStudioEndToEndTests.cs`.
- [x] T040 Teste de overhead (SC-001): 20 execuções contra `/echo`, p95 de (duração − tempo medido no TargetServer) < 50 ms — `tests/RelayFox.IntegrationTests/Requests/OverheadTests.cs`.
- [x] T041 [P] Logs estruturados no executor (outcome, status, duração, host; sem headers nem body) e exemplos no `RelayFox.API.http` — `Modules/Requests/Outbound/OutboundRequestExecutor.cs`, `RelayFox.API.http`.
- [x] T042 Validar o quickstart manualmente (execução pública e bloqueio do metadata), marcar a spec como Implementada e conferir que todos os FRs têm teste — `quickstart.md`, `spec.md`.

## Totais
| Fase | Tarefas | `[P]` |
|---|---|---|
| 1 Setup | 2 | 0 |
| 2 Shared | 4 | 0 |
| 3 Domínio | 6 | 3 |
| 4 EF Core | 6 | 0 |
| 5 Workspace | 3 | 0 |
| 6 Execução | 10 | 2 |
| 7 Histórico | 3 | 0 |
| 8 Salvas | 4 | 0 |
| 9 Polish | 4 | 1 |
| **Total** | **42** | **6** |

## Paralelismo
- Fase 2: T003–T006 tocam arquivos distintos, mas todas mexem no módulo Webhooks e exigem o gate verde, por isso são sequenciais.
- Fase 3: T007, T008 e T009 são independentes. T010 → T011 (o masker é usado na execução); T012 é independente de T010 e T011.
- Fase 6: T022 (policy pura) e T027 (validator) correm em paralelo com T023–T026. T028–T031 dependem de T026.
- As fases 7 e 8 dependem da 6 e tocam slices distintas, mas compartilham o `RequestsModule.cs`; ficam sequenciais.
