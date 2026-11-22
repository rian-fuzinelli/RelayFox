using RelayFox.Api.Shared.Security;

namespace RelayFox.Api.Modules.Mocks.Domain;

public sealed class MockServer
{
    public const int MaxNameLength = 100;
    public const int MaxPerWorkspace = 20;
    public const int MaxRules = 200;

    private MockServer()
    {
    }

    public Guid Id { get; private set; }

    public Guid WorkspaceId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string NormalizedName { get; private set; } = string.Empty;

    public string Token { get; private set; } = string.Empty;

    public string? EnvironmentName { get; private set; }

    public int RulesVersion { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static string Normalize(string name) => name.Trim().ToUpperInvariant();

    public static MockServer Create(Guid workspaceId, string name, string? environmentName, TimeProvider timeProvider)
    {
        var now = timeProvider.GetUtcNow();
        var server = new MockServer
        {
            Id = Guid.CreateVersion7(now),
            WorkspaceId = workspaceId,
            Token = SecureToken.New(),
            CreatedAt = now,
        };
        server.Update(name, environmentName, timeProvider);
        return server;
    }

    public void Update(string name, string? environmentName, TimeProvider timeProvider)
    {
        Name = name.Trim();
        NormalizedName = Normalize(name);
        EnvironmentName = string.IsNullOrWhiteSpace(environmentName) ? null : environmentName.Trim();
        UpdatedAt = timeProvider.GetUtcNow();
    }

    /// <summary>Marks a rule change; the persisted <see cref="RulesVersion"/> is incremented atomically by the store.</summary>
    public void Touch(TimeProvider timeProvider) => UpdatedAt = timeProvider.GetUtcNow();
}
