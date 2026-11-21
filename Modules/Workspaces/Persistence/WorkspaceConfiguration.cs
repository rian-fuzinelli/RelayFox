using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RelayFox.Api.Modules.Workspaces.Domain;

namespace RelayFox.Api.Modules.Workspaces.Persistence;

internal sealed class WorkspaceConfiguration : IEntityTypeConfiguration<Workspace>
{
    public void Configure(EntityTypeBuilder<Workspace> builder)
    {
        builder.ToTable("workspaces", "workspaces");
        builder.HasKey(workspace => workspace.Id);
        builder.Property(workspace => workspace.Id).ValueGeneratedNever();

        builder.Property(workspace => workspace.Token)
            .HasConversion(token => token.Value, value => WorkspaceToken.FromTrusted(value))
            .HasMaxLength(64)
            .IsRequired();
        builder.HasIndex(workspace => workspace.Token).IsUnique();

        builder.Property(workspace => workspace.CreatedAt).IsRequired();
    }
}
