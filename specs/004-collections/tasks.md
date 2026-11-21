# Tasks — 004 Collections

**Fontes:** [spec.md](spec.md) · [plan.md](plan.md) · [data-model.md](data-model.md) · [contracts/](contracts/)

**Formato:** `- [ ] Txxx [P?] [USx?] descrição — caminho`. US1 = organizar, US2 = variáveis, US3 = árvore e mover pastas, US4 = exclusão segura.

**Pronto (vale para toda tarefa):** o critério da tarefa é atendido **e** `dotnet build RelayFox.API.slnx` e `dotnet test --solution RelayFox.API.slnx` estão verdes. Mudanças de modelo do EF entram junto com a migration (regenerada enquanto não for publicada), para o gate ficar verde a cada tarefa.

As fases seguem a estrutura obrigatória da skill, adaptada (fase da skill → equivalente aqui).

## Fase 1 — Setup (contratos entre módulos)
- [x] T001 Criar os contratos `ICollectionPlacement` + `Placement` (Collections), `ISavedRequestCatalog` + `SavedRequestSummaryRef` + `SavedRequestDeleted` (Requests) e `ICollectionVariables` + `VariableView` + `VariableInputRef` (Environments) — `Modules/*/Contracts/`.
- [x] T002 Criar o `CollectionsModule` vazio e registrá-lo no `Program` — `Modules/Collections/CollectionsModule.cs`, `Program.cs`.

## Fase 2 — Shared (sem mudanças de infraestrutura)
- [x] T003 Estender o `IVariableScopeProvider.GetAsync` com `Guid? collectionId` (os chamadores passam null) e o `RequestRunner.PrepareAsync`/`RunAsync` com `Placement?`; o comportamento continua igual — `Modules/Environments/`, `Modules/Requests/Features/ExecuteRequest/RequestRunner.cs`.

## Fase 3 — Domínio
- [x] T004 [P] [US1] Criar `Collection`, `Folder`, `CollectionItem` e `CollectionErrors` (factories, Rename, normalização) e os testes — `Modules/Collections/Domain/`, `tests/RelayFox.UnitTests/Collections/CollectionEntitiesTests.cs`.
- [x] T005 [US1] Criar o `CollectionTree` (TDD): irmãos intercalados, `InsertFolder`, `PlaceRequest`, `MoveFolder`, `RemoveRequest`, `Subtree`, `Depth`, `IsDescendant`, recompactação e normalização de posição; com cerca de 20 testes — `Modules/Collections/Domain/CollectionTree.cs`, `tests/RelayFox.UnitTests/Collections/CollectionTreeTests.cs`.
- [x] T006 [P] [US2] Adicionar `VariableSetKind.Collection`, `OwnerId` e `CreateForCollection` ao `VariableSet`, e os testes — `Modules/Environments/Domain/VariableSet.cs`, `tests/RelayFox.UnitTests/Environments/VariableSetTests.cs`.

## Fase 4 — EF Core e Migrations
- [x] T007 [US1] Criar `CollectionsConfiguration` (3 tabelas, FKs, índices únicos com `NULLS NOT DISTINCT` para irmãs) — `Modules/Collections/Persistence/CollectionsConfiguration.cs`.
- [x] T008 Mapear `OwnerId` e o índice parcial `collection` em `variable_sets`, e `CollectionId`/`CollectionName` em `request_executions` (+ `RequestExecution`/`ExecutionInput`) — `Modules/Environments/Persistence/`, `Modules/Requests/`.
- [x] T009 Gerar a migration `AddCollections`. *Pronto:* não toca webhooks nem workspaces — `Shared/Persistence/Migrations/`.
- [x] T010 Teste de persistência: round-trip da árvore, unicidade de nome entre irmãs na raiz (o `NULLS NOT DISTINCT` funciona), uma requisição em no máximo uma collection (PK) — `tests/RelayFox.IntegrationTests/Collections/PersistenceTests.cs`.

## Fase 5 — Collections, pastas e placement (equivale à "criação")
- [x] T011 [US1] Criar o `CollectionLock` (transação + `SELECT … FOR UPDATE`) e o `CollectionTreeStore` (carrega e salva o `CollectionTree`) — `Modules/Collections/CollectionLock.cs`, `Modules/Collections/Persistence/CollectionTreeStore.cs`.
- [x] T012 [US1] Implementar o `SavedRequestCatalog` (Requests) — `Modules/Requests/SavedRequestCatalog.cs`, `RequestsModule.cs`.
- [x] T013 [US1] Criar as slices de collection: Create (409, limite de 200), List (contagens), Get, Rename — `Modules/Collections/Features/Collections/`.
- [x] T014 [US1] Criar as slices de pasta: Create (profundidade, limite, nome entre irmãs), Rename — `Modules/Collections/Features/Folders/`.
- [x] T015 [US1] Criar a slice Placement: PUT (validar a requisição via catálogo, a pasta da collection, trocar de collection) e DELETE (desvincular, idempotente) — `Modules/Collections/Features/Placement/`.
- [x] T016 [US1] Testes de integração: CRUD de collections, pastas, placement, reordenação, troca de collection, desvincular, 409, 400 de profundidade e isolamento — `tests/RelayFox.IntegrationTests/Collections/OrganizeTests.cs`.

