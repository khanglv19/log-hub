using LogHub.Query.Application;
using MongoDB.Bson;

namespace LogHub.UnitTests.Query;

public class LogCursorTests
{
    [Fact]
    public void Cursor_round_trips()
    {
        var original = new LogCursor(new DateTime(2026, 12, 21, 9, 15, 2, 123, DateTimeKind.Utc), ObjectId.GenerateNewId());
        Assert.True(LogCursor.TryDecode(original.Encode(), out var decoded));
        Assert.Equal(original, decoded);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("!!!!")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public void Garbage_is_rejected(string value) => Assert.False(LogCursor.TryDecode(value, out _));
}
