using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RelayFox.Api.Modules.Environments.Domain;
using RelayFox.Api.Shared.Persistence;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Environments;

public sealed class SecretLeakTests(RelayFoxApiFactory factory, TargetServer target)
{
    // Generated per run: a fixed high-entropy literal in source is (rightly) flagged by secret scanners.
    private static readonly string Secret = $"leak-probe-{Guid.NewGuid():N}";

    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Secret_value_never_appears_in_api_responses_or_stored_rows()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var workspace = await _client.CreateWorkspaceAsync();
        var globals = await _client.PutVariablesAsync(workspace.Token, [new("token", Secret, true)]);
        var environment = await _client.CreateEnvironmentAsync(workspace.Token, "prod", [new("apiKey", Secret, true)]);
        var definition = ApiClientExtensions.Get(target.Url("/status/200")) with
        {
            Method = "POST",
            Url = target.Url("/status/200") + "?k={{apiKey}}",
            Headers = new() { ["Authorization"] = ["Bearer {{token}}"], ["X-Custom"] = ["{{apiKey}}"] },
            Body = "{\"key\":\"{{token}}\"}",
        };

        var executionResponse = await _client.PostAsJsonAsync($"/api/workspaces/{workspace.Token}/executions?environment=prod", definition, cancellationToken);
        var executionJson = await executionResponse.Content.ReadAsStringAsync(cancellationToken);
        var executionId = System.Text.Json.JsonDocument.Parse(executionJson).RootElement.GetProperty("id").GetString();
        var bodies = new[]
        {
            executionJson,
            await _client.GetStringAsync($"/api/workspaces/{workspace.Token}/executions/{executionId}", cancellationToken),
            await _client.GetStringAsync($"/api/workspaces/{workspace.Token}/executions", cancellationToken),
            await _client.GetStringAsync($"/api/workspaces/{workspace.Token}/variables", cancellationToken),
            await _client.GetStringAsync($"/api/workspaces/{workspace.Token}/environments/{environment.Id}", cancellationToken),
            await (await _client.PostAsJsonAsync($"/api/workspaces/{workspace.Token}/previews?environment=prod", definition, cancellationToken)).Content.ReadAsStringAsync(cancellationToken),
        };

        Assert.Equal(HttpStatusCode.Created, executionResponse.StatusCode);
        Assert.Equal("***", globals.Variables.Single().Value);
        Assert.All(bodies, body => Assert.DoesNotContain(Secret, body, StringComparison.Ordinal));

        var hexSecret = Convert.ToHexString(Encoding.UTF8.GetBytes(Secret)).ToLowerInvariant();
        foreach (var row in await StoredRowsAsync(workspace.Token, cancellationToken))
        {
            Assert.DoesNotContain(Secret, row, StringComparison.Ordinal);
            Assert.DoesNotContain(hexSecret, row, StringComparison.OrdinalIgnoreCase);
        }
    }

    private async Task<List<string>> StoredRowsAsync(string workspaceToken, CancellationToken cancellationToken)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RelayFoxDbContext>();
        var workspaceId = await db.Database
            .SqlQuery<Guid>($"SELECT \"Id\" AS \"Value\" FROM workspaces.workspaces WHERE \"Token\" = {workspaceToken}")
            .SingleAsync(cancellationToken);

        var sets = await db.Database
            .SqlQuery<string>($"SELECT row_to_json(s)::text AS \"Value\" FROM environments.variable_sets s WHERE s.\"WorkspaceId\" = {workspaceId}")
            .ToListAsync(cancellationToken);
        var executions = await db.Database
            .SqlQuery<string>($"SELECT row_to_json(e)::text AS \"Value\" FROM requests.request_executions e WHERE e.\"WorkspaceId\" = {workspaceId}")
            .ToListAsync(cancellationToken);

        Assert.Equal(2, sets.Count);
        Assert.Single(executions);
        return [.. sets, .. executions];
    }
}

public sealed class SecretUnavailableTests(RelayFoxApiFactory factory, TargetServer target)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Secret_encrypted_with_lost_key_fails_explicitly_without_reaching_destination()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var workspace = await _client.CreateWorkspaceAsync();
        await _client.PutVariablesAsync(workspace.Token, [new("placeholder", "x", false)]);
        var foreignCipher = new EphemeralDataProtectionProvider().CreateProtector("RelayFox.Environments.Secrets.v1").Protect("value");
        await ReplaceGlobalsDirectlyAsync(workspace.Token, new Variable("token", foreignCipher, true), cancellationToken);
        var hitsBefore = target.EchoHits;

        var response = await _client.PostAsJsonAsync(
            $"/api/workspaces/{workspace.Token}/executions",
            ApiClientExtensions.Get(target.Url("/echo")) with { Headers = new() { ["Authorization"] = ["Bearer {{token}}"] } },
            cancellationToken);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Contains("environments.secret_unavailable", await response.Content.ReadAsStringAsync(cancellationToken), StringComparison.Ordinal);
        Assert.Equal(hitsBefore, target.EchoHits);
    }

    private async Task ReplaceGlobalsDirectlyAsync(string workspaceToken, Variable variable, CancellationToken cancellationToken)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RelayFoxDbContext>();
        var workspaceId = await db.Database
            .SqlQuery<Guid>($"SELECT \"Id\" AS \"Value\" FROM workspaces.workspaces WHERE \"Token\" = {workspaceToken}")
            .SingleAsync(cancellationToken);
        var global = await db.Set<VariableSet>().SingleAsync(s => s.WorkspaceId == workspaceId && s.Kind == VariableSetKind.Global, cancellationToken);
        global.ReplaceVariables([new(variable.Name, "ignored", true)], _ => variable.Value, factory.Time);
        await db.SaveChangesAsync(cancellationToken);
    }
}
