namespace RelayFox.Api.Modules.Requests.Domain;

public sealed class SensitiveHeaderMasker
{
    public const string MaskedValue = "***";

    private static readonly string[] BuiltIn = ["Authorization", "Cookie", "Proxy-Authorization"];

    private readonly HashSet<string> _sensitive;

    public SensitiveHeaderMasker(IEnumerable<string> additionalHeaders) =>
        _sensitive = new HashSet<string>(BuiltIn.Concat(additionalHeaders), StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, string[]> Mask(Dictionary<string, string[]> headers) =>
        headers.ToDictionary(
            pair => pair.Key,
            pair => _sensitive.Contains(pair.Key) ? Enumerable.Repeat(MaskedValue, pair.Value.Length).ToArray() : pair.Value.ToArray(),
            StringComparer.OrdinalIgnoreCase);
}
