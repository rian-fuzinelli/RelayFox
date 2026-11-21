using Microsoft.EntityFrameworkCore;
using RelayFox.Api.Modules.Requests.Domain;
using RelayFox.Api.Modules.Workspaces.Contracts;
using RelayFox.Api.Shared.Persistence;

namespace RelayFox.Api.Modules.Requests;

internal sealed class WorkspaceUsageCounter(RelayFoxDbContext db) : IWorkspaceUsage
{
    public async Task<WorkspaceUsage> CountAsync(Guid workspaceId, CancellationToken cancellationToken) => new(
        await db.Set<SavedRequest>().CountAsync(s => s.WorkspaceId == workspaceId, cancellationToken),
        await db.Set<RequestExecution>().CountAsync(e => e.WorkspaceId == workspaceId, cancellationToken));
}
