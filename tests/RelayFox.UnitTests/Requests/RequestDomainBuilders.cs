using RelayFox.Api.Modules.Requests.Domain;

namespace RelayFox.UnitTests.Requests;

internal static class RequestDomainBuilders
{
    public static HttpRequestSpec Spec(
        string url = "https://api.example.com/orders",
        Dictionary<string, string[]>? headers = null,
        Dictionary<string, string[]>? query = null) =>
        new("POST", url, headers ?? [], query ?? [], "{}"u8.ToArray(), "application/json", FollowRedirects: true, TimeoutMs: null);
}
