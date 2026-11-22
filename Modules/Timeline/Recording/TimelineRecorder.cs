using Microsoft.EntityFrameworkCore;
using Npgsql;
using RelayFox.Api.Modules.Mocks.Contracts;
using RelayFox.Api.Modules.Replay.Contracts;
using RelayFox.Api.Modules.Requests.Contracts;
using RelayFox.Api.Modules.Timeline.Domain;
using RelayFox.Api.Modules.Timeline.Features;
using RelayFox.Api.Modules.Timeline.Realtime;
using RelayFox.Api.Modules.Webhooks.Contracts;
using RelayFox.Api.Shared.Messaging;
using RelayFox.Api.Shared.Persistence;

namespace RelayFox.Api.Modules.Timeline.Recording;

/// <summary>
/// Records entries in its own DI scope (so a duplicate or failure never touches the caller's DbContext)
/// and swallows its own errors (FR-013).
/// </summary>
public sealed partial class TimelineRecorder(
    IServiceScopeFactory scopes,
    ITimelineNotifier notifier,
    TimeProvider timeProvider,
    ILogger<TimelineRecorder> logger)
{
    private const string UniqueViolation = "23505";

    public async Task RecordAsync(Func<DateTimeOffset, TimelineEntry?> build)
    {
        TimelineEntry? entry = null;
        try
        {
            entry = build(timeProvider.GetUtcNow());
            if (entry is null)
            {
                return;
            }

            await using (var scope = scopes.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<RelayFoxDbContext>();
                db.Add(entry);
                try
                {
                    await db.SaveChangesAsync(CancellationToken.None);
                }
                catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: UniqueViolation })
                {
                    return;
                }
            }

            await notifier.EntryAddedAsync(entry.WorkspaceId, entry.ToDto(workspaceToken: null), CancellationToken.None);
        }
        catch (Exception exception)
        {
            LogRecordFailed(exception, entry?.Kind.ToString() ?? "unknown", entry?.SourceId);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to record timeline entry {Kind} {SourceId}")]
    private partial void LogRecordFailed(Exception exception, string kind, Guid? sourceId);
}

public sealed class TimelineEventHandlers(TimelineRecorder recorder) :
    IIntegrationEventHandler<WebhookReceived>,
    IIntegrationEventHandler<RequestExecuted>,
    IIntegrationEventHandler<MockCallReceived>,
    IIntegrationEventHandler<ReplayCompleted>,
    IIntegrationEventHandler<CollectionRunCompleted>
{
    public Task HandleAsync(WebhookReceived integrationEvent, CancellationToken cancellationToken) =>
        recorder.RecordAsync(now => EntryFactory.From(integrationEvent, now));

    public Task HandleAsync(RequestExecuted integrationEvent, CancellationToken cancellationToken) =>
        recorder.RecordAsync(now => EntryFactory.From(integrationEvent, now));

    public Task HandleAsync(MockCallReceived integrationEvent, CancellationToken cancellationToken) =>
        recorder.RecordAsync(now => EntryFactory.From(integrationEvent, now));

    public Task HandleAsync(ReplayCompleted integrationEvent, CancellationToken cancellationToken) =>
        recorder.RecordAsync(now => EntryFactory.From(integrationEvent, now));

    public Task HandleAsync(CollectionRunCompleted integrationEvent, CancellationToken cancellationToken) =>
        recorder.RecordAsync(now => EntryFactory.From(integrationEvent, now));
}
