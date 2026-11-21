using Microsoft.Extensions.Time.Testing;
using RelayFox.Api.Modules.Webhooks.Domain;

namespace RelayFox.UnitTests.Webhooks;

public sealed class InboxTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 21, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Create_sets_dates_from_time_provider()
    {
        var inbox = Inbox.Create(TimeSpan.FromHours(24), _time);

        Assert.Equal(_time.GetUtcNow(), inbox.CreatedAt);
        Assert.Equal(_time.GetUtcNow().AddHours(24), inbox.ExpiresAt);
        Assert.NotEqual(Guid.Empty, inbox.Id);
    }

    [Fact]
    public void Inbox_is_active_before_expiration()
    {
        var inbox = Inbox.Create(TimeSpan.FromMinutes(10), _time);
        _time.Advance(TimeSpan.FromMinutes(9));

        Assert.False(inbox.IsExpired(_time));
        Assert.True(inbox.EnsureActive(_time).IsSuccess);
    }

    [Fact]
    public void Inbox_is_expired_exactly_at_expiration()
    {
        var inbox = Inbox.Create(TimeSpan.FromMinutes(10), _time);
        _time.Advance(TimeSpan.FromMinutes(10));

        Assert.True(inbox.IsExpired(_time));
    }

    [Fact]
    public void EnsureActive_returns_gone_after_expiration()
    {
        var inbox = Inbox.Create(TimeSpan.FromMinutes(10), _time);
        _time.Advance(TimeSpan.FromHours(1));

        var result = inbox.EnsureActive(_time);

        Assert.Equal(WebhookErrors.InboxExpired, result.Error);
    }
}
