using Microsoft.EntityFrameworkCore;
using RelayFox.Api.Modules.Collections.Contracts;
using RelayFox.Api.Modules.Collections.Domain;
using RelayFox.Api.Shared.Persistence;

namespace RelayFox.Api.Modules.Collections;

internal sealed class CollectionPlacement(RelayFoxDbContext db) : ICollectionPlacement
{
    public Task<Placement?> GetPlacementAsync(Guid savedRequestId, CancellationToken cancellationToken) =>
        (from item in db.Set<CollectionItem>().AsNoTracking()
         where item.SavedRequestId == savedRequestId
         join collection in db.Set<Collection>() on item.CollectionId equals collection.Id
         select new Placement(collection.Id, collection.Name, item.FolderId))
        .SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, Placement>> ListPlacementsAsync(Guid workspaceId, CancellationToken cancellationToken)
    {
        var rows = await (
            from item in db.Set<CollectionItem>().AsNoTracking()
            where item.WorkspaceId == workspaceId
            join collection in db.Set<Collection>() on item.CollectionId equals collection.Id
            select new { item.SavedRequestId, CollectionId = collection.Id, collection.Name, item.FolderId })
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(row => row.SavedRequestId, row => new Placement(row.CollectionId, row.Name, row.FolderId));
    }
}
