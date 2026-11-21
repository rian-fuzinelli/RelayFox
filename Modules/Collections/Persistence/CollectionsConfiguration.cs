using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RelayFox.Api.Modules.Collections.Domain;

namespace RelayFox.Api.Modules.Collections.Persistence;

internal static class CollectionsSchema
{
    public const string Name = "collections";
}

internal sealed class CollectionConfiguration : IEntityTypeConfiguration<Collection>
{
    public void Configure(EntityTypeBuilder<Collection> builder)
    {
        builder.ToTable("collections", CollectionsSchema.Name);
        builder.HasKey(collection => collection.Id);
        builder.Property(collection => collection.Id).ValueGeneratedNever();
        builder.Property(collection => collection.Name).HasMaxLength(Collection.MaxNameLength).IsRequired();
        builder.Property(collection => collection.NormalizedName).HasMaxLength(Collection.MaxNameLength).IsRequired();
        builder.HasIndex(collection => new { collection.WorkspaceId, collection.NormalizedName }).IsUnique();
    }
}

internal sealed class FolderConfiguration : IEntityTypeConfiguration<Folder>
{
    public void Configure(EntityTypeBuilder<Folder> builder)
    {
        builder.ToTable("folders", CollectionsSchema.Name);
        builder.HasKey(folder => folder.Id);
        builder.Property(folder => folder.Id).ValueGeneratedNever();
        builder.Property(folder => folder.Name).HasMaxLength(Collection.MaxNameLength).IsRequired();
        builder.Property(folder => folder.NormalizedName).HasMaxLength(Collection.MaxNameLength).IsRequired();

        builder.HasOne<Collection>().WithMany().HasForeignKey(folder => folder.CollectionId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Folder>().WithMany().HasForeignKey(folder => folder.ParentFolderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(folder => new { folder.CollectionId, folder.ParentFolderId, folder.NormalizedName })
            .IsUnique()
            .AreNullsDistinct(false);
    }
}

internal sealed class CollectionItemConfiguration : IEntityTypeConfiguration<CollectionItem>
{
    public void Configure(EntityTypeBuilder<CollectionItem> builder)
    {
        builder.ToTable("collection_items", CollectionsSchema.Name);
        builder.HasKey(item => item.SavedRequestId);
        builder.Property(item => item.SavedRequestId).ValueGeneratedNever();

        builder.HasOne<Collection>().WithMany().HasForeignKey(item => item.CollectionId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Folder>().WithMany().HasForeignKey(item => item.FolderId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(item => new { item.CollectionId, item.FolderId });
        builder.HasIndex(item => item.WorkspaceId);
    }
}
