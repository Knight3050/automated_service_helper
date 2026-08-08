using System.Globalization;
using System.Windows.Controls;
using MahApps.Metro.Controls;

namespace ScheduledOrderHelper.App.Views;

public static class ScheduledDateTimePickerFactory
{
    public const string DisplayFormat = "yyyy-MM-dd HH:mm:ss";

    public static MahApps.Metro.Controls.DateTimePicker Create()
    {
        var culture = (CultureInfo)CultureInfo.GetCultureInfo("zh-CN").Clone();
        culture.DateTimeFormat.ShortDatePattern = "yyyy-MM-dd";
        culture.DateTimeFormat.LongTimePattern = "HH:mm:ss";

        return new MahApps.Metro.Controls.DateTimePicker
        {
            Culture = culture,
            PickerVisibility = TimePartVisibility.All,
            IsClockVisible = true,
            SelectedDateFormat = DatePickerFormat.Short,
            SelectedTimeFormat = TimePickerFormat.Long
        };
    }
}
