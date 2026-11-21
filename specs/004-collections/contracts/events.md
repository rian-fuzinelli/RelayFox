# Eventos — 004 Collections

## SignalR
Não se aplica.

## Integração (in-process)
### `SavedRequestDeleted` (publicado por Requests)
```json
{ "savedRequestId": "…", "workspaceId": "…" }
```
Consumido pelo Collections: remove a membership e recompacta as posições. É idempotente e best-effort.

### `RequestExecuted` (alterado)
Ganha `collectionId` (nullable).
