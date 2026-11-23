# Quickstart — 001 Webhook Inbox

## Pré-requisitos
.NET SDK 10.0.4xx e Docker (para PostgreSQL e Redis locais e para os Testcontainers).

```powershell
docker run -d --name relayfox-pg -e POSTGRES_PASSWORD=postgres -p 5432:5432 postgres:17-alpine
docker run -d --name relayfox-redis -p 6379:6379 redis:7-alpine
dotnet run --launch-profile http
```
Em Development, as migrations são aplicadas no startup. As connection strings ficam em `appsettings.Development.json`, **sem senha**: configure a do PostgreSQL local com `dotnet user-secrets` (o `UserSecretsId` já está no `RelayFox.API.csproj`):

```powershell
dotnet user-secrets set "ConnectionStrings:Postgres" "Host=localhost;Port=5432;Database=relayfox;Username=postgres;Password=postgres"
```

Os user-secrets ficam fora do repositório (`%APPDATA%\Microsoft\UserSecrets`) e são carregados apenas em Development.

CORS (`Cors:AllowedOrigins`, vazio por padrão = sem cross-origin) e rate limiting por IP (`RateLimiting:Public` para `/in/*` e `/mock/*`, `RateLimiting:Api` para `/api/*`; 429 com ProblemDetails) são configuráveis em `appsettings.json`.

## Fluxo manual
```powershell
$inbox = Invoke-RestMethod -Method Post http://localhost:5113/api/inboxes -ContentType application/json -Body "{}"
Invoke-RestMethod -Method Post "http://localhost:5113/in/$($inbox.token)/stripe?x=1" -ContentType application/json -Body '{"ok":true}'
Invoke-RestMethod "http://localhost:5113/api/inboxes/$($inbox.token)/events"
```
O arquivo `RelayFox.API.http` traz o mesmo fluxo para o VS/Rider. `PublicBaseUrl`, em `appsettings.json`, define a URL que é devolvida na criação da inbox.

## Tempo real
Conecte-se a `/hubs/inbox` com um cliente SignalR, chame `Subscribe(token)` e escute `EventCaptured`.

## Validação (gate da constituição)
```powershell
dotnet build RelayFox.API.slnx
dotnet test --solution RelayFox.API.slnx
```
Os testes de integração precisam do Docker rodando. O runner é o Microsoft.Testing.Platform, configurado em `global.json`.
