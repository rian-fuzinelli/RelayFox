using System.Net.Http.Json;
using System.Text.Json;
using RelayFox.Api.Modules.Environments.Features;
using RelayFox.Api.Modules.Requests.Features;
using RelayFox.Api.Modules.Requests.Features.PreviewRequest;
using RelayFox.Api.Modules.Requests.Features.SavedRequests;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Environments;

public sealed class EnvironmentEndToEndTests(RelayFoxApiFactory factory, TargetServer target)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Globals_staging_secret_preview_execute_and_rotate_secret()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var workspace = await _client.CreateWorkspaceAsync();
        await _client.PutVariablesAsync(workspace.Token, [new("baseUrl", target.BaseAddress.AbsoluteUri.TrimEnd('/'), false)]);
        var staging = await _client.CreateEnvironmentAsync(workspace.Token, "staging", [new("token", "first-secret", true)]);
        var save = await _client.PostAsJsonAsync(
            $"/api/workspaces/{workspace.Token}/requests",
            new SaveRequestBody("Echo auth", "GET", "{{baseUrl}}/echo", new() { ["Authorization"] = ["Bearer {{token}}"] }, null, null, null, null, null, null),
            cancellationToken);
        var saved = (await save.Content.ReadFromJsonAsync<SavedRequestResponse>(cancellationToken))!;

        var preview = await _client.GetFromJsonAsync<PreviewResponse>(
            $"/api/workspaces/{workspace.Token}/requests/{saved.Id}/preview?environment=staging", TestJson.Options, cancellationToken);
        var first = await ExecuteSavedAsync(workspace.Token, saved.Id);

        await _client.PutAsJsonAsync(
            $"/api/workspaces/{workspace.Token}/environments/{staging.Id}",
            new EnvironmentBody("staging", [new("token", "rotated-secret", true)]),
            cancellationToken);
        var second = await ExecuteSavedAsync(workspace.Token, saved.Id);

        Assert.Equal(["Bearer ***"], preview!.Request.Headers["Authorization"]);
        Assert.Equal(["Bearer first-secret"], Echo(first).Headers["Authorization"]);
        Assert.Equal(["Bearer rotated-secret"], Echo(second).Headers["Authorization"]);
        Assert.Equal(["***"], first.Request.Headers["Authorization"]);
        Assert.Equal("staging", second.EnvironmentName);
    }

    private async Task<ExecutionDetailResponse> ExecuteSavedAsync(string token, Guid id)
    {
        var response = await _client.PostAsync($"/api/workspaces/{token}/requests/{id}/execute?environment=staging", content: null, TestContext.Current.CancellationToken);
        return (await response.Content.ReadFromJsonAsync<ExecutionDetailResponse>(TestJson.Options, TestContext.Current.CancellationToken))!;
    }

    private static EchoResponse Echo(ExecutionDetailResponse execution) =>
        JsonSerializer.Deserialize<EchoResponse>(Convert.FromBase64String(execution.Response!.BodyBase64), TestJson.Options)!;
}
