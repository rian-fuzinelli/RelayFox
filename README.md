# RelayFox

**A self-hostable lab for testing, monitoring and debugging HTTP APIs and webhooks.**

RelayFox gives every integration a public URL that captures whatever hits it. You can also build and send requests, mock APIs that don't exist yet and replay past traffic against your own machine. A real-time timeline ties it all together, and secrets stay out of the history.

[![CI](https://github.com/rian-fuzinelli/RelayFox/actions/workflows/ci.yml/badge.svg)](https://github.com/rian-fuzinelli/RelayFox/actions/workflows/ci.yml)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)
![React 19](https://img.shields.io/badge/React-19-61DAFB)
![PostgreSQL 17](https://img.shields.io/badge/PostgreSQL-17-4169E1)

---

<img width="1257" height="1277" alt="image" src="https://github.com/user-attachments/assets/cc631559-e196-450f-9cf0-ae1bd235a3e8" />


## Contents

- [Features](#features)
- [How it fits together](#how-it-fits-together)
- [Tech stack](#tech-stack)
- [Quick start](#quick-start)
- [Local development](#local-development)
- [Configuration](#configuration)
- [API overview](#api-overview)
- [Security](#security)
- [Testing and CI](#testing-and-ci)
- [Project structure](#project-structure)
- [Documentation](#documentation)
- [Contributing](#contributing)
- [License](#license)

## Features

| Module | What it does |
|---|---|
| **Webhook Inbox** | A public catch-all URL (`/in/{token}/...`) that records any method, path, query, headers, body, client IP and timestamp, byte for byte. New events stream to the browser over SignalR. Inboxes expire after 24 hours by default (up to 7 days). |
| **Request Studio** | Compose, send and save HTTP requests. Each send is recorded as an execution, with its response, timings and redirects. Outbound calls go through a hardened client with timeouts, size limits and a network allowlist. |
| **Environment Manager** | Workspace and environment variables with `{{placeholder}}` templating. Values marked as secret are encrypted at rest (ASP.NET Core Data Protection) and masked everywhere they appear. |
| **Collections** | Organise saved requests into folders and run a whole collection in sequence. Each run keeps a result for every request. |
| **Mock Server** | Rule-based mock APIs under `/mock/{token}/...`. Rules match on method, path patterns and headers, and answer with a templated status, headers and body, with an optional delay. Every call is logged. |
| **Replay Engine** | Re-send a captured webhook or a past execution to any target (typically `localhost`), unchanged or with edits, and compare the result. |
| **Timeline** | One chronological, real-time feed of everything that happened in a workspace. Causal links (*webhook → mock → replay*) let you follow an event as a chain. |
| **Workspaces & Auth** | Accounts, workspaces with owner and member roles, JWT sessions with refresh tokens, and workspace API keys for CI and automation. |
| **Data retention** | A background job that prunes expired inboxes and old executions, mock calls, replays, runs and timeline entries in small batches. |

The web app ships with a public landing page and a working playground, so visitors can try a live inbox before creating an account.

## How it fits together

```text
               ┌──────────────────────────── RelayFox API (.NET 10) ───────────────────────────┐
 Stripe,       │                                                                               │
 GitHub, …  ──►│  /in/{token}/*   Webhooks ─┐                                                  │
               │                            ├─► integration events ─► Timeline ─► SignalR ─────┼──► Browser
 Your app   ──►│  /mock/{token}/* Mocks ────┤                                     (/hubs/*)    │    (React)
               │                            │                                                  │
 Browser    ──►│  /api/*  Requests · Environments · Collections · Replay · Workspaces · Auth  │
               │                                                                               │
               └────────────┬──────────────────────────────────────────┬───────────────────────┘
                            ▼                                          ▼
                     PostgreSQL 17                              Redis 7 (optional)
               data, secrets key ring, one                    SignalR backplane for
               schema per module (EF Core)                    multi-instance deployments
```

The API is a **modular monolith** organised in **vertical slices**. Each module under `Modules/` owns its endpoints, domain, persistence (its own PostgreSQL schema) and contracts. Modules talk to each other only through published contracts and in-process integration events.

## Tech stack

**Backend**
- .NET 10, ASP.NET Core Minimal APIs
- EF Core 10 + Npgsql (PostgreSQL 17, `jsonb` columns, one schema per module)
- SignalR, with a Redis backplane when scaled out
- FluentValidation, a `Result` pattern for expected failures, and RFC 7807 ProblemDetails for errors
- Built-in rate limiting, CORS, forwarded headers and health checks

**Frontend** (`web/`)
- React 19, TypeScript, Vite, Tailwind CSS 4
- React Router 7, TanStack Query 5
- A typed API client (`openapi-fetch`) generated from the API's OpenAPI document

**Quality**
- xUnit v3 on Microsoft.Testing.Platform, with integration tests against real PostgreSQL and Redis via Testcontainers
- Vitest, Testing Library and MSW for the web app
- `TreatWarningsAsErrors`, ESLint with zero warnings, and GitHub Actions CI

## Quick start

The fastest way to run the full stack (API, PostgreSQL and Redis) is Docker Compose.

**Prerequisites:** Docker with Compose v2, and Node.js 22+ for the web app.

```bash
git clone https://github.com/rian-fuzinelli/RelayFox.git
cd RelayFox

cp .env.example .env
# Edit .env: set POSTGRES_PASSWORD and AUTH_SIGNING_KEY (32+ random characters)

docker compose up -d --build
curl http://localhost:8080/health/ready   # -> Healthy
```

Then start the web app against it:

```bash
npm --prefix web install
RELAYFOX_API=http://localhost:8080 npm --prefix web run dev   # http://localhost:5173
```

On Windows PowerShell, set the variable first: `$env:RELAYFOX_API = "http://localhost:8080"`.

Open <http://localhost:5173>, create an account and a workspace, then create an inbox and send it something:

```bash
curl -X POST "http://localhost:8080/in/<inbox-token>/stripe?test=1" \
  -H "Content-Type: application/json" \
  -d '{"type":"payment_intent.succeeded"}'
```

The event shows up in the browser immediately.

## Local development

**Prerequisites:** .NET SDK 10.0.4xx (see `global.json`), Node.js 22+, and Docker (for PostgreSQL, Redis and the integration tests).

1. **Start the dependencies.**

   ```bash
   docker run -d --name relayfox-pg -e POSTGRES_PASSWORD=<password> -p 5432:5432 postgres:17-alpine
   docker run -d --name relayfox-redis -p 6379:6379 redis:7-alpine
   ```

2. **Store the connection string as a user secret.** No passwords live in the repository.

   ```bash
   dotnet user-secrets set "ConnectionStrings:Postgres" \
     "Host=localhost;Port=5432;Database=relayfox;Username=postgres;Password=<password>"
   ```

3. **Run the API.** In `Development`, migrations are applied on startup. If `Auth:SigningKey` is not set, an ephemeral key is generated, so sessions end when the API restarts.

   ```bash
   dotnet run --launch-profile http        # http://localhost:5113, OpenAPI at /openapi/v1.json
   ```

4. **Run the web app.** The dev server proxies `/api`, `/hubs`, `/in` and `/mock` to the API.

   ```bash
   cd web
   npm install
   npm run dev                              # http://localhost:5173
   ```

`RelayFox.API.http` contains ready-made requests for the REST clients in Visual Studio, Rider and VS Code.

## Configuration

Settings follow standard ASP.NET Core configuration: `appsettings.json`, environment variables (where `:` becomes `__`, as in `ConnectionStrings__Postgres`) and, in development, user secrets.

| Setting | Required | Default | Description |
|---|---|---|---|
| `ConnectionStrings:Postgres` | yes | — | Main database (EF Core and the Data Protection key ring). |
| `ConnectionStrings:Redis` | recommended | — | SignalR backplane. Without it, real-time updates only reach clients on the same instance. |
| `Auth:SigningKey` | yes, outside Development | — | HMAC key for access tokens, 32+ characters. Rotating it signs everyone out. |
| `Webhooks:PublicBaseUrl` | yes | — | Base for the public inbox URLs the API returns. |
| `Mocks:PublicBaseUrl` | no | `Webhooks:PublicBaseUrl` | Base for the public mock URLs. |
| `Webhooks:DefaultTtlMinutes` / `MaxTtlMinutes` | no | `1440` / `10080` | Inbox lifetime. |
| `Webhooks:MaxBodyBytes` | no | `1048576` | Largest captured body (1 MB). |
| `Requests:Outbound:*` | no | see `appsettings.json` | Timeouts, redirect and size limits, network and host allowlists, and extra sensitive headers for outbound requests. |
| `Cors:AllowedOrigins` | no | empty | Origins allowed to call the API and the SignalR hubs. Empty means same-origin only. |
| `RateLimiting:Public` / `RateLimiting:Api` | no | `120` / `600` per minute | Per-IP fixed-window limits for `/in` and `/mock`, and for `/api`. |
| `Retention:*` | no | enabled, hourly | Retention windows per data type: 7 days for expired inboxes, 30 days for everything else. |
| `Database:MigrateOnStartup` | no | `false` | Apply migrations when the app starts (always on in Development). |
| `ForwardedHeaders:KnownProxies` / `KnownNetworks` | no | loopback | Trusted reverse proxies for `X-Forwarded-For` and `X-Forwarded-Proto`. |

See [docs/deploy.md](docs/deploy.md) for the full production guide.

## API overview

All management endpoints live under `/api`. In Development, the OpenAPI document is served at `/openapi/v1.json`.

| Area | Routes |
|---|---|
| Auth | `POST /api/auth/register`, `/login`, `/refresh`, `/logout` · `GET /api/me` |
| Workspaces | `/api/workspaces`, `/api/workspaces/{token}` · members · API keys |
| Inboxes | `/api/workspaces/{token}/inboxes` · `/api/inboxes/{token}/events` |
| Requests | `/api/workspaces/{token}/requests` · `executions` · `previews` |
| Environments | `/api/workspaces/{token}/environments` · `variables` |
| Collections | `/api/workspaces/{token}/collections` · folders · runs |
| Mocks | `/api/workspaces/{token}/mocks` · rules · calls |
| Replay | `/api/workspaces/{token}/replays` |
| Timeline | `/api/workspaces/{token}/timeline` · `/{entryId}/chain` |
| **Public capture** | `ANY /in/{token}/{**path}` |
| **Public mocks** | `ANY /mock/{token}/{**path}` |
| Real time | SignalR hubs at `/hubs/inbox` and `/hubs/timeline` |
| Health | `GET /health/live`, `GET /health/ready` |

Errors are returned as `application/problem+json`. Validation errors list the fields that failed.

## Security

- **No secrets in the repository.** Development credentials come from `dotnet user-secrets`. Production values come from environment variables or your platform's secret store.
- **Secrets at rest.** Secret variables are encrypted with ASP.NET Core Data Protection (the key ring is stored in PostgreSQL) and masked in responses, previews and history.
- **Sensitive headers.** In the Request Studio, `Authorization`, `Cookie`, `Proxy-Authorization`, `X-Api-Key` and any configured extras are masked before executions are stored.
- **Outbound requests.** They run through a guarded client with timeouts, response size caps, redirect limits and a network allowlist, to reduce SSRF exposure. A redirect to another origin (scheme, host or port) never carries the credentials or the configured sensitive headers.
- **Abuse limits.** Per-IP rate limiting on the public endpoints and on the API returns `429` with a ProblemDetails body.
- **CORS** is closed by default and opened only to the configured origins.

To report a vulnerability, please open a private security advisory on GitHub rather than a public issue.

## Testing and CI

```bash
# Backend: build (warnings are errors), then run the unit and integration tests.
# The integration tests start PostgreSQL and Redis containers, so Docker must be running.
dotnet build RelayFox.API.slnx
dotnet test --solution RelayFox.API.slnx

# Frontend: lint (0 warnings), typecheck, tests, then the production build
cd web
npm run check
npm run build
```

GitHub Actions runs on every pull request and on `main`:

- **Build & test:** the formatting check, the .NET build and the full test suite, with Testcontainers.
- **Docker image:** builds the production image without pushing it.
- **Web:** checks that the generated API client matches the OpenAPI document, then runs lint, typecheck, tests and the build.

A separate, manually triggered workflow publishes the image to GitHub Container Registry from `main`.

## Project structure

```text
.
├── Program.cs                 # Composition root: modules, security, health checks
├── Modules/                   # One folder per bounded context (vertical slices)
│   ├── Webhooks/              #   Contracts/ Domain/ Features/ Persistence/ Realtime/ …
│   ├── Requests/
│   ├── Environments/
│   ├── Collections/
│   ├── Mocks/
│   ├── Replay/
│   ├── Timeline/
│   ├── Workspaces/
│   └── Identity/
├── Shared/                    # Cross-cutting: Result, validation, persistence, messaging,
│                              # security, hosting, retention, templating
├── tests/
│   ├── RelayFox.UnitTests/
│   └── RelayFox.IntegrationTests/   # WebApplicationFactory + Testcontainers
├── web/                       # React front end (see web/README.md)
├── specs/                     # Feature specifications, plans and task lists (001–009)
├── docs/                      # Operational guides
├── Dockerfile                 # Multi-stage, non-root runtime image
└── docker-compose.yml         # API + PostgreSQL + Redis
```

## Documentation

- [docs/deploy.md](docs/deploy.md): production deployment, environment variables, migrations, health checks and reverse proxies
- [web/README.md](web/README.md): front-end architecture and conventions
- [`specs/`](specs/): the specification, technical plan, data model and task list behind each feature (written in Portuguese)
- [`.specify/memory/constitution.md`](.specify/memory/constitution.md): the engineering principles the codebase follows

## Contributing

1. Create a branch from `main`.
2. Keep changes inside the module you are working on. Anything another module needs goes through its contracts or integration events.
3. Check that `dotnet build` has no warnings, `dotnet test` passes, and `npm run check` passes in `web/`.
4. If you change an endpoint, run `npm --prefix web run gen:api` and commit the regenerated client.
5. Open a pull request describing what changed and how you verified it.

## License

[MIT](LICENSE)
