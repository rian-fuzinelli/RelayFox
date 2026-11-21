using Microsoft.EntityFrameworkCore;
using RelayFox.Api.Modules.Collections.Domain;
using RelayFox.Api.Modules.Requests.Contracts;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Collections.Features;

public sealed record TreeNodeResponse(
    string Type,
    Guid Id,
    string Name,
    int Position,
    string? Method,
    string? Url,
    IReadOnlyList<TreeNodeResponse>? Children);

public sealed record TreeResponse(Guid Id, string Name, IReadOnlyList<TreeNodeResponse> Children);

public sealed class GetTreeHandler(CollectionsHandler collections, RelayFoxDbContext db, ISavedRequestCatalog catalog)
{
    public const string FolderType = "folder";
    public const string RequestType = "request";

    public async Task<Result<TreeResponse>> HandleAsync(string token, Guid collectionId, CancellationToken cancellationToken)
    {
        var found = await collections.FindAsync(token, collectionId, cancellationToken);
        if (found.IsFailure)
        {
            return found.Error;
        }

        var collection = found.Value;
        var folders = await db.Set<Folder>().AsNoTracking().Where(f => f.CollectionId == collectionId).ToListAsync(cancellationToken);
        var items = await db.Set<CollectionItem>().AsNoTracking().Where(i => i.CollectionId == collectionId).ToListAsync(cancellationToken);
        var summaries = await catalog.GetAsync(collection.WorkspaceId, [.. items.Select(i => i.SavedRequestId)], cancellationToken);

        var foldersByParent = folders.ToLookup(f => f.ParentFolderId);
        var itemsByParent = items.Where(i => summaries.ContainsKey(i.SavedRequestId)).ToLookup(i => i.FolderId);

        IReadOnlyList<TreeNodeResponse> Build(Guid? parentId) =>
        [
            .. foldersByParent[parentId]
                .Select(f => new TreeNodeResponse(FolderType, f.Id, f.Name, f.Position, null, null, Build(f.Id)))
                .Concat(itemsByParent[parentId].Select(i =>
                {
                    var summary = summaries[i.SavedRequestId];
                    return new TreeNodeResponse(RequestType, summary.Id, summary.Name, i.Position, summary.Method, summary.Url, null);
                }))
                .OrderBy(node => node.Position),
        ];

        return new TreeResponse(collection.Id, collection.Name, Build(null));
    }
}

internal static class GetTreeEndpoint
{
    public static void MapGetTree(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/api/workspaces/{token}/collections/{id:guid}/tree", async (string token, Guid id, GetTreeHandler handler, CancellationToken ct) =>
                (await handler.HandleAsync(token, id, ct)).Match(tree => TypedResults.Ok(tree)))
            .WithName("GetCollectionTree")
            .WithTags("Collections")
            .Produces<TreeResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);
}
