using System.Security.Cryptography;
using System.Text;
using RelayFox.Api.Shared.Results;
using RelayFox.Api.Shared.Security;

namespace RelayFox.Api.Modules.Workspaces.Domain;

public enum MemberRole
{
    Owner,
    Member,
}

public sealed class WorkspaceMember
{
    private WorkspaceMember()
    {
    }

    public Guid WorkspaceId { get; private set; }

    public Guid UserId { get; private set; }

    public MemberRole Role { get; private set; }

    public DateTimeOffset JoinedAt { get; private set; }

    public static WorkspaceMember Create(Guid workspaceId, Guid userId, MemberRole role, TimeProvider timeProvider) => new()
    {
        WorkspaceId = workspaceId,
        UserId = userId,
        Role = role,
        JoinedAt = timeProvider.GetUtcNow(),
    };
}

public sealed class ApiKey
{
    public const string ValuePrefix = "rfx_";
    public const int VisiblePrefixLength = 12;
    public const int MaxNameLength = 100;
    public const int MaxActivePerWorkspace = 10;

    private ApiKey()
    {
    }

    public Guid Id { get; private set; }

    public Guid WorkspaceId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    /// <summary>First characters of the value, so users can tell keys apart. Not enough to use the key.</summary>
    public string Prefix { get; private set; } = string.Empty;

    /// <summary>SHA-256 (hex) of the full value; the value itself is never stored.</summary>
    public string Hash { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? LastUsedAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public static (ApiKey Key, string Value) Create(Guid workspaceId, string name, TimeProvider timeProvider)
    {
        var now = timeProvider.GetUtcNow();
        var value = ValuePrefix + SecureToken.New();
        return (new ApiKey
        {
            Id = Guid.CreateVersion7(now),
            WorkspaceId = workspaceId,
            Name = name.Trim(),
            Prefix = value[..VisiblePrefixLength],
            Hash = HashOf(value),
            CreatedAt = now,
        }, value);
    }

    public static string HashOf(string value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    public void Revoke(TimeProvider timeProvider) => RevokedAt ??= timeProvider.GetUtcNow();
}

public static class MembershipErrors
{
    public static readonly Error OwnerOnly =
        Error.Forbidden("workspaces.owner_only", "Only the workspace owner can do this.");

    public static readonly Error UserNotFound =
        Error.NotFound("workspaces.user_not_found", "No account exists with this email.");

    public static readonly Error AlreadyMember =
        Error.Conflict("workspaces.already_member", "This user is already a member of the workspace.");

    public static readonly Error MemberNotFound =
        Error.NotFound("workspaces.member_not_found", "This user is not a member of the workspace.");

    public static readonly Error OwnerCannotLeave =
        Error.Conflict("workspaces.owner_cannot_leave", "The owner cannot leave or be removed from the workspace.");

    public static readonly Error ApiKeyNotFound =
        Error.NotFound("workspaces.api_key_not_found", "The API key does not exist in this workspace.");

    public static readonly Error InvalidApiKey =
        Error.Unauthorized("workspaces.invalid_api_key", "The API key is invalid or revoked.");

    public static Error LimitExceeded(string what, int limit) =>
        Error.Validation("workspaces.limit_exceeded", $"At most {limit} {what} are allowed.").WithMetadata("limit", limit);
}
