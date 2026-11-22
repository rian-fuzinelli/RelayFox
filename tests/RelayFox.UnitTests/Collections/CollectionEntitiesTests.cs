using Microsoft.Extensions.Time.Testing;
using RelayFox.Api.Modules.Collections.Domain;

namespace RelayFox.UnitTests.Collections;

public sealed class CollectionEntitiesTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 21, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Collection_is_created_with_trimmed_and_normalized_name()
    {
        var collection = Collection.Create(Guid.CreateVersion7(), "  Pagamentos ", _time);

        Assert.Equal("Pagamentos", collection.Name);
        Assert.Equal("PAGAMENTOS", collection.NormalizedName);
        Assert.Equal(_time.GetUtcNow(), collection.CreatedAt);
    }

    [Fact]
    public void Rename_updates_name_and_timestamp()
    {
        var collection = Collection.Create(Guid.CreateVersion7(), "old", _time);
        _time.Advance(TimeSpan.FromMinutes(1));

        collection.Rename("New", _time);

        Assert.Equal("NEW", collection.NormalizedName);
        Assert.Equal(_time.GetUtcNow(), collection.UpdatedAt);
    }

    [Fact]
    public void Item_reports_its_folder_as_tree_parent()
    {
        var folderId = Guid.CreateVersion7();
        var item = CollectionItem.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());

        item.Reposition(folderId, 3);

        Assert.Equal(folderId, ((ITreeNode)item).ParentFolderId);
        Assert.Equal(3, item.Position);
    }
}
