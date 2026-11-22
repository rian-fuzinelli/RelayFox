# Contratos HTTP — 005 Mock Server

## Gestão (base `/api/workspaces/{token}`)
| Método | Rota | Body | Sucesso |
|---|---|---|---|
| POST | `/mocks` | `{ "name": "Pagamentos", "environment": "staging" }` | 201 `MockServer` · 409 |
| GET | `/mocks` | — | 200 `{ "items": [{ "id", "name", "url", "ruleCount", "environment", "updatedAt" }] }` |
| GET | `/mocks/{id}` | — | 200 `MockServer` |
| PUT | `/mocks/{id}` | `{ "name", "environment": null }` | 200 `MockServer` · 409 |
| DELETE | `/mocks/{id}` | — | 204 (apaga regras e chamadas) |
| POST | `/mocks/{id}/rules` | `Rule` | 201 `Rule` · 400 |
| GET | `/mocks/{id}/rules` | — | 200 `{ "items": [Rule] }` (por priority, depois createdAt) |
| GET / PUT / DELETE | `/mocks/{id}/rules/{ruleId}` | `Rule` (no PUT) | 200 / 200 / 204 |
| GET | `/mocks/{id}/calls?cursor=&limit=` | — | 200 `{ "items": [CallSummary], "nextCursor" }` |
| GET | `/mocks/{id}/calls/{callId}` | — | 200 `CallDetail` |

`MockServer` = `{ "id", "name", "token", "url": "https://host/mock/{token}", "environment", "createdAt", "updatedAt" }`.

### Rule
```json
{
  "name": "Pedido por id",
  "enabled": true,
  "method": "GET",
  "path": "/orders/{id}",
  "conditions": { "headers": { "X-Scenario": "paid" }, "query": {} },
  "response": {
    "status": "200",
    "headers": { "X-Request-Id": ["{{request.header.X-Request-Id}}"] },
    "body": "{\"id\":\"{{request.path.id}}\",\"status\":\"paid\"}",
    "bodyEncoding": "text",
    "contentType": "application/json"
  },
  "delayMs": 0,
  "priority": 0
}
```

### CallSummary / CallDetail
```json
{ "id": "…", "receivedAt": "…", "method": "GET", "path": "/orders/42", "outcome": "matched", "ruleId": "…", "ruleName": "Pedido por id", "status": 200, "durationMs": 3 }
```
O `CallDetail` acrescenta `request` (headers, query, `bodyFormat`, body, `bodyBase64`, `sourceIp`), `response` (status, headers, `bodyFormat`, body, `bodyBase64`), `missingVariables`, `delayMs` e `notes`.

## URL pública
`ANY /mock/{token}/{**path}` (GET, POST, PUT, PATCH, DELETE, HEAD, OPTIONS)

| Situação | Resposta |
|---|---|
| Regra casou | status, headers e body da regra + `X-RelayFox-Mock: matched` e `X-RelayFox-Mock-Rule: {ruleId}` |
| Nenhuma regra | 404 `{ "error": "no_mock_matched", "method": "GET", "path": "/x" }` + `X-RelayFox-Mock: unmatched` |
| Token inexistente | 404 (sem corpo) |
| Body acima do limite | 413 |
