using RelayFox.Api.Modules.Requests.Features.ExecuteRequest;
using RelayFox.Api.Modules.Requests.Outbound;

namespace RelayFox.UnitTests.Requests;

public sealed class RequestDefinitionValidatorTests
{
    private readonly RequestDefinitionValidator _validator = new(Microsoft.Extensions.Options.Options.Create(
        new OutboundHttpOptions { MaxTimeoutMs = 10_000, MaxRequestBodyBytes = 8 }));

    private static RequestDefinition Definition(
        string method = "GET",
        string url = "https://api.example.com/x",
        Dictionary<string, string[]>? headers = null,
        string? body = null,
        string? bodyEncoding = null,
        int? timeoutMs = null) =>
        new(method, url, headers, Query: null, body, bodyEncoding, ContentType: null, FollowRedirects: null, timeoutMs);

    [Theory]
    [InlineData("GET")]
    [InlineData("post")]
    [InlineData("OPTIONS")]
    public void Valid_definition_passes(string method)
    {
        Assert.True(_validator.Validate(Definition(method)).IsValid);
    }

    [Theory]
    [InlineData("/relative")]
    [InlineData("ftp://files.example.com/a")]
    [InlineData("file:///etc/passwd")]
    [InlineData("not a url")]
    [InlineData("")]
    public void Non_http_absolute_urls_are_rejected(string url)
    {
        Assert.False(_validator.Validate(Definition(url: url)).IsValid);
    }

    [Theory]
    [InlineData("TRACE")]
    [InlineData("CONNECT")]
    [InlineData("")]
    public void Unsupported_methods_are_rejected(string method)
    {
        Assert.False(_validator.Validate(Definition(method)).IsValid);
    }

    [Fact]
    public void Invalid_header_name_is_rejected()
    {
        Assert.False(_validator.Validate(Definition(headers: new() { ["Bad Header"] = ["x"] })).IsValid);
    }

    [Fact]
    public void Invalid_base64_body_is_rejected()
    {
        Assert.False(_validator.Validate(Definition(body: "%%%", bodyEncoding: "base64")).IsValid);
    }

    [Fact]
    public void Unknown_body_encoding_is_rejected()
    {
        Assert.False(_validator.Validate(Definition(body: "x", bodyEncoding: "hex")).IsValid);
    }

    [Fact]
    public void Body_above_limit_is_rejected()
    {
        Assert.False(_validator.Validate(Definition(body: "123456789")).IsValid);
        Assert.True(_validator.Validate(Definition(body: "12345678")).IsValid);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10_001)]
    public void Timeout_out_of_range_is_rejected(int timeoutMs)
    {
        Assert.False(_validator.Validate(Definition(timeoutMs: timeoutMs)).IsValid);
    }

    [Theory]
    [InlineData("{{baseUrl}}/orders")]
    [InlineData("https://{{host}}/x")]
    public void Templated_url_is_accepted(string url)
    {
        Assert.True(_validator.Validate(Definition(url: url)).IsValid);
    }

    [Fact]
    public void Templated_header_name_is_accepted()
    {
        Assert.True(_validator.Validate(Definition(headers: new() { ["{{headerName}}"] = ["x"] })).IsValid);
    }

    [Fact]
    public void Invalid_brace_text_that_is_not_a_placeholder_is_still_rejected()
    {
        Assert.False(_validator.Validate(Definition(url: "{{not valid}}/x")).IsValid);
    }
}
