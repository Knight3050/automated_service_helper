using System.Windows;

namespace ScheduledOrderHelper.App.Views;

public partial class SuccessWindow : Window
{
    public SuccessWindow(string message)
    {
        InitializeComponent();
        MessageText.Text = message;
        Loaded += (_, _) => Activate();
    }

    private void Confirm_Click(object sender, RoutedEventArgs e) => Close();
}
