using Microsoft.EntityFrameworkCore;
using RelayFox.Api.Modules.Requests.Contracts;
using RelayFox.Api.Modules.Requests.Domain;
using RelayFox.Api.Shared.Persistence;

namespace RelayFox.Api.Modules.Requests;

internal sealed class SavedRequestCatalog(RelayFoxDbContext db) : ISavedRequestCatalog
{
    public async Task<IReadOnlyDictionary<Guid, SavedRequestSummaryRef>> GetAsync(
        Guid workspaceId, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await db.Set<SavedRequest>()
            .AsNoTracking()
            .Where(saved => saved.WorkspaceId == workspaceId && ids.Contains(saved.Id))
            .Select(saved => new SavedRequestSummaryRef(saved.Id, saved.Name, saved.Spec.Method, saved.Spec.Url))
            .ToDictionaryAsync(summary => summary.Id, cancellationToken);

    // Runs inside the caller's transaction (Collections deletion) and deliberately publishes no
    // SavedRequestDeleted: the caller already removed the memberships it owns.
    public Task DeleteManyAsync(Guid workspaceId, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        db.Set<SavedRequest>()
            .Where(saved => saved.WorkspaceId == workspaceId && ids.Contains(saved.Id))
            .ExecuteDeleteAsync(cancellationToken);
}
