using RelayFox.Api.Modules.Identity.Contracts;
using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Workspaces.Contracts;

public static class WorkspaceRoles
{
    public const string Owner = "owner";
    public const string Member = "member";
    public const string ApiKey = "api_key";
}

public sealed record WorkspaceRef(Guid Id, string Token, string Role = WorkspaceRoles.Member)
{
    public bool IsOwner => Role == WorkspaceRoles.Owner;
}

public interface IWorkspaceAccess
{
    /// <summary>Resolves the workspace for the current HTTP caller (JWT member or API key).</summary>
    Task<Result<WorkspaceRef>> ResolveAsync(string token, CancellationToken cancellationToken);

    /// <summary>Resolves for an explicit caller (e.g. a SignalR connection).</summary>
    Task<Result<WorkspaceRef>> ResolveAsync(string token, Caller caller, CancellationToken cancellationToken);
}

public sealed record WorkspaceUsage(int SavedRequests, int Executions);

public interface IWorkspaceUsage
{
    Task<WorkspaceUsage> CountAsync(Guid workspaceId, CancellationToken cancellationToken);
}
