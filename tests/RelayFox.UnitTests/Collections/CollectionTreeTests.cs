using Microsoft.Extensions.Time.Testing;
using RelayFox.Api.Modules.Collections.Domain;

namespace RelayFox.UnitTests.Collections;

public sealed class CollectionTreeTests
{
    private static readonly FakeTimeProvider Time = new();
    private static readonly Guid WorkspaceId = Guid.CreateVersion7();

    private readonly CollectionTree _tree = new(Guid.CreateVersion7(), WorkspaceId, [], []);

    private Folder AddFolder(string name, Folder? parent = null, int? position = null) =>
        _tree.AddFolder(name, parent?.Id, position, Time).Value;

    private IEnumerable<string> Names(Folder? parent = null) =>
        _tree.Children(parent?.Id).Select(node => node switch
        {
            Folder folder => folder.Name,
            CollectionItem item => item.SavedRequestId.ToString(),
            _ => "?",
        });

    [Fact]
    public void Folders_append_at_end_by_default()
    {
        AddFolder("a");
        AddFolder("b");
        AddFolder("c");

        Assert.Equal(["a", "b", "c"], Names());
        Assert.Equal([0, 1, 2], _tree.Children(null).Select(n => n.Position));
    }

    [Theory]
    [InlineData(0, new[] { "x", "a", "b" })]
    [InlineData(1, new[] { "a", "x", "b" })]
    [InlineData(2, new[] { "a", "b", "x" })]
    [InlineData(99, new[] { "a", "b", "x" })]
    [InlineData(-5, new[] { "a", "b", "x" })]
    public void Position_is_respected_or_normalized_to_end(int position, string[] expected)
    {
        AddFolder("a");
        AddFolder("b");

        AddFolder("x", position: position);

        Assert.Equal(expected, Names());
    }

    [Fact]
    public void Folders_and_requests_share_one_sibling_sequence()
    {
        var request = Guid.CreateVersion7();
        AddFolder("a");
        _tree.PlaceRequest(request, folderId: null, position: 0);
        AddFolder("b", position: 1);

        Assert.Equal([request.ToString(), "b", "a"], Names());
        Assert.Equal([0, 1, 2], _tree.Children(null).Select(n => n.Position));
    }

    [Fact]
    public void Sibling_folder_names_are_unique_ignoring_case()
    {
        var parent = AddFolder("parent");
        AddFolder("same", parent);

        Assert.Equal(CollectionErrors.NameConflict, _tree.AddFolder("SAME", parent.Id, null, Time).Error);
        Assert.True(_tree.AddFolder("same", parentFolderId: null, null, Time).IsSuccess);
    }

    [Fact]
    public void Depth_of_five_is_allowed_and_sixth_level_is_rejected()
    {
        Folder? parent = null;
        for (var level = 1; level <= CollectionTree.MaxDepth; level++)
        {
            parent = AddFolder($"l{level}", parent);
        }

        var tooDeep = _tree.AddFolder("l6", parent!.Id, null, Time);

        Assert.Equal("collections.max_depth_exceeded", tooDeep.Error.Code);
        Assert.Equal(CollectionTree.MaxDepth, _tree.Depth(parent.Id));
    }

    [Fact]
    public void Unknown_parent_is_rejected()
    {
        Assert.Equal(CollectionErrors.ParentNotInCollection, _tree.AddFolder("x", Guid.NewGuid(), null, Time).Error);
    }

    [Fact]
    public void Moving_a_folder_into_itself_or_a_descendant_is_a_cycle()
    {
        var a = AddFolder("a");
        var b = AddFolder("b", a);
        var c = AddFolder("c", b);

        Assert.Equal(CollectionErrors.FolderCycle, _tree.MoveFolder(a.Id, a.Id, null).Error);
        Assert.Equal(CollectionErrors.FolderCycle, _tree.MoveFolder(a.Id, c.Id, null).Error);
        Assert.Equal(b.Id, c.ParentFolderId);
        Assert.Equal(a.Id, b.ParentFolderId);
    }

    [Fact]
    public void Moving_a_subtree_checks_resulting_depth()
    {
        var deep = AddFolder("d1");
        var tip = deep;
        for (var level = 2; level <= 4; level++)
        {
            tip = AddFolder($"d{level}", tip);
        }

        var branch = AddFolder("b1");
        AddFolder("b2", branch);

        Assert.Equal("collections.max_depth_exceeded", _tree.MoveFolder(branch.Id, tip.Id, null).Error.Code);
        Assert.True(_tree.MoveFolder(branch.Id, deep.Id, null).IsSuccess);
    }

    [Fact]
    public void Moving_a_folder_recompacts_old_and_new_siblings()
    {
        var a = AddFolder("a");
        AddFolder("b");
        var target = AddFolder("target");
        AddFolder("inside", target);

        Assert.True(_tree.MoveFolder(a.Id, target.Id, 0).IsSuccess);

        Assert.Equal(["b", "target"], Names());
        Assert.Equal([0, 1], _tree.Children(null).Select(n => n.Position));
        Assert.Equal(["a", "inside"], Names(target));
    }

