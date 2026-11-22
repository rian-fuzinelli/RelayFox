using RelayFox.Api.Modules.Mocks.Contracts;
using RelayFox.Api.Modules.Replay.Contracts;
using RelayFox.Api.Modules.Requests.Contracts;
using RelayFox.Api.Modules.Webhooks.Contracts;

namespace RelayFox.Api.Modules.Timeline.Domain;

/// <summary>Turns integration events into timeline entries (pure; no I/O).</summary>
public static class EntryFactory
{
    private const string Success = "success";

    public static bool IsHttpFailure(string outcome, int? statusCode) => outcome != Success || statusCode >= 400;

    /// <summary>Null when the inbox is not linked to a workspace.</summary>
    public static TimelineEntry? From(WebhookReceived received, DateTimeOffset now) =>
        received.WorkspaceId is not { } workspaceId
            ? null
            : TimelineEntry.Create(
                workspaceId, EntryKind.Webhook, received.EventId, received.ReceivedAt,
                new EntrySummary(received.Method, received.Path, StatusCode: null, Outcome: null, DurationMs: null, SizeBytes: received.SizeBytes),
                isFailure: false, [], now, received.InboxId, received.InboxToken);

    public static TimelineEntry From(RequestExecuted executed, DateTimeOffset now) => TimelineEntry.Create(
        executed.WorkspaceId, EntryKind.Execution, executed.ExecutionId, executed.StartedAt,
        new EntrySummary(executed.Method, executed.Url, executed.StatusCode, executed.Outcome, executed.DurationMs),
        IsHttpFailure(executed.Outcome, executed.StatusCode), [], now);

    public static TimelineEntry From(MockCallReceived call, DateTimeOffset now) => TimelineEntry.Create(
        call.WorkspaceId, EntryKind.MockCall, call.CallId, call.ReceivedAt,
        new EntrySummary(call.Method, call.Path, call.Status, call.Outcome, DurationMs: null),
        call.Outcome != "matched" || call.Status >= 400, [], now, call.MockServerId);

    public static TimelineEntry From(ReplayCompleted replay, DateTimeOffset now)
    {
        var sourceKind = replay.SourceKind == "event" ? EntryKind.Webhook : EntryKind.Execution;
        return TimelineEntry.Create(
            replay.WorkspaceId, EntryKind.Replay, replay.ReplayId, replay.CreatedAt,
            new EntrySummary(Method: null, Target: null, replay.StatusCode, replay.Outcome, DurationMs: null),
            IsHttpFailure(replay.Outcome, replay.StatusCode),
            [new EntryRef(sourceKind, replay.SourceId), new EntryRef(EntryKind.Execution, replay.ExecutionId)],
            now);
    }

    public static TimelineEntry From(CollectionRunCompleted run, DateTimeOffset now) => TimelineEntry.Create(
        run.WorkspaceId, EntryKind.Run, run.RunId, run.CompletedAt,
        new EntrySummary(Method: null, Target: null, StatusCode: null, run.Status, DurationMs: null, Totals: new RunTotals(run.Total, run.Succeeded, run.Failed, run.Skipped)),
        run.Failed > 0,
        run.ExecutionIds.Select(id => new EntryRef(EntryKind.Execution, id)),
        now,
        run.CollectionId);
}
