using System.Configuration;
using System.Data;
using System.Windows;
using ScheduledOrderHelper.App.Services;

namespace ScheduledOrderHelper.App;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : System.Windows.Application
{
    private const string InstanceMutexName = "Local\\ScheduledOrderHelper.Desktop.SingleInstance";
    private SingleInstanceGuard? _instanceGuard;

    protected override void OnStartup(StartupEventArgs e)
    {
        _instanceGuard = SingleInstanceGuard.TryAcquire(InstanceMutexName);
        if (_instanceGuard is null)
        {
            System.Windows.MessageBox.Show(
                "定时下单助手已经在运行，请从任务栏或系统托盘打开现有窗口。",
                "程序已运行",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            Shutdown();
            return;
        }

        base.OnStartup(e);
        MainWindow = new MainWindow();
        MainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _instanceGuard?.Dispose();
        base.OnExit(e);
    }
}

