using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RelayFox.Api.Modules.Webhooks.Contracts;
using RelayFox.Api.Modules.Webhooks.Domain;
using RelayFox.Api.Modules.Webhooks.Options;
using RelayFox.Api.Modules.Webhooks.Realtime;
using RelayFox.Api.Shared.Http;
using RelayFox.Api.Shared.Messaging;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Webhooks.Features.CaptureWebhook;

public sealed record CaptureWebhookResponse(Guid Id);

public sealed partial class CaptureWebhookHandler(
    RelayFoxDbContext db,
    TimeProvider timeProvider,
    IOptions<WebhookInboxOptions> options,
    IIntegrationEventPublisher publisher,
    IInboxNotifier notifier,
    ILogger<CaptureWebhookHandler> logger)
{
    public async Task<Result<CaptureWebhookResponse>> HandleAsync(string token, string? subPath, HttpRequest request, CancellationToken cancellationToken)
    {
        var inbox = await db.FindByTokenAsync(token, cancellationToken);
        if (inbox.IsFailure)
        {
            return inbox.Error;
        }

        var active = inbox.Value.EnsureActive(timeProvider);
        if (active.IsFailure)
        {
            return active.Error;
        }

        var captured = await RawRequestReader.ReadAsync(request, subPath, options.Value.MaxBodyBytes, WebhookErrors.PayloadTooLarge(options.Value.MaxBodyBytes), cancellationToken);
        if (captured.IsFailure)
        {
            return captured.Error;
        }

        var webhookEvent = CapturedEvent.Capture(inbox.Value.Id, captured.Value, timeProvider.GetUtcNow());
        db.Add(webhookEvent);
        await db.SaveChangesAsync(cancellationToken);
        LogCaptured(inbox.Value.Id, webhookEvent.Id, webhookEvent.SizeBytes);

        await NotifyBestEffortAsync(inbox.Value, webhookEvent, cancellationToken);
        await PublishBestEffortAsync(inbox.Value, webhookEvent, cancellationToken);

        return new CaptureWebhookResponse(webhookEvent.Id);
    }

    private async Task NotifyBestEffortAsync(Inbox inbox, CapturedEvent webhookEvent, CancellationToken cancellationToken)
    {
        try
        {
            await notifier.NotifyEventCapturedAsync(webhookEvent.ToSummary(inbox.Token), cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogNotifyFailed(exception, webhookEvent.Id);
        }
    }

    private async Task PublishBestEffortAsync(Inbox inbox, CapturedEvent webhookEvent, CancellationToken cancellationToken)
    {
        try
        {
            var workspaceId = await db.Set<InboxLink>().AsNoTracking()
                .Where(link => link.InboxId == inbox.Id)
                .Select(link => (Guid?)link.WorkspaceId)
                .SingleOrDefaultAsync(cancellationToken);
            await publisher.PublishAsync(
                new WebhookReceived(webhookEvent.Id, inbox.Id, inbox.Token.Value, webhookEvent.Method, webhookEvent.Path, webhookEvent.SizeBytes, webhookEvent.ReceivedAt, workspaceId),
                cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogPublishFailed(exception, webhookEvent.Id);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Captured webhook {EventId} for inbox {InboxId} ({SizeBytes} bytes)")]
    private partial void LogCaptured(Guid inboxId, Guid eventId, long sizeBytes);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to publish WebhookReceived for event {EventId}")]
    private partial void LogPublishFailed(Exception exception, Guid eventId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to notify subscribers about event {EventId}")]
    private partial void LogNotifyFailed(Exception exception, Guid eventId);
}
