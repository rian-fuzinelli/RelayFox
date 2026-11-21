# Quickstart — 002 Request Studio

Pré-requisitos e o comando de subir a API são os mesmos de [001](../001-webhook-inbox/quickstart.md).

```powershell
$ws = Invoke-RestMethod -Method Post http://localhost:5113/api/workspaces
$body = @{ method = "GET"; url = "https://example.com/"; headers = @{ Authorization = @("Bearer secret") } } | ConvertTo-Json -Depth 4
$exec = Invoke-RestMethod -Method Post "http://localhost:5113/api/workspaces/$($ws.token)/executions" -ContentType application/json -Body $body
$exec.outcome; $exec.response.statusCode; $exec.request.headers.Authorization   # success, 200, ***
```

## Proteção contra SSRF
```powershell
$blocked = @{ method = "GET"; url = "http://169.254.169.254/latest/meta-data" } | ConvertTo-Json
(Invoke-RestMethod -Method Post "http://localhost:5113/api/workspaces/$($ws.token)/executions" -ContentType application/json -Body $blocked).outcome   # blocked_destination
```
Para testar uma API interna, adicione a rede em `Requests:Outbound:AllowedNetworks` (ex.: `"10.0.5.0/24"`). Isso é um risco consciente, e a lista é vazia por padrão.

## Validação
```powershell
dotnet build RelayFox.API.slnx
dotnet test --solution RelayFox.API.slnx
```
