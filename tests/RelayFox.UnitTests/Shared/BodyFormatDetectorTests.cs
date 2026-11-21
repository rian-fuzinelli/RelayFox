using System.Text;
using RelayFox.Api.Shared.Http;

namespace RelayFox.UnitTests.Shared;

public sealed class BodyFormatDetectorTests
{
    [Theory]
    [InlineData("application/json", "{\"ok\":true}", BodyFormat.Json)]
    [InlineData("application/json; charset=utf-8", "[1,2]", BodyFormat.Json)]
    [InlineData("application/vnd.github+json", "{}", BodyFormat.Json)]
    [InlineData("application/json", "{not json", BodyFormat.Text)]
    [InlineData("application/xml", "<a><b>1</b></a>", BodyFormat.Xml)]
    [InlineData("text/xml", "<a/>", BodyFormat.Xml)]
    [InlineData("application/atom+xml", "<feed/>", BodyFormat.Xml)]
    [InlineData("application/xml", "<a><b>", BodyFormat.Text)]
    [InlineData("application/x-www-form-urlencoded", "a=1&b=2", BodyFormat.Form)]
    [InlineData("multipart/form-data; boundary=x", "--x\r\nContent-Disposition: form-data; name=\"a\"\r\n\r\n1\r\n--x--", BodyFormat.Form)]
    [InlineData("text/plain", "hello", BodyFormat.Text)]
    [InlineData(null, "hello", BodyFormat.Text)]
    [InlineData("application/json", "", BodyFormat.Empty)]
    [InlineData(null, "", BodyFormat.Empty)]
    public void Detects_format_from_content_type_and_body(string? contentType, string body, BodyFormat expected)
    {
        Assert.Equal(expected, BodyFormatDetector.Detect(contentType, Encoding.UTF8.GetBytes(body)));
    }

    [Theory]
    [InlineData("application/octet-stream")]
    [InlineData("image/png")]
    [InlineData("text/plain")]
    [InlineData(null)]
    public void Invalid_utf8_is_binary(string? contentType)
    {
        byte[] body = [0xFF, 0xFE, 0x00, 0x81];

        Assert.Equal(BodyFormat.Binary, BodyFormatDetector.Detect(contentType, body));
    }

    [Fact]
    public void Octet_stream_is_binary_even_when_bytes_are_text()
    {
        Assert.Equal(BodyFormat.Binary, BodyFormatDetector.Detect("application/octet-stream", "abc"u8.ToArray()));
    }
}
