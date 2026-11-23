using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RelayFox.Api.Modules.Timeline.Domain;
using RelayFox.Api.Shared.Persistence;

namespace RelayFox.Api.Modules.Timeline.Persistence;

internal static class TimelineSchema
{
    public const string Name = "timeline";
}

internal sealed class TimelineEntryConfiguration : IEntityTypeConfiguration<TimelineEntry>
{
    public void Configure(EntityTypeBuilder<TimelineEntry> builder)
    {
        builder.ToTable("entries", TimelineSchema.Name);
        builder.HasKey(entry => entry.Id);
        builder.Property(entry => entry.Id).ValueGeneratedNever();
        builder.Ignore(entry => entry.Source);
        builder.Property(entry => entry.Kind).HasConversion<string>().HasMaxLength(16);
        builder.HasIndex(entry => new { entry.Kind, entry.SourceId }).IsUnique();
        builder.HasIndex(entry => new { entry.WorkspaceId, entry.OccurredAt, entry.Id }).IsDescending(false, true, true);
        builder.HasIndex(entry => new { entry.WorkspaceId, entry.Kind, entry.OccurredAt, entry.Id }).IsDescending(false, false, true, true);
        builder.HasIndex(entry => entry.OccurredAt);
        builder.Property(entry => entry.InboxToken).HasMaxLength(64);
        builder.Property(entry => entry.Summary).HasJsonConversion();
        builder.HasMany(entry => entry.Links).WithOne().HasForeignKey(link => link.EntryId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class EntryLinkConfiguration : IEntityTypeConfiguration<EntryLink>
{
    public void Configure(EntityTypeBuilder<EntryLink> builder)
    {
        builder.ToTable("entry_links", TimelineSchema.Name);
        builder.HasKey(link => new { link.EntryId, link.TargetKind, link.TargetId });
        builder.Property(link => link.TargetKind).HasConversion<string>().HasMaxLength(16);
        builder.HasIndex(link => new { link.TargetKind, link.TargetId });
    }
}
