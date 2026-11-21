using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Collections.Domain;

public sealed record RemovedSubtree(IReadOnlyList<Folder> Folders, IReadOnlyList<CollectionItem> Items);

/// <summary>
/// In-memory view of one collection's structure. Every mutation keeps each sibling group
/// (folders and requests sharing a parent) numbered 0..n-1 without gaps.
/// </summary>
public sealed class CollectionTree(Guid collectionId, Guid workspaceId, List<Folder> folders, List<CollectionItem> items)
{
    public const int MaxDepth = 5;
    public const int MaxFolders = 1000;

    public Guid CollectionId { get; } = collectionId;

    public IReadOnlyList<Folder> Folders => folders;

    public IReadOnlyList<CollectionItem> Items => items;

    public List<Folder> AddedFolders { get; } = [];

    public List<CollectionItem> AddedItems { get; } = [];

    public List<Folder> RemovedFolders { get; } = [];

    public List<CollectionItem> RemovedItems { get; } = [];

    public IReadOnlyList<ITreeNode> Children(Guid? parentFolderId) =>
        [.. folders.Cast<ITreeNode>().Concat(items).Where(node => node.ParentFolderId == parentFolderId).OrderBy(node => node.Position)];

    public int Depth(Guid? folderId)
    {
        var depth = 0;
        for (var current = Find(folderId); current is not null; current = Find(current.ParentFolderId))
        {
            depth++;
        }

        return depth;
    }

    public Result<Folder> AddFolder(string name, Guid? parentFolderId, int? position, TimeProvider timeProvider)
    {
        if (parentFolderId is not null && Find(parentFolderId) is null)
        {
            return CollectionErrors.ParentNotInCollection;
        }

        if (folders.Count >= MaxFolders)
        {
            return CollectionErrors.LimitExceeded("folders per collection", MaxFolders);
        }

        if (Depth(parentFolderId) + 1 > MaxDepth)
        {
            return CollectionErrors.MaxDepthExceeded(MaxDepth);
        }

        if (SiblingNameTaken(parentFolderId, name, exceptId: null))
        {
            return CollectionErrors.NameConflict;
        }

        var folder = Folder.Create(CollectionId, name, timeProvider);
        folders.Add(folder);
        AddedFolders.Add(folder);
        Insert(folder, parentFolderId, position);
        return folder;
    }

    public Result RenameFolder(Guid folderId, string name)
    {
        var folder = Find(folderId);
        if (folder is null)
        {
            return CollectionErrors.FolderNotFound;
        }

        if (SiblingNameTaken(folder.ParentFolderId, name, folder.Id))
        {
            return CollectionErrors.NameConflict;
        }

        folder.Rename(name);
        return Result.Success();
    }

    public Result MoveFolder(Guid folderId, Guid? newParentFolderId, int? position)
    {
        var folder = Find(folderId);
        if (folder is null)
        {
            return CollectionErrors.FolderNotFound;
        }

        if (newParentFolderId is not null && Find(newParentFolderId) is null)
        {
            return CollectionErrors.ParentNotInCollection;
        }

        if (newParentFolderId == folderId || IsDescendant(newParentFolderId, folderId))
        {
            return CollectionErrors.FolderCycle;
        }

        if (Depth(newParentFolderId) + Height(folder) > MaxDepth)
        {
            return CollectionErrors.MaxDepthExceeded(MaxDepth);
        }

        if (SiblingNameTaken(newParentFolderId, folder.Name, folder.Id))
        {
            return CollectionErrors.NameConflict;
        }

        var oldParent = folder.ParentFolderId;
        Insert(folder, newParentFolderId, position);
        if (oldParent != newParentFolderId)
        {
            Recompact(oldParent);
        }

        return Result.Success();
    }

    public Result PlaceRequest(Guid savedRequestId, Guid? folderId, int? position)
    {
        if (folderId is not null && Find(folderId) is null)
        {
            return CollectionErrors.FolderNotFound;
        }

        var item = items.SingleOrDefault(candidate => candidate.SavedRequestId == savedRequestId);
        if (item is null)
        {
            item = CollectionItem.Create(savedRequestId, CollectionId, workspaceId);
            items.Add(item);
            AddedItems.Add(item);
            item.Reposition(folderId, int.MaxValue);
        }

        var oldParent = item.FolderId;
        Insert(item, folderId, position);
        if (oldParent != folderId)
        {
            Recompact(oldParent);
        }

        return Result.Success();
    }

