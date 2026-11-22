# Contratos HTTP — 006 Replay Engine

Base: `/api/workspaces/{token}`.

## Replays
| Método | Rota | Body | Sucesso |
|---|---|---|---|
| POST | `/replays/events` | `EventReplay` | 201 `Replay` · 400 · 404 |
| POST | `/replays/executions` | `ExecutionReplay` | 201 `Replay` · 400 · 404 |
| GET | `/replays?cursor=&limit=` | — | 200 `{ "items": [Replay], "nextCursor" }` |
| GET | `/replays/{id}` | — | 200 `Replay` |

### EventReplay
```json
{
  "inboxToken": "…",
  "eventId": "…",
  "targetUrl": "https://meu-servidor/webhooks",
  "preservePath": true,
  "environment": null,
  "overrides": {
    "method": null,
    "url": null,
    "headers": { "set": { "X-Debug": ["1"] }, "remove": ["X-Signature"] },
    "query": null,
    "body": null,
    "bodyEncoding": null,
    "contentType": null
  }
}
```

### ExecutionReplay
```json
{ "executionId": "…", "environment": "staging", "overrides": { "headers": { "set": { "Authorization": ["Bearer {{token}}"] } } } }
```
Sem template e com header mascarado → 400 `{ "code": "replay.masked_value", "headers": ["Authorization"] }`.

### Replay
```json
{
  "id": "…",
  "source": { "kind": "event", "id": "…", "inboxToken": "…" },
  "executionId": "…",
  "executionUrl": "/api/workspaces/{token}/executions/{executionId}",
  "method": "POST",
  "url": "https://meu-servidor/webhooks/stripe?x=1",
  "environment": null,
  "outcome": "success",
  "statusCode": 200,
  "durationMs": 41,
  "createdAt": "…"
}
```

## Runs
| Método | Rota | Body | Sucesso |
|---|---|---|---|
| POST | `/collections/{id}/runs` | `{ "folderId": null, "environment": "staging", "stopOnFailure": false }` | 201 `Run` · 400 · 404 |
| GET | `/collections/{id}/runs?cursor=&limit=` | — | 200 `{ "items": [RunSummary], "nextCursor" }` |
| GET | `/runs/{runId}` | — | 200 `Run` |

### Run
```json
{
  "id": "…", "collectionId": "…", "folderId": null, "environment": "staging", "stopOnFailure": false,
  "status": "completed", "total": 3, "succeeded": 2, "failed": 1, "skipped": 0,
  "startedAt": "…", "completedAt": "…",
  "items": [
    { "order": 0, "savedRequestId": "…", "name": "Listar pedidos", "executionId": "…", "method": "GET",
      "url": "https://api.staging/orders", "statusCode": 200, "durationMs": 12, "result": "success", "error": null }
  ]
}
```
`RunSummary` é o `Run` sem `items`.
