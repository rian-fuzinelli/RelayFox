using RelayFox.Api.Modules.Requests.Outbound;

namespace RelayFox.UnitTests.Requests;

public sealed class OutboundHttpOptionsTests
{
    [Fact]
    public void Defaults_are_valid()
    {
        Assert.Empty(OutboundHttpOptions.Validate(new OutboundHttpOptions()));
    }

    [Fact]
    public void Default_timeout_above_max_is_invalid()
    {
        var errors = OutboundHttpOptions.Validate(new OutboundHttpOptions { DefaultTimeoutMs = 5000, MaxTimeoutMs = 1000 });

        Assert.Single(errors);
    }

    [Theory]
    [InlineData("10.0.0.0/8")]
    [InlineData("127.0.0.1/32")]
    [InlineData("fd00::/8")]
    public void Valid_cidr_allowlist_is_accepted(string network)
    {
        Assert.Empty(OutboundHttpOptions.Validate(new OutboundHttpOptions { AllowedNetworks = [network] }));
    }

    [Theory]
    [InlineData("10.0.0.0")]
    [InlineData("not-a-network")]
    [InlineData("10.0.0.0/99")]
    public void Invalid_cidr_allowlist_is_rejected(string network)
    {
        Assert.NotEmpty(OutboundHttpOptions.Validate(new OutboundHttpOptions { AllowedNetworks = [network] }));
    }
}
