using System.Net;
using System.Net.Http.Json;
using RelayFox.Api.Modules.Requests.Domain;
using RelayFox.Api.Modules.Requests.Features;
using RelayFox.Api.Modules.Requests.Features.SavedRequests;
using RelayFox.Api.Modules.Workspaces.Features;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Requests;

public sealed class SavedRequestTests(RelayFoxApiFactory factory, TargetServer target)
{
    private readonly HttpClient _client = factory.CreateClient();

    private SaveRequestBody Body(string name, string path = "/echo") => new(
        name,
        "POST",
        target.Url(path),
        Headers: new() { ["Authorization"] = ["Bearer keep-me"] },
        Query: null,
        Body: "{\"a\":1}",
        BodyEncoding: null,
        ContentType: "application/json",
        FollowRedirects: null,
        TimeoutMs: 5000);

    [Fact]
    public async Task Crud_round_trip()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var cancellationToken = TestContext.Current.CancellationToken;

        var created = await CreateAsync(workspace.Token, Body("Zeta"));
        await CreateAsync(workspace.Token, Body("Alpha"));
        var fetched = await _client.GetFromJsonAsync<SavedRequestResponse>($"/api/workspaces/{workspace.Token}/requests/{created.Id}", cancellationToken);
        var list = await _client.GetFromJsonAsync<SavedRequestList>($"/api/workspaces/{workspace.Token}/requests", cancellationToken);

        Assert.Equal("Zeta", fetched!.Name);
        Assert.Equal("{\"a\":1}", fetched.Body);
        Assert.Equal("text", fetched.BodyEncoding);
        Assert.Equal(["Bearer keep-me"], fetched.Headers["Authorization"]);
        Assert.Equal(5000, fetched.TimeoutMs);
        Assert.Equal(["Alpha", "Zeta"], list!.Items.Select(i => i.Name));

        factory.Time.Advance(TimeSpan.FromSeconds(1));
        var update = await _client.PutAsJsonAsync($"/api/workspaces/{workspace.Token}/requests/{created.Id}", Body("Renamed", "/status/202"), cancellationToken);
        var updated = (await update.Content.ReadFromJsonAsync<SavedRequestResponse>(cancellationToken))!;
        Assert.Equal("Renamed", updated.Name);
        Assert.EndsWith("/status/202", updated.Url, StringComparison.Ordinal);
        Assert.True(updated.UpdatedAt > updated.CreatedAt);

