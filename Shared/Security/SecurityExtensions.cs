using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace RelayFox.Api.Shared.Security;

public sealed class CorsSettings
{
    public const string SectionName = "Cors";
    public const string PolicyName = "RelayFox";

    public string[] AllowedOrigins { get; init; } = [];
}

public sealed class RateLimitPolicySettings
{
    public int PermitLimit { get; init; }
    public int WindowSeconds { get; init; } = 60;
}

public sealed class RateLimitingSettings
{
    public const string SectionName = "RateLimiting";

    public RateLimitPolicySettings Public { get; init; } = new() { PermitLimit = 120 };
    public RateLimitPolicySettings Api { get; init; } = new() { PermitLimit = 600 };
}

public static class SecurityExtensions
{
    private static readonly PathString[] PublicPrefixes = ["/in", "/mock"];
    private static readonly PathString ApiPrefix = "/api";

    public static IServiceCollection AddSecurityHardening(this IServiceCollection services, IConfiguration configuration)
    {
        var cors = configuration.GetSection(CorsSettings.SectionName).Get<CorsSettings>() ?? new CorsSettings();
        services.AddCors(options => options.AddPolicy(CorsSettings.PolicyName, policy =>
        {
            if (cors.AllowedOrigins.Length > 0)
            {
                policy.WithOrigins(cors.AllowedOrigins).AllowAnyHeader().AllowAnyMethod().AllowCredentials();
            }
        }));

        var limits = configuration.GetSection(RateLimitingSettings.SectionName).Get<RateLimitingSettings>() ?? new RateLimitingSettings();
        services.AddRateLimiter(options =>
        {
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
            {
                var (name, settings) = SelectPolicy(context.Request.Path, limits);
                if (settings is null)
                {
                    return RateLimitPartition.GetNoLimiter(string.Empty);
                }

                // RemoteIpAddress already reflects X-Forwarded-For (UseForwardedHeaders runs first).
                var ip = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                return RateLimitPartition.GetFixedWindowLimiter($"{name}:{ip}", _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = settings.PermitLimit,
                    Window = TimeSpan.FromSeconds(settings.WindowSeconds),
                    QueueLimit = 0,
                });
            });
            options.OnRejected = WriteRejectionAsync;
        });

        return services;
    }

    public static WebApplication UseSecurityHardening(this WebApplication app)
    {
        app.UseCors(CorsSettings.PolicyName);
        app.UseRateLimiter();
        return app;
    }

    private static (string Name, RateLimitPolicySettings? Settings) SelectPolicy(PathString path, RateLimitingSettings limits)
    {
        foreach (var prefix in PublicPrefixes)
        {
            if (path.StartsWithSegments(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return ("public", limits.Public);
            }
        }

        return path.StartsWithSegments(ApiPrefix, StringComparison.OrdinalIgnoreCase)
            ? ("api", limits.Api)
            : (string.Empty, null);
    }

    private static async ValueTask WriteRejectionAsync(OnRejectedContext context, CancellationToken cancellationToken)
    {
        var http = context.HttpContext;
        http.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            http.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        }

        var problems = http.RequestServices.GetRequiredService<IProblemDetailsService>();
        await problems.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            ProblemDetails =
            {
                Status = StatusCodes.Status429TooManyRequests,
                Title = "Too many requests",
                Detail = "Rate limit exceeded. Retry later.",
            },
        });
    }
}
