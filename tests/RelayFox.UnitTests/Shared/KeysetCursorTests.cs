using RelayFox.Api.Shared.Pagination;

namespace RelayFox.UnitTests.Shared;

public sealed class KeysetCursorTests
{
    [Fact]
    public void Encode_and_decode_round_trip()
    {
        var cursor = new KeysetCursor(new DateTimeOffset(2026, 11, 21, 12, 30, 15, 123, TimeSpan.Zero).AddTicks(4560), Guid.CreateVersion7());

        Assert.True(KeysetCursor.TryDecode(cursor.Encode(), out var decoded));
        Assert.Equal(cursor, decoded);
    }

    [Fact]
    public void Encoded_cursor_is_url_safe()
    {
        var encoded = new KeysetCursor(DateTimeOffset.UtcNow, Guid.NewGuid()).Encode();

        Assert.Matches("^[A-Za-z0-9_-]+$", encoded);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("!!!")]
    [InlineData("bm90LWEtY3Vyc29y")]
    [InlineData("MTIzfG5vdC1hLWd1aWQ")]
    [InlineData("LTF8MDAwMDAwMDAwMDAwMDAwMDAwMDAwMDAwMDAwMDAwMDA")]
    public void TryDecode_rejects_invalid_values(string? value)
    {
        Assert.False(KeysetCursor.TryDecode(value, out _));
    }
}
