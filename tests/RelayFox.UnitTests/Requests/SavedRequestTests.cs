using Microsoft.Extensions.Time.Testing;
using RelayFox.Api.Modules.Requests.Domain;

namespace RelayFox.UnitTests.Requests;

public sealed class SavedRequestTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 21, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Create_sets_dates()
    {
        var saved = SavedRequest.Create(Guid.CreateVersion7(), "List orders", RequestDomainBuilders.Spec(), _time);

        Assert.Equal("List orders", saved.Name);
        Assert.Equal(_time.GetUtcNow(), saved.CreatedAt);
        Assert.Equal(saved.CreatedAt, saved.UpdatedAt);
    }

    [Fact]
    public void Update_replaces_name_and_spec_and_touches_updated_at()
    {
        var saved = SavedRequest.Create(Guid.CreateVersion7(), "Old", RequestDomainBuilders.Spec(), _time);
        _time.Advance(TimeSpan.FromMinutes(1));

        saved.Update("New", RequestDomainBuilders.Spec("https://api.example.com/v2"), _time);

        Assert.Equal("New", saved.Name);
        Assert.Equal("https://api.example.com/v2", saved.Spec.Url);
        Assert.Equal(_time.GetUtcNow(), saved.UpdatedAt);
        Assert.NotEqual(saved.CreatedAt, saved.UpdatedAt);
    }
}
