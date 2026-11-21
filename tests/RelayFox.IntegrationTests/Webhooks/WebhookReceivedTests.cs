using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Webhooks;

public sealed class WebhookReceivedTests(RelayFoxApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Capture_publishes_webhook_received()
    {
        var inbox = await _client.CreateInboxAsync();

        var id = await _client.CaptureAsync(inbox.Token, "/orders", new StringContent("{}"));

        var published = Assert.Single(factory.WebhookReceivedHandler.Received, e => e.EventId == id);
        Assert.Equal(inbox.Token, published.InboxToken);
        Assert.Equal("POST", published.Method);
        Assert.Equal("/orders", published.Path);
        Assert.Equal(2, published.SizeBytes);
    }
}
