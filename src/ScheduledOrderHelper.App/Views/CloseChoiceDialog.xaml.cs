using System.Windows;

namespace ScheduledOrderHelper.App.Views;

public enum CloseChoice
{
    None,
    Exit,
    HideToTray
}

public partial class CloseChoiceDialog : Window
{
    public CloseChoiceDialog()
    {
        InitializeComponent();
    }

    public CloseChoice Choice { get; private set; }

    private void Exit_Click(object sender, RoutedEventArgs e)
    {
        Choice = CloseChoice.Exit;
        DialogResult = true;
    }

    private void Hide_Click(object sender, RoutedEventArgs e)
    {
        Choice = CloseChoice.HideToTray;
        DialogResult = true;
    }
}
