using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using RelayFox.Api.Modules.Replay.Features;
using RelayFox.Api.Modules.Requests.Features;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Replay;

public static class ReplayClient
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static async Task<HttpResponseMessage> PostReplayAsync<TBody>(this HttpClient client, string workspaceToken, string kind, TBody body) =>
        await client.PostAsJsonAsync($"/api/workspaces/{workspaceToken}/replays/{kind}", body, TestJson.Options, Ct);

    public static async Task<ReplayResponse> ReplayEventAsync(this HttpClient client, string workspaceToken, EventReplayBody body)
    {
        var response = await client.PostReplayAsync(workspaceToken, "events", body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ReplayResponse>(TestJson.Options, Ct))!;
    }

    public static async Task<ReplayResponse> ReplayExecutionAsync(this HttpClient client, string workspaceToken, ExecutionReplayBody body)
    {
        var response = await client.PostReplayAsync(workspaceToken, "executions", body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ReplayResponse>(TestJson.Options, Ct))!;
    }

    public static async Task<ExecutionDetailResponse> ExecutionAsync(this HttpClient client, string executionUrl) =>
        (await client.GetFromJsonAsync<ExecutionDetailResponse>(executionUrl, TestJson.Options, Ct))!;

    /// <summary>What the TargetServer /echo endpoint received.</summary>
    public static async Task<EchoResponse> EchoAsync(this HttpClient client, string executionUrl)
    {
        var execution = await client.ExecutionAsync(executionUrl);
        var json = Convert.FromBase64String(execution.Response!.BodyBase64);
        return JsonSerializer.Deserialize<EchoResponse>(json, TestJson.Options)!;
    }

    public static async Task<RunResponse> StartRunAsync(this HttpClient client, string workspaceToken, Guid collectionId, RunBody body)
    {
        var response = await client.PostAsJsonAsync($"/api/workspaces/{workspaceToken}/collections/{collectionId}/runs", body, TestJson.Options, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<RunResponse>(TestJson.Options, Ct))!;
    }
}
