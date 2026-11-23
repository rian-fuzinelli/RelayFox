using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using RelayFox.Api.Modules.Mocks.Domain;
using RelayFox.Api.Modules.Replay.Domain;
using RelayFox.Api.Modules.Replay.Features;
using RelayFox.Api.Modules.Requests.Domain;
using RelayFox.Api.Modules.Timeline.Domain;
using RelayFox.Api.Modules.Webhooks.Domain;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Retention;
using RelayFox.IntegrationTests.Infrastructure;
using RelayFox.IntegrationTests.Mocks;
using RelayFox.IntegrationTests.Replay;

namespace RelayFox.IntegrationTests.Retention;

public sealed class RetentionTests(RelayFoxApiFactory factory, TargetServer target)
{
    private readonly HttpClient _client = factory.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Purge_removes_old_data_keeps_recent_data_and_cascades_children()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var oldInbox = await _client.CreateInboxAsync(ttlMinutes: 5);
        var oldEventId = await _client.CaptureAsync(oldInbox.Token, "/hook", new StringContent("{}"));
        var execution = await _client.ExecuteAsync(workspace.Token, ApiClientExtensions.Get(target.Url("/echo/old")));
        var mock = await _client.CreateMockAsync(workspace.Token, "Retention");
        await _client.AddRuleAsync(workspace.Token, mock.Id, MocksClient.Rule("GET", "/ping"));
        (await _client.GetAsync(mock.MockPath("/ping"), Ct)).EnsureSuccessStatusCode();
        var replay = await _client.ReplayEventAsync(workspace.Token, new EventReplayBody(oldInbox.Token, oldEventId, target.Url("/echo/replay"), null, null, null));

        factory.Time.Advance(TimeSpan.FromDays(31));

        var recentInbox = await _client.CreateInboxAsync();
        var recentEventId = await _client.CaptureAsync(recentInbox.Token, "/hook", new StringContent("{}"));
        var recentExecution = await _client.ExecuteAsync(workspace.Token, ApiClientExtensions.Get(target.Url("/echo/new")));

        var deleted = await RunAllTasksAsync();
        Assert.True(deleted > 0);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RelayFoxDbContext>();
        var oldToken = InboxToken.FromTrusted(oldInbox.Token);
        var recentToken = InboxToken.FromTrusted(recentInbox.Token);
        var cutoff = factory.Time.GetUtcNow().AddDays(-30);

        Assert.False(await db.Set<Inbox>().AnyAsync(i => i.Token == oldToken, Ct));
        Assert.False(await db.Set<CapturedEvent>().AnyAsync(e => e.Id == oldEventId, Ct));
        Assert.True(await db.Set<Inbox>().AnyAsync(i => i.Token == recentToken, Ct));
        Assert.True(await db.Set<CapturedEvent>().AnyAsync(e => e.Id == recentEventId, Ct));

        Assert.False(await db.Set<RequestExecution>().AnyAsync(e => e.Id == execution.Id, Ct));
        Assert.True(await db.Set<RequestExecution>().AnyAsync(e => e.Id == recentExecution.Id, Ct));

        Assert.False(await db.Set<MockCall>().AnyAsync(c => c.MockServerId == mock.Id, Ct));
        Assert.True(await db.Set<MockServer>().AnyAsync(s => s.Id == mock.Id, Ct));

        Assert.False(await db.Set<ReplayRecord>().AnyAsync(r => r.Id == replay.Id, Ct));

