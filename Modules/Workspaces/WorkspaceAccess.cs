using Microsoft.EntityFrameworkCore;
using RelayFox.Api.Modules.Workspaces.Contracts;
using RelayFox.Api.Modules.Workspaces.Domain;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Workspaces;

internal sealed class WorkspaceAccess(RelayFoxDbContext db) : IWorkspaceAccess
{
    public async Task<Result<WorkspaceRef>> ResolveAsync(string token, CancellationToken cancellationToken)
    {
        if (!WorkspaceToken.TryParse(token, out var parsed))
        {
            return WorkspaceErrors.NotFound;
        }

        var workspace = await db.Set<Workspace>()
            .AsNoTracking()
            .Where(w => w.Token == parsed)
            .Select(w => new WorkspaceRef(w.Id, token))
            .SingleOrDefaultAsync(cancellationToken);

        return workspace is null ? WorkspaceErrors.NotFound : workspace;
    }
}
