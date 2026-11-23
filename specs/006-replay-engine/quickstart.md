# Quickstart — 006 Replay Engine

Para subir a API, siga o [001](../001-webhook-inbox/quickstart.md). A variável `$api` (base do workspace) vem do [003](../003-environment-manager/quickstart.md).

```powershell
# 1. Capturar um webhook
$inbox = Invoke-RestMethod -Method Post http://localhost:5113/api/inboxes -ContentType application/json -Body "{}"
Invoke-RestMethod -Method Post "$($inbox.url)/stripe?x=1" -ContentType application/json -Body '{"type":"charge.paid"}'
$event = (Invoke-RestMethod "http://localhost:5113/api/inboxes/$($inbox.token)/events").items[0]

# 2. Reenviar para outro destino, trocando um header
$replay = @{
  inboxToken = $inbox.token; eventId = $event.id; targetUrl = "https://example.com/webhooks"
  overrides = @{ headers = @{ set = @{ "X-Debug" = @("1") } } }
} | ConvertTo-Json -Depth 5
$r = Invoke-RestMethod -Method Post "$api/replays/events" -ContentType application/json -Body $replay
$r | Select-Object url, outcome, statusCode, executionUrl

# 3. Rodar uma collection
Invoke-RestMethod -Method Post "$api/collections/$collectionId/runs" -ContentType application/json -Body '{"environment":"staging"}' |
  Select-Object status, total, succeeded, failed
```

## Validação
```powershell
dotnet build RelayFox.API.slnx
dotnet test --solution RelayFox.API.slnx
```
