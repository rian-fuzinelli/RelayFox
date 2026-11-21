using Microsoft.AspNetCore.SignalR;
using RelayFox.Api.Modules.Webhooks.Domain;
using RelayFox.Api.Modules.Webhooks.Features;
using RelayFox.Api.Shared.Persistence;

namespace RelayFox.Api.Modules.Webhooks.Realtime;

public sealed record EventSummaryDto(
    Guid Id,
    string InboxToken,
    DateTimeOffset ReceivedAt,
    string Method,
    string Path,
    string? ContentType,
    long SizeBytes,
    string? SourceIp);

public sealed class InboxHub(RelayFoxDbContext db, TimeProvider timeProvider) : Hub
{
    public const string Route = "/hubs/inbox";
    public const string EventCapturedMethod = "EventCaptured";

    public static string GroupFor(string token) => $"inbox:{token}";

    public async Task Subscribe(string token)
    {
        var inbox = await db.FindByTokenAsync(token, Context.ConnectionAborted);
        if (inbox.IsFailure)
        {
            throw new HubException("inbox_not_found");
        }

        if (inbox.Value.IsExpired(timeProvider))
        {
            throw new HubException("inbox_expired");
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, GroupFor(inbox.Value.Token.Value), Context.ConnectionAborted);
    }

    public Task Unsubscribe(string token) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupFor(token), Context.ConnectionAborted);
}

public interface IInboxNotifier
{
    Task NotifyEventCapturedAsync(EventSummaryDto summary, CancellationToken cancellationToken);
}

public sealed class SignalRInboxNotifier(IHubContext<InboxHub> hubContext) : IInboxNotifier
{
    public Task NotifyEventCapturedAsync(EventSummaryDto summary, CancellationToken cancellationToken) =>
        hubContext.Clients.Group(InboxHub.GroupFor(summary.InboxToken)).SendAsync(InboxHub.EventCapturedMethod, summary, cancellationToken);
}

internal static class CapturedEventSummary
{
    public static EventSummaryDto ToSummary(this CapturedEvent captured, InboxToken token) => new(
        captured.Id, token.Value, captured.ReceivedAt, captured.Method, captured.Path, captured.ContentType, captured.SizeBytes, captured.SourceIp);
}
