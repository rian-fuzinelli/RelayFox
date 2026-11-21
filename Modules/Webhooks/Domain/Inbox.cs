using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Webhooks.Domain;

public sealed class Inbox
{
    private Inbox(Guid id, InboxToken token, DateTimeOffset createdAt, DateTimeOffset expiresAt)
    {
        Id = id;
        Token = token;
        CreatedAt = createdAt;
        ExpiresAt = expiresAt;
    }

    private Inbox()
    {
        Token = null!;
    }

    public Guid Id { get; private set; }

    public InboxToken Token { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public static Inbox Create(TimeSpan timeToLive, TimeProvider timeProvider)
    {
        var now = timeProvider.GetUtcNow();
        return new Inbox(Guid.CreateVersion7(now), InboxToken.New(), now, now.Add(timeToLive));
    }

    public bool IsExpired(TimeProvider timeProvider) => timeProvider.GetUtcNow() >= ExpiresAt;

    public Result EnsureActive(TimeProvider timeProvider) =>
        IsExpired(timeProvider) ? WebhookErrors.InboxExpired : Result.Success();
}
