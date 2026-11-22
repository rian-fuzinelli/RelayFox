using System.Text;
using RelayFox.Api.Modules.Requests.Domain;
using RelayFox.Api.Shared.Http;

namespace RelayFox.Api.Modules.Requests.Features;

public sealed record RequestDetail(
    string Method,
    string Url,
    Dictionary<string, string[]> Headers,
    Dictionary<string, string[]> Query,
    string? ContentType,
    BodyFormat BodyFormat,
    string? Body,
    string BodyBase64,
    long SizeBytes,
    bool FollowRedirects,
    int? TimeoutMs);

public sealed record ResponseDetail(
    int StatusCode,
    string? ReasonPhrase,
    string HttpVersion,
    Dictionary<string, string[]> Headers,
    string? ContentType,
    string? ContentEncoding,
    BodyFormat BodyFormat,
    string? Body,
    string BodyBase64,
    long SizeBytes,
    bool Truncated,
    string FinalUrl);

public sealed record ExecutionDetailResponse(
    Guid Id,
    Guid? SavedRequestId,
    DateTimeOffset StartedAt,
    long DurationMs,
    string Outcome,
    string? ErrorMessage,
    string? EnvironmentName,
    Guid? CollectionId,
    string? CollectionName,
    RequestDetail? Template,
    RequestDetail Request,
    ResponseDetail? Response,
    IReadOnlyList<RedirectHop> Redirects);

public sealed record ExecutionSummaryResponse(
    Guid Id,
    DateTimeOffset StartedAt,
    string Method,
    string Url,
    string Outcome,
    int? StatusCode,
    long DurationMs,
    long? SizeBytes,
    Guid? SavedRequestId);

internal static class ExecutionDetailMapper
{
    public static ExecutionDetailResponse ToDetail(this RequestExecution execution) => new(
        execution.Id,
        execution.SavedRequestId,
        execution.StartedAt,
        execution.DurationMs,
        execution.Outcome.ToWire(),
        execution.ErrorMessage,
        execution.EnvironmentName,
        execution.CollectionId,
        execution.CollectionName,
        execution.Template is null ? null : ToDetail(execution.Template),
        ToDetail(execution.Request),
        execution.Response is null ? null : ToDetail(execution.Response),
        execution.Redirects);

    public static RequestDetail ToDetail(HttpRequestSpec spec)
    {
        var format = BodyFormatDetector.Detect(spec.ContentType, spec.Body);
        return new RequestDetail(
            spec.Method,
            spec.Url,
            spec.Headers,
            spec.Query,
            spec.ContentType,
            format,
            BodyRenderer.Render(format, spec.Body),
            Convert.ToBase64String(spec.Body),
            spec.Body.Length,
            spec.FollowRedirects,
            spec.TimeoutMs);
    }

    private static ResponseDetail ToDetail(ResponseSnapshot response)
    {
        var format = BodyFormatDetector.Detect(response.ContentType, response.Body);
        return new ResponseDetail(
            response.StatusCode,
            response.ReasonPhrase,
            response.HttpVersion,
            response.Headers,
            response.ContentType,
            response.ContentEncoding,
            format,
            Render(format, response),
            Convert.ToBase64String(response.Body),
            response.SizeBytes,
            response.Truncated,
            response.FinalUrl);
    }

    private static string? Render(BodyFormat format, ResponseSnapshot response) =>
        response.Truncated && format == BodyFormat.Json
            ? Encoding.UTF8.GetString(response.Body)
            : BodyRenderer.Render(format, response.Body);
}
