using ScheduledOrderHelper.App.Domain;

namespace ScheduledOrderHelper.Tests.Domain;

public sealed class OrderTaskTests
{
    [Fact]
    public void Create_ComputesDeadlineExactlyTenMinutesAfterScheduledTime()
    {
        var scheduledAt = new DateTimeOffset(2026, 8, 8, 10, 0, 0, TimeSpan.FromHours(8));

        var task = CreateTask(scheduledAt);

        Assert.Equal(OrderTaskStatus.Scheduled, task.Status);
        Assert.Equal(new DateTimeOffset(2026, 8, 8, 10, 10, 0, TimeSpan.FromHours(8)), task.Deadline);
    }

    [Fact]
    public void BeginPreflight_AfterSuccess_RejectsRestartingTheTask()
    {
        var scheduledAt = new DateTimeOffset(2026, 8, 8, 10, 0, 0, TimeSpan.FromHours(8));
        var task = CreateTask(scheduledAt);
        task.MarkSucceeded("order-123", scheduledAt.AddSeconds(3));

        var error = Assert.Throws<InvalidOperationException>(() => task.BeginPreflight());

        Assert.Contains("terminal", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(OrderTaskStatus.Succeeded, task.Status);
        Assert.Equal("order-123", task.VerifiedOrderId);
    }

    [Fact]
    public void Cancel_ScheduledTask_MakesItTerminal()
    {
        var task = CreateTask(new DateTimeOffset(2026, 8, 8, 10, 0, 0, TimeSpan.FromHours(8)));

        task.Cancel();

        Assert.Equal(OrderTaskStatus.Cancelled, task.Status);
        Assert.True(task.IsTerminal);
    }

    private static OrderTask CreateTask(DateTimeOffset scheduledAt) => OrderTask.Create(
        "https://detail.tmall.com/item.htm?id=1046554919824",
        "1046554919824",
        "sku-1",
        "红色",
        1,
        299m,
        "上海市***路",
        scheduledAt);
}
