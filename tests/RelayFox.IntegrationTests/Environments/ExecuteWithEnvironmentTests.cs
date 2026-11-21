using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using RelayFox.Api.Modules.Requests.Features;
using RelayFox.Api.Modules.Requests.Features.ExecuteRequest;
using RelayFox.Api.Shared.Pagination;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Environments;

public sealed class ExecuteWithEnvironmentTests(RelayFoxApiFactory factory, TargetServer target)
{
    private readonly HttpClient _client = factory.CreateClient();

    private RequestDefinition EchoTemplate() => new(
        "POST",
        "{{baseUrl}}/echo/{{tenant}}",
        Headers: new() { ["Authorization"] = ["Bearer {{token}}"] },
        Query: new() { ["region"] = ["{{region}}"] },
        Body: "{\"tenant\":\"{{tenant}}\"}",
        BodyEncoding: null,
        ContentType: "application/json",
        FollowRedirects: null,
        TimeoutMs: null);

    private async Task<string> WorkspaceWithStagingAsync()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        await _client.PutVariablesAsync(workspace.Token, [
            new("baseUrl", target.BaseAddress.AbsoluteUri.TrimEnd('/'), false),
            new("tenant", "global-tenant", false),
            new("region", "us", false),
            new("token", "global-token", true),
        ]);
        await _client.CreateEnvironmentAsync(workspace.Token, "staging", [
            new("tenant", "staging-tenant", false),
            new("token", "staging-token", true),
        ]);
        return workspace.Token;
    }

    [Fact]
    public async Task Environment_overrides_globals_and_destination_receives_real_values()
    {
        var token = await WorkspaceWithStagingAsync();

        var execution = await ExecuteAsync(token, EchoTemplate(), "?environment=STAGING");

        var echo = JsonSerializer.Deserialize<EchoResponse>(Convert.FromBase64String(execution.Response!.BodyBase64), TestJson.Options)!;
        Assert.Equal("/echo/staging-tenant", echo.Path);
        Assert.Equal("?region=us", echo.Query);
        Assert.Equal(["Bearer staging-token"], echo.Headers["Authorization"]);
        Assert.Equal("{\"tenant\":\"staging-tenant\"}", System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(echo.BodyBase64)));
        Assert.Equal("staging", execution.EnvironmentName);
        Assert.Equal("{{baseUrl}}/echo/{{tenant}}", execution.Template!.Url);
        Assert.EndsWith("/echo/staging-tenant", execution.Request.Url, StringComparison.Ordinal);
        Assert.Equal(["***"], execution.Request.Headers["Authorization"]);
    }

    [Fact]
    public async Task Without_environment_only_globals_apply()
    {
        var token = await WorkspaceWithStagingAsync();

        var execution = await ExecuteAsync(token, EchoTemplate(), string.Empty);

        Assert.EndsWith("/echo/global-tenant", execution.Request.Url, StringComparison.Ordinal);
        Assert.Null(execution.EnvironmentName);
    }

    [Fact]
    public async Task Missing_variable_returns_400_without_executing_or_recording()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var hitsBefore = target.EchoHits;
        var publishedBefore = factory.RequestExecutedHandler.Received.Count;

        var response = await _client.PostAsJsonAsync(
            $"/api/workspaces/{workspace.Token}/executions",
            ApiClientExtensions.Get(target.Url("/echo")) with { Headers = new() { ["X-Key"] = ["{{apiKey}}", "{{tenant}}"] } },
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal("environments.unresolved_variables", problem.RootElement.GetProperty("code").GetString());
        Assert.Equal(["apiKey", "tenant"], problem.RootElement.GetProperty("missing").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal(hitsBefore, target.EchoHits);
        Assert.Equal(publishedBefore, factory.RequestExecutedHandler.Received.Count);
        var history = await _client.GetFromJsonAsync<Page<ExecutionSummaryResponse>>($"/api/workspaces/{workspace.Token}/executions", TestContext.Current.CancellationToken);
        Assert.Empty(history!.Items);
    }

    [Fact]
    public async Task Unknown_environment_returns_not_found()
    {
        var workspace = await _client.CreateWorkspaceAsync();

        var response = await _client.PostAsJsonAsync(
            $"/api/workspaces/{workspace.Token}/executions?environment=nope",
            ApiClientExtensions.Get(target.Url("/status/200")),
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(TestContext.Current.CancellationToken);
        Assert.Equal("environments.not_found", problem!.Extensions["code"]?.ToString());
    }

    [Fact]
    public async Task Environment_of_another_workspace_is_not_found()
    {
        await WorkspaceWithStagingAsync();
        var workspace = await _client.CreateWorkspaceAsync();

        var response = await _client.PostAsJsonAsync(
            $"/api/workspaces/{workspace.Token}/executions?environment=staging",
            ApiClientExtensions.Get(target.Url("/status/200")),
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Variable_pointing_to_metadata_is_still_blocked()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        await _client.PutVariablesAsync(workspace.Token, [new("host", "169.254.169.254", false)]);

        var execution = await ExecuteAsync(workspace.Token, ApiClientExtensions.Get("http://{{host}}/latest/meta-data"), string.Empty);

        Assert.Equal("blocked_destination", execution.Outcome);
    }

    [Fact]
    public async Task Url_that_becomes_invalid_after_resolution_returns_400()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        await _client.PutVariablesAsync(workspace.Token, [new("baseUrl", "not-a-url", false)]);

        var response = await _client.PostAsJsonAsync(
            $"/api/workspaces/{workspace.Token}/executions",
            ApiClientExtensions.Get("{{baseUrl}}/x"),
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Request_without_placeholders_has_no_template()
    {
        var workspace = await _client.CreateWorkspaceAsync();

        var execution = await ExecuteAsync(workspace.Token, ApiClientExtensions.Get(target.Url("/status/200")), string.Empty);

        Assert.Null(execution.Template);
        Assert.Equal("success", execution.Outcome);
    }

    private async Task<ExecutionDetailResponse> ExecuteAsync(string token, RequestDefinition definition, string query)
    {
        var response = await _client.PostAsJsonAsync($"/api/workspaces/{token}/executions{query}", definition, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ExecutionDetailResponse>(TestJson.Options, TestContext.Current.CancellationToken))!;
    }
}
