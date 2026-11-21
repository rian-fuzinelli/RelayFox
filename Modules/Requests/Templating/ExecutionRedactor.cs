using RelayFox.Api.Modules.Requests.Domain;
using RelayFox.Api.Shared.Templating;

namespace RelayFox.Api.Modules.Requests.Templating;

/// <summary>
/// Hides secret values in data produced by the execution itself (final URL, redirect chain, error message),
/// which the template resolver cannot mask by origin.
/// </summary>
public sealed class ExecutionRedactor
{
    public const int MinRedactableLength = 4;

    private readonly string _realUrl;
    private readonly string _maskedUrl;
    private readonly string[] _secrets;

    public ExecutionRedactor(ResolvedRequest resolved)
    {
        _realUrl = resolved.Real.BuildUri().AbsoluteUri;
        _maskedUrl = resolved.Masked.Url == resolved.Real.Url ? _realUrl : BuildMasked(resolved.Masked);
        _secrets = [.. resolved.SecretValues
            .Where(value => value.Length >= MinRedactableLength)
            .SelectMany(value => new[] { value, Uri.EscapeDataString(value) })
            .Distinct(StringComparer.Ordinal)
            .OrderByDescending(value => value.Length)];
    }

    public string Redact(string text)
    {
        if (string.Equals(text, _realUrl, StringComparison.Ordinal))
        {
            return _maskedUrl;
        }

        return _secrets.Aggregate(text, (current, secret) => current.Replace(secret, PlaceholderTemplate.MaskedValue, StringComparison.Ordinal));
    }

    public ResponseSnapshot Redact(ResponseSnapshot response) => response with { FinalUrl = Redact(response.FinalUrl) };

    public IEnumerable<RedirectHop> Redact(IEnumerable<RedirectHop> redirects) =>
        redirects.Select(hop => hop with { FromUrl = Redact(hop.FromUrl), ToUrl = Redact(hop.ToUrl) });

    private static string BuildMasked(HttpRequestSpec masked) =>
        Uri.TryCreate(masked.Url, UriKind.Absolute, out _) ? masked.BuildUri().AbsoluteUri : masked.Url;
}
