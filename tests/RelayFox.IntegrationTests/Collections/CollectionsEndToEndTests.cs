using System.Net.Http.Json;
using System.Text.Json;
using RelayFox.Api.Modules.Collections.Features;
using RelayFox.Api.Modules.Environments.Contracts;
using RelayFox.Api.Modules.Requests.Features;
using RelayFox.Api.Modules.Requests.Features.SavedRequests;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Collections;

public sealed class CollectionsEndToEndTests(RelayFoxApiFactory factory, TargetServer target)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Organize_resolve_execute_and_delete_folder_keeps_history()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var workspace = await _client.CreateWorkspaceAsync();
        await _client.CreateEnvironmentAsync(workspace.Token, "staging", [new("tenant", "staging-tenant", false)]);
        var collection = await _client.CreateCollectionAsync(workspace.Token, "Orders API");
        await _client.PutAsJsonAsync(
            $"/api/workspaces/{workspace.Token}/collections/{collection.Id}/variables",
            new ReplaceVariablesBody([new("baseUrl", target.BaseAddress.AbsoluteUri.TrimEnd('/'), false), new("tenant", "collection-tenant", false)]),
            cancellationToken);
        var folder = await _client.CreateFolderAsync(workspace.Token, collection.Id, "Orders");
        var saved = await _client.SaveRequestAsync(workspace.Token, "List orders", "{{baseUrl}}/echo/{{tenant}}");
        await _client.PlaceAsync(workspace.Token, saved.Id, collection.Id, folder.Id);

        var tree = await _client.GetFromJsonAsync<TreeResponse>($"/api/workspaces/{workspace.Token}/collections/{collection.Id}/tree", cancellationToken);
        var run = await _client.PostAsync($"/api/workspaces/{workspace.Token}/requests/{saved.Id}/execute?environment=staging", content: null, cancellationToken);
        var execution = (await run.Content.ReadFromJsonAsync<ExecutionDetailResponse>(TestJson.Options, cancellationToken))!;
        await _client.DeleteAsync($"/api/workspaces/{workspace.Token}/collections/{collection.Id}/folders/{folder.Id}", cancellationToken);
        var after = await _client.GetFromJsonAsync<TreeResponse>($"/api/workspaces/{workspace.Token}/collections/{collection.Id}/tree", cancellationToken);
        var list = await _client.GetFromJsonAsync<SavedRequestList>($"/api/workspaces/{workspace.Token}/requests", cancellationToken);
        var history = await _client.GetFromJsonAsync<ExecutionDetailResponse>($"/api/workspaces/{workspace.Token}/executions/{execution.Id}", TestJson.Options, cancellationToken);

        Assert.Equal("List orders", tree!.Children.Single().Children!.Single().Name);
        var echo = JsonSerializer.Deserialize<EchoResponse>(Convert.FromBase64String(execution.Response!.BodyBase64), TestJson.Options)!;
        Assert.Equal("/echo/staging-tenant", echo.Path);
        Assert.Empty(after!.Children);
        Assert.Null(Assert.Single(list!.Items).CollectionId);
        Assert.Equal("Orders API", history!.CollectionName);
        Assert.Equal("staging", history.EnvironmentName);
    }
}
