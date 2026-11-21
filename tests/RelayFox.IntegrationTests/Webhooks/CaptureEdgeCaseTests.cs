using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using RelayFox.Api.Modules.Webhooks.Domain;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Webhooks;

public sealed class CaptureEdgeCaseTests(RelayFoxApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Unknown_token_returns_not_found()
    {
        var response = await _client.PostAsync($"/in/{InboxToken.New().Value}", content: null, TestContext.Current.CancellationToken);

        await AssertProblemAsync(response, HttpStatusCode.NotFound, "webhooks.inbox_not_found");
    }

    [Fact]
    public async Task Malformed_token_returns_not_found()
    {
        var response = await _client.PostAsync("/in/not-a-token", content: null, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Expired_inbox_returns_gone_and_stores_nothing()
    {
        var inbox = await _client.CreateInboxAsync(ttlMinutes: 5);
        factory.Time.Advance(TimeSpan.FromMinutes(6));

        var response = await _client.PostAsync($"/in/{inbox.Token}", new StringContent("late"), TestContext.Current.CancellationToken);

        await AssertProblemAsync(response, HttpStatusCode.Gone, "webhooks.inbox_expired");
        Assert.Equal(0, await factory.CountEventsAsync(inbox.Token));
    }

    [Fact]
    public async Task Body_over_limit_returns_payload_too_large_and_stores_nothing()
    {
        var inbox = await _client.CreateInboxAsync();

        var response = await _client.PostAsync($"/in/{inbox.Token}", new ByteArrayContent(new byte[RelayFoxApiFactory.MaxBodyBytes + 1]), TestContext.Current.CancellationToken);

        await AssertProblemAsync(response, HttpStatusCode.RequestEntityTooLarge, "webhooks.payload_too_large");
        Assert.Equal(0, await factory.CountEventsAsync(inbox.Token));
    }

    [Fact]
    public async Task Body_exactly_at_limit_is_accepted()
    {
        var inbox = await _client.CreateInboxAsync();

        var id = await _client.CaptureAsync(inbox.Token, content: new ByteArrayContent(new byte[RelayFoxApiFactory.MaxBodyBytes]));

        Assert.Equal(RelayFoxApiFactory.MaxBodyBytes, (await factory.FindEventAsync(id))!.SizeBytes);
    }

    [Fact]
    public async Task Empty_payload_is_captured_with_zero_size()
    {
        var inbox = await _client.CreateInboxAsync();

        var id = await _client.CaptureAsync(inbox.Token);

        var stored = (await factory.FindEventAsync(id))!;
        Assert.Equal(0, stored.SizeBytes);
        Assert.Empty(stored.Body);
    }

    [Fact]
    public async Task Concurrent_requests_are_all_captured()
    {
        var inbox = await _client.CreateInboxAsync();

        await Task.WhenAll(Enumerable.Range(0, 50).Select(i =>
            _client.CaptureAsync(inbox.Token, $"/parallel/{i}", new StringContent($"payload {i}"))));

        Assert.Equal(50, await factory.CountEventsAsync(inbox.Token));
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(TestContext.Current.CancellationToken);
        Assert.Equal(code, problem!.Extensions["code"]?.ToString());
    }
}
