using RelayFox.Api.Modules.Requests.Contracts;

namespace RelayFox.Api.Modules.Replay.Domain;

public enum ReplaySourceKind
{
    Event,
    Execution,
}

/// <summary>What the user asked to change. Header values are not kept (they may be secrets), only their names.</summary>
public sealed record OverridesSummary(string? Method, string? Url, string[] SetHeaders, string[] RemovedHeaders, bool Query, bool Body, string? ContentType)
{
    public static OverridesSummary From(ReplayOverrides overrides) => new(
        overrides.Method,
        overrides.Url,
        [.. (IEnumerable<string>?)overrides.Headers?.Set?.Keys ?? []],
        [.. overrides.Headers?.Remove ?? []],
        overrides.Query is not null,
        overrides.Body is not null,
        overrides.ContentType);
}

public sealed class ReplayRecord
{
    private ReplayRecord()
    {
    }

    public Guid Id { get; private set; }

    public Guid WorkspaceId { get; private set; }

    public ReplaySourceKind SourceKind { get; private set; }

    public Guid SourceId { get; private set; }

    public string? InboxToken { get; private set; }

    public OverridesSummary Overrides { get; private set; } = null!;

    public string? EnvironmentName { get; private set; }

    public Guid ExecutionId { get; private set; }

    public string Method { get; private set; } = string.Empty;

    public string Url { get; private set; } = string.Empty;

    public string Outcome { get; private set; } = string.Empty;

    public int? StatusCode { get; private set; }

    public long DurationMs { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static ReplayRecord Record(
        Guid workspaceId, ReplaySourceKind kind, Guid sourceId, string? inboxToken, ReplayOverrides overrides, string? environment, DispatchedExecution execution, DateTimeOffset now) => new()
        {
            Id = Guid.CreateVersion7(now),
            WorkspaceId = workspaceId,
            SourceKind = kind,
            SourceId = sourceId,
            InboxToken = inboxToken,
            Overrides = OverridesSummary.From(overrides),
            EnvironmentName = environment,
            ExecutionId = execution.ExecutionId,
            Method = execution.Method,
            Url = execution.Url,
            Outcome = execution.Outcome,
            StatusCode = execution.StatusCode,
            DurationMs = execution.DurationMs,
            CreatedAt = now,
        };
}

public enum RunStatus
{
    Running,
    Completed,
    Stopped,
}

public enum RunItemResult
{
    Success,
    Failed,
    Skipped,
}

public sealed class CollectionRunItem
{
    public const int MaxErrorLength = 512;

    private CollectionRunItem()
    {
    }

    public Guid Id { get; private set; }

    public Guid RunId { get; private set; }

    public int Order { get; private set; }

    public Guid SavedRequestId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public Guid? ExecutionId { get; private set; }

    public string? Method { get; private set; }

    public string? Url { get; private set; }

    public int? StatusCode { get; private set; }

    public long DurationMs { get; private set; }

    public RunItemResult Result { get; private set; }

    public string? Error { get; private set; }

    internal static CollectionRunItem Create(Guid runId, int order, Guid savedRequestId, string name, RunItemResult result, DispatchedExecution? execution, string? error, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        RunId = runId,
        Order = order,
        SavedRequestId = savedRequestId,
        Name = name,
        Result = result,
        ExecutionId = execution?.ExecutionId,
        Method = execution?.Method,
        Url = execution?.Url,
        StatusCode = execution?.StatusCode,
        DurationMs = execution?.DurationMs ?? 0,
        Error = error is { Length: > MaxErrorLength } ? error[..MaxErrorLength] : error,
    };
}

public sealed class CollectionRun
{
    public const int MaxItems = 100;

    private CollectionRun()
    {
    }

    public Guid Id { get; private set; }

    public Guid WorkspaceId { get; private set; }

    public Guid CollectionId { get; private set; }

    public Guid? FolderId { get; private set; }

    public string? EnvironmentName { get; private set; }

    public bool StopOnFailure { get; private set; }

    public RunStatus Status { get; private set; }

    public int Total { get; private set; }

    public int Succeeded { get; private set; }

    public int Failed { get; private set; }

    public int Skipped { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public List<CollectionRunItem> Items { get; private set; } = [];

    public static CollectionRun Start(Guid workspaceId, Guid collectionId, Guid? folderId, string? environment, bool stopOnFailure, int total, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        WorkspaceId = workspaceId,
        CollectionId = collectionId,
        FolderId = folderId,
        EnvironmentName = environment,
        StopOnFailure = stopOnFailure,
        Status = RunStatus.Running,
        Total = total,
        StartedAt = now,
    };

    /// <summary>A dispatched request counts as failed on a send error or a status of 400 or more.</summary>
    public static bool IsFailure(DispatchedExecution execution) => execution.Outcome != "success" || execution.StatusCode >= 400;

    public CollectionRunItem RecordExecuted(Guid savedRequestId, string name, DispatchedExecution execution, DateTimeOffset now)
    {
        var failed = IsFailure(execution);
        var error = execution.Outcome != "success" ? execution.ErrorMessage ?? execution.Outcome : null;
        return Add(savedRequestId, name, failed ? RunItemResult.Failed : RunItemResult.Success, execution, error, now);
    }

    public CollectionRunItem RecordFailed(Guid savedRequestId, string name, string error, DateTimeOffset now) =>
        Add(savedRequestId, name, RunItemResult.Failed, execution: null, error, now);

    public CollectionRunItem RecordSkipped(Guid savedRequestId, string name, string? reason, DateTimeOffset now) =>
        Add(savedRequestId, name, RunItemResult.Skipped, execution: null, reason, now);

    public bool ShouldStop => StopOnFailure && Failed > 0;

    public void Finish(bool stopped, DateTimeOffset now)
    {
        Status = stopped ? RunStatus.Stopped : RunStatus.Completed;
        CompletedAt = now;
    }

    private CollectionRunItem Add(Guid savedRequestId, string name, RunItemResult result, DispatchedExecution? execution, string? error, DateTimeOffset now)
    {
        var item = CollectionRunItem.Create(Id, Items.Count, savedRequestId, name, result, execution, error, now);
        Items.Add(item);
        switch (result)
        {
            case RunItemResult.Success:
                Succeeded++;
                break;
            case RunItemResult.Failed:
                Failed++;
                break;
            default:
                Skipped++;
                break;
        }

        return item;
    }
}
