using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RelayFox.Api.Modules.Replay.Domain;
using RelayFox.Api.Shared.Persistence;

namespace RelayFox.Api.Modules.Replay.Persistence;

internal static class ReplaySchema
{
    public const string Name = "replay";
}

internal sealed class ReplayConfiguration : IEntityTypeConfiguration<ReplayRecord>
{
    public void Configure(EntityTypeBuilder<ReplayRecord> builder)
    {
        builder.ToTable("replays", ReplaySchema.Name);
        builder.HasKey(replay => replay.Id);
        builder.Property(replay => replay.Id).ValueGeneratedNever();
        builder.HasIndex(replay => new { replay.WorkspaceId, replay.CreatedAt, replay.Id }).IsDescending(false, true, true);
        builder.HasIndex(replay => replay.CreatedAt);
        builder.Property(replay => replay.SourceKind).HasConversion<string>().HasMaxLength(16);
        builder.Property(replay => replay.InboxToken).HasMaxLength(64);
        builder.Property(replay => replay.Overrides).HasJsonConversion();
        builder.Property(replay => replay.EnvironmentName).HasMaxLength(100);
        builder.Property(replay => replay.Method).HasMaxLength(16).IsRequired();
        builder.Property(replay => replay.Url).HasMaxLength(8192).IsRequired();
        builder.Property(replay => replay.Outcome).HasMaxLength(32).IsRequired();
    }
}

internal sealed class CollectionRunConfiguration : IEntityTypeConfiguration<CollectionRun>
{
    public void Configure(EntityTypeBuilder<CollectionRun> builder)
    {
        builder.ToTable("collection_runs", ReplaySchema.Name);
        builder.HasKey(run => run.Id);
        builder.Property(run => run.Id).ValueGeneratedNever();
        builder.HasIndex(run => new { run.CollectionId, run.StartedAt, run.Id }).IsDescending(false, true, true);
        builder.HasIndex(run => run.StartedAt);
        builder.Property(run => run.EnvironmentName).HasMaxLength(100);
        builder.Property(run => run.Status).HasConversion<string>().HasMaxLength(16);
        builder.HasMany(run => run.Items).WithOne().HasForeignKey(item => item.RunId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(run => run.Items).AutoInclude(false);
    }
}

internal sealed class CollectionRunItemConfiguration : IEntityTypeConfiguration<CollectionRunItem>
{
    public void Configure(EntityTypeBuilder<CollectionRunItem> builder)
    {
        builder.ToTable("collection_run_items", ReplaySchema.Name);
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).ValueGeneratedNever();
        builder.HasIndex(item => new { item.RunId, item.Order }).IsUnique();
        builder.Property(item => item.Name).HasMaxLength(200).IsRequired();
        builder.Property(item => item.Method).HasMaxLength(16);
        builder.Property(item => item.Url).HasMaxLength(8192);
        builder.Property(item => item.Result).HasConversion<string>().HasMaxLength(16);
        builder.Property(item => item.Error).HasMaxLength(CollectionRunItem.MaxErrorLength);
    }
}
