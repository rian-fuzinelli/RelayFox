using System.Net;
using System.Net.Http.Json;
using RelayFox.Api.Modules.Webhooks.Domain;
using RelayFox.Api.Modules.Webhooks.Features.ListEvents;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Webhooks;

public sealed class ListEventsTests(RelayFoxApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Events_are_listed_most_recent_first()
    {
        var inbox = await _client.CreateInboxAsync();
        var first = await _client.CaptureAsync(inbox.Token, "/first");
        factory.Time.Advance(TimeSpan.FromMilliseconds(10));
        var second = await _client.CaptureAsync(inbox.Token, "/second");

        var page = await ListAsync(inbox.Token);

        Assert.Equal([second, first], page.Items.Select(e => e.Id));
        Assert.Null(page.NextCursor);
        Assert.Equal("/second", page.Items[0].Path);
    }

    [Fact]
    public async Task Pagination_walks_every_event_exactly_once()
    {
        var inbox = await _client.CreateInboxAsync();
        var captured = new List<Guid>();
        for (var i = 0; i < 120; i++)
        {
            captured.Add(await _client.CaptureAsync(inbox.Token, $"/{i}"));
        }

        var pages = new List<ListEventsResponse>();
        string? cursor = null;
        do
        {
            var page = await ListAsync(inbox.Token, $"?limit=50{(cursor is null ? string.Empty : $"&cursor={cursor}")}");
            pages.Add(page);
            cursor = page.NextCursor;
        }
        while (cursor is not null);

        Assert.Equal([50, 50, 20], pages.Select(p => p.Items.Count));
        var listed = pages.SelectMany(p => p.Items).ToList();
        Assert.Equal(120, listed.Select(e => e.Id).Distinct().Count());
        Assert.Equal(captured.Order(), listed.Select(e => e.Id).Order());
        Assert.Equal(listed.OrderByDescending(e => e.ReceivedAt).Select(e => e.ReceivedAt), listed.Select(e => e.ReceivedAt));
    }

    [Theory]
    [InlineData("?limit=0")]
    [InlineData("?limit=201")]
    [InlineData("?cursor=invalid!")]
    public async Task Invalid_query_returns_bad_request(string query)
    {
        var inbox = await _client.CreateInboxAsync();

        var response = await _client.GetAsync($"/api/inboxes/{inbox.Token}/events{query}", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Unknown_inbox_returns_not_found()
    {
        var response = await _client.GetAsync($"/api/inboxes/{InboxToken.New().Value}/events", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private async Task<ListEventsResponse> ListAsync(string token, string query = "") =>
        (await _client.GetFromJsonAsync<ListEventsResponse>($"/api/inboxes/{token}/events{query}", TestContext.Current.CancellationToken))!;
}
