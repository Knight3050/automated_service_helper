using ScheduledOrderHelper.App.Domain;
using ScheduledOrderHelper.App.Services;

namespace ScheduledOrderHelper.Tests.Services;

public sealed class DesktopNotificationServiceTests
{
    [Fact]
    public async Task ShowSuccessAsync_SameTaskTwice_PresentsExactSilentMessageOnce()
    {
        var presenter = new RecordingAlertPresenter();
        var service = new DesktopNotificationService(presenter);
        var task = CreateSucceededTask();

        await service.ShowSuccessAsync(task, CancellationToken.None);
        await service.ShowSuccessAsync(task, CancellationToken.None);

        var alert = Assert.Single(presenter.Alerts);
        Assert.Equal("下单成功，请自行付款。", alert.Message);
        Assert.Equal(AlertKind.Success, alert.Kind);
        Assert.False(alert.PlaySound);
        Assert.False(alert.FlashTaskbar);
    }

    private static OrderTask CreateSucceededTask()
    {
        var scheduledAt = new DateTimeOffset(2026, 8, 8, 10, 0, 0, TimeSpan.FromHours(8));
        var task = OrderTask.Create(
            "https://detail.tmall.com/item.htm?id=1046554919824",
            "1046554919824",
            "sku-red",
            "红色",
            1,
            299m,
            "上海市***路",
            scheduledAt);
        task.MarkSucceeded("order-1", scheduledAt.AddSeconds(1));
        return task;
    }

    private sealed class RecordingAlertPresenter : IAlertPresenter
    {
        public List<AlertRequest> Alerts { get; } = [];

        public Task ShowAsync(AlertRequest request, CancellationToken cancellationToken)
        {
            Alerts.Add(request);
            return Task.CompletedTask;
        }
    }
}
