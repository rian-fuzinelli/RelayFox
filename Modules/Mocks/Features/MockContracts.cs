using System.Text;
using FluentValidation;
using RelayFox.Api.Modules.Mocks.Domain;
using RelayFox.Api.Shared.Http;

namespace RelayFox.Api.Modules.Mocks.Features;

public sealed record MockServerBody(string Name, string? Environment);

public sealed record MockServerResponse(Guid Id, string Name, string Token, string Url, string? Environment, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public sealed record MockServerSummary(Guid Id, string Name, string Url, int RuleCount, string? Environment, DateTimeOffset UpdatedAt);

public sealed record MockServerList(IReadOnlyList<MockServerSummary> Items);

public sealed record ConditionsDto(Dictionary<string, string>? Headers, Dictionary<string, string>? Query);

public sealed record RuleResponseDto(string Status, Dictionary<string, string[]>? Headers, string? Body, string? BodyEncoding, string? ContentType);

public sealed record RuleBody(
    string Name,
    bool? Enabled,
    string Method,
    string Path,
    ConditionsDto? Conditions,
    RuleResponseDto Response,
    int? DelayMs,
    int? Priority);

public sealed record RuleResponse(
    Guid Id,
    string Name,
    bool Enabled,
    string Method,
    string Path,
    ConditionsDto Conditions,
    RuleResponseDto Response,
    int DelayMs,
    int Priority,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record RuleList(IReadOnlyList<RuleResponse> Items);

public sealed record CallSummary(Guid Id, DateTimeOffset ReceivedAt, string Method, string Path, MockCallOutcome Outcome, Guid? RuleId, string? RuleName, int Status, long DurationMs);

public sealed record CallRequestDetail(
    string QueryString,
    Dictionary<string, string[]> Query,
    Dictionary<string, string[]> Headers,
    string? ContentType,
    long SizeBytes,
    BodyFormat BodyFormat,
    string? Body,
    string BodyBase64,
    string? SourceIp);

public sealed record CallResponseDetail(int Status, Dictionary<string, string[]> Headers, string? ContentType, BodyFormat BodyFormat, string? Body, string BodyBase64);

public sealed record CallDetail(
    Guid Id,
    DateTimeOffset ReceivedAt,
    string Method,
    string Path,
    MockCallOutcome Outcome,
    Guid? RuleId,
    string? RuleName,
    int Status,
    long DurationMs,
    CallRequestDetail Request,
    CallResponseDetail Response,
    IReadOnlyList<string> MissingVariables,
    int DelayMs,
    string? Notes);

internal static class MockMapping
{
    public static string UrlFor(string publicBaseUrl, string token) => $"{publicBaseUrl.TrimEnd('/')}/mock/{token}";

    public static MockServerResponse ToResponse(this MockServer server, string publicBaseUrl) =>
        new(server.Id, server.Name, server.Token, UrlFor(publicBaseUrl, server.Token), server.EnvironmentName, server.CreatedAt, server.UpdatedAt);

    public static MockRuleDefinition ToDefinition(this RuleBody body)
    {
        var encoding = body.Response.BodyEncoding ?? BodyEncodings.Text;
        var bytes = encoding == BodyEncodings.Base64
            ? Convert.FromBase64String(body.Response.Body ?? string.Empty)
            : Encoding.UTF8.GetBytes(body.Response.Body ?? string.Empty);
        var conditions = new MockConditions(
            new Dictionary<string, string>(body.Conditions?.Headers ?? [], StringComparer.OrdinalIgnoreCase),
            new Dictionary<string, string>(body.Conditions?.Query ?? [], StringComparer.Ordinal));
        var response = new MockResponse(
            body.Response.Status.Trim(),
            new Dictionary<string, string[]>(body.Response.Headers ?? [], StringComparer.OrdinalIgnoreCase),
            bytes,
            encoding,
            body.Response.ContentType);
        return new MockRuleDefinition(body.Name, body.Enabled ?? true, body.Method, body.Path, conditions, response, body.DelayMs ?? 0, body.Priority ?? 0);
    }

    public static RuleResponse ToResponse(this MockRule rule)
    {
        var body = rule.Response.BodyEncoding == BodyEncodings.Base64
            ? Convert.ToBase64String(rule.Response.Body)
            : Encoding.UTF8.GetString(rule.Response.Body);
        return new RuleResponse(
            rule.Id,
            rule.Name,
            rule.Enabled,
            rule.Method,
            rule.PathPattern,
            new ConditionsDto(rule.Conditions.Headers, rule.Conditions.Query),
            new RuleResponseDto(rule.Response.StatusTemplate, rule.Response.Headers, body, rule.Response.BodyEncoding, rule.Response.ContentType),
            rule.DelayMs,
            rule.Priority,
            rule.CreatedAt,
            rule.UpdatedAt);
    }

    public static CallSummary ToSummary(this MockCall call) =>
        new(call.Id, call.ReceivedAt, call.Method, call.Path, call.Outcome, call.RuleId, call.RuleName, call.ResponseStatus, call.DurationMs);

    public static CallDetail ToDetail(this MockCall call)
    {
        var requestFormat = BodyFormatDetector.Detect(call.ContentType, call.Body);
        var responseFormat = BodyFormatDetector.Detect(call.ResponseContentType, call.ResponseBody);
        return new CallDetail(
            call.Id,
            call.ReceivedAt,
            call.Method,
            call.Path,
            call.Outcome,
            call.RuleId,
            call.RuleName,
            call.ResponseStatus,
            call.DurationMs,
            new CallRequestDetail(
                call.QueryString,
                call.Query,
                call.Headers,
                call.ContentType,
                call.RequestSizeBytes,
                requestFormat,
                BodyRenderer.Render(requestFormat, call.Body),
                Convert.ToBase64String(call.Body),
                call.SourceIp),
            new CallResponseDetail(
                call.ResponseStatus,
                call.ResponseHeaders,
                call.ResponseContentType,
                responseFormat,
                BodyRenderer.Render(responseFormat, call.ResponseBody),
                Convert.ToBase64String(call.ResponseBody)),
            call.MissingVariables,
            call.DelayMs,
            call.Notes);
    }
}

public sealed class MockServerBodyValidator : AbstractValidator<MockServerBody>
{
    public MockServerBodyValidator()
    {
        RuleFor(body => body.Name).NotEmpty().Must(name => name.Trim().Length is >= 1 and <= MockServer.MaxNameLength)
            .WithMessage($"Name must have between 1 and {MockServer.MaxNameLength} characters.");
        RuleFor(body => body.Environment).MaximumLength(100);
    }
}

public sealed class RuleBodyValidator : AbstractValidator<RuleBody>
{
    public RuleBodyValidator()
    {
        RuleFor(body => body.Name).NotEmpty().MaximumLength(MockRule.MaxNameLength);
        RuleFor(body => body.Method).NotEmpty()
            .Must(method => MockRule.Methods.Contains(method?.ToUpperInvariant()))
            .WithMessage($"Method must be one of: {string.Join(", ", MockRule.Methods)}.");
        RuleFor(body => body.Path).NotEmpty().MaximumLength(RoutePattern.MaxLength);
        RuleFor(body => body.DelayMs).InclusiveBetween(0, MockRule.MaxDelayMs).When(body => body.DelayMs.HasValue);
        RuleFor(body => body.Response).NotNull();
        RuleFor(body => body.Response).ChildRules(response =>
        {
            response.RuleFor(r => r.Status).NotEmpty().MaximumLength(64);
            response.RuleFor(r => r.ContentType).MaximumLength(256);
            response.RuleFor(r => r.BodyEncoding)
                .Must(encoding => encoding is null or BodyEncodings.Text or BodyEncodings.Base64)
                .WithMessage("BodyEncoding must be 'text' or 'base64'.");
            response.RuleFor(r => r.Body)
                .Must(body => body is null || Convert.TryFromBase64String(body, new byte[body.Length], out _))
                .When(r => r.BodyEncoding == BodyEncodings.Base64)
                .WithMessage("Body is not valid base64.");
            response.RuleForEach(r => r.Headers ?? new Dictionary<string, string[]>())
                .Must(header => !string.IsNullOrWhiteSpace(header.Key) && header.Value is not null)
                .OverridePropertyName("Headers")
                .WithMessage("Header names must not be empty and values must be a list.");
        }).When(body => body.Response is not null);
        RuleForEach(body => AllConditions(body))
            .Must(condition => !string.IsNullOrWhiteSpace(condition.Key) && condition.Value is not null)
            .OverridePropertyName("Conditions")
            .WithMessage("Condition names must not be empty and values are required.");
    }

    private static IEnumerable<KeyValuePair<string, string>> AllConditions(RuleBody body) =>
        (body.Conditions?.Headers ?? []).Concat(body.Conditions?.Query ?? []);
}
