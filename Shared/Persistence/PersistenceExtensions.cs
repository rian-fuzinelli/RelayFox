using Microsoft.EntityFrameworkCore;

namespace RelayFox.Api.Shared.Persistence;

public static class PersistenceExtensions
{
    public const string ConnectionStringName = "Postgres";

    public static IServiceCollection AddPersistence(this IServiceCollection services) =>
        services.AddDbContext<RelayFoxDbContext>((provider, options) =>
            options.UseNpgsql(provider.GetRequiredService<IConfiguration>().GetConnectionString(ConnectionStringName)));

    public static async Task ApplyMigrationsAsync(this WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<RelayFoxDbContext>().Database.MigrateAsync();
    }
}
