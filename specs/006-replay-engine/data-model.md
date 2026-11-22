# Data model — 006 Replay Engine

## Replay (`replay.replays`)
| Campo | Tipo C# | Coluna | Regras |
|---|---|---|---|
| Id | `Guid` (v7) | `uuid` PK | |
| WorkspaceId | `Guid` | `uuid` | índice `(WorkspaceId, CreatedAt DESC, Id DESC)` |
| SourceKind | `ReplaySourceKind` | `varchar(16)` | `event` \| `execution` |
| SourceId | `Guid` | `uuid` | id do evento ou da execução |
| InboxToken | `string?` | `varchar(64)` | só para `event` |
| Overrides | `ReplayOverrides` | `jsonb` | edições pedidas (headers secretos não entram: só os nomes) |
| EnvironmentName | `string?` | `varchar(100)` | |
| ExecutionId | `Guid` | `uuid` | execução gerada no Requests |
| Method / Url | `string` | `varchar(16)` / `varchar(2048)` | URL mascarada |
| Outcome | `string` | `varchar(32)` | outcome da execução (`success`, `timeout`, `blocked_destination`…) |
| StatusCode | `int?` | `integer` | |
| DurationMs | `long` | `bigint` | |
| CreatedAt | `DateTimeOffset` | `timestamptz` | |

## CollectionRun (`replay.collection_runs`)
| Campo | Tipo C# | Coluna | Regras |
|---|---|---|---|
| Id | `Guid` (v7) | `uuid` PK | |
| WorkspaceId / CollectionId | `Guid` | `uuid` | índice `(CollectionId, StartedAt DESC, Id DESC)` |
| FolderId | `Guid?` | `uuid` | |
| EnvironmentName | `string?` | `varchar(100)` | |
| StopOnFailure | `bool` | `boolean` | |
| Status | `RunStatus` | `varchar(16)` | `running` \| `completed` \| `stopped` |
| Total / Succeeded / Failed / Skipped | `int` | `integer` | |
| StartedAt / CompletedAt | `DateTimeOffset` / `DateTimeOffset?` | `timestamptz` | |

## CollectionRunItem (`replay.collection_run_items`)
| Campo | Tipo C# | Coluna |
|---|---|---|
| Id | `Guid` (v7) | `uuid` PK |
| RunId | `Guid` | `uuid` FK (cascade); índice único `(RunId, Order)` |
| Order | `int` | `integer` |
| SavedRequestId / Name | `Guid` / `string` | `uuid` / `varchar(200)` |
| ExecutionId | `Guid?` | `uuid` |
| Method / Url | `string?` | mascarada |
| StatusCode | `int?` | |
| DurationMs | `long` | |
| Result | `RunItemResult` | `varchar(16)`: `success` \| `failed` \| `skipped` |
| Error | `string?` | `varchar(512)` |

## Contratos
```csharp
// Webhooks
public sealed record CapturedEventSnapshot(Guid Id, Guid InboxId, string Method, string Path, string QueryString,
    Dictionary<string, string[]> Headers, string? ContentType, byte[] Body);
Task<CapturedEventSnapshot?> GetAsync(string inboxToken, Guid eventId, CancellationToken ct);   // ICapturedEventSource

// Requests
public sealed record ReplaySpec(string Method, string Url, Dictionary<string, string[]> Headers, Dictionary<string, string[]> Query,
    byte[] Body, string BodyEncoding, string? ContentType, bool FollowRedirects, int? TimeoutMs);
public sealed record ExecutionSnapshot(Guid Id, ReplaySpec Request, ReplaySpec? Template, string? EnvironmentName);
public sealed record DispatchedExecution(Guid ExecutionId, string Method, string Url, string Outcome, int? StatusCode, long DurationMs);
Task<ExecutionSnapshot?> GetForReplayAsync(Guid workspaceId, Guid executionId, CancellationToken ct);  // IExecutionSource
Task<Result<DispatchedExecution>> DispatchAsync(WorkspaceRef workspace, ReplaySpec spec, string? environment, CancellationToken ct);
Task<Result<DispatchedExecution>> DispatchSavedAsync(WorkspaceRef workspace, Guid savedRequestId, string? environment, CancellationToken ct);

// Collections
public sealed record RunEntry(Guid SavedRequestId, string Name);
Task<Result<IReadOnlyList<RunEntry>>> ListRequestsAsync(Guid workspaceId, Guid collectionId, Guid? folderId, CancellationToken ct);

// Replay
public sealed record ReplayCompleted(Guid ReplayId, Guid WorkspaceId, string SourceKind, Guid SourceId, Guid ExecutionId,
    string Outcome, int? StatusCode, DateTimeOffset CreatedAt);
public sealed record CollectionRunCompleted(Guid RunId, Guid WorkspaceId, Guid CollectionId, string Status,
    int Total, int Succeeded, int Failed, int Skipped, DateTimeOffset CompletedAt);
```

## Notas da implementação
- A entidade se chama `ReplayRecord` no código, para não colidir com o namespace `Modules.Replay`.
- `Overrides` guarda só os **nomes** dos headers editados (os valores podem ser segredos).
- No replay de evento, `Content-Type` e `Expect` também saem da lista de headers. O content-type vai pelo campo próprio do envio.
- `ICollectionTraversal` ganhou `ContainsAsync`, usado para marcar como `skipped` um request removido da collection durante o run.
- O round-trip de persistência do run é coberto pelos testes de `GET /runs/{id}`. Não há endpoint para apagar runs, então o cascade dos itens não tem teste próprio.
