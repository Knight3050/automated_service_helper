using ScheduledOrderHelper.App.Domain;

namespace ScheduledOrderHelper.App.Scheduling;

public enum RecoveryDecision
{
    ResumeScheduled,
    AskToRunNow,
    VerifyBeforeResume,
    IgnoreTerminal
}

public static class RecoveryPolicy
{
    public static RecoveryDecision Decide(OrderTask task, DateTimeOffset now)
    {
        if (task.IsTerminal)
        {
            return RecoveryDecision.IgnoreTerminal;
        }

        if (task.Status is OrderTaskStatus.Submitting or OrderTaskStatus.Verifying)
        {
            return RecoveryDecision.VerifyBeforeResume;
        }

        return now < task.ScheduledAt
            ? RecoveryDecision.ResumeScheduled
            : RecoveryDecision.AskToRunNow;
    }
}
