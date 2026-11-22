using FluentValidation;
using RelayFox.Api.Modules.Environments.Domain;
using RelayFox.Api.Shared.Templating;

using RelayFox.Api.Modules.Environments.Contracts;

namespace RelayFox.Api.Modules.Environments.Features;

public sealed record EnvironmentBody(string Name, IReadOnlyList<VariableDto>? Variables);

public sealed record EnvironmentResponse(Guid Id, string Name, IReadOnlyList<VariableDto> Variables, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public sealed record EnvironmentSummary(Guid Id, string Name, int VariableCount, DateTimeOffset UpdatedAt);

public sealed record EnvironmentList(IReadOnlyList<EnvironmentSummary> Items);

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
