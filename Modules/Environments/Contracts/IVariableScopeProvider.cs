using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Environments.Contracts;

public sealed record ScopedVariable(string Value, bool Secret);

public sealed record VariableScope(string? EnvironmentName, IReadOnlyDictionary<string, ScopedVariable> Variables)
{
    public static readonly VariableScope Empty =
        new(EnvironmentName: null, new Dictionary<string, ScopedVariable>(StringComparer.OrdinalIgnoreCase));
}

public interface IVariableScopeProvider
{
    Task<Result<VariableScope>> GetAsync(Guid workspaceId, string? environmentName, Guid? collectionId, CancellationToken cancellationToken);

    /// <summary>Non-secret variables only (globals overridden by the environment); a missing environment is ignored.</summary>
    Task<VariableScope> GetPublicAsync(Guid workspaceId, string? environmentName, CancellationToken cancellationToken);
}
