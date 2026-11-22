using RelayFox.Api.Modules.Collections.Domain;
using RelayFox.Api.Modules.Collections.Persistence;
using RelayFox.Api.Modules.Environments.Contracts;
using RelayFox.Api.Modules.Requests.Contracts;
using RelayFox.Api.Modules.Workspaces.Contracts;
using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Collections.Features;

public sealed class DeleteStructureHandler(
    IWorkspaceAccess workspaces,
    CollectionTreeStore store,
    ISavedRequestCatalog catalog,
    ICollectionVariables variables,
    TimeProvider timeProvider)
{
    public async Task<Result<Guid>> DeleteCollectionAsync(string token, Guid collectionId, bool deleteRequests, CancellationToken cancellationToken)
    {
        var opened = await OpenAsync(token, collectionId, cancellationToken);
        if (opened.IsFailure)
        {
            return opened.Error;
        }

        await using var session = opened.Value.Session;
        var tree = session.Tree(collectionId);
        var removedRequests = new List<Guid>();
        foreach (var root in tree.Children(null).ToList())
        {
            switch (root)
            {
                case Folder folder:
                    removedRequests.AddRange(tree.RemoveFolder(folder.Id).Value.Items.Select(item => item.SavedRequestId));
                    break;
                case CollectionItem item:
                    tree.RemoveRequest(item.SavedRequestId);
                    removedRequests.Add(item.SavedRequestId);
                    break;
            }
        }

        if (deleteRequests && removedRequests.Count > 0)
        {
            await catalog.DeleteManyAsync(opened.Value.WorkspaceId, removedRequests, cancellationToken);
        }

        await variables.DeleteAsync(collectionId, cancellationToken);
        session.DeleteCollection(collectionId);
        await session.CommitAsync(timeProvider, cancellationToken);
        return collectionId;
    }

    public async Task<Result<Guid>> DeleteFolderAsync(string token, Guid collectionId, Guid folderId, bool deleteRequests, CancellationToken cancellationToken)
    {
        var opened = await OpenAsync(token, collectionId, cancellationToken);
        if (opened.IsFailure)
        {
            return opened.Error;
        }

        await using var session = opened.Value.Session;
        var removed = session.Tree(collectionId).RemoveFolder(folderId);
        if (removed.IsFailure)
        {
            return removed.Error;
        }

        if (deleteRequests && removed.Value.Items.Count > 0)
        {
            await catalog.DeleteManyAsync(opened.Value.WorkspaceId, [.. removed.Value.Items.Select(item => item.SavedRequestId)], cancellationToken);
        }

        await session.CommitAsync(timeProvider, cancellationToken);
        return folderId;
    }

    private async Task<Result<(TreeSession Session, Guid WorkspaceId)>> OpenAsync(string token, Guid collectionId, CancellationToken cancellationToken)
    {
        var workspace = await workspaces.ResolveAsync(token, cancellationToken);
        if (workspace.IsFailure)
        {
            return workspace.Error;
        }

        var session = await store.OpenAsync(workspace.Value.Id, collectionId, cancellationToken);
        return session.IsFailure ? session.Error : (session.Value, workspace.Value.Id);
    }
}

internal static class DeleteStructureEndpoints
{
    public static void MapDeleteStructure(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapDelete("/api/workspaces/{token}/collections/{id:guid}", async (
                string token, Guid id, bool? deleteRequests, DeleteStructureHandler handler, CancellationToken ct) =>
                (await handler.DeleteCollectionAsync(token, id, deleteRequests ?? false, ct)).Match(_ => TypedResults.NoContent()))
            .WithName("DeleteCollection").WithTags("Collections")
            .Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status404NotFound);

        endpoints.MapDelete("/api/workspaces/{token}/collections/{id:guid}/folders/{folderId:guid}", async (
                string token, Guid id, Guid folderId, bool? deleteRequests, DeleteStructureHandler handler, CancellationToken ct) =>
                (await handler.DeleteFolderAsync(token, id, folderId, deleteRequests ?? false, ct)).Match(_ => TypedResults.NoContent()))
            .WithName("DeleteFolder").WithTags("Collections")
            .Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status404NotFound);
    }
}
