using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using RelayFox.Api.Modules.Identity.Contracts;
using RelayFox.Api.Modules.Identity.Domain;
using RelayFox.Api.Modules.Identity.Features;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Results;
using RelayFox.Api.Shared.Validation;

namespace RelayFox.Api.Modules.Identity;

public static class IdentityModule
{
    public static IServiceCollection AddIdentityModule(this IServiceCollection services)
    {
        services.AddOptions<AuthOptions>()
            .BindConfiguration(AuthOptions.SectionName)
            .PostConfigure<IHostEnvironment>((options, environment) =>
            {
                if (string.IsNullOrEmpty(options.SigningKey) && environment.IsDevelopment())
                {
                    // Ephemeral key: tokens stop working when the app restarts. Configure Auth:SigningKey to keep them.
                    options.SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(AuthOptions.MinSigningKeyBytes));
                }
            })
            .ValidateDataAnnotations()
            .Validate(options => options.KeyBytes.Length >= AuthOptions.MinSigningKeyBytes, "Auth:SigningKey must have at least 32 bytes.")
            .ValidateOnStart();

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, HttpCurrentUser>();
        services.AddScoped<IUserDirectory, UserDirectory>();
        services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddScoped<AuthHandler>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<AuthOptions>, TimeProvider>((jwt, auth, timeProvider) =>
            {
                var settings = auth.Value;
                jwt.MapInboundClaims = false;
                jwt.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = settings.Issuer,
                    ValidAudience = settings.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(settings.KeyBytes),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    NameClaimType = Caller.SubjectClaim,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    LifetimeValidator = (notBefore, expires, _, parameters) =>
                    {
                        var now = timeProvider.GetUtcNow().UtcDateTime;
                        return (notBefore is null || notBefore <= now + parameters.ClockSkew) && expires is not null && expires > now - parameters.ClockSkew;
                    },
                };
                jwt.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        var token = context.Request.Query["access_token"];
                        if (!string.IsNullOrEmpty(token) && context.HttpContext.Request.Path.StartsWithSegments("/hubs"))
                        {
                            context.Token = token;
                        }

                        return Task.CompletedTask;
                    },
                };
            });
        services.AddAuthorization();
        return services;
    }

    /// <summary>
    /// Rejects anonymous calls to workspace routes with 401 before endpoint filters (validation) run,
    /// so no route can leak behavior to callers without a credential. Membership is checked later by IWorkspaceAccess.
    /// </summary>
    public static IApplicationBuilder UseWorkspaceCredentials(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            var path = context.Request.Path;
            var isWorkspaceRoute = path.StartsWithSegments("/api/workspaces", out var rest) && rest.HasValue && rest.Value != "/";
            if (isWorkspaceRoute && Caller.From(context.User, context).IsAnonymous)
            {
                await Caller.NotAuthenticated.ToProblem().ExecuteAsync(context);
                return;
            }

            await next(context);
        });

    public static IEndpointRouteBuilder MapIdentityModule(this IEndpointRouteBuilder endpoints)
    {
        var auth = endpoints.MapGroup("/api/auth").WithTags("Auth");

        auth.MapPost("/register", async (CredentialsBody body, AuthHandler handler, CancellationToken ct) =>
                (await handler.RegisterAsync(body, ct)).Match(r => TypedResults.Created("/api/me", r)))
            .WithName("Register").WithValidation<CredentialsBody>()
            .Produces<AuthResponse>(StatusCodes.Status201Created).ProducesProblem(StatusCodes.Status409Conflict);

        auth.MapPost("/login", async (CredentialsBody body, AuthHandler handler, CancellationToken ct) =>
                (await handler.LoginAsync(body, ct)).Match(r => TypedResults.Ok(r)))
            .WithName("Login").WithValidation<CredentialsBody>()
            .Produces<AuthResponse>().ProducesProblem(StatusCodes.Status401Unauthorized);

        auth.MapPost("/refresh", async (RefreshBody body, AuthHandler handler, CancellationToken ct) =>
                (await handler.RefreshAsync(body, ct)).Match(r => TypedResults.Ok(r)))
            .WithName("RefreshToken").WithValidation<RefreshBody>()
            .Produces<AuthResponse>().ProducesProblem(StatusCodes.Status401Unauthorized);

        auth.MapPost("/logout", async (RefreshBody body, AuthHandler handler, CancellationToken ct) =>
                (await handler.LogoutAsync(body, ct)).Match(_ => TypedResults.NoContent()))
            .WithName("Logout").WithValidation<RefreshBody>()
            .Produces(StatusCodes.Status204NoContent);

        endpoints.MapGet("/api/me", async (AuthHandler handler, ICurrentUser current, CancellationToken ct) =>
                (await handler.MeAsync(current, ct)).Match(user => TypedResults.Ok(user)))
            .WithName("Me").WithTags("Auth")
            .Produces<UserResponse>().ProducesProblem(StatusCodes.Status401Unauthorized);

        return endpoints;
    }
}

internal sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public Caller Caller => Caller.From(accessor.HttpContext?.User, accessor.HttpContext);
}

internal sealed class UserDirectory(RelayFoxDbContext db) : IUserDirectory
{
    public async Task<UserRef?> FindByEmailAsync(string email, CancellationToken cancellationToken)
    {
        var normalized = User.Normalize(email);
        return await db.Set<User>().AsNoTracking()
            .Where(u => u.NormalizedEmail == normalized)
            .Select(u => new UserRef(u.Id, u.Email))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, UserRef>> GetAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await db.Set<User>().AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .Select(u => new UserRef(u.Id, u.Email))
            .ToDictionaryAsync(u => u.Id, cancellationToken);
}
