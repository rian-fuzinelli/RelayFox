using Microsoft.EntityFrameworkCore;
using RelayFox.Api.Modules.Collections.Contracts;
using RelayFox.Api.Modules.Replay.Contracts;
using RelayFox.Api.Modules.Replay.Domain;
using RelayFox.Api.Modules.Requests.Contracts;
using RelayFox.Api.Modules.Webhooks.Contracts;
using RelayFox.Api.Modules.Workspaces.Contracts;
using RelayFox.Api.Shared.Messaging;
using RelayFox.Api.Shared.Pagination;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Replay.Features;

public sealed partial class ReplayHandler(
    IWorkspaceAccess workspaces,
    ICapturedEventSource events,
    IExecutionSource executions,
    IRequestDispatcher dispatcher,
    ICollectionTraversal traversal,
    RelayFoxDbContext db,
    IIntegrationEventPublisher publisher,
    TimeProvider timeProvider,
    ILogger<ReplayHandler> logger)
{
    public async Task<Result<ReplayResponse>> ReplayEventAsync(string token, EventReplayBody body, CancellationToken cancellationToken)
    {
        var workspace = await workspaces.ResolveAsync(token, cancellationToken);
        if (workspace.IsFailure)
        {
            return workspace.Error;
        }

        var captured = await events.GetAsync(body.InboxToken, body.EventId, cancellationToken);
        if (captured is null)
        {
            return ReplayErrors.SourceNotFound;
        }

        var overrides = body.Overrides ?? ReplayOverrides.None;
        var spec = ReplayBuilder.FromEvent(captured, body.TargetUrl, body.PreservePath ?? true, overrides);
        return await DispatchAsync(workspace.Value, ReplaySourceKind.Event, captured.Id, body.InboxToken, overrides, spec, body.Environment, cancellationToken);
    }

    public async Task<Result<ReplayResponse>> ReplayExecutionAsync(string token, ExecutionReplayBody body, CancellationToken cancellationToken)
    {
        var workspace = await workspaces.ResolveAsync(token, cancellationToken);
        if (workspace.IsFailure)
        {
            return workspace.Error;
        }

        var execution = await executions.GetForReplayAsync(workspace.Value.Id, body.ExecutionId, cancellationToken);
        if (execution is null)
        {
            return ReplayErrors.SourceNotFound;
        }

        var overrides = body.Overrides ?? ReplayOverrides.None;
        var spec = ReplayBuilder.FromExecution(execution, overrides);
        if (spec.IsFailure)
        {
            return spec.Error;
        }

        var environment = body.Environment ?? execution.EnvironmentName;
        return await DispatchAsync(workspace.Value, ReplaySourceKind.Execution, execution.Id, inboxToken: null, overrides, spec.Value, environment, cancellationToken);
    }

    public async Task<Result<Page<ReplayResponse>>> ListAsync(string token, PageQuery query, CancellationToken cancellationToken)
    {
        var workspace = await workspaces.ResolveAsync(token, cancellationToken);
        if (workspace.IsFailure)
        {
            return workspace.Error;
        }

        var workspaceId = workspace.Value.Id;
        var limit = query.EffectiveLimit;
        var replays = db.Set<ReplayRecord>().AsNoTracking().Where(r => r.WorkspaceId == workspaceId);
        if (KeysetCursor.TryDecode(query.Cursor, out var cursor))
        {
            replays = replays.Where(r => r.CreatedAt < cursor.Timestamp || (r.CreatedAt == cursor.Timestamp && r.Id < cursor.Id));
        }

        var page = await replays.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id).Take(limit + 1).ToListAsync(cancellationToken);
        var hasMore = page.Count > limit;
        var items = hasMore ? page[..limit] : page;
        return new Page<ReplayResponse>(
            [.. items.Select(r => r.ToResponse(token))],
            hasMore ? new KeysetCursor(items[^1].CreatedAt, items[^1].Id).Encode() : null);
    }

    public async Task<Result<ReplayResponse>> GetAsync(string token, Guid id, CancellationToken cancellationToken)
    {
        var workspace = await workspaces.ResolveAsync(token, cancellationToken);
        if (workspace.IsFailure)
        {
            return workspace.Error;
        }

        var replay = await db.Set<ReplayRecord>().AsNoTracking().SingleOrDefaultAsync(r => r.Id == id && r.WorkspaceId == workspace.Value.Id, cancellationToken);
        return replay is null ? ReplayErrors.NotFound : replay.ToResponse(token);
    }

    public async Task<Result<RunResponse>> StartRunAsync(string token, Guid collectionId, RunBody body, CancellationToken cancellationToken)
    {
        var workspace = await workspaces.ResolveAsync(token, cancellationToken);
        if (workspace.IsFailure)
        {
            return workspace.Error;
        }

        var entries = await traversal.ListRequestsAsync(workspace.Value.Id, collectionId, body.FolderId, cancellationToken);
        if (entries.IsFailure)
        {
            return entries.Error;
        }

        if (entries.Value.Count > CollectionRun.MaxItems)
        {
            return ReplayErrors.LimitExceeded("requests per run", CollectionRun.MaxItems);
        }

        var run = CollectionRun.Start(workspace.Value.Id, collectionId, body.FolderId, body.Environment, body.StopOnFailure ?? false, entries.Value.Count, timeProvider.GetUtcNow());
        db.Add(run);
        await db.SaveChangesAsync(cancellationToken);

        var stopped = false;
        var next = 0;
        try
        {
            for (; next < entries.Value.Count; next++)
            {
                var entry = entries.Value[next];
                if (run.ShouldStop)
                {
                    stopped = true;
                    break;
                }

                await RunEntryAsync(workspace.Value, run, entry, cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            stopped = true;
        }

        for (next = run.Items.Count; next < entries.Value.Count; next++)
        {
            run.RecordSkipped(entries.Value[next].SavedRequestId, entries.Value[next].Name, "not run", timeProvider.GetUtcNow());
        }

        run.Finish(stopped, timeProvider.GetUtcNow());
        await db.SaveChangesAsync(CancellationToken.None);
        await PublishAsync(
            new CollectionRunCompleted(run.Id, run.WorkspaceId, run.CollectionId, Wire(run.Status), run.Total, run.Succeeded, run.Failed, run.Skipped, run.CompletedAt!.Value,
                [.. run.Items.Where(i => i.ExecutionId is not null).Select(i => i.ExecutionId!.Value)]));
        return run.ToResponse();
    }

    public async Task<Result<Page<RunSummary>>> ListRunsAsync(string token, Guid collectionId, PageQuery query, CancellationToken cancellationToken)
    {
        var workspace = await workspaces.ResolveAsync(token, cancellationToken);
        if (workspace.IsFailure)
        {
            return workspace.Error;
        }

        var exists = await traversal.ListRequestsAsync(workspace.Value.Id, collectionId, folderId: null, cancellationToken);
        if (exists.IsFailure)
        {
            return exists.Error;
        }

        var workspaceId = workspace.Value.Id;
        var limit = query.EffectiveLimit;
        var runs = db.Set<CollectionRun>().AsNoTracking().Where(r => r.CollectionId == collectionId && r.WorkspaceId == workspaceId);
        if (KeysetCursor.TryDecode(query.Cursor, out var cursor))
        {
            runs = runs.Where(r => r.StartedAt < cursor.Timestamp || (r.StartedAt == cursor.Timestamp && r.Id < cursor.Id));
        }

        var page = await runs.OrderByDescending(r => r.StartedAt).ThenByDescending(r => r.Id).Take(limit + 1).ToListAsync(cancellationToken);
        var hasMore = page.Count > limit;
        var items = hasMore ? page[..limit] : page;
        return new Page<RunSummary>(
            [.. items.Select(r => r.ToSummary())],
            hasMore ? new KeysetCursor(items[^1].StartedAt, items[^1].Id).Encode() : null);
    }

    public async Task<Result<RunResponse>> GetRunAsync(string token, Guid runId, CancellationToken cancellationToken)
    {
        var workspace = await workspaces.ResolveAsync(token, cancellationToken);
        if (workspace.IsFailure)
        {
            return workspace.Error;
        }

        var run = await db.Set<CollectionRun>().AsNoTracking().Include(r => r.Items)
            .SingleOrDefaultAsync(r => r.Id == runId && r.WorkspaceId == workspace.Value.Id, cancellationToken);
        return run is null ? ReplayErrors.RunNotFound : run.ToResponse();
    }

    private async Task RunEntryAsync(WorkspaceRef workspace, CollectionRun run, RunEntry entry, CancellationToken cancellationToken)
    {
        if (!await traversal.ContainsAsync(run.CollectionId, entry.SavedRequestId, cancellationToken))
        {
            run.RecordSkipped(entry.SavedRequestId, entry.Name, "removed from the collection", timeProvider.GetUtcNow());
            return;
        }

        var dispatched = await dispatcher.DispatchSavedAsync(workspace, entry.SavedRequestId, run.EnvironmentName, cancellationToken);
        if (dispatched.IsSuccess)
        {
            run.RecordExecuted(entry.SavedRequestId, entry.Name, dispatched.Value, timeProvider.GetUtcNow());
        }
        else if (dispatched.Error.Type == ErrorType.NotFound && dispatched.Error.Code != "environments.not_found")
        {
            run.RecordSkipped(entry.SavedRequestId, entry.Name, dispatched.Error.Description, timeProvider.GetUtcNow());
        }
        else
        {
            run.RecordFailed(entry.SavedRequestId, entry.Name, dispatched.Error.Description, timeProvider.GetUtcNow());
        }
    }

    private async Task<Result<ReplayResponse>> DispatchAsync(
        WorkspaceRef workspace, ReplaySourceKind kind, Guid sourceId, string? inboxToken, ReplayOverrides overrides, ReplaySpec spec, string? environment, CancellationToken cancellationToken)
    {
        var dispatched = await dispatcher.DispatchAsync(workspace, spec, environment, cancellationToken);
        if (dispatched.IsFailure)
        {
            return dispatched.Error;
        }

        var replay = ReplayRecord.Record(workspace.Id, kind, sourceId, inboxToken, overrides, environment, dispatched.Value, timeProvider.GetUtcNow());
        db.Add(replay);
        await db.SaveChangesAsync(CancellationToken.None);
        await PublishAsync(new ReplayCompleted(replay.Id, replay.WorkspaceId, Wire(kind), sourceId, replay.ExecutionId, replay.Outcome, replay.StatusCode, replay.CreatedAt));
        return replay.ToResponse(workspace.Token);
    }

    private static string Wire<TEnum>(TEnum value)
        where TEnum : struct, Enum =>
        System.Text.Json.JsonNamingPolicy.SnakeCaseLower.ConvertName(value.ToString());

    private async Task PublishAsync<TEvent>(TEvent integrationEvent)
        where TEvent : notnull
    {
        try
        {
            await publisher.PublishAsync(integrationEvent, CancellationToken.None);
        }
        catch (Exception exception)
        {
            LogPublishFailed(exception, typeof(TEvent).Name);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to publish {EventName}")]
    private partial void LogPublishFailed(Exception exception, string eventName);
}
