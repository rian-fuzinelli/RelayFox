using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RelayFox.Api.Modules.Workspaces.Domain;

namespace RelayFox.Api.Modules.Workspaces.Persistence;

internal sealed class WorkspaceMemberConfiguration : IEntityTypeConfiguration<WorkspaceMember>
{
    public void Configure(EntityTypeBuilder<WorkspaceMember> builder)
    {
        builder.ToTable("workspace_members", "workspaces");
        builder.HasKey(member => new { member.WorkspaceId, member.UserId });
        builder.HasOne<Workspace>().WithMany().HasForeignKey(member => member.WorkspaceId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(member => member.UserId);
        builder.Property(member => member.Role).HasConversion<string>().HasMaxLength(16);
    }
}

internal sealed class ApiKeyConfiguration : IEntityTypeConfiguration<ApiKey>
{
    public void Configure(EntityTypeBuilder<ApiKey> builder)
    {
        builder.ToTable("api_keys", "workspaces");
        builder.HasKey(key => key.Id);
        builder.Property(key => key.Id).ValueGeneratedNever();
        builder.HasOne<Workspace>().WithMany().HasForeignKey(key => key.WorkspaceId).OnDelete(DeleteBehavior.Cascade);
        builder.Property(key => key.Name).HasMaxLength(ApiKey.MaxNameLength).IsRequired();
        builder.Property(key => key.Prefix).HasMaxLength(ApiKey.VisiblePrefixLength).IsRequired();
        builder.Property(key => key.Hash).HasMaxLength(64).IsRequired();
        builder.HasIndex(key => key.Hash).IsUnique();
        builder.HasIndex(key => key.WorkspaceId);
    }
}
