using Microsoft.EntityFrameworkCore;
using RelayFox.Api.Modules.Requests.Domain;
using RelayFox.Api.Modules.Workspaces.Contracts;
using RelayFox.Api.Shared.Pagination;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Results;
using RelayFox.Api.Shared.Validation;

namespace RelayFox.Api.Modules.Requests.Features.ListExecutions;

public sealed class ListExecutionsHandler(IWorkspaceAccess workspaces, RelayFoxDbContext db)
{
    public async Task<Result<Page<ExecutionSummaryResponse>>> HandleAsync(string token, PageQuery query, CancellationToken cancellationToken)
    {
        var workspace = await workspaces.ResolveAsync(token, cancellationToken);
        if (workspace.IsFailure)
        {
            return workspace.Error;
        }

        var executions = db.Set<RequestExecution>().AsNoTracking().Where(e => e.WorkspaceId == workspace.Value.Id);
        if (KeysetCursor.TryDecode(query.Cursor, out var cursor))
        {
            executions = executions.Where(e => e.StartedAt < cursor.Timestamp || (e.StartedAt == cursor.Timestamp && e.Id < cursor.Id));
        }

        var limit = query.EffectiveLimit;
        var rows = await executions
            .OrderByDescending(e => e.StartedAt)
            .ThenByDescending(e => e.Id)
            .Take(limit + 1)
            .Select(e => new
            {
                e.Id,
                e.StartedAt,
                e.Request.Method,
                e.Request.Url,
                e.Outcome,
                StatusCode = e.Response == null ? (int?)null : e.Response.StatusCode,
                e.DurationMs,
                SizeBytes = e.Response == null ? (long?)null : e.Response.SizeBytes,
                e.SavedRequestId,
            })
            .ToListAsync(cancellationToken);

        var items = rows
            .Take(limit)
            .Select(r => new ExecutionSummaryResponse(r.Id, r.StartedAt, r.Method, r.Url, r.Outcome.ToWire(), r.StatusCode, r.DurationMs, r.SizeBytes, r.SavedRequestId))
            .ToList();
        var nextCursor = rows.Count > limit ? new KeysetCursor(items[^1].StartedAt, items[^1].Id).Encode() : null;

        return new Page<ExecutionSummaryResponse>(items, nextCursor);
    }
}

internal static class ListExecutionsEndpoint
{
    public static void MapListExecutions(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/api/workspaces/{token}/executions", async (
                string token,
                [AsParameters] PageQuery query,
                ListExecutionsHandler handler,
                CancellationToken cancellationToken) =>
                (await handler.HandleAsync(token, query, cancellationToken)).Match(page => TypedResults.Ok(page)))
            .WithName("ListExecutions")
            .WithTags("Requests")
            .WithValidation<PageQuery>()
            .Produces<Page<ExecutionSummaryResponse>>()
            .ProducesProblem(StatusCodes.Status404NotFound);
}
