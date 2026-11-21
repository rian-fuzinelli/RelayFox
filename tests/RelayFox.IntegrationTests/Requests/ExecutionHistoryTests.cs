using System.Net;
using System.Net.Http.Json;
using RelayFox.Api.Modules.Requests.Domain;
using RelayFox.Api.Modules.Requests.Features;
using RelayFox.Api.Shared.Pagination;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Requests;

public sealed class ExecutionHistoryTests(RelayFoxApiFactory factory, TargetServer target)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task History_lists_most_recent_first_including_failures()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var first = await _client.ExecuteAsync(workspace.Token, ApiClientExtensions.Get(target.Url("/status/200")));
        factory.Time.Advance(TimeSpan.FromMilliseconds(5));
        var blocked = await _client.ExecuteAsync(workspace.Token, ApiClientExtensions.Get("http://10.0.0.1/"));

        var page = await ListAsync(workspace.Token);

        Assert.Equal([blocked.Id, first.Id], page.Items.Select(e => e.Id));
        Assert.Equal("blocked_destination", page.Items[0].Outcome);
        Assert.Null(page.Items[0].StatusCode);
        Assert.Equal(200, page.Items[1].StatusCode);
        Assert.Null(page.NextCursor);
    }

    [Fact]
    public async Task Pagination_walks_every_execution_once()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var created = new List<Guid>();
        for (var i = 0; i < 60; i++)
        {
            created.Add((await _client.ExecuteAsync(workspace.Token, ApiClientExtensions.Get(target.Url("/status/204")))).Id);
        }

        var pages = new List<Page<ExecutionSummaryResponse>>();
        string? cursor = null;
        do
        {
            var page = await ListAsync(workspace.Token, $"?limit=25{(cursor is null ? string.Empty : $"&cursor={cursor}")}");
            pages.Add(page);
            cursor = page.NextCursor;
        }
        while (cursor is not null);

        Assert.Equal([25, 25, 10], pages.Select(p => p.Items.Count));
        Assert.Equal(created.Order(), pages.SelectMany(p => p.Items).Select(e => e.Id).Order());
    }

    [Theory]
    [InlineData("?limit=0")]
    [InlineData("?limit=500")]
    [InlineData("?cursor=@@@")]
    public async Task Invalid_page_query_returns_bad_request(string query)
    {
        var workspace = await _client.CreateWorkspaceAsync();

        var response = await _client.GetAsync($"/api/workspaces/{workspace.Token}/executions{query}", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Detail_matches_execution_and_keeps_secrets_masked()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var definition = ApiClientExtensions.Get(target.Url("/echo")) with
        {
            Headers = new() { ["Authorization"] = ["Bearer secret"], ["X-Api-Key"] = ["k"], ["Accept"] = ["application/json"] },
        };
        var executed = await _client.ExecuteAsync(workspace.Token, definition);

        var detail = await _client.GetFromJsonAsync<ExecutionDetailResponse>(
            $"/api/workspaces/{workspace.Token}/executions/{executed.Id}", TestJson.Options, TestContext.Current.CancellationToken);

        Assert.Equal(executed.Id, detail!.Id);
        Assert.Equal(executed.Response!.BodyBase64, detail.Response!.BodyBase64);
        Assert.Equal([SensitiveHeaderMasker.MaskedValue], detail.Request.Headers["Authorization"]);
        Assert.Equal([SensitiveHeaderMasker.MaskedValue], detail.Request.Headers["X-Api-Key"]);
        Assert.Equal(["application/json"], detail.Request.Headers["Accept"]);
        using var raw = System.Text.Json.JsonDocument.Parse(
            await _client.GetStringAsync($"/api/workspaces/{workspace.Token}/executions/{executed.Id}", TestContext.Current.CancellationToken));
        Assert.DoesNotContain("Bearer secret", raw.RootElement.GetProperty("request").GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Execution_from_another_workspace_is_not_found()
    {
        var owner = await _client.CreateWorkspaceAsync();
        var other = await _client.CreateWorkspaceAsync();
        var executed = await _client.ExecuteAsync(owner.Token, ApiClientExtensions.Get(target.Url("/status/200")));

        var response = await _client.GetAsync($"/api/workspaces/{other.Token}/executions/{executed.Id}", TestContext.Current.CancellationToken);
        var otherPage = await ListAsync(other.Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(otherPage.Items);
    }

    private async Task<Page<ExecutionSummaryResponse>> ListAsync(string token, string query = "") =>
        (await _client.GetFromJsonAsync<Page<ExecutionSummaryResponse>>($"/api/workspaces/{token}/executions{query}", TestContext.Current.CancellationToken))!;
}
