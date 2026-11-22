using Microsoft.EntityFrameworkCore;
using RelayFox.Api.Modules.Collections.Contracts;
using RelayFox.Api.Modules.Requests.Contracts;
using RelayFox.Api.Modules.Requests.Domain;
using RelayFox.Api.Modules.Requests.Features.ExecuteRequest;
using RelayFox.Api.Modules.Workspaces.Contracts;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Requests;

internal sealed class RequestDispatcher(RequestRunner runner, RelayFoxDbContext db, ICollectionPlacement placements) : IRequestDispatcher, IExecutionSource
{
    public async Task<Result<DispatchedExecution>> DispatchAsync(WorkspaceRef workspace, ReplaySpec spec, string? environment, CancellationToken cancellationToken)
    {
        var execution = await runner.RunAsync(workspace, ToSpec(spec), savedRequestId: null, environment, placement: null, cancellationToken);
        return execution.IsFailure ? execution.Error : ToDispatched(execution.Value);
    }

    public async Task<Result<DispatchedExecution>> DispatchSavedAsync(WorkspaceRef workspace, Guid savedRequestId, string? environment, CancellationToken cancellationToken)
    {
        var saved = await db.Set<SavedRequest>().AsNoTracking()
            .SingleOrDefaultAsync(s => s.Id == savedRequestId && s.WorkspaceId == workspace.Id, cancellationToken);
        if (saved is null)
        {
            return RequestErrors.SavedRequestNotFound;
        }

        var placement = await placements.GetPlacementAsync(saved.Id, cancellationToken);
        var execution = await runner.RunAsync(workspace, saved.Spec, saved.Id, environment, placement, cancellationToken);
        return execution.IsFailure ? execution.Error : ToDispatched(execution.Value);
    }

    public async Task<ExecutionSnapshot?> GetForReplayAsync(Guid workspaceId, Guid executionId, CancellationToken cancellationToken)
    {
        var execution = await db.Set<RequestExecution>().AsNoTracking()
            .SingleOrDefaultAsync(e => e.Id == executionId && e.WorkspaceId == workspaceId, cancellationToken);
        return execution is null
            ? null
            : new ExecutionSnapshot(execution.Id, ToReplay(execution.Request), execution.Template is null ? null : ToReplay(execution.Template), execution.EnvironmentName);
    }

    private static DispatchedExecution ToDispatched(RequestExecution execution) => new(
        execution.Id,
        execution.Request.Method,
        execution.Request.Url,
        execution.Outcome.ToWire(),
        execution.Response?.StatusCode,
        execution.DurationMs,
        execution.ErrorMessage);

    private static HttpRequestSpec ToSpec(ReplaySpec spec) => new(
        spec.Method.ToUpperInvariant(),
        spec.Url,
        spec.Headers,
        spec.Query,
        spec.Body,
        spec.ContentType,
        spec.FollowRedirects,
        spec.TimeoutMs,
        spec.BodyEncoding == ReplaySpec.Base64 ? HttpRequestSpec.Base64Encoding : HttpRequestSpec.TextEncoding);

    private static ReplaySpec ToReplay(HttpRequestSpec spec) => new(
        spec.Method,
        spec.Url,
        new Dictionary<string, string[]>(spec.Headers, StringComparer.OrdinalIgnoreCase),
        new Dictionary<string, string[]>(spec.Query, StringComparer.Ordinal),
        spec.Body,
        spec.HasTextBody ? ReplaySpec.Text : ReplaySpec.Base64,
        spec.ContentType,
        spec.FollowRedirects,
        spec.TimeoutMs);
}
