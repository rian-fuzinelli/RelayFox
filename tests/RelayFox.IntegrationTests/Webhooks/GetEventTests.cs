using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using RelayFox.Api.Modules.Webhooks.Domain;
using RelayFox.Api.Modules.Webhooks.Features.GetEvent;
using RelayFox.Api.Shared.Http;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Webhooks;

public sealed class GetEventTests(RelayFoxApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Theory]
    [InlineData("application/json", "{\"ok\":true}", BodyFormat.Json, "{\n  \"ok\": true\n}")]
    [InlineData("application/xml", "<a><b>1</b></a>", BodyFormat.Xml, "<a><b>1</b></a>")]
    [InlineData("application/x-www-form-urlencoded", "a=1&b=2", BodyFormat.Form, "a=1&b=2")]
    [InlineData("text/plain", "hello", BodyFormat.Text, "hello")]
    [InlineData("application/json", "{broken", BodyFormat.Text, "{broken")]
    public async Task Body_is_rendered_according_to_content_type(string contentType, string body, BodyFormat expectedFormat, string expectedBody)
    {
        var inbox = await _client.CreateInboxAsync();
        var id = await _client.CaptureAsync(inbox.Token, "/hook?x=1", new StringContent(body, Encoding.UTF8, MediaTypeHeaderValue.Parse(contentType).MediaType!));

        var detail = await GetAsync(inbox.Token, id);

        Assert.Equal(expectedFormat, detail.BodyFormat);
        Assert.Equal(expectedBody.ReplaceLineEndings("\n"), detail.Body?.ReplaceLineEndings("\n"));
        Assert.Equal(Convert.ToBase64String(Encoding.UTF8.GetBytes(body)), detail.BodyBase64);
        Assert.Equal("/hook", detail.Path);
        Assert.Equal(["1"], detail.Query["x"]);
        Assert.Equal(body.Length, detail.SizeBytes);
    }

    [Fact]
    public async Task Binary_body_is_only_exposed_as_base64()
    {
        var inbox = await _client.CreateInboxAsync();
        byte[] payload = [0xFF, 0x00, 0xAB];
        var id = await _client.CaptureAsync(inbox.Token, content: new ByteArrayContent(payload));

        var detail = await GetAsync(inbox.Token, id);

        Assert.Equal(BodyFormat.Binary, detail.BodyFormat);
        Assert.Null(detail.Body);
        Assert.Equal(payload, Convert.FromBase64String(detail.BodyBase64));
    }

    [Fact]
    public async Task Body_format_is_serialized_in_lower_case()
    {
        var inbox = await _client.CreateInboxAsync();
        var id = await _client.CaptureAsync(inbox.Token, content: new StringContent("{}", Encoding.UTF8, "application/json"));

        var json = await _client.GetStringAsync($"/api/inboxes/{inbox.Token}/events/{id}", TestContext.Current.CancellationToken);

        Assert.Contains("\"bodyFormat\":\"json\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Event_from_another_inbox_returns_not_found()
    {
        var owner = await _client.CreateInboxAsync();
        var other = await _client.CreateInboxAsync();
        var id = await _client.CaptureAsync(owner.Token);

        var response = await _client.GetAsync($"/api/inboxes/{other.Token}/events/{id}", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private async Task<EventDetailResponse> GetAsync(string token, Guid id) =>
        (await _client.GetFromJsonAsync<EventDetailResponse>($"/api/inboxes/{token}/events/{id}", TestJson.Options, TestContext.Current.CancellationToken))!;
}
