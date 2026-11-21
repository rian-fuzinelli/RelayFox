using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RelayFox.Api.Modules.Webhooks.Domain;
using RelayFox.Api.Shared.Persistence;

namespace RelayFox.Api.Modules.Webhooks.Persistence;

internal sealed class CapturedEventConfiguration : IEntityTypeConfiguration<CapturedEvent>
{
    public void Configure(EntityTypeBuilder<CapturedEvent> builder)
    {
        builder.ToTable("captured_events", WebhooksSchema.Name);
        builder.HasKey(captured => captured.Id);
        builder.Property(captured => captured.Id).ValueGeneratedNever();

        builder.HasOne<Inbox>()
            .WithMany()
            .HasForeignKey(captured => captured.InboxId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(captured => new { captured.InboxId, captured.ReceivedAt, captured.Id })
            .IsDescending(false, true, true);

        builder.Property(captured => captured.Method).HasMaxLength(16).IsRequired();
        builder.Property(captured => captured.Path).HasMaxLength(2048).IsRequired();
        builder.Property(captured => captured.QueryString).HasMaxLength(4096).IsRequired();
        builder.Property(captured => captured.SourceIp).HasMaxLength(45);
        builder.Property(captured => captured.ContentType).HasMaxLength(256);
        builder.Property(captured => captured.Body).HasColumnType("bytea").IsRequired();

        builder.Property(captured => captured.Headers).HasJsonConversion();
        builder.Property(captured => captured.Query).HasJsonConversion();
        builder.Property(captured => captured.Metadata).HasJsonConversion();
    }
}
