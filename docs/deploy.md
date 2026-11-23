# Deploy do RelayFox

Guia neutro de provedor: qualquer ambiente que rode um contêiner Linux, PostgreSQL 17 e Redis 7 serve.

## Variáveis de ambiente

No .NET, `:` vira `__` em variáveis de ambiente (`ConnectionStrings:Postgres` → `ConnectionStrings__Postgres`).

| Variável | Obrigatória | Exemplo | Descrição |
|---|---|---|---|
| `ConnectionStrings__Postgres` | sim | `Host=db;Port=5432;Database=relayfox;Username=relayfox;Password=<senha>` | Banco principal (EF Core + chaves do Data Protection). |
| `ConnectionStrings__Redis` | recomendada | `redis:6379,password=<senha>,ssl=true` | Backplane do SignalR. Sem ela, os hubs funcionam só numa instância. |
| `Auth__SigningKey` | sim | 32+ caracteres aleatórios | Chave HMAC dos tokens de login (JWT). Sem ela a API não sobe fora de Development. Trocar a chave invalida as sessões abertas. |
| `Webhooks__PublicBaseUrl` | sim | `https://relayfox.example.com` | Base das URLs públicas das inboxes. |
| `Mocks__PublicBaseUrl` | não | `https://mocks.example.com` | Base das URLs dos mocks. Usa `Webhooks__PublicBaseUrl` se ausente. |
| `ASPNETCORE_ENVIRONMENT` | não | `Production` | Já é `Production` na imagem. |
| `ASPNETCORE_HTTP_PORTS` | não | `8080` | Porta HTTP dentro do contêiner (padrão da imagem: 8080). |
| `Database__MigrateOnStartup` | não | `false` | Aplica migrations ao subir (ver abaixo). Padrão `false`. |
| `ForwardedHeaders__KnownProxies__0` | não | `10.0.0.5` | IPs de proxies confiáveis (um por índice). |
| `ForwardedHeaders__KnownNetworks__0` | não | `10.0.0.0/8` | Redes (CIDR) de proxies confiáveis. |
| `Webhooks__DefaultTtlMinutes`, `Webhooks__MaxTtlMinutes`, `Webhooks__MaxBodyBytes` | não | `1440` | Limites das inboxes (padrões em `appsettings.json`). |
| `Requests__Outbound__*` | não | — | Timeouts, limites e allowlist do executor de requests (padrões em `appsettings.json`). |

Nenhum segredo vai em `appsettings.Production.json`; tudo sensível entra por variável de ambiente ou pelo gerenciador de segredos do provedor.

## Migrations

Em `Development` as migrations continuam sendo aplicadas automaticamente. Fora dele, há dois caminhos:

1. **Recomendado: passo de release.** Gere um bundle e rode antes de trocar a versão:

   ```bash
   dotnet ef migrations bundle --self-contained -r linux-x64 -o efbundle
   ./efbundle --connection "$ConnectionStrings__Postgres"
   ```

   Assim uma migration com falha não derruba as réplicas, e várias instâncias não competem pela mesma migration.

2. **Opt-in na inicialização:** `Database__MigrateOnStartup=true`. Prático para ambientes de uma instância só (e é o que o `docker-compose.yml` usa). Evite com múltiplas réplicas.

## Health checks

| Endpoint | O que verifica | Uso |
|---|---|---|
| `GET /health/live` | Só que o processo responde | Liveness probe / `HEALTHCHECK` da imagem |
| `GET /health/ready` | PostgreSQL (`CanConnect`) e Redis (`PING`, se configurado) | Readiness probe / load balancer |

Respondem `200 Healthy` ou `503 Unhealthy`, em texto puro, e ficam fora do OpenAPI.

## Imagem e docker compose

- `Dockerfile` multi-stage: SDK só no build; runtime `aspnet:10.0` como usuário não-root `app`, porta 8080 e `HEALTHCHECK` em `/health/live`.
- Stack local completa (API + `postgres:17-alpine` + `redis:7-alpine`):

  ```bash
  cp .env.example .env   # preencha POSTGRES_PASSWORD e AUTH_SIGNING_KEY
  docker compose up --build
  curl http://localhost:8080/health/ready
  ```

  O `.env` é ignorado pelo git; só o `.env.example` é versionado.

## CI

- O job `Docker image` em `.github/workflows/ci.yml` builda a imagem em todo PR (sem push).
- `.github/workflows/publish-image.yml` publica no GHCR apenas via **Run workflow** manual, a partir de `main`, usando o `GITHUB_TOKEN` embutido.

## Proxy reverso

A API lê `X-Forwarded-For` e `X-Forwarded-Proto` (necessário para gerar URLs públicas com `https` e registrar o IP real).

- Sem configuração, só proxies em loopback são confiáveis (comportamento padrão do ASP.NET Core). Se o proxy roda em outro host/contêiner, os headers são **ignorados**.
- Configure `ForwardedHeaders__KnownProxies__N` (IPs) e/ou `ForwardedHeaders__KnownNetworks__N` (CIDR) com os endereços do seu proxy/load balancer. Quando definidos, substituem o padrão de loopback.
- Não confie em `0.0.0.0/0`: qualquer cliente poderia forjar o IP de origem.
- O proxy deve terminar TLS e repassar WebSockets (`Upgrade`/`Connection`) para os hubs SignalR (`/hubs/...`).
- Com várias instâncias, configure o Redis para o backplane do SignalR.
