using Microsoft.EntityFrameworkCore;
using RelayFox.Api.Modules.Environments.Contracts;
using RelayFox.Api.Modules.Environments.Domain;
using RelayFox.Api.Modules.Environments.Security;
using RelayFox.Api.Modules.Workspaces.Contracts;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Results;
using RelayFox.Api.Shared.Validation;

namespace RelayFox.Api.Modules.Environments.Features;

public sealed class GlobalsHandler(IWorkspaceAccess workspaces, RelayFoxDbContext db, SecretProtector protector, TimeProvider timeProvider)
{
    public async Task<Result<VariablesResponse>> GetAsync(string token, CancellationToken cancellationToken)
    {
        var workspace = await workspaces.ResolveAsync(token, cancellationToken);
        if (workspace.IsFailure)
        {
            return workspace.Error;
        }

        var global = await FindGlobalAsync(workspace.Value.Id, cancellationToken);
        return global is null
            ? new VariablesResponse([], UpdatedAt: null)
            : new VariablesResponse(global.Variables.ToDtos(), global.UpdatedAt);
    }

    public async Task<Result<VariablesResponse>> ReplaceAsync(string token, ReplaceVariablesBody body, CancellationToken cancellationToken)
    {
        var workspace = await workspaces.ResolveAsync(token, cancellationToken);
        if (workspace.IsFailure)
        {
            return workspace.Error;
        }

        var global = await FindGlobalAsync(workspace.Value.Id, cancellationToken);
        if (global is null)
        {
            global = VariableSet.CreateGlobal(workspace.Value.Id, timeProvider);
            db.Add(global);
        }

        var replaced = global.ReplaceVariables(body.Variables.ToInputs(), protector.Protect, timeProvider);
        if (replaced.IsFailure)
        {
            return replaced.Error;
        }

        await db.SaveChangesAsync(cancellationToken);
        return new VariablesResponse(global.Variables.ToDtos(), global.UpdatedAt);
    }

    private Task<VariableSet?> FindGlobalAsync(Guid workspaceId, CancellationToken cancellationToken) =>
        db.Set<VariableSet>().SingleOrDefaultAsync(s => s.WorkspaceId == workspaceId && s.Kind == VariableSetKind.Global, cancellationToken);
}

internal static class GlobalsEndpoints
{
    public static void MapGlobals(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/workspaces/{token}/variables").WithTags("Environments");

        group.MapGet("/", async (string token, GlobalsHandler handler, CancellationToken cancellationToken) =>
                (await handler.GetAsync(token, cancellationToken)).Match(variables => TypedResults.Ok(variables)))
            .WithName("GetGlobalVariables")
            .Produces<VariablesResponse>();

        group.MapPut("/", async (string token, ReplaceVariablesBody body, GlobalsHandler handler, CancellationToken cancellationToken) =>
                (await handler.ReplaceAsync(token, body, cancellationToken)).Match(variables => TypedResults.Ok(variables)))
            .WithName("ReplaceGlobalVariables")
            .WithValidation<ReplaceVariablesBody>()
            .Produces<VariablesResponse>();

        group.ProducesProblem(StatusCodes.Status404NotFound);
    }
}
