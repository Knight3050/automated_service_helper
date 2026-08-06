using ScheduledOrderHelper.App.Domain;
using ScheduledOrderHelper.App.Scheduling;

namespace ScheduledOrderHelper.App.Services;

public enum AlertKind
{
    Success,
    UserAction,
    FinalFailure
}

public sealed record AlertRequest(
    Guid TaskId,
    AlertKind Kind,
    string Message,
    bool PlaySound = false,
    bool FlashTaskbar = false);

public interface IAlertPresenter
{
    Task ShowAsync(AlertRequest request, CancellationToken cancellationToken);
}

public sealed class DesktopNotificationService : INotificationService
{
    private readonly IAlertPresenter _presenter;
    private readonly object _sync = new();
    private readonly HashSet<(Guid TaskId, AlertKind Kind)> _shown = [];

    public DesktopNotificationService(IAlertPresenter presenter)
    {
        _presenter = presenter;
    }

    public Task ShowSuccessAsync(OrderTask task, CancellationToken cancellationToken) =>
        ShowOnceAsync(
            new AlertRequest(task.Id, AlertKind.Success, "下单成功，请自行付款。"),
            cancellationToken);

    public Task ShowUserActionAsync(OrderTask task, string reason, CancellationToken cancellationToken) =>
        ShowOnceAsync(
            new AlertRequest(task.Id, AlertKind.UserAction, reason),
            cancellationToken);

    public Task ShowFinalFailureAsync(OrderTask task, string reason, CancellationToken cancellationToken) =>
        ShowOnceAsync(
            new AlertRequest(task.Id, AlertKind.FinalFailure, reason),
            cancellationToken);

    private Task ShowOnceAsync(AlertRequest request, CancellationToken cancellationToken)
    {
        lock (_sync)
        {
            if (!_shown.Add((request.TaskId, request.Kind)))
            {
                return Task.CompletedTask;
            }
        }

        return _presenter.ShowAsync(request, cancellationToken);
    }
}
