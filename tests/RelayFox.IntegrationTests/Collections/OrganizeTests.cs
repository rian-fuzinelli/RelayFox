using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RelayFox.Api.Modules.Collections.Domain;
using RelayFox.Api.Modules.Collections.Features;
using RelayFox.Api.Shared.Persistence;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Collections;

public sealed class OrganizeTests(RelayFoxApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Collection_crud_with_counts_and_case_insensitive_conflicts()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var workspace = await _client.CreateWorkspaceAsync();
        var payments = await _client.CreateCollectionAsync(workspace.Token, "Payments");
        await _client.CreateCollectionAsync(workspace.Token, "Catalog");
        await _client.CreateFolderAsync(workspace.Token, payments.Id, "Charges");
        var saved = await _client.SaveRequestAsync(workspace.Token, "Create charge");
        await _client.PlaceAsync(workspace.Token, saved.Id, payments.Id);

        var duplicate = await _client.PostAsJsonAsync($"/api/workspaces/{workspace.Token}/collections", new CollectionBody("PAYMENTS"), cancellationToken);
        var renameConflict = await _client.PutAsJsonAsync($"/api/workspaces/{workspace.Token}/collections/{payments.Id}", new CollectionBody("catalog"), cancellationToken);
        var renamed = await _client.PutAsJsonAsync($"/api/workspaces/{workspace.Token}/collections/{payments.Id}", new CollectionBody("Pagamentos"), cancellationToken);
        var list = await _client.GetFromJsonAsync<CollectionList>($"/api/workspaces/{workspace.Token}/collections", cancellationToken);

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, renameConflict.StatusCode);
        Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);
        Assert.Equal(["Catalog", "Pagamentos"], list!.Items.Select(i => i.Name));
        var summary = list.Items.Single(i => i.Name == "Pagamentos");
        Assert.Equal(1, summary.RequestCount);
        Assert.Equal(1, summary.FolderCount);
    }

    [Fact]
    public async Task Folders_respect_sibling_names_and_max_depth()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var collection = await _client.CreateCollectionAsync(workspace.Token, "Deep");
        Guid? parent = null;
        for (var level = 1; level <= CollectionTree.MaxDepth; level++)
        {
            parent = (await _client.CreateFolderAsync(workspace.Token, collection.Id, $"level{level}", parent)).Id;
        }

        var tooDeep = await _client.PostAsJsonAsync(
            $"/api/workspaces/{workspace.Token}/collections/{collection.Id}/folders", new FolderBody("level6", parent, null), TestContext.Current.CancellationToken);
        var sibling = await _client.PostAsJsonAsync(
            $"/api/workspaces/{workspace.Token}/collections/{collection.Id}/folders", new FolderBody("LEVEL1", null, null), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, tooDeep.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, sibling.StatusCode);
    }

    [Fact]
    public async Task Placement_orders_moves_between_collections_and_unassigns()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var workspace = await _client.CreateWorkspaceAsync();
        var first = await _client.CreateCollectionAsync(workspace.Token, "First");
        var second = await _client.CreateCollectionAsync(workspace.Token, "Second");
        var folder = await _client.CreateFolderAsync(workspace.Token, first.Id, "Folder");
        var a = await _client.SaveRequestAsync(workspace.Token, "a");
        var b = await _client.SaveRequestAsync(workspace.Token, "b");

        await _client.PlaceAsync(workspace.Token, a.Id, first.Id, folder.Id);
        var placedB = await (await _client.PlaceAsync(workspace.Token, b.Id, first.Id, folder.Id, position: 0)).Content.ReadFromJsonAsync<PlacementResponse>(cancellationToken);
        Assert.Equal(0, placedB!.Position);
        Assert.Equal(new[] { (b.Id, 0), (a.Id, 1) }, await ItemsAsync(first.Id));

        var moved = await _client.PlaceAsync(workspace.Token, b.Id, second.Id);
        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
        Assert.Equal(new[] { (a.Id, 0) }, await ItemsAsync(first.Id));
        Assert.Equal(new[] { (b.Id, 0) }, await ItemsAsync(second.Id));

        var unassign = await _client.DeleteAsync($"/api/workspaces/{workspace.Token}/requests/{a.Id}/placement", cancellationToken);
        var unassignAgain = await _client.DeleteAsync($"/api/workspaces/{workspace.Token}/requests/{a.Id}/placement", cancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, unassign.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, unassignAgain.StatusCode);
        Assert.Empty(await ItemsAsync(first.Id));
    }

    [Fact]
    public async Task Placement_rejects_unknown_request_and_foreign_folder()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var collection = await _client.CreateCollectionAsync(workspace.Token, "C");
        var other = await _client.CreateCollectionAsync(workspace.Token, "Other");
        var foreignFolder = await _client.CreateFolderAsync(workspace.Token, other.Id, "Foreign");
        var saved = await _client.SaveRequestAsync(workspace.Token, "r");

        var unknownRequest = await _client.PlaceAsync(workspace.Token, Guid.CreateVersion7(), collection.Id);
        var foreign = await _client.PlaceAsync(workspace.Token, saved.Id, collection.Id, foreignFolder.Id);

        Assert.Equal(HttpStatusCode.NotFound, unknownRequest.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Empty(await ItemsAsync(collection.Id));
    }

    [Fact]
    public async Task Collections_and_placements_are_isolated_by_workspace()
    {
        var owner = await _client.CreateWorkspaceAsync();
        var other = await _client.CreateWorkspaceAsync();
        var collection = await _client.CreateCollectionAsync(owner.Token, "Private");
        var otherRequest = await _client.SaveRequestAsync(other.Token, "theirs");

        var get = await _client.GetAsync($"/api/workspaces/{other.Token}/collections/{collection.Id}", TestContext.Current.CancellationToken);
        var folder = await _client.PostAsJsonAsync(
            $"/api/workspaces/{other.Token}/collections/{collection.Id}/folders", new FolderBody("x", null, null), TestContext.Current.CancellationToken);
        var place = await _client.PlaceAsync(other.Token, otherRequest.Id, collection.Id);

        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, folder.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, place.StatusCode);
    }

    private async Task<(Guid, int)[]> ItemsAsync(Guid collectionId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<RelayFoxDbContext>()
                .Set<CollectionItem>()
                .Where(i => i.CollectionId == collectionId)
                .OrderBy(i => i.FolderId).ThenBy(i => i.Position)
                .ToListAsync(TestContext.Current.CancellationToken))
            .Select(i => (i.SavedRequestId, i.Position))
            .ToArray();
    }
}
