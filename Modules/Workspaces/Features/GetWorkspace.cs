using Microsoft.EntityFrameworkCore;
using RelayFox.Api.Modules.Workspaces.Contracts;
using RelayFox.Api.Modules.Workspaces.Domain;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Workspaces.Features;

public sealed record GetWorkspaceResponse(string Token, DateTimeOffset CreatedAt, int SavedRequestCount, int ExecutionCount);

public sealed class GetWorkspaceHandler(RelayFoxDbContext db, IWorkspaceAccess access, IWorkspaceUsage usage)
{
    public async Task<Result<GetWorkspaceResponse>> HandleAsync(string token, CancellationToken cancellationToken)
    {
        var workspace = await access.ResolveAsync(token, cancellationToken);
        if (workspace.IsFailure)
        {
            return workspace.Error;
        }

        var createdAt = await db.Set<Workspace>()
            .Where(w => w.Id == workspace.Value.Id)
            .Select(w => w.CreatedAt)
            .SingleAsync(cancellationToken);
        var counts = await usage.CountAsync(workspace.Value.Id, cancellationToken);

        return new GetWorkspaceResponse(workspace.Value.Token, createdAt, counts.SavedRequests, counts.Executions);
    }
}

internal static class GetWorkspaceEndpoint
{
    public static void MapGetWorkspace(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/api/workspaces/{token}", async (string token, GetWorkspaceHandler handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(token, cancellationToken)).Match(workspace => TypedResults.Ok(workspace)))
            .WithName("GetWorkspace")
            .WithTags("Workspaces")
            .Produces<GetWorkspaceResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);
}
