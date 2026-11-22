using System.Globalization;
using System.Text;
using System.Text.Unicode;
using RelayFox.Api.Shared.Http;
using RelayFox.Api.Shared.Templating;

namespace RelayFox.Api.Modules.Mocks.Domain;

public sealed record RenderedResponse(
    int Status,
    Dictionary<string, string[]> Headers,
    byte[] Body,
    string? ContentType,
    IReadOnlyList<string> MissingVariables,
    IReadOnlyList<string> Notes);

public static class ResponseRenderer
{
    public const int FallbackStatus = 500;
    private const string RequestPrefix = "request.";

    public static RenderedResponse Render(RuleMatch match, CapturedRequest request, IReadOnlyDictionary<string, string> variables)
    {
        var missing = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        var notes = new List<string>();
        var lookup = Lookup(match, request, variables);

        string Apply(string template)
        {
            var rendered = PlaceholderTemplate.Parse(template).Render(lookup);
            missing.UnionWith(rendered.Missing);
            return rendered.Real;
        }

        var response = match.Rule.Response;
        var statusText = Apply(response.StatusTemplate).Trim();
        if (!int.TryParse(statusText, NumberStyles.None, CultureInfo.InvariantCulture, out var status) || status is < 100 or > 599)
        {
            notes.Add($"invalid status template result '{statusText}'; responded {FallbackStatus}");
            status = FallbackStatus;
        }

        var headers = response.Headers.ToDictionary(
            pair => pair.Key,
            pair => pair.Value.Select(Apply).ToArray(),
            StringComparer.OrdinalIgnoreCase);

        var body = response.BodyEncoding == BodyEncodings.Base64
            ? response.Body
            : Encoding.UTF8.GetBytes(Apply(Encoding.UTF8.GetString(response.Body)));

        if (status is 204 or 304 && body.Length > 0)
        {
            notes.Add($"body omitted for {status}");
            body = [];
        }

        var contentType = response.ContentType is null ? null : Apply(response.ContentType);
        return new RenderedResponse(status, headers, body, contentType, missing.ToArray(), notes);
    }

    private static Func<string, TemplateValue?> Lookup(RuleMatch match, CapturedRequest request, IReadOnlyDictionary<string, string> variables) =>
        name =>
        {
            if (name.StartsWith(RequestPrefix, StringComparison.OrdinalIgnoreCase))
            {
                var value = RequestValue(name[RequestPrefix.Length..], match, request);
                return value is null ? null : new TemplateValue(value, Secret: false);
            }

            if (name.Equals("request", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            return variables.TryGetValue(name, out var variable) ? new TemplateValue(variable, Secret: false) : null;
        };

    private static string? RequestValue(string key, RuleMatch match, CapturedRequest request)
    {
        if (key.Equals("method", StringComparison.OrdinalIgnoreCase))
        {
            return request.Method;
        }

        if (key.Equals("path", StringComparison.OrdinalIgnoreCase))
        {
            return request.Path;
        }

        if (key.Equals("body", StringComparison.OrdinalIgnoreCase))
        {
            return request.Body.Length > 0 && Utf8.IsValid(request.Body) ? Encoding.UTF8.GetString(request.Body) : null;
        }

        if (TryStrip(key, "path.", out var parameter))
        {
            return parameter == "*" ? match.Route.Wildcard : match.Route.Parameters.GetValueOrDefault(parameter);
        }

        if (TryStrip(key, "query.", out var queryName))
        {
            return request.Query.TryGetValue(queryName, out var values) && values.Length > 0 ? values[0] : null;
        }

        if (TryStrip(key, "header.", out var headerName))
        {
            var values = request.Headers.FirstOrDefault(pair => string.Equals(pair.Key, headerName, StringComparison.OrdinalIgnoreCase)).Value;
            return values is { Length: > 0 } ? string.Join(", ", values) : null;
        }

        return null;
    }

    private static bool TryStrip(string key, string prefix, out string rest)
    {
        var matches = key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && key.Length > prefix.Length;
        rest = matches ? key[prefix.Length..] : string.Empty;
        return matches;
    }
}
