using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Mocks.Domain;

public static class MockErrors
{
    public static readonly Error NotFound =
        Error.NotFound("mocks.not_found", "The mock server does not exist in this workspace.");

    public static readonly Error RuleNotFound =
        Error.NotFound("mocks.rule_not_found", "The rule does not exist in this mock server.");

    public static readonly Error CallNotFound =
        Error.NotFound("mocks.call_not_found", "The call does not exist in this mock server.");

    public static readonly Error NameConflict =
        Error.Conflict("mocks.name_conflict", "A mock server with this name already exists in the workspace.");

    public static Error InvalidPattern(string pattern, string reason) =>
        Error.Validation("mocks.invalid_pattern", $"The path pattern '{pattern}' is invalid: {reason}")
            .WithMetadata("pattern", pattern);

    public static Error ForbiddenResponseHeader(string header) =>
        Error.Validation("mocks.forbidden_response_header", $"The response header '{header}' cannot be configured.")
            .WithMetadata("header", header);

    public static Error LimitExceeded(string what, int limit) =>
        Error.Validation("mocks.limit_exceeded", $"At most {limit} {what} are allowed.")
            .WithMetadata("limit", limit);
}
