using ScheduledOrderHelper.App.Domain;

namespace ScheduledOrderHelper.App.Scheduling;

public enum TaskEvent
{
    BeginPreflight,
    PreflightPassed,
    SaleAvailable,
    SubmitRequested,
    SubmitClicked,
    VerifiedSuccess,
    ExplicitFailure,
    Unknown,
    SoldOut,
    NeedsUserAction,
    DeadlineReached,
    Cancel
}

public static class TaskStateMachine
{
    private static readonly HashSet<OrderTaskStatus> TerminalStatuses =
    [
        OrderTaskStatus.Succeeded,
        OrderTaskStatus.SoldOut,
        OrderTaskStatus.NeedsUserAction,
        OrderTaskStatus.TimedOut,
        OrderTaskStatus.Cancelled
    ];

    public static OrderTaskStatus Apply(OrderTaskStatus state, TaskEvent taskEvent)
    {
        if (TerminalStatuses.Contains(state))
        {
            return state;
        }

        return (state, taskEvent) switch
        {
            (_, TaskEvent.Cancel) => OrderTaskStatus.Cancelled,
            (_, TaskEvent.DeadlineReached) => OrderTaskStatus.TimedOut,
            (_, TaskEvent.SoldOut) => OrderTaskStatus.SoldOut,
            (_, TaskEvent.NeedsUserAction) => OrderTaskStatus.NeedsUserAction,
            (OrderTaskStatus.Scheduled, TaskEvent.BeginPreflight) => OrderTaskStatus.Preflight,
            (OrderTaskStatus.Preflight, TaskEvent.PreflightPassed) => OrderTaskStatus.WaitingForSale,
            (OrderTaskStatus.WaitingForSale, TaskEvent.SaleAvailable) => OrderTaskStatus.Submitting,
            (OrderTaskStatus.WaitingForSale, TaskEvent.SubmitRequested) => OrderTaskStatus.Submitting,
            (OrderTaskStatus.Submitting, TaskEvent.ExplicitFailure) => OrderTaskStatus.WaitingForSale,
            (OrderTaskStatus.Submitting, TaskEvent.SubmitClicked) => OrderTaskStatus.Verifying,
            (OrderTaskStatus.Verifying, TaskEvent.VerifiedSuccess) => OrderTaskStatus.Succeeded,
            (OrderTaskStatus.Verifying, TaskEvent.ExplicitFailure) => OrderTaskStatus.WaitingForSale,
            _ => state
        };
    }
}