        var delete = await _client.DeleteAsync($"/api/workspaces/{workspace.Token}/requests/{created.Id}", cancellationToken);
        var afterDelete = await _client.GetAsync($"/api/workspaces/{workspace.Token}/requests/{created.Id}", cancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, afterDelete.StatusCode);
    }

    [Fact]
    public async Task Executing_saved_request_records_origin_and_masks_secrets_only_in_history()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var saved = await CreateAsync(workspace.Token, Body("Echo"));

        var response = await _client.PostAsync($"/api/workspaces/{workspace.Token}/requests/{saved.Id}/execute", content: null, TestContext.Current.CancellationToken);
        var execution = (await response.Content.ReadFromJsonAsync<ExecutionDetailResponse>(TestJson.Options, TestContext.Current.CancellationToken))!;

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(saved.Id, execution.SavedRequestId);
        Assert.Equal("success", execution.Outcome);
        Assert.Equal([SensitiveHeaderMasker.MaskedValue], execution.Request.Headers["Authorization"]);
        Assert.Contains("Bearer keep-me", execution.Response!.Body, StringComparison.Ordinal);
        var stillSaved = await _client.GetFromJsonAsync<SavedRequestResponse>($"/api/workspaces/{workspace.Token}/requests/{saved.Id}", TestContext.Current.CancellationToken);
        Assert.Equal(["Bearer keep-me"], stillSaved!.Headers["Authorization"]);
        Assert.Single(factory.RequestExecutedHandler.Received, e => e.ExecutionId == execution.Id && e.SavedRequestId == saved.Id);
    }

    [Fact]
    public async Task Editing_or_deleting_saved_request_does_not_change_past_executions()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var saved = await CreateAsync(workspace.Token, Body("Before"));
        var executionResponse = await _client.PostAsync($"/api/workspaces/{workspace.Token}/requests/{saved.Id}/execute", content: null, TestContext.Current.CancellationToken);
        var execution = (await executionResponse.Content.ReadFromJsonAsync<ExecutionDetailResponse>(TestJson.Options, TestContext.Current.CancellationToken))!;

        await _client.PutAsJsonAsync($"/api/workspaces/{workspace.Token}/requests/{saved.Id}", Body("After", "/status/500"), TestContext.Current.CancellationToken);
        await _client.DeleteAsync($"/api/workspaces/{workspace.Token}/requests/{saved.Id}", TestContext.Current.CancellationToken);
        var history = await _client.GetFromJsonAsync<ExecutionDetailResponse>(
            $"/api/workspaces/{workspace.Token}/executions/{execution.Id}", TestJson.Options, TestContext.Current.CancellationToken);

        Assert.Equal(execution.Request.Url, history!.Request.Url);
        Assert.Equal(saved.Id, history.SavedRequestId);
        var executeDeleted = await _client.PostAsync($"/api/workspaces/{workspace.Token}/requests/{saved.Id}/execute", content: null, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, executeDeleted.StatusCode);
    }

    [Fact]
    public async Task Saved_request_of_another_workspace_is_not_found()
    {
        var owner = await _client.CreateWorkspaceAsync();
        var other = await _client.CreateWorkspaceAsync();
        var saved = await CreateAsync(owner.Token, Body("Private"));

        var get = await _client.GetAsync($"/api/workspaces/{other.Token}/requests/{saved.Id}", TestContext.Current.CancellationToken);
        var execute = await _client.PostAsync($"/api/workspaces/{other.Token}/requests/{saved.Id}/execute", content: null, TestContext.Current.CancellationToken);
        var delete = await _client.DeleteAsync($"/api/workspaces/{other.Token}/requests/{saved.Id}", TestContext.Current.CancellationToken);
        var list = await _client.GetFromJsonAsync<SavedRequestList>($"/api/workspaces/{other.Token}/requests", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, execute.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
        Assert.Empty(list!.Items);
    }

    [Theory]
    [InlineData("")]
    [InlineData("toolong")]
    public async Task Invalid_name_returns_bad_request(string name)
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var finalName = name == "toolong" ? new string('x', SavedRequest.MaxNameLength + 1) : name;

        var response = await _client.PostAsJsonAsync($"/api/workspaces/{workspace.Token}/requests", Body(finalName), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Invalid_request_definition_in_saved_request_returns_bad_request()
    {
        var workspace = await _client.CreateWorkspaceAsync();

        var response = await _client.PostAsJsonAsync(
            $"/api/workspaces/{workspace.Token}/requests",
            Body("Bad") with { Url = "ftp://example.com" },
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Workspace_counts_reflect_saved_requests_and_executions()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var saved = await CreateAsync(workspace.Token, Body("Count me"));
        await _client.PostAsync($"/api/workspaces/{workspace.Token}/requests/{saved.Id}/execute", content: null, TestContext.Current.CancellationToken);
        await _client.ExecuteAsync(workspace.Token, ApiClientExtensions.Get(target.Url("/status/200")));

        var summary = await _client.GetFromJsonAsync<GetWorkspaceResponse>($"/api/workspaces/{workspace.Token}", TestContext.Current.CancellationToken);

        Assert.Equal(1, summary!.SavedRequestCount);
        Assert.Equal(2, summary.ExecutionCount);
    }

    private async Task<SavedRequestResponse> CreateAsync(string token, SaveRequestBody body)
    {
        var response = await _client.PostAsJsonAsync($"/api/workspaces/{token}/requests", body, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SavedRequestResponse>(TestContext.Current.CancellationToken))!;
    }
}
