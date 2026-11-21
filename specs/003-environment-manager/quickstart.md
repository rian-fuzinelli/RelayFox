# Quickstart — 003 Environment Manager

Para subir a API, siga o [001](../001-webhook-inbox/quickstart.md). O workspace vem do [002](../002-request-studio/quickstart.md).

```powershell
$api = "http://localhost:5113/api/workspaces/$($ws.token)"
$globals = @{ variables = @(@{ name = "baseUrl"; value = "https://example.com"; secret = $false }) } | ConvertTo-Json -Depth 4
Invoke-RestMethod -Method Put "$api/variables" -ContentType application/json -Body $globals

$staging = @{ name = "staging"; variables = @(@{ name = "token"; value = "s3cr3t"; secret = $true }) } | ConvertTo-Json -Depth 4
Invoke-RestMethod -Method Post "$api/environments" -ContentType application/json -Body $staging

$req = @{ method = "GET"; url = "{{baseUrl}}/"; headers = @{ Authorization = @("Bearer {{token}}") } } | ConvertTo-Json -Depth 4
(Invoke-RestMethod -Method Post "$api/previews?environment=staging" -ContentType application/json -Body $req).request.headers.Authorization   # Bearer ***
(Invoke-RestMethod -Method Post "$api/executions?environment=staging" -ContentType application/json -Body $req).outcome                       # success
```

Sem `?environment=staging`, a execução devolve **400** com `missing: ["token"]`.

## Validação
```powershell
dotnet build RelayFox.API.slnx
dotnet test --solution RelayFox.API.slnx
```
