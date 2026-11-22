# Data model — 007 Timeline

## TimelineEntry (`timeline.entries`)
| Campo | Tipo C# | Coluna | Regras |
|---|---|---|---|
| Id | `Guid` (v7) | `uuid` PK | |
| WorkspaceId | `Guid` | `uuid` | índices `(WorkspaceId, OccurredAt DESC, Id DESC)` e `(WorkspaceId, Kind, OccurredAt DESC, Id DESC)` |
| Kind | `EntryKind` | `varchar(16)` | `webhook` \| `execution` \| `mock_call` \| `replay` \| `run` |
| SourceId | `Guid` | `uuid` | índice único `(Kind, SourceId)` |
| ParentId | `Guid?` | `uuid` | mockServerId (mock_call), collectionId (run) |
| InboxToken | `string?` | `varchar(64)` | só `webhook`, para o link de detalhe |
| OccurredAt | `DateTimeOffset` | `timestamptz` | |
| Summary | `EntrySummary` | `jsonb` | `{ method, target, statusCode, outcome, durationMs, sizeBytes, totals }` |
| IsFailure | `bool` | `boolean` | |
| RecordedAt | `DateTimeOffset` | `timestamptz` | |

## EntryLink (`timeline.entry_links`)
| Campo | Tipo C# | Coluna |
|---|---|---|
| EntryId | `Guid` | `uuid` FK (cascade) |
| TargetKind | `EntryKind` | `varchar(16)` |
| TargetId | `Guid` | `uuid` |
| — | | PK `(EntryId, TargetKind, TargetId)`; índice `(TargetKind, TargetId)` |

## InboxLink (`webhooks.inbox_links`)
| Campo | Tipo C# | Coluna |
|---|---|---|
| InboxId | `Guid` | `uuid` PK, FK → inboxes (cascade) |
| WorkspaceId | `Guid` | `uuid`, índice |
| LinkedAt | `DateTimeOffset` | `timestamptz` |

## Contratos alterados
```csharp
// Webhooks
public sealed record WebhookReceived(Guid EventId, Guid InboxId, string InboxToken, string Method, string Path,
    long SizeBytes, DateTimeOffset ReceivedAt, Guid? WorkspaceId = null);
// Replay
public sealed record CollectionRunCompleted(Guid RunId, Guid WorkspaceId, Guid CollectionId, string Status,
    int Total, int Succeeded, int Failed, int Skipped, DateTimeOffset CompletedAt, IReadOnlyList<Guid> ExecutionIds);
```

## Notas da implementação
- `TimelineEntry.ParentId` guarda o `InboxId` nas entradas `webhook` (além do `mockServerId` e do `collectionId` previstos).
- O erro de vínculo em outro workspace fica em `InboxLinksHandler.LinkedElsewhere` (`webhooks.inbox_linked_elsewhere`), junto do slice, em vez de `WebhookErrors`.
- A ordem da listagem é por `OccurredAt` e depois por `Id`. Acontecimentos no mesmo instante (por exemplo, um run e a execução do seu último item) podem aparecer em qualquer ordem entre si.
- O recorder grava e notifica de forma síncrona dentro do publish, num escopo próprio; não há fila. Se o processo cair entre a operação e a gravação, a entrada se perde (fora de escopo: outbox).