## Fase 6 — Árvore e mover pastas (equivale à "captura"; núcleo da estrutura)
- [x] T017 [US3] Criar a slice GetTree (uma consulta para pastas, uma para itens, catálogo para resumos, montagem em memória, órfãos ignorados) — `Modules/Collections/Features/Tree/`.
- [x] T018 [US3] Criar a slice MoveFolder (ciclo → 409 com rollback, `CrossCollectionMove`, profundidade da subárvore) — `Modules/Collections/Features/Folders/MoveFolder.cs`.
- [x] T019 [US3] Testes: árvore aninhada e ordenada; ciclo direto e indireto → 409 com a árvore idêntica antes e depois (SC-002); mover para a raiz; profundidade da subárvore; 10 reordenações concorrentes → `0..n-1` sem duplicatas — `tests/RelayFox.IntegrationTests/Collections/TreeAndMoveTests.cs`.
- [x] T020 [P] Teste de performance SC-001: 500 requisições e 100 pastas, p95 da árvore abaixo de 200 ms — `tests/RelayFox.IntegrationTests/Collections/TreePerformanceTests.cs`.

## Fase 7 — Variáveis e execução (equivale à "consulta")
- [x] T021 [US2] Implementar o `CollectionVariables` (Environments) e as slices GET/PUT `/collections/{id}/variables` — `Modules/Environments/CollectionVariables.cs`, `Modules/Collections/Features/Variables/`.
- [x] T022 [US2] Fazer o `VariableScopeProvider` mesclar as 3 camadas (globais → collection → environment) — `Modules/Environments/VariableScopeProvider.cs`.
- [x] T023 [US2] Implementar o `ICollectionPlacement` (Collections) e usá-lo no ExecuteSaved e no PreviewSaved; gravar `CollectionId`/`CollectionName`; `RequestExecuted.CollectionId` — `Modules/Collections/CollectionPlacement.cs`, `Modules/Requests/Features/**`.
- [x] T024 [US2] Testes: precedência nas 3 combinações (SC-003); requisição solta e execução avulsa ignoram a collection; segredo da collection mascarado (API e histórico); o histórico mantém o nome da collection depois de renomear — `tests/RelayFox.IntegrationTests/Collections/CollectionVariablesTests.cs`.

## Fase 8 — Exclusões e integração com a spec 002 (substitui SignalR: não se aplica)
- [x] T025 [US4] Criar as slices DeleteCollection e DeleteFolder (`?deleteRequests`, subárvore, recompactar, apagar as variáveis da collection) — `Modules/Collections/Features/`.
- [x] T026 [US4] Publicar `SavedRequestDeleted` no DeleteSavedRequest e no `DeleteManyAsync`; criar o `SavedRequestDeletedHandler` (remove a membership e recompacta) — `Modules/Requests/Features/SavedRequests/`, `Modules/Collections/SavedRequestDeletedHandler.cs`.
- [x] T027 [US1] Mostrar `collectionId`/`folderId` no ListSavedRequests e aceitar `?unassigned=true` (via `ListPlacementsAsync`) — `Modules/Requests/Features/SavedRequests/QuerySavedRequests.cs`.
- [x] T028 [US4] Testes: a exclusão padrão desvincula e as requisições continuam existindo (SC-004); `deleteRequests=true` exclui; histórico intacto; excluir uma requisição salva remove a membership; `unassigned=true` — `tests/RelayFox.IntegrationTests/Collections/DeletionTests.cs`.

## Fase 9 — Testes finais e polish
- [x] T029 Teste ponta a ponta: collection → variáveis → pastas → mover requisições → árvore → executar com environment → excluir a pasta (desvincula) → histórico com o nome da collection — `tests/RelayFox.IntegrationTests/Collections/CollectionsEndToEndTests.cs`.
- [x] T030 [P] Exemplos de collections no `RelayFox.API.http` — `RelayFox.API.http`.
- [x] T031 Validar o quickstart manualmente, marcar a spec como Implementada e conferir os FRs — `quickstart.md`, `spec.md`.

## Totais
| Fase | Tarefas | `[P]` |
|---|---|---|
| 1 Setup | 2 | 0 |
| 2 Shared | 1 | 0 |
| 3 Domínio | 3 | 2 |
| 4 EF Core | 4 | 0 |
| 5 Organizar | 6 | 0 |
| 6 Árvore e mover | 4 | 1 |
| 7 Variáveis e execução | 4 | 0 |
| 8 Exclusões | 4 | 0 |
| 9 Polish | 3 | 1 |
| **Total** | **31** | **4** |

## Paralelismo
- T004 e T006 são independentes (módulos diferentes); T005 depende de T004.
- T020 (performance) corre junto com T019 depois de T017.
- As fases 7 e 8 mexem em `RequestRunner`, `QuerySavedRequests` e `RequestsModule`; ficam sequenciais.
