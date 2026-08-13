using ScheduledOrderHelper.App.Domain;
using ScheduledOrderHelper.App.Scheduling;

namespace ScheduledOrderHelper.Tests.Scheduling;

public sealed class ActiveTaskPolicyTests
{
    [Fact]
    public void NullTask_DoesNotBlockNewSetup()
    {
        Assert.False(ActiveTaskPolicy.BlocksNewSetup(null));
    }

    [Theory]
    [InlineData(OrderTaskStatus.Draft)]
    [InlineData(OrderTaskStatus.Scheduled)]
    [InlineData(OrderTaskStatus.Preflight)]
    [InlineData(OrderTaskStatus.WaitingForSale)]
    [InlineData(OrderTaskStatus.Submitting)]
    [InlineData(OrderTaskStatus.Verifying)]
    public void NonterminalTask_BlocksNewSetup(OrderTaskStatus status)
    {
        Assert.True(ActiveTaskPolicy.BlocksNewSetup(Create(status)));
    }

    [Theory]
    [InlineData(OrderTaskStatus.Succeeded)]
    [InlineData(OrderTaskStatus.SoldOut)]
    [InlineData(OrderTaskStatus.NeedsUserAction)]
    [InlineData(OrderTaskStatus.TimedOut)]
    [InlineData(OrderTaskStatus.Cancelled)]
    public void TerminalTask_DoesNotBlockNewSetup(OrderTaskStatus status)
    {
        Assert.False(ActiveTaskPolicy.BlocksNewSetup(Create(status)));
    }

    private static OrderTask Create(OrderTaskStatus status) => OrderTask.Restore(
        Guid.NewGuid(),
        "https://detail.tmall.com/item.htm?id=1",
        "1",
        "sku",
        "测试规格",
        1,
        100m,
        "测试地址",
        DateTimeOffset.UtcNow.AddMinutes(1),
        DateTimeOffset.UtcNow.AddMinutes(11),
        status,
        null,
        null,
        0,
        []);
}
