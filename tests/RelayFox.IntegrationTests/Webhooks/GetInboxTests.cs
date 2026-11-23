using System.Net;
using System.Net.Http.Json;
using RelayFox.Api.Modules.Webhooks.Domain;
using RelayFox.Api.Modules.Webhooks.Features.GetInbox;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Webhooks;

public sealed class GetInboxTests(RelayFoxApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Active_inbox_reports_event_count()
    {
        var inbox = await _client.CreateInboxAsync();
        await _client.CaptureAsync(inbox.Token);
        await _client.CaptureAsync(inbox.Token);

        var response = await _client.GetFromJsonAsync<GetInboxResponse>($"/api/inboxes/{inbox.Token}", TestContext.Current.CancellationToken);

        Assert.Equal(inbox.Token, response!.Token);
        Assert.Equal($"{RelayFoxApiFactory.PublicBaseUrl}/in/{inbox.Token}", response.Url);
        Assert.Equal(inbox.ExpiresAt, response.ExpiresAt, TimeSpan.FromMilliseconds(1));
        Assert.False(response.IsExpired);
        Assert.Equal(2, response.EventCount);
    }

    [Fact]
    public async Task Expired_inbox_is_still_readable()
    {
        var inbox = await _client.CreateInboxAsync(ttlMinutes: 5);
        factory.Time.Advance(TimeSpan.FromMinutes(6));

        var response = await _client.GetFromJsonAsync<GetInboxResponse>($"/api/inboxes/{inbox.Token}", TestContext.Current.CancellationToken);

        Assert.True(response!.IsExpired);
    }

    [Fact]
    public async Task Unknown_inbox_returns_not_found()
    {
        var response = await _client.GetAsync($"/api/inboxes/{InboxToken.New().Value}", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
