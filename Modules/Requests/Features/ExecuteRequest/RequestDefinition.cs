using System.Text;
using FluentValidation;
using Microsoft.Extensions.Options;
using RelayFox.Api.Modules.Requests.Domain;
using RelayFox.Api.Modules.Requests.Outbound;

namespace RelayFox.Api.Modules.Requests.Features.ExecuteRequest;

public sealed record RequestDefinition(
    string Method,
    string Url,
    Dictionary<string, string[]>? Headers,
    Dictionary<string, string[]>? Query,
    string? Body,
    string? BodyEncoding,
    string? ContentType,
    bool? FollowRedirects,
    int? TimeoutMs)
{
    public const string TextEncoding = HttpRequestSpec.TextEncoding;
    public const string Base64Encoding = HttpRequestSpec.Base64Encoding;

    public HttpRequestSpec ToSpec() => new(
        Method.ToUpperInvariant(),
        Url,
        Headers ?? [],
        Query ?? [],
        DecodeBody(),
        ContentType,
        FollowRedirects ?? true,
        TimeoutMs,
        BodyEncoding == Base64Encoding ? Base64Encoding : TextEncoding);

    internal byte[] DecodeBody() => Body is null
        ? []
        : BodyEncoding == Base64Encoding ? Convert.FromBase64String(Body) : Encoding.UTF8.GetBytes(Body);
}

public sealed class RequestDefinitionValidator : AbstractValidator<RequestDefinition>
{
    private static readonly string[] Methods = ["GET", "POST", "PUT", "PATCH", "DELETE", "HEAD", "OPTIONS"];

    public RequestDefinitionValidator(IOptions<OutboundHttpOptions> options)
    {
        var outbound = options.Value;

        RuleFor(definition => definition.Method)
            .NotEmpty()
            .Must(method => Methods.Contains(method, StringComparer.OrdinalIgnoreCase))
            .WithMessage($"Method must be one of: {string.Join(", ", Methods)}.");

        RuleFor(definition => definition.Url)
            .NotEmpty()
            .MaximumLength(4096)
            .Must(BeAbsoluteHttpUrl)
            .WithMessage("Url must be an absolute http or https URL with a host.");

        RuleForEach(definition => definition.Headers!.Keys)
            .Must(BeValidHeaderName)
            .When(definition => definition.Headers is not null)
            .WithMessage("Header name '{PropertyValue}' is invalid.");

        RuleFor(definition => definition.BodyEncoding)
            .Must(encoding => encoding is null or RequestDefinition.TextEncoding or RequestDefinition.Base64Encoding)
            .WithMessage("BodyEncoding must be 'text' or 'base64'.");

        RuleFor(definition => definition.Body)
            .Must(body => IsBase64(body!))
            .When(definition => definition.Body is not null && definition.BodyEncoding == RequestDefinition.Base64Encoding)
            .WithMessage("Body is not valid base64.");

        RuleFor(definition => definition)
            .Must(definition => definition.DecodeBody().Length <= outbound.MaxRequestBodyBytes)
            .When(definition => definition.Body is not null && (definition.BodyEncoding != RequestDefinition.Base64Encoding || IsBase64(definition.Body)))
            .WithName("Body")
            .WithMessage($"Body must not exceed {outbound.MaxRequestBodyBytes} bytes.");

        RuleFor(definition => definition.TimeoutMs)
            .InclusiveBetween(1, outbound.MaxTimeoutMs)
            .When(definition => definition.TimeoutMs.HasValue);
    }

    private static bool BeAbsoluteHttpUrl(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
        && !string.IsNullOrEmpty(uri.Host);

    private static bool BeValidHeaderName(string name) =>
        name.Length > 0 && name.All(character => character > 32 && character < 127 && !"()<>@,;:\\\"/[]?={}".Contains(character));

    private static bool IsBase64(string value) => Convert.TryFromBase64String(value, new byte[value.Length], out _);
}
