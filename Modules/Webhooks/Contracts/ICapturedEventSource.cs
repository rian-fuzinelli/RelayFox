namespace RelayFox.Api.Modules.Webhooks.Contracts;

public sealed record CapturedEventSnapshot(
    Guid Id,
    Guid InboxId,
    string Method,
    string Path,
    string QueryString,
    Dictionary<string, string[]> Headers,
    string? ContentType,
    byte[] Body);

public interface ICapturedEventSource
{
    /// <summary>The event, if the inbox token is right. Expiration only stops new captures, so it is ignored here.</summary>
    Task<CapturedEventSnapshot?> GetAsync(string inboxToken, Guid eventId, CancellationToken cancellationToken);
}
