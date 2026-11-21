# Plano técnico — 001 Webhook Inbox + Event Inspector

**Spec:** [spec.md](spec.md) · **Constituição:** 1.0.0 · **Data:** 2026-11-21

## Resumo
A API cria inboxes com token imprevisível e captura qualquer requisição em `/in/{token}/{**catchAll}`. Os eventos são gravados no PostgreSQL (body em `bytea`; headers, query e metadados em `jsonb`) e transmitidos por SignalR para o grupo `inbox:{token}`. Quatro endpoints de leitura alimentam o Event Inspector. Cada caso de uso é uma vertical slice dentro de `Modules/Webhooks`.

## Contexto técnico
| Item | Escolha |
|---|---|
| Runtime | .NET 10 (SDK 10.0.403), C# 14 |
| Web | ASP.NET Core Minimal APIs, OpenAPI |
| Persistência | EF Core 10 + Npgsql (PostgreSQL 17) |
| Tempo real | SignalR + backplane Redis (`Microsoft.AspNetCore.SignalR.StackExchangeRedis`) |
| Validação | FluentValidation via `ValidationFilter<T>` |
| Testes | xUnit v3, Testcontainers (PostgreSQL, Redis), `WebApplicationFactory<Program>`, `Microsoft.AspNetCore.SignalR.Client` |
| Tempo | `TimeProvider` (`FakeTimeProvider` nos testes) |

## Constitution Check (antes do design)
| Princípio | Status | Observação |
|---|---|---|
| I. Stack fixa | ✅ | Só usa itens da stack. |
| II. Vertical Slices | ✅ | `Modules/Webhooks/Features/*`; `WebhookReceived` como contrato para outros módulos. |
| III. Clean Code | ⚠️→✅ | O csproj não tem `TreatWarningsAsErrors`; será adicionado via `Directory.Build.props`. |
| IV. Result Pattern | ✅ | `Result`/`Error` em `Shared/Results`. |
| V. FluentValidation | ✅ | `CreateInboxRequest` (TTL opcional) e paginação. |
| VI. Testes | ✅ | Projetos de testes unitários e de integração. |
| VII. Gate | ✅ | Cada tarefa termina com `dotnet build` + `dotnet test`. |

**Ajuste no template atual:** o `Program.cs` gerado usa `Negotiate` (Windows Auth) com `FallbackPolicy` que exige autenticação em tudo. Isso contradiz a FR-013 (sem login) e bloquearia os webhooks. O template e o `WeatherForecast` serão **removidos**.

