# Tasks — 001 Webhook Inbox + Event Inspector

**Fontes:** [spec.md](spec.md) · [plan.md](plan.md) · [data-model.md](data-model.md) · [contracts/](contracts/)

**Formato:** `- [ ] Txxx [P?] [USx?] descrição — caminho`. `[P]` = pode rodar em paralelo com as outras `[P]` da mesma fase. US1 = criar inbox e capturar, US2 = tempo real, US3 = inspecionar.

**Pronto (vale para toda tarefa):** o critério da tarefa é atendido **e** `dotnet build` e `dotnet test` estão verdes (constituição, princípio VII).

## Fase 1 — Setup
- [x] T001 Remover o template: Negotiate auth, FallbackPolicy e WeatherForecast; tirar o pacote `Microsoft.AspNetCore.Authentication.Negotiate` — `Program.cs`, `RelayFox.API.csproj`. *Pronto:* `dotnet run` sobe e `/openapi/v1.json` responde sem autenticação.
- [x] T002 Criar `Directory.Build.props` (net10.0, LangVersion 14, Nullable, ImplicitUsings, TreatWarningsAsErrors) e simplificar o csproj — `Directory.Build.props`, `RelayFox.API.csproj`.
- [x] T003 Criar `Directory.Packages.props` com gestão central de pacotes; migrar as versões do csproj para ele — `Directory.Packages.props`.
- [x] T004 Excluir `tests/**` e `specs/**` da compilação da API — `RelayFox.API.csproj`.
- [x] T005 Criar o projeto `RelayFox.UnitTests` (xUnit v3, Microsoft.Extensions.TimeProvider.Testing) com um teste-sentinela; adicionar à solução — `tests/RelayFox.UnitTests/`, `RelayFox.API.slnx`.
- [x] T006 Criar o projeto `RelayFox.IntegrationTests` (xUnit v3, Mvc.Testing, Testcontainers.PostgreSql, Testcontainers.Redis, SignalR.Client) com um teste-sentinela; adicionar à solução — `tests/RelayFox.IntegrationTests/`, `RelayFox.API.slnx`.
- [x] T007 Adicionar à API os pacotes Npgsql.EntityFrameworkCore.PostgreSQL, Microsoft.EntityFrameworkCore.Design, FluentValidation.DependencyInjectionExtensions e Microsoft.AspNetCore.SignalR.StackExchangeRedis; tornar o `Program` visível aos testes com `public partial class Program`. *Pronto:* a solução compila com 0 warnings.

## Fase 2 — Shared
- [x] T008 [P] Criar `ErrorType`, `Error`, `Result` e `Result<T>` (sealed/records, com implicit operators) e os testes unitários deles — `Shared/Results/`, `tests/RelayFox.UnitTests/Shared/ResultTests.cs`.
- [x] T009 Criar `ResultExtensions.ToProblem()` e `Match`, mapeando ErrorType → 400/404/409/410/413/500 com a extensão `code`; testes unitários — `Shared/Results/ResultExtensions.cs`, `tests/RelayFox.UnitTests/Shared/ResultExtensionsTests.cs`.
- [x] T010 [P] Criar `ValidationFilter<T>` (IEndpointFilter + IValidator<T> → ValidationProblem) e a extensão `WithValidation<T>()`; teste unitário com um validator fake — `Shared/Validation/`, `tests/RelayFox.UnitTests/Shared/ValidationFilterTests.cs`.
- [x] T011 [P] Criar `IIntegrationEventPublisher`, `IIntegrationEventHandler<T>` e `InProcessEventPublisher`; teste unitário de dispatch — `Shared/Messaging/`, `tests/RelayFox.UnitTests/Shared/InProcessEventPublisherTests.cs`.
- [x] T012 Criar `RelayFoxDbContext` (schema padrão `webhooks`, `ApplyConfigurationsFromAssembly`) e registrar `TimeProvider.System` — `Shared/Persistence/RelayFoxDbContext.cs`, `Program.cs`.

## Fase 3 — Domínio
- [x] T013 [P] [US1] Criar `InboxToken` (`New`, `TryParse`, regex `[A-Za-z0-9_-]{43}`) e os testes de tamanho, alfabeto, 10 mil gerações sem repetição e parse inválido — `Modules/Webhooks/Domain/InboxToken.cs`, `tests/RelayFox.UnitTests/Webhooks/InboxTokenTests.cs`.
- [x] T014 [P] [US1] Criar `WebhookErrors` (InboxNotFound, InboxExpired, PayloadTooLarge, EventNotFound) — `Modules/Webhooks/Domain/WebhookErrors.cs`.
- [x] T015 [US1] Criar `Inbox` (`Create(ttl, TimeProvider)`, `IsExpired`, `EnsureActive() → Result`) e os testes com FakeTimeProvider (antes, no limite e depois de ExpiresAt) — `Modules/Webhooks/Domain/Inbox.cs`, `tests/RelayFox.UnitTests/Webhooks/InboxTests.cs`.
- [x] T016 [US1] Criar `CapturedEvent` e `EventMetadata` (factory `Capture(...)`, `SizeBytes = Body.Length`) e os testes — `Modules/Webhooks/Domain/CapturedEvent.cs`, `tests/RelayFox.UnitTests/Webhooks/CapturedEventTests.cs`.
- [x] T017 [P] [US3] Criar `BodyFormat` e `BodyFormatDetector`, com theory cobrindo JSON, `+json`, XML, form, texto, binário, vazio, JSON inválido → Text e UTF-8 inválido → Binary — `Modules/Webhooks/Domain/BodyFormat*.cs`, `tests/RelayFox.UnitTests/Webhooks/BodyFormatDetectorTests.cs`.

