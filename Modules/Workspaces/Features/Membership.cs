using FluentValidation;
using Microsoft.EntityFrameworkCore;
using RelayFox.Api.Modules.Identity.Contracts;
using RelayFox.Api.Modules.Workspaces.Contracts;
using RelayFox.Api.Modules.Workspaces.Domain;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Results;
using RelayFox.Api.Shared.Validation;

namespace RelayFox.Api.Modules.Workspaces.Features;

public sealed record InviteBody(string Email);

public sealed record MemberResponse(Guid UserId, string Email, string Role, DateTimeOffset JoinedAt);

public sealed record MemberList(IReadOnlyList<MemberResponse> Items);

public sealed record ApiKeyBody(string Name);

public sealed record ApiKeyResponse(Guid Id, string Name, string Prefix, DateTimeOffset CreatedAt, DateTimeOffset? LastUsedAt, DateTimeOffset? RevokedAt);

/// <summary>The only response that carries the key value; it is never shown again.</summary>
public sealed record CreatedApiKeyResponse(Guid Id, string Name, string Prefix, string Key, DateTimeOffset CreatedAt);

public sealed record ApiKeyList(IReadOnlyList<ApiKeyResponse> Items);

public sealed class InviteBodyValidator : AbstractValidator<InviteBody>
{
    public InviteBodyValidator() => RuleFor(body => body.Email).NotEmpty().MaximumLength(254).EmailAddress();
}

public sealed class ApiKeyBodyValidator : AbstractValidator<ApiKeyBody>
{
    public ApiKeyBodyValidator() => RuleFor(body => body.Name).NotEmpty().MaximumLength(ApiKey.MaxNameLength);
}

public sealed class MembershipHandler(IWorkspaceAccess access, ICurrentUser currentUser, IUserDirectory users, RelayFoxDbContext db, TimeProvider timeProvider)
{
    public async Task<Result<MemberResponse>> InviteAsync(string token, InviteBody body, CancellationToken cancellationToken)
    {
        var owner = await OwnerAsync(token, cancellationToken);
        if (owner.IsFailure)
        {
            return owner.Error;
        }

        var user = await users.FindByEmailAsync(body.Email, cancellationToken);
        if (user is null)
        {
            return MembershipErrors.UserNotFound;
        }

        var workspaceId = owner.Value.Id;
        if (await db.Set<WorkspaceMember>().AnyAsync(m => m.WorkspaceId == workspaceId && m.UserId == user.Id, cancellationToken))
        {
            return MembershipErrors.AlreadyMember;
        }

        var member = WorkspaceMember.Create(workspaceId, user.Id, MemberRole.Member, timeProvider);
        db.Add(member);
        await db.SaveChangesAsync(cancellationToken);
        return new MemberResponse(user.Id, user.Email, WorkspaceRoles.Member, member.JoinedAt);
    }

    public async Task<Result<MemberList>> ListAsync(string token, CancellationToken cancellationToken)
    {
        var workspace = await access.ResolveAsync(token, cancellationToken);
        if (workspace.IsFailure)
        {
            return workspace.Error;
        }

        var workspaceId = workspace.Value.Id;
        var members = await db.Set<WorkspaceMember>().AsNoTracking()
            .Where(m => m.WorkspaceId == workspaceId)
            .OrderBy(m => m.Role == MemberRole.Owner ? 0 : 1).ThenBy(m => m.JoinedAt).ThenBy(m => m.UserId)
            .ToListAsync(cancellationToken);
        var emails = await users.GetAsync([.. members.Select(m => m.UserId)], cancellationToken);
        return new MemberList([.. members.Select(m => new MemberResponse(
            m.UserId, emails.TryGetValue(m.UserId, out var user) ? user.Email : string.Empty,
            m.Role == MemberRole.Owner ? WorkspaceRoles.Owner : WorkspaceRoles.Member, m.JoinedAt))]);
    }

