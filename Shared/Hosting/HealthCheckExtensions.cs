using Microsoft.Extensions.Diagnostics.HealthChecks;
using RelayFox.Api.Shared.Persistence;
using StackExchange.Redis;

namespace RelayFox.Api.Shared.Hosting;

public static class HealthCheckExtensions
{
    public const string LivePath = "/health/live";
    public const string ReadyPath = "/health/ready";
    private const string ReadyTag = "ready";

    public static IServiceCollection AddRelayFoxHealthChecks(this IServiceCollection services)
    {
        services.AddSingleton<RedisConnectionProbe>();
        services.AddHealthChecks()
            .AddCheck<PostgresHealthCheck>("postgres", tags: [ReadyTag])
            .AddCheck<RedisHealthCheck>("redis", tags: [ReadyTag]);
        return services;
    }

    public static IEndpointRouteBuilder MapRelayFoxHealthChecks(this IEndpointRouteBuilder endpoints)
    {
        // Liveness runs no checks: it only proves the process is serving requests.
        endpoints.MapHealthChecks(LivePath, new() { Predicate = _ => false }).ExcludeFromDescription();
        endpoints.MapHealthChecks(ReadyPath, new() { Predicate = c => c.Tags.Contains(ReadyTag) }).ExcludeFromDescription();
        return endpoints;
    }
}

internal sealed class PostgresHealthCheck(RelayFoxDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
        await db.Database.CanConnectAsync(cancellationToken)
            ? HealthCheckResult.Healthy()
            : new HealthCheckResult(context.Registration.FailureStatus, "PostgreSQL is unreachable.");
}

internal sealed class RedisHealthCheck(RedisConnectionProbe probe) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        if (!probe.IsConfigured)
        {
            return HealthCheckResult.Healthy("Redis is not configured; SignalR runs without a backplane.");
        }

        try
        {
            var connection = await probe.GetConnectionAsync();
            await connection.GetDatabase().PingAsync();
            return HealthCheckResult.Healthy();
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            return new HealthCheckResult(context.Registration.FailureStatus, "Redis is unreachable.");
        }
    }
}

/// <summary>Holds one lazily created multiplexer so health probes do not open a connection per request.</summary>
internal sealed class RedisConnectionProbe(IConfiguration configuration) : IAsyncDisposable
{
    private readonly string? _connectionString = configuration.GetConnectionString("Redis");
    private readonly SemaphoreSlim _gate = new(1, 1);
    private ConnectionMultiplexer? _connection;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_connectionString);

    public async Task<IConnectionMultiplexer> GetConnectionAsync()
    {
        if (_connection is not null)
        {
            return _connection;
        }

        await _gate.WaitAsync();
        try
        {
            if (_connection is null)
            {
                var options = ConfigurationOptions.Parse(_connectionString!);
                options.AbortOnConnectFail = false;
                _connection = await ConnectionMultiplexer.ConnectAsync(options);
            }

            return _connection;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }

        _gate.Dispose();
    }
}
