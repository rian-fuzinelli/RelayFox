# Eventos — 006 Replay Engine

## SignalR
Não se aplica nesta spec. A Timeline (spec 007) vai transmitir a partir dos eventos abaixo.

## Integração (in-process, best-effort)
### `ReplayCompleted`
Publicado depois de gravar cada replay. A execução gerada também publica o `RequestExecuted` (spec 002).
```json
{ "replayId": "…", "workspaceId": "…", "sourceKind": "event", "sourceId": "…", "executionId": "…", "outcome": "success", "statusCode": 200, "createdAt": "…" }
```

### `CollectionRunCompleted`
Publicado quando o run termina, como `completed` ou `stopped`. Cada item também gera o seu `RequestExecuted`.
```json
{ "runId": "…", "workspaceId": "…", "collectionId": "…", "status": "completed", "total": 3, "succeeded": 2, "failed": 1, "skipped": 0, "completedAt": "…" }
```
