using RelayFox.Api.Modules.Requests.Domain;
using RelayFox.Api.Modules.Workspaces.Contracts;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Requests.Features.SavedRequests;

public sealed class CreateSavedRequestHandler(IWorkspaceAccess workspaces, RelayFoxDbContext db, TimeProvider timeProvider)
{
    public async Task<Result<SavedRequestResponse>> HandleAsync(string token, SaveRequestBody body, CancellationToken cancellationToken)
    {
        var workspace = await workspaces.ResolveAsync(token, cancellationToken);
        if (workspace.IsFailure)
        {
            return workspace.Error;
        }

        var saved = SavedRequest.Create(workspace.Value.Id, body.Name, body.ToDefinition().ToSpec(), timeProvider);
        db.Add(saved);
        await db.SaveChangesAsync(cancellationToken);
        return saved.ToResponse();
    }
}

public sealed class UpdateSavedRequestHandler(SavedRequestStore store, RelayFoxDbContext db, TimeProvider timeProvider)
{
    public async Task<Result<SavedRequestResponse>> HandleAsync(string token, Guid id, SaveRequestBody body, CancellationToken cancellationToken)
    {
        var owned = await store.FindAsync(token, id, cancellationToken);
        if (owned.IsFailure)
        {
            return owned.Error;
        }

        owned.Value.SavedRequest.Update(body.Name, body.ToDefinition().ToSpec(), timeProvider);
        await db.SaveChangesAsync(cancellationToken);
        return owned.Value.SavedRequest.ToResponse();
    }
}
