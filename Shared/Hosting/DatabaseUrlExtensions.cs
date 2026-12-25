using Microsoft.AspNetCore.WebUtilities;
using Npgsql;

namespace RelayFox.Api.Shared.Hosting;

public static class DatabaseUrlExtensions
{
    public const string VariableName = "DATABASE_URL";
    public const string RedisVariableName = "REDIS_URL";

    /// <summary>
    /// Hosts such as Render and Heroku hand out the database as a <c>postgres://user:pass@host:port/db</c>
    /// URL, which Npgsql does not parse. When <c>DATABASE_URL</c> is set and
    /// <c>ConnectionStrings:Postgres</c> is not, this converts the URL into that connection string.
    /// <c>REDIS_URL</c> fills <c>ConnectionStrings:Redis</c> the same way.
    /// </summary>
    public static void AddDatabaseUrl(this ConfigurationManager configuration)
    {
        var url = configuration[VariableName];
        if (!string.IsNullOrWhiteSpace(url) && string.IsNullOrWhiteSpace(configuration.GetConnectionString("Postgres")))
        {
            configuration["ConnectionStrings:Postgres"] = ToConnectionString(url);
        }

        var redisUrl = configuration[RedisVariableName];
        if (!string.IsNullOrWhiteSpace(redisUrl) && string.IsNullOrWhiteSpace(configuration.GetConnectionString("Redis")))
        {
            configuration["ConnectionStrings:Redis"] = ToRedisConfiguration(redisUrl);
        }
    }

    /// <summary>Converts <c>redis://[user:pass@]host:port</c> (or <c>rediss://</c> for TLS) into StackExchange.Redis syntax.</summary>
    public static string ToRedisConfiguration(string redisUrl)
    {
        var uri = new Uri(redisUrl);
        if (uri.Scheme is not ("redis" or "rediss"))
        {
            throw new FormatException($"{RedisVariableName} must use the redis:// or rediss:// scheme.");
        }

        var parts = new List<string> { $"{uri.Host}:{(uri.Port > 0 ? uri.Port : 6379)}" };
        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            var credentials = uri.UserInfo.Split(':', 2);
            if (credentials.Length == 2)
            {
                if (credentials[0].Length > 0) parts.Add($"user={Uri.UnescapeDataString(credentials[0])}");
                parts.Add($"password={Uri.UnescapeDataString(credentials[1])}");
            }
            else
            {
                parts.Add($"password={Uri.UnescapeDataString(credentials[0])}");
            }
        }

        if (uri.Scheme == "rediss") parts.Add("ssl=true");
        return string.Join(',', parts);
    }

    public static string ToConnectionString(string databaseUrl)
    {
        var uri = new Uri(databaseUrl);
        if (uri.Scheme is not ("postgres" or "postgresql"))
        {
            throw new FormatException($"{VariableName} must use the postgres:// or postgresql:// scheme.");
        }

        var query = QueryHelpers.ParseQuery(uri.Query);
        var credentials = uri.UserInfo.Split(':', 2);
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.IsDefaultPort || uri.Port <= 0 ? 5432 : uri.Port,
            Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')),
            Username = Uri.UnescapeDataString(credentials[0]),
            Password = credentials.Length > 1 ? Uri.UnescapeDataString(credentials[1]) : null,
            SslMode = ParseOption(query.GetValueOrDefault("sslmode"), SslMode.Prefer),
            ChannelBinding = ParseOption(query.GetValueOrDefault("channel_binding"), ChannelBinding.Prefer),
        };

        return builder.ConnectionString;
    }

    private static TOption ParseOption<TOption>(string? value, TOption fallback) where TOption : struct, Enum
    {
        if (string.IsNullOrEmpty(value)) return fallback;

        // libpq writes "verify-full" where Npgsql has VerifyFull.
        return Enum.TryParse<TOption>(value.Replace("-", ""), ignoreCase: true, out var option)
            ? option
            : throw new FormatException($"{VariableName} has an unsupported {typeof(TOption).Name} value.");
    }
}