    /// <summary>Detaches a request from this tree without deleting it, so another tree can adopt the same entity.</summary>
    public CollectionItem? ReleaseRequest(Guid savedRequestId)
    {
        var item = items.SingleOrDefault(candidate => candidate.SavedRequestId == savedRequestId);
        if (item is null)
        {
            return null;
        }

        items.Remove(item);
        Recompact(item.FolderId);
        return item;
    }

    public Result AdoptRequest(CollectionItem item, Guid? folderId, int? position)
    {
        if (folderId is not null && Find(folderId) is null)
        {
            return CollectionErrors.FolderNotFound;
        }

        item.MoveToCollection(CollectionId);
        item.Reposition(folderId, int.MaxValue);
        items.Add(item);
        Insert(item, folderId, position);
        return Result.Success();
    }

    public bool RemoveRequest(Guid savedRequestId)
    {
        var item = items.SingleOrDefault(candidate => candidate.SavedRequestId == savedRequestId);
        if (item is null)
        {
            return false;
        }

        items.Remove(item);
        Track(item);
        Recompact(item.FolderId);
        return true;
    }

    public Result<RemovedSubtree> RemoveFolder(Guid folderId)
    {
        var folder = Find(folderId);
        if (folder is null)
        {
            return CollectionErrors.FolderNotFound;
        }

        var subtreeFolders = folders.Where(candidate => candidate.Id == folderId || IsDescendant(candidate.Id, folderId)).ToList();
        var subtreeIds = subtreeFolders.Select(candidate => candidate.Id).ToHashSet();
        var subtreeItems = items.Where(item => item.FolderId is { } parent && subtreeIds.Contains(parent)).ToList();

        folders.RemoveAll(candidate => subtreeIds.Contains(candidate.Id));
        items.RemoveAll(subtreeItems.Contains);
        subtreeFolders.ForEach(Track);
        subtreeItems.ForEach(Track);
        Recompact(folder.ParentFolderId);

        return new RemovedSubtree(subtreeFolders, subtreeItems);
    }

    private void Track(CollectionItem item)
    {
        if (!AddedItems.Remove(item))
        {
            RemovedItems.Add(item);
        }
    }

    private void Track(Folder folder)
    {
        if (!AddedFolders.Remove(folder))
        {
            RemovedFolders.Add(folder);
        }
    }

    private void Insert(ITreeNode node, Guid? parentFolderId, int? position)
    {
        var siblings = Children(parentFolderId).Where(sibling => !ReferenceEquals(sibling, node)).ToList();
        var index = position is { } requested && requested >= 0 && requested <= siblings.Count ? requested : siblings.Count;
        siblings.Insert(index, node);
        for (var i = 0; i < siblings.Count; i++)
        {
            siblings[i].Reposition(parentFolderId, i);
        }
    }

    private void Recompact(Guid? parentFolderId)
    {
        var siblings = Children(parentFolderId);
        for (var i = 0; i < siblings.Count; i++)
        {
            siblings[i].Reposition(parentFolderId, i);
        }
    }

    private bool SiblingNameTaken(Guid? parentFolderId, string name, Guid? exceptId)
    {
        var normalized = Collection.Normalize(name);
        return folders.Any(folder => folder.ParentFolderId == parentFolderId && folder.NormalizedName == normalized && folder.Id != exceptId);
    }

    private bool IsDescendant(Guid? candidateId, Guid ancestorId)
    {
        for (var current = Find(candidateId); current is not null; current = Find(current.ParentFolderId))
        {
            if (current.ParentFolderId == ancestorId)
            {
                return true;
            }
        }

        return false;
    }

    private int Height(Folder folder)
    {
        var children = folders.Where(candidate => candidate.ParentFolderId == folder.Id).ToList();
        return 1 + (children.Count == 0 ? 0 : children.Max(Height));
    }

    private Folder? Find(Guid? folderId) => folderId is null ? null : folders.SingleOrDefault(folder => folder.Id == folderId);
}
