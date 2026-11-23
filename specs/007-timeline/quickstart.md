# Quickstart — 007 Timeline

Para subir a API, siga o [001](../001-webhook-inbox/quickstart.md). A variável `$api` (base do workspace) vem do [003](../003-environment-manager/quickstart.md).

```powershell
# 1. Vincular uma inbox ao workspace
$inbox = Invoke-RestMethod -Method Post http://localhost:5113/api/inboxes -ContentType application/json -Body "{}"
Invoke-RestMethod -Method Put "$api/inboxes/$($inbox.token)"

# 2. Gerar atividade
Invoke-RestMethod -Method Post "$($inbox.url)/stripe" -ContentType application/json -Body '{"ok":true}'
$event = (Invoke-RestMethod "http://localhost:5113/api/inboxes/$($inbox.token)/events").items[0]
$replay = @{ inboxToken = $inbox.token; eventId = $event.id; targetUrl = "https://example.com/hooks" } | ConvertTo-Json
Invoke-RestMethod -Method Post "$api/replays/events" -ContentType application/json -Body $replay | Out-Null

# 3. Ver a Timeline e a cadeia do replay
$timeline = Invoke-RestMethod "$api/timeline"
$timeline.items | Select-Object kind, occurredAt, isFailure
$replayEntry = $timeline.items | Where-Object kind -eq 'replay' | Select-Object -First 1
(Invoke-RestMethod "$api/timeline/$($replayEntry.id)/chain").items | ForEach-Object { $_.source.kind }   # webhook, replay, execution

# 4. Só as falhas de execução
Invoke-RestMethod "$api/timeline?kinds=execution&result=failure"
```

Tempo real: conecte um cliente SignalR em `/hubs/timeline`, chame `Subscribe("<token do workspace>")` e escute `EntryAdded`.

## Validação
```powershell
dotnet build RelayFox.API.slnx
dotnet test --solution RelayFox.API.slnx
```
