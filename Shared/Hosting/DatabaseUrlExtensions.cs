using Npgsql;

namespace RelayFox.Api.Shared.Hosting;

public static class DatabaseUrlExtensions
{
    public const string VariableName = "DATABASE_URL";

    /// <summary>
    /// Hosts such as Render and Heroku hand out the database as a <c>postgres://user:pass@host:port/db</c>
    /// URL, which Npgsql does not parse. When <c>DATABASE_URL</c> is set and
    /// <c>ConnectionStrings:Postgres</c> is not, this converts the URL into that connection string.
    /// </summary>
    public static void AddDatabaseUrl(this ConfigurationManager configuration)
    {
        var url = configuration[VariableName];
        if (string.IsNullOrWhiteSpace(url) || !string.IsNullOrWhiteSpace(configuration.GetConnectionString("Postgres")))
        {
            return;
        }

        configuration["ConnectionStrings:Postgres"] = ToConnectionString(url);
    }

    public static string ToConnectionString(string databaseUrl)
    {
        var uri = new Uri(databaseUrl);
        if (uri.Scheme is not ("postgres" or "postgresql"))
        {
            throw new FormatException($"{VariableName} must use the postgres:// or postgresql:// scheme.");
        }

        var credentials = uri.UserInfo.Split(':', 2);
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.IsDefaultPort || uri.Port <= 0 ? 5432 : uri.Port,
            Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')),
            Username = Uri.UnescapeDataString(credentials[0]),
            Password = credentials.Length > 1 ? Uri.UnescapeDataString(credentials[1]) : null,
            SslMode = SslMode.Prefer,
        };

        return builder.ConnectionString;
    }
}
