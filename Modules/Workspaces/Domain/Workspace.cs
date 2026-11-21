using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Workspaces.Domain;

public sealed class Workspace
{
    private Workspace(Guid id, WorkspaceToken token, DateTimeOffset createdAt)
    {
        Id = id;
        Token = token;
        CreatedAt = createdAt;
    }

    private Workspace()
    {
        Token = null!;
    }

    public Guid Id { get; private set; }

    public WorkspaceToken Token { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static Workspace Create(TimeProvider timeProvider)
    {
        var now = timeProvider.GetUtcNow();
        return new Workspace(Guid.CreateVersion7(now), WorkspaceToken.New(), now);
    }
}

public static class WorkspaceErrors
{
    public static readonly Error NotFound =
        Error.NotFound("workspaces.not_found", "No workspace exists for the given token.");
}
