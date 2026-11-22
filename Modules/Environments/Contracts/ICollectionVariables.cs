using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Environments.Contracts;

public interface ICollectionVariables
{
    Task<VariablesResponse> GetAsync(Guid workspaceId, Guid collectionId, CancellationToken cancellationToken);

    Task<Result<VariablesResponse>> ReplaceAsync(Guid workspaceId, Guid collectionId, ReplaceVariablesBody body, CancellationToken cancellationToken);

    Task DeleteAsync(Guid collectionId, CancellationToken cancellationToken);
}
