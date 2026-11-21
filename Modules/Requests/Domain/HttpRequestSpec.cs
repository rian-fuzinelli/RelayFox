using Microsoft.AspNetCore.WebUtilities;

namespace RelayFox.Api.Modules.Requests.Domain;

public sealed record HttpRequestSpec(
    string Method,
    string Url,
    Dictionary<string, string[]> Headers,
    Dictionary<string, string[]> Query,
    byte[] Body,
    string? ContentType,
    bool FollowRedirects,
    int? TimeoutMs,
    string BodyEncoding = HttpRequestSpec.TextEncoding)
{
    public const string TextEncoding = "text";
    public const string Base64Encoding = "base64";

    public bool HasTextBody => BodyEncoding == TextEncoding;

    public Uri BuildUri()
    {
        var extraQuery = Query.SelectMany(pair => pair.Value.Select(value => new KeyValuePair<string, string?>(pair.Key, value)));
        return new Uri(QueryHelpers.AddQueryString(Url, extraQuery));
    }

    public HttpRequestSpec WithHeaders(Dictionary<string, string[]> headers) => this with { Headers = headers };
}
