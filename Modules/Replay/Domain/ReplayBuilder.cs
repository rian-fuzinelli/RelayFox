using System.Text;
using System.Text.Unicode;
using RelayFox.Api.Modules.Requests.Contracts;
using RelayFox.Api.Modules.Webhooks.Contracts;
using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Replay.Domain;

public sealed record HeaderEdits(Dictionary<string, string[]>? Set, IReadOnlyList<string>? Remove);

public sealed record ReplayOverrides(
    string? Method,
    string? Url,
    HeaderEdits? Headers,
    Dictionary<string, string[]>? Query,
    string? Body,
    string? BodyEncoding,
    string? ContentType)
{
    public static readonly ReplayOverrides None = new(null, null, null, null, null, null, null);
}

public static class ReplayBuilder
{
    private static readonly HashSet<string> TransportHeaders = new(
        ["Host", "Content-Length", "Transfer-Encoding", "Connection", "Keep-Alive", "Upgrade", "TE", "Trailer", "Content-Type", "Expect"],
        StringComparer.OrdinalIgnoreCase);

    private static readonly string[] TransportPrefixes = ["Proxy-", "X-Forwarded-"];

    public static bool IsTransportHeader(string name) =>
        TransportHeaders.Contains(name) || TransportPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

    /// <summary>Escapes "{{" so captured values are sent literally, not resolved as templates.</summary>
    public static string Escape(string value) => value.Replace("{{", @"\{{", StringComparison.Ordinal);

    public static ReplaySpec FromEvent(CapturedEventSnapshot captured, string targetUrl, bool preservePath, ReplayOverrides overrides)
    {
        var headers = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, values) in captured.Headers)
        {
            if (!IsTransportHeader(name))
            {
                headers[Escape(name)] = [.. values.Select(Escape)];
            }
        }

        var url = overrides.Url ?? BuildUrl(targetUrl, preservePath ? captured.Path : null, overrides.Query is null ? captured.QueryString : null);
        var (body, encoding) = overrides.Body is not null || overrides.BodyEncoding is not null
            ? EditedBody(overrides)
            : CapturedBody(captured.Body);

        var spec = new ReplaySpec(
            overrides.Method ?? captured.Method,
            url,
            headers,
            overrides.Query ?? [],
            body,
            encoding,
            overrides.ContentType ?? captured.ContentType,
            FollowRedirects: false,
            TimeoutMs: null);
        return ApplyHeaderEdits(spec, overrides.Headers);
    }

    public static Result<ReplaySpec> FromExecution(ExecutionSnapshot execution, ReplayOverrides overrides)
    {
        var source = execution.Template ?? execution.Request;
        var (body, encoding) = overrides.Body is not null || overrides.BodyEncoding is not null
            ? EditedBody(overrides)
            : (source.Body, source.BodyEncoding);

        var spec = ApplyHeaderEdits(
            source with
            {
                Method = overrides.Method ?? source.Method,
                Url = overrides.Url ?? source.Url,
                Headers = new Dictionary<string, string[]>(source.Headers, StringComparer.OrdinalIgnoreCase),
                Query = overrides.Query ?? source.Query,
                Body = body,
                BodyEncoding = encoding,
                ContentType = overrides.ContentType ?? source.ContentType,
            },
            overrides.Headers);

        if (execution.Template is null)
        {
            var masked = spec.Headers.Where(pair => pair.Value.Contains(ReplaySpec.MaskedValue)).Select(pair => pair.Key).ToArray();
            if (masked.Length > 0)
            {
                return ReplayErrors.MaskedValue(masked);
            }
        }

        return spec;
    }

    public static string BuildUrl(string targetUrl, string? capturedPath, string? capturedQuery)
    {
        var split = targetUrl.IndexOf('?', StringComparison.Ordinal);
        var url = split < 0 ? targetUrl : targetUrl[..split];
        var targetQuery = split < 0 ? string.Empty : targetUrl[split..];
        var path = capturedPath?.Trim('/');
        if (!string.IsNullOrEmpty(path))
        {
            url = url.TrimEnd('/') + "/" + Escape(path);
        }

        url += targetQuery;

        if (!string.IsNullOrEmpty(capturedQuery) && capturedQuery != "?")
        {
            var query = Escape(capturedQuery.TrimStart('?'));
            url += (url.Contains('?', StringComparison.Ordinal) ? "&" : "?") + query;
        }

        return url;
    }

    private static ReplaySpec ApplyHeaderEdits(ReplaySpec spec, HeaderEdits? edits)
    {
        if (edits is null)
        {
            return spec;
        }

        var headers = new Dictionary<string, string[]>(spec.Headers, StringComparer.OrdinalIgnoreCase);
        foreach (var name in edits.Remove ?? [])
        {
            headers.Remove(name);
            headers.Remove(Escape(name));
        }

        foreach (var (name, values) in edits.Set ?? [])
        {
            headers.Remove(Escape(name));
            headers[name] = values;
        }

        return spec with { Headers = headers };
    }

    private static (byte[] Body, string Encoding) EditedBody(ReplayOverrides overrides) =>
        overrides.BodyEncoding == ReplaySpec.Base64
            ? (Convert.FromBase64String(overrides.Body ?? string.Empty), ReplaySpec.Base64)
            : (Encoding.UTF8.GetBytes(overrides.Body ?? string.Empty), ReplaySpec.Text);

    private static (byte[] Body, string Encoding) CapturedBody(byte[] body) =>
        Utf8.IsValid(body) && !body.Contains((byte)0)
            ? (Encoding.UTF8.GetBytes(Escape(Encoding.UTF8.GetString(body))), ReplaySpec.Text)
            : (body, ReplaySpec.Base64);
}
