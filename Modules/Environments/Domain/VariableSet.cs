using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Environments.Domain;

public enum VariableSetKind
{
    Global,
    Environment,
}

public sealed record Variable(string Name, string Value, bool Secret);

public sealed record VariableInput(string Name, string? Value, bool Secret);

public sealed class VariableSet
{
    public const int MaxNameLength = 100;
    public const int MaxVariables = 500;
    public const int MaxValueLength = 16 * 1024;

    private VariableSet()
    {
    }

    public Guid Id { get; private set; }

    public Guid WorkspaceId { get; private set; }

    public VariableSetKind Kind { get; private set; }

    public string? Name { get; private set; }

    public string? NormalizedName { get; private set; }

    public List<Variable> Variables { get; private set; } = [];

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static VariableSet CreateGlobal(Guid workspaceId, TimeProvider timeProvider) =>
        Create(workspaceId, VariableSetKind.Global, name: null, timeProvider);

    public static VariableSet CreateEnvironment(Guid workspaceId, string name, TimeProvider timeProvider) =>
        Create(workspaceId, VariableSetKind.Environment, name, timeProvider);

    public static string Normalize(string name) => name.Trim().ToUpperInvariant();

    public void Rename(string name, TimeProvider timeProvider)
    {
        Name = name.Trim();
        NormalizedName = Normalize(name);
        UpdatedAt = timeProvider.GetUtcNow();
    }

    public Result ReplaceVariables(IEnumerable<VariableInput> incoming, Func<string, string> protect, TimeProvider timeProvider)
    {
        var previous = Variables.ToDictionary(variable => variable.Name, StringComparer.OrdinalIgnoreCase);
        var next = new List<Variable>();

        foreach (var input in incoming)
        {
            if (input.Secret && input.Value is null)
            {
                if (!previous.TryGetValue(input.Name, out var existing) || !existing.Secret)
                {
                    return EnvironmentErrors.SecretValueRequired(input.Name);
                }

                next.Add(existing with { Name = input.Name });
                continue;
            }

            var value = input.Value ?? string.Empty;
            next.Add(new Variable(input.Name, input.Secret ? protect(value) : value, input.Secret));
        }

        Variables = next;
        UpdatedAt = timeProvider.GetUtcNow();
        return Result.Success();
    }

    private static VariableSet Create(Guid workspaceId, VariableSetKind kind, string? name, TimeProvider timeProvider)
    {
        var now = timeProvider.GetUtcNow();
        return new VariableSet
        {
            Id = Guid.CreateVersion7(now),
            WorkspaceId = workspaceId,
            Kind = kind,
            Name = name?.Trim(),
            NormalizedName = name is null ? null : Normalize(name),
            CreatedAt = now,
            UpdatedAt = now,
        };
    }
}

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
