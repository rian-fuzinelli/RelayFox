using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RelayFox.Api.Modules.Environments.Contracts;
using RelayFox.Api.Modules.Mocks.Domain;
using RelayFox.Api.Modules.Mocks.Features;
using RelayFox.Api.Shared.Persistence;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Mocks;

public sealed class MockManagementTests(RelayFoxApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Mock_server_crud_round_trip()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var mock = await _client.CreateMockAsync(workspace.Token, "Pagamentos", "staging");
        await _client.AddRuleAsync(workspace.Token, mock.Id, MocksClient.Rule("GET", "/x"));

        var list = await _client.GetFromJsonAsync<MockServerList>($"/api/workspaces/{workspace.Token}/mocks", TestJson.Options, Ct);
        var update = await _client.PutAsJsonAsync($"/api/workspaces/{workspace.Token}/mocks/{mock.Id}", new MockServerBody("Billing", null), Ct);
        var updated = (await update.Content.ReadFromJsonAsync<MockServerResponse>(TestJson.Options, Ct))!;
        var delete = await _client.DeleteAsync($"/api/workspaces/{workspace.Token}/mocks/{mock.Id}", Ct);
        var after = await _client.GetAsync($"/api/workspaces/{workspace.Token}/mocks/{mock.Id}", Ct);

        Assert.Equal($"{RelayFoxApiFactory.PublicBaseUrl}/mock/{mock.Token}", mock.Url);
        Assert.Equal("staging", mock.Environment);
        Assert.Equal(1, list!.Items.Single().RuleCount);
        Assert.Equal("Billing", updated.Name);
        Assert.Null(updated.Environment);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, after.StatusCode);
    }

    [Fact]
    public async Task Duplicate_name_conflicts_ignoring_case()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        await _client.CreateMockAsync(workspace.Token, "Pagamentos");

        var response = await _client.PostAsJsonAsync($"/api/workspaces/{workspace.Token}/mocks", new MockServerBody(" PAGAMENTOS ", null), Ct);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("mocks.name_conflict", await response.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    [Fact]
    public async Task At_most_twenty_mock_servers_per_workspace()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        for (var index = 0; index < MockServer.MaxPerWorkspace; index++)
        {
            await _client.CreateMockAsync(workspace.Token, $"m{index}");
        }

        var response = await _client.PostAsJsonAsync($"/api/workspaces/{workspace.Token}/mocks", new MockServerBody("extra", null), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("mocks.limit_exceeded", await response.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Other_workspaces_cannot_see_the_mock()
    {
        var owner = await _client.CreateWorkspaceAsync();
        var other = await _client.CreateWorkspaceAsync();
        var mock = await _client.CreateMockAsync(owner.Token);

        var get = await _client.GetAsync($"/api/workspaces/{other.Token}/mocks/{mock.Id}", Ct);
        var rules = await _client.GetAsync($"/api/workspaces/{other.Token}/mocks/{mock.Id}/rules", Ct);
        var calls = await _client.GetAsync($"/api/workspaces/{other.Token}/mocks/{mock.Id}/calls", Ct);

        Assert.All([get, rules, calls], r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
    }

    [Fact]
    public async Task Rule_crud_round_trip_ordered_by_priority()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var mock = await _client.CreateMockAsync(workspace.Token);
        var late = await _client.AddRuleAsync(workspace.Token, mock.Id, MocksClient.Rule("GET", "/b", name: "late", priority: 5));
        var early = await _client.AddRuleAsync(workspace.Token, mock.Id, MocksClient.Rule("POST", "/a", name: "early", priority: 1, body: "AAE=", encoding: "base64"));

        var list = await _client.GetFromJsonAsync<RuleList>($"/api/workspaces/{workspace.Token}/mocks/{mock.Id}/rules", TestJson.Options, Ct);
        var put = await _client.PutAsJsonAsync($"/api/workspaces/{workspace.Token}/mocks/{mock.Id}/rules/{late.Id}", MocksClient.Rule("GET", "/b2", name: "late", enabled: false), Ct);
        var updated = (await put.Content.ReadFromJsonAsync<RuleResponse>(TestJson.Options, Ct))!;
        var delete = await _client.DeleteAsync($"/api/workspaces/{workspace.Token}/mocks/{mock.Id}/rules/{early.Id}", Ct);
        var gone = await _client.GetAsync($"/api/workspaces/{workspace.Token}/mocks/{mock.Id}/rules/{early.Id}", Ct);

        Assert.Equal(["early", "late"], list!.Items.Select(r => r.Name));
        Assert.Equal("AAE=", list.Items[0].Response.Body);
        Assert.Equal("/b2", updated.Path);
        Assert.False(updated.Enabled);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
    }

    [Theory]
    [InlineData("GET", "/orders/{}", "mocks.invalid_pattern")]
    [InlineData("GET", "/files/*/x", "mocks.invalid_pattern")]
    [InlineData("GET", "/orders/{id}/{id}", "mocks.invalid_pattern")]
    [InlineData("FETCH", "/x", "Method")]
    public async Task Invalid_rules_are_rejected(string method, string path, string expected)
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var mock = await _client.CreateMockAsync(workspace.Token);

        var response = await _client.PostAsJsonAsync($"/api/workspaces/{workspace.Token}/mocks/{mock.Id}/rules", MocksClient.Rule(method, path), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(expected, await response.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Content-Length")]
    [InlineData("transfer-encoding")]
    public async Task Forbidden_response_headers_are_rejected(string header)
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var mock = await _client.CreateMockAsync(workspace.Token);

        var response = await _client.PostAsJsonAsync(
            $"/api/workspaces/{workspace.Token}/mocks/{mock.Id}/rules",
            MocksClient.Rule("GET", "/x", headers: new() { [header] = ["1"] }),
            Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("mocks.forbidden_response_header", await response.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(30_001)]
    public async Task Delay_must_be_within_range(int delayMs)
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var mock = await _client.CreateMockAsync(workspace.Token);

        var response = await _client.PostAsJsonAsync($"/api/workspaces/{workspace.Token}/mocks/{mock.Id}/rules", MocksClient.Rule("GET", "/x", delayMs: delayMs), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Persistence_round_trip_and_cascade_delete()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var mock = await _client.CreateMockAsync(workspace.Token);
        await _client.AddRuleAsync(workspace.Token, mock.Id, MocksClient.Rule("GET", "/x", headerConditions: new() { ["X-A"] = "1" }));
        await _client.GetAsync(mock.MockPath("/x"), Ct);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<RelayFoxDbContext>();
            var rule = await db.Set<MockRule>().AsNoTracking().SingleAsync(r => r.MockServerId == mock.Id, Ct);
            var server = await db.Set<MockServer>().AsNoTracking().SingleAsync(s => s.Id == mock.Id, Ct);
            Assert.Equal("1", rule.Conditions.Headers["X-A"]);
            Assert.Equal(1, server.RulesVersion);
            Assert.Equal(1, await db.Set<MockCall>().CountAsync(c => c.MockServerId == mock.Id, Ct));
        }

        await _client.DeleteAsync($"/api/workspaces/{workspace.Token}/mocks/{mock.Id}", Ct);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<RelayFoxDbContext>();
            Assert.Equal(0, await db.Set<MockRule>().CountAsync(r => r.MockServerId == mock.Id, Ct));
            Assert.Equal(0, await db.Set<MockCall>().CountAsync(c => c.MockServerId == mock.Id, Ct));
        }

        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(mock.MockPath("/x"), Ct)).StatusCode);
    }

    [Fact]
    public async Task Public_scope_excludes_secrets_and_ignores_missing_environment()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        await _client.PutVariablesAsync(workspace.Token, [new("baseUrl", "https://global", false), new("shared", "global", false), new("key", "s3", true)]);
        await _client.CreateEnvironmentAsync(workspace.Token, "staging", [new("baseUrl", "https://staging", false), new("shared", "secret-override", true)]);

        await using var scope = factory.Services.CreateAsyncScope();
        var provider = scope.ServiceProvider.GetRequiredService<IVariableScopeProvider>();
        var workspaceId = (await scope.ServiceProvider.GetRequiredService<RelayFox.Api.Modules.Workspaces.Contracts.IWorkspaceAccess>().ResolveAsync(workspace.Token, Ct)).Value.Id;

        var staging = await provider.GetPublicAsync(workspaceId, "STAGING", Ct);
        var missing = await provider.GetPublicAsync(workspaceId, "nope", Ct);

        Assert.Equal("staging", staging.EnvironmentName);
        Assert.Equal(["baseUrl"], staging.Variables.Keys);
        Assert.Equal("https://staging", staging.Variables["baseUrl"].Value);
        Assert.Null(missing.EnvironmentName);
        Assert.Equal(["baseUrl", "shared"], missing.Variables.Keys.Order(StringComparer.Ordinal));
    }
}
