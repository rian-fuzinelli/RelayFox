namespace RelayFox.Api.Modules.Webhooks.Contracts;

public sealed record WebhookReceived(
    Guid EventId,
    Guid InboxId,
    string InboxToken,
    string Method,
    string Path,
    long SizeBytes,
    DateTimeOffset ReceivedAt,
    Guid? WorkspaceId = null);
