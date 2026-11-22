using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RelayFox.Api.Modules.Collections.Domain;
using RelayFox.Api.Shared.Persistence;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Collections;

public sealed class PersistenceTests(RelayFoxApiFactory factory)
{
    [Fact]
    public async Task Tree_round_trips_with_positions_and_parents()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var workspaceId = Guid.CreateVersion7();
        var collection = Collection.Create(workspaceId, "Payments", factory.Time);
        var tree = new CollectionTree(collection.Id, workspaceId, [], []);
        var parent = tree.AddFolder("Charges", null, null, factory.Time).Value;
        var child = tree.AddFolder("Refunds", parent.Id, null, factory.Time).Value;
        var request = Guid.CreateVersion7();
        tree.PlaceRequest(request, child.Id, null);

        await SaveAsync([collection, .. tree.AddedFolders, .. tree.AddedItems]);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RelayFoxDbContext>();
        var folders = await db.Set<Folder>().Where(f => f.CollectionId == collection.Id).ToListAsync(cancellationToken);
        var item = await db.Set<CollectionItem>().SingleAsync(i => i.SavedRequestId == request, cancellationToken);
        Assert.Equal(parent.Id, folders.Single(f => f.Name == "Refunds").ParentFolderId);
        Assert.Null(folders.Single(f => f.Name == "Charges").ParentFolderId);
        Assert.Equal(child.Id, item.FolderId);
        Assert.Equal(workspaceId, item.WorkspaceId);
    }

    [Fact]
    public async Task Root_folder_names_are_unique_because_nulls_are_not_distinct()
    {
        var collection = Collection.Create(Guid.CreateVersion7(), "Unique roots", factory.Time);
        await SaveAsync([collection, Folder.Create(collection.Id, "Same", factory.Time)]);

        await Assert.ThrowsAsync<DbUpdateException>(() => SaveAsync([Folder.Create(collection.Id, "SAME", factory.Time)]));
    }

    [Fact]
    public async Task Collection_names_are_unique_per_workspace_and_request_belongs_to_one_collection()
    {
        var workspaceId = Guid.CreateVersion7();
        var first = Collection.Create(workspaceId, "Catalog", factory.Time);
        var second = Collection.Create(workspaceId, "Other", factory.Time);
        var request = Guid.CreateVersion7();
        await SaveAsync([first, second, CollectionItem.Create(request, first.Id, workspaceId)]);

        await Assert.ThrowsAsync<DbUpdateException>(() => SaveAsync([Collection.Create(workspaceId, "catalog", factory.Time)]));
        await Assert.ThrowsAsync<DbUpdateException>(() => SaveAsync([CollectionItem.Create(request, second.Id, workspaceId)]));
        await SaveAsync([Collection.Create(Guid.CreateVersion7(), "Catalog", factory.Time)]);
    }

    private async Task SaveAsync(object[] entities)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RelayFoxDbContext>();
        db.AddRange(entities);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }
}
