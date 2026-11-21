using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Environments.Contracts;

public static class EnvironmentErrors
{
    public static readonly Error NotFound =
        Error.NotFound("environments.not_found", "The environment does not exist in this workspace.");

    public static readonly Error NameConflict =
        Error.Conflict("environments.name_conflict", "An environment with this name already exists in the workspace.");

    public static Error UnresolvedVariables(IEnumerable<string> names)
    {
        var missing = names.Order(StringComparer.OrdinalIgnoreCase).ToArray();
        return Error.Validation("environments.unresolved_variables", $"Undefined variables: {string.Join(", ", missing)}.")
            .WithMetadata("missing", missing);
    }

    public static Error SecretUnavailable(string name) =>
        Error.Failure("environments.secret_unavailable", $"The secret variable '{name}' cannot be decrypted.");

    public static Error SecretValueRequired(string name) =>
        Error.Validation("environments.secret_value_required", $"The secret variable '{name}' needs a value.");
}
