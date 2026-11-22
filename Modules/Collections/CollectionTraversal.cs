using Microsoft.EntityFrameworkCore;
using RelayFox.Api.Modules.Collections.Contracts;
using RelayFox.Api.Modules.Collections.Domain;
using RelayFox.Api.Modules.Requests.Contracts;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Collections;

internal sealed class CollectionTraversal(RelayFoxDbContext db, ISavedRequestCatalog catalog) : ICollectionTraversal
{
    public async Task<Result<IReadOnlyList<RunEntry>>> ListRequestsAsync(Guid workspaceId, Guid collectionId, Guid? folderId, CancellationToken cancellationToken)
    {
        if (!await db.Set<Collection>().AnyAsync(c => c.Id == collectionId && c.WorkspaceId == workspaceId, cancellationToken))
        {
            return CollectionErrors.NotFound;
        }

        var folders = await db.Set<Folder>().AsNoTracking().Where(f => f.CollectionId == collectionId).ToListAsync(cancellationToken);
        if (folderId is not null && folders.All(f => f.Id != folderId))
        {
            return CollectionErrors.FolderNotFound;
        }

        var items = await db.Set<CollectionItem>().AsNoTracking().Where(i => i.CollectionId == collectionId).ToListAsync(cancellationToken);
        var names = await catalog.GetAsync(workspaceId, [.. items.Select(i => i.SavedRequestId)], cancellationToken);
        var foldersByParent = folders.ToLookup(f => f.ParentFolderId);
        var itemsByParent = items.ToLookup(i => i.FolderId);

        var ordered = new List<RunEntry>();
        void Walk(Guid? parentId)
        {
            var children = foldersByParent[parentId].Select(f => (f.Position, Folder: (Guid?)f.Id, Item: (CollectionItem?)null))
                .Concat(itemsByParent[parentId].Select(i => (i.Position, Folder: (Guid?)null, Item: (CollectionItem?)i)))
                .OrderBy(child => child.Position);
            foreach (var child in children)
            {
                if (child.Folder is { } id)
                {
                    Walk(id);
                }
                else if (names.TryGetValue(child.Item!.SavedRequestId, out var summary))
                {
                    ordered.Add(new RunEntry(summary.Id, summary.Name));
                }
            }
        }

        Walk(folderId);
        return ordered;
    }

    public Task<bool> ContainsAsync(Guid collectionId, Guid savedRequestId, CancellationToken cancellationToken) =>
        db.Set<CollectionItem>().AnyAsync(i => i.CollectionId == collectionId && i.SavedRequestId == savedRequestId, cancellationToken);
}