## Estrutura de pastas
O projeto já existe na raiz deste diretório. Para evitar uma reestruturação desnecessária, ele **fica onde está** (ver [research.md](research.md#r1)).
```
RelayFox.API/                      (raiz = projeto web)
  Directory.Build.props            Nullable, TreatWarningsAsErrors, LangVersion
  Directory.Packages.props         versões centralizadas
  RelayFox.API.slnx                + projetos de teste
  RelayFox.API.csproj              exclui tests/** e specs/** da compilação
  Program.cs
  Shared/
    Results/                       Result.cs, Error.cs, ErrorType.cs, ResultExtensions.cs (→ TypedResults/ProblemDetails)
    Validation/                    ValidationFilter.cs
    Persistence/                   RelayFoxDbContext.cs, Migrations/
    Messaging/                     IIntegrationEventPublisher.cs, InProcessEventPublisher.cs
  Modules/Webhooks/
    Domain/                        Inbox.cs, CapturedEvent.cs, InboxToken.cs, WebhookErrors.cs, BodyFormat.cs
    Contracts/                     WebhookReceived.cs (evento de integração público)
    Persistence/                   InboxConfiguration.cs, CapturedEventConfiguration.cs
    Options/                       WebhookInboxOptions.cs (+ validação no startup)
    Features/
      CreateInbox/                 Endpoint, Request, Response, Validator, Handler
      CaptureWebhook/              Endpoint, Handler, RawRequestReader
      GetInbox/
      ListEvents/                  cursor-based
      GetEvent/
    Realtime/                      InboxHub.cs, IInboxNotifier.cs, SignalRInboxNotifier.cs, EventSummaryDto.cs
    WebhooksModule.cs              AddWebhooksModule / MapWebhooksModule
  tests/
    RelayFox.UnitTests/            Inbox, InboxToken, BodyFormat, validators
    RelayFox.IntegrationTests/     RelayFoxApiFactory (PostgreSqlContainer + RedisContainer), testes por slice
```

## Design por slice
- **CreateInbox** — `POST /api/inboxes` com `{ ttlMinutes? }` (validator: de 5 a `MaxTtlMinutes`). Gera o token com `InboxToken.New()` (32 bytes de `RandomNumberGenerator`, codificados em Base64Url com 43 caracteres) e define `ExpiresAt = now + ttl` via `TimeProvider`. Responde `201` com `{ token, url, expiresAt }`.
- **CaptureWebhook** — `MapMethods("/in/{token}/{**catchAll}", GET, POST, PUT, DELETE, PATCH, HEAD, OPTIONS)`. Endpoint anônimo, sem antiforgery e sem model binding do body. Passos:
  1. Busca a inbox pelo token (`NotFound` → 404; `Gone` → 410).
  2. Lê o body bruto com limite (`IHttpMaxRequestBodySizeFeature` + leitura limitada; acima do limite → `PayloadTooLarge` → 413).
  3. Monta o `CapturedEvent` (IP via `ForwardedHeaders`, headers com múltiplos valores, query e metadados como protocolo, user-agent e scheme).
  4. Grava o evento.
  5. Avisa o `IInboxNotifier` e publica `WebhookReceived`. Uma falha nessa etapa é registrada em log e **não** altera o `200`.
  6. Responde `200 OK` com o corpo `{ "id": "…" }`.
- **GetInbox** — `GET /api/inboxes/{token}` → `{ token, createdAt, expiresAt, isExpired, eventCount }`. Uma inbox expirada continua legível para inspeção.
- **ListEvents** — `GET /api/inboxes/{token}/events?cursor=&limit=` → resumos em ordem `ReceivedAt desc, Id desc`. O cursor é opaco (Base64Url de `receivedAt|id`). O limite padrão é 50 e o máximo 200.
- **GetEvent** — `GET /api/inboxes/{token}/events/{id}` → detalhe completo. Inclui `bodyFormat` (`json`/`xml`/`form`/`text`/`binary`/`empty`), `body` (texto UTF-8, ou JSON indentado se for válido) e `bodyBase64` (sempre preenchido). O evento precisa pertencer à inbox do token; caso contrário, 404.
- **Realtime** — `InboxHub` em `/hubs/inbox`. `Subscribe(token)` valida a inbox (inexistente ou expirada → `HubException`) e coloca a conexão no grupo `inbox:{token}`. `Unsubscribe(token)` tira a conexão do grupo. O servidor emite `EventCaptured(EventSummaryDto)`. O backplane Redis só é ativado se `ConnectionStrings:Redis` estiver configurada.

## Erros (Result → HTTP)
| Error | Código | HTTP |
|---|---|---|
| `WebhookErrors.InboxNotFound` | `webhooks.inbox_not_found` | 404 ProblemDetails |
| `WebhookErrors.InboxExpired` | `webhooks.inbox_expired` | 410 ProblemDetails |
| `WebhookErrors.PayloadTooLarge` | `webhooks.payload_too_large` | 413 ProblemDetails |
| `WebhookErrors.EventNotFound` | `webhooks.event_not_found` | 404 ProblemDetails |
| Validation | `validation` | 400 ValidationProblem |

## Configuração (Options)
```json
"Webhooks": { "DefaultTtlMinutes": 1440, "MaxTtlMinutes": 10080, "MaxBodyBytes": 1048576, "PublicBaseUrl": "https://localhost:7001" },
"ConnectionStrings": { "Postgres": "...", "Redis": "..." }
```

## Testes (mapeados aos FRs)
- **Unitários:** `Inbox.IsExpired` com `FakeTimeProvider`; `InboxToken` (tamanho, alfabeto URL-safe, unicidade em 10 mil gerações); `BodyFormatDetector` para cada content-type, JSON inválido e body vazio; validators.
- **Integração:**
  - criar inbox (FR-001);
  - capturar por método (theory com 5 métodos) e por content-type (JSON, XML, form, texto, binário) (FR-002, FR-003);
  - todos os metadados persistidos e body comparado byte a byte (FR-004, FR-005);
  - headers duplicados (FR-006);
  - 404, 410 (avançando o `FakeTimeProvider`) e 413 (FR-008);
  - payload vazio;
  - 50 capturas paralelas sem perda;
  - listagem ordenada e paginada, e detalhe com `bodyFormat` (FR-010 a FR-012);
  - `HubConnection` inscrito recebe `EventCaptured` e uma inscrição em outra inbox não recebe nada (FR-009);
  - publisher fake recebe `WebhookReceived` (FR-014).

## Constitution Check (depois do design)
Sem violações. A única exceção consciente: o `CaptureWebhook` não usa `ValidationFilter`, porque **qualquer** entrada é válida por definição. A validação dele se resume aos invariantes de domínio (token, expiração e tamanho), tratados via Result.

## Próximo passo
`/spec-pattern-tasks`
