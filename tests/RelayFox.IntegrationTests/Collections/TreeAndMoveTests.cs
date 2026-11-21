using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using RelayFox.Api.Modules.Collections.Domain;
using RelayFox.Api.Modules.Collections.Features;
using RelayFox.Api.Modules.Requests.Domain;
using RelayFox.Api.Modules.Workspaces.Contracts;
using RelayFox.Api.Shared.Persistence;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Collections;

public sealed class TreeAndMoveTests(RelayFoxApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Tree_is_nested_ordered_and_lists_request_summaries()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var collection = await _client.CreateCollectionAsync(workspace.Token, "Payments");
        var charges = await _client.CreateFolderAsync(workspace.Token, collection.Id, "Charges");
        var refunds = await _client.CreateFolderAsync(workspace.Token, collection.Id, "Refunds", charges.Id);
        var create = await _client.SaveRequestAsync(workspace.Token, "Create charge", "https://api.example.com/charges");
        var health = await _client.SaveRequestAsync(workspace.Token, "Health", "{{baseUrl}}/health");
        var refund = await _client.SaveRequestAsync(workspace.Token, "Refund", "https://api.example.com/refunds");
        await _client.PlaceAsync(workspace.Token, health.Id, collection.Id, position: 0);
        await _client.PlaceAsync(workspace.Token, create.Id, collection.Id, charges.Id);
        await _client.PlaceAsync(workspace.Token, refund.Id, collection.Id, refunds.Id);

        var tree = await GetTreeAsync(workspace.Token, collection.Id);

        Assert.Equal(["Health", "Charges"], tree.Children.Select(n => n.Name));
        Assert.Equal(GetTreeHandler.RequestType, tree.Children[0].Type);
        Assert.Equal("{{baseUrl}}/health", tree.Children[0].Url);
        var chargesNode = tree.Children[1];
        Assert.Equal(["Refunds", "Create charge"], chargesNode.Children!.Select(n => n.Name));
        Assert.Equal("GET", chargesNode.Children![1].Method);
        Assert.Equal(["Refund"], chargesNode.Children[0].Children!.Select(n => n.Name));
    }

    [Fact]
    public async Task Cycle_is_rejected_and_tree_is_unchanged()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var collection = await _client.CreateCollectionAsync(workspace.Token, "Cycles");
        var a = await _client.CreateFolderAsync(workspace.Token, collection.Id, "a");
        var b = await _client.CreateFolderAsync(workspace.Token, collection.Id, "b", a.Id);
        var c = await _client.CreateFolderAsync(workspace.Token, collection.Id, "c", b.Id);
        var before = await TreeJsonAsync(workspace.Token, collection.Id);

        var direct = await MoveAsync(workspace.Token, collection.Id, a.Id, a.Id);
        var indirect = await MoveAsync(workspace.Token, collection.Id, a.Id, c.Id);

        Assert.Equal(HttpStatusCode.Conflict, direct.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, indirect.StatusCode);
        Assert.Contains("collections.folder_cycle", await indirect.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
        Assert.Equal(before, await TreeJsonAsync(workspace.Token, collection.Id));
    }

    [Fact]
    public async Task Folder_moves_to_root_and_into_another_folder_with_its_content()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var collection = await _client.CreateCollectionAsync(workspace.Token, "Moves");
        var parent = await _client.CreateFolderAsync(workspace.Token, collection.Id, "parent");
        var child = await _client.CreateFolderAsync(workspace.Token, collection.Id, "child", parent.Id);
        var saved = await _client.SaveRequestAsync(workspace.Token, "inside child");
        await _client.PlaceAsync(workspace.Token, saved.Id, collection.Id, child.Id);
        var target = await _client.CreateFolderAsync(workspace.Token, collection.Id, "target");

        var toRoot = await MoveAsync(workspace.Token, collection.Id, child.Id, null);
        var intoTarget = await MoveAsync(workspace.Token, collection.Id, child.Id, target.Id, position: 0);
        var tree = await GetTreeAsync(workspace.Token, collection.Id);

        Assert.Equal(HttpStatusCode.OK, toRoot.StatusCode);
        Assert.Equal(HttpStatusCode.OK, intoTarget.StatusCode);
        Assert.Equal(["parent", "target"], tree.Children.Select(n => n.Name));
        var moved = Assert.Single(tree.Children[1].Children!);
        Assert.Equal("child", moved.Name);
        Assert.Equal(["inside child"], moved.Children!.Select(n => n.Name));
    }

    [Fact]
    public async Task Moving_subtree_beyond_max_depth_or_to_foreign_parent_is_rejected()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var collection = await _client.CreateCollectionAsync(workspace.Token, "Depth");
        var other = await _client.CreateCollectionAsync(workspace.Token, "Other");
        var foreign = await _client.CreateFolderAsync(workspace.Token, other.Id, "foreign");
        Guid? tip = null;
        for (var level = 1; level <= 4; level++)
        {
            tip = (await _client.CreateFolderAsync(workspace.Token, collection.Id, $"d{level}", tip)).Id;
        }

        var branch = await _client.CreateFolderAsync(workspace.Token, collection.Id, "branch");
        await _client.CreateFolderAsync(workspace.Token, collection.Id, "leaf", branch.Id);

        Assert.Equal(HttpStatusCode.BadRequest, (await MoveAsync(workspace.Token, collection.Id, branch.Id, tip)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await MoveAsync(workspace.Token, collection.Id, branch.Id, foreign.Id)).StatusCode);
    }

    [Fact]
    public async Task Concurrent_placements_keep_dense_unique_positions()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var collection = await _client.CreateCollectionAsync(workspace.Token, "Concurrent");
        var folder = await _client.CreateFolderAsync(workspace.Token, collection.Id, "busy");
        var requests = new List<Guid>();
        for (var i = 0; i < 10; i++)
        {
            requests.Add((await _client.SaveRequestAsync(workspace.Token, $"r{i}")).Id);
        }

        var responses = await Task.WhenAll(requests.Select(id => _client.PlaceAsync(workspace.Token, id, collection.Id, folder.Id, position: 0)));
        var tree = await GetTreeAsync(workspace.Token, collection.Id);

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        var children = tree.Children.Single().Children!;
        Assert.Equal(Enumerable.Range(0, 10), children.Select(n => n.Position));
        Assert.Equal(requests.Order(), children.Select(n => n.Id).Order());
    }

    [Fact]
    public async Task Tree_of_500_requests_and_100_folders_is_served_under_200ms_p95()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var collection = await _client.CreateCollectionAsync(workspace.Token, "Big");
        await SeedBigTreeAsync(workspace.Token, collection.Id, folders: 100, requests: 500);
        await GetTreeAsync(workspace.Token, collection.Id);

        var timings = new List<TimeSpan>();
        for (var i = 0; i < 20; i++)
        {
            var watch = Stopwatch.StartNew();
            var tree = await GetTreeAsync(workspace.Token, collection.Id);
            timings.Add(watch.Elapsed);
            Assert.Equal(100, tree.Children.Count(n => n.Type == GetTreeHandler.FolderType));
        }

        var p95 = timings.Order().ElementAt(18);
        Assert.True(p95 < TimeSpan.FromMilliseconds(200), $"p95 was {p95.TotalMilliseconds:F0} ms.");
    }

    private async Task SeedBigTreeAsync(string token, Guid collectionId, int folders, int requests)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var workspaceId = (await scope.ServiceProvider.GetRequiredService<IWorkspaceAccess>().ResolveAsync(token, TestContext.Current.CancellationToken)).Value.Id;
        var db = scope.ServiceProvider.GetRequiredService<RelayFoxDbContext>();
        var tree = new CollectionTree(collectionId, workspaceId, [], []);
        var folderIds = Enumerable.Range(0, folders).Select(i => tree.AddFolder($"folder{i}", null, null, factory.Time).Value.Id).ToList();
        for (var i = 0; i < requests; i++)
        {
            var saved = SavedRequest.Create(workspaceId, $"req{i}", new HttpRequestSpec("GET", $"https://example.com/{i}", [], [], [], null, true, null), factory.Time);
            db.Add(saved);
            tree.PlaceRequest(saved.Id, folderIds[i % folders], null);
        }

        db.AddRange(tree.AddedFolders);
        db.AddRange(tree.AddedItems);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private Task<HttpResponseMessage> MoveAsync(string token, Guid collectionId, Guid folderId, Guid? parentId, int? position = null) =>
        _client.PostAsJsonAsync(
            $"/api/workspaces/{token}/collections/{collectionId}/folders/{folderId}/move",
            new MoveFolderBody(parentId, position),
            TestContext.Current.CancellationToken);

    private async Task<TreeResponse> GetTreeAsync(string token, Guid collectionId) =>
        (await _client.GetFromJsonAsync<TreeResponse>($"/api/workspaces/{token}/collections/{collectionId}/tree", TestContext.Current.CancellationToken))!;

    private Task<string> TreeJsonAsync(string token, Guid collectionId) =>
        _client.GetStringAsync($"/api/workspaces/{token}/collections/{collectionId}/tree", TestContext.Current.CancellationToken);
}
