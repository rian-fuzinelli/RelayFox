# Contratos HTTP — 007 Timeline

Base: `/api/workspaces/{token}`.

## Vínculo de inbox (módulo Webhooks)
| Método | Rota | Sucesso |
|---|---|---|
| PUT | `/inboxes/{inboxToken}` | 200 `{ "inboxId", "inboxToken", "linkedAt" }` · 404 · 409 `webhooks.inbox_linked_elsewhere` |
| GET | `/inboxes` | 200 `{ "items": [{ "inboxId", "inboxToken", "linkedAt", "expiresAt" }] }` |
| DELETE | `/inboxes/{inboxToken}` | 204 · 404 (não vinculada a este workspace) |

## Timeline
| Método | Rota | Sucesso |
|---|---|---|
| GET | `/timeline?kinds=&from=&to=&result=&cursor=&limit=` | 200 `{ "items": [Entry], "nextCursor" }` · 400 |
| GET | `/timeline/{entryId}` | 200 `Entry` |
| GET | `/timeline/{entryId}/chain` | 200 `{ "items": [ChainItem] }` (cronológico) |

- `kinds`: lista separada por vírgula (`webhook,execution,mock_call,replay,run`).
- `result`: `success` ou `failure`.
- `from` e `to`: ISO 8601.

### Entry
```json
{
  "id": "…", "kind": "replay", "occurredAt": "…", "source": { "kind": "replay", "id": "…" },
  "summary": { "method": "POST", "target": "https://dest/hooks", "statusCode": 200, "outcome": "success", "durationMs": 41 },
  "isFailure": false,
  "detailUrl": "/api/workspaces/{token}/replays/{id}",
  "links": [ { "kind": "webhook", "id": "…" }, { "kind": "execution", "id": "…" } ]
}
```

### ChainItem
`Entry`, ou `{ "source": { "kind", "id" }, "entry": null }` quando o alvo não tem entrada.
