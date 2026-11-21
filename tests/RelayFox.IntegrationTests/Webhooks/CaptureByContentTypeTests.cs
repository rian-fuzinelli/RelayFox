using System.Net.Http.Headers;
using System.Text;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Webhooks;

public sealed class CaptureByContentTypeTests(RelayFoxApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    public static TheoryData<string, byte[]> Payloads => new()
    {
        { "application/json", Encoding.UTF8.GetBytes("{\"event\":\"payment.succeeded\"}") },
        { "application/xml", Encoding.UTF8.GetBytes("<event><type>push</type></event>") },
        { "application/x-www-form-urlencoded", Encoding.UTF8.GetBytes("a=1&b=two") },
        { "multipart/form-data; boundary=xyz", Encoding.UTF8.GetBytes("--xyz\r\nContent-Disposition: form-data; name=\"a\"\r\n\r\n1\r\n--xyz--\r\n") },
        { "text/plain", Encoding.UTF8.GetBytes("hello webhook") },
        { "application/octet-stream", [0x00, 0x01, 0xFE, 0xFF, 0x80, 0x7F] },
    };

    [Theory]
    [MemberData(nameof(Payloads))]
    public async Task Body_and_metadata_are_stored_byte_for_byte(string contentType, byte[] payload)
    {
        var inbox = await _client.CreateInboxAsync();
        var content = new ByteArrayContent(payload);
        content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);

        var before = factory.Time.GetUtcNow();

        var id = await _client.CaptureAsync(inbox.Token, "/hook", content);

        var stored = (await factory.FindEventAsync(id))!;
        Assert.InRange(stored.ReceivedAt, before.AddMilliseconds(-1), factory.Time.GetUtcNow().AddMilliseconds(1));
        Assert.Equal(payload, stored.Body);
        Assert.Equal(payload.Length, stored.SizeBytes);
        Assert.Equal(contentType, stored.ContentType);
        Assert.Equal("HTTP/1.1", stored.Metadata.Protocol);
    }

    [Fact]
    public async Task Source_ip_comes_from_forwarded_header()
    {
        var inbox = await _client.CreateInboxAsync();
        var request = new HttpRequestMessage(HttpMethod.Post, $"/in/{inbox.Token}");
        request.Headers.Add("X-Forwarded-For", "203.0.113.7");

        var id = await _client.CaptureAsync(request);

        Assert.Equal("203.0.113.7", (await factory.FindEventAsync(id))!.SourceIp);
    }

    [Fact]
    public async Task Duplicated_headers_keep_every_value()
    {
        var inbox = await _client.CreateInboxAsync();
        var request = new HttpRequestMessage(HttpMethod.Post, $"/in/{inbox.Token}");
        request.Headers.TryAddWithoutValidation("X-Signature", ["v1=abc", "v1=def"]);
        request.Headers.UserAgent.ParseAdd("relayfox-tests/1.0");

        var id = await _client.CaptureAsync(request);

        var stored = (await factory.FindEventAsync(id))!;
        Assert.Equal(["v1=abc", "v1=def"], stored.Headers["X-Signature"].SelectMany(v => v.Split(", ")));
        Assert.Equal("relayfox-tests/1.0", stored.Metadata.UserAgent);
    }
}
