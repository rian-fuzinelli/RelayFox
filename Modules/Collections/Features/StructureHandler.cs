using Microsoft.EntityFrameworkCore;
using RelayFox.Api.Modules.Collections.Domain;
using RelayFox.Api.Modules.Collections.Persistence;
using RelayFox.Api.Modules.Requests.Contracts;
using RelayFox.Api.Modules.Workspaces.Contracts;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Collections.Features;

public sealed class StructureHandler(
    IWorkspaceAccess workspaces,
    CollectionTreeStore store,
    ISavedRequestCatalog catalog,
    RelayFoxDbContext db,
    TimeProvider timeProvider)
{
    public static readonly Error SavedRequestNotFound =
        Error.NotFound("requests.saved_request_not_found", "The saved request does not exist in this workspace.");

    public Task<Result<FolderResponse>> CreateFolderAsync(string token, Guid collectionId, FolderBody body, CancellationToken cancellationToken) =>
        WithTreeAsync(token, collectionId, tree =>
        {
            var folder = tree.AddFolder(body.Name, body.ParentFolderId, body.Position, timeProvider);
            return folder.IsFailure ? folder.Error : Result<FolderResponse>.Success(folder.Value.ToResponse());
        }, cancellationToken);

    public Task<Result<FolderResponse>> RenameFolderAsync(string token, Guid collectionId, Guid folderId, RenameFolderBody body, CancellationToken cancellationToken) =>
        WithTreeAsync(token, collectionId, tree =>
        {
            var renamed = tree.RenameFolder(folderId, body.Name);
            return renamed.IsFailure ? renamed.Error : Result<FolderResponse>.Success(tree.Folders.Single(f => f.Id == folderId).ToResponse());
        }, cancellationToken);

    public Task<Result<FolderResponse>> MoveFolderAsync(string token, Guid collectionId, Guid folderId, MoveFolderBody body, CancellationToken cancellationToken) =>
        WithTreeAsync(token, collectionId, tree =>
        {
            if (body.ParentFolderId is { } parent && tree.Folders.All(f => f.Id != parent))
            {
                return CollectionErrors.CrossCollectionMove;
            }

            var moved = tree.MoveFolder(folderId, body.ParentFolderId, body.Position);
            return moved.IsFailure ? moved.Error : Result<FolderResponse>.Success(tree.Folders.Single(f => f.Id == folderId).ToResponse());
        }, cancellationToken);

    public async Task<Result<PlacementResponse>> PlaceAsync(string token, Guid savedRequestId, PlacementBody body, CancellationToken cancellationToken)
    {
        var workspace = await workspaces.ResolveAsync(token, cancellationToken);
        if (workspace.IsFailure)
        {
            return workspace.Error;
        }

        var workspaceId = workspace.Value.Id;
        if ((await catalog.GetAsync(workspaceId, [savedRequestId], cancellationToken)).Count == 0)
        {
            return SavedRequestNotFound;
        }

        var current = await CurrentCollectionAsync(savedRequestId, cancellationToken);
        var opened = await store.OpenAsync(workspaceId, current is null ? [body.CollectionId] : [body.CollectionId, current.Value], cancellationToken);
        if (opened.IsFailure)
        {
            return opened.Error;
        }

        await using var session = opened.Value;
        var target = session.Tree(body.CollectionId);
        var placed = current is { } previous && previous != body.CollectionId
            ? target.AdoptRequest(session.Tree(previous).ReleaseRequest(savedRequestId)!, body.FolderId, body.Position)
            : target.PlaceRequest(savedRequestId, body.FolderId, body.Position);
        if (placed.IsFailure)
        {
            return placed.Error;
        }

        await session.CommitAsync(timeProvider, cancellationToken);
        var item = target.Items.Single(i => i.SavedRequestId == savedRequestId);
        return new PlacementResponse(body.CollectionId, item.FolderId, item.Position);
    }

    public async Task<Result<Guid>> UnplaceAsync(string token, Guid savedRequestId, CancellationToken cancellationToken)
    {
        var workspace = await workspaces.ResolveAsync(token, cancellationToken);
        if (workspace.IsFailure)
        {
            return workspace.Error;
        }

        var current = await CurrentCollectionAsync(savedRequestId, cancellationToken);
        if (current is null)
        {
            return savedRequestId;
        }

        var opened = await store.OpenAsync(workspace.Value.Id, current.Value, cancellationToken);
        if (opened.IsFailure)
        {
            return opened.Error;
        }

        await using var session = opened.Value;
        session.Tree(current.Value).RemoveRequest(savedRequestId);
        await session.CommitAsync(timeProvider, cancellationToken);
        return savedRequestId;
    }

    private Task<Guid?> CurrentCollectionAsync(Guid savedRequestId, CancellationToken cancellationToken) =>
        db.Set<CollectionItem>()
            .AsNoTracking()
            .Where(i => i.SavedRequestId == savedRequestId)
            .Select(i => (Guid?)i.CollectionId)
            .SingleOrDefaultAsync(cancellationToken);

    private async Task<Result<T>> WithTreeAsync<T>(string token, Guid collectionId, Func<CollectionTree, Result<T>> change, CancellationToken cancellationToken)
    {
        var workspace = await workspaces.ResolveAsync(token, cancellationToken);
        if (workspace.IsFailure)
        {
            return workspace.Error;
        }

        var opened = await store.OpenAsync(workspace.Value.Id, collectionId, cancellationToken);
        if (opened.IsFailure)
        {
            return opened.Error;
        }

        await using var session = opened.Value;
        var result = change(session.Tree(collectionId));
        if (result.IsSuccess)
        {
            await session.CommitAsync(timeProvider, cancellationToken);
        }

        return result;
    }
}
