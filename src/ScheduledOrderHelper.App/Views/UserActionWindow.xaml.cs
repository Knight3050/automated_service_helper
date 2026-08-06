using System.Windows;
using ScheduledOrderHelper.App.Services;

namespace ScheduledOrderHelper.App.Views;

public partial class UserActionWindow : Window
{
    public UserActionWindow(AlertKind kind, string message)
    {
        InitializeComponent();
        TitleText.Text = kind == AlertKind.UserAction ? "需要你处理" : "任务已停止";
        MessageText.Text = message;
        Loaded += (_, _) => Activate();
    }

    private void OpenProgram_Click(object sender, RoutedEventArgs e)
    {
        Owner?.Show();
        Owner?.Activate();
        Close();
    }
}
