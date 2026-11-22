using System.Text.Json;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RelayFox.Api.Modules.Environments.Contracts;
using RelayFox.Api.Modules.Mocks.Contracts;
using RelayFox.Api.Modules.Mocks.Domain;
using RelayFox.Api.Shared.Http;
using RelayFox.Api.Shared.Messaging;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Results;
using RelayFox.Api.Shared.Security;

namespace RelayFox.Api.Modules.Mocks.Runtime;

public sealed partial class MockRequestHandler(
    RelayFoxDbContext db,
    CompiledRuleCache rules,
    IVariableScopeProvider variables,
    IIntegrationEventPublisher publisher,
    TimeProvider timeProvider,
    IOptions<MocksOptions> options,
    ILogger<MockRequestHandler> logger)
{
    public const string MockHeader = "X-RelayFox-Mock";
    public const string RuleHeader = "X-RelayFox-Mock-Rule";

    private static readonly Error TooLarge = Error.PayloadTooLarge("mocks.payload_too_large", "The request body exceeds the limit.");

    public async Task HandleAsync(HttpContext context, string token)
    {
        var cancellationToken = context.RequestAborted;
        var receivedAt = timeProvider.GetUtcNow();
        var started = timeProvider.GetTimestamp();

        var server = SecureToken.IsValid(token)
            ? await db.Set<MockServer>().AsNoTracking()
                .Where(s => s.Token == token)
                .Select(s => new { s.Id, s.WorkspaceId, s.EnvironmentName, s.RulesVersion })
                .SingleOrDefaultAsync(cancellationToken)
            : null;
        if (server is null)
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        var segments = PathSegments(context.Request, token);
        var path = "/" + string.Join('/', segments);
        var maxBodyBytes = options.Value.MaxBodyBytes;
        var captured = await RawRequestReader.ReadAsync(context.Request, path.TrimStart('/'), maxBodyBytes, TooLarge, cancellationToken);

        MockCallResult result;
        CapturedRequest request;
        if (captured.IsFailure)
        {
            request = EmptyRequest(context.Request, path);
            result = JsonResult(MockCallOutcome.PayloadTooLarge, StatusCodes.Status413PayloadTooLarge, new { error = "payload_too_large", maxBodyBytes });
            await WriteAsync(context, result, matched: false, cancellationToken);
            await RecordAsync(server.Id, server.WorkspaceId, request, context.Request.ContentLength ?? 0, result, receivedAt, started);
            return;
        }

        request = captured.Value;
        var compiled = await rules.GetAsync(server.Id, server.RulesVersion, cancellationToken);
        var match = RouteMatcher.Match(compiled, new IncomingRequest(request.Method, segments, request.Headers, request.Query));
        if (match is null)
        {
            result = JsonResult(MockCallOutcome.Unmatched, StatusCodes.Status404NotFound, new { error = "no_mock_matched", method = request.Method, path });
            await WriteAsync(context, result, matched: false, cancellationToken);
            await RecordAsync(server.Id, server.WorkspaceId, request, request.Body.Length, result, receivedAt, started);
            return;
        }

        var scope = await variables.GetPublicAsync(server.WorkspaceId, server.EnvironmentName, cancellationToken);
        var rendered = ResponseRenderer.Render(match, request, scope.Variables.ToDictionary(v => v.Key, v => v.Value.Value, StringComparer.OrdinalIgnoreCase));
        var rule = match.Rule;
        result = new MockCallResult(
            MockCallOutcome.Matched,
            rule.Id,
            rule.Name,
            rendered.Status,
            rendered.Headers,
            rendered.Body,
            rendered.ContentType,
            rendered.MissingVariables,
            rendered.Notes.Count == 0 ? null : string.Join("; ", rendered.Notes),
            rule.DelayMs);

        try
        {
            if (rule.DelayMs > 0)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(rule.DelayMs), timeProvider, cancellationToken);
            }

            await WriteAsync(context, result, matched: true, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            result = result with { Outcome = MockCallOutcome.Cancelled, Status = MockCall.StatusClientClosedRequest };
        }

        await RecordAsync(server.Id, server.WorkspaceId, request, request.Body.Length, result, receivedAt, started);
    }

    /// <summary>Decoded segments after <c>/mock/{token}</c>, taken from the raw target so encoded slashes stay inside a segment.</summary>
    private static List<string> PathSegments(HttpRequest request, string token)
    {
        var raw = request.HttpContext.Features.Get<IHttpRequestFeature>()?.RawTarget;
        var target = string.IsNullOrEmpty(raw) || !raw.StartsWith('/') ? request.Path.Value ?? "/" : raw.Split('?', 2)[0];
        var segments = RoutePattern.SplitPath(target);
        var start = segments.FindIndex(segment => segment == token);
        return segments.Skip(start + 1).Select(Uri.UnescapeDataString).ToList();
    }

    private static CapturedRequest EmptyRequest(HttpRequest request, string path) => new(
        request.Method,
        path,
        request.QueryString.Value ?? string.Empty,
        request.Query.ToDictionary(p => p.Key, p => p.Value.Select(v => v ?? string.Empty).ToArray(), StringComparer.OrdinalIgnoreCase),
        request.Headers.ToDictionary(p => p.Key, p => p.Value.Select(v => v ?? string.Empty).ToArray(), StringComparer.OrdinalIgnoreCase),
        request.HttpContext.Connection.RemoteIpAddress?.ToString(),
        request.ContentType,
        [],
        new EventMetadata(request.Protocol, request.Scheme, request.Host.Value ?? string.Empty, request.Headers.UserAgent.ToString()));

    private static MockCallResult JsonResult(MockCallOutcome outcome, int status, object payload) => new(
        outcome,
        RuleId: null,
        RuleName: null,
        status,
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase),
        JsonSerializer.SerializeToUtf8Bytes(payload, JsonSerializerOptions.Web),
        "application/json",
        [],
        Notes: null,
        DelayMs: 0);

    private static async Task WriteAsync(HttpContext context, MockCallResult result, bool matched, CancellationToken cancellationToken)
    {
        var response = context.Response;
        response.StatusCode = result.Status;
        foreach (var (name, values) in result.Headers)
        {
            response.Headers.Append(name, values);
        }

        if (result.ContentType is not null)
        {
            response.ContentType = result.ContentType;
        }

        response.Headers[MockHeader] = matched ? "matched" : "unmatched";
        if (result.RuleId is { } ruleId)
        {
            response.Headers[RuleHeader] = ruleId.ToString();
        }

        if (result.Body.Length > 0 && !HttpMethods.IsHead(context.Request.Method))
        {
            await response.Body.WriteAsync(result.Body, cancellationToken);
        }
    }

    private async Task RecordAsync(Guid serverId, Guid workspaceId, CapturedRequest request, long sizeBytes, MockCallResult result, DateTimeOffset receivedAt, long started)
    {
        var call = MockCall.Record(serverId, request, sizeBytes, result, receivedAt, timeProvider.GetElapsedTime(started));
        db.Add(call);
        await db.SaveChangesAsync(CancellationToken.None);

        try
        {
            await publisher.PublishAsync(
                new MockCallReceived(call.Id, serverId, workspaceId, call.Method, call.Path, ToWire(call.Outcome), call.ResponseStatus, call.RuleId, call.ReceivedAt),
                CancellationToken.None);
        }
        catch (Exception exception)
        {
            LogPublishFailed(exception, call.Id);
        }
    }

    private static string ToWire(MockCallOutcome outcome) => JsonNamingPolicy.SnakeCaseLower.ConvertName(outcome.ToString());

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to publish MockCallReceived for call {CallId}")]
    private partial void LogPublishFailed(Exception exception, Guid callId);
}
