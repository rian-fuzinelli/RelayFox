using System.Net.Http.Json;
using System.Text;
using RelayFox.Api.Modules.Webhooks.Domain;
using RelayFox.Api.Modules.Webhooks.Features.GetEvent;
using RelayFox.Api.Modules.Webhooks.Features.GetInbox;
using RelayFox.Api.Modules.Webhooks.Features.ListEvents;
using RelayFox.Api.Shared.Http;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Webhooks;

public sealed class EndToEndTests(RelayFoxApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Create_subscribe_capture_list_and_inspect()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var inbox = await _client.CreateInboxAsync();
        await using var hub = await HubClient.ConnectAsync(factory);
        await hub.SubscribeAsync(inbox.Token);

        var request = new HttpRequestMessage(HttpMethod.Post, new Uri(inbox.Url).PathAndQuery + "/stripe?attempt=1")
        {
            Content = new StringContent("{\"type\":\"charge.succeeded\"}", Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("Stripe-Signature", "t=1,v1=abc");
        var id = await _client.CaptureAsync(request);

        var notified = await hub.WaitForEventAsync(e => e.Id == id, TimeSpan.FromSeconds(5));
        var page = await _client.GetFromJsonAsync<ListEventsResponse>($"/api/inboxes/{inbox.Token}/events", cancellationToken);
        var detail = await _client.GetFromJsonAsync<EventDetailResponse>($"/api/inboxes/{inbox.Token}/events/{id}", TestJson.Options, cancellationToken);
        var summary = await _client.GetFromJsonAsync<GetInboxResponse>($"/api/inboxes/{inbox.Token}", cancellationToken);

        Assert.Equal("/stripe", notified.Path);
        Assert.Equal(id, Assert.Single(page!.Items).Id);
        Assert.Equal(BodyFormat.Json, detail!.BodyFormat);
        Assert.Contains("\"type\": \"charge.succeeded\"", detail.Body, StringComparison.Ordinal);
        Assert.Equal(["t=1,v1=abc"], detail.Headers["Stripe-Signature"]);
        Assert.Equal(["1"], detail.Query["attempt"]);
        Assert.Equal(1, summary!.EventCount);
    }
}
