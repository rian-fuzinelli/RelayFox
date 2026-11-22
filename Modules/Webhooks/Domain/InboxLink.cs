namespace RelayFox.Api.Modules.Webhooks.Domain;

/// <summary>Attaches an inbox to a workspace so its webhooks show up in that workspace's timeline.</summary>
public sealed class InboxLink
{
    private InboxLink()
    {
    }

    public Guid InboxId { get; private set; }

    public Guid WorkspaceId { get; private set; }

    public DateTimeOffset LinkedAt { get; private set; }

    public static InboxLink Create(Guid inboxId, Guid workspaceId, TimeProvider timeProvider) => new()
    {
        InboxId = inboxId,
        WorkspaceId = workspaceId,
        LinkedAt = timeProvider.GetUtcNow(),
    };
}
