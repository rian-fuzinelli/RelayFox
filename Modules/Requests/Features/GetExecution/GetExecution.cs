using Microsoft.EntityFrameworkCore;
using RelayFox.Api.Modules.Requests.Domain;
using RelayFox.Api.Modules.Workspaces.Contracts;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Requests.Features.GetExecution;

public sealed class GetExecutionHandler(IWorkspaceAccess workspaces, RelayFoxDbContext db)
{
    public async Task<Result<ExecutionDetailResponse>> HandleAsync(string token, Guid executionId, CancellationToken cancellationToken)
    {
        var workspace = await workspaces.ResolveAsync(token, cancellationToken);
        if (workspace.IsFailure)
        {
            return workspace.Error;
        }

        var execution = await db.Set<RequestExecution>()
            .AsNoTracking()
            .SingleOrDefaultAsync(e => e.Id == executionId && e.WorkspaceId == workspace.Value.Id, cancellationToken);

        return execution is null ? RequestErrors.ExecutionNotFound : execution.ToDetail();
    }
}

internal static class GetExecutionEndpoint
{
    public static void MapGetExecution(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/api/workspaces/{token}/executions/{executionId:guid}", async (
                string token,
                Guid executionId,
                GetExecutionHandler handler,
                CancellationToken cancellationToken) =>
                (await handler.HandleAsync(token, executionId, cancellationToken)).Match(detail => TypedResults.Ok(detail)))
            .WithName("GetExecution")
            .WithTags("Requests")
            .Produces<ExecutionDetailResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);
}
