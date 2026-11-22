using System.Net;
using System.Net.Http.Json;
using RelayFox.Api.Modules.Collections.Features;
using RelayFox.Api.Modules.Environments.Contracts;
using RelayFox.Api.Modules.Requests.Features;
using RelayFox.Api.Modules.Requests.Features.PreviewRequest;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Collections;

public sealed class CollectionVariablesTests(RelayFoxApiFactory factory, TargetServer target)
{
    private readonly HttpClient _client = factory.CreateClient();

    private async Task<(string Token, CollectionResponse Collection, Guid InCollection, Guid Loose)> ArrangeAsync()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        await _client.PutVariablesAsync(workspace.Token, [new("layer", "global", false), new("only", "global-only", false)]);
        await _client.CreateEnvironmentAsync(workspace.Token, "prod", [new("layer", "environment", false)]);
        var collection = await _client.CreateCollectionAsync(workspace.Token, "Payments");
        await PutCollectionVariablesAsync(workspace.Token, collection.Id, [new("layer", "collection", false)]);
        var inCollection = await _client.SaveRequestAsync(workspace.Token, "in", "https://example.com/{{layer}}/{{only}}");
        var loose = await _client.SaveRequestAsync(workspace.Token, "loose", "https://example.com/{{layer}}");
        await _client.PlaceAsync(workspace.Token, inCollection.Id, collection.Id);
        return (workspace.Token, collection, inCollection.Id, loose.Id);
    }

    [Theory]
    [InlineData("", "https://example.com/collection/global-only")]
    [InlineData("?environment=prod", "https://example.com/environment/global-only")]
    public async Task Saved_request_in_collection_uses_environment_over_collection_over_globals(string query, string expectedUrl)
    {
        var (token, _, inCollection, _) = await ArrangeAsync();

        var preview = await _client.GetFromJsonAsync<PreviewResponse>($"/api/workspaces/{token}/requests/{inCollection}/preview{query}", TestJson.Options, TestContext.Current.CancellationToken);

        Assert.Equal(expectedUrl, preview!.Request.Url);
    }

    [Fact]
    public async Task Loose_request_and_ad_hoc_execution_ignore_collection_variables()
    {
        var (token, _, _, loose) = await ArrangeAsync();

        var loosePreview = await _client.GetFromJsonAsync<PreviewResponse>($"/api/workspaces/{token}/requests/{loose}/preview", TestJson.Options, TestContext.Current.CancellationToken);
        var adHoc = await _client.PostAsJsonAsync($"/api/workspaces/{token}/previews", ApiClientExtensions.Get("https://example.com/{{layer}}"), TestContext.Current.CancellationToken);
        var adHocPreview = await adHoc.Content.ReadFromJsonAsync<PreviewResponse>(TestJson.Options, TestContext.Current.CancellationToken);

        Assert.Equal("https://example.com/global", loosePreview!.Request.Url);
        Assert.Equal("https://example.com/global", adHocPreview!.Request.Url);
    }

    [Fact]
    public async Task Collection_secrets_are_masked_and_reach_destination()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var collection = await _client.CreateCollectionAsync(workspace.Token, "Secrets");
        var saved = (await _client.PutVariablesAsync(workspace.Token, [new("baseUrl", target.BaseAddress.AbsoluteUri.TrimEnd('/'), false)])).Variables;
        var stored = await PutCollectionVariablesAsync(workspace.Token, collection.Id, [new("token", "collection-secret", true)]);
        var request = await _client.SaveRequestAsync(workspace.Token, "echo", "{{baseUrl}}/echo");
        await _client.PutAsJsonAsync(
            $"/api/workspaces/{workspace.Token}/requests/{request.Id}",
            new Api.Modules.Requests.Features.SavedRequests.SaveRequestBody("echo", "GET", "{{baseUrl}}/echo", new() { ["Authorization"] = ["Bearer {{token}}"] }, null, null, null, null, null, null),
            TestContext.Current.CancellationToken);
        await _client.PlaceAsync(workspace.Token, request.Id, collection.Id);

        var run = await _client.PostAsync($"/api/workspaces/{workspace.Token}/requests/{request.Id}/execute", content: null, TestContext.Current.CancellationToken);
        var json = await run.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var execution = System.Text.Json.JsonSerializer.Deserialize<ExecutionDetailResponse>(json, TestJson.Options)!;

        Assert.NotEmpty(saved);
        Assert.Equal("***", Assert.Single(stored.Variables).Value);
        Assert.Equal(["***"], execution.Request.Headers["Authorization"]);
        Assert.Contains("Bearer collection-secret", execution.Response!.Body, StringComparison.Ordinal);
        Assert.Equal(collection.Id, execution.CollectionId);
        Assert.Equal("Secrets", execution.CollectionName);
    }

    [Fact]
    public async Task History_keeps_collection_name_from_execution_time()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var collection = await _client.CreateCollectionAsync(workspace.Token, "Before");
        var request = await _client.SaveRequestAsync(workspace.Token, "status", target.Url("/status/200"));
        await _client.PlaceAsync(workspace.Token, request.Id, collection.Id);
        var run = await _client.PostAsync($"/api/workspaces/{workspace.Token}/requests/{request.Id}/execute", content: null, TestContext.Current.CancellationToken);
        var execution = (await run.Content.ReadFromJsonAsync<ExecutionDetailResponse>(TestJson.Options, TestContext.Current.CancellationToken))!;

        await _client.PutAsJsonAsync($"/api/workspaces/{workspace.Token}/collections/{collection.Id}", new CollectionBody("After"), TestContext.Current.CancellationToken);
        var history = await _client.GetFromJsonAsync<ExecutionDetailResponse>(
            $"/api/workspaces/{workspace.Token}/executions/{execution.Id}", TestJson.Options, TestContext.Current.CancellationToken);

        Assert.Equal("Before", history!.CollectionName);
        Assert.Single(factory.RequestExecutedHandler.Received, e => e.ExecutionId == execution.Id && e.CollectionId == collection.Id);
    }

    [Fact]
    public async Task Collection_variables_of_another_workspace_are_not_found()
    {
        var owner = await _client.CreateWorkspaceAsync();
        var other = await _client.CreateWorkspaceAsync();
        var collection = await _client.CreateCollectionAsync(owner.Token, "Private");

        var response = await _client.GetAsync($"/api/workspaces/{other.Token}/collections/{collection.Id}/variables", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private async Task<VariablesResponse> PutCollectionVariablesAsync(string token, Guid collectionId, IReadOnlyList<VariableDto> variables)
    {
        var response = await _client.PutAsJsonAsync(
            $"/api/workspaces/{token}/collections/{collectionId}/variables", new ReplaceVariablesBody(variables), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<VariablesResponse>(TestContext.Current.CancellationToken))!;
    }
}
