# Contratos HTTP — 002 Request Studio

Os erros seguem `application/problem+json` com a extensão `code`. Token inválido, inexistente ou recurso de outro workspace → 404.

## Workspaces
### POST /api/workspaces → 201
`Location: /api/workspaces/{token}`
```json
{ "token": "x7Q…43chars", "createdAt": "2026-11-21T12:00:00Z" }
```
### GET /api/workspaces/{token} → 200
```json
{ "token": "…", "createdAt": "…", "savedRequestCount": 2, "executionCount": 17 }
```

## Definição de requisição (`HttpRequestSpec`)
```json
{
  "method": "POST",
  "url": "https://api.example.com/orders?source=lab",
  "headers": { "Authorization": ["Bearer abc"], "X-Tag": ["a", "b"] },
  "query": { "page": ["2"] },
  "body": "{\"sku\":\"A1\"}",
  "bodyEncoding": "text",
  "contentType": "application/json",
  "followRedirects": true,
  "timeoutMs": 10000
}
```
Campos obrigatórios: `method` e `url`. `bodyEncoding` aceita `text` (padrão) ou `base64`. `timeoutMs` vai de 1 ao máximo configurado.

## Execuções
### POST /api/workspaces/{token}/executions → 201 (em qualquer outcome)
Body: `HttpRequestSpec`. Resposta: `ExecutionDetail`. 400 para validação; 404 para workspace inexistente.

### GET /api/workspaces/{token}/executions?cursor=&limit= → 200
```json
{ "items": [ { "id": "…", "startedAt": "…", "method": "GET", "url": "https://…", "outcome": "success", "statusCode": 200, "durationMs": 132, "sizeBytes": 512, "savedRequestId": null } ], "nextCursor": null }
```

### GET /api/workspaces/{token}/executions/{id} → 200 `ExecutionDetail`
```json
{
  "id": "…", "savedRequestId": null, "startedAt": "…", "durationMs": 132,
  "outcome": "success", "errorMessage": null,
  "request": { "method": "POST", "url": "https://…", "headers": { "Authorization": ["***"] }, "query": {}, "contentType": "application/json", "bodyFormat": "json", "body": "{…}", "bodyBase64": "…", "sizeBytes": 12 },
  "response": {
    "statusCode": 201, "reasonPhrase": "Created", "httpVersion": "1.1",
    "headers": { "Content-Type": ["application/json"] }, "contentType": "application/json", "contentEncoding": "gzip",
    "bodyFormat": "json", "body": "{\n  \"id\": 1\n}", "bodyBase64": "…", "sizeBytes": 9, "truncated": false,
    "finalUrl": "https://…"
  },
  "redirects": [ { "statusCode": 302, "fromUrl": "https://a", "toUrl": "https://b" } ]
}
```
`response` vem `null` quando o outcome não é `success`.

## Requisições salvas
| Método | Rota | Body | Sucesso |
|---|---|---|---|
| POST | `/api/workspaces/{token}/requests` | `{ "name": "…", ...HttpRequestSpec }` | 201 `SavedRequest` |
| GET | `/api/workspaces/{token}/requests` | — | 200 `{ items: [SavedRequestSummary] }` (ordenado por nome) |
| GET | `/api/workspaces/{token}/requests/{id}` | — | 200 `SavedRequest` |
| PUT | `/api/workspaces/{token}/requests/{id}` | `{ "name": "…", ...HttpRequestSpec }` | 200 `SavedRequest` |
| DELETE | `/api/workspaces/{token}/requests/{id}` | — | 204 |
| POST | `/api/workspaces/{token}/requests/{id}/execute` | — | 201 `ExecutionDetail` (com `savedRequestId`) |

`SavedRequest` = `{ id, name, createdAt, updatedAt, ...HttpRequestSpec }`. O body volta com `bodyEncoding: "base64"` quando não é texto.
