using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Collections.Contracts;

public sealed record RunEntry(Guid SavedRequestId, string Name);

public interface ICollectionTraversal
{
    /// <summary>Saved requests in tree order (depth-first, folders and items interleaved by position).</summary>
    Task<Result<IReadOnlyList<RunEntry>>> ListRequestsAsync(Guid workspaceId, Guid collectionId, Guid? folderId, CancellationToken cancellationToken);

    /// <summary>Whether the saved request is still placed in the collection.</summary>
    Task<bool> ContainsAsync(Guid collectionId, Guid savedRequestId, CancellationToken cancellationToken);
}
