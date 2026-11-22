using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RelayFox.Api.Modules.Webhooks.Domain;

namespace RelayFox.Api.Modules.Webhooks.Persistence;

internal sealed class InboxConfiguration : IEntityTypeConfiguration<Inbox>
{
    public void Configure(EntityTypeBuilder<Inbox> builder)
    {
        builder.ToTable("inboxes", WebhooksSchema.Name);
        builder.HasKey(inbox => inbox.Id);
        builder.Property(inbox => inbox.Id).ValueGeneratedNever();

        builder.Property(inbox => inbox.Token)
            .HasConversion(token => token.Value, value => InboxToken.FromTrusted(value))
            .HasMaxLength(64)
            .IsRequired();
        builder.HasIndex(inbox => inbox.Token).IsUnique();

        builder.Property(inbox => inbox.CreatedAt).IsRequired();
        builder.Property(inbox => inbox.ExpiresAt).IsRequired();
        builder.HasIndex(inbox => inbox.ExpiresAt);
    }
}
