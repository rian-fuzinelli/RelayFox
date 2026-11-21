using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RelayFox.Api.Modules.Environments.Domain;
using RelayFox.Api.Modules.Requests.Domain;
using RelayFox.Api.Shared.Persistence;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Environments;

public sealed class PersistenceTests(RelayFoxApiFactory factory)
{
    private static readonly Func<string, string> Protect = plain => $"cipher:{plain.Length}";

    [Fact]
    public async Task Variable_sets_round_trip_with_secrets_stored_as_cipher()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var workspaceId = Guid.CreateVersion7();
        var global = VariableSet.CreateGlobal(workspaceId, factory.Time);
        global.ReplaceVariables([new("baseUrl", "https://api.dev", false)], Protect, factory.Time);
        var staging = VariableSet.CreateEnvironment(workspaceId, "Staging", factory.Time);
        staging.ReplaceVariables([new("token", "plain-secret", true)], Protect, factory.Time);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<RelayFoxDbContext>();
            db.AddRange(global, staging);
            await db.SaveChangesAsync(cancellationToken);
        }

        await using var readScope = factory.Services.CreateAsyncScope();
        var sets = (await readScope.ServiceProvider.GetRequiredService<RelayFoxDbContext>()
            .Set<VariableSet>().Where(s => s.WorkspaceId == workspaceId).ToListAsync(cancellationToken))
            .OrderBy(s => s.Kind)
            .ToList();

        Assert.Equal([VariableSetKind.Global, VariableSetKind.Environment], sets.Select(s => s.Kind));
        Assert.Equal(new Variable("baseUrl", "https://api.dev", false), Assert.Single(sets[0].Variables));
        Assert.Equal(new Variable("token", "cipher:12", true), Assert.Single(sets[1].Variables));
        Assert.Equal("STAGING", sets[1].NormalizedName);
    }

    [Fact]
    public async Task Duplicate_environment_name_and_second_global_are_rejected_by_unique_indexes()
    {
        var workspaceId = Guid.CreateVersion7();
        await SaveAsync(VariableSet.CreateEnvironment(workspaceId, "prod", factory.Time), VariableSet.CreateGlobal(workspaceId, factory.Time));

        await Assert.ThrowsAsync<DbUpdateException>(() => SaveAsync(VariableSet.CreateEnvironment(workspaceId, "PROD", factory.Time)));
        await Assert.ThrowsAsync<DbUpdateException>(() => SaveAsync(VariableSet.CreateGlobal(workspaceId, factory.Time)));
        await SaveAsync(VariableSet.CreateEnvironment(Guid.CreateVersion7(), "prod", factory.Time));
    }

    [Fact]
    public async Task Execution_round_trips_template_and_environment_name()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var template = new HttpRequestSpec("GET", "{{baseUrl}}/x", [], [], [], null, FollowRedirects: true, TimeoutMs: null, HttpRequestSpec.Base64Encoding);
        var input = new ExecutionInput(Guid.CreateVersion7(), null, template with { Url = "https://api.dev/x" }, factory.Time.GetUtcNow(), template, "staging");
        var execution = RequestExecution.Failed(input, new SensitiveHeaderMasker([]), ExecutionOutcome.Timeout, "t", [], 1);

        await SaveAsync(execution);

        await using var scope = factory.Services.CreateAsyncScope();
        var stored = await scope.ServiceProvider.GetRequiredService<RelayFoxDbContext>()
            .Set<RequestExecution>().SingleAsync(e => e.Id == execution.Id, cancellationToken);
        Assert.Equal("staging", stored.EnvironmentName);
        Assert.Equal("{{baseUrl}}/x", stored.Template!.Url);
        Assert.Equal(HttpRequestSpec.Base64Encoding, stored.Template.BodyEncoding);
        Assert.Equal("https://api.dev/x", stored.Request.Url);
    }

    private async Task SaveAsync(params object[] entities)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RelayFoxDbContext>();
        db.AddRange(entities);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }
}
