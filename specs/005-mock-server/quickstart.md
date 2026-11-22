# Quickstart — 005 Mock Server

Para subir a API, siga o [001](../001-webhook-inbox/quickstart.md). A variável `$api` (base do workspace) vem do [003](../003-environment-manager/quickstart.md).

```powershell
$mock = Invoke-RestMethod -Method Post "$api/mocks" -ContentType application/json -Body '{"name":"Pagamentos"}'
$rule = @{
  name = "Pedido"; enabled = $true; method = "GET"; path = "/orders/{id}"
  response = @{ status = "200"; contentType = "application/json"; body = '{"id":"{{request.path.id}}","status":"paid"}' }
  delayMs = 0; priority = 0
} | ConvertTo-Json -Depth 5
Invoke-RestMethod -Method Post "$api/mocks/$($mock.id)/rules" -ContentType application/json -Body $rule

Invoke-RestMethod "$($mock.url)/orders/42"                 # { id: 42, status: paid }
Invoke-WebRequest "$($mock.url)/nada" -SkipHttpErrorCheck  # 404, X-RelayFox-Mock: unmatched
(Invoke-RestMethod "$api/mocks/$($mock.id)/calls").items | Select-Object method, path, outcome, status
```

## Validação
```powershell
dotnet build RelayFox.API.slnx
dotnet test --solution RelayFox.API.slnx
```
