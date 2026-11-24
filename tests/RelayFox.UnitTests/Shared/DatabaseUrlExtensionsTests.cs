using Microsoft.Extensions.Configuration;
using Npgsql;
using RelayFox.Api.Shared.Hosting;

namespace RelayFox.UnitTests.Shared;

public sealed class DatabaseUrlExtensionsTests
{
    [Fact]
    public void Converts_a_postgres_url_into_an_npgsql_connection_string()
    {
        var result = new NpgsqlConnectionStringBuilder(
            DatabaseUrlExtensions.ToConnectionString("postgresql://relay%40fox:p%3Ass@db.internal:6543/relayfox"));

        Assert.Equal("db.internal", result.Host);
        Assert.Equal(6543, result.Port);
        Assert.Equal("relayfox", result.Database);
        Assert.Equal("relay@fox", result.Username);
        Assert.Equal("p:ss", result.Password);
    }

    [Fact]
    public void Defaults_the_port_to_5432()
    {
        var result = new NpgsqlConnectionStringBuilder(DatabaseUrlExtensions.ToConnectionString("postgres://u:p@host/db"));

        Assert.Equal(5432, result.Port);
    }

    [Fact]
    public void Rejects_other_schemes()
    {
        Assert.Throws<FormatException>(() => DatabaseUrlExtensions.ToConnectionString("mysql://u:p@host/db"));
    }

    [Fact]
    public void Keeps_an_explicit_connection_string()
    {
        var configuration = new ConfigurationManager();
        configuration["ConnectionStrings:Postgres"] = "Host=explicit";
        configuration[DatabaseUrlExtensions.VariableName] = "postgres://u:p@host/db";

        configuration.AddDatabaseUrl();

        Assert.Equal("Host=explicit", configuration.GetConnectionString("Postgres"));
    }

    [Fact]
    public void Fills_the_connection_string_from_database_url()
    {
        var configuration = new ConfigurationManager();
        configuration[DatabaseUrlExtensions.VariableName] = "postgres://u:p@host/db";

        configuration.AddDatabaseUrl();

        Assert.Contains("Host=host", configuration.GetConnectionString("Postgres"));
    }
}
