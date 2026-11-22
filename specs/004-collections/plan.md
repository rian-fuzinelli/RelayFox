# Plano técnico — 004 Collections

**Spec:** [spec.md](spec.md) · **Constituição:** 1.1.0 · **Data:** 2026-11-21

## Resumo
O novo módulo `Collections` é dono da **estrutura**: `Collection`, `Folder` e `CollectionItem`. O `CollectionItem` liga uma requisição salva a uma collection, a uma pasta opcional e a uma posição. As **variáveis** da collection continuam no módulo `Environments`, como um terceiro tipo de `VariableSet` (`Kind = Collection`). Assim, o motor de template e a criptografia de segredos da spec 003 são reaproveitados sem duplicação. Os módulos conversam só por contratos:

| Quem chama | Contrato | Para quê |
|---|---|---|
| Collections → Requests | `ISavedRequestCatalog` | validar e ler requisições salvas (nome, método, URL) e excluí-las com `deleteRequests=true` |
| Collections → Environments | `ICollectionVariables` | ler, substituir e excluir as variáveis de uma collection |
| Requests → Collections | `ICollectionPlacement` | descobrir a collection de uma requisição salva (para resolver variáveis e registrar no histórico) e listar as memberships |
| Requests → Environments | `IVariableScopeProvider` (estendido) | `GetAsync(workspaceId, environmentName, collectionId?)` |
| Requests → Collections (evento) | `SavedRequestDeleted` | remover a membership e recompactar as posições |

