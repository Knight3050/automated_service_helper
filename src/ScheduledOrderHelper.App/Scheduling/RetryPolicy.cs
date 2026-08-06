namespace ScheduledOrderHelper.App.Scheduling;

public sealed class RetryPolicy
{
    private readonly Random _random;

    public RetryPolicy(Random random)
    {
        _random = random;
    }

    public TimeSpan AvailabilityDelay() =>
        TimeSpan.FromMilliseconds(_random.Next(800, 1501));

    public TimeSpan ErrorDelay(int consecutiveErrors) =>
        TimeSpan.FromSeconds(Math.Clamp(consecutiveErrors + 1, 1, 3));
}
