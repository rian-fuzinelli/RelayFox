# Eventos — 007 Timeline

## SignalR — `/hubs/timeline`
| Direção | Método | Payload |
|---|---|---|
| cliente → servidor | `Subscribe(workspaceToken)` | entra no grupo do workspace; `HubException("workspace_not_found")` se o token for inválido |
| cliente → servidor | `Unsubscribe(workspaceToken)` | sai do grupo |
| servidor → cliente | `EntryAdded(entry)` | `Entry` da listagem, **sem** `detailUrl` (o hub não repete tokens) |

## Integração consumida
| Evento | Mudança nesta spec |
|---|---|
| `WebhookReceived` | + `workspaceId?` (vínculo vigente na captura; `null` = inbox avulsa, sem entrada) |
| `RequestExecuted` | — |
| `MockCallReceived` | — |
| `ReplayCompleted` | — |
| `CollectionRunCompleted` | + `executionIds` |

A Timeline não publica eventos de integração.
