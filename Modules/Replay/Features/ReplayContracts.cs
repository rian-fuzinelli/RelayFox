using FluentValidation;
using RelayFox.Api.Modules.Replay.Domain;
using RelayFox.Api.Modules.Requests.Contracts;

namespace RelayFox.Api.Modules.Replay.Features;

public sealed record EventReplayBody(string InboxToken, Guid EventId, string TargetUrl, bool? PreservePath, string? Environment, ReplayOverrides? Overrides);

public sealed record ExecutionReplayBody(Guid ExecutionId, string? Environment, ReplayOverrides? Overrides);

public sealed record ReplaySource(ReplaySourceKind Kind, Guid Id, string? InboxToken);

public sealed record ReplayResponse(
    Guid Id,
    ReplaySource Source,
    Guid ExecutionId,
    string ExecutionUrl,
    string Method,
    string Url,
    string? Environment,
    string Outcome,
    int? StatusCode,
    long DurationMs,
    OverridesSummary Overrides,
    DateTimeOffset CreatedAt);

public sealed record RunBody(Guid? FolderId, string? Environment, bool? StopOnFailure);

public sealed record RunItemResponse(
    int Order, Guid SavedRequestId, string Name, Guid? ExecutionId, string? Method, string? Url, int? StatusCode, long DurationMs, RunItemResult Result, string? Error);

public sealed record RunSummary(
    Guid Id, Guid CollectionId, Guid? FolderId, string? Environment, bool StopOnFailure, RunStatus Status,
    int Total, int Succeeded, int Failed, int Skipped, DateTimeOffset StartedAt, DateTimeOffset? CompletedAt);

public sealed record RunResponse(
    Guid Id, Guid CollectionId, Guid? FolderId, string? Environment, bool StopOnFailure, RunStatus Status,
    int Total, int Succeeded, int Failed, int Skipped, DateTimeOffset StartedAt, DateTimeOffset? CompletedAt,
    IReadOnlyList<RunItemResponse> Items);

internal static class ReplayMapping
{
    public static ReplayResponse ToResponse(this ReplayRecord replay, string workspaceToken) => new(
        replay.Id,
        new ReplaySource(replay.SourceKind, replay.SourceId, replay.InboxToken),
        replay.ExecutionId,
        $"/api/workspaces/{workspaceToken}/executions/{replay.ExecutionId}",
        replay.Method,
        replay.Url,
        replay.EnvironmentName,
        replay.Outcome,
        replay.StatusCode,
        replay.DurationMs,
        replay.Overrides,
        replay.CreatedAt);

    public static RunSummary ToSummary(this CollectionRun run) => new(
        run.Id, run.CollectionId, run.FolderId, run.EnvironmentName, run.StopOnFailure, run.Status,
        run.Total, run.Succeeded, run.Failed, run.Skipped, run.StartedAt, run.CompletedAt);

    public static RunResponse ToResponse(this CollectionRun run) => new(
        run.Id, run.CollectionId, run.FolderId, run.EnvironmentName, run.StopOnFailure, run.Status,
        run.Total, run.Succeeded, run.Failed, run.Skipped, run.StartedAt, run.CompletedAt,
        [.. run.Items.OrderBy(i => i.Order).Select(i => new RunItemResponse(i.Order, i.SavedRequestId, i.Name, i.ExecutionId, i.Method, i.Url, i.StatusCode, i.DurationMs, i.Result, i.Error))]);
}

internal static class OverridesRules
{
    private static readonly string[] Methods = ["GET", "POST", "PUT", "PATCH", "DELETE", "HEAD", "OPTIONS"];

    public static bool IsUrl(string? value) =>
        value is not null && (value.Contains("{{", StringComparison.Ordinal)
            || (Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https"));

    public static void Apply<T>(AbstractValidator<T> validator, Func<T, ReplayOverrides?> overrides)
    {
        validator.RuleFor(body => overrides(body)).ChildRules(rules =>
        {
            rules.RuleFor(o => o!.Method)
                .Must(method => method is null || Methods.Contains(method.ToUpperInvariant()))
                .WithMessage($"Method must be one of: {string.Join(", ", Methods)}.");
            rules.RuleFor(o => o!.Url).Must(url => url is null || IsUrl(url)).WithMessage("Url must be an absolute http(s) URL.");
            rules.RuleFor(o => o!.BodyEncoding)
                .Must(encoding => encoding is null or ReplaySpec.Text or ReplaySpec.Base64)
                .WithMessage("BodyEncoding must be 'text' or 'base64'.");
            rules.RuleFor(o => o!.Body)
                .Must(body => body is null || Convert.TryFromBase64String(body, new byte[body.Length], out _))
                .When(o => o!.BodyEncoding == ReplaySpec.Base64)
                .WithMessage("Body is not valid base64.");
            rules.RuleFor(o => o!.Headers)
                .Must(headers => headers?.Set is null || headers.Set.All(pair => !string.IsNullOrWhiteSpace(pair.Key) && pair.Value is not null))
                .WithMessage("Header names must not be empty and values must be a list.");
        }).When(body => overrides(body) is not null);
    }
}

public sealed class EventReplayBodyValidator : AbstractValidator<EventReplayBody>
{
    public EventReplayBodyValidator()
    {
        RuleFor(body => body.InboxToken).NotEmpty();
        RuleFor(body => body.EventId).NotEmpty();
        RuleFor(body => body.TargetUrl).Must(OverridesRules.IsUrl).WithMessage("TargetUrl must be an absolute http(s) URL.");
        OverridesRules.Apply(this, body => body.Overrides);
    }
}

public sealed class ExecutionReplayBodyValidator : AbstractValidator<ExecutionReplayBody>
{
    public ExecutionReplayBodyValidator()
    {
        RuleFor(body => body.ExecutionId).NotEmpty();
        OverridesRules.Apply(this, body => body.Overrides);
    }
}
