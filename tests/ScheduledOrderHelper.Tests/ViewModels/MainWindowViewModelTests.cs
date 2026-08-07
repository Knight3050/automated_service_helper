using ScheduledOrderHelper.App.Browser;
using ScheduledOrderHelper.App.ViewModels;
using ScheduledOrderHelper.Tests.Fakes;

namespace ScheduledOrderHelper.Tests.ViewModels;

public sealed class MainWindowViewModelTests
{
    [Fact]
    public void DynamicPropertyGroups_MissingAnySelectionCannotSave()
    {
        var clock = new FakeClock(new DateTimeOffset(2026, 8, 8, 1, 0, 0, TimeSpan.Zero));
        var viewModel = new MainWindowViewModel(clock, TimeZoneInfo.FindSystemTimeZoneById("China Standard Time"))
        {
            ProductUrl = "https://detail.tmall.com/item.htm?id=1046554919824",
            ScheduledAtText = "2026-08-08 10:00",
            MaximumAmount = 399m,
            AddressSummary = "上海市 **路"
        };
        viewModel.ApplyProduct(new ProductPageState
        {
            ProductId = "1046554919824",
            Title = "测试多属性商品",
            PropertyGroups =
            [
                new ProductPropertyGroup("color", "颜色分类",
                [
                    new ProductPropertyOption("standard", "标准套装", false, false)
                ]),
                new ProductPropertyGroup("plan", "套餐",
                [
                    new ProductPropertyOption("official", "官方标配", false, false)
                ])
            ]
        });

        viewModel.PropertyGroups[0].SelectedOption = viewModel.PropertyGroups[0].Options[0];

        Assert.False(viewModel.CanSave);
    }

    [Fact]
    public void DynamicPropertyGroups_DisabledOptionCanBeSelectedAndSavedIndependently()
    {
        var clock = new FakeClock(new DateTimeOffset(2026, 8, 8, 1, 0, 0, TimeSpan.Zero));
        var viewModel = new MainWindowViewModel(clock, TimeZoneInfo.FindSystemTimeZoneById("China Standard Time"))
        {
            ProductUrl = "https://detail.tmall.com/item.htm?id=1046554919824",
            ScheduledAtText = "2026-08-08 10:00",
            MaximumAmount = 399m,
            AddressSummary = "上海市***路"
        };
        viewModel.ApplyProduct(new ProductPageState
        {
            ProductId = "1046554919824",
            Title = "测试多属性商品",
            Price = null,
            SoldOut = false,
            PropertyGroups =
            [
                new ProductPropertyGroup("color", "颜色分类",
                [
                    new ProductPropertyOption("standard", "标准套装", false, false),
                    new ProductPropertyOption("pearl", "标准套装 珠光白（敬请期待）", true, false)
                ]),
                new ProductPropertyGroup("plan", "套餐",
                [
                    new ProductPropertyOption("official", "官方标配", false, false),
                    new ProductPropertyOption("care-2", "随心换2年版", false, false)
                ])
            ]
        });

        Assert.Collection(
            viewModel.PropertyGroups,
            group => Assert.Equal("颜色分类", group.Name),
            group => Assert.Equal("套餐", group.Name));
        viewModel.PropertyGroups[0].SelectedOption = viewModel.PropertyGroups[0].Options[1];
        viewModel.PropertyGroups[1].SelectedOption = viewModel.PropertyGroups[1].Options[1];

        Assert.True(viewModel.PropertyGroups[0].SelectedOption!.Disabled);
        Assert.Contains("当前不可购买", viewModel.PropertyGroups[0].SelectedOption!.DisplayText);
        Assert.True(viewModel.CanSave);
        var task = viewModel.BuildTask();
        Assert.Equal(
        [
            new ProductPropertySelection("color", "颜色分类", "pearl", "标准套装 珠光白（敬请期待）"),
            new ProductPropertySelection("plan", "套餐", "care-2", "随心换2年版")
        ], task.PropertySelections);
    }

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
