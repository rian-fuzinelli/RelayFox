using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using RelayFox.Api.Modules.Replay.Domain;
using RelayFox.Api.Modules.Replay.Features;
using RelayFox.Api.Shared.Pagination;
using RelayFox.IntegrationTests.Collections;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Replay;

public sealed class CollectionRunTests(RelayFoxApiFactory factory, TargetServer target)
{
    private readonly HttpClient _client = factory.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<Guid> PlaceAsync(string workspace, Guid collectionId, string name, string url, Guid? folderId = null, int? position = null)
    {
        var saved = await _client.SaveRequestAsync(workspace, name, url);
        (await _client.PlaceAsync(workspace, saved.Id, collectionId, folderId, position)).EnsureSuccessStatusCode();
        return saved.Id;
    }

    [Fact]
    public async Task Runs_requests_in_tree_order_and_continues_after_failures()
    {
        var workspace = (await _client.CreateWorkspaceAsync()).Token;
        var collection = await _client.CreateCollectionAsync(workspace, "Smoke");
        await PlaceAsync(workspace, collection.Id, "first", target.Url("/status/200"));
        var folder = await _client.CreateFolderAsync(workspace, collection.Id, "Folder");
        await PlaceAsync(workspace, collection.Id, "nested-a", target.Url("/status/500"), folder.Id);
        await PlaceAsync(workspace, collection.Id, "nested-b", target.Url("/status/201"), folder.Id);
        await PlaceAsync(workspace, collection.Id, "missing-var", target.Url("/echo/") + "{{nope}}");
        await PlaceAsync(workspace, collection.Id, "last", target.Url("/status/204"));

        var run = await _client.StartRunAsync(workspace, collection.Id, new RunBody(null, null, null));

        Assert.Equal(["first", "nested-a", "nested-b", "missing-var", "last"], run.Items.Select(i => i.Name));
        Assert.Equal(
            [RunItemResult.Success, RunItemResult.Failed, RunItemResult.Success, RunItemResult.Failed, RunItemResult.Success],
            run.Items.Select(i => i.Result));
        Assert.Equal(RunStatus.Completed, run.Status);
        Assert.Equal((5, 3, 2, 0), (run.Total, run.Succeeded, run.Failed, run.Skipped));
        Assert.Equal(500, run.Items[1].StatusCode);
        Assert.NotNull(run.Items[1].ExecutionId);
        Assert.Contains("nope", run.Items[3].Error, StringComparison.Ordinal);
        Assert.Null(run.Items[3].ExecutionId);
        Assert.NotNull(run.CompletedAt);
    }

    [Fact]
    public async Task Stop_on_failure_skips_the_rest()
    {
        var workspace = (await _client.CreateWorkspaceAsync()).Token;
        var collection = await _client.CreateCollectionAsync(workspace, "Stop");
        await PlaceAsync(workspace, collection.Id, "ok", target.Url("/status/200"));
        await PlaceAsync(workspace, collection.Id, "bad", target.Url("/status/404"));
        await PlaceAsync(workspace, collection.Id, "never", target.Url("/status/200"));

        var run = await _client.StartRunAsync(workspace, collection.Id, new RunBody(null, null, StopOnFailure: true));

        Assert.Equal(RunStatus.Stopped, run.Status);
        Assert.Equal([RunItemResult.Success, RunItemResult.Failed, RunItemResult.Skipped], run.Items.Select(i => i.Result));
        Assert.Null(run.Items[2].ExecutionId);
    }

    [Fact]
    public async Task Folder_runs_only_its_subtree_and_uses_the_environment()
    {
        var workspace = (await _client.CreateWorkspaceAsync()).Token;
        await _client.CreateEnvironmentAsync(workspace, "staging", [new("p", "staging-path", false)]);
        var collection = await _client.CreateCollectionAsync(workspace, "Env");
        await PlaceAsync(workspace, collection.Id, "outside", target.Url("/status/200"));
        var folder = await _client.CreateFolderAsync(workspace, collection.Id, "Only");
        await PlaceAsync(workspace, collection.Id, "inside", target.Url("/echo/") + "{{p}}", folder.Id);

        var run = await _client.StartRunAsync(workspace, collection.Id, new RunBody(folder.Id, "staging", null));

        var item = Assert.Single(run.Items);
        Assert.Equal("inside", item.Name);
        Assert.EndsWith("/echo/staging-path", item.Url, StringComparison.Ordinal);
        Assert.Equal(folder.Id, run.FolderId);
        Assert.Equal("staging", run.Environment);
    }

    [Fact]
    public async Task Empty_collection_completes_with_no_items()
    {
        var workspace = (await _client.CreateWorkspaceAsync()).Token;
        var collection = await _client.CreateCollectionAsync(workspace, "Empty");

        var run = await _client.StartRunAsync(workspace, collection.Id, new RunBody(null, null, null));

        Assert.Equal(RunStatus.Completed, run.Status);
        Assert.Empty(run.Items);
    }

