using Microsoft.Extensions.Time.Testing;
using RelayFox.Api.Modules.Workspaces.Domain;

namespace RelayFox.UnitTests.Workspaces;

public sealed class WorkspaceTests
{
    [Fact]
    public void Create_generates_token_and_creation_date()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 11, 21, 12, 0, 0, TimeSpan.Zero));

        var workspace = Workspace.Create(time);

        Assert.Equal(time.GetUtcNow(), workspace.CreatedAt);
        Assert.True(WorkspaceToken.TryParse(workspace.Token.Value, out _));
        Assert.NotEqual(Guid.Empty, workspace.Id);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("bad")]
    public void TryParse_rejects_malformed_token(string? value)
    {
        Assert.False(WorkspaceToken.TryParse(value, out _));
    }
}
