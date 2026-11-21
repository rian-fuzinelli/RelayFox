using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RelayFox.Api.Modules.Environments.Domain;
using RelayFox.Api.Shared.Persistence;

namespace RelayFox.Api.Modules.Environments.Persistence;

internal sealed class VariableSetConfiguration : IEntityTypeConfiguration<VariableSet>
{
    private const string GlobalKind = "global";
    private const string EnvironmentKind = "environment";

    public void Configure(EntityTypeBuilder<VariableSet> builder)
    {
        builder.ToTable("variable_sets", "environments");
        builder.HasKey(set => set.Id);
        builder.Property(set => set.Id).ValueGeneratedNever();

        builder.Property(set => set.Kind)
            .HasConversion(kind => kind == VariableSetKind.Global ? GlobalKind : EnvironmentKind,
                value => value == GlobalKind ? VariableSetKind.Global : VariableSetKind.Environment)
            .HasMaxLength(16);
        builder.Property(set => set.Name).HasMaxLength(VariableSet.MaxNameLength);
        builder.Property(set => set.NormalizedName).HasMaxLength(VariableSet.MaxNameLength);
        builder.Property(set => set.Variables).HasJsonConversion().IsRequired();

        builder.HasIndex(set => set.WorkspaceId)
            .IsUnique()
            .HasFilter($"\"Kind\" = '{GlobalKind}'")
            .HasDatabaseName("ux_variable_sets_global");
        builder.HasIndex(set => new { set.WorkspaceId, set.NormalizedName })
            .IsUnique()
            .HasFilter($"\"Kind\" = '{EnvironmentKind}'")
            .HasDatabaseName("ux_variable_sets_env_name");
    }
}
