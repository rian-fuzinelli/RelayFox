# Plano técnico — 006 Replay Engine

**Spec:** [spec.md](spec.md) · **Constituição:** 1.1.0 · **Data:** 2026-11-22

## Resumo
O novo módulo `Replay` é **fino**. Ele não envia nada sozinho:
1. busca a origem por contrato: um evento capturado (Webhooks) ou uma execução (Requests);
2. monta um `HttpRequestSpec` aplicando as edições do usuário;
3. **despacha pelo Request Studio** através de um novo contrato `IRequestDispatcher`, que reaproveita o `RequestRunner` (templates, SSRF, timeout, redirects, mascaramento, histórico e `RequestExecuted`);
4. grava um `Replay` com a origem, as edições e a referência à execução gerada, e publica `ReplayCompleted`.

O **runner** segue o mesmo princípio:
1. pede ao Collections a lista ordenada de requests salvos da collection ou pasta;
2. executa cada um pelo mesmo dispatcher (`DispatchSavedAsync`);
3. grava um `CollectionRun` com um item por request, cada item apontando para a sua execução, e publica `CollectionRunCompleted`.

Assim, todo replay e todo item de run **é também uma execução** no histórico do Request Studio, com o detalhe completo (headers, body e resposta) já mascarado. O Replay guarda só o resumo e o vínculo.

## Constitution Check (antes do design)
| Princípio | Status | Observação |
|---|---|---|
| I. Stack | ✅ | Nada novo. |
| II. Vertical Slices | ✅ | O Replay usa só contratos: `ICapturedEventSource` (Webhooks), `IExecutionSource` e `IRequestDispatcher` (Requests), `ICollectionTraversal` (Collections). Nenhum acesso às tabelas desses módulos. |
| III. Clean Code | ✅ | |
| IV. Result Pattern | ✅ | `ReplayErrors`: SourceNotFound, MaskedValue, RunNotFound, ReplayNotFound, LimitExceeded. Erros de envio não são `Error`: viram uma execução com outcome de falha, como no Request Studio. |
| V. FluentValidation | ✅ | Validators do replay (URL absoluta, método, headers, base64) e do run. |
| VI. Testes | ✅ | Unitários da montagem do replay (headers de transporte, edições, URL). Integração com o `TargetServer` (eco de método, path, query, headers e body). |
| VII. Gate | ✅ | |

## Estrutura de pastas
```
Modules/Webhooks/Contracts/ICapturedEventSource.cs   GetAsync(inboxToken, eventId) → CapturedEventSnapshot?  (ignora expiração)
Modules/Requests/Contracts/IExecutionSource.cs       GetForReplayAsync(workspaceId, executionId) → ExecutionSnapshot?
Modules/Requests/Contracts/IRequestDispatcher.cs     DispatchAsync(workspace, spec, environment) / DispatchSavedAsync(workspace, savedRequestId, environment)
                                                       → Result<DispatchedExecution>  (id, outcome, status, duração, método, URL mascarada)
Modules/Requests/Contracts/ReplaySpec.cs             record de transporte (method, url, headers, query, body, bodyEncoding, contentType, followRedirects, timeoutMs)
Modules/Collections/Contracts/ICollectionTraversal.cs ListRequestsAsync(workspaceId, collectionId, folderId?) → Result<IReadOnlyList<RunEntry>>
Modules/Replay/
  Contracts/ReplayCompleted.cs, CollectionRunCompleted.cs
  Domain/Replay.cs, CollectionRun.cs, CollectionRunItem.cs, ReplayErrors.cs
         ReplayBuilder.cs        origem + edições → ReplaySpec (puro, testável)
  Persistence/ReplayConfiguration.cs
  Features/
    Replays/      CreateFromEvent, CreateFromExecution, List (cursor), Get
    Runs/         StartRun, ListRuns (por collection), GetRun
  ReplayModule.cs
```

## Design do replay
- **De evento:**
  - **URL:** `targetUrl` + o subpath capturado (quando `preservePath = true`, o padrão) + a query string capturada. Se `url` for sobrescrita, ela é usada como está.
  - **Headers:** os do evento, menos os de transporte (FR-004), depois as edições (`set` substitui, `remove` apaga).
  - **Body:** os bytes capturados. Um body que é UTF-8 válido vai como texto (aceita placeholders); senão vai como base64, sem placeholders. O body do evento original **não** é tratado como template: um `{{x}}` no payload capturado não é substituído, a menos que o usuário edite o body.
