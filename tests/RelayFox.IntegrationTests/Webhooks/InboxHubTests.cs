using System.Diagnostics;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using RelayFox.Api.Modules.Webhooks.Domain;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Webhooks;

public sealed class InboxHubTests(RelayFoxApiFactory factory)
{
    private static readonly TimeSpan DeliveryBudget = TimeSpan.FromSeconds(1);

    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Subscriber_receives_captured_event_within_one_second()
    {
        var inbox = await _client.CreateInboxAsync();
        await using var hub = await HubClient.ConnectAsync(factory);
        await hub.SubscribeAsync(inbox.Token);

        var stopwatch = Stopwatch.StartNew();
        var id = await _client.CaptureAsync(inbox.Token, "/push", new StringContent("{}"));
        var summary = await hub.WaitForEventAsync(e => e.Id == id, TimeSpan.FromSeconds(5));
        stopwatch.Stop();

        Assert.True(stopwatch.Elapsed < DeliveryBudget, $"Delivery took {stopwatch.Elapsed}.");
        Assert.Equal(inbox.Token, summary.InboxToken);
        Assert.Equal("POST", summary.Method);
        Assert.Equal("/push", summary.Path);
        Assert.Equal(2, summary.SizeBytes);
    }

    [Fact]
    public async Task Subscriber_of_another_inbox_receives_nothing()
    {
        var watched = await _client.CreateInboxAsync();
        var other = await _client.CreateInboxAsync();
        await using var hub = await HubClient.ConnectAsync(factory);
        await hub.SubscribeAsync(watched.Token);

        var otherId = await _client.CaptureAsync(other.Token);
        var watchedId = await _client.CaptureAsync(watched.Token);
        await hub.WaitForEventAsync(e => e.Id == watchedId, TimeSpan.FromSeconds(5));

        Assert.DoesNotContain(hub.Seen, e => e.Id == otherId);
        Assert.All(hub.Seen, e => Assert.Equal(watched.Token, e.InboxToken));
    }

    [Fact]
    public async Task Unsubscribed_client_stops_receiving()
    {
        var inbox = await _client.CreateInboxAsync();
        await using var hub = await HubClient.ConnectAsync(factory);
        await hub.SubscribeAsync(inbox.Token);
        await hub.Connection.InvokeAsync("Unsubscribe", inbox.Token, TestContext.Current.CancellationToken);

        await _client.CaptureAsync(inbox.Token);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => hub.WaitForEventAsync(_ => true, TimeSpan.FromMilliseconds(500)));
    }

    [Fact]
    public async Task Subscribe_to_unknown_inbox_fails()
    {
        await using var hub = await HubClient.ConnectAsync(factory);

        var error = await Assert.ThrowsAsync<HubException>(() => hub.SubscribeAsync(InboxToken.New().Value));

        Assert.Contains("inbox_not_found", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Subscribe_to_expired_inbox_fails()
    {
        var inbox = await _client.CreateInboxAsync(ttlMinutes: 5);
        factory.Time.Advance(TimeSpan.FromMinutes(6));
        await using var hub = await HubClient.ConnectAsync(factory);

        var error = await Assert.ThrowsAsync<HubException>(() => hub.SubscribeAsync(inbox.Token));

        Assert.Contains("inbox_expired", error.Message, StringComparison.Ordinal);
    }
}
