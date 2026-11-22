using RelayFox.Api.Shared.Http;

namespace RelayFox.Api.Modules.Mocks.Domain;

public enum MockCallOutcome
{
    Matched,
    Unmatched,
    PayloadTooLarge,
    Cancelled,
}

public sealed record MockCallResult(
    MockCallOutcome Outcome,
    Guid? RuleId,
    string? RuleName,
    int Status,
    Dictionary<string, string[]> Headers,
    byte[] Body,
    string? ContentType,
    IReadOnlyList<string> MissingVariables,
    string? Notes,
    int DelayMs);

public sealed class MockCall
{
    public const int StatusClientClosedRequest = 499;
    public const int MaxNotesLength = 512;

    private MockCall()
    {
    }

    public Guid Id { get; private set; }

    public Guid MockServerId { get; private set; }

    public DateTimeOffset ReceivedAt { get; private set; }

    public string Method { get; private set; } = string.Empty;

    public string Path { get; private set; } = string.Empty;

    public string QueryString { get; private set; } = string.Empty;

    public Dictionary<string, string[]> Query { get; private set; } = [];

    public Dictionary<string, string[]> Headers { get; private set; } = [];

    public string? SourceIp { get; private set; }

    public string? ContentType { get; private set; }

    public byte[] Body { get; private set; } = [];

    public EventMetadata Metadata { get; private set; } = null!;

    public long RequestSizeBytes { get; private set; }

    public MockCallOutcome Outcome { get; private set; }

    public Guid? RuleId { get; private set; }

    public string? RuleName { get; private set; }

    public int ResponseStatus { get; private set; }

    public Dictionary<string, string[]> ResponseHeaders { get; private set; } = [];

    public byte[] ResponseBody { get; private set; } = [];

    public string? ResponseContentType { get; private set; }

    public string[] MissingVariables { get; private set; } = [];

    public string? Notes { get; private set; }

    public int DelayMs { get; private set; }

    public long DurationMs { get; private set; }

    public static MockCall Record(Guid mockServerId, CapturedRequest request, long requestSizeBytes, MockCallResult result, DateTimeOffset receivedAt, TimeSpan duration) => new()
    {
        Id = Guid.CreateVersion7(receivedAt),
        MockServerId = mockServerId,
        ReceivedAt = receivedAt,
        Method = request.Method,
        Path = request.Path,
        QueryString = request.QueryString,
        Query = request.Query,
        Headers = request.Headers,
        SourceIp = request.SourceIp,
        ContentType = request.ContentType,
        Body = request.Body,
        Metadata = request.Metadata,
        RequestSizeBytes = requestSizeBytes,
        Outcome = result.Outcome,
        RuleId = result.RuleId,
        RuleName = result.RuleName,
        ResponseStatus = result.Status,
        ResponseHeaders = result.Headers,
        ResponseBody = result.Body,
        ResponseContentType = result.ContentType,
        MissingVariables = [.. result.MissingVariables],
        Notes = result.Notes is { Length: > MaxNotesLength } notes ? notes[..MaxNotesLength] : result.Notes,
        DelayMs = result.DelayMs,
        DurationMs = (long)Math.Max(0, duration.TotalMilliseconds),
    };
}