## Constitution Check (antes do design)
| Princípio | Status | Observação |
|---|---|---|
| I. Stack | ✅ | Nada novo. |
| II. Vertical Slices | ⚠️→✅ | `Requests` e `Collections` se referenciam mutuamente, **mas só via `Contracts`** (interfaces e records) e via evento. Nenhum tipo interno atravessa o limite. Registrado como decisão consciente em [research.md](research.md#r1). |
| III. Clean Code | ✅ | |
| IV. Result Pattern | ✅ | `CollectionErrors`: NotFound, FolderNotFound, NameConflict, FolderCycle, MaxDepthExceeded, LimitExceeded, CrossCollectionMove, ParentNotInCollection. |
| V. FluentValidation | ✅ | Validators de nome, posição e corpos de move e placement. |
| VI. Testes | ✅ | Testes unitários do `CollectionTree` (ordem, profundidade, ciclo) e de integração por endpoint. |
| VII. Gate | ✅ | |

## Estrutura de pastas
```
Modules/Collections/
  Contracts/ICollectionPlacement.cs     GetPlacementAsync(savedRequestId) → Placement?; ListPlacementsAsync(workspaceId)
  Domain/Collection.cs, Folder.cs, CollectionItem.cs, CollectionErrors.cs
         CollectionTree.cs              agregado em memória: irmãos, Move, Insert, Recompact, Depth, IsDescendant, Subtree
  Persistence/CollectionsConfiguration.cs (collections, folders, collection_items)
  Features/
    Collections/  Create, List, Get, Rename, Delete(?deleteRequests)
    Tree/         GetTree
    Folders/      Create, Rename, Move, Delete(?deleteRequests)
    Placement/    PUT/DELETE /requests/{id}/placement
    Variables/    GET/PUT /collections/{id}/variables  (delegam ao ICollectionVariables)
  CollectionLock.cs                     SELECT … FOR UPDATE na linha da collection, dentro de uma transação
  SavedRequestDeletedHandler.cs         IIntegrationEventHandler<SavedRequestDeleted>
  CollectionsModule.cs
Modules/Requests/
  Contracts/ISavedRequestCatalog.cs, SavedRequestDeleted.cs
  SavedRequestCatalog.cs
  (alterações) ListSavedRequests (+collectionId, folderId, ?unassigned), ExecuteSaved/Preview (+collection), RequestExecution (+CollectionId, CollectionName)
Modules/Environments/
  Contracts/ICollectionVariables.cs
  (alterações) VariableSetKind.Collection + OwnerId; VariableScopeProvider com 3 camadas
```

## Design da ordenação e da árvore
- **Irmãos** são as pastas e os itens com o mesmo `(CollectionId, ParentFolderId)`, numa **única sequência** de posições `0..n-1`, com pastas e requisições intercaladas.
- **Toda mutação de estrutura:**
  1. abre uma transação;
  2. faz `SELECT … FOR UPDATE` na collection, o que serializa operações concorrentes da mesma collection;
  3. carrega as pastas e os itens da collection (no máximo 1.000 pastas e algumas milhares de requisições) num `CollectionTree`;
  4. aplica a operação;
  5. recompacta os irmãos afetados;
  6. grava só as linhas alteradas.
- **Posição:** um valor ausente, negativo ou maior que o número de irmãos é normalizado para o fim (o edge case da spec).
- **Profundidade:** a raiz da collection é o nível 0, e uma pasta direta é o nível 1. Uma pasta não pode passar do nível 5 (`MaxDepthExceeded`, 400). Ao mover uma pasta, vale a profundidade da subárvore inteira.
- **Ciclo:** se o destino for a própria pasta ou uma descendente → `FolderCycle` (409). A transação é revertida, e nada muda.
- **Mover uma requisição para outra collection** do mesmo workspace é permitido (é só trocar a membership). **Mover uma pasta para outra collection** não é (`CrossCollectionMove`, 400).
- **Árvore:** uma consulta para as pastas, uma para os itens e uma ao `ISavedRequestCatalog` para os resumos das requisições (nome, método e URL). A montagem é em memória. Itens órfãos (requisição já excluída) são ignorados e removidos de forma preguiçosa na próxima mutação.

## Variáveis da collection
- `VariableSet` ganha `Kind = Collection` e `OwnerId` (= CollectionId), com um índice único parcial `(OwnerId) WHERE Kind = 'collection'`. As regras de nome, limite e segredo são as da spec 003, reaproveitando `ReplaceVariables` e `SecretProtector`.
- `ICollectionVariables`: `GetAsync`, `ReplaceAsync` (devolve a versão mascarada) e `DeleteAsync(collectionId)`. A exclusão da collection apaga a camada dela.
- `IVariableScopeProvider.GetAsync(workspaceId, environmentName, collectionId?)` mescla as camadas na ordem **globais → collection → environment** (a última vence).

## Execução e preview
- `RequestRunner.RunAsync` e `PrepareAsync` recebem um `Placement?` opcional. `ExecuteSavedRequest` e o `PreviewSaved` obtêm o placement via `ICollectionPlacement`; as execuções avulsas passam null (FR-009).
- `RequestExecution` ganha `CollectionId?` e `CollectionName?`, com o snapshot do nome (FR-010). `RequestExecuted` ganha `CollectionId`.

## Exclusões
- **Collection:** lock → subárvore = tudo. Com `deleteRequests=true`, chama `ISavedRequestCatalog.DeleteManyAsync(workspaceId, ids)`; senão, só remove os itens. Remove as pastas, a collection e as variáveis via `ICollectionVariables.DeleteAsync`.
- **Pasta:** a mesma regra, aplicada à subárvore da pasta, mais a recompactação dos irmãos da pasta.
- **Requisição salva excluída pela API da spec 002:** publica `SavedRequestDeleted`, e o handler do Collections remove a membership e recompacta. Isso é best-effort e idempotente; se falhar, a árvore ignora o órfão.

## Adendos da implementação
- **Mover requisição entre collections:** a mesma entidade `CollectionItem` é transferida (`ReleaseRequest` na árvore de origem e `AdoptRequest` na de destino, que troca o `CollectionId`). A primeira versão apagava e recriava a linha com a mesma chave, o que fazia o EF falhar de forma intermitente, conforme a ordem das collections.
- **Contratos de variáveis:** `VariableDto`, `ReplaceVariablesBody`, `VariablesResponse` e o validator foram para `Modules/Environments/Contracts`, para que o Collections valide o corpo com as mesmas regras da spec 003 sem duplicá-las. O `ICollectionVariables` usa esses tipos.
- **Data Protection nos testes:** o host inicia o key ring antes de a factory aplicar as migrations e registra um erro de "tabela inexistente", recuperado no primeiro uso. Isso não afeta Development (as migrations rodam antes do host).

## Erros
| Error | Código | HTTP |
|---|---|---|
| NotFound / FolderNotFound | `collections.not_found` / `collections.folder_not_found` | 404 |
| NameConflict | `collections.name_conflict` | 409 |
| FolderCycle | `collections.folder_cycle` | 409 |
| MaxDepthExceeded | `collections.max_depth_exceeded` | 400 |
| LimitExceeded | `collections.limit_exceeded` | 400 |
| CrossCollectionMove / ParentNotInCollection | `collections.cross_collection_move` / `collections.parent_not_in_collection` | 400 |

## Testes (mapeados aos FRs)
- **Unitários (`CollectionTree`):**
  - inserir no início, no meio e no fim;
  - normalizar posição;
  - reordenar sem buracos;
  - pastas e requisições intercaladas;
  - profundidade 5 ok e 6 bloqueada, inclusive movendo subárvore;
  - ciclo direto e indireto;
  - subárvore para exclusão;
  - no-op de mesma posição.
- **Integração:**
  - CRUD de collections (409 sem diferenciar maiúsculas, limite de 200);
  - pastas (irmãs com nome igual → 409);
  - placement (mover, reordenar, trocar de collection, desvincular);
  - árvore aninhada e ordenada;
  - ciclo → 409 com a árvore idêntica antes e depois (SC-002);
  - exclusão padrão desvincula e `deleteRequests=true` exclui, com histórico intacto (SC-004);
  - precedência das 3 camadas (SC-003);
  - requisição solta ignora as variáveis da collection;
  - segredos da collection mascarados;
  - execução registra id e nome da collection, e o nome antigo permanece depois de renomear ou excluir;
  - `unassigned=true`;
  - excluir uma requisição salva remove a membership;
  - reordenações concorrentes (10 em paralelo) → posições `0..n-1` sem duplicatas;
  - isolamento por workspace;
  - SC-001: árvore com 500 requisições e 100 pastas em menos de 200 ms (p95 de 20 leituras).

## SignalR
Não se aplica.

## Constitution Check (depois do design)
Sem violações. Ponto registrado: a dependência mútua `Requests ↔ Collections` acontece só por contratos e evento (R1).

## Próximo passo
`/spec-pattern-tasks`
