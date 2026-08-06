using System.Drawing;
using System.Windows.Forms;

namespace ScheduledOrderHelper.App.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly NotifyIcon _notifyIcon;

    public TrayIconService(Action showMainWindow, Action showTaskStatus, Action exitApplication)
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("打开主窗口", null, (_, _) => showMainWindow());
        menu.Items.Add("查看任务状态", null, (_, _) => showTaskStatus());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("彻底退出", null, (_, _) => exitApplication());

        _notifyIcon = new NotifyIcon
        {
            Text = "淘宝/天猫定时下单助手",
            Icon = SystemIcons.Application,
            ContextMenuStrip = menu,
            Visible = true
        };
        _notifyIcon.DoubleClick += (_, _) => showMainWindow();
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.ContextMenuStrip?.Dispose();
        _notifyIcon.Dispose();
    }
}
