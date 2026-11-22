# Plano técnico — 007 Timeline

**Spec:** [spec.md](spec.md) · **Constituição:** 1.1.0 · **Data:** 2026-11-22

## Resumo
O novo módulo `Timeline` é um **consumidor** dos cinco eventos de integração que já existem: `WebhookReceived`, `RequestExecuted`, `MockCallReceived`, `ReplayCompleted` e `CollectionRunCompleted`. Para cada evento:
1. um `TimelineRecorder` grava uma `TimelineEntry`, com um resumo e os vínculos diretos;
2. a entrada é transmitida pelo `TimelineHub` (SignalR, grupo `timeline:{workspaceId}`).

A gravação é idempotente: há um índice único em `(Kind, SourceId)`. Ela também é isolada: roda num **escopo de DI próprio**, com um `DbContext` separado do da operação de origem, e engole as próprias falhas, só registrando um log (FR-013).

Mudanças em outros módulos:
- **Webhooks:** entidade `InboxLink` e endpoints para vincular, consultar e desvincular. `WebhookReceived` ganha o `WorkspaceId?` do vínculo vigente na captura.
- **Replay:** `CollectionRunCompleted` ganha `ExecutionIds` (as execuções dos itens).

## Constitution Check (antes do design)
| Princípio | Status | Observação |
|---|---|---|
| I. Stack | ✅ | SignalR com backplane Redis, já configurado. |
| II. Vertical Slices | ✅ | A Timeline só depende dos contratos de evento e do `IWorkspaceAccess`. Os detalhes continuam nos módulos de origem; a Timeline guarda só o resumo e monta os links de detalhe. |
| III. Clean Code | ✅ | |
| IV. Result Pattern | ✅ | `TimelineErrors`: EntryNotFound, InvalidRange. `WebhookErrors.InboxLinkedElsewhere` (409). |
| V. FluentValidation | ✅ | Validator da consulta (tipos válidos, `from` ≤ `to`, cursor, limite). |
| VI. Testes | ✅ | Unitários do mapeamento evento → entrada (resumo, falha, vínculos). Integração ponta a ponta com `HubConnection`. |
| VII. Gate | ✅ | |

## Estrutura de pastas
```
Modules/Webhooks/
  Domain/InboxLink.cs                      InboxId (PK), WorkspaceId, LinkedAt
  Features/InboxLinks.cs                   PUT/GET/DELETE /api/workspaces/{token}/inboxes/{inboxToken} + GET /api/workspaces/{token}/inboxes
  Contracts/WebhookReceived.cs             + Guid? WorkspaceId
Modules/Replay/Contracts/ReplayEvents.cs   CollectionRunCompleted + IReadOnlyList<Guid> ExecutionIds
Modules/Timeline/
  Domain/TimelineEntry.cs, EntryKind.cs, EntryRef.cs, TimelineErrors.cs
         EntryFactory.cs                   evento → TimelineEntry (puro, testável)
  Persistence/TimelineConfiguration.cs     timeline.entries + timeline.entry_links
  Recording/TimelineRecorder.cs            grava (escopo próprio, idempotente) e notifica
            TimelineEventHandlers.cs       5 × IIntegrationEventHandler<T> → recorder
  Realtime/TimelineHub.cs, ITimelineNotifier.cs
  Features/ListTimeline.cs, GetEntry.cs, GetChain.cs
  TimelineModule.cs
```

## Entradas e resumo
| Kind | Origem (`SourceId`) | Resumo | Falha quando | Vínculos (saída) |
|---|---|---|---|---|
| `webhook` | eventId | método, path, tamanho | nunca | — |
| `execution` | executionId | método, URL (mascarada), status, outcome, duração | outcome ≠ success ou status ≥ 400 | — |
| `mock_call` | callId (+ `mockServerId`) | método, path, status, outcome | status ≥ 400 ou outcome ≠ matched | — |
| `replay` | replayId | status, outcome | outcome ≠ success ou status ≥ 400 | `webhook`/`execution` (origem) e `execution` (gerada) |
| `run` | runId (+ `collectionId`) | status, totais | `failed > 0` | `execution` × N |

