# Quickstart — 008 Autenticação

Para subir a API, siga o [001](../001-webhook-inbox/quickstart.md). Fora de Development, configure `Auth:SigningKey` (≥ 32 bytes):
```powershell
dotnet user-secrets set "Auth:SigningKey" "<uma chave longa e aleatória>"
```

```powershell
$base = "http://localhost:5113"
$creds = @{ email = "eu@exemplo.com"; password = "uma-senha-longa" } | ConvertTo-Json
$session = Invoke-RestMethod -Method Post "$base/api/auth/register" -ContentType application/json -Body $creds
$auth = @{ Authorization = "Bearer $($session.accessToken)" }

# Workspace (você é o dono) e a base usada nos outros quickstarts
$ws = Invoke-RestMethod -Method Post "$base/api/workspaces" -Headers $auth
$api = "$base/api/workspaces/$($ws.token)"
Invoke-RestMethod "$base/api/workspaces" -Headers $auth

# Convidar um usuário já cadastrado
Invoke-RestMethod -Method Post "$api/members" -Headers $auth -ContentType application/json -Body '{"email":"colega@exemplo.com"}'

# Chave de API para scripts e CI (o valor aparece só agora)
$key = Invoke-RestMethod -Method Post "$api/api-keys" -Headers $auth -ContentType application/json -Body '{"name":"ci"}'
Invoke-RestMethod "$api" -Headers @{ "X-Api-Key" = $key.key }

# Renovar a sessão
$session = Invoke-RestMethod -Method Post "$base/api/auth/refresh" -ContentType application/json -Body (@{ refreshToken = $session.refreshToken } | ConvertTo-Json)
```

Nos quickstarts 002 a 007, inclua `-Headers $auth` nas chamadas a `$api/...`. As URLs `/in/...`, `/mock/...` e `/api/inboxes/...` continuam sem login.

SignalR (`/hubs/timeline`): envie o JWT em `access_token` (query) ou a chave em `api_key`.
