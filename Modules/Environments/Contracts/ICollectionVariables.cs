using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Environments.Contracts;

public sealed record VariableView(string Name, string Value, bool Secret);

public sealed record VariableInputRef(string Name, string? Value, bool Secret);

public interface ICollectionVariables
{
    Task<IReadOnlyList<VariableView>> GetAsync(Guid workspaceId, Guid collectionId, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<VariableView>>> ReplaceAsync(
        Guid workspaceId, Guid collectionId, IEnumerable<VariableInputRef> variables, CancellationToken cancellationToken);

    Task DeleteAsync(Guid collectionId, CancellationToken cancellationToken);
}
