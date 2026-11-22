using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Mocks.Domain;

public sealed record MockConditions(Dictionary<string, string> Headers, Dictionary<string, string> Query)
{
    public static MockConditions None => new([], []);

    public int Count => Headers.Count + Query.Count;
}

public static class BodyEncodings
{
    public const string Text = "text";
    public const string Base64 = "base64";
}

/// <summary>The configured response. For text, <see cref="Body"/> holds the UTF-8 template; for base64, the decoded bytes.</summary>
public sealed record MockResponse(
    string StatusTemplate,
    Dictionary<string, string[]> Headers,
    byte[] Body,
    string BodyEncoding,
    string? ContentType);

public sealed record MockRuleDefinition(
    string Name,
    bool Enabled,
    string Method,
    string PathPattern,
    MockConditions Conditions,
    MockResponse Response,
    int DelayMs,
    int Priority);

public sealed class MockRule
{
    public const int MaxNameLength = 100;
    public const int MaxDelayMs = 30_000;
    public const string AnyMethod = "ANY";

    public static readonly IReadOnlyList<string> Methods = ["GET", "POST", "PUT", "PATCH", "DELETE", "HEAD", "OPTIONS", AnyMethod];

    public static readonly IReadOnlySet<string> ForbiddenResponseHeaders = new HashSet<string>(
        ["Content-Length", "Transfer-Encoding", "Connection", "Keep-Alive", "Upgrade", "Trailer", "TE"],
        StringComparer.OrdinalIgnoreCase);

    private MockRule()
    {
    }

    public Guid Id { get; private set; }

    public Guid MockServerId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public bool Enabled { get; private set; }

    public string Method { get; private set; } = string.Empty;

    public string PathPattern { get; private set; } = string.Empty;

    public MockConditions Conditions { get; private set; } = MockConditions.None;

    public MockResponse Response { get; private set; } = null!;

    public int DelayMs { get; private set; }

    public int Priority { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static Result<MockRule> Create(Guid mockServerId, MockRuleDefinition definition, TimeProvider timeProvider)
    {
        var now = timeProvider.GetUtcNow();
        var rule = new MockRule { Id = Guid.CreateVersion7(now), MockServerId = mockServerId, CreatedAt = now };
        var applied = rule.Update(definition, timeProvider);
        return applied.IsFailure ? applied.Error : rule;
    }

    public Result Update(MockRuleDefinition definition, TimeProvider timeProvider)
    {
        var pattern = RoutePattern.Parse(definition.PathPattern);
        if (pattern.IsFailure)
        {
            return pattern.Error;
        }

        var forbidden = definition.Response.Headers.Keys.FirstOrDefault(ForbiddenResponseHeaders.Contains);
        if (forbidden is not null)
        {
            return MockErrors.ForbiddenResponseHeader(forbidden);
        }

        Name = definition.Name.Trim();
        Enabled = definition.Enabled;
        Method = definition.Method.ToUpperInvariant();
        PathPattern = definition.PathPattern;
        Conditions = definition.Conditions;
        Response = definition.Response;
        DelayMs = Math.Clamp(definition.DelayMs, 0, MaxDelayMs);
        Priority = definition.Priority;
        UpdatedAt = timeProvider.GetUtcNow();
        return Result.Success();
    }
}
