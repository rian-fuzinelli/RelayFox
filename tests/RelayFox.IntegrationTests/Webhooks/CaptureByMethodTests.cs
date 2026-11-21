using System.Net;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Webhooks;

public sealed class CaptureByMethodTests(RelayFoxApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Theory]
    [InlineData("GET")]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    [InlineData("PATCH")]
    public async Task Every_supported_method_is_captured(string method)
    {
        var inbox = await _client.CreateInboxAsync();

        var id = await _client.CaptureAsync(inbox.Token, method: new HttpMethod(method));

        var stored = await factory.FindEventAsync(id);
        Assert.Equal(method, stored!.Method);
    }

    [Theory]
    [InlineData("", "/")]
    [InlineData("/", "/")]
    [InlineData("/stripe", "/stripe")]
    [InlineData("/a/b/c", "/a/b/c")]
    public async Task Sub_routes_are_captured(string path, string expectedPath)
    {
        var inbox = await _client.CreateInboxAsync();

        var id = await _client.CaptureAsync(inbox.Token, path);

        Assert.Equal(expectedPath, (await factory.FindEventAsync(id))!.Path);
    }

    [Fact]
    public async Task Query_string_is_captured_with_repeated_keys()
    {
        var inbox = await _client.CreateInboxAsync();

        var id = await _client.CaptureAsync(inbox.Token, "/hook?a=1&a=2&b=x");

        var stored = (await factory.FindEventAsync(id))!;
        Assert.Equal("?a=1&a=2&b=x", stored.QueryString);
        Assert.Equal(["1", "2"], stored.Query["a"]);
        Assert.Equal(["x"], stored.Query["b"]);
    }

    [Fact]
    public async Task Head_and_options_respond_ok()
    {
        var inbox = await _client.CreateInboxAsync();

        var head = await _client.SendAsync(new HttpRequestMessage(HttpMethod.Head, $"/in/{inbox.Token}"), TestContext.Current.CancellationToken);
        var options = await _client.SendAsync(new HttpRequestMessage(HttpMethod.Options, $"/in/{inbox.Token}"), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, head.StatusCode);
        Assert.Equal(HttpStatusCode.OK, options.StatusCode);
    }
}
