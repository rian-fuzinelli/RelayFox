using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Collections.Domain;

public interface ITreeNode
{
    Guid? ParentFolderId { get; }

    int Position { get; }

    void Reposition(Guid? parentFolderId, int position);
}

public sealed class Collection
{
    public const int MaxNameLength = 100;
    public const int MaxPerWorkspace = 200;

    private Collection()
    {
        Name = string.Empty;
        NormalizedName = string.Empty;
    }

    public Guid Id { get; private set; }

    public Guid WorkspaceId { get; private set; }

    public string Name { get; private set; }

    public string NormalizedName { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static string Normalize(string name) => name.Trim().ToUpperInvariant();

    public static Collection Create(Guid workspaceId, string name, TimeProvider timeProvider)
    {
        var now = timeProvider.GetUtcNow();
        return new Collection
        {
            Id = Guid.CreateVersion7(now),
            WorkspaceId = workspaceId,
            Name = name.Trim(),
            NormalizedName = Normalize(name),
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    public void Rename(string name, TimeProvider timeProvider)
    {
        Name = name.Trim();
        NormalizedName = Normalize(name);
        Touch(timeProvider);
    }

    public void Touch(TimeProvider timeProvider) => UpdatedAt = timeProvider.GetUtcNow();
}

public sealed class Folder : ITreeNode
{
    private Folder()
    {
        Name = string.Empty;
        NormalizedName = string.Empty;
    }

    public Guid Id { get; private set; }

    public Guid CollectionId { get; private set; }

    public Guid? ParentFolderId { get; private set; }

    public string Name { get; private set; }

    public string NormalizedName { get; private set; }

    public int Position { get; private set; }

    public static Folder Create(Guid collectionId, string name, TimeProvider timeProvider) => new()
    {
        Id = Guid.CreateVersion7(timeProvider.GetUtcNow()),
        CollectionId = collectionId,
        Name = name.Trim(),
        NormalizedName = Collection.Normalize(name),
    };

    public void Rename(string name)
    {
        Name = name.Trim();
        NormalizedName = Collection.Normalize(name);
    }

    public void Reposition(Guid? parentFolderId, int position)
    {
        ParentFolderId = parentFolderId;
        Position = position;
    }
}

public sealed class CollectionItem : ITreeNode
{
    private CollectionItem()
    {
    }

    public Guid SavedRequestId { get; private set; }

    public Guid CollectionId { get; private set; }

    public Guid WorkspaceId { get; private set; }

    public Guid? FolderId { get; private set; }

    public int Position { get; private set; }

    Guid? ITreeNode.ParentFolderId => FolderId;

    public static CollectionItem Create(Guid savedRequestId, Guid collectionId, Guid workspaceId) => new()
    {
        SavedRequestId = savedRequestId,
        CollectionId = collectionId,
        WorkspaceId = workspaceId,
    };

    public void Reposition(Guid? parentFolderId, int position)
    {
        FolderId = parentFolderId;
        Position = position;
    }

    public void MoveToCollection(Guid collectionId) => CollectionId = collectionId;
}

public static class CollectionErrors
{
    public static readonly Error NotFound =
        Error.NotFound("collections.not_found", "The collection does not exist in this workspace.");

    public static readonly Error FolderNotFound =
        Error.NotFound("collections.folder_not_found", "The folder does not exist in this collection.");

    public static readonly Error NameConflict =
        Error.Conflict("collections.name_conflict", "An item with this name already exists here.");

    public static readonly Error FolderCycle =
        Error.Conflict("collections.folder_cycle", "A folder cannot be moved into itself or one of its descendants.");

    public static readonly Error CrossCollectionMove =
        Error.Validation("collections.cross_collection_move", "Folders cannot be moved to another collection.");

    public static readonly Error ParentNotInCollection =
        Error.Validation("collections.parent_not_in_collection", "The parent folder does not belong to this collection.");

    public static Error MaxDepthExceeded(int maxDepth) =>
        Error.Validation("collections.max_depth_exceeded", $"Folders cannot be nested deeper than {maxDepth} levels.");

    public static Error LimitExceeded(string what, int limit) =>
        Error.Validation("collections.limit_exceeded", $"At most {limit} {what} are allowed.");
}
