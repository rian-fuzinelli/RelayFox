using RelayFox.Api.Modules.Webhooks.Features.CreateInbox;
using RelayFox.Api.Modules.Webhooks.Options;

namespace RelayFox.UnitTests.Webhooks;

public sealed class CreateInboxValidatorTests
{
    private readonly CreateInboxValidator _validator = new(Microsoft.Extensions.Options.Options.Create(
        new WebhookInboxOptions { MaxTtlMinutes = 60, PublicBaseUrl = "https://relayfox.test" }));

    [Theory]
    [InlineData(null)]
    [InlineData(5)]
    [InlineData(60)]
    public void Accepts_missing_or_in_range_ttl(int? ttl)
    {
        Assert.True(_validator.Validate(new CreateInboxRequest(ttl)).IsValid);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(61)]
    [InlineData(-1)]
    public void Rejects_out_of_range_ttl(int ttl)
    {
        Assert.False(_validator.Validate(new CreateInboxRequest(ttl)).IsValid);
    }
}
