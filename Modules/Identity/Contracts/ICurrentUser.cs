using System.Security.Claims;
using Microsoft.Extensions.Primitives;
using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Identity.Contracts;

/// <summary>Who is calling: a signed-in user (JWT) and/or an API key. Either may be absent.</summary>
public sealed record Caller(Guid? UserId, string? ApiKey)
{
    public const string ApiKeyHeader = "X-Api-Key";
    public const string ApiKeyQuery = "api_key";
    public const string SubjectClaim = "sub";

    public static readonly Caller Anonymous = new(null, null);

    public static readonly Error NotAuthenticated =
        Error.Unauthorized("auth.not_authenticated", "Sign in or provide an API key.");

    public bool IsAnonymous => UserId is null && string.IsNullOrEmpty(ApiKey);

    public static Caller From(ClaimsPrincipal? user, HttpContext? context)
    {
        Guid? userId = Guid.TryParse(user?.FindFirst(SubjectClaim)?.Value, out var id) ? id : null;
        var key = context?.Request.Headers[ApiKeyHeader] ?? StringValues.Empty;
        if (StringValues.IsNullOrEmpty(key) && context?.Request.Path.StartsWithSegments("/hubs") == true)
        {
            key = context.Request.Query[ApiKeyQuery];
        }

        return new Caller(userId, StringValues.IsNullOrEmpty(key) ? null : key.ToString());
    }
}

public interface ICurrentUser
{
    Caller Caller { get; }
}

public sealed record UserRef(Guid Id, string Email);

public interface IUserDirectory
{
    Task<UserRef?> FindByEmailAsync(string email, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, UserRef>> GetAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);
}
