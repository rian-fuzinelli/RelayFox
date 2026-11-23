using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Security;

public sealed class SecurityHardeningTests(RelayFoxApiFactory factory)
{
    [Fact]
    public async Task Public_catch_alls_return_429_problem_details_after_exceeding_limit()
    {
        using var limited = factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("RateLimiting:Public:PermitLimit", "2");
            b.UseSetting("RateLimiting:Public:WindowSeconds", "3600");
        });
        var client = limited.CreateClient();
        var ct = TestContext.Current.CancellationToken;
        var inbox = await client.CreateInboxAsync();

        for (var i = 0; i < 2; i++)
        {
            var ok = await client.PostAsync($"/in/{inbox.Token}/hook", new StringContent("x"), ct);
            Assert.NotEqual(HttpStatusCode.TooManyRequests, ok.StatusCode);
        }

        var rejected = await client.PostAsync($"/in/{inbox.Token}/hook", new StringContent("x"), ct);

        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.Equal("application/problem+json", rejected.Content.Headers.ContentType?.MediaType);
        var problem = await rejected.Content.ReadFromJsonAsync<ProblemDetails>(ct);
        Assert.Equal(429, problem!.Status);

        var mock = await client.GetAsync($"/mock/{inbox.Token}/x", ct);
        Assert.Equal(HttpStatusCode.TooManyRequests, mock.StatusCode);
    }

    [Fact]
    public async Task Api_has_its_own_limit()
    {
        using var limited = factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("RateLimiting:Api:PermitLimit", "1");
            b.UseSetting("RateLimiting:Api:WindowSeconds", "3600");
        });
        var client = limited.CreateClient();
        var ct = TestContext.Current.CancellationToken;

        await client.CreateInboxAsync();
        var rejected = await client.PostAsync("/api/inboxes", null, ct);

        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
    }

    [Fact]
    public async Task Cors_headers_only_for_allowed_origins()
    {
        var client = factory.CreateClient();
        var ct = TestContext.Current.CancellationToken;

        using var allowed = await SendPreflightAsync(client, RelayFoxApiFactory.AllowedOrigin, "/api/inboxes", ct);
        Assert.Equal(RelayFoxApiFactory.AllowedOrigin, Assert.Single(allowed.Headers.GetValues("Access-Control-Allow-Origin")));

        using var denied = await SendPreflightAsync(client, "https://evil.example", "/api/inboxes", ct);
        Assert.False(denied.Headers.Contains("Access-Control-Allow-Origin"));

        using var hub = await SendPreflightAsync(client, RelayFoxApiFactory.AllowedOrigin, "/hubs/timeline/negotiate", ct);
        Assert.True(hub.Headers.Contains("Access-Control-Allow-Origin"));
    }

    private static async Task<HttpResponseMessage> SendPreflightAsync(HttpClient client, string origin, string path, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Options, path);
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        return await client.SendAsync(request, ct);
    }
}