    [Fact]
    public void Moving_a_folder_to_root()
    {
        var parent = AddFolder("parent");
        var child = AddFolder("child", parent);

        Assert.True(_tree.MoveFolder(child.Id, null, null).IsSuccess);

        Assert.Equal(["parent", "child"], Names());
        Assert.Empty(Names(parent));
    }

    [Fact]
    public void Moving_onto_a_sibling_name_conflicts()
    {
        var target = AddFolder("target");
        AddFolder("dup", target);
        var dup = AddFolder("DUP");

        Assert.Equal(CollectionErrors.NameConflict, _tree.MoveFolder(dup.Id, target.Id, null).Error);
    }

    [Fact]
    public void Placing_existing_request_at_same_position_is_noop()
    {
        var first = Guid.CreateVersion7();
        var second = Guid.CreateVersion7();
        _tree.PlaceRequest(first, null, null);
        _tree.PlaceRequest(second, null, null);

        _tree.PlaceRequest(first, null, 0);

        Assert.Equal([first.ToString(), second.ToString()], Names());
        Assert.Equal(2, _tree.AddedItems.Count);
    }

    [Fact]
    public void Placing_existing_request_moves_it_between_folders()
    {
        var folder = AddFolder("folder");
        var request = Guid.CreateVersion7();
        _tree.PlaceRequest(request, null, null);

        _tree.PlaceRequest(request, folder.Id, null);

        Assert.Equal(["folder"], Names());
        Assert.Equal([request.ToString()], Names(folder));
    }

    [Fact]
    public void Placing_into_unknown_folder_is_rejected()
    {
        Assert.Equal(CollectionErrors.FolderNotFound, _tree.PlaceRequest(Guid.NewGuid(), Guid.NewGuid(), null).Error);
    }

    [Fact]
    public void Removing_request_recompacts()
    {
        var a = Guid.CreateVersion7();
        var b = Guid.CreateVersion7();
        var c = Guid.CreateVersion7();
        foreach (var id in new[] { a, b, c })
        {
            _tree.PlaceRequest(id, null, null);
        }

        Assert.True(_tree.RemoveRequest(b));

        Assert.Equal([a.ToString(), c.ToString()], Names());
        Assert.Equal([0, 1], _tree.Children(null).Select(n => n.Position));
        Assert.False(_tree.RemoveRequest(b));
    }

    [Fact]
    public void Removing_folder_subtree_returns_all_descendants_and_contained_requests()
    {
        var keep = AddFolder("keep");
        var gone = AddFolder("gone");
        var nested = AddFolder("nested", gone);
        var r1 = Guid.CreateVersion7();
        var r2 = Guid.CreateVersion7();
        _tree.PlaceRequest(r1, gone.Id, null);
        _tree.PlaceRequest(r2, nested.Id, null);

        var removed = _tree.RemoveFolder(gone.Id).Value;

        Assert.Equal(new HashSet<Guid> { gone.Id, nested.Id }, removed.Folders.Select(f => f.Id).ToHashSet());
        Assert.Equal(new HashSet<Guid> { r1, r2 }, removed.Items.Select(i => i.SavedRequestId).ToHashSet());
        Assert.Equal(["keep"], Names());
        Assert.Equal(0, keep.Position);
    }

    [Fact]
    public void Folder_limit_is_enforced()
    {
        for (var i = 0; i < CollectionTree.MaxFolders; i++)
        {
            Assert.True(_tree.AddFolder($"f{i}", null, null, Time).IsSuccess);
        }

        Assert.Equal("collections.limit_exceeded", _tree.AddFolder("one-too-many", null, null, Time).Error.Code);
    }

    [Fact]
    public void Rename_folder_checks_sibling_names()
    {
        var a = AddFolder("a");
        AddFolder("b");

        Assert.Equal(CollectionErrors.NameConflict, _tree.RenameFolder(a.Id, "B").Error);
        Assert.True(_tree.RenameFolder(a.Id, "A").IsSuccess);
        Assert.Equal("A", a.Name);
    }

    [Fact]
    public void Released_request_is_adopted_by_another_tree_as_the_same_entity()
    {
        var request = Guid.CreateVersion7();
        var other = Guid.CreateVersion7();
        _tree.PlaceRequest(other, null, null);
        _tree.PlaceRequest(request, null, null);
        var target = new CollectionTree(Guid.CreateVersion7(), WorkspaceId, [], []);
        var folder = target.AddFolder("f", null, null, Time).Value;

        var released = _tree.ReleaseRequest(request)!;
        var adopted = target.AdoptRequest(released, folder.Id, null);

        Assert.True(adopted.IsSuccess);
        Assert.Equal(target.CollectionId, released.CollectionId);
        Assert.Equal(folder.Id, released.FolderId);
        Assert.Same(released, Assert.Single(target.Items));
        Assert.Empty(_tree.RemovedItems);
        Assert.Empty(target.AddedItems);
        Assert.Equal([other.ToString()], Names());
        Assert.Equal(0, _tree.Items.Single().Position);
    }
}