    [Fact]
    public async Task Unknown_collection_folder_or_environment_is_404()
    {
        var workspace = (await _client.CreateWorkspaceAsync()).Token;
        var collection = await _client.CreateCollectionAsync(workspace, "C");
        await PlaceAsync(workspace, collection.Id, "x", target.Url("/status/200"));

        var noCollection = await _client.PostAsJsonAsync($"/api/workspaces/{workspace}/collections/{Guid.NewGuid()}/runs", new RunBody(null, null, null), Ct);
        var noFolder = await _client.PostAsJsonAsync($"/api/workspaces/{workspace}/collections/{collection.Id}/runs", new RunBody(Guid.NewGuid(), null, null), Ct);
        var noEnvironment = await _client.StartRunAsync(workspace, collection.Id, new RunBody(null, "ghost", null));

        Assert.Equal(HttpStatusCode.NotFound, noCollection.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, noFolder.StatusCode);
        Assert.Equal(RunItemResult.Failed, noEnvironment.Items.Single().Result);
    }

    [Fact]
    public async Task More_than_100_requests_is_rejected()
    {
        var workspace = (await _client.CreateWorkspaceAsync()).Token;
        var collection = await _client.CreateCollectionAsync(workspace, "Big");
        for (var index = 0; index <= CollectionRun.MaxItems; index++)
        {
            await PlaceAsync(workspace, collection.Id, $"r{index}", target.Url("/status/200"));
        }

        var response = await _client.PostAsJsonAsync($"/api/workspaces/{workspace}/collections/{collection.Id}/runs", new RunBody(null, null, null), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("replay.limit_exceeded", await response.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Runs_are_listed_fetched_isolated_and_published()
    {
        var workspace = (await _client.CreateWorkspaceAsync()).Token;
        var other = (await _client.CreateWorkspaceAsync()).Token;
        var collection = await _client.CreateCollectionAsync(workspace, "L");
        await PlaceAsync(workspace, collection.Id, "x", target.Url("/status/200"));

        var first = await _client.StartRunAsync(workspace, collection.Id, new RunBody(null, null, null));
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        var second = await _client.StartRunAsync(workspace, collection.Id, new RunBody(null, null, null));

        var list = await _client.GetFromJsonAsync<Page<RunSummary>>($"/api/workspaces/{workspace}/collections/{collection.Id}/runs", TestJson.Options, Ct);
        var fetched = await _client.GetFromJsonAsync<RunResponse>($"/api/workspaces/{workspace}/runs/{first.Id}", TestJson.Options, Ct);
        var foreign = await _client.GetAsync($"/api/workspaces/{other}/runs/{first.Id}", Ct);
        var foreignStart = await _client.PostAsJsonAsync($"/api/workspaces/{other}/collections/{collection.Id}/runs", new RunBody(null, null, null), Ct);

        Assert.Equal([second.Id, first.Id], list!.Items.Select(r => r.Id));
        Assert.Single(fetched!.Items);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreignStart.StatusCode);
        var completed = Assert.Single(factory.RunHandler.Received, e => e.RunId == first.Id);
        Assert.Equal(("completed", 1, 1), (completed.Status, completed.Total, completed.Succeeded));
    }

    [Fact]
    public async Task Secrets_never_appear_in_run_items()
    {
        var secret = $"leak-probe-{Guid.NewGuid():N}";
        var workspace = (await _client.CreateWorkspaceAsync()).Token;
        await _client.PutVariablesAsync(workspace, [new("key", secret, true)]);
        var collection = await _client.CreateCollectionAsync(workspace, "S");
        await PlaceAsync(workspace, collection.Id, "secret", target.Url("/echo") + "?k={{key}}");

        var run = await _client.StartRunAsync(workspace, collection.Id, new RunBody(null, null, null));

        Assert.Equal(RunItemResult.Success, run.Items.Single().Result);
        Assert.DoesNotContain(secret, JsonSerializer.Serialize(run), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Twenty_requests_finish_within_five_seconds()
    {
        var workspace = (await _client.CreateWorkspaceAsync()).Token;
        var collection = await _client.CreateCollectionAsync(workspace, "Perf");
        for (var index = 0; index < 20; index++)
        {
            await PlaceAsync(workspace, collection.Id, $"r{index}", target.Url("/status/200"));
        }

        var watch = Stopwatch.StartNew();
        var run = await _client.StartRunAsync(workspace, collection.Id, new RunBody(null, null, null));
        watch.Stop();

        Assert.Equal(20, run.Succeeded);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5), $"run took {watch.Elapsed.TotalMilliseconds:F0} ms");
    }
}
