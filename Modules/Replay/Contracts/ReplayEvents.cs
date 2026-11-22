namespace RelayFox.Api.Modules.Replay.Contracts;

public sealed record ReplayCompleted(
    Guid ReplayId,
    Guid WorkspaceId,
    string SourceKind,
    Guid SourceId,
    Guid ExecutionId,
    string Outcome,
    int? StatusCode,
    DateTimeOffset CreatedAt);

public sealed record CollectionRunCompleted(
    Guid RunId,
    Guid WorkspaceId,
    Guid CollectionId,
    string Status,
    int Total,
    int Succeeded,
    int Failed,
    int Skipped,
    DateTimeOffset CompletedAt,
    IReadOnlyList<Guid> ExecutionIds);
