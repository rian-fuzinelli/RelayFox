using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RelayFox.Api.Modules.Identity.Domain;
using RelayFox.Api.Modules.Identity.Features;
using RelayFox.Api.Modules.Workspaces.Domain;
using RelayFox.Api.Modules.Workspaces.Features;
using RelayFox.Api.Shared.Persistence;
using RelayFox.IntegrationTests.Infrastructure;
using RelayFox.IntegrationTests.Timeline;

namespace RelayFox.IntegrationTests.Identity;

public sealed class AuthTests(RelayFoxApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string NewEmail() => $"user-{Guid.NewGuid():N}@relayfox.test";

    [Fact]
    public async Task Register_login_and_me()
    {
        var email = NewEmail();
        var registered = await factory.RegisterAsync("  " + email.ToUpperInvariant() + " ");
        using var anonymous = factory.CreateAnonymousClient();

        var login = await anonymous.PostAsJsonAsync("/api/auth/login", new CredentialsBody(email, RelayFoxApiFactory.DefaultPassword), Ct);
        var tokens = (await login.Content.ReadFromJsonAsync<AuthResponse>(Ct))!;
        var me = await factory.CreateClientFor(tokens.AccessToken).GetFromJsonAsync<UserResponse>("/api/me", Ct);
        var anonymousMe = await anonymous.GetAsync("/api/me", Ct);

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Equal(registered.User.Id, me!.Id);
        Assert.Equal(email.ToUpperInvariant(), me.Email);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousMe.StatusCode);
    }

    [Fact]
    public async Task Duplicate_email_conflicts_ignoring_case()
    {
        var email = NewEmail();
        await factory.RegisterAsync(email);
        using var anonymous = factory.CreateAnonymousClient();

        var response = await anonymous.PostAsJsonAsync("/api/auth/register", new CredentialsBody(email.ToUpperInvariant(), "another-password"), Ct);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Theory]
    [InlineData("not-an-email", "long-enough-password")]
    [InlineData("a@b.test", "short")]
    public async Task Invalid_registration_is_400(string email, string password)
    {
        using var anonymous = factory.CreateAnonymousClient();

        var response = await anonymous.PostAsJsonAsync("/api/auth/register", new CredentialsBody(email, password), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Wrong_password_and_unknown_email_look_the_same()
    {
        var email = NewEmail();
        await factory.RegisterAsync(email);
        using var anonymous = factory.CreateAnonymousClient();

        var wrong = await anonymous.PostAsJsonAsync("/api/auth/login", new CredentialsBody(email, "wrong-password-123"), Ct);
        var unknown = await anonymous.PostAsJsonAsync("/api/auth/login", new CredentialsBody(NewEmail(), "wrong-password-123"), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        var wrongBody = await wrong.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>(Ct);
        var unknownBody = await unknown.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>(Ct);
        Assert.Equal(wrongBody.GetProperty("code").GetString(), unknownBody.GetProperty("code").GetString());
        Assert.Equal(wrongBody.GetProperty("detail").GetString(), unknownBody.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Refresh_rotates_and_reuse_revokes_the_family()
    {
        var first = await factory.RegisterAsync(NewEmail());
        using var anonymous = factory.CreateAnonymousClient();

        var rotated = await anonymous.PostAsJsonAsync("/api/auth/refresh", new RefreshBody(first.RefreshToken), Ct);
        var second = (await rotated.Content.ReadFromJsonAsync<AuthResponse>(Ct))!;
        var reused = await anonymous.PostAsJsonAsync("/api/auth/refresh", new RefreshBody(first.RefreshToken), Ct);
        var afterReuse = await anonymous.PostAsJsonAsync("/api/auth/refresh", new RefreshBody(second.RefreshToken), Ct);

        Assert.Equal(HttpStatusCode.OK, rotated.StatusCode);
        Assert.NotEqual(first.RefreshToken, second.RefreshToken);
        Assert.Equal(HttpStatusCode.Unauthorized, reused.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, afterReuse.StatusCode);
    }

    [Fact]
    public async Task Logout_revokes_the_session()
    {
        var session = await factory.RegisterAsync(NewEmail());
        using var anonymous = factory.CreateAnonymousClient();

        var logout = await anonymous.PostAsJsonAsync("/api/auth/logout", new RefreshBody(session.RefreshToken), Ct);
        var refresh = await anonymous.PostAsJsonAsync("/api/auth/refresh", new RefreshBody(session.RefreshToken), Ct);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }

    [Fact]
    public async Task Expired_refresh_token_is_rejected()
    {
        var session = await factory.RegisterAsync(NewEmail());
        factory.Time.Advance(TimeSpan.FromDays(31));
        using var anonymous = factory.CreateAnonymousClient();

        var refresh = await anonymous.PostAsJsonAsync("/api/auth/refresh", new RefreshBody(session.RefreshToken), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }

    [Fact]
    public async Task Tampered_or_missing_jwt_is_401()
    {
        using var tampered = factory.CreateClientFor(factory.AccessToken[..^4] + "AAAA");
        using var anonymous = factory.CreateAnonymousClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await tampered.GetAsync("/api/me", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsync("/api/workspaces", null, Ct)).StatusCode);
    }

    [Fact]
    public async Task Every_workspace_route_rejects_anonymous_callers()
    {
        using var client = factory.CreateClient();
        var workspace = await client.CreateWorkspaceAsync();
        using var anonymous = factory.CreateAnonymousClient();
        var routes = factory.Services.GetServices<EndpointDataSource>()
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText?.StartsWith("/api/workspaces/{token}", StringComparison.Ordinal) == true)
            .SelectMany(e => (e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["GET"]).Select(m => (Method: m, Pattern: e.RoutePattern.RawText!)))
            .Distinct()
            .ToList();

        Assert.True(routes.Count >= 40, $"only {routes.Count} workspace routes found");
        foreach (var (method, pattern) in routes)
        {
            var url = System.Text.RegularExpressions.Regex.Replace(pattern.Replace("{token}", workspace.Token, StringComparison.Ordinal), @"\{[^}]+\}", Guid.NewGuid().ToString());
            using var request = new HttpRequestMessage(new HttpMethod(method), url) { Content = JsonContent.Create(new { }) };
            var response = await anonymous.SendAsync(request, Ct);
            Assert.True(response.StatusCode == HttpStatusCode.Unauthorized, $"{method} {pattern} answered {(int)response.StatusCode} without credentials");
        }
    }

    [Fact]
    public async Task Secrets_are_never_stored_in_plain_text()
    {
        var session = await factory.RegisterAsync(NewEmail());
        using var client = factory.CreateClientFor(session.AccessToken);
        var workspace = await client.CreateWorkspaceAsync();
        var key = (await (await client.PostAsJsonAsync($"/api/workspaces/{workspace.Token}/api-keys", new ApiKeyBody("ci"), Ct))
            .Content.ReadFromJsonAsync<CreatedApiKeyResponse>(Ct))!;

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RelayFoxDbContext>();
        var user = await db.Set<User>().AsNoTracking().SingleAsync(u => u.Id == session.User.Id, Ct);
        var refreshHashes = await db.Set<RefreshToken>().AsNoTracking().Where(t => t.UserId == session.User.Id).Select(t => t.TokenHash).ToListAsync(Ct);
        var storedKey = await db.Set<ApiKey>().AsNoTracking().SingleAsync(k => k.Id == key.Id, Ct);

        Assert.DoesNotContain(RelayFoxApiFactory.DefaultPassword, user.PasswordHash, StringComparison.Ordinal);
        Assert.DoesNotContain(session.RefreshToken, refreshHashes);
        Assert.Equal(RefreshToken.Hash(session.RefreshToken), Assert.Single(refreshHashes));
        Assert.NotEqual(key.Key, storedKey.Hash);
        Assert.StartsWith(storedKey.Prefix, key.Key, StringComparison.Ordinal);
        Assert.True(storedKey.Prefix.Length < key.Key.Length / 2);
    }

    [Fact]
    public async Task Timeline_hub_requires_a_credential()
    {
        using var client = factory.CreateClient();
        var workspace = await client.CreateWorkspaceAsync();
        await using var anonymous = await TimelineHubClient.ConnectAsync(factory, anonymous: true);
        await using var stranger = await TimelineHubClient.ConnectAsync(factory, (await factory.RegisterAsync(NewEmail())).AccessToken);
        await using var owner = await TimelineHubClient.ConnectAsync(factory);

        await Assert.ThrowsAsync<HubException>(() => anonymous.SubscribeAsync(workspace.Token));
        await Assert.ThrowsAsync<HubException>(() => stranger.SubscribeAsync(workspace.Token));
        await owner.SubscribeAsync(workspace.Token);
    }
}
