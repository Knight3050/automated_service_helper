using ScheduledOrderHelper.App.Browser;
using ScheduledOrderHelper.App.ViewModels;
using ScheduledOrderHelper.Tests.Fakes;

namespace ScheduledOrderHelper.Tests.ViewModels;

public sealed class MainWindowViewModelTests
{
    [Fact]
    public void CanSave_RequiresEveryConfirmedFieldAndFutureTime()
    {
        var clock = new FakeClock(new DateTimeOffset(2026, 8, 8, 1, 0, 0, TimeSpan.Zero));
        var viewModel = new MainWindowViewModel(clock, TimeZoneInfo.FindSystemTimeZoneById("China Standard Time"));

        Assert.False(viewModel.CanSave);
        viewModel.ProductUrl = "https://detail.tmall.com/item.htm?id=1046554919824";
        viewModel.SelectedSku = new SkuOption("sku-red", "红色", Disabled: false, Selected: true);
        viewModel.Quantity = 1;
        viewModel.ScheduledAtText = "2026-08-08 10:00";
        viewModel.MaximumAmount = 299m;
        viewModel.AddressSummary = "上海市***路";

        Assert.True(viewModel.CanSave);
    }

    [Fact]
    public void CanSave_ActiveTask_DisablesCreatingSecondTask()
    {
        var clock = new FakeClock(new DateTimeOffset(2026, 8, 8, 1, 0, 0, TimeSpan.Zero));
        var viewModel = new MainWindowViewModel(clock, TimeZoneInfo.FindSystemTimeZoneById("China Standard Time"))
        {
            ProductUrl = "https://detail.tmall.com/item.htm?id=1046554919824",
            SelectedSku = new SkuOption("sku-red", "红色", Disabled: false, Selected: true),
            Quantity = 1,
            ScheduledAtText = "2026-08-08 10:00",
            MaximumAmount = 299m,
            AddressSummary = "上海市***路",
            HasActiveTask = true
        };

        Assert.False(viewModel.CanSave);
    }

    [Fact]
    public void BuildTask_ValidDraft_UsesDisplayedLocalTimeAndTenMinuteDeadline()
    {
        var clock = new FakeClock(new DateTimeOffset(2026, 8, 8, 1, 0, 0, TimeSpan.Zero));
        var viewModel = new MainWindowViewModel(clock, TimeZoneInfo.FindSystemTimeZoneById("China Standard Time"))
        {
            ProductUrl = "https://detail.tmall.com/item.htm?id=1046554919824",
            ProductId = "1046554919824",
            SelectedSku = new SkuOption("sku-red", "红色", Disabled: false, Selected: true),
            Quantity = 1,
            ScheduledAtText = "2026-08-08 10:00",
            MaximumAmount = 299m,
            AddressSummary = "上海市***路"
        };

        var task = viewModel.BuildTask();

        Assert.Equal(new DateTimeOffset(2026, 8, 8, 10, 0, 0, TimeSpan.FromHours(8)), task.ScheduledAt);
        Assert.Equal(task.ScheduledAt.AddMinutes(10), task.Deadline);
    }

    [Fact]
    public void CanSave_InvalidDisplayedNumber_DoesNotUsePreviousNumericValue()
    {
        var clock = new FakeClock(new DateTimeOffset(2026, 8, 8, 1, 0, 0, TimeSpan.Zero));
        var viewModel = new MainWindowViewModel(clock, TimeZoneInfo.FindSystemTimeZoneById("China Standard Time"))
        {
            ProductUrl = "https://detail.tmall.com/item.htm?id=1046554919824",
            SelectedSku = new SkuOption("sku-red", "红色", Disabled: false, Selected: true),
            Quantity = 1,
            ScheduledAtText = "2026-08-08 10:00",
            MaximumAmount = 299m,
            AddressSummary = "上海市***路"
        };
        Assert.True(viewModel.CanSave);

        viewModel.QuantityText = "abc";

        Assert.False(viewModel.CanSave);
        Assert.NotEmpty(viewModel.QuantityError);
    }
}
