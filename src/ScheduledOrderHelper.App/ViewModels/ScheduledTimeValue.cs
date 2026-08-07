namespace ScheduledOrderHelper.App.ViewModels;

public static class ScheduledTimeValue
{
    public static bool TryConvert(
        DateTime localTime,
        TimeZoneInfo timeZone,
        out DateTimeOffset value)
    {
        localTime = DateTime.SpecifyKind(localTime, DateTimeKind.Unspecified);
        if (timeZone.IsInvalidTime(localTime) || timeZone.IsAmbiguousTime(localTime))
        {
            value = default;
            return false;
        }

        value = new DateTimeOffset(localTime, timeZone.GetUtcOffset(localTime));
        return true;
    }
}
