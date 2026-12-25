using System.Net;
using RelayFox.Api.Modules.Requests.Outbound;

namespace RelayFox.UnitTests.Requests;

public sealed class DestinationPolicyTests
{
    private static DestinationPolicy Policy(string[]? networks = null, string[]? hosts = null) =>
        new(Microsoft.Extensions.Options.Options.Create(new OutboundHttpOptions
        {
            AllowedNetworks = networks ?? [],
            AllowedHosts = hosts ?? [],
        }));

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("127.10.20.30")]
    [InlineData("0.0.0.0")]
    [InlineData("10.0.0.1")]
    [InlineData("10.255.255.255")]
    [InlineData("172.16.0.1")]
    [InlineData("172.31.255.254")]
    [InlineData("192.168.1.1")]
    [InlineData("100.64.0.1")]
    [InlineData("169.254.169.254")]
    [InlineData("169.254.0.1")]
    [InlineData("192.0.0.1")]
    [InlineData("198.18.0.1")]
    [InlineData("224.0.0.1")]
    [InlineData("239.255.255.250")]
    [InlineData("240.0.0.1")]
    [InlineData("255.255.255.255")]
    [InlineData("::")]
    [InlineData("::1")]
    [InlineData("fc00::1")]
    [InlineData("fd12:3456::1")]
    [InlineData("fe80::1")]
    [InlineData("ff02::1")]
    [InlineData("2001:db8::1")]
    [InlineData("::ffff:10.0.0.1")]
    [InlineData("::ffff:127.0.0.1")]
    [InlineData("::ffff:169.254.169.254")]
    [InlineData("64:ff9b::a00:1")]
    [InlineData("::10.0.0.1")]
    [InlineData("2002:a00:1::1")]
    public void Internal_addresses_are_blocked(string address)
    {
        Assert.False(Policy().IsAllowed(IPAddress.Parse(address)));
    }

    [Theory]
    [InlineData("8.8.8.8")]
    [InlineData("1.1.1.1")]
    [InlineData("93.184.216.34")]
    [InlineData("172.32.0.1")]
    [InlineData("100.128.0.1")]
    [InlineData("2606:4700:4700::1111")]
    [InlineData("::ffff:8.8.8.8")]
    [InlineData("64:ff9b::808:808")]
    public void Public_addresses_are_allowed(string address)
    {
        Assert.True(Policy().IsAllowed(IPAddress.Parse(address)));
    }

    [Fact]
    public void Allowlisted_network_overrides_block()
    {
        var policy = Policy(networks: ["10.0.5.0/24"]);

        Assert.True(policy.IsAllowed(IPAddress.Parse("10.0.5.20")));
        Assert.True(policy.IsAllowed(IPAddress.Parse("::ffff:10.0.5.20")));
        Assert.False(policy.IsAllowed(IPAddress.Parse("10.0.6.20")));
    }

    [Fact]
    public void Allowlisted_host_is_case_insensitive()
    {
        var policy = Policy(hosts: ["Internal.Api"]);

        Assert.True(policy.IsHostAllowlisted("internal.api"));
        Assert.False(policy.IsHostAllowlisted("other.api"));
    }
}
