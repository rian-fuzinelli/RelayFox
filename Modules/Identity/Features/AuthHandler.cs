using System.Security.Claims;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using RelayFox.Api.Modules.Identity.Contracts;
using RelayFox.Api.Modules.Identity.Domain;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Identity.Features;

public sealed record CredentialsBody(string Email, string Password);

public sealed record RefreshBody(string RefreshToken);

public sealed record AuthResponse(string AccessToken, DateTimeOffset AccessTokenExpiresAt, string RefreshToken, DateTimeOffset RefreshTokenExpiresAt, UserResponse User);

public sealed record UserResponse(Guid Id, string Email, DateTimeOffset CreatedAt);

public sealed class CredentialsBodyValidator : AbstractValidator<CredentialsBody>
{
    public CredentialsBodyValidator()
    {
        RuleFor(body => body.Email).NotEmpty().MaximumLength(User.MaxEmailLength).EmailAddress();
        RuleFor(body => body.Password).NotEmpty().Length(User.MinPasswordLength, User.MaxPasswordLength);
    }
}

public sealed class RefreshBodyValidator : AbstractValidator<RefreshBody>
{
    public RefreshBodyValidator() => RuleFor(body => body.RefreshToken).NotEmpty().MaximumLength(128);
}

public sealed class AuthHandler(
    RelayFoxDbContext db,
    IPasswordHasher<User> hasher,
    IOptions<AuthOptions> options,
    TimeProvider timeProvider)
{
    private const string UniqueViolation = "23505";

    public async Task<Result<AuthResponse>> RegisterAsync(CredentialsBody body, CancellationToken cancellationToken)
    {
        var normalized = User.Normalize(body.Email);
        if (await db.Set<User>().AnyAsync(u => u.NormalizedEmail == normalized, cancellationToken))
        {
            return IdentityErrors.EmailTaken;
        }

        var user = User.Create(body.Email, u => hasher.HashPassword(u, body.Password), timeProvider);
        db.Add(user);
        try
        {
            return await IssueAsync(user, Guid.CreateVersion7(), cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: UniqueViolation })
        {
            return IdentityErrors.EmailTaken;
        }
    }

    public async Task<Result<AuthResponse>> LoginAsync(CredentialsBody body, CancellationToken cancellationToken)
    {
        var normalized = User.Normalize(body.Email);
        var user = await db.Set<User>().SingleOrDefaultAsync(u => u.NormalizedEmail == normalized, cancellationToken);
        if (user is null)
        {
            // Same work as a real check, so timing does not reveal which emails exist.
            hasher.HashPassword(User.Create("timing@invalid", _ => string.Empty, timeProvider), body.Password);
            return IdentityErrors.InvalidCredentials;
        }

        var verified = hasher.VerifyHashedPassword(user, user.PasswordHash, body.Password);
        if (verified == PasswordVerificationResult.Failed)
        {
            return IdentityErrors.InvalidCredentials;
        }

        if (verified == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.ChangePasswordHash(hasher.HashPassword(user, body.Password));
        }

        return await IssueAsync(user, Guid.CreateVersion7(), cancellationToken);
    }

    public async Task<Result<AuthResponse>> RefreshAsync(RefreshBody body, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var hash = RefreshToken.Hash(body.RefreshToken);
        var token = await db.Set<RefreshToken>().SingleOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
        if (token is null)
        {
            return IdentityErrors.InvalidRefreshToken;
        }

        if (token.IsSpent)
        {
            await RevokeFamilyAsync(token.FamilyId, now, cancellationToken);
            return IdentityErrors.InvalidRefreshToken;
        }

        if (token.IsExpired(now))
        {
            return IdentityErrors.InvalidRefreshToken;
        }

        var user = await db.Set<User>().SingleOrDefaultAsync(u => u.Id == token.UserId, cancellationToken);
        if (user is null)
        {
            return IdentityErrors.InvalidRefreshToken;
        }

        token.MarkUsed(now);
        return await IssueAsync(user, token.FamilyId, cancellationToken);
    }

    public async Task<Result<bool>> LogoutAsync(RefreshBody body, CancellationToken cancellationToken)
    {
        var hash = RefreshToken.Hash(body.RefreshToken);
        var token = await db.Set<RefreshToken>().AsNoTracking().SingleOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
        if (token is not null)
        {
            await RevokeFamilyAsync(token.FamilyId, timeProvider.GetUtcNow(), cancellationToken);
        }

        return true;
    }

    public async Task<Result<UserResponse>> MeAsync(ICurrentUser current, CancellationToken cancellationToken)
    {
        if (current.Caller.UserId is not { } userId)
        {
            return IdentityErrors.NotAuthenticated;
        }

        var user = await db.Set<User>().AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);
        return user is null ? IdentityErrors.NotAuthenticated : ToResponse(user);
    }

    private async Task RevokeFamilyAsync(Guid familyId, DateTimeOffset now, CancellationToken cancellationToken) =>
        await db.Set<RefreshToken>()
            .Where(t => t.FamilyId == familyId && t.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(t => t.RevokedAt, now), cancellationToken);

    private async Task<AuthResponse> IssueAsync(User user, Guid familyId, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var now = timeProvider.GetUtcNow();
        var (refresh, value) = RefreshToken.Issue(user.Id, familyId, TimeSpan.FromDays(settings.RefreshTokenDays), timeProvider);
        db.Add(refresh);
        await db.SaveChangesAsync(cancellationToken);

        var expires = now.AddMinutes(settings.AccessTokenMinutes);
        var access = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = settings.Issuer,
            Audience = settings.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expires.UtcDateTime,
            Subject = new ClaimsIdentity([new Claim(Caller.SubjectClaim, user.Id.ToString()), new Claim("email", user.Email)]),
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(settings.KeyBytes), SecurityAlgorithms.HmacSha256),
        });

        return new AuthResponse(access, expires, value, refresh.ExpiresAt, ToResponse(user));
    }

    private static UserResponse ToResponse(User user) => new(user.Id, user.Email, user.CreatedAt);
}
