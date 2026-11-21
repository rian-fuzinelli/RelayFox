# Contratos HTTP — 004 Collections

Base: `/api/workspaces/{token}`. Os erros seguem `application/problem+json` com `code`. Recurso de outro workspace → 404.

## Collections
| Método | Rota | Body | Sucesso |
|---|---|---|---|
| POST | `/collections` | `{ "name": "Pagamentos" }` | 201 `Collection` · 409 |
| GET | `/collections` | — | 200 `{ "items": [{ "id", "name", "requestCount", "folderCount", "updatedAt" }] }` (ordenado por nome) |
| GET | `/collections/{id}` | — | 200 `Collection` |
| PUT | `/collections/{id}` | `{ "name": "…" }` | 200 `Collection` · 409 |
| DELETE | `/collections/{id}?deleteRequests=false` | — | 204 |
| GET | `/collections/{id}/tree` | — | 200 `Tree` |
| GET | `/collections/{id}/variables` | — | 200 `{ "variables": [Variable] }` |
| PUT | `/collections/{id}/variables` | `{ "variables": [Variable] }` | 200 (mascarado) |

`Collection` = `{ "id", "name", "createdAt", "updatedAt" }`. `Variable` segue a spec 003 (`name`, `value`, `secret`).

### Tree
```json
{
  "id": "…", "name": "Pagamentos",
  "children": [
    { "type": "folder", "id": "…", "name": "Cobranças", "position": 0, "children": [
      { "type": "request", "id": "…", "name": "Criar cobrança", "method": "POST", "url": "{{baseUrl}}/charges", "position": 0 }
    ]},
    { "type": "request", "id": "…", "name": "Health", "method": "GET", "url": "{{baseUrl}}/health", "position": 1 }
  ]
}
```

## Pastas
| Método | Rota | Body | Sucesso |
|---|---|---|---|
| POST | `/collections/{id}/folders` | `{ "name", "parentFolderId": null, "position": null }` | 201 `Folder` · 400 (profundidade/limite) · 409 (nome) |
| PUT | `/collections/{id}/folders/{folderId}` | `{ "name" }` | 200 `Folder` · 409 |
| POST | `/collections/{id}/folders/{folderId}/move` | `{ "parentFolderId": "…" \| null, "position": 0 }` | 200 `Folder` · 409 `collections.folder_cycle` · 400 |
| DELETE | `/collections/{id}/folders/{folderId}?deleteRequests=false` | — | 204 |

`Folder` = `{ "id", "name", "parentFolderId", "position" }`.

## Placement de requisição salva
| Método | Rota | Body | Sucesso |
|---|---|---|---|
| PUT | `/requests/{requestId}/placement` | `{ "collectionId", "folderId": null, "position": null }` | 200 `{ "collectionId", "folderId", "position" }` |
| DELETE | `/requests/{requestId}/placement` | — | 204 (a requisição volta a ficar solta; idempotente) |

## Alterações em endpoints da spec 002/003
- `GET /requests?unassigned=true`: cada item ganha `collectionId` e `folderId` (null quando solta).
- `POST /requests/{id}/execute` e `GET /requests/{id}/preview`: aplicam a camada da collection automaticamente.
- `ExecutionDetail` ganha `collectionId` e `collectionName`.
