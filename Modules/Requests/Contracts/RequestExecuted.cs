namespace RelayFox.Api.Modules.Requests.Contracts;

public sealed record RequestExecuted(
    Guid ExecutionId,
    Guid WorkspaceId,
    Guid? SavedRequestId,
    string Method,
    string Url,
    string Outcome,
    int? StatusCode,
    long DurationMs,
    DateTimeOffset StartedAt,
    string? EnvironmentName,
    Guid? CollectionId);
