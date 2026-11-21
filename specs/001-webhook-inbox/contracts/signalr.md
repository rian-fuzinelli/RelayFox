# Contrato SignalR — InboxHub

**Endpoint:** `/hubs/inbox` · protocolo JSON · sem autenticação (o token da inbox é a credencial).

## Métodos chamados pelo cliente
| Método | Args | Resultado |
|---|---|---|
| `Subscribe` | `token: string` | entra no grupo `inbox:{token}`. Lança `HubException("inbox_not_found" \| "inbox_expired")`. |
| `Unsubscribe` | `token: string` | sai do grupo. Não falha. |

## Eventos emitidos pelo servidor
### `EventCaptured(EventSummaryDto)`
```json
{ "id": "…", "inboxToken": "…", "receivedAt": "…", "method": "POST", "path": "/stripe", "contentType": "application/json", "sizeBytes": 512, "sourceIp": "203.0.113.4" }
```
Enviado apenas ao grupo da inbox, depois que o evento é gravado. O cliente busca o detalhe via `GET /api/inboxes/{token}/events/{id}`.

## Escala
Backplane `StackExchangeRedis`, ativado quando `ConnectionStrings:Redis` está presente.
