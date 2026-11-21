using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using RelayFox.Api.Modules.Requests.Features;
using RelayFox.Api.Modules.Requests.Features.SavedRequests;
using RelayFox.Api.Shared.Pagination;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Requests;

public sealed class RequestStudioEndToEndTests(RelayFoxApiFactory factory, TargetServer target)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Save_execute_inspect_and_delete_keeps_history()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var workspace = await _client.CreateWorkspaceAsync();
        var body = new SaveRequestBody(
            "Create order",
            "POST",
            target.Url("/echo/orders"),
            Headers: new() { ["Authorization"] = ["Bearer e2e"] },
            Query: new() { ["dryRun"] = ["true"] },
            Body: "{\"sku\":\"A1\"}",
            BodyEncoding: null,
            ContentType: "application/json",
            FollowRedirects: null,
            TimeoutMs: null);

        var create = await _client.PostAsJsonAsync($"/api/workspaces/{workspace.Token}/requests", body, cancellationToken);
        var saved = (await create.Content.ReadFromJsonAsync<SavedRequestResponse>(cancellationToken))!;
        var run = await _client.PostAsync($"/api/workspaces/{workspace.Token}/requests/{saved.Id}/execute", content: null, cancellationToken);
        var execution = (await run.Content.ReadFromJsonAsync<ExecutionDetailResponse>(TestJson.Options, cancellationToken))!;
        var page = await _client.GetFromJsonAsync<Page<ExecutionSummaryResponse>>($"/api/workspaces/{workspace.Token}/executions", cancellationToken);
        await _client.DeleteAsync($"/api/workspaces/{workspace.Token}/requests/{saved.Id}", cancellationToken);
        var detail = await _client.GetFromJsonAsync<ExecutionDetailResponse>(
            $"/api/workspaces/{workspace.Token}/executions/{execution.Id}", TestJson.Options, cancellationToken);

        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        Assert.Equal("success", execution.Outcome);
        Assert.Equal(200, execution.Response!.StatusCode);
        Assert.Contains("\"query\": \"?dryRun=true\"", execution.Response.Body, StringComparison.Ordinal);
        var summary = Assert.Single(page!.Items);
        Assert.Equal(execution.Id, summary.Id);
        Assert.Equal(saved.Id, summary.SavedRequestId);
        Assert.Equal(execution.Response.BodyBase64, detail!.Response!.BodyBase64);
    }
}

public sealed class OverheadTests(RelayFoxApiFactory factory, TargetServer target)
{
    private const int WarmUp = 3;
    private const int Samples = 20;
    private static readonly TimeSpan Budget = TimeSpan.FromMilliseconds(50);

    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Relayfox_overhead_p95_is_below_50ms_against_local_destination()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var definition = ApiClientExtensions.Get(target.Url("/status/204"));
        for (var i = 0; i < WarmUp; i++)
        {
            await _client.ExecuteAsync(workspace.Token, definition);
        }

        var directTimes = new List<TimeSpan>();
        var relayedTimes = new List<TimeSpan>();
        using var direct = new HttpClient();
        for (var i = 0; i < Samples; i++)
        {
            var directWatch = Stopwatch.StartNew();
            (await direct.GetAsync(definition.Url, TestContext.Current.CancellationToken)).Dispose();
            directTimes.Add(directWatch.Elapsed);

            var relayedWatch = Stopwatch.StartNew();
            await _client.ExecuteAsync(workspace.Token, definition);
            relayedTimes.Add(relayedWatch.Elapsed);
        }

        var overheadP95 = Percentile95(relayedTimes) - Percentile95(directTimes);
        Assert.True(overheadP95 < Budget, $"p95 overhead was {overheadP95.TotalMilliseconds:F1} ms.");
    }

    private static TimeSpan Percentile95(List<TimeSpan> samples) =>
        samples.Order().ElementAt((int)Math.Ceiling(samples.Count * 0.95) - 1);
}