## Fase 4 — EF Core e Migrations
- [x] T018 [US1] Criar `InboxConfiguration` (tabela `inboxes`, conversão do token, índice único) — `Modules/Webhooks/Persistence/InboxConfiguration.cs`.
- [x] T019 [US1] Criar `CapturedEventConfiguration` (headers, query e metadata em jsonb; body em bytea; tamanhos de coluna; FK com cascade; índice `(InboxId, ReceivedAt desc, Id desc)`) — `Modules/Webhooks/Persistence/CapturedEventConfiguration.cs`.
- [x] T020 Criar `WebhookInboxOptions` (ValidateDataAnnotations + ValidateOnStart), `AddWebhooksModule` (DbContext com Npgsql e options) e as seções do appsettings — `Modules/Webhooks/Options/`, `Modules/Webhooks/WebhooksModule.cs`, `appsettings*.json`, `Program.cs`.
- [x] T021 Gerar a migration `InitialWebhookInbox` e aplicar `MigrateAsync` no startup apenas em Development — `Shared/Persistence/Migrations/`, `Program.cs`.
- [x] T022 Criar `RelayFoxApiFactory` (PostgreSqlContainer + RedisContainer, override das connection strings, FakeTimeProvider, migrations no InitializeAsync) e a collection fixture — `tests/RelayFox.IntegrationTests/Infrastructure/`.
- [x] T023 [US1] Teste de integração de persistência: round-trip de Inbox + CapturedEvent com headers repetidos, body binário byte a byte e metadata — `tests/RelayFox.IntegrationTests/Webhooks/PersistenceTests.cs`.

## Fase 5 — Criação de inbox (US1)
- [x] T024 [US1] Criar a slice CreateInbox (Request `{ttlMinutes?}`, Response, Validator de 5 a MaxTtl, Handler, Endpoint `POST /api/inboxes` → 201 + Location) e `MapWebhooksModule` — `Modules/Webhooks/Features/CreateInbox/`, `Modules/Webhooks/WebhooksModule.cs`.
- [x] T025 [P] [US1] Testes unitários do `CreateInboxValidator` — `tests/RelayFox.UnitTests/Webhooks/CreateInboxValidatorTests.cs`.
- [x] T026 [US1] Testes de integração: 201 com corpo vazio (TTL padrão), TTL customizado, TTL inválido → 400, token persistido e URL montada com PublicBaseUrl — `tests/RelayFox.IntegrationTests/Webhooks/CreateInboxTests.cs`.

## Fase 6 — Captura de webhooks (US1)
- [x] T027 [US1] Criar `RawRequestReader`: lê o body com limite de `MaxBodyBytes` → `Result<byte[]>` (PayloadTooLarge), headers e query como `Dictionary<string,string[]>`, e a metadata — `Modules/Webhooks/Features/CaptureWebhook/RawRequestReader.cs`.
- [x] T028 [US1] Criar `CaptureWebhookHandler` (token parse → inbox → EnsureActive → leitura → gravação → `Result<Guid>`) — `Modules/Webhooks/Features/CaptureWebhook/CaptureWebhookHandler.cs`.
- [x] T029 [US1] Criar o endpoint catch-all `MapMethods("/in/{token}/{**catchAll}", 7 métodos)` (anônimo, `DisableAntiforgery`, 200 `{id}`, mapeamento Result → 404/410/413) e configurar `UseForwardedHeaders` — `Modules/Webhooks/Features/CaptureWebhook/CaptureWebhookEndpoint.cs`, `Program.cs`.
- [x] T030 [US1] Testes: theory com os 5 métodos → 200 e evento gravado; sub-rotas `/`, `/a/b/c` e query — `tests/RelayFox.IntegrationTests/Webhooks/CaptureByMethodTests.cs`.
- [x] T031 [P] [US1] Testes: theory com JSON, XML, form-urlencoded, multipart, texto e binário; body comparado byte a byte; content-type, tamanho e IP gravados; headers duplicados preservados — `tests/RelayFox.IntegrationTests/Webhooks/CaptureByContentTypeTests.cs`.
- [x] T032 [P] [US1] Testes de edge cases: 404 para token inexistente e malformado; 410 depois de avançar o FakeTimeProvider; 413 acima do limite (sem gravar nada); payload vazio → 200 com tamanho 0; 50 capturas paralelas → 50 eventos — `tests/RelayFox.IntegrationTests/Webhooks/CaptureEdgeCaseTests.cs`.
- [x] T033 [US1] Publicar `WebhookReceived` depois da gravação, em modo best-effort; teste com um handler fake registrado na factory — `Modules/Webhooks/Contracts/WebhookReceived.cs`, `CaptureWebhookHandler.cs`, `tests/RelayFox.IntegrationTests/Webhooks/WebhookReceivedTests.cs`.

