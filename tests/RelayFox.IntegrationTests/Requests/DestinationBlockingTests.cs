using System.Net;
using System.Net.Sockets;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Requests;

public sealed class DestinationBlockingTests(RelayFoxApiFactory factory, TargetServer target)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Blocked_destination_never_receives_a_connection()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        using var listener = new TcpListener(IPAddress.IPv6Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;

        var execution = await _client.ExecuteAsync(workspace.Token, ApiClientExtensions.Get($"http://[::1]:{port}/"));

        Assert.Equal("blocked_destination", execution.Outcome);
        Assert.Null(execution.Response);
        Assert.False(listener.Pending());
    }

    [Theory]
    [InlineData("http://10.0.0.1/")]
    [InlineData("http://[::ffff:10.0.0.1]/")]
    [InlineData("http://169.254.169.254/latest/meta-data")]
    [InlineData("http://167772161/")]
    [InlineData("http://0x0A000001/")]
    [InlineData("http://192.168.0.1:8080/admin")]
    public async Task Internal_addresses_are_blocked(string url)
    {
        var workspace = await _client.CreateWorkspaceAsync();

        var execution = await _client.ExecuteAsync(workspace.Token, ApiClientExtensions.Get(url));

        Assert.Equal("blocked_destination", execution.Outcome);
        Assert.Contains("blocked", execution.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Hostname_resolving_to_a_blocked_address_is_blocked()
    {
        var workspace = await _client.CreateWorkspaceAsync();

        var execution = await _client.ExecuteAsync(workspace.Token, ApiClientExtensions.Get($"http://localhost:{target.BaseAddress.Port}/echo"));

        Assert.Equal("blocked_destination", execution.Outcome);
    }

    [Theory]
    [InlineData("http://169.254.169.254/latest/meta-data")]
    [InlineData("http://[::1]/")]
    public async Task Redirect_to_internal_address_is_blocked_and_recorded(string internalUrl)
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var start = target.Url($"/redirect?to={Uri.EscapeDataString(internalUrl)}");

        var execution = await _client.ExecuteAsync(workspace.Token, ApiClientExtensions.Get(start));

        Assert.Equal("blocked_destination", execution.Outcome);
        var hop = Assert.Single(execution.Redirects);
        Assert.Equal(new Uri(internalUrl).AbsoluteUri, hop.ToUrl);
    }

    [Fact]
    public async Task Redirect_to_non_http_scheme_is_blocked()
    {
        var workspace = await _client.CreateWorkspaceAsync();

        var execution = await _client.ExecuteAsync(workspace.Token, ApiClientExtensions.Get(target.Url($"/redirect?to={Uri.EscapeDataString("file:///etc/passwd")}")));

        Assert.Equal("blocked_destination", execution.Outcome);
    }
}
