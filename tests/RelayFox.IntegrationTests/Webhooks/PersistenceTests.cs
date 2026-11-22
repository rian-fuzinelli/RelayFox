using RelayFox.Api.Shared.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RelayFox.Api.Modules.Webhooks.Domain;
using RelayFox.Api.Shared.Persistence;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Webhooks;

public sealed class PersistenceTests(RelayFoxApiFactory factory)
{
    [Fact]
    public async Task Inbox_and_captured_event_round_trip_without_loss()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var inbox = Inbox.Create(TimeSpan.FromHours(1), factory.Time);
        byte[] body = [0x00, 0xFF, 0x10, 0x7F, 0x80];
        var request = new CapturedRequest(
            Method: "POST",
            Path: "/a/b",
            QueryString: "?x=1&x=2",
            Query: new Dictionary<string, string[]> { ["x"] = ["1", "2"] },
            Headers: new Dictionary<string, string[]> { ["X-Tag"] = ["first", "second"] },
            SourceIp: "203.0.113.4",
            ContentType: "application/octet-stream",
            Body: body,
            Metadata: new EventMetadata("HTTP/1.1", "https", "relayfox.test", "xunit"));
        var captured = CapturedEvent.Capture(inbox.Id, request, factory.Time.GetUtcNow());

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<RelayFoxDbContext>();
            db.Add(inbox);
            db.Add(captured);
            await db.SaveChangesAsync(cancellationToken);
        }

        await using var readScope = factory.Services.CreateAsyncScope();
        var readDb = readScope.ServiceProvider.GetRequiredService<RelayFoxDbContext>();
        var storedInbox = await readDb.Set<Inbox>().SingleAsync(i => i.Token == inbox.Token, cancellationToken);
        var stored = await readDb.Set<CapturedEvent>().SingleAsync(e => e.Id == captured.Id, cancellationToken);

        Assert.Equal(inbox.Id, storedInbox.Id);
        Assert.Equal(body, stored.Body);
        Assert.Equal(5, stored.SizeBytes);
        Assert.Equal(["first", "second"], stored.Headers["X-Tag"]);
        Assert.Equal(["1", "2"], stored.Query["x"]);
        Assert.Equal(request.Metadata, stored.Metadata);
        Assert.Equal(captured.ReceivedAt, stored.ReceivedAt, TimeSpan.FromMilliseconds(1));
    }
}
