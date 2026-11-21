using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RelayFox.Api.Modules.Webhooks.Domain;
using RelayFox.Api.Modules.Webhooks.Features.CreateInbox;
using RelayFox.Api.Shared.Persistence;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Webhooks;

public sealed class CreateInboxTests(RelayFoxApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Empty_body_creates_inbox_with_default_ttl()
    {
        var response = await _client.PostAsync("/api/inboxes", content: null, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var inbox = (await response.Content.ReadFromJsonAsync<CreateInboxResponse>(TestContext.Current.CancellationToken))!;
        Assert.Equal($"/api/inboxes/{inbox.Token}", response.Headers.Location?.OriginalString);
        Assert.Equal(TimeSpan.FromMinutes(1440), inbox.ExpiresAt - inbox.CreatedAt);
        Assert.Equal($"{RelayFoxApiFactory.PublicBaseUrl}/in/{inbox.Token}", inbox.Url);
        Assert.True(InboxToken.TryParse(inbox.Token, out _));
    }

    [Fact]
    public async Task Custom_ttl_is_respected_and_inbox_is_persisted()
    {
        var inbox = await _client.CreateInboxAsync(ttlMinutes: 30);

        Assert.Equal(TimeSpan.FromMinutes(30), inbox.ExpiresAt - inbox.CreatedAt);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RelayFoxDbContext>();
        var token = InboxToken.FromTrusted(inbox.Token);
        Assert.True(await db.Set<Inbox>().AnyAsync(i => i.Token == token, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(100_000)]
    public async Task Out_of_range_ttl_returns_validation_problem(int ttl)
    {
        var response = await _client.PostAsJsonAsync("/api/inboxes", new CreateInboxRequest(ttl), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(TestContext.Current.CancellationToken);
        Assert.Contains("TtlMinutes", problem!.Errors.Keys);
    }
}
