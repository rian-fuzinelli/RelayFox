using Microsoft.EntityFrameworkCore;
using RelayFox.Api.Modules.Identity.Contracts;
using RelayFox.Api.Modules.Workspaces.Contracts;
using RelayFox.Api.Modules.Workspaces.Domain;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Workspaces;

/// <summary>
/// The single authorization point for every workspace route: the token in the URL identifies the workspace,
/// and the caller must be a member (JWT) or hold an active API key of that workspace.
/// </summary>
internal sealed class WorkspaceAccess(RelayFoxDbContext db, ICurrentUser currentUser, TimeProvider timeProvider) : IWorkspaceAccess
{
    private static readonly TimeSpan LastUsedResolution = TimeSpan.FromMinutes(1);

    public Task<Result<WorkspaceRef>> ResolveAsync(string token, CancellationToken cancellationToken) =>
        ResolveAsync(token, currentUser.Caller, cancellationToken);

    public async Task<Result<WorkspaceRef>> ResolveAsync(string token, Caller caller, CancellationToken cancellationToken)
    {
        if (caller.IsAnonymous)
        {
            return Caller.NotAuthenticated;
        }

        if (!WorkspaceToken.TryParse(token, out var parsed))
        {
            return WorkspaceErrors.NotFound;
        }

        var workspaceId = await db.Set<Workspace>().AsNoTracking()
            .Where(w => w.Token == parsed)
            .Select(w => (Guid?)w.Id)
            .SingleOrDefaultAsync(cancellationToken);
        if (workspaceId is not { } id)
        {
            return WorkspaceErrors.NotFound;
        }

        if (caller.UserId is { } userId)
        {
            var role = await db.Set<WorkspaceMember>().AsNoTracking()
                .Where(m => m.WorkspaceId == id && m.UserId == userId)
                .Select(m => (MemberRole?)m.Role)
                .SingleOrDefaultAsync(cancellationToken);
            return role is null ? WorkspaceErrors.NotFound : new WorkspaceRef(id, token, ToWire(role.Value));
        }

        return await ResolveApiKeyAsync(id, token, caller.ApiKey!, cancellationToken);
    }

    private async Task<Result<WorkspaceRef>> ResolveApiKeyAsync(Guid workspaceId, string token, string value, CancellationToken cancellationToken)
    {
        var hash = ApiKey.HashOf(value);
        var key = await db.Set<ApiKey>().AsNoTracking()
            .Where(k => k.Hash == hash && k.RevokedAt == null)
            .Select(k => new { k.Id, k.WorkspaceId })
            .SingleOrDefaultAsync(cancellationToken);
        if (key is null)
        {
            return MembershipErrors.InvalidApiKey;
        }

        if (key.WorkspaceId != workspaceId)
        {
            return WorkspaceErrors.NotFound;
        }

        var now = timeProvider.GetUtcNow();
        var stale = now - LastUsedResolution;
        await db.Set<ApiKey>()
            .Where(k => k.Id == key.Id && (k.LastUsedAt == null || k.LastUsedAt < stale))
            .ExecuteUpdateAsync(setters => setters.SetProperty(k => k.LastUsedAt, now), cancellationToken);
        return new WorkspaceRef(workspaceId, token, WorkspaceRoles.ApiKey);
    }

    private static string ToWire(MemberRole role) => role == MemberRole.Owner ? WorkspaceRoles.Owner : WorkspaceRoles.Member;
}
