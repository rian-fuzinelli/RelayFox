using RelayFox.Api.Modules.Workspaces.Contracts;
using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Requests.Contracts;

/// <summary>An HTTP request as other modules see it. Text values are templates; the body is raw bytes.</summary>
public sealed record ReplaySpec(
    string Method,
    string Url,
    Dictionary<string, string[]> Headers,
    Dictionary<string, string[]> Query,
    byte[] Body,
    string BodyEncoding,
    string? ContentType,
    bool FollowRedirects,
    int? TimeoutMs)
{
    public const string Text = "text";
    public const string Base64 = "base64";
    public const string MaskedValue = "***";
}

public sealed record ExecutionSnapshot(Guid Id, ReplaySpec Request, ReplaySpec? Template, string? EnvironmentName);

public sealed record DispatchedExecution(Guid ExecutionId, string Method, string Url, string Outcome, int? StatusCode, long DurationMs, string? ErrorMessage);

public interface IRequestDispatcher
{
    /// <summary>Sends through the Request Studio (templates, SSRF guard, masking, history and RequestExecuted).</summary>
    Task<Result<DispatchedExecution>> DispatchAsync(WorkspaceRef workspace, ReplaySpec spec, string? environment, CancellationToken cancellationToken);

    Task<Result<DispatchedExecution>> DispatchSavedAsync(WorkspaceRef workspace, Guid savedRequestId, string? environment, CancellationToken cancellationToken);
}

public interface IExecutionSource
{
    Task<ExecutionSnapshot?> GetForReplayAsync(Guid workspaceId, Guid executionId, CancellationToken cancellationToken);
}
