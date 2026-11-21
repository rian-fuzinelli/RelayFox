# Quickstart — 004 Collections

Para subir a API, siga o [001](../001-webhook-inbox/quickstart.md). A variável `$api` (base do workspace) vem do [003](../003-environment-manager/quickstart.md).

```powershell
$col = Invoke-RestMethod -Method Post "$api/collections" -ContentType application/json -Body '{"name":"Exemplo"}'
Invoke-RestMethod -Method Put "$api/collections/$($col.id)/variables" -ContentType application/json `
  -Body '{"variables":[{"name":"baseUrl","value":"https://example.com","secret":false}]}'
$folder = Invoke-RestMethod -Method Post "$api/collections/$($col.id)/folders" -ContentType application/json -Body '{"name":"Home"}'

$saved = Invoke-RestMethod -Method Post "$api/requests" -ContentType application/json -Body '{"name":"Index","method":"GET","url":"{{baseUrl}}/"}'
Invoke-RestMethod -Method Put "$api/requests/$($saved.id)/placement" -ContentType application/json `
  -Body (@{ collectionId = $col.id; folderId = $folder.id } | ConvertTo-Json)

Invoke-RestMethod "$api/collections/$($col.id)/tree" | ConvertTo-Json -Depth 8
(Invoke-RestMethod -Method Post "$api/requests/$($saved.id)/execute").collectionName   # Exemplo
```

## Validação
```powershell
dotnet build RelayFox.API.slnx
dotnet test --solution RelayFox.API.slnx
```
