using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using RelayFox.Api.Modules.Requests.Features;
using RelayFox.Api.Modules.Requests.Features.PreviewRequest;
using RelayFox.Api.Modules.Requests.Features.SavedRequests;
using RelayFox.Api.Shared.Pagination;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Environments;

public sealed class PreviewTests(RelayFoxApiFactory factory, TargetServer target)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Preview_shows_masked_resolution_and_used_variables_without_executing()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        await _client.PutVariablesAsync(workspace.Token, [new("baseUrl", target.BaseAddress.AbsoluteUri.TrimEnd('/'), false)]);
        await _client.CreateEnvironmentAsync(workspace.Token, "staging", [new("token", "preview-secret", true)]);
        var hitsBefore = target.EchoHits;
        var definition = ApiClientExtensions.Get("{{baseUrl}}/echo") with { Headers = new() { ["Authorization"] = ["Bearer {{token}}"] } };

        var preview = await PreviewAsync(workspace.Token, definition, "?environment=staging");

        Assert.Equal("staging", preview.EnvironmentName);
        Assert.Equal(target.Url("/echo"), preview.Request.Url);
        Assert.Equal(["Bearer ***"], preview.Request.Headers["Authorization"]);
        Assert.Equal(["baseUrl", "token"], preview.UsedVariables);
        Assert.Empty(preview.MissingVariables);
        Assert.Equal(hitsBefore, target.EchoHits);
        var history = await _client.GetFromJsonAsync<Page<ExecutionSummaryResponse>>($"/api/workspaces/{workspace.Token}/executions", TestContext.Current.CancellationToken);
        Assert.Empty(history!.Items);
    }

    [Fact]
    public async Task Preview_lists_missing_variables_with_200()
    {
        var workspace = await _client.CreateWorkspaceAsync();

        var preview = await PreviewAsync(workspace.Token, ApiClientExtensions.Get("{{baseUrl}}/{{path}}"), string.Empty);

        Assert.Equal(["baseUrl", "path"], preview.MissingVariables);
        Assert.Equal("{{baseUrl}}/{{path}}", preview.Request.Url);
    }

    [Fact]
    public async Task Preview_of_saved_request_uses_chosen_environment()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        await _client.CreateEnvironmentAsync(workspace.Token, "prod", [new("host", "api.prod.example", false)]);
        var saved = await SaveAsync(workspace.Token, "Ping", "https://{{host}}/ping");

        var preview = await _client.GetFromJsonAsync<PreviewResponse>(
            $"/api/workspaces/{workspace.Token}/requests/{saved.Id}/preview?environment=prod", TestJson.Options, TestContext.Current.CancellationToken);

        Assert.Equal("https://api.prod.example/ping", preview!.Request.Url);
    }

    [Fact]
    public async Task Preview_with_unknown_environment_is_not_found()
    {
        var workspace = await _client.CreateWorkspaceAsync();

        var response = await _client.PostAsJsonAsync(
            $"/api/workspaces/{workspace.Token}/previews?environment=missing", ApiClientExtensions.Get("https://example.com/"), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private async Task<PreviewResponse> PreviewAsync(string token, Api.Modules.Requests.Features.ExecuteRequest.RequestDefinition definition, string query)
    {
        var response = await _client.PostAsJsonAsync($"/api/workspaces/{token}/previews{query}", definition, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PreviewResponse>(TestJson.Options, TestContext.Current.CancellationToken))!;
    }

    private async Task<SavedRequestResponse> SaveAsync(string token, string name, string url)
    {
        var body = new SaveRequestBody(name, "GET", url, null, null, null, null, null, null, null);
        var response = await _client.PostAsJsonAsync($"/api/workspaces/{token}/requests", body, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SavedRequestResponse>(TestContext.Current.CancellationToken))!;
    }
}

public sealed class SavedRequestEnvironmentTests(RelayFoxApiFactory factory, TargetServer target)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Saved_request_runs_with_chosen_environment_and_history_survives_environment_deletion()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var workspace = await _client.CreateWorkspaceAsync();
        await _client.PutVariablesAsync(workspace.Token, [new("baseUrl", target.BaseAddress.AbsoluteUri.TrimEnd('/'), false), new("tenant", "global", false)]);
        var staging = await _client.CreateEnvironmentAsync(workspace.Token, "staging", [new("tenant", "staging", false)]);
        var saved = await SaveAsync(workspace.Token, new SaveRequestBody("Echo tenant", "GET", "{{baseUrl}}/echo/{{tenant}}", null, null, null, null, null, null, null));

        var run = await _client.PostAsync($"/api/workspaces/{workspace.Token}/requests/{saved.Id}/execute?environment=staging", content: null, cancellationToken);
        var execution = (await run.Content.ReadFromJsonAsync<ExecutionDetailResponse>(TestJson.Options, cancellationToken))!;
        await _client.DeleteAsync($"/api/workspaces/{workspace.Token}/environments/{staging.Id}", cancellationToken);
        var history = await _client.GetFromJsonAsync<ExecutionDetailResponse>(
            $"/api/workspaces/{workspace.Token}/executions/{execution.Id}", TestJson.Options, cancellationToken);

        Assert.Equal(HttpStatusCode.Created, run.StatusCode);
        Assert.Equal("staging", execution.EnvironmentName);
        Assert.Equal(saved.Id, execution.SavedRequestId);
        Assert.EndsWith("/echo/staging", execution.Request.Url, StringComparison.Ordinal);
        Assert.Equal("staging", history!.EnvironmentName);
        Assert.Equal("{{baseUrl}}/echo/{{tenant}}", history.Template!.Url);
    }

    [Fact]
    public async Task Base64_body_of_saved_request_is_not_substituted()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        await _client.PutVariablesAsync(workspace.Token, [new("token", "should-not-appear", false)]);
        var raw = Encoding.UTF8.GetBytes("literal {{token}}");
        var saved = await SaveAsync(workspace.Token, new SaveRequestBody(
            "Binary", "POST", target.Url("/echo"), null, null, Convert.ToBase64String(raw), "base64", "application/octet-stream", null, null));

        var run = await _client.PostAsync($"/api/workspaces/{workspace.Token}/requests/{saved.Id}/execute", content: null, TestContext.Current.CancellationToken);
        var execution = (await run.Content.ReadFromJsonAsync<ExecutionDetailResponse>(TestJson.Options, TestContext.Current.CancellationToken))!;

        var echo = JsonSerializer.Deserialize<EchoResponse>(Convert.FromBase64String(execution.Response!.BodyBase64), TestJson.Options)!;
        Assert.Equal(raw, Convert.FromBase64String(echo.BodyBase64));
        Assert.Equal("base64", saved.BodyEncoding);
    }

    [Fact]
    public async Task Saved_request_with_unknown_environment_is_not_found()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var saved = await SaveAsync(workspace.Token, new SaveRequestBody("Plain", "GET", target.Url("/status/200"), null, null, null, null, null, null, null));

        var run = await _client.PostAsync($"/api/workspaces/{workspace.Token}/requests/{saved.Id}/execute?environment=ghost", content: null, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, run.StatusCode);
    }

    private async Task<SavedRequestResponse> SaveAsync(string token, SaveRequestBody body)
    {
        var response = await _client.PostAsJsonAsync($"/api/workspaces/{token}/requests", body, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SavedRequestResponse>(TestContext.Current.CancellationToken))!;
    }
}
