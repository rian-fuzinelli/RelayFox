namespace RelayFox.Api.Modules.Requests.Domain;

public sealed class SavedRequest
{
    public const int MaxNameLength = 200;

    private SavedRequest()
    {
        Name = string.Empty;
        Spec = null!;
    }

    public Guid Id { get; private set; }

    public Guid WorkspaceId { get; private set; }

    public string Name { get; private set; }

    public HttpRequestSpec Spec { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static SavedRequest Create(Guid workspaceId, string name, HttpRequestSpec spec, TimeProvider timeProvider)
    {
        var now = timeProvider.GetUtcNow();
        return new SavedRequest
        {
            Id = Guid.CreateVersion7(now),
            WorkspaceId = workspaceId,
            Name = name,
            Spec = spec,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    public void Update(string name, HttpRequestSpec spec, TimeProvider timeProvider)
    {
        Name = name;
        Spec = spec;
        UpdatedAt = timeProvider.GetUtcNow();
    }
}
