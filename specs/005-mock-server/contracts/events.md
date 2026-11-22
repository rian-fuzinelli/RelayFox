# Eventos — 005 Mock Server

## SignalR
Não se aplica nesta spec. A Timeline (spec futura) vai transmitir as chamadas em tempo real a partir do evento abaixo.

## Integração (in-process)
### `MockCallReceived`
Publicado depois de gravar cada chamada (em todos os outcomes), em modo best-effort.
```json
{ "callId": "…", "mockServerId": "…", "workspaceId": "…", "method": "GET", "path": "/orders/42", "outcome": "matched", "status": 200, "ruleId": "…", "receivedAt": "…" }
```
