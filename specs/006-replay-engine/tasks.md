# Tasks — 006 Replay Engine

Formato: `- [ ] Tnnn [P?] [USx] descrição — arquivo(s)`. Cada tarefa termina com `dotnet build` + `dotnet test` verdes.

## Fase 1 — Setup
- [x] T001 Criar a estrutura `Modules/Replay/` (Contracts, Domain, Persistence, Features) e `ReplayModule.cs` com `AddReplayModule`/`MapReplayModule` vazios, registrados em `Program.cs`.

## Fase 2 — Shared e contratos dos outros módulos
- [x] T002 [P] [US1] `ICapturedEventSource` + `CapturedEventSnapshot` (busca por token e id, ignora expiração) — `Modules/Webhooks/Contracts/` + implementação + testes de integração (token errado → null, inbox expirada → snapshot).
- [x] T003 [US1] `ReplaySpec`, `DispatchedExecution` e `IRequestDispatcher` (`DispatchAsync`, `DispatchSavedAsync`) embrulhando o `RequestRunner` e o fluxo de execução de request salvo — `Modules/Requests/Contracts/` + `Modules/Requests/RequestDispatcher.cs` + testes de integração (execução gravada, `RequestExecuted` publicado, placeholder ausente → erro).
- [x] T004 [US2] `IExecutionSource` + `ExecutionSnapshot` (request gravado e template, se houver) — `Modules/Requests/Contracts/` + implementação + teste de integração (isolamento por workspace).
- [x] T005 [P] [US3] `ICollectionTraversal.ListRequestsAsync` com `RunEntry` na ordem da árvore (em profundidade, por posição; subárvore com `folderId`) — `Modules/Collections/Contracts/` + implementação + testes de integração.

## Fase 3 — Domínio
- [x] T006 [US1] `ReplayErrors` e `ReplayBuilder` para evento: headers de transporte removidos, `preservePath`, query, edições `set`/`remove`, body binário em base64, escape de `{{` nos valores capturados — `Modules/Replay/Domain/` + testes unitários.
- [x] T007 [US2] `ReplayBuilder` para execução: template ou request, environment padrão da original, detecção de `***` restante → `replay.masked_value` — testes unitários.
- [x] T008 [US1] Entidade `Replay` (origem, edições sem valores de header, resumo da execução) — `Domain/Replay.cs` + testes unitários.
- [x] T009 [US3] `CollectionRun` e `CollectionRunItem` (estado, totais, `Record`, `SkipRemaining`, `Complete`/`Stop`) — `Domain/CollectionRun.cs` + testes unitários.

## Fase 4 — EF Core e Migrations
- [x] T010 Configurações `replay.replays`, `collection_runs`, `collection_run_items` (jsonb, índices de listagem, `(RunId, Order)` único) — `Modules/Replay/Persistence/ReplayConfiguration.cs`.
- [x] T011 Migration `AddReplay` + teste de integração de persistência (round-trip e cascade dos itens).

## Fase 5 — Replay de webhook
- [x] T012 [US1] Slice `POST /replays/events` + validator (URL absoluta, método, headers, base64) — `Features/Replays/` + testes de integração com o `TargetServer` `/echo`: método, path, query, headers e body byte a byte (SC-001); edição de header e body; evento original intacto; token errado → 404; destino bloqueado → outcome de falha.

## Fase 6 — Replay de execução
- [x] T013 [US2] Slice `POST /replays/executions` — testes: sem edições; template resolvido com outro environment; `Authorization` mascarado sem template → 400 e aceito quando informado; isolamento.

## Fase 7 — Histórico de replays
- [x] T014 [US1] Slices `GET /replays` (cursor) e `GET /replays/{id}`, com `executionUrl` — testes de paginação e de que nenhum segredo aparece (SC-002).

## Fase 8 — Runner e eventos
- [x] T015 [US3] Slice `POST /collections/{id}/runs`: execução sequencial, falha com status ≥ 400, placeholder ausente falha só o item, `stopOnFailure`, collection vazia, pasta, limite de 100 — testes de integração.
- [x] T016 [US3] Slices `GET /collections/{id}/runs` e `GET /runs/{runId}` — testes (ordem, isolamento).
- [x] T017 Publicar `ReplayCompleted` e `CollectionRunCompleted` (best-effort) — `Modules/Replay/Contracts/` + handlers de gravação na factory + testes.

## Fase 9 — Polish
- [x] T018 Cenário ponta a ponta (capturar → reenviar → consultar a execução; collection → run), SC-003 (20 requests em até 5 s), spec marcada como "Implementada" e notas da implementação no data-model.

## Totais
Setup 1 · Contratos 4 · Domínio 4 · EF 2 · Replay de webhook 1 · Replay de execução 1 · Histórico 1 · Runner e eventos 3 · Polish 1 = **18 tarefas**.

## Paralelismo
- T002 e T005 são independentes entre si e de T003/T004 (tocam módulos diferentes).
- T006/T007 (builder) e T008/T009 (entidades) tocam arquivos distintos.
- T014 e T015 podem andar juntas depois de T012.

Próximo passo: `/spec-pattern-implement`.
