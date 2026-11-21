using RelayFox.Api.Modules.Workspaces.Domain;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Workspaces.Features;

public sealed record CreateWorkspaceResponse(string Token, DateTimeOffset CreatedAt);

public sealed class CreateWorkspaceHandler(RelayFoxDbContext db, TimeProvider timeProvider)
{
    public async Task<Result<CreateWorkspaceResponse>> HandleAsync(CancellationToken cancellationToken)
    {
        var workspace = Workspace.Create(timeProvider);
        db.Add(workspace);
        await db.SaveChangesAsync(cancellationToken);
        return new CreateWorkspaceResponse(workspace.Token.Value, workspace.CreatedAt);
    }
}

internal static class CreateWorkspaceEndpoint
{
    public static void MapCreateWorkspace(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/api/workspaces", async (CreateWorkspaceHandler handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(cancellationToken))
                    .Match(workspace => TypedResults.Created($"/api/workspaces/{workspace.Token}", workspace)))
            .WithName("CreateWorkspace")
            .WithTags("Workspaces")
            .Produces<CreateWorkspaceResponse>(StatusCodes.Status201Created);
}