    /// <summary>The owner removes anyone but themselves; a member may remove only themselves (leave).</summary>
    public async Task<Result<bool>> RemoveAsync(string token, Guid userId, CancellationToken cancellationToken)
    {
        var workspace = await access.ResolveAsync(token, cancellationToken);
        if (workspace.IsFailure)
        {
            return workspace.Error;
        }

        var self = currentUser.Caller.UserId == userId;
        if (!workspace.Value.IsOwner && !(self && workspace.Value.Role == WorkspaceRoles.Member))
        {
            return MembershipErrors.OwnerOnly;
        }

        var workspaceId = workspace.Value.Id;
        var member = await db.Set<WorkspaceMember>().SingleOrDefaultAsync(m => m.WorkspaceId == workspaceId && m.UserId == userId, cancellationToken);
        if (member is null)
        {
            return MembershipErrors.MemberNotFound;
        }

        if (member.Role == MemberRole.Owner)
        {
            return MembershipErrors.OwnerCannotLeave;
        }

        db.Remove(member);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<Result<CreatedApiKeyResponse>> CreateKeyAsync(string token, ApiKeyBody body, CancellationToken cancellationToken)
    {
        var owner = await OwnerAsync(token, cancellationToken);
        if (owner.IsFailure)
        {
            return owner.Error;
        }

        var workspaceId = owner.Value.Id;
        if (await db.Set<ApiKey>().CountAsync(k => k.WorkspaceId == workspaceId && k.RevokedAt == null, cancellationToken) >= ApiKey.MaxActivePerWorkspace)
        {
            return MembershipErrors.LimitExceeded("active API keys per workspace", ApiKey.MaxActivePerWorkspace);
        }

        var (key, value) = ApiKey.Create(workspaceId, body.Name, timeProvider);
        db.Add(key);
        await db.SaveChangesAsync(cancellationToken);
        return new CreatedApiKeyResponse(key.Id, key.Name, key.Prefix, value, key.CreatedAt);
    }

    public async Task<Result<ApiKeyList>> ListKeysAsync(string token, CancellationToken cancellationToken)
    {
        var owner = await OwnerAsync(token, cancellationToken);
        if (owner.IsFailure)
        {
            return owner.Error;
        }

        var workspaceId = owner.Value.Id;
        var keys = await db.Set<ApiKey>().AsNoTracking()
            .Where(k => k.WorkspaceId == workspaceId)
            .OrderByDescending(k => k.CreatedAt)
            .Select(k => new ApiKeyResponse(k.Id, k.Name, k.Prefix, k.CreatedAt, k.LastUsedAt, k.RevokedAt))
            .ToListAsync(cancellationToken);
        return new ApiKeyList(keys);
    }

    public async Task<Result<bool>> RevokeKeyAsync(string token, Guid keyId, CancellationToken cancellationToken)
    {
        var owner = await OwnerAsync(token, cancellationToken);
        if (owner.IsFailure)
        {
            return owner.Error;
        }

        var workspaceId = owner.Value.Id;
        var key = await db.Set<ApiKey>().SingleOrDefaultAsync(k => k.Id == keyId && k.WorkspaceId == workspaceId, cancellationToken);
        if (key is null)
        {
            return MembershipErrors.ApiKeyNotFound;
        }

        key.Revoke(timeProvider);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private async Task<Result<WorkspaceRef>> OwnerAsync(string token, CancellationToken cancellationToken)
    {
        var workspace = await access.ResolveAsync(token, cancellationToken);
        if (workspace.IsFailure)
        {
            return workspace.Error;
        }

        return workspace.Value.IsOwner ? workspace.Value : MembershipErrors.OwnerOnly;
    }
}

internal static class MembershipEndpoints
{
    public static void MapMembership(this IEndpointRouteBuilder endpoints)
    {
        var workspace = endpoints.MapGroup("/api/workspaces/{token}").WithTags("Workspaces");

        workspace.MapPost("/members", async (string token, InviteBody body, MembershipHandler handler, CancellationToken ct) =>
                (await handler.InviteAsync(token, body, ct)).Match(m => TypedResults.Created($"/api/workspaces/{token}/members/{m.UserId}", m)))
            .WithName("InviteMember").WithValidation<InviteBody>()
            .Produces<MemberResponse>(StatusCodes.Status201Created).ProducesProblem(StatusCodes.Status409Conflict);

        workspace.MapGet("/members", async (string token, MembershipHandler handler, CancellationToken ct) =>
                (await handler.ListAsync(token, ct)).Match(list => TypedResults.Ok(list)))
            .WithName("ListMembers").Produces<MemberList>();

        workspace.MapDelete("/members/{userId:guid}", async (string token, Guid userId, MembershipHandler handler, CancellationToken ct) =>
                (await handler.RemoveAsync(token, userId, ct)).Match(_ => TypedResults.NoContent()))
            .WithName("RemoveMember").Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status409Conflict);

        workspace.MapPost("/api-keys", async (string token, ApiKeyBody body, MembershipHandler handler, CancellationToken ct) =>
                (await handler.CreateKeyAsync(token, body, ct)).Match(k => TypedResults.Created($"/api/workspaces/{token}/api-keys/{k.Id}", k)))
            .WithName("CreateApiKey").WithValidation<ApiKeyBody>()
            .Produces<CreatedApiKeyResponse>(StatusCodes.Status201Created);

        workspace.MapGet("/api-keys", async (string token, MembershipHandler handler, CancellationToken ct) =>
                (await handler.ListKeysAsync(token, ct)).Match(list => TypedResults.Ok(list)))
            .WithName("ListApiKeys").Produces<ApiKeyList>();

        workspace.MapDelete("/api-keys/{keyId:guid}", async (string token, Guid keyId, MembershipHandler handler, CancellationToken ct) =>
                (await handler.RevokeKeyAsync(token, keyId, ct)).Match(_ => TypedResults.NoContent()))
            .WithName("RevokeApiKey").Produces(StatusCodes.Status204NoContent);

        workspace.ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }
}
