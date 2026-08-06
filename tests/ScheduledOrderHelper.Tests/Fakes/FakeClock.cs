using ScheduledOrderHelper.App.Scheduling;

namespace ScheduledOrderHelper.Tests.Fakes;

internal sealed class FakeClock : IClock
{
    public FakeClock(DateTimeOffset utcNow)
    {
        UtcNow = utcNow;
    }

    public DateTimeOffset UtcNow { get; private set; }

    public Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        UtcNow = UtcNow.Add(delay);
        return Task.CompletedTask;
    }
}
