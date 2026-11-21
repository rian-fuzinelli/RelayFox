using Microsoft.AspNetCore.DataProtection;
using RelayFox.Api.Modules.Environments.Security;

namespace RelayFox.UnitTests.Environments;

public sealed class SecretProtectorTests
{
    [Fact]
    public void Protect_and_unprotect_round_trip_without_plain_text_in_cipher()
    {
        var protector = new SecretProtector(new EphemeralDataProtectionProvider());

        var cipher = protector.Protect("s3cr3t-value");

        Assert.DoesNotContain("s3cr3t-value", cipher, StringComparison.Ordinal);
        Assert.True(protector.TryUnprotect(cipher, out var plain));
        Assert.Equal("s3cr3t-value", plain);
    }

    [Fact]
    public void Cipher_from_another_key_ring_is_rejected()
    {
        var cipher = new SecretProtector(new EphemeralDataProtectionProvider()).Protect("x");

        Assert.False(new SecretProtector(new EphemeralDataProtectionProvider()).TryUnprotect(cipher, out _));
    }

    [Fact]
    public void Garbage_is_rejected()
    {
        Assert.False(new SecretProtector(new EphemeralDataProtectionProvider()).TryUnprotect("not-a-cipher", out _));
    }
}
