using System.Text;
using FluentValidation;
using Microsoft.Extensions.Options;
using RelayFox.Api.Modules.Requests.Domain;
using RelayFox.Api.Modules.Requests.Features.ExecuteRequest;
using RelayFox.Api.Modules.Requests.Outbound;
using RelayFox.Api.Shared.Http;

namespace RelayFox.Api.Modules.Requests.Features.SavedRequests;

public sealed record SaveRequestBody(
    string Name,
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
    public RequestDefinition ToDefinition() =>
        new(Method, Url, Headers, Query, Body, BodyEncoding, ContentType, FollowRedirects, TimeoutMs);
}

public sealed class SaveRequestBodyValidator : AbstractValidator<SaveRequestBody>
{
    public SaveRequestBodyValidator(IOptions<OutboundHttpOptions> options)
    {
        RuleFor(body => body.Name).NotEmpty().MaximumLength(SavedRequest.MaxNameLength);
        RuleFor(body => body.ToDefinition())
            .SetValidator(new RequestDefinitionValidator(options))
            .OverridePropertyName("Request");
    }
}

public sealed record SavedRequestResponse(
    Guid Id,
    string Name,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    string Method,
    string Url,
    Dictionary<string, string[]> Headers,
    Dictionary<string, string[]> Query,
    string? Body,
    string BodyEncoding,
    string? ContentType,
    bool FollowRedirects,
    int? TimeoutMs);

public sealed record SavedRequestSummary(Guid Id, string Name, string Method, string Url, DateTimeOffset UpdatedAt);

public sealed record SavedRequestList(IReadOnlyList<SavedRequestSummary> Items);

internal static class SavedRequestMapper
{
    public static SavedRequestResponse ToResponse(this SavedRequest saved)
    {
        var spec = saved.Spec;
        var isText = BodyFormatDetector.Detect(spec.ContentType, spec.Body) is not BodyFormat.Binary;
        return new SavedRequestResponse(
            saved.Id,
            saved.Name,
            saved.CreatedAt,
            saved.UpdatedAt,
            spec.Method,
            spec.Url,
            spec.Headers,
            spec.Query,
            spec.Body.Length == 0 ? null : isText ? Encoding.UTF8.GetString(spec.Body) : Convert.ToBase64String(spec.Body),
            isText ? RequestDefinition.TextEncoding : RequestDefinition.Base64Encoding,
            spec.ContentType,
            spec.FollowRedirects,
            spec.TimeoutMs);
    }
}
