using ScheduledOrderHelper.App.ViewModels;

namespace ScheduledOrderHelper.Tests.ViewModels;

public sealed class ScheduledTimeValueTests
{
    [Fact]
    public void TryConvert_ValidLocalTime_PreservesSecondsAndAppliesZoneOffset()
    {
        var success = ScheduledTimeValue.TryConvert(
            new DateTime(2026, 8, 8, 10, 0, 37),
            TimeZoneInfo.FindSystemTimeZoneById("China Standard Time"),
            out var value);

        Assert.True(success);
        Assert.Equal(new DateTimeOffset(2026, 8, 8, 10, 0, 37, TimeSpan.FromHours(8)), value);
    }

    [Fact]
    public void TryConvert_InvalidDaylightSavingTime_ReturnsFalse()
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");

        Assert.False(ScheduledTimeValue.TryConvert(new DateTime(2026, 3, 8, 2, 30, 15), zone, out _));
    }

    [Fact]
    public void TryConvert_AmbiguousDaylightSavingTime_ReturnsFalse()
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");

        Assert.False(ScheduledTimeValue.TryConvert(new DateTime(2026, 11, 1, 1, 30, 15), zone, out _));
    }
}
