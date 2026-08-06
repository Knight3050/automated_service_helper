namespace ScheduledOrderHelper.App.Domain;

public enum OrderTaskStatus
{
    Draft,
    Scheduled,
    Preflight,
    WaitingForSale,
    Submitting,
    Verifying,
    Succeeded,
    SoldOut,
    NeedsUserAction,
    TimedOut,
    Cancelled
}
