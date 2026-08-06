using ScheduledOrderHelper.App.Domain;
using ScheduledOrderHelper.App.Scheduling;

namespace ScheduledOrderHelper.Tests.Scheduling;

public sealed class TaskStateMachineTests
{
    [Fact]
    public void Apply_SubmitRequestedWhileVerifying_RemainsVerifying()
    {
        var state = TaskStateMachine.Apply(OrderTaskStatus.Verifying, TaskEvent.SubmitRequested);

        Assert.Equal(OrderTaskStatus.Verifying, state);
    }

    [Fact]
    public void Apply_PurchaseCouldNotStart_ReturnsToAvailabilityPolling()
    {
        var state = TaskStateMachine.Apply(OrderTaskStatus.Submitting, TaskEvent.ExplicitFailure);

        Assert.Equal(OrderTaskStatus.WaitingForSale, state);
    }

    [Theory]
    [InlineData(TaskEvent.VerifiedSuccess, OrderTaskStatus.Succeeded)]
    [InlineData(TaskEvent.ExplicitFailure, OrderTaskStatus.WaitingForSale)]
    [InlineData(TaskEvent.Unknown, OrderTaskStatus.Verifying)]
    public void Apply_VerificationResult_UsesConservativeTransition(
        TaskEvent taskEvent,
        OrderTaskStatus expected)
    {
        Assert.Equal(expected, TaskStateMachine.Apply(OrderTaskStatus.Verifying, taskEvent));
    }

    [Theory]
    [InlineData(OrderTaskStatus.Succeeded)]
    [InlineData(OrderTaskStatus.SoldOut)]
    [InlineData(OrderTaskStatus.NeedsUserAction)]
    [InlineData(OrderTaskStatus.TimedOut)]
    [InlineData(OrderTaskStatus.Cancelled)]
    public void Apply_TerminalState_IgnoresEveryEvent(OrderTaskStatus terminal)
    {
        foreach (var taskEvent in Enum.GetValues<TaskEvent>())
        {
            Assert.Equal(terminal, TaskStateMachine.Apply(terminal, taskEvent));
        }
    }
}
