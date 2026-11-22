namespace RelayFox.Api.Modules.Mocks;

public sealed class MocksOptions
{
    public const string SectionName = "Mocks";
    public const int DefaultMaxBodyBytes = 1_048_576;

    /// <summary>Base of the public mock URLs. Falls back to <c>Webhooks:PublicBaseUrl</c>.</summary>
    public string PublicBaseUrl { get; set; } = "http://localhost";

    /// <summary>Request body limit. Falls back to <c>Webhooks:MaxBodyBytes</c> (FR-012: same limit as spec 001).</summary>
    public int MaxBodyBytes { get; set; } = DefaultMaxBodyBytes;
}
