using Microsoft.EntityFrameworkCore;
using RelayFox.Api.Modules.Environments.Contracts;
using RelayFox.Api.Modules.Environments.Domain;
using RelayFox.Api.Modules.Environments.Security;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Environments;

internal sealed class VariableScopeProvider(RelayFoxDbContext db, SecretProtector protector) : IVariableScopeProvider
{
    public async Task<Result<VariableScope>> GetAsync(Guid workspaceId, string? environmentName, Guid? collectionId, CancellationToken cancellationToken)
    {
        var sets = db.Set<VariableSet>().AsNoTracking().Where(s => s.WorkspaceId == workspaceId);
        var global = await sets.SingleOrDefaultAsync(s => s.Kind == VariableSetKind.Global, cancellationToken);

        VariableSet? environment = null;
        if (environmentName is not null)
        {
            var normalized = VariableSet.Normalize(environmentName);
            environment = await sets.SingleOrDefaultAsync(s => s.Kind == VariableSetKind.Environment && s.NormalizedName == normalized, cancellationToken);
            if (environment is null)
            {
                return EnvironmentErrors.NotFound;
            }
        }

        VariableSet? collection = null;
        if (collectionId is not null)
        {
            collection = await sets.SingleOrDefaultAsync(s => s.Kind == VariableSetKind.Collection && s.OwnerId == collectionId, cancellationToken);
        }

        var merged = new Dictionary<string, ScopedVariable>(StringComparer.OrdinalIgnoreCase);
        var layers = (global?.Variables ?? []).Concat(collection?.Variables ?? []).Concat(environment?.Variables ?? []);
        foreach (var variable in layers)
        {
            var resolved = Reveal(variable);
            if (resolved.IsFailure)
            {
                return resolved.Error;
            }

            merged[variable.Name] = resolved.Value;
        }

        return new VariableScope(environment?.Name, merged);
    }

    public async Task<VariableScope> GetPublicAsync(Guid workspaceId, string? environmentName, CancellationToken cancellationToken)
    {
        var normalized = environmentName is null ? null : VariableSet.Normalize(environmentName);
        var sets = await db.Set<VariableSet>()
            .AsNoTracking()
            .Where(s => s.WorkspaceId == workspaceId
                && (s.Kind == VariableSetKind.Global || (s.Kind == VariableSetKind.Environment && s.NormalizedName == normalized)))
            .ToListAsync(cancellationToken);

        var environment = sets.SingleOrDefault(s => s.Kind == VariableSetKind.Environment);
        var merged = new Dictionary<string, ScopedVariable>(StringComparer.OrdinalIgnoreCase);
        var layers = sets.Where(s => s.Kind == VariableSetKind.Global).SelectMany(s => s.Variables).Concat(environment?.Variables ?? []);
        foreach (var variable in layers)
        {
            if (variable.Secret)
            {
                merged.Remove(variable.Name);
                continue;
            }

            merged[variable.Name] = new ScopedVariable(variable.Value, Secret: false);
        }

        return new VariableScope(environment?.Name, merged);
    }

    private Result<ScopedVariable> Reveal(Variable variable)
    {
        if (!variable.Secret)
        {
            return new ScopedVariable(variable.Value, Secret: false);
        }

        return protector.TryUnprotect(variable.Value, out var plain)
            ? new ScopedVariable(plain, Secret: true)
            : EnvironmentErrors.SecretUnavailable(variable.Name);
    }
}
