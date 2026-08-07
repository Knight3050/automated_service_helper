using System.Windows.Forms;
using ScheduledOrderHelper.App.Views;

namespace ScheduledOrderHelper.Tests.Views;

public sealed class ScheduledDateTimePickerFactoryTests
{
    [Fact]
    public void Create_UsesOneNativeControlWithSecondPrecisionFormat()
    {
        using var picker = ScheduledDateTimePickerFactory.Create();

        Assert.Equal(DateTimePickerFormat.Custom, picker.Format);
        Assert.Equal("yyyy-MM-dd HH:mm:ss", picker.CustomFormat);
        Assert.False(picker.ShowUpDown);
    }
}
