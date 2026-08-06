using ScheduledOrderHelper.App.Domain;
using ScheduledOrderHelper.App.Scheduling;

namespace ScheduledOrderHelper.Tests.Scheduling;

public sealed class RecoveryPolicyTests
{
    [Fact]
    public void Decide_FutureScheduledTask_ResumesTimer()
    {
        var task = CreateTask(new DateTimeOffset(2026, 8, 8, 2, 0, 0, TimeSpan.Zero));

        var decision = RecoveryPolicy.Decide(task, task.ScheduledAt.AddMinutes(-1));

        Assert.Equal(RecoveryDecision.ResumeScheduled, decision);
    }

    [Fact]
    public void Decide_MissedScheduledTask_RequiresUserConsent()
    {
        var task = CreateTask(new DateTimeOffset(2026, 8, 8, 2, 0, 0, TimeSpan.Zero));

        var decision = RecoveryPolicy.Decide(task, task.ScheduledAt.AddSeconds(1));

        Assert.Equal(RecoveryDecision.AskToRunNow, decision);
    }

    [Fact]
    public void Decide_VerifyingTask_VerifiesOrderBeforeAnyResume()
    {
        var task = CreateTask(new DateTimeOffset(2026, 8, 8, 2, 0, 0, TimeSpan.Zero));
        task.TransitionTo(OrderTaskStatus.Verifying);

        var decision = RecoveryPolicy.Decide(task, task.ScheduledAt.AddSeconds(1));

        Assert.Equal(RecoveryDecision.VerifyBeforeResume, decision);
    }

    private static OrderTask CreateTask(DateTimeOffset scheduledAt) => OrderTask.Create(
        "https://detail.tmall.com/item.htm?id=1046554919824",
        "1046554919824",
        "sku-red",
        "红色",
        1,
        299m,
        "上海市***路",
        scheduledAt);
}
