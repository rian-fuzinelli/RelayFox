namespace RelayFox.Api.Shared.Http;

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