        Assert.False(await db.Set<TimelineEntry>().AnyAsync(e => e.OccurredAt < cutoff, Ct));
        Assert.True(await db.Set<TimelineEntry>().AnyAsync(e => e.SourceId == recentExecution.Id, Ct));
    }

    [Fact]
    public async Task Expired_inbox_is_kept_until_its_grace_period_ends()
    {
        var inbox = await _client.CreateInboxAsync(ttlMinutes: 5);
        var eventId = await _client.CaptureAsync(inbox.Token, "/hook", new StringContent("{}"));

        factory.Time.Advance(TimeSpan.FromDays(6));
        await RunAllTasksAsync();
        Assert.NotNull(await factory.FindEventAsync(eventId));

        factory.Time.Advance(TimeSpan.FromDays(2));
        await RunAllTasksAsync();
        Assert.Null(await factory.FindEventAsync(eventId));
    }

    [Fact]
    public async Task Purge_deletes_in_batches_until_nothing_is_left()
    {
        for (var i = 0; i < 5; i++)
        {
            await _client.CreateInboxAsync(ttlMinutes: 5);
        }

        factory.Time.Advance(TimeSpan.FromDays(8));

        await using var app = factory.WithWebHostBuilder(b => b.UseSetting("Retention:BatchSize", "2"));
        await using var scope = app.Services.CreateAsyncScope();
        var task = scope.ServiceProvider.GetServices<IRetentionTask>().Single(t => t.Name == "webhooks");
        var now = factory.Time.GetUtcNow();

        var deleted = await task.PurgeAsync(now, Ct);

        Assert.True(deleted >= 5);
        var db = scope.ServiceProvider.GetRequiredService<RelayFoxDbContext>();
        var cutoff = now.AddDays(-7);
        Assert.False(await db.Set<Inbox>().AnyAsync(i => i.ExpiresAt < cutoff, Ct));
    }

    [Fact]
    public async Task A_failing_task_does_not_stop_the_others()
    {
        var inbox = await _client.CreateInboxAsync(ttlMinutes: 5);
        var eventId = await _client.CaptureAsync(inbox.Token, "/hook", new StringContent("{}"));
        factory.Time.Advance(TimeSpan.FromDays(8));

        await using var app = factory.WithWebHostBuilder(b => b.ConfigureTestServices(services =>
            services.AddScoped<IRetentionTask, ThrowingTask>()));
        var runner = app.Services.GetRequiredService<RetentionRunner>();

        await runner.RunOnceAsync(Ct);

        Assert.Null(await factory.FindEventAsync(eventId));
    }

    [Fact]
    public void Every_module_registers_a_retention_task()
    {
        using var scope = factory.Services.CreateScope();
        var names = scope.ServiceProvider.GetServices<IRetentionTask>().Select(t => t.Name).Order().ToArray();
        Assert.Equal(["mocks", "replay", "requests", "timeline", "webhooks"], names);
    }

    [Fact]
    public void Disabled_retention_does_not_register_the_hosted_service()
    {
        Assert.DoesNotContain(factory.Services.GetServices<IHostedService>(), s => s is RetentionService);
    }

    [Fact]
    public async Task Enabled_retention_registers_the_hosted_service_with_defaults()
    {
        await using var app = factory.WithWebHostBuilder(b => b.UseSetting("Retention:Enabled", "true"));

        Assert.Contains(app.Services.GetServices<IHostedService>(), s => s is RetentionService);
        var options = app.Services.GetRequiredService<IOptions<RetentionOptions>>().Value;
        Assert.Equal(TimeSpan.FromHours(1), options.Interval);
        Assert.Equal(7, options.ExpiredInboxDays);
        Assert.Equal(30, options.ExecutionDays);
        Assert.Equal(1_000, options.BatchSize);
    }

    [Fact]
    public async Task Invalid_options_fail_on_start()
    {
        await using var app = factory.WithWebHostBuilder(b => b.UseSetting("Retention:Interval", "00:00:05"));

        Assert.Throws<OptionsValidationException>(() => app.Services);
    }

    private Task<int> RunAllTasksAsync() =>
        factory.Services.GetRequiredService<RetentionRunner>().RunOnceAsync(Ct);

    private sealed class ThrowingTask : IRetentionTask
    {
        public string Name => "throwing";

        public Task<int> PurgeAsync(DateTimeOffset now, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("boom");
    }
}
