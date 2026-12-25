# Deploying RelayFox

This guide is provider-neutral: any platform that runs a Linux container alongside PostgreSQL 17 and Redis 7 will work.

## Environment variables

In .NET, `:` becomes `__` in environment variable names (`ConnectionStrings:Postgres` → `ConnectionStrings__Postgres`).

| Variable | Required | Example | Description |
|---|---|---|---|
| `ConnectionStrings__Postgres` | yes | `Host=db;Port=5432;Database=relayfox;Username=relayfox;Password=<password>` | Main database (EF Core and the Data Protection key ring). |
| `ConnectionStrings__Redis` | recommended | `redis:6379,password=<password>,ssl=true` | SignalR backplane. Without it, the hubs only work on a single instance. |
| `Auth__SigningKey` | yes | 32+ random characters | HMAC key for login tokens (JWT). The API refuses to start without it outside Development. Changing it ends all open sessions. |
| `Webhooks__PublicBaseUrl` | yes | `https://relayfox.example.com` | Base of the public inbox URLs. |
| `Mocks__PublicBaseUrl` | no | `https://mocks.example.com` | Base of the mock URLs. Falls back to `Webhooks__PublicBaseUrl`. |
| `Cors__AllowedOrigins__0` | no | `https://app.example.com` | Origins allowed to call the API and hubs (one per index). Empty means same-origin only. |
| `RateLimiting__Public__PermitLimit`, `RateLimiting__Api__PermitLimit` | no | `120`, `600` | Per-IP requests per window for `/in` + `/mock` and for `/api`. |
| `ASPNETCORE_ENVIRONMENT` | no | `Production` | Already `Production` in the image. |
| `ASPNETCORE_HTTP_PORTS` | no | `8080` | HTTP port inside the container (image default: 8080). |
| `Database__MigrateOnStartup` | no | `false` | Apply migrations at startup (see below). Defaults to `false`. |
| `ForwardedHeaders__KnownProxies__0` | no | `10.0.0.5` | Trusted proxy IPs (one per index). |
| `ForwardedHeaders__KnownNetworks__0` | no | `10.0.0.0/8` | Trusted proxy networks (CIDR). |
| `Retention__*` | no | `Retention__TimelineDays=30` | Data retention windows and schedule (see `specs/009-retention/notes.md`). |
| `Webhooks__DefaultTtlMinutes`, `Webhooks__MaxTtlMinutes`, `Webhooks__MaxBodyBytes` | no | `1440` | Inbox limits (defaults in `appsettings.json`). |
| `Requests__Outbound__*` | no | — | Timeouts, limits and allowlist for the request executor (defaults in `appsettings.json`). |

No secrets go into `appsettings.Production.json`: everything sensitive comes from environment variables or your provider's secret manager.

## Migrations

In `Development`, migrations are still applied automatically. Elsewhere there are two options:

1. **Recommended: a release step.** Build a bundle and run it before switching versions:

   ```bash
   dotnet ef migrations bundle --self-contained -r linux-x64 -o efbundle
   ./efbundle --connection "$ConnectionStrings__Postgres"
   ```

   A failing migration then cannot take down running replicas, and multiple instances never race to apply the same migration.

2. **Opt-in at startup:** `Database__MigrateOnStartup=true`. Convenient for single-instance environments (it is what `docker-compose.yml` uses). Avoid it with multiple replicas.

## Health checks

| Endpoint | Checks | Use |
|---|---|---|
| `GET /health/live` | Only that the process responds | Liveness probe / the image's `HEALTHCHECK` |
| `GET /health/ready` | PostgreSQL (`CanConnect`) and Redis (`PING`, when configured) | Readiness probe / load balancer |

Both answer `200 Healthy` or `503 Unhealthy` as plain text and are excluded from the OpenAPI document.

## Image and Docker Compose

- Multi-stage `Dockerfile`: the SDK is used only at build time; the runtime is `aspnet:10.0`, running as the non-root `app` user on port 8080, with a `HEALTHCHECK` on `/health/live`.
- Full local stack (API + `postgres:17-alpine` + `redis:7-alpine`):

  ```bash
  cp .env.example .env   # fill in POSTGRES_PASSWORD and AUTH_SIGNING_KEY
  docker compose up --build
  curl http://localhost:8080/health/ready
  ```

  `.env` is ignored by git; only `.env.example` is committed.

## CI

- The `Docker image` job in `.github/workflows/ci.yml` builds the image on every pull request (without pushing).
- `.github/workflows/publish-image.yml` publishes to GHCR only through a manual **Run workflow** from `main`, using the built-in `GITHUB_TOKEN`.

## Reverse proxy

The API reads `X-Forwarded-For` and `X-Forwarded-Proto`. It needs them to build public `https` URLs and to record the real client IP, which rate limiting also uses.

- Without configuration, only loopback proxies are trusted (the ASP.NET Core default). If your proxy runs on another host or container, the headers are **ignored**.
- Set `ForwardedHeaders__KnownProxies__N` (IPs) and/or `ForwardedHeaders__KnownNetworks__N` (CIDR) to your proxy or load balancer addresses. When set, they replace the loopback default.
- Never trust `0.0.0.0/0`: any client could then forge its source IP.
- The proxy must terminate TLS and forward WebSockets (`Upgrade`/`Connection`) to the SignalR hubs (`/hubs/...`).
- With several instances, configure Redis as the SignalR backplane.

## Render

`render.yaml` is a Blueprint that creates the API (built from the `Dockerfile`) and a Key Value (Redis) instance on the free plan. The database is hosted elsewhere, because the free Render PostgreSQL expires after 30 days. [Neon](https://neon.com) has a free plan that does not expire.

1. Create a PostgreSQL database and copy its **direct** (not pooled) `postgresql://` URL. Migrations run at startup and need a direct connection.
2. Render → **New** → **Blueprint**, connect GitHub and pick this repository.
3. Paste the URL as `DATABASE_URL` when asked, or later under **Environment**. `Auth__SigningKey` is generated by Render and `REDIS_URL` is wired automatically (the API converts both URLs into `ConnectionStrings__Postgres` and `ConnectionStrings__Redis`).
4. If the service URL is not `https://relayfox-api.onrender.com`, update `Webhooks__PublicBaseUrl`.
5. Check `https://<service>.onrender.com/health/ready`.

Free plan caveats: the service sleeps after 15 minutes idle (the first request takes ~30–60 s).

To host the web on GitHub Pages, set the repository variable `VITE_API_URL` to the service URL and run the **Deploy web to Pages** workflow.
