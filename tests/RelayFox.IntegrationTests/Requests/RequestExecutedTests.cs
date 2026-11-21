using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Requests;

public sealed class RequestExecutedTests(RelayFoxApiFactory factory, TargetServer target)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Successful_execution_publishes_event()
    {
        var workspace = await _client.CreateWorkspaceAsync();

        var execution = await _client.ExecuteAsync(workspace.Token, ApiClientExtensions.Get(target.Url("/status/201")));

        var published = Assert.Single(factory.RequestExecutedHandler.Received, e => e.ExecutionId == execution.Id);
        Assert.Equal("success", published.Outcome);
        Assert.Equal(201, published.StatusCode);
        Assert.Equal("GET", published.Method);
        Assert.Null(published.SavedRequestId);
    }

    [Fact]
    public async Task Blocked_execution_also_publishes_event()
    {
        var workspace = await _client.CreateWorkspaceAsync();

        var execution = await _client.ExecuteAsync(workspace.Token, ApiClientExtensions.Get("http://10.0.0.1/"));

        var published = Assert.Single(factory.RequestExecutedHandler.Received, e => e.ExecutionId == execution.Id);
        Assert.Equal("blocked_destination", published.Outcome);
        Assert.Null(published.StatusCode);
    }
}
