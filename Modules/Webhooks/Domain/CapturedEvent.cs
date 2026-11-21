namespace RelayFox.Api.Modules.Webhooks.Domain;

public sealed record EventMetadata(string Protocol, string Scheme, string Host, string? UserAgent);

public sealed record CapturedRequest(
    string Method,
    string Path,
    string QueryString,
    Dictionary<string, string[]> Query,
    Dictionary<string, string[]> Headers,
    string? SourceIp,
    string? ContentType,
    byte[] Body,
    EventMetadata Metadata);

public sealed class CapturedEvent
{
    private CapturedEvent()
    {
    }

    public Guid Id { get; private set; }

    public Guid InboxId { get; private set; }

    public DateTimeOffset ReceivedAt { get; private set; }

    public string Method { get; private set; } = string.Empty;

    public string Path { get; private set; } = string.Empty;

    public string QueryString { get; private set; } = string.Empty;

    public Dictionary<string, string[]> Query { get; private set; } = [];

    public Dictionary<string, string[]> Headers { get; private set; } = [];

    public string? SourceIp { get; private set; }

    public string? ContentType { get; private set; }

    public long SizeBytes { get; private set; }

    public byte[] Body { get; private set; } = [];

    public EventMetadata Metadata { get; private set; } = null!;

    public static CapturedEvent Capture(Guid inboxId, CapturedRequest request, DateTimeOffset receivedAt) => new()
    {
        Id = Guid.CreateVersion7(receivedAt),
        InboxId = inboxId,
        ReceivedAt = receivedAt,
        Method = request.Method,
        Path = request.Path,
        QueryString = request.QueryString,
        Query = request.Query,
        Headers = request.Headers,
        SourceIp = request.SourceIp,
        ContentType = request.ContentType,
        SizeBytes = request.Body.Length,
        Body = request.Body,
        Metadata = request.Metadata,
    };
}
