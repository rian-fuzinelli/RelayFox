# Tasks — 005 Mock Server

Formato: `- [ ] Tnnn [P?] [USx] descrição — arquivo(s)`. Cada tarefa termina com `dotnet build` + `dotnet test` verdes.

## Fase 1 — Setup
- [ ] T001 Criar a estrutura `Modules/Mocks/` (Domain, Persistence, Runtime, Features, Contracts) e `MocksModule.cs` com `AddMocksModule`/`MapMocksModule` vazios, registrados em `Program.cs`.

## Fase 2 — Shared (refactors prévios)
- [ ] T002 Mover `RawRequestReader` e `CapturedRequest` de `Modules/Webhooks/Features/CaptureWebhook` para `Shared/Http`, atualizando os usos no Webhooks (testes do 001 continuam verdes).
- [ ] T003 [P] `PlaceholderTemplate` aceita o sufixo `.*` no nome do placeholder (`{{request.path.*}}`); `VariableName()` continua estrito — `Shared/Templating/PlaceholderTemplate.cs` + testes unitários.
- [ ] T004 [P] `IVariableScopeProvider.GetPublicAsync(workspaceId, environmentName?, ct)`: só variáveis não secretas, sem decifrar, environment inexistente ignorado — `Modules/Environments/Contracts` + implementação + testes de integração.

## Fase 3 — Domínio
- [ ] T005 [US1] `MockServer` (nome normalizado, `MockToken`, `EnvironmentName`, `RulesVersion`, `Touch`) e `MockErrors` (not_found, rule_not_found, call_not_found, name_conflict, invalid_pattern, forbidden_response_header, limit_exceeded) — `Modules/Mocks/Domain/` + testes unitários.
- [ ] T006 [US1] `RoutePattern`: parse de `/orders/{id}`, `{**rest}` só no fim, contagem de literais, erros `invalid_pattern` — `Domain/RoutePattern.cs` + testes unitários.
- [ ] T007 [US1] `MockRule`, `MockConditions`, `MockResponse` (status template, headers proibidos, body/bodyEncoding, delay 0–30.000) — `Domain/` + testes unitários.
- [ ] T008 [US1] `RouteMatcher` com a ordem de especificidade (literais desc, wildcard asc, condições desc, método específico antes de ANY, priority asc, CreatedAt asc), regras desabilitadas ignoradas — `Domain/RouteMatcher.cs` + testes unitários por critério.
- [ ] T009 [US2] `ResponseRenderer`: variáveis `request.*` + escopo público, status inválido → 500 com nota, base64 sem substituição, 204/304 sem body, missingVariables — `Domain/ResponseRenderer.cs` + testes unitários.
- [ ] T010 [US3] `MockCall` + `MockCallOutcome` (matched, unmatched, payload_too_large, cancelled) — `Domain/MockCall.cs` + testes unitários.

## Fase 4 — EF Core e Migrations
- [ ] T011 Configurações `mocks.mock_servers`, `mock_rules` (complex `Response_*`, jsonb), `mock_calls` (`Request_*`, índice `(MockServerId, ReceivedAt DESC, Id DESC)`) — `Modules/Mocks/Persistence/`.
- [ ] T012 Migration `AddMocks` + teste de integração de persistência (round-trip de regra e chamada, cascade no delete).

## Fase 5 — Gestão de mocks e regras
- [ ] T013 [US1] Slices MockServers: Create/List/Get/Update/Delete + validators (409 por nome, limite) — `Features/MockServers/` + testes de integração.
- [ ] T014 [US1] Slices Rules: Create/List/Get/Update/Delete + validators (pattern, headers proibidos, delay); cada mudança incrementa `RulesVersion` — `Features/Rules/` + testes de integração.

## Fase 6 — URL pública
- [ ] T015 [US1] `CompiledRuleCache` (IMemoryCache, chave `mock-rules:{id}:{RulesVersion}`) — `Runtime/CompiledRuleCache.cs` + teste que prova invalidação após PUT.
- [ ] T016 [US1] `MockEndpoint` `/mock/{token}/{**path}` + `MockRequestHandler`: token inexistente 404 sem corpo, match → resposta + `X-RelayFox-Mock`/`-Rule`, unmatched → 404 JSON, 413 — `Runtime/` + testes de integração por método.
- [ ] T017 [US2] Templates e environment associado na resposta (path/query/header/body, variável pública; segredo nunca aparece) — testes de integração.
- [ ] T018 [US2] Atraso com `Task.Delay(delay, timeProvider, requestAborted)`; cancelamento do cliente gravado como `cancelled`/499 — testes com `FakeTimeProvider`.

## Fase 7 — Histórico de chamadas
- [ ] T019 [US3] Gravar `MockCall` em todos os outcomes (com resposta enviada, duração, notas) — `Runtime/MockRequestHandler.cs` + testes.
- [ ] T020 [US3] Slices Calls: List (keyset cursor) e Get (CallDetail com body formatado) — `Features/Calls/` + testes de integração.

## Fase 8 — Eventos
- [ ] T021 [US3] Publicar `MockCallReceived` (best-effort) após gravar — `Contracts/MockCallReceived.cs` + teste com publisher fake. (SignalR fica para a Timeline.)

## Fase 9 — Polish
- [ ] T022 Cenário ponta a ponta (criar mock → regra → chamar → histórico), teste de desempenho do SC-001 com 200 regras, quickstart validado manualmente, spec marcada como "Implementada".

## Totais
Setup 1 · Shared 3 · Domínio 6 · EF 2 · Gestão 2 · URL pública 4 · Histórico 2 · Eventos 1 · Polish 1 = **22 tarefas**.

## Paralelismo
- T003 e T004 são independentes entre si (e de T002).
- T006, T009 e T010 tocam arquivos distintos depois de T005.
- T020 pode andar junto com T021 depois de T019.

Próximo passo: `/spec-pattern-implement`.
