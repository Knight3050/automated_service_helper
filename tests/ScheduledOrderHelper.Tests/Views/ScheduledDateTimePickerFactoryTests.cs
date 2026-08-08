using MahApps.Metro.Controls;
using System.Windows.Controls;
using ScheduledOrderHelper.App.Views;

namespace ScheduledOrderHelper.Tests.Views;

public sealed class ScheduledDateTimePickerFactoryTests
{
    [Fact]
    public void Create_UsesOnePopupWithDateHourMinuteAndSecondPrecision()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var picker = Assert.IsType<MahApps.Metro.Controls.DateTimePicker>(
                    ScheduledDateTimePickerFactory.Create());

                Assert.Equal(TimePartVisibility.All, picker.PickerVisibility);
                Assert.True(picker.IsDatePickerVisible);
                Assert.True(picker.IsClockVisible);
                Assert.Equal(DatePickerFormat.Short, picker.SelectedDateFormat);
                Assert.Equal(TimePickerFormat.Long, picker.SelectedTimeFormat);
                Assert.Equal("yyyy-MM-dd", picker.Culture.DateTimeFormat.ShortDatePattern);
                Assert.Equal("HH:mm:ss", picker.Culture.DateTimeFormat.LongTimePattern);
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (failure is not null)
        {
            throw failure;
        }
    }
}
