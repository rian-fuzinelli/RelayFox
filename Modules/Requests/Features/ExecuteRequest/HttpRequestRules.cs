using RelayFox.Api.Modules.Requests.Domain;
using RelayFox.Api.Shared.Results;
using RelayFox.Api.Shared.Templating;

namespace RelayFox.Api.Modules.Requests.Features.ExecuteRequest;

public static class HttpRequestRules
{
    private const string HeaderSeparators = "()<>@,;:\\\"/[]?={}";

    public static bool IsAbsoluteHttpUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
        && !string.IsNullOrEmpty(uri.Host);

    public static bool IsValidHeaderName(string name) =>
        name.Length > 0 && name.All(character => character > 32 && character < 127 && !HeaderSeparators.Contains(character));

    public static bool IsTemplate(string? text) => text is not null && PlaceholderTemplate.Parse(text).HasPlaceholders;

    public static Result ValidateResolved(HttpRequestSpec spec)
    {
        if (!IsAbsoluteHttpUrl(spec.Url))
        {
            return Error.Validation("requests.invalid_resolved_url", $"After resolving variables, '{spec.Url}' is not an absolute http or https URL.");
        }

        var badHeader = spec.Headers.Keys.FirstOrDefault(name => !IsValidHeaderName(name));
        return badHeader is null
            ? Result.Success()
            : Error.Validation("requests.invalid_resolved_header", $"After resolving variables, header name '{badHeader}' is invalid.");
    }
}