- **De execução:**
  - **Base:** o `Template` da execução (se houver), senão o `Request` gravado.
  - **Valor mascarado:** se, depois das edições, algum header da base sem template ainda tiver o valor `***`, o replay devolve 400 `replay.masked_value`, com a lista de headers.
  - **Environment:** é o informado no replay ou, por padrão, o da execução original.
- **Templates:** como o envio usa o `RequestRunner`, todo valor de texto (URL, headers, query, body de texto) é um template. Isso inclui os headers e a URL de um evento: um header capturado como `{{x}}` seria resolvido. Para evitar isso, o `ReplayBuilder` **escapa** (`\{{`) os valores vindos de um evento que não foram editados. Os valores editados pelo usuário continuam como template (FR-006).
- **Placeholder sem valor:** o dispatcher devolve `environments.unresolved_variables` (400), e nada é gravado.

## Design do runner
- O `ICollectionTraversal` devolve `RunEntry(SavedRequestId, Name)` na ordem da árvore: em profundidade, com pastas e requests intercalados por `Position`. Sem `folderId`, percorre a collection inteira; com `folderId`, percorre só a subárvore.
- Mais de 100 entradas → 400 `replay.limit_exceeded`.
- O run é criado com estado `running` e os itens são executados **em sequência na própria requisição** HTTP, com o `RequestAborted`.
  - Cada resultado é gravado à medida que sai.
  - Falha = outcome de erro ou status ≥ 400.
  - Placeholder sem valor = item `failed`, com a mensagem.
  - Request removido da collection = item `skipped`.
- Ao final, o estado vira `completed`, ou `stopped` quando `stopOnFailure` interrompe. Os itens restantes são criados como `skipped`.
- Se o cliente desconectar no meio, o run fica `stopped` e os itens restantes ficam `skipped`, gravados com `CancellationToken.None`.
- A resposta é 201 com o run completo.

## Erros
| Error | Código | HTTP |
|---|---|---|
| SourceNotFound | `replay.source_not_found` | 404 |
| ReplayNotFound / RunNotFound | `replay.not_found` / `replay.run_not_found` | 404 |
| MaskedValue | `replay.masked_value` (metadata `headers`) | 400 |
| LimitExceeded | `replay.limit_exceeded` | 400 |

Os erros dos outros módulos (`collections.not_found`, `environments.not_found`, `environments.unresolved_variables`, bloqueio de SSRF como outcome) são repassados como vêm.

## Testes (mapeados aos FRs)
- **Unitários (`ReplayBuilder`):**
  - remoção dos headers de transporte;
  - edições `set` e `remove`;
  - URL com `preservePath` e query;
  - body binário vai como base64;
  - escape de `{{` em valores capturados;
  - valor mascarado detectado.
- **Integração:**
  - replay de evento para o `TargetServer` `/echo`: método, path, query, headers e body byte a byte (SC-001);
  - edição de header e body; evento original intacto;
  - inbox expirada ainda permite o replay; token errado → 404; destino bloqueado → replay com outcome de falha;
  - replay de execução com template e outro environment;
  - execução sem template com `Authorization` mascarado → 400, e aceita quando o header é informado;
  - segredo não aparece no replay nem no run (SC-002);
  - run em ordem de árvore; `stopOnFailure`; item com placeholder ausente; collection vazia; pasta; limite de 100;
  - eventos `ReplayCompleted` e `CollectionRunCompleted` publicados;
  - isolamento entre workspaces;
  - SC-003: 20 requests em até 5 s contra o `TargetServer`.

## SignalR
Não se aplica nesta feature. A Timeline vai transmitir a partir de `ReplayCompleted` e `CollectionRunCompleted`.

## Constitution Check (depois do design)
Sem violações. A única mudança fora do módulo é a extração de um `IRequestDispatcher` no Requests, que embrulha o `RequestRunner` existente, mais três contratos de leitura.

## Próximo passo
`/spec-pattern-tasks`
