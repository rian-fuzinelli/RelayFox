namespace RelayFox.Api.Modules.Collections.Contracts;

public sealed record Placement(Guid CollectionId, string CollectionName, Guid? FolderId);

public interface ICollectionPlacement
{
    Task<Placement?> GetPlacementAsync(Guid savedRequestId, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, Placement>> ListPlacementsAsync(Guid workspaceId, CancellationToken cancellationToken);
}
