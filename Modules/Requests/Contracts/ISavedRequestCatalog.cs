namespace RelayFox.Api.Modules.Requests.Contracts;

public sealed record SavedRequestSummaryRef(Guid Id, string Name, string Method, string Url);

public sealed record SavedRequestDeleted(Guid SavedRequestId, Guid WorkspaceId);

public interface ISavedRequestCatalog
{
    Task<IReadOnlyDictionary<Guid, SavedRequestSummaryRef>> GetAsync(Guid workspaceId, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    Task DeleteManyAsync(Guid workspaceId, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);
}
