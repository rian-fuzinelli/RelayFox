using Microsoft.EntityFrameworkCore;
using RelayFox.Api.Modules.Requests.Domain;
using RelayFox.Api.Modules.Workspaces.Contracts;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Requests.Features.SavedRequests;

public sealed record OwnedSavedRequest(WorkspaceRef Workspace, SavedRequest SavedRequest);

public sealed class SavedRequestStore(IWorkspaceAccess workspaces, RelayFoxDbContext db)
{
    public async Task<Result<OwnedSavedRequest>> FindAsync(string token, Guid id, CancellationToken cancellationToken)
    {
        var workspace = await workspaces.ResolveAsync(token, cancellationToken);
        if (workspace.IsFailure)
        {
            return workspace.Error;
        }

        var saved = await db.Set<SavedRequest>()
            .SingleOrDefaultAsync(s => s.Id == id && s.WorkspaceId == workspace.Value.Id, cancellationToken);

        return saved is null ? RequestErrors.SavedRequestNotFound : new OwnedSavedRequest(workspace.Value, saved);
    }
}
