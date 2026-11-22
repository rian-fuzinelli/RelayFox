using Microsoft.EntityFrameworkCore;
using RelayFox.Api.Modules.Environments.Contracts;
using RelayFox.Api.Modules.Environments.Domain;
using RelayFox.Api.Modules.Environments.Features;
using RelayFox.Api.Modules.Environments.Security;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Environments;

internal sealed class CollectionVariables(RelayFoxDbContext db, SecretProtector protector, TimeProvider timeProvider) : ICollectionVariables
{
    public async Task<VariablesResponse> GetAsync(Guid workspaceId, Guid collectionId, CancellationToken cancellationToken)
    {
        var set = await FindAsync(workspaceId, collectionId, cancellationToken);
        return set is null ? new VariablesResponse([], UpdatedAt: null) : new VariablesResponse(set.Variables.ToDtos(), set.UpdatedAt);
    }

    public async Task<Result<VariablesResponse>> ReplaceAsync(Guid workspaceId, Guid collectionId, ReplaceVariablesBody body, CancellationToken cancellationToken)
    {
        var set = await FindAsync(workspaceId, collectionId, cancellationToken);
        if (set is null)
        {
            set = VariableSet.CreateForCollection(workspaceId, collectionId, timeProvider);
            db.Add(set);
        }

        var replaced = set.ReplaceVariables(body.Variables.ToInputs(), protector.Protect, timeProvider);
        if (replaced.IsFailure)
        {
            return replaced.Error;
        }

        await db.SaveChangesAsync(cancellationToken);
        return new VariablesResponse(set.Variables.ToDtos(), set.UpdatedAt);
    }

    public Task DeleteAsync(Guid collectionId, CancellationToken cancellationToken) =>
        db.Set<VariableSet>()
            .Where(s => s.Kind == VariableSetKind.Collection && s.OwnerId == collectionId)
            .ExecuteDeleteAsync(cancellationToken);

    private Task<VariableSet?> FindAsync(Guid workspaceId, Guid collectionId, CancellationToken cancellationToken) =>
        db.Set<VariableSet>().SingleOrDefaultAsync(
            s => s.WorkspaceId == workspaceId && s.Kind == VariableSetKind.Collection && s.OwnerId == collectionId, cancellationToken);
}
