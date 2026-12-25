using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using RelayFox.Api.Modules.Requests.Domain;
using RelayFox.Api.Modules.Requests.Features;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Requests;

public sealed class ExecuteRequestFailureTests(RelayFoxApiFactory factory, TargetServer target)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Slow_destination_times_out()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var definition = ApiClientExtensions.Get(target.Url("/delay/30000")) with { TimeoutMs = 300 };

        var pending = _client.PostAsJsonAsync($"/api/workspaces/{workspace.Token}/executions", definition, TestContext.Current.CancellationToken);
        Assert.True(await target.DelayEntered.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        factory.Time.Advance(TimeSpan.FromMilliseconds(301));
        var response = await pending;

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var execution = (await response.Content.ReadFromJsonAsync<ExecutionDetailResponse>(TestJson.Options, TestContext.Current.CancellationToken))!;
        Assert.Equal("timeout", execution.Outcome);
        Assert.Null(execution.Response);
        Assert.True(execution.DurationMs >= 300);
    }

    [Fact]
    public async Task Unresolvable_host_is_a_dns_failure()
    {
        var workspace = await _client.CreateWorkspaceAsync();

        var execution = await _client.ExecuteAsync(workspace.Token, ApiClientExtensions.Get("http://relayfox-does-not-exist.invalid/"));

        Assert.Equal("dns", execution.Outcome);
        Assert.NotNull(execution.ErrorMessage);
    }

    [Fact]
    public async Task Closed_port_is_connection_refused()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var port = FreeLoopbackPort();

        var execution = await _client.ExecuteAsync(workspace.Token, ApiClientExtensions.Get($"http://127.0.0.1:{port}/"));

        Assert.Equal("connection_refused", execution.Outcome);
    }

    [Fact]
    public async Task Tls_against_plain_http_is_a_tls_failure()
    {
        var workspace = await _client.CreateWorkspaceAsync();

        var execution = await _client.ExecuteAsync(workspace.Token, ApiClientExtensions.Get($"https://127.0.0.1:{target.BaseAddress.Port}/echo"));

        Assert.Equal("tls", execution.Outcome);
    }

    [Fact]
    public async Task Response_above_limit_is_truncated()
    {
        var workspace = await _client.CreateWorkspaceAsync();

        var execution = await _client.ExecuteAsync(workspace.Token, ApiClientExtensions.Get(target.Url($"/bytes/{RelayFoxApiFactory.MaxResponseBodyBytes + 100}")));

        Assert.Equal("success", execution.Outcome);
        Assert.True(execution.Response!.Truncated);
        Assert.Equal(RelayFoxApiFactory.MaxResponseBodyBytes, execution.Response.SizeBytes);
    }

    [Fact]
    public async Task Redirects_are_followed_and_recorded()
    {
        var workspace = await _client.CreateWorkspaceAsync();

        var execution = await _client.ExecuteAsync(workspace.Token, ApiClientExtensions.Get(target.Url("/chain/3")));

        Assert.Equal("end of chain", execution.Response!.Body);
        Assert.Equal(3, execution.Redirects.Count);
        Assert.Equal(target.Url("/chain/0"), execution.Response.FinalUrl);
        Assert.Equal(new RedirectHop(302, target.Url("/chain/3"), target.Url("/chain/2")), execution.Redirects[0]);
    }

    [Fact]
    public async Task Redirects_are_not_followed_when_disabled()
    {
        var workspace = await _client.CreateWorkspaceAsync();

        var execution = await _client.ExecuteAsync(workspace.Token, ApiClientExtensions.Get(target.Url("/chain/2")) with { FollowRedirects = false });

        Assert.Equal(302, execution.Response!.StatusCode);
        Assert.Empty(execution.Redirects);
    }

    [Fact]
    public async Task See_other_redirect_switches_to_get_without_body()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var definition = ApiClientExtensions.Get(target.Url($"/redirect?status=303&to={Uri.EscapeDataString(target.Url("/echo"))}")) with
        {
            Method = "POST",
            Body = "payload",
        };

        var execution = await _client.ExecuteAsync(workspace.Token, definition);

        using var echo = System.Text.Json.JsonDocument.Parse(execution.Response!.Body!);
        Assert.Equal("GET", echo.RootElement.GetProperty("method").GetString());
        Assert.Equal(string.Empty, echo.RootElement.GetProperty("bodyBase64").GetString());
    }

    [Fact]
    public async Task Redirect_to_another_origin_drops_credentials()
    {
        await using var other = new TargetServer();
        await other.InitializeAsync();
        var workspace = await _client.CreateWorkspaceAsync();

        var echoed = await RedirectWithCredentialsAsync(workspace.Token, other.Url("/echo"));

        Assert.DoesNotContain("Authorization", echoed.Headers.Keys, StringComparer.OrdinalIgnoreCase);
        Assert.DoesNotContain("X-Api-Key", echoed.Headers.Keys, StringComparer.OrdinalIgnoreCase);
        Assert.Contains("X-Trace", echoed.Headers.Keys, StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Redirect_within_the_same_origin_keeps_credentials()
    {
        var workspace = await _client.CreateWorkspaceAsync();

        var echoed = await RedirectWithCredentialsAsync(workspace.Token, target.Url("/echo"));

        Assert.Contains("Authorization", echoed.Headers.Keys, StringComparer.OrdinalIgnoreCase);
        Assert.Contains("X-Api-Key", echoed.Headers.Keys, StringComparer.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("/corrupt-gzip")]
    [InlineData("/cut-off")]
    public async Task Unreadable_response_body_is_recorded_as_a_network_failure(string path)
    {
        var workspace = await _client.CreateWorkspaceAsync();

        var execution = await _client.ExecuteAsync(workspace.Token, ApiClientExtensions.Get(target.Url(path)));

        Assert.Equal("network", execution.Outcome);
        Assert.NotNull(execution.ErrorMessage);
        Assert.Null(execution.Response);
    }

    [Fact]
    public async Task Too_many_redirects_fail()
    {
        var workspace = await _client.CreateWorkspaceAsync();

        var execution = await _client.ExecuteAsync(workspace.Token, ApiClientExtensions.Get(target.Url("/chain/6")));

        Assert.Equal("too_many_redirects", execution.Outcome);
        Assert.Equal(5, execution.Redirects.Count);
    }

    private async Task<EchoResponse> RedirectWithCredentialsAsync(string workspaceToken, string destination)
    {
        var definition = ApiClientExtensions.Get(target.Url($"/redirect?to={Uri.EscapeDataString(destination)}")) with
        {
            Headers = new Dictionary<string, string[]>
            {
                ["Authorization"] = ["Bearer secret"],
                ["X-Api-Key"] = ["secret"],
                ["X-Trace"] = ["kept"],
            },
        };

        var execution = await _client.ExecuteAsync(workspaceToken, definition);

        return System.Text.Json.JsonSerializer.Deserialize<EchoResponse>(execution.Response!.Body!, System.Text.Json.JsonSerializerOptions.Web)!;
    }

    private static int FreeLoopbackPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
