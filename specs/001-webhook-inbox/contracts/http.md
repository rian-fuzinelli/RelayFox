# Contratos HTTP — 001 Webhook Inbox

Os erros seguem o formato `application/problem+json`, com `type`, `title`, `status`, `detail` e a extensão `code` (ex.: `webhooks.inbox_expired`).

## POST /api/inboxes
Request (corpo opcional):
```json
{ "ttlMinutes": 1440 }
```
`ttlMinutes`: opcional, entre 5 e `MaxTtlMinutes`. Se fora do intervalo → 400 ValidationProblem.

201 Created, `Location: /api/inboxes/{token}`:
```json
{ "token": "q3V…43chars", "url": "https://host/in/q3V…", "createdAt": "2026-11-21T12:00:00Z", "expiresAt": "2026-11-22T12:00:00Z" }
```

## ANY /in/{token}/{**path}
Métodos: GET, POST, PUT, DELETE, PATCH, HEAD, OPTIONS. Aceita qualquer header, query e body.

| Situação | Resposta |
|---|---|
| Capturado | `200 OK` `{ "id": "0193…" }` (HEAD: sem corpo) |
| Token inexistente ou malformado | `404` |
| Inbox expirada | `410` |
| Body > `MaxBodyBytes` | `413` (nada gravado) |

## GET /api/inboxes/{token}
200:
```json
{ "token": "…", "createdAt": "…", "expiresAt": "…", "isExpired": false, "eventCount": 3 }
```
404 se a inbox não existir.

## GET /api/inboxes/{token}/events?cursor={opaque}&limit={1..200}
200:
```json
{
  "items": [
    { "id": "…", "receivedAt": "…", "method": "POST", "path": "/stripe", "contentType": "application/json", "sizeBytes": 512, "sourceIp": "203.0.113.4" }
  ],
  "nextCursor": "MjAyNi0x…"
}
```
`nextCursor` vem `null` quando não há mais páginas. `limit` padrão: 50. Cursor inválido ou limit fora do intervalo → 400.

## GET /api/inboxes/{token}/events/{id}
200:
```json
{
  "id": "…", "receivedAt": "…", "method": "POST", "path": "/stripe", "queryString": "?a=1",
  "query": { "a": ["1"] },
  "headers": { "Content-Type": ["application/json"], "X-Tag": ["a", "b"] },
  "sourceIp": "203.0.113.4", "contentType": "application/json", "sizeBytes": 18,
  "bodyFormat": "json",
  "body": "{\n  \"ok\": true\n}",
  "bodyBase64": "eyJvayI6dHJ1ZX0=",
  "metadata": { "protocol": "HTTP/1.1", "scheme": "https", "host": "localhost", "userAgent": "curl/8.5" }
}
```
`body` vem `null` quando `bodyFormat` é `binary`. 404 se a inbox não existir ou se o evento não pertencer à inbox.
