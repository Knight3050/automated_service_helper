using System.Windows.Forms;

namespace ScheduledOrderHelper.App.Views;

public static class ScheduledDateTimePickerFactory
{
    public const string DisplayFormat = "yyyy-MM-dd HH:mm:ss";

    public static DateTimePicker Create() => new()
    {
        Format = DateTimePickerFormat.Custom,
        CustomFormat = DisplayFormat,
        ShowUpDown = false
    };
}
