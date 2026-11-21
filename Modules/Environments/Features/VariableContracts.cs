using FluentValidation;
using RelayFox.Api.Modules.Environments.Domain;
using RelayFox.Api.Shared.Templating;

namespace RelayFox.Api.Modules.Environments.Features;

public sealed record VariableDto(string Name, string? Value, bool Secret);

public sealed record ReplaceVariablesBody(IReadOnlyList<VariableDto>? Variables);

public sealed record EnvironmentBody(string Name, IReadOnlyList<VariableDto>? Variables);

public sealed record VariablesResponse(IReadOnlyList<VariableDto> Variables, DateTimeOffset? UpdatedAt);

public sealed record EnvironmentResponse(Guid Id, string Name, IReadOnlyList<VariableDto> Variables, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public sealed record EnvironmentSummary(Guid Id, string Name, int VariableCount, DateTimeOffset UpdatedAt);

public sealed record EnvironmentList(IReadOnlyList<EnvironmentSummary> Items);

internal static class VariableRules
{
    public static void Apply<T>(AbstractValidator<T> validator, Func<T, IReadOnlyList<VariableDto>?> variables)
    {
        validator.RuleFor(body => variables(body))
            .Must(list => list is null || list.Count <= VariableSet.MaxVariables)
            .WithName("Variables")
            .WithMessage($"At most {VariableSet.MaxVariables} variables are allowed.");

        validator.RuleFor(body => variables(body))
            .Must(list => list is null || list.Select(v => v.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() == list.Count)
            .WithName("Variables")
            .WithMessage("Variable names must be unique (case-insensitive).");

        validator.RuleForEach(body => variables(body) ?? Array.Empty<VariableDto>())
            .ChildRules(variable =>
            {
                variable.RuleFor(v => v.Name)
                    .NotEmpty()
                    .Must(name => PlaceholderTemplate.VariableName().IsMatch(name))
                    .WithMessage("Variable name '{PropertyValue}' is invalid.");
                variable.RuleFor(v => v.Value)
                    .NotNull()
                    .When(v => !v.Secret)
                    .WithMessage("Value is required for non-secret variables.");
                variable.RuleFor(v => v.Value!.Length)
                    .LessThanOrEqualTo(VariableSet.MaxValueLength)
                    .When(v => v.Value is not null)
                    .WithName("Value")
                    .WithMessage($"Value must not exceed {VariableSet.MaxValueLength} characters.");
            })
            .OverridePropertyName("Variables");
    }
}

public sealed class ReplaceVariablesBodyValidator : AbstractValidator<ReplaceVariablesBody>
{
    public ReplaceVariablesBodyValidator() => VariableRules.Apply(this, body => body.Variables);
}

public sealed class EnvironmentBodyValidator : AbstractValidator<EnvironmentBody>
{
    public EnvironmentBodyValidator()
    {
        RuleFor(body => body.Name).NotEmpty().Must(name => name.Trim().Length is > 0 and <= VariableSet.MaxNameLength)
            .WithMessage($"Name must have 1 to {VariableSet.MaxNameLength} characters.");
        VariableRules.Apply(this, body => body.Variables);
    }
}

internal static class VariableMapper
{
    public const string MaskedValue = "***";

    public static IReadOnlyList<VariableDto> ToDtos(this IEnumerable<Variable> variables) =>
        [.. variables.Select(v => new VariableDto(v.Name, v.Secret ? MaskedValue : v.Value, v.Secret))];

    public static IEnumerable<VariableInput> ToInputs(this IReadOnlyList<VariableDto>? variables) =>
        (variables ?? []).Select(v => new VariableInput(v.Name, v.Value, v.Secret));

    public static EnvironmentResponse ToResponse(this VariableSet set) =>
        new(set.Id, set.Name!, set.Variables.ToDtos(), set.CreatedAt, set.UpdatedAt);
}
