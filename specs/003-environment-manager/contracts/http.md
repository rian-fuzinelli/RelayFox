# Contratos HTTP — 003 Environment Manager

Os erros seguem `application/problem+json` com `code`. Token de workspace inválido → 404.

## Variável (entrada e saída)
```json
{ "name": "token", "value": "abc", "secret": true }
```
- Na **saída**, uma variável secreta vem como `"value": "***"`.
- Na **entrada**, `"value": null` com `"secret": true` mantém o valor secreto existente (sem valor anterior → 400 `environments.secret_value_required`).

## Globais
| Método | Rota | Body | Sucesso |
|---|---|---|---|
| GET | `/api/workspaces/{token}/variables` | — | 200 `{ "variables": [Variable], "updatedAt": "…" }` |
| PUT | `/api/workspaces/{token}/variables` | `{ "variables": [Variable] }` (substitui o conjunto) | 200 (mesmo formato) |

## Environments
| Método | Rota | Body | Sucesso |
|---|---|---|---|
| POST | `/api/workspaces/{token}/environments` | `{ "name": "staging", "variables": [Variable] }` | 201 `Environment` · 409 para nome duplicado |
| GET | `/api/workspaces/{token}/environments` | — | 200 `{ "items": [{ "id", "name", "variableCount", "updatedAt" }] }` (ordenado por nome) |
| GET | `/api/workspaces/{token}/environments/{id}` | — | 200 `Environment` |
| PUT | `/api/workspaces/{token}/environments/{id}` | `{ "name": "…", "variables": [Variable] }` | 200 `Environment` · 409 |
| DELETE | `/api/workspaces/{token}/environments/{id}` | — | 204 |

`Environment` = `{ "id", "name", "variables": [Variable], "createdAt", "updatedAt" }`.

## Execução com environment (alteração da spec 002)
- `POST /api/workspaces/{token}/executions?environment=staging`
- `POST /api/workspaces/{token}/requests/{id}/execute?environment=staging`

Sem `environment`, valem só as globais. Environment inexistente → 404 `environments.not_found`. Variáveis ausentes → 400:
```json
{ "status": 400, "title": "Bad Request", "code": "environments.unresolved_variables", "missing": ["token", "tenantId"] }
```
O `ExecutionDetail` ganha `"environmentName": "staging"` e `"template": RequestDetail | null`. O campo `request` passa a ser o request resolvido e mascarado.

## Preview
### POST /api/workspaces/{token}/previews?environment=staging
Body: `RequestDefinition` (spec 002). Resposta 200:
```json
{
  "environmentName": "staging",
  "request": { "method": "GET", "url": "https://api.staging/orders", "headers": { "Authorization": ["Bearer ***"] }, "query": {}, "body": null, "bodyFormat": "empty" },
  "usedVariables": ["baseUrl", "token"],
  "missingVariables": []
}
```
O preview **não** devolve 400 quando há ausentes: ele lista `missingVariables` para ajudar a depurar.

### GET /api/workspaces/{token}/requests/{id}/preview?environment=staging
É o mesmo preview, aplicado a uma requisição salva.
