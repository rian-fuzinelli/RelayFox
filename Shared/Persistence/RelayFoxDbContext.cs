using Microsoft.EntityFrameworkCore;

namespace RelayFox.Api.Shared.Persistence;

public sealed class RelayFoxDbContext(DbContextOptions<RelayFoxDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(RelayFoxDbContext).Assembly);
}
