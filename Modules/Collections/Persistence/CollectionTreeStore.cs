using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using RelayFox.Api.Modules.Collections.Domain;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Collections.Persistence;

/// <summary>
/// A unit of work over one or more collection trees. Opening it starts a transaction and takes a
/// row lock (SELECT ... FOR UPDATE) on every involved collection, in id order, so concurrent
/// structure changes on the same collection are serialized and cross-collection moves cannot deadlock.
/// </summary>
public sealed class TreeSession(RelayFoxDbContext db, IDbContextTransaction transaction, IReadOnlyDictionary<Guid, (Collection Collection, CollectionTree Tree)> trees)
    : IAsyncDisposable
{
    private readonly HashSet<Guid> _deleted = [];

    public Collection Collection(Guid id) => trees[id].Collection;

    public CollectionTree Tree(Guid id) => trees[id].Tree;

    public void DeleteCollection(Guid id) => _deleted.Add(id);

    public async Task CommitAsync(TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        foreach (var (collection, tree) in trees.Values)
        {
            db.AddRange(tree.AddedFolders);
            db.AddRange(tree.AddedItems);
            db.RemoveRange(tree.RemovedItems);
            db.RemoveRange(tree.RemovedFolders);
            if (_deleted.Contains(collection.Id))
            {
                db.Remove(collection);
            }
            else
            {
                collection.Touch(timeProvider);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public ValueTask DisposeAsync() => transaction.DisposeAsync();
}

public sealed class CollectionTreeStore(RelayFoxDbContext db)
{
    public async Task<Result<TreeSession>> OpenAsync(Guid workspaceId, IEnumerable<Guid> collectionIds, CancellationToken cancellationToken)
    {
        var ids = collectionIds.Distinct().Order().ToArray();
        var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var trees = new Dictionary<Guid, (Collection, CollectionTree)>();
            foreach (var id in ids)
            {
                var locked = await db.Database
                    .SqlQuery<Guid>($"SELECT \"Id\" AS \"Value\" FROM collections.collections WHERE \"Id\" = {id} AND \"WorkspaceId\" = {workspaceId} FOR UPDATE")
                    .ToListAsync(cancellationToken);
                if (locked.Count == 0)
                {
                    await transaction.DisposeAsync();
                    return CollectionErrors.NotFound;
                }

                var collection = await db.Set<Collection>().SingleAsync(c => c.Id == id, cancellationToken);
                var folders = await db.Set<Folder>().Where(f => f.CollectionId == id).ToListAsync(cancellationToken);
                var items = await db.Set<CollectionItem>().Where(i => i.CollectionId == id).ToListAsync(cancellationToken);
                trees[id] = (collection, new CollectionTree(id, workspaceId, folders, items));
            }

            return new TreeSession(db, transaction, trees);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    public Task<Result<TreeSession>> OpenAsync(Guid workspaceId, Guid collectionId, CancellationToken cancellationToken) =>
        OpenAsync(workspaceId, [collectionId], cancellationToken);
}
