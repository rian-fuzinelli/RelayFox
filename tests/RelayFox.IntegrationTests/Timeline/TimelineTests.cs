using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using RelayFox.Api.Modules.Replay.Features;
using RelayFox.Api.Modules.Requests.Contracts;
using RelayFox.Api.Modules.Timeline.Domain;
using RelayFox.Api.Modules.Timeline.Features;
using RelayFox.Api.Modules.Timeline.Realtime;
using RelayFox.Api.Modules.Workspaces.Contracts;
using RelayFox.Api.Shared.Messaging;
using RelayFox.Api.Shared.Persistence;
using RelayFox.IntegrationTests.Collections;
using RelayFox.IntegrationTests.Infrastructure;
using RelayFox.IntegrationTests.Mocks;
using RelayFox.IntegrationTests.Replay;

namespace RelayFox.IntegrationTests.Timeline;

public sealed class TimelineTests(RelayFoxApiFactory factory, TargetServer target)
{
    private readonly HttpClient _client = factory.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<(string Inbox, Guid EventId)> CaptureAsync(string inboxToken)
    {
        var eventId = await _client.CaptureAsync(inboxToken, "/hook", JsonContent.Create(new { ok = true }));
        return (inboxToken, eventId);
    }

    [Fact]
    public async Task Every_kind_of_activity_becomes_one_entry()
    {
        var workspace = (await _client.CreateWorkspaceAsync()).Token;
        var inbox = await _client.CreateInboxAsync();
        await _client.LinkInboxAsync(workspace, inbox.Token);

        factory.Time.Advance(TimeSpan.FromSeconds(1));
        var (_, eventId) = await CaptureAsync(inbox.Token);
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        var execution = await _client.ExecuteAsync(workspace, ApiClientExtensions.Get(target.Url("/status/200")));
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        var mock = await _client.CreateMockAsync(workspace);
        await _client.GetAsync(mock.MockPath("/none"), Ct);
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        var replay = await _client.ReplayEventAsync(workspace, new EventReplayBody(inbox.Token, eventId, target.Url("/echo"), null, null, null));
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        var collection = await _client.CreateCollectionAsync(workspace, "C");
        var saved = await _client.SaveRequestAsync(workspace, "r", target.Url("/status/500"));
        await _client.PlaceAsync(workspace, saved.Id, collection.Id);
        var run = await _client.StartRunAsync(workspace, collection.Id, new RunBody(null, null, null));

        var timeline = await _client.TimelineAsync(workspace);

        // The run and its item execution happen at the same (fake) instant, so only their pair is ordered.
        Assert.Equal(["execution", "run"], timeline.Items.Take(2).Select(e => e.Kind).Order());
        Assert.Equal(["execution", "replay"], timeline.Items.Skip(2).Take(2).Select(e => e.Kind).Order());
        Assert.Equal(["mock_call", "execution", "webhook"], timeline.Items.Skip(4).Select(e => e.Kind));
        var runEntry = timeline.Items.Single(e => e.Kind == "run");
        Assert.Equal(run.Id, runEntry.Source.Id);
        Assert.True(runEntry.IsFailure);
        Assert.Contains(timeline.Items, e => e.Kind == "replay" && e.Source.Id == replay.Id);
        Assert.True(timeline.Items[4].IsFailure);
        Assert.Equal(execution.Id, timeline.Items[5].Source.Id);
        Assert.False(timeline.Items[5].IsFailure);
        Assert.Equal(eventId, timeline.Items[6].Source.Id);
        Assert.Equal($"/api/inboxes/{inbox.Token}/events/{eventId}", timeline.Items[6].DetailUrl);
        Assert.Equal($"/api/workspaces/{workspace}/executions/{execution.Id}", timeline.Items[5].DetailUrl);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync(timeline.Items[4].DetailUrl, Ct)).StatusCode);
    }

    [Fact]
    public async Task Duplicate_events_are_recorded_once()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var execution = await _client.ExecuteAsync(workspace.Token, ApiClientExtensions.Get(target.Url("/status/200")));
        var duplicate = new RequestExecuted(execution.Id, Guid.Empty, null, "GET", "x", "success", 200, 1, execution.StartedAt, null, null);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var resolved = await scope.ServiceProvider.GetRequiredService<IWorkspaceAccess>().ResolveAsync(workspace.Token, Ct);
            await scope.ServiceProvider.GetRequiredService<IIntegrationEventPublisher>().PublishAsync(duplicate with { WorkspaceId = resolved.Value.Id }, Ct);
        }

        Assert.Single((await _client.TimelineAsync(workspace.Token)).Items);
    }

    [Fact]
    public async Task Filters_by_kind_period_and_result_with_paging()
    {
        var workspace = (await _client.CreateWorkspaceAsync()).Token;
        var start = factory.Time.GetUtcNow();
        for (var index = 0; index < 4; index++)
        {
            factory.Time.Advance(TimeSpan.FromMinutes(1));
            await _client.ExecuteAsync(workspace, ApiClientExtensions.Get(target.Url(index % 2 == 0 ? "/status/200" : "/status/503")));
        }

        var mock = await _client.CreateMockAsync(workspace);
        await _client.GetAsync(mock.MockPath("/x"), Ct);

        var failures = await _client.TimelineAsync(workspace, "?kinds=execution&result=failure");
        var period = await _client.TimelineAsync(workspace, $"?kinds=execution&from={Uri.EscapeDataString(start.AddMinutes(2).ToString("O"))}&to={Uri.EscapeDataString(start.AddMinutes(3).ToString("O"))}");
        var mocks = await _client.TimelineAsync(workspace, "?kinds=mock_call,replay");
        var page1 = await _client.TimelineAsync(workspace, "?limit=3");
        var page2 = await _client.TimelineAsync(workspace, $"?limit=3&cursor={page1.NextCursor}");
        var inverted = await _client.GetAsync($"/api/workspaces/{workspace}/timeline?from=2026-12-01T00:00:00Z&to=2026-11-01T00:00:00Z", Ct);
        var badKind = await _client.GetAsync($"/api/workspaces/{workspace}/timeline?kinds=nope", Ct);

        Assert.Equal(2, failures.Items.Count);
        Assert.All(failures.Items, e => Assert.Equal(503, e.Summary.StatusCode));
        Assert.Equal(2, period.Items.Count);
        Assert.Equal(["mock_call"], mocks.Items.Select(e => e.Kind));
        Assert.Equal(5, page1.Items.Count + page2.Items.Count);
        Assert.Null(page2.NextCursor);
        Assert.Equal(HttpStatusCode.BadRequest, inverted.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, badKind.StatusCode);
    }

    [Fact]
    public async Task Workspaces_are_isolated()
    {
        var owner = (await _client.CreateWorkspaceAsync()).Token;
        var other = (await _client.CreateWorkspaceAsync()).Token;
        await _client.ExecuteAsync(owner, ApiClientExtensions.Get(target.Url("/status/200")));
        var entry = (await _client.TimelineAsync(owner)).Items.Single();

        Assert.Empty((await _client.TimelineAsync(other)).Items);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/workspaces/{other}/timeline/{entry.Id}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/workspaces/{other}/timeline/{entry.Id}/chain", Ct)).StatusCode);
        Assert.Equal(entry.Id, (await _client.GetFromJsonAsync<TimelineEntryDto>($"/api/workspaces/{owner}/timeline/{entry.Id}", TestJson.Options, Ct))!.Id);
    }

    [Fact]
    public async Task Inbox_link_lifecycle_controls_which_webhooks_enter()
    {
        var workspace = (await _client.CreateWorkspaceAsync()).Token;
        var other = (await _client.CreateWorkspaceAsync()).Token;
        var inbox = await _client.CreateInboxAsync();

        await CaptureAsync(inbox.Token);
        await _client.LinkInboxAsync(workspace, inbox.Token);
        await _client.LinkInboxAsync(workspace, inbox.Token);
        var conflict = await _client.PutAsync($"/api/workspaces/{other}/inboxes/{inbox.Token}", null, Ct);
        var unknown = await _client.PutAsync($"/api/workspaces/{workspace}/inboxes/AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA", null, Ct);
        var (_, linkedEvent) = await CaptureAsync(inbox.Token);
        var list = await _client.GetFromJsonAsync<RelayFox.Api.Modules.Webhooks.Features.InboxLinkList>($"/api/workspaces/{workspace}/inboxes", TestJson.Options, Ct);
        var foreignUnlink = await _client.DeleteAsync($"/api/workspaces/{other}/inboxes/{inbox.Token}", Ct);
        var unlink = await _client.DeleteAsync($"/api/workspaces/{workspace}/inboxes/{inbox.Token}", Ct);
        await CaptureAsync(inbox.Token);

        var webhooks = (await _client.TimelineAsync(workspace, "?kinds=webhook")).Items;
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Contains("webhooks.inbox_linked_elsewhere", await conflict.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(inbox.Token, list!.Items.Single().InboxToken);
        Assert.Equal(HttpStatusCode.NotFound, foreignUnlink.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, unlink.StatusCode);
        Assert.Equal([linkedEvent], webhooks.Select(e => e.Source.Id));
    }

    [Fact]
    public async Task Chain_of_a_webhook_replay_goes_both_ways()
    {
        var workspace = (await _client.CreateWorkspaceAsync()).Token;
        var inbox = await _client.CreateInboxAsync();
        await _client.LinkInboxAsync(workspace, inbox.Token);
        var (_, eventId) = await CaptureAsync(inbox.Token);
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        var replay = await _client.ReplayEventAsync(workspace, new EventReplayBody(inbox.Token, eventId, target.Url("/echo"), null, null, null));
        await _client.ExecuteAsync(workspace, ApiClientExtensions.Get(target.Url("/status/200")));

        var entries = (await _client.TimelineAsync(workspace)).Items;
        var replayEntry = entries.Single(e => e.Kind == "replay");
        var executionEntry = entries.Single(e => e.Kind == "execution" && e.Source.Id == replay.ExecutionId);
        var unrelated = entries.Single(e => e.Kind == "execution" && e.Source.Id != replay.ExecutionId);

        var fromReplay = await _client.ChainAsync(workspace, replayEntry.Id);
        var fromExecution = await _client.ChainAsync(workspace, executionEntry.Id);
        var alone = await _client.ChainAsync(workspace, unrelated.Id);

        Assert.Equal(["execution", "replay", "webhook"], fromReplay.Items.Select(i => i.Source.Kind).Order());
        Assert.Equal(["execution", "replay", "webhook"], fromExecution.Items.Select(i => i.Source.Kind).Order());
        Assert.All(fromReplay.Items, i => Assert.NotNull(i.Entry));
        Assert.Equal([unrelated.Id], alone.Items.Select(i => i.Entry!.Id));
    }

    [Fact]
    public async Task Chain_shows_refs_without_entries_and_run_executions()
    {
        var workspace = (await _client.CreateWorkspaceAsync()).Token;
        var inbox = await _client.CreateInboxAsync();
        var (_, earlyEvent) = await CaptureAsync(inbox.Token);
        var replay = await _client.ReplayEventAsync(workspace, new EventReplayBody(inbox.Token, earlyEvent, target.Url("/echo"), null, null, null));
        var collection = await _client.CreateCollectionAsync(workspace, "C");
        foreach (var name in new[] { "a", "b" })
        {
            var saved = await _client.SaveRequestAsync(workspace, name, target.Url("/status/200"));
            await _client.PlaceAsync(workspace, saved.Id, collection.Id);
        }

        var run = await _client.StartRunAsync(workspace, collection.Id, new RunBody(null, null, null));
        var entries = (await _client.TimelineAsync(workspace)).Items;

        var replayChain = await _client.ChainAsync(workspace, entries.Single(e => e.Kind == "replay").Id);
        var runChain = await _client.ChainAsync(workspace, entries.Single(e => e.Kind == "run").Id);

        var missing = Assert.Single(replayChain.Items, i => i.Entry is null);
        Assert.Equal(("webhook", earlyEvent), (missing.Source.Kind, missing.Source.Id));
        Assert.Contains(replayChain.Items, i => i.Source.Id == replay.ExecutionId && i.Entry is not null);
        Assert.Equal(
            run.Items.Select(i => i.ExecutionId!.Value).Order(),
            runChain.Items.Where(i => i.Source.Kind == "execution").Select(i => i.Source.Id).Order());
    }

    [Fact]
    public async Task Secrets_never_appear_in_the_timeline()
    {
        var secret = $"leak-probe-{Guid.NewGuid():N}";
        var workspace = (await _client.CreateWorkspaceAsync()).Token;
        await _client.PutVariablesAsync(workspace, [new("key", secret, true)]);
        await _client.ExecuteAsync(workspace, ApiClientExtensions.Get(target.Url("/echo") + "?k={{key}}"));

        var raw = await _client.GetStringAsync($"/api/workspaces/{workspace}/timeline", Ct);

        Assert.Contains("execution", raw, StringComparison.Ordinal);
        Assert.DoesNotContain(secret, raw, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Subscribers_receive_entries_live_and_only_for_their_workspace()
    {
        var workspace = (await _client.CreateWorkspaceAsync()).Token;
        var other = (await _client.CreateWorkspaceAsync()).Token;
        await using var hub = await TimelineHubClient.ConnectAsync(factory);
        await using var otherHub = await TimelineHubClient.ConnectAsync(factory);
        await hub.SubscribeAsync(workspace);
        await otherHub.SubscribeAsync(other);

        var watch = Stopwatch.StartNew();
        var execution = await _client.ExecuteAsync(workspace, ApiClientExtensions.Get(target.Url("/status/200")));
        var received = await hub.WaitForAsync(e => e.Source.Id == execution.Id, TimeSpan.FromSeconds(5));
        watch.Stop();
        var leaked = await otherHub.WaitForAsync(e => e.Source.Id == execution.Id, TimeSpan.FromMilliseconds(500));

        Assert.NotNull(received);
        Assert.Equal("execution", received.Kind);
        Assert.Null(received.DetailUrl);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(1), $"took {watch.Elapsed.TotalMilliseconds:F0} ms");
        Assert.Null(leaked);
    }

    [Fact]
    public async Task Invalid_workspace_token_cannot_subscribe()
    {
        await using var hub = await TimelineHubClient.ConnectAsync(factory);

        var error = await Assert.ThrowsAsync<HubException>(() => hub.SubscribeAsync("not-a-workspace"));

        Assert.Contains("workspace_not_found", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Timeline_failure_never_breaks_the_original_operation()
    {
        await using var broken = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ITimelineNotifier>();
            services.AddSingleton<ITimelineNotifier, ThrowingNotifier>();
        }));
        var client = broken.CreateClient();
        var workspace = (await client.CreateWorkspaceAsync()).Token;

        var execution = await client.ExecuteAsync(workspace, ApiClientExtensions.Get(target.Url("/status/200")));

        Assert.Equal("success", execution.Outcome);
        Assert.Single((await client.TimelineAsync(workspace)).Items);
    }

    [Fact]
    public async Task Filtered_listing_p95_stays_below_100ms_with_10000_entries()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var workspaceId = (await scope.ServiceProvider.GetRequiredService<IWorkspaceAccess>().ResolveAsync(workspace.Token, Ct)).Value.Id;
            var db = scope.ServiceProvider.GetRequiredService<RelayFoxDbContext>();
            var start = factory.Time.GetUtcNow().AddDays(-10);
            var kinds = Enum.GetValues<EntryKind>();
            db.AddRange(Enumerable.Range(0, 10_000).Select(index => TimelineEntry.Create(
                workspaceId,
                kinds[index % kinds.Length],
                Guid.NewGuid(),
                start.AddSeconds(index),
                new EntrySummary("GET", "https://x", index % 7 == 0 ? 500 : 200, "success", 3),
                index % 7 == 0,
                [],
                start)));
            await db.SaveChangesAsync(Ct);
        }

        for (var warmup = 0; warmup < 5; warmup++)
        {
            await _client.TimelineAsync(workspace.Token, "?kinds=execution&result=failure");
        }

        var samples = new List<double>();
        for (var index = 0; index < 50; index++)
        {
            var watch = Stopwatch.StartNew();
            var page = await _client.TimelineAsync(workspace.Token, index % 2 == 0 ? "?kinds=execution&result=failure" : "?kinds=mock_call,run&limit=100");
            watch.Stop();
            Assert.NotEmpty(page.Items);
            samples.Add(watch.Elapsed.TotalMilliseconds);
        }

        var p95 = samples.Order().ElementAt(47);
        Assert.True(p95 < 100, $"p95 was {p95:F1} ms");
    }

    private sealed class ThrowingNotifier : ITimelineNotifier
    {
        public Task EntryAddedAsync(Guid workspaceId, TimelineEntryDto entry, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("notifier down");
    }
}
