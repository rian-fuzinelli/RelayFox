using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Requests.Domain;

public sealed record ResponseSnapshot(
    int StatusCode,
    string? ReasonPhrase,
    string HttpVersion,
    Dictionary<string, string[]> Headers,
    string? ContentType,
    string? ContentEncoding,
    byte[] Body,
    long SizeBytes,
    bool Truncated,
    string FinalUrl);

public sealed record RedirectHop(int StatusCode, string FromUrl, string ToUrl);

public static class RequestErrors
{
    public static readonly Error SavedRequestNotFound =
        Error.NotFound("requests.saved_request_not_found", "The saved request does not exist in this workspace.");

    public static readonly Error ExecutionNotFound =
        Error.NotFound("requests.execution_not_found", "The execution does not exist in this workspace.");
}