## Fase 7 — Consulta de eventos (US3)
- [x] T034 [US3] Criar a slice GetInbox (`GET /api/inboxes/{token}` com isExpired e eventCount) e os testes de integração (ativa, expirada, 404) — `Modules/Webhooks/Features/GetInbox/`, `tests/RelayFox.IntegrationTests/Webhooks/GetInboxTests.cs`.
- [x] T035 [US3] Criar o cursor opaco `EventCursor` (encode/decode Base64Url de `receivedAt|id`) e os testes unitários — `Modules/Webhooks/Features/ListEvents/EventCursor.cs`, `tests/RelayFox.UnitTests/Webhooks/EventCursorTests.cs`.
- [x] T036 [US3] Criar a slice ListEvents (validator de limit e cursor; keyset desc; nextCursor) — `Modules/Webhooks/Features/ListEvents/`.
- [x] T037 [US3] Testes de integração do ListEvents: ordem do mais recente para o mais antigo, paginação de 120 eventos com limit 50 (3 páginas, sem repetição), limit/cursor inválidos → 400, 404 — `tests/RelayFox.IntegrationTests/Webhooks/ListEventsTests.cs`.
- [x] T038 [US3] Criar a slice GetEvent (detalhe, bodyFormat, body formatado com JSON indentado, bodyBase64, 404 para evento de outra inbox) — `Modules/Webhooks/Features/GetEvent/`.
- [x] T039 [US3] Testes de integração do GetEvent: theory por content-type → bodyFormat e body esperados; binário → body null; evento de outra inbox → 404 — `tests/RelayFox.IntegrationTests/Webhooks/GetEventTests.cs`.

## Fase 8 — SignalR Hub (US2)
- [x] T040 [US2] Criar `EventSummaryDto`, `IInboxNotifier` e `SignalRInboxNotifier` (via `IHubContext<InboxHub>`, grupo `inbox:{token}`) — `Modules/Webhooks/Realtime/`.
- [x] T041 [US2] Criar `InboxHub` (`Subscribe` valida a inbox → HubException `inbox_not_found`/`inbox_expired`; `Unsubscribe`), `MapHub("/hubs/inbox")` e `AddSignalR`, com backplane Redis condicional — `Modules/Webhooks/Realtime/InboxHub.cs`, `WebhooksModule.cs`.
- [x] T042 [US2] Notificar depois da gravação na captura (best-effort, com log em caso de falha) — `CaptureWebhookHandler.cs`.
- [x] T043 [US2] Testes com `HubConnection` (via `Server.CreateHandler`): o inscrito recebe `EventCaptured` em menos de 1 s; quem está inscrito em outra inbox não recebe; Subscribe em token inválido ou expirado lança erro — `tests/RelayFox.IntegrationTests/Webhooks/InboxHubTests.cs`.

## Fase 9 — Testes finais e polish
- [x] T044 Consolidar a factory: helpers `CreateInboxAsync`, `CaptureAsync` e `AdvanceTime`; reset do banco entre testes (Respawn não está na stack, então `TRUNCATE` via SQL) — `tests/RelayFox.IntegrationTests/Infrastructure/`. *Nota:* sem TRUNCATE — o isolamento é por inbox (cada teste cria a sua), porque um reset global quebraria os testes paralelos que compartilham a factory.
- [x] T045 Teste ponta a ponta: criar inbox → inscrever no hub → capturar → receber notificação → listar → abrir detalhe — `tests/RelayFox.IntegrationTests/Webhooks/EndToEndTests.cs`.
- [x] T046 [P] Logs estruturados no handler de captura (InboxId, EventId, SizeBytes) e na falha de notificação; atualizar o `RelayFox.API.http` com exemplos — `CaptureWebhookHandler.cs`, `RelayFox.API.http`.
- [x] T047 Validar o quickstart manualmente, marcar a spec como "Implementada" e conferir que todos os FRs têm teste — `quickstart.md`, `spec.md`.

## Totais
| Fase | Tarefas | `[P]` |
|---|---|---|
| 1 Setup | 7 | 0 |
| 2 Shared | 5 | 3 |
| 3 Domínio | 5 | 3 |
| 4 EF Core | 6 | 0 |
| 5 CreateInbox | 3 | 1 |
| 6 Captura | 7 | 2 |
| 7 Consulta | 6 | 0 |
| 8 SignalR | 4 | 0 |
| 9 Polish | 4 | 1 |
| **Total** | **47** | **10** |

## Paralelismo
- Fase 2: T008, T010 e T011 são independentes. T009 depende de T008.
- Fase 3: T013, T014 e T017 em paralelo. T015 usa T014; T016 vem depois de T015.
- Fase 6: T031 e T032 em paralelo depois de T030.
- As fases 7 e 8 dependem só da fase 6 e poderiam correr em paralelo, mas ambas mexem no `WebhooksModule.cs`, por isso a sequência é mantida.
