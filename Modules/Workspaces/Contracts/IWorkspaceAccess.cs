using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Workspaces.Contracts;

public sealed record WorkspaceRef(Guid Id, string Token);

public interface IWorkspaceAccess
{
    Task<Result<WorkspaceRef>> ResolveAsync(string token, CancellationToken cancellationToken);
}

public sealed record WorkspaceUsage(int SavedRequests, int Executions);

public interface IWorkspaceUsage
{
    Task<WorkspaceUsage> CountAsync(Guid workspaceId, CancellationToken cancellationToken);
}
