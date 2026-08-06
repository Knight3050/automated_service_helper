using System.Windows;
using ScheduledOrderHelper.App.Views;

namespace ScheduledOrderHelper.App.Services;

public sealed class WpfAlertPresenter : IAlertPresenter
{
    private readonly Window _owner;

    public WpfAlertPresenter(Window owner)
    {
        _owner = owner;
    }

    public async Task ShowAsync(AlertRequest request, CancellationToken cancellationToken)
    {
        await _owner.Dispatcher.InvokeAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            Window window = request.Kind == AlertKind.Success
                ? new SuccessWindow(request.Message)
                : new UserActionWindow(request.Kind, request.Message);
            window.Owner = _owner;
            window.ShowDialog();
        });
    }
}
