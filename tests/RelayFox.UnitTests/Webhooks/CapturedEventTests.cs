using RelayFox.Api.Shared.Http;
using System.Text;
using RelayFox.Api.Modules.Webhooks.Domain;

namespace RelayFox.UnitTests.Webhooks;

public sealed class CapturedEventTests
{
    private static CapturedRequest RequestWith(byte[] body) => new(
        Method: "POST",
        Path: "/stripe",
        QueryString: "?a=1",
        Query: new Dictionary<string, string[]> { ["a"] = ["1"] },
        Headers: new Dictionary<string, string[]> { ["X-Tag"] = ["a", "b"] },
        SourceIp: "203.0.113.4",
        ContentType: "application/json",
        Body: body,
        Metadata: new EventMetadata("HTTP/1.1", "https", "localhost", "curl/8.5"));

    [Fact]
    public void Capture_copies_request_and_computes_size()
    {
        var body = Encoding.UTF8.GetBytes("{\"ok\":true}");
        var receivedAt = new DateTimeOffset(2026, 11, 21, 12, 0, 0, TimeSpan.Zero);
        var inboxId = Guid.CreateVersion7();

        var captured = CapturedEvent.Capture(inboxId, RequestWith(body), receivedAt);

        Assert.Equal(inboxId, captured.InboxId);
        Assert.Equal(receivedAt, captured.ReceivedAt);
        Assert.Equal(body.Length, captured.SizeBytes);
        Assert.Equal(body, captured.Body);
        Assert.Equal(["a", "b"], captured.Headers["X-Tag"]);
        Assert.Equal("POST", captured.Method);
        Assert.Equal("/stripe", captured.Path);
    }

    [Fact]
    public void Capture_accepts_empty_body()
    {
        var captured = CapturedEvent.Capture(Guid.CreateVersion7(), RequestWith([]), DateTimeOffset.UnixEpoch);

        Assert.Equal(0, captured.SizeBytes);
    }
}
