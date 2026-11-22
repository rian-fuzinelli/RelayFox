using FluentValidation;
using RelayFox.Api.Modules.Environments.Domain;
using RelayFox.Api.Shared.Templating;

namespace RelayFox.Api.Modules.Environments.Contracts;

public sealed record VariableDto(string Name, string? Value, bool Secret);

public sealed record ReplaceVariablesBody(IReadOnlyList<VariableDto>? Variables);

public sealed record VariablesResponse(IReadOnlyList<VariableDto> Variables, DateTimeOffset? UpdatedAt);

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
