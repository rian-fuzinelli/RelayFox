using RelayFox.Api.Modules.Requests.Domain;

namespace RelayFox.UnitTests.Requests;

public sealed class SensitiveHeaderMaskerTests
{
    private readonly SensitiveHeaderMasker _masker = new(["X-Api-Key"]);

    [Theory]
    [InlineData("Authorization")]
    [InlineData("authorization")]
    [InlineData("Cookie")]
    [InlineData("Proxy-Authorization")]
    [InlineData("x-api-key")]
    public void Sensitive_headers_are_masked(string name)
    {
        var masked = _masker.Mask(new() { [name] = ["secret", "other"] });

        Assert.Equal([SensitiveHeaderMasker.MaskedValue, SensitiveHeaderMasker.MaskedValue], masked[name]);
    }

    [Fact]
    public void Other_headers_are_kept_and_source_is_not_mutated()
    {
        var source = new Dictionary<string, string[]> { ["Accept"] = ["application/json"], ["Authorization"] = ["Bearer x"] };

        var masked = _masker.Mask(source);

        Assert.Equal(["application/json"], masked["Accept"]);
        Assert.Equal(["Bearer x"], source["Authorization"]);
    }
}
