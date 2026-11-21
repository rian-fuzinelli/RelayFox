using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RelayFox.Api.Modules.Requests.Domain;
using RelayFox.Api.Modules.Workspaces.Domain;
using RelayFox.Api.Shared.Persistence;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Requests;

public sealed class PersistenceTests(RelayFoxApiFactory factory)
{
    private static readonly SensitiveHeaderMasker Masker = new([]);

    private static HttpRequestSpec Spec() => new(
        "POST",
        "https://api.example.com/orders",
        new Dictionary<string, string[]> { ["X-Tag"] = ["a", "b"], ["Authorization"] = ["Bearer secret"] },
        new Dictionary<string, string[]> { ["page"] = ["1"] },
        [0x00, 0xFF, 0x7F],
        "application/octet-stream",
        FollowRedirects: false,
        TimeoutMs: 1500);

    [Fact]
    public async Task Workspace_saved_request_and_executions_round_trip()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var workspace = Workspace.Create(factory.Time);
        var saved = SavedRequest.Create(workspace.Id, "Create order", Spec(), factory.Time);
        var input = new ExecutionInput(workspace.Id, saved.Id, Spec(), factory.Time.GetUtcNow());
        var response = new ResponseSnapshot(
            201, "Created", "1.1", new() { ["Set-Cookie"] = ["a=1", "b=2"] }, "application/json", "gzip", "{}"u8.ToArray(), 2, Truncated: true, "https://api.example.com/orders/1");
        var succeeded = RequestExecution.Succeeded(input, Masker, response, [new RedirectHop(302, "https://a", "https://b")], durationMs: 120);
        var failed = RequestExecution.Failed(input, Masker, ExecutionOutcome.BlockedDestination, "blocked", [], durationMs: 1);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<RelayFoxDbContext>();
            db.AddRange(workspace, saved, succeeded, failed);
            await db.SaveChangesAsync(cancellationToken);
        }

        await using var readScope = factory.Services.CreateAsyncScope();
        var readDb = readScope.ServiceProvider.GetRequiredService<RelayFoxDbContext>();
        var storedWorkspace = await readDb.Set<Workspace>().SingleAsync(w => w.Token == workspace.Token, cancellationToken);
        var storedSaved = await readDb.Set<SavedRequest>().SingleAsync(s => s.Id == saved.Id, cancellationToken);
        var storedSucceeded = await readDb.Set<RequestExecution>().SingleAsync(e => e.Id == succeeded.Id, cancellationToken);
        var storedFailed = await readDb.Set<RequestExecution>().SingleAsync(e => e.Id == failed.Id, cancellationToken);

        Assert.Equal(workspace.Id, storedWorkspace.Id);
        Assert.Equal(["Bearer secret"], storedSaved.Spec.Headers["Authorization"]);
        Assert.Equal([0x00, 0xFF, 0x7F], storedSaved.Spec.Body);
        Assert.False(storedSaved.Spec.FollowRedirects);
        Assert.Equal(1500, storedSaved.Spec.TimeoutMs);

        Assert.Equal(ExecutionOutcome.Success, storedSucceeded.Outcome);
        Assert.Equal(saved.Id, storedSucceeded.SavedRequestId);
        Assert.Equal([SensitiveHeaderMasker.MaskedValue], storedSucceeded.Request.Headers["Authorization"]);
        Assert.Equal(["a=1", "b=2"], storedSucceeded.Response!.Headers["Set-Cookie"]);
        Assert.True(storedSucceeded.Response.Truncated);
        Assert.Equal("gzip", storedSucceeded.Response.ContentEncoding);
        Assert.Equal(new RedirectHop(302, "https://a", "https://b"), Assert.Single(storedSucceeded.Redirects));

        Assert.Equal(ExecutionOutcome.BlockedDestination, storedFailed.Outcome);
        Assert.Null(storedFailed.Response);
        Assert.Equal("blocked", storedFailed.ErrorMessage);
    }
}
