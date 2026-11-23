using Microsoft.EntityFrameworkCore;
using RelayFox.Api.Modules.Identity.Contracts;
using RelayFox.Api.Modules.Workspaces.Contracts;
using RelayFox.Api.Modules.Workspaces.Domain;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Workspaces.Features;

public sealed record CreateWorkspaceResponse(string Token, DateTimeOffset CreatedAt);

public sealed record MyWorkspace(string Token, string Role, DateTimeOffset CreatedAt, DateTimeOffset JoinedAt);

public sealed record MyWorkspaceList(IReadOnlyList<MyWorkspace> Items);

public sealed class CreateWorkspaceHandler(RelayFoxDbContext db, ICurrentUser currentUser, IWorkspaceAccess access, TimeProvider timeProvider)
{
    public async Task<Result<CreateWorkspaceResponse>> HandleAsync(CancellationToken cancellationToken)
    {
        if (currentUser.Caller.UserId is not { } userId)
        {
            return Caller.NotAuthenticated;
        }

        var workspace = Workspace.Create(timeProvider);
        db.Add(workspace);
        db.Add(WorkspaceMember.Create(workspace.Id, userId, MemberRole.Owner, timeProvider));
        await db.SaveChangesAsync(cancellationToken);
        return new CreateWorkspaceResponse(workspace.Token.Value, workspace.CreatedAt);
    }

    public async Task<Result<MyWorkspaceList>> ListMineAsync(CancellationToken cancellationToken)
    {
        if (currentUser.Caller.UserId is not { } userId)
        {
            return Caller.NotAuthenticated;
        }

        var rows = await db.Set<WorkspaceMember>().AsNoTracking()
            .Where(m => m.UserId == userId)
            .Join(db.Set<Workspace>(), m => m.WorkspaceId, w => w.Id, (m, w) => new { m.Role, m.JoinedAt, w.Token, w.CreatedAt })
            .OrderByDescending(row => row.JoinedAt)
            .ToListAsync(cancellationToken);
        return new MyWorkspaceList([.. rows.Select(r => new MyWorkspace(
            r.Token.Value, r.Role == MemberRole.Owner ? WorkspaceRoles.Owner : WorkspaceRoles.Member, r.CreatedAt, r.JoinedAt))]);
    }

    public async Task<Result<bool>> DeleteAsync(string token, CancellationToken cancellationToken)
    {
        var workspace = await access.ResolveAsync(token, cancellationToken);
        if (workspace.IsFailure)
        {
            return workspace.Error;
        }

        if (!workspace.Value.IsOwner)
        {
            return MembershipErrors.OwnerOnly;
        }

        await db.Set<Workspace>().Where(w => w.Id == workspace.Value.Id).ExecuteDeleteAsync(cancellationToken);
        return true;
    }
}

internal static class CreateWorkspaceEndpoint
{
    public static void MapCreateWorkspace(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/workspaces", async (CreateWorkspaceHandler handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(cancellationToken))
                    .Match(workspace => TypedResults.Created($"/api/workspaces/{workspace.Token}", workspace)))
            .WithName("CreateWorkspace")
            .WithTags("Workspaces")
            .Produces<CreateWorkspaceResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        endpoints.MapGet("/api/workspaces", async (CreateWorkspaceHandler handler, CancellationToken cancellationToken) =>
                (await handler.ListMineAsync(cancellationToken)).Match(list => TypedResults.Ok(list)))
            .WithName("ListMyWorkspaces")
            .WithTags("Workspaces")
            .Produces<MyWorkspaceList>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        endpoints.MapDelete("/api/workspaces/{token}", async (string token, CreateWorkspaceHandler handler, CancellationToken cancellationToken) =>
                (await handler.DeleteAsync(token, cancellationToken)).Match(_ => TypedResults.NoContent()))
            .WithName("DeleteWorkspace")
            .WithTags("Workspaces")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }
}
