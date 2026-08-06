using ScheduledOrderHelper.App.Scheduling;

namespace ScheduledOrderHelper.Tests.Scheduling;

public sealed class RetryPolicyTests
{
    [Theory]
    [InlineData(0, 1000)]
    [InlineData(1, 2000)]
    [InlineData(2, 3000)]
    [InlineData(8, 3000)]
    public void ErrorDelay_ConsecutiveErrors_CapsAtThreeSeconds(int errors, int expectedMilliseconds)
    {
        var policy = new RetryPolicy(new Random(7));

        var delay = policy.ErrorDelay(errors);

        Assert.Equal(expectedMilliseconds, delay.TotalMilliseconds);
    }

    [Fact]
    public void AvailabilityDelay_AlwaysFallsInsideConfiguredJitterWindow()
    {
        var policy = new RetryPolicy(new Random(17));

        var delays = Enumerable.Range(0, 100).Select(_ => policy.AvailabilityDelay()).ToArray();

        Assert.All(delays, delay => Assert.InRange(delay.TotalMilliseconds, 800, 1500));
        Assert.True(delays.Select(delay => delay.TotalMilliseconds).Distinct().Count() > 1);
    }
}