O **link de detalhe** é montado na leitura, a partir do token do workspace da requisição (o token não é gravado):
- `execution` → `/api/workspaces/{t}/executions/{id}`;
- `mock_call` → `/api/workspaces/{t}/mocks/{mockServerId}/calls/{id}`;
- `replay` → `/api/workspaces/{t}/replays/{id}`;
- `run` → `/api/workspaces/{t}/runs/{id}`;
- `webhook` → `/api/inboxes/{inboxToken}/events/{id}`. O token da inbox vem no evento e fica gravado na entrada, já que a inbox está vinculada ao workspace.

## Vínculos e cadeia
- `entry_links(EntryId, TargetKind, TargetId)`, com índice em `(TargetKind, TargetId)`, para a busca reversa.
- **Cadeia** (BFS de até 2 níveis, nos dois sentidos):
  - **saída:** os links da entrada levam às entradas cujo `(Kind, SourceId)` é o alvo;
  - **entrada:** os links que apontam para o `(Kind, SourceId)` da entrada levam às entradas que os contêm.
- Um alvo sem entrada vira um `ref` sem resumo (FR-010).
- Exemplo: o replay R tem links para o webhook W e para a execução E.
  - A cadeia de R é W, R e E.
  - A cadeia de E é R (entrada), W (2º nível) e E.

## Ordem de chegada dos eventos
O replay publica `RequestExecuted` (da execução gerada) **antes** de `ReplayCompleted`. Por isso, quando a entrada do replay é gravada, a da execução já existe. Mas a cadeia não depende da ordem: os vínculos são guardados pelo id do alvo e resolvidos na leitura.

## Consulta
- `GET /api/workspaces/{token}/timeline?kinds=execution,mock_call&from=&to=&result=failure&cursor=&limit=`
- Keyset por `(OccurredAt DESC, Id DESC)`.
- Índices `(WorkspaceId, OccurredAt DESC, Id DESC)` e `(WorkspaceId, Kind, OccurredAt DESC, Id DESC)`. `IsFailure` é uma coluna booleana, filtrada no índice principal. Isso atende o SC-002 com 10 mil entradas.

## Tempo real
- `TimelineHub` em `/hubs/timeline`: `Subscribe(workspaceToken)` resolve o workspace pelo `IWorkspaceAccess` (ou dá `HubException("workspace_not_found")`) e entra no grupo `timeline:{workspaceId}`; `Unsubscribe` sai do grupo.
- O servidor emite `EntryAdded(TimelineEntryDto)`. O DTO é o mesmo da listagem, menos o link de detalhe, porque o hub não deve repetir tokens no payload. O cliente monta o link com o token que já tem.
- O `ITimelineNotifier` abstrai o `IHubContext`.

## Erros
| Error | Código | HTTP |
|---|---|---|
| EntryNotFound | `timeline.not_found` | 404 |
| InvalidRange | validação (`from` > `to`) | 400 |
| InboxLinkedElsewhere | `webhooks.inbox_linked_elsewhere` | 409 |
| InboxNotFound | `webhooks.inbox_not_found` (existente) | 404 |

## Testes (mapeados aos FRs)
- **Unitários (`EntryFactory`):**
  - resumo e falha de cada tipo, com status de borda (399, 400);
  - vínculos do replay e do run;
  - o webhook de uma inbox sem vínculo não gera entrada.
- **Integração:**
  - cada um dos cinco tipos gera uma entrada; evento duplicado gera uma só (SC-003);
  - filtros por tipo, período e resultado; `from` > `to` → 400; paginação; isolamento;
  - inbox: vincular, consultar e desvincular; vincular a outro workspace → 409; webhook anterior ao vínculo não entra; depois de desvincular, não entra mais;
  - cadeia de um replay de webhook e de um run;
  - SignalR: o cliente inscrito recebe `EntryAdded` em até 1 s (SC-001); token inválido é recusado; um workspace não recebe as entradas do outro;
  - um segredo numa URL executada não aparece na Timeline (SC-004);
  - falha no recorder não quebra a execução (notifier que lança exceção, substituído no teste);
  - SC-002: 10 mil entradas inseridas direto no banco, p95 da listagem filtrada abaixo de 100 ms.

## SignalR
Novo `TimelineHub`, como descrito em "Tempo real". O `InboxHub` atual não muda.

## Constitution Check (depois do design)
Sem violações. Fora do módulo Timeline, mudam o Webhooks (vínculo e um campo no evento) e o Replay (um campo no evento), ambos dentro dos seus próprios módulos.

## Próximo passo
`/spec-pattern-tasks`
