using Microsoft.EntityFrameworkCore;
using Npgsql;
using RelayFox.Api.Modules.Environments.Contracts;
using RelayFox.Api.Modules.Environments.Domain;
using RelayFox.Api.Modules.Environments.Security;
using RelayFox.Api.Modules.Workspaces.Contracts;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Results;
using RelayFox.Api.Shared.Validation;

namespace RelayFox.Api.Modules.Environments.Features;

public sealed class EnvironmentsHandler(IWorkspaceAccess workspaces, RelayFoxDbContext db, SecretProtector protector, TimeProvider timeProvider)
{
    private const string UniqueViolation = "23505";

    public async Task<Result<EnvironmentResponse>> CreateAsync(string token, EnvironmentBody body, CancellationToken cancellationToken)
    {
        var workspace = await workspaces.ResolveAsync(token, cancellationToken);
        if (workspace.IsFailure)
        {
            return workspace.Error;
        }

        if (await NameTakenAsync(workspace.Value.Id, body.Name, exceptId: null, cancellationToken))
        {
            return EnvironmentErrors.NameConflict;
        }

        var environment = VariableSet.CreateEnvironment(workspace.Value.Id, body.Name, timeProvider);
        var replaced = environment.ReplaceVariables(body.Variables.ToInputs(), protector.Protect, timeProvider);
        if (replaced.IsFailure)
        {
            return replaced.Error;
        }

        db.Add(environment);
        return await SaveAsync(environment, cancellationToken);
    }

    public async Task<Result<EnvironmentList>> ListAsync(string token, CancellationToken cancellationToken)
    {
        var workspace = await workspaces.ResolveAsync(token, cancellationToken);
        if (workspace.IsFailure)
        {
            return workspace.Error;
        }

        var environments = await Environments(workspace.Value.Id).AsNoTracking().OrderBy(s => s.NormalizedName).ToListAsync(cancellationToken);
        return new EnvironmentList([.. environments.Select(s => new EnvironmentSummary(s.Id, s.Name!, s.Variables.Count, s.UpdatedAt))]);
    }

    public async Task<Result<EnvironmentResponse>> GetAsync(string token, Guid id, CancellationToken cancellationToken)
    {
        var environment = await FindAsync(token, id, cancellationToken);
        return environment.IsFailure ? environment.Error : environment.Value.ToResponse();
    }

    public async Task<Result<EnvironmentResponse>> UpdateAsync(string token, Guid id, EnvironmentBody body, CancellationToken cancellationToken)
    {
        var found = await FindAsync(token, id, cancellationToken);
        if (found.IsFailure)
        {
            return found.Error;
        }

        var environment = found.Value;
        if (await NameTakenAsync(environment.WorkspaceId, body.Name, exceptId: environment.Id, cancellationToken))
        {
            return EnvironmentErrors.NameConflict;
        }

        environment.Rename(body.Name, timeProvider);
        var replaced = environment.ReplaceVariables(body.Variables.ToInputs(), protector.Protect, timeProvider);
        if (replaced.IsFailure)
        {
            return replaced.Error;
        }

        return await SaveAsync(environment, cancellationToken);
    }

    public async Task<Result<Guid>> DeleteAsync(string token, Guid id, CancellationToken cancellationToken)
    {
        var found = await FindAsync(token, id, cancellationToken);
        if (found.IsFailure)
        {
            return found.Error;
        }

        db.Remove(found.Value);
        await db.SaveChangesAsync(cancellationToken);
        return id;
    }

    private async Task<Result<VariableSet>> FindAsync(string token, Guid id, CancellationToken cancellationToken)
    {
        var workspace = await workspaces.ResolveAsync(token, cancellationToken);
        if (workspace.IsFailure)
        {
            return workspace.Error;
        }

        var environment = await Environments(workspace.Value.Id).SingleOrDefaultAsync(s => s.Id == id, cancellationToken);
        return environment is null ? EnvironmentErrors.NotFound : environment;
    }

    private Task<bool> NameTakenAsync(Guid workspaceId, string name, Guid? exceptId, CancellationToken cancellationToken)
    {
        var normalized = VariableSet.Normalize(name);
        return Environments(workspaceId).AnyAsync(s => s.NormalizedName == normalized && s.Id != exceptId, cancellationToken);
    }

    private IQueryable<VariableSet> Environments(Guid workspaceId) =>
        db.Set<VariableSet>().Where(s => s.WorkspaceId == workspaceId && s.Kind == VariableSetKind.Environment);

    private async Task<Result<EnvironmentResponse>> SaveAsync(VariableSet environment, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return environment.ToResponse();
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: UniqueViolation })
        {
            return EnvironmentErrors.NameConflict;
        }
    }
}

internal static class EnvironmentEndpoints
{
    public static void MapEnvironments(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/workspaces/{token}/environments").WithTags("Environments");

        group.MapPost("/", async (string token, EnvironmentBody body, EnvironmentsHandler handler, CancellationToken cancellationToken) =>
                (await handler.CreateAsync(token, body, cancellationToken))
                    .Match(environment => TypedResults.Created($"/api/workspaces/{token}/environments/{environment.Id}", environment)))
            .WithName("CreateEnvironment")
            .WithValidation<EnvironmentBody>()
            .Produces<EnvironmentResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapGet("/", async (string token, EnvironmentsHandler handler, CancellationToken cancellationToken) =>
                (await handler.ListAsync(token, cancellationToken)).Match(list => TypedResults.Ok(list)))
            .WithName("ListEnvironments")
            .Produces<EnvironmentList>();

        group.MapGet("/{id:guid}", async (string token, Guid id, EnvironmentsHandler handler, CancellationToken cancellationToken) =>
                (await handler.GetAsync(token, id, cancellationToken)).Match(environment => TypedResults.Ok(environment)))
            .WithName("GetEnvironment")
            .Produces<EnvironmentResponse>();

        group.MapPut("/{id:guid}", async (string token, Guid id, EnvironmentBody body, EnvironmentsHandler handler, CancellationToken cancellationToken) =>
                (await handler.UpdateAsync(token, id, body, cancellationToken)).Match(environment => TypedResults.Ok(environment)))
            .WithName("UpdateEnvironment")
            .WithValidation<EnvironmentBody>()
            .Produces<EnvironmentResponse>()
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapDelete("/{id:guid}", async (string token, Guid id, EnvironmentsHandler handler, CancellationToken cancellationToken) =>
                (await handler.DeleteAsync(token, id, cancellationToken)).Match(_ => TypedResults.NoContent()))
            .WithName("DeleteEnvironment")
            .Produces(StatusCodes.Status204NoContent);

        group.ProducesProblem(StatusCodes.Status404NotFound);
    }
}
