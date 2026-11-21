using RelayFox.Api.Modules.Webhooks.Domain;

namespace RelayFox.UnitTests.Webhooks;

public sealed class InboxTokenTests
{
    [Fact]
    public void New_generates_43_url_safe_characters()
    {
        var token = InboxToken.New();

        Assert.Equal(InboxToken.Length, token.Value.Length);
        Assert.Matches("^[A-Za-z0-9_-]{43}$", token.Value);
    }

    [Fact]
    public void New_does_not_repeat_across_10k_generations()
    {
        var tokens = Enumerable.Range(0, 10_000).Select(_ => InboxToken.New().Value).ToHashSet();

        Assert.Equal(10_000, tokens.Count);
    }

    [Fact]
    public void TryParse_accepts_generated_token()
    {
        var token = InboxToken.New();

        Assert.True(InboxToken.TryParse(token.Value, out var parsed));
        Assert.Equal(token, parsed);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("short")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa+/")]
    public void TryParse_rejects_malformed_values(string? value)
    {
        Assert.False(InboxToken.TryParse(value, out _));
    }
}
