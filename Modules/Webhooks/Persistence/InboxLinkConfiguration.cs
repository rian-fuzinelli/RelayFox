using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RelayFox.Api.Modules.Webhooks.Domain;

namespace RelayFox.Api.Modules.Webhooks.Persistence;

internal sealed class InboxLinkConfiguration : IEntityTypeConfiguration<InboxLink>
{
    public void Configure(EntityTypeBuilder<InboxLink> builder)
    {
        builder.ToTable("inbox_links", WebhooksSchema.Name);
        builder.HasKey(link => link.InboxId);
        builder.Property(link => link.InboxId).ValueGeneratedNever();
        builder.HasOne<Inbox>().WithOne().HasForeignKey<InboxLink>(link => link.InboxId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(link => link.WorkspaceId);
    }
}
