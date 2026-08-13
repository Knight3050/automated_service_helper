using ScheduledOrderHelper.App.Domain;
using ScheduledOrderHelper.App.Scheduling;

namespace ScheduledOrderHelper.Tests.Fakes;

internal sealed class FakeNotificationService : INotificationService
{
    public int SuccessCount { get; private set; }

    public int UserActionCount { get; private set; }

    public int FinalFailureCount { get; private set; }

    public string? LastUserActionReason { get; private set; }

    public Task ShowSuccessAsync(OrderTask task, CancellationToken cancellationToken)
    {
        SuccessCount++;
        return Task.CompletedTask;
    }

    public Task ShowUserActionAsync(OrderTask task, string reason, CancellationToken cancellationToken)
    {
        UserActionCount++;
        LastUserActionReason = reason;
        return Task.CompletedTask;
    }

    public Task ShowFinalFailureAsync(OrderTask task, string reason, CancellationToken cancellationToken)
    {
        FinalFailureCount++;
        return Task.CompletedTask;
    }
}
