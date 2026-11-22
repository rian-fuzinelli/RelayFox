# Tasks — 007 Timeline

Formato: `- [ ] Tnnn [P?] [USx] descrição — arquivo(s)`. Cada tarefa termina com `dotnet build` + `dotnet test` verdes.

## Fase 1 — Setup
- [x] T001 Criar a estrutura `Modules/Timeline/` (Domain, Persistence, Recording, Realtime, Features) e `TimelineModule.cs` com `AddTimelineModule`/`MapTimelineModule` vazios, registrados em `Program.cs`.

## Fase 2 — Contratos dos outros módulos
- [x] T002 [P] [US3] `InboxLink` (entidade + configuração em `webhooks.inbox_links`) e `WebhookErrors.InboxLinkedElsewhere` — `Modules/Webhooks/Domain/InboxLink.cs`, `Persistence/`.
- [x] T003 [US3] Endpoints de vínculo `PUT/GET/DELETE /api/workspaces/{token}/inboxes/{inboxToken}` e `GET /api/workspaces/{token}/inboxes` — `Modules/Webhooks/Features/InboxLinks.cs` + testes de integração (vincular, idempotente, 409, 404, desvincular, isolamento).
- [x] T004 [US3] `WebhookReceived` + `WorkspaceId?` preenchido com o vínculo vigente na captura — `CaptureWebhookHandler` + teste.
- [x] T005 [P] [US4] `CollectionRunCompleted` + `ExecutionIds` — `Modules/Replay/` + ajuste do teste de evento do run.

## Fase 3 — Domínio
- [x] T006 [US1] `EntryKind`, `EntryRef`, `EntrySummary`, `TimelineEntry` (+ `EntryLink`) e `TimelineErrors` — `Modules/Timeline/Domain/`.
- [x] T007 [US1] `EntryFactory`: os 5 eventos → entrada (resumo, `IsFailure` com bordas 399/400, `ParentId`, `InboxToken`, vínculos do replay e do run; webhook sem workspace → nenhuma entrada) — `Domain/EntryFactory.cs` + testes unitários.

## Fase 4 — EF Core e Migrations
- [x] T008 Configurações `timeline.entries` e `timeline.entry_links` (índice único `(Kind, SourceId)`, índices de listagem, índice do alvo) — `Persistence/TimelineConfiguration.cs`.
- [x] T009 Migration `AddTimeline` (inclui `inbox_links`) + teste de persistência (round-trip e unicidade).

## Fase 5 — Gravação
- [x] T010 [US1] `TimelineRecorder` (escopo próprio, violação de unicidade = já gravado, exceções engolidas com log) e os 5 `IIntegrationEventHandler<T>` — `Recording/` + testes de integração: cada tipo gera uma entrada; evento duplicado gera uma só (SC-003); falha no recorder não quebra a execução.

## Fase 6 — Consulta
- [x] T011 [US1] `GET /timeline` com filtros (`kinds`, `from`, `to`, `result`), cursor e `detailUrl` montado na leitura + validator — `Features/ListTimeline.cs` + testes (filtros, `from` > `to` → 400, paginação, isolamento, segredo ausente — SC-004).
- [x] T012 [US1] `GET /timeline/{entryId}` — `Features/GetEntry.cs` + teste.

## Fase 7 — Cadeia
- [x] T013 [US4] `GET /timeline/{entryId}/chain` (BFS de 2 níveis nos dois sentidos, refs sem entrada) — `Features/GetChain.cs` + testes: replay de webhook (webhook, replay, execução), a partir da execução, run com execuções, entrada sem vínculos, webhook anterior ao vínculo vira ref.

## Fase 8 — SignalR
- [x] T014 [US2] `TimelineHub` (`Subscribe`/`Unsubscribe`), `ITimelineNotifier` e emissão de `EntryAdded` pelo recorder — `Realtime/` + testes com `HubConnection`: entrega em até 1 s (SC-001), token inválido recusado, isolamento entre workspaces.

## Fase 9 — Polish
- [x] T015 Cenário ponta a ponta (vincular inbox → capturar → replay → cadeia; run), SC-002 (10 mil entradas, p95 abaixo de 100 ms), spec marcada como "Implementada" e notas no data-model.

## Totais
Setup 1 · Contratos 4 · Domínio 2 · EF 2 · Gravação 1 · Consulta 2 · Cadeia 1 · SignalR 1 · Polish 1 = **15 tarefas**.

## Paralelismo
- T002 e T005 são independentes (Webhooks × Replay).
- T006/T007 (domínio da Timeline) podem andar junto com T003/T004.
- T012 e T013 podem andar juntas depois de T011.

Próximo passo: `/spec-pattern-implement`.
