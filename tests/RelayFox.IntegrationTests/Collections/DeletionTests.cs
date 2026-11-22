using System.Net;
using System.Net.Http.Json;
using RelayFox.Api.Modules.Collections.Features;
using RelayFox.Api.Modules.Environments.Contracts;
using RelayFox.Api.Modules.Requests.Features;
using RelayFox.Api.Modules.Requests.Features.SavedRequests;
using RelayFox.Api.Shared.Pagination;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Collections;

public sealed class DeletionTests(RelayFoxApiFactory factory, TargetServer target)
{
    private readonly HttpClient _client = factory.CreateClient();

    private async Task<(string Token, Guid CollectionId, Guid FolderId, Guid InRoot, Guid InFolder, Guid ExecutionId)> ArrangeAsync()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var collection = await _client.CreateCollectionAsync(workspace.Token, "To delete");
        var folder = await _client.CreateFolderAsync(workspace.Token, collection.Id, "Folder");
        await _client.CreateFolderAsync(workspace.Token, collection.Id, "Nested", folder.Id);
        var inRoot = await _client.SaveRequestAsync(workspace.Token, "root", target.Url("/status/200"));
        var inFolder = await _client.SaveRequestAsync(workspace.Token, "folder", target.Url("/status/200"));
        await _client.PlaceAsync(workspace.Token, inRoot.Id, collection.Id);
        await _client.PlaceAsync(workspace.Token, inFolder.Id, collection.Id, folder.Id);
        await _client.PutAsJsonAsync(
            $"/api/workspaces/{workspace.Token}/collections/{collection.Id}/variables",
            new ReplaceVariablesBody([new("k", "v", false)]),
            TestContext.Current.CancellationToken);
        var run = await _client.PostAsync($"/api/workspaces/{workspace.Token}/requests/{inFolder.Id}/execute", content: null, TestContext.Current.CancellationToken);
        var execution = (await run.Content.ReadFromJsonAsync<ExecutionDetailResponse>(TestJson.Options, TestContext.Current.CancellationToken))!;
        return (workspace.Token, collection.Id, folder.Id, inRoot.Id, inFolder.Id, execution.Id);
    }

    [Fact]
    public async Task Deleting_collection_by_default_keeps_requests_and_history()
    {
        var (token, collectionId, _, inRoot, inFolder, executionId) = await ArrangeAsync();

        var delete = await _client.DeleteAsync($"/api/workspaces/{token}/collections/{collectionId}", TestContext.Current.CancellationToken);
        var list = await ListAsync(token);

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/workspaces/{token}/collections/{collectionId}", TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(new[] { inFolder, inRoot }.Order(), list.Items.Select(i => i.Id).Order());
        Assert.All(list.Items, item => Assert.Null(item.CollectionId));
        await AssertHistoryKeptAsync(token, executionId);
    }

    [Fact]
    public async Task Deleting_collection_with_flag_deletes_its_requests_but_not_history()
    {
        var (token, collectionId, _, _, _, executionId) = await ArrangeAsync();
        var loose = await _client.SaveRequestAsync(token, "loose");

        await _client.DeleteAsync($"/api/workspaces/{token}/collections/{collectionId}?deleteRequests=true", TestContext.Current.CancellationToken);
        var list = await ListAsync(token);

        Assert.Equal([loose.Id], list.Items.Select(i => i.Id));
        await AssertHistoryKeptAsync(token, executionId);
    }

    [Fact]
    public async Task Deleting_folder_detaches_or_deletes_only_its_subtree()
    {
        var (token, collectionId, folderId, inRoot, inFolder, _) = await ArrangeAsync();

        var delete = await _client.DeleteAsync($"/api/workspaces/{token}/collections/{collectionId}/folders/{folderId}", TestContext.Current.CancellationToken);
        var tree = await _client.GetFromJsonAsync<TreeResponse>($"/api/workspaces/{token}/collections/{collectionId}/tree", TestContext.Current.CancellationToken);
        var list = await ListAsync(token);

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        var only = Assert.Single(tree!.Children);
        Assert.Equal(inRoot, only.Id);
        Assert.Equal(0, only.Position);
        Assert.Null(list.Items.Single(i => i.Id == inFolder).CollectionId);
        Assert.Equal(collectionId, list.Items.Single(i => i.Id == inRoot).CollectionId);
    }

    [Fact]
    public async Task Deleting_folder_with_flag_deletes_contained_requests()
    {
        var (token, collectionId, folderId, inRoot, _, _) = await ArrangeAsync();

        await _client.DeleteAsync($"/api/workspaces/{token}/collections/{collectionId}/folders/{folderId}?deleteRequests=true", TestContext.Current.CancellationToken);

        Assert.Equal([inRoot], (await ListAsync(token)).Items.Select(i => i.Id));
    }

    [Fact]
    public async Task Deleting_saved_request_removes_membership_and_recompacts()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var collection = await _client.CreateCollectionAsync(workspace.Token, "Recompact");
        var ids = new List<Guid>();
        for (var i = 0; i < 3; i++)
        {
            var saved = await _client.SaveRequestAsync(workspace.Token, $"r{i}");
            await _client.PlaceAsync(workspace.Token, saved.Id, collection.Id);
            ids.Add(saved.Id);
        }

        await _client.DeleteAsync($"/api/workspaces/{workspace.Token}/requests/{ids[0]}", TestContext.Current.CancellationToken);
        var tree = await _client.GetFromJsonAsync<TreeResponse>($"/api/workspaces/{workspace.Token}/collections/{collection.Id}/tree", TestContext.Current.CancellationToken);

        Assert.Equal(ids.Skip(1), tree!.Children.Select(n => n.Id));
        Assert.Equal([0, 1], tree.Children.Select(n => n.Position));
    }

    [Fact]
    public async Task Unassigned_filter_lists_only_loose_requests()
    {
        var (token, _, _, _, _, _) = await ArrangeAsync();
        var loose = await _client.SaveRequestAsync(token, "loose");

        var unassigned = await _client.GetFromJsonAsync<SavedRequestList>($"/api/workspaces/{token}/requests?unassigned=true", TestContext.Current.CancellationToken);
        var all = await ListAsync(token);

        Assert.Equal([loose.Id], unassigned!.Items.Select(i => i.Id));
        Assert.Equal(3, all.Items.Count);
        Assert.Equal(2, all.Items.Count(i => i.CollectionId is not null));
    }

    private Task<SavedRequestList> ListAsync(string token) =>
        _client.GetFromJsonAsync<SavedRequestList>($"/api/workspaces/{token}/requests", TestContext.Current.CancellationToken)!;

    private async Task AssertHistoryKeptAsync(string token, Guid executionId)
    {
        var history = await _client.GetFromJsonAsync<Page<ExecutionSummaryResponse>>($"/api/workspaces/{token}/executions", TestContext.Current.CancellationToken);
        Assert.Contains(history!.Items, e => e.Id == executionId);
        var detail = await _client.GetFromJsonAsync<ExecutionDetailResponse>($"/api/workspaces/{token}/executions/{executionId}", TestJson.Options, TestContext.Current.CancellationToken);
        Assert.Equal("To delete", detail!.CollectionName);
    }
}
