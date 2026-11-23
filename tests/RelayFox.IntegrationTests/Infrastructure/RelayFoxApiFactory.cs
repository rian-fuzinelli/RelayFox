using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using RelayFox.Api.Modules.Identity.Features;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using RelayFox.Api.Modules.Mocks.Contracts;
using RelayFox.Api.Modules.Replay.Contracts;
using RelayFox.Api.Modules.Requests.Contracts;
using RelayFox.Api.Modules.Webhooks.Contracts;
using RelayFox.Api.Modules.Webhooks.Domain;
using RelayFox.Api.Shared.Messaging;
using RelayFox.Api.Shared.Persistence;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;

namespace RelayFox.IntegrationTests.Infrastructure;

public sealed class RelayFoxApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string PublicBaseUrl = "https://relayfox.test";
    public const int MaxBodyBytes = 64 * 1024;
    public const int MaxResponseBodyBytes = 64 * 1024;
    public const string AllowedOrigin = "https://app.relayfox.test";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly RedisContainer _redis = new RedisBuilder("redis:7-alpine").Build();

    public const string DefaultPassword = "correct-horse-battery";

    private readonly string _signingKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));

    public FakeTimeProvider Time { get; } = new(DateTimeOffset.UtcNow);

    /// <summary>Access token of the default test user; every client from <c>CreateClient()</c> sends it.</summary>
    public string AccessToken { get; private set; } = string.Empty;

    public UserResponse DefaultUser { get; private set; } = null!;

    public RecordingWebhookReceivedHandler WebhookReceivedHandler { get; } = new();

    public RecordingRequestExecutedHandler RequestExecutedHandler { get; } = new();

    public RecordingHandler<MockCallReceived> MockCallHandler { get; } = new();

    public RecordingHandler<ReplayCompleted> ReplayHandler { get; } = new();

    public RecordingHandler<CollectionRunCompleted> RunHandler { get; } = new();

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _redis.StartAsync());

        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<RelayFoxDbContext>().Database.MigrateAsync();

        var registered = await RegisterAsync($"default-{Guid.NewGuid():N}@relayfox.test");
        AccessToken = registered.AccessToken;
        DefaultUser = registered.User;
    }

    /// <summary>Registers a user with an anonymous client and returns its tokens.</summary>
    public async Task<AuthResponse> RegisterAsync(string email, string password = DefaultPassword)
    {
        using var anonymous = CreateAnonymousClient();
        var response = await anonymous.PostAsJsonAsync("/api/auth/register", new CredentialsBody(email, password));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
    }

    /// <summary>Resolves a workspace id outside an HTTP request, as the default test user.</summary>
    public async Task<Guid> WorkspaceIdAsync(string token)
    {
        await using var scope = Services.CreateAsyncScope();
        var access = scope.ServiceProvider.GetRequiredService<RelayFox.Api.Modules.Workspaces.Contracts.IWorkspaceAccess>();
        var resolved = await access.ResolveAsync(token, new RelayFox.Api.Modules.Identity.Contracts.Caller(DefaultUser.Id, null), TestContext.Current.CancellationToken);
        return resolved.Value.Id;
    }

    public HttpClient CreateAnonymousClient()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = null;
        return client;
    }

    public HttpClient CreateClientFor(string accessToken)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }

    protected override void ConfigureClient(HttpClient client)
    {
        base.ConfigureClient(client);
        if (AccessToken.Length > 0)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AccessToken);
        }
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
        await _redis.DisposeAsync();
    }

    public async Task<CapturedEvent?> FindEventAsync(Guid id)
    {
        await using var scope = Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<RelayFoxDbContext>()
            .Set<CapturedEvent>()
            .AsNoTracking()
            .SingleOrDefaultAsync(e => e.Id == id, TestContext.Current.CancellationToken);
    }

    public async Task<int> CountEventsAsync(string token)
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RelayFoxDbContext>();
        var inboxToken = InboxToken.FromTrusted(token);
        return await db.Set<CapturedEvent>()
            .Join(db.Set<Inbox>().Where(i => i.Token == inboxToken), e => e.InboxId, i => i.Id, (e, _) => e)
            .CountAsync(TestContext.Current.CancellationToken);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Postgres", _postgres.GetConnectionString());
        builder.UseSetting("ConnectionStrings:Redis", _redis.GetConnectionString());
        // The retention timer stays off in tests; RetentionTests run purges explicitly.
        builder.UseSetting("Retention:Enabled", "false");
        builder.UseSetting("Webhooks:PublicBaseUrl", PublicBaseUrl);
        builder.UseSetting("Auth:SigningKey", _signingKey);
        builder.UseSetting("Auth:AccessTokenMinutes", "5256000");
        builder.UseSetting("Webhooks:MaxBodyBytes", MaxBodyBytes.ToString(CultureInfo.InvariantCulture));
        builder.UseSetting("Requests:Outbound:AllowedNetworks:0", "127.0.0.1/32");
        builder.UseSetting("Requests:Outbound:MaxResponseBodyBytes", MaxResponseBodyBytes.ToString(CultureInfo.InvariantCulture));
        builder.UseSetting("RateLimiting:Public:PermitLimit", "1000000");
        builder.UseSetting("RateLimiting:Api:PermitLimit", "1000000");
        builder.UseSetting("Cors:AllowedOrigins:0", AllowedOrigin);

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Time);
            services.AddSingleton<IIntegrationEventHandler<WebhookReceived>>(WebhookReceivedHandler);
            services.AddSingleton<IIntegrationEventHandler<RequestExecuted>>(RequestExecutedHandler);
            services.AddSingleton<IIntegrationEventHandler<MockCallReceived>>(MockCallHandler);
            services.AddSingleton<IIntegrationEventHandler<ReplayCompleted>>(ReplayHandler);
            services.AddSingleton<IIntegrationEventHandler<CollectionRunCompleted>>(RunHandler);
        });
    }
}
