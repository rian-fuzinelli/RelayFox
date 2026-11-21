using RelayFox.Api.Shared.Security;

namespace RelayFox.UnitTests.Shared;

public sealed class SecureTokenTests
{
    [Fact]
    public void New_generates_valid_url_safe_token()
    {
        var token = SecureToken.New();

        Assert.Equal(SecureToken.Length, token.Length);
        Assert.True(SecureToken.IsValid(token));
    }

    [Fact]
    public void New_does_not_repeat()
    {
        Assert.Equal(5_000, Enumerable.Range(0, 5_000).Select(_ => SecureToken.New()).Distinct().Count());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("short")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa+/")]
    public void IsValid_rejects_malformed(string? value)
    {
        Assert.False(SecureToken.IsValid(value));
    }
}
