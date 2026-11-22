using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Replay.Domain;

public static class ReplayErrors
{
    public static readonly Error SourceNotFound =
        Error.NotFound("replay.source_not_found", "The event or execution to replay does not exist.");

    public static readonly Error NotFound =
        Error.NotFound("replay.not_found", "The replay does not exist in this workspace.");

    public static readonly Error RunNotFound =
        Error.NotFound("replay.run_not_found", "The run does not exist in this workspace.");

    public static Error MaskedValue(IReadOnlyList<string> headers) =>
        Error.Validation("replay.masked_value", $"These headers were masked in history and must be provided: {string.Join(", ", headers)}.")
            .WithMetadata("headers", headers);

    public static Error LimitExceeded(string what, int limit) =>
        Error.Validation("replay.limit_exceeded", $"At most {limit} {what} are allowed.")
            .WithMetadata("limit", limit);
}
