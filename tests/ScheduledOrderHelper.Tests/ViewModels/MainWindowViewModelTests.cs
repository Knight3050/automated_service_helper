using ScheduledOrderHelper.App.Browser;
using ScheduledOrderHelper.App.ViewModels;
using ScheduledOrderHelper.Tests.Fakes;

namespace ScheduledOrderHelper.Tests.ViewModels;

public sealed class MainWindowViewModelTests
{
    [Fact]
    public void ApplyAddresses_ReplacesOptionsAndSelectsFirstWhileRemainingEditable()
    {
        var viewModel = new MainWindowViewModel(
            new FakeClock(new DateTimeOffset(2026, 8, 8, 1, 0, 0, TimeSpan.Zero)));
        viewModel.ApplyAddresses(
        [
            "张** / 138****0000 / 上海市***路",
            "李** / 139****1111 / 北京市***街"
        ]);

        Assert.Equal(2, viewModel.AddressOptions.Count);
        Assert.Equal(viewModel.AddressOptions[0], viewModel.AddressSummary);

        viewModel.AddressSummary = "手动输入的收货地址";

        Assert.Equal("手动输入的收货地址", viewModel.AddressSummary);
    }

    [Fact]
    public void IsWaitingForAddressLogin_ChangesObservableUiState()
    {
        var viewModel = new MainWindowViewModel(
            new FakeClock(new DateTimeOffset(2026, 8, 8, 1, 0, 0, TimeSpan.Zero)));
        var changed = new List<string?>();
        viewModel.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        viewModel.IsWaitingForAddressLogin = true;

        Assert.True(viewModel.IsWaitingForAddressLogin);
        Assert.Contains(nameof(MainWindowViewModel.IsWaitingForAddressLogin), changed);
    }

    [Fact]
    public void ApplyProductThenChangeQuantity_RecalculatesReadOnlyMaximumAmount()
    {
        var clock = new FakeClock(new DateTimeOffset(2026, 8, 8, 1, 0, 0, TimeSpan.Zero));
        var viewModel = new MainWindowViewModel(clock, TimeZoneInfo.FindSystemTimeZoneById("China Standard Time"));

        viewModel.ApplyProduct(new ProductPageState
        {
            ProductId = "1046554919824",
            Title = "测试商品",
            Price = 299m,
            SkuOptions = [new SkuOption("sku-red", "红色", false, true)]
        });
        viewModel.Quantity = 2;

        Assert.Equal(598m, viewModel.MaximumAmount);
        Assert.Equal("598", viewModel.MaximumAmountText);
        Assert.Equal(ProductPriceSource.DisplayedPriceFallback, viewModel.PriceSource);
    }

    [Fact]
    public void TryApplyResolvedPrice_StaleSelectionVersion_DoesNotOverwriteCurrentAmount()
    {
        var clock = new FakeClock(new DateTimeOffset(2026, 8, 8, 1, 0, 0, TimeSpan.Zero));
        var viewModel = new MainWindowViewModel(clock, TimeZoneInfo.FindSystemTimeZoneById("China Standard Time"));
        viewModel.ApplyProduct(new ProductPageState
        {
            ProductId = "1046554919824",
            Title = "测试商品",
            Price = 199m,
            SkuOptions = [new SkuOption("sku-red", "红色", false, true)]
        });
        var staleVersion = viewModel.BeginPriceResolution();
        var currentVersion = viewModel.BeginPriceResolution();

        Assert.False(viewModel.TryApplyResolvedPrice(
            staleVersion,
            299m,
            ProductPriceSource.ExactCombination));
        Assert.True(viewModel.TryApplyResolvedPrice(
            currentVersion,
            399m,
            ProductPriceSource.ExactCombination));
        Assert.Equal(399m, viewModel.MaximumAmount);
    }

    [Fact]
    public void CompleteEnabledPropertyPath_RaisesImmutablePriceResolutionRequest()
    {
        var clock = new FakeClock(new DateTimeOffset(2026, 8, 8, 1, 0, 0, TimeSpan.Zero));
        var viewModel = new MainWindowViewModel(clock, TimeZoneInfo.FindSystemTimeZoneById("China Standard Time"));
        viewModel.ApplyProduct(new ProductPageState
        {
            ProductId = "1046554919824",
            Title = "测试商品",
            Price = 299m,
            PropertyGroups =
            [
                new ProductPropertyGroup("color", "颜色分类",
                [
                    new ProductPropertyOption("vlog", "Vlog套装", false, false)
                ]),
                new ProductPropertyGroup("plan", "套餐",
                [
                    new ProductPropertyOption("care-2", "随心换2年版", false, false)
                ])
            ]
        });
        ProductPriceResolutionRequest? request = null;
        viewModel.PriceResolutionRequested += (_, value) => request = value;

        viewModel.PropertyGroups[0].SelectedOption = viewModel.PropertyGroups[0].Options[0];
        viewModel.PropertyGroups[1].SelectedOption = viewModel.PropertyGroups[1].Options[0];

        Assert.NotNull(request);
        Assert.Equal("1046554919824", request.ProductId);
        Assert.False(request.HasDisabledOption);
        Assert.Equal(
        [
            new ProductPropertySelection("color", "颜色分类", "vlog", "Vlog套装"),
            new ProductPropertySelection("plan", "套餐", "care-2", "随心换2年版")
        ], request.PropertySelections);
        Assert.Equal(string.Empty, viewModel.MaximumAmountText);
    }

    [Fact]
    public void ApplyProduct_DisabledDynamicOptionsAreNotOffered()
    {
        var clock = new FakeClock(new DateTimeOffset(2026, 8, 8, 1, 0, 0, TimeSpan.Zero));
        var viewModel = new MainWindowViewModel(clock, TimeZoneInfo.FindSystemTimeZoneById("China Standard Time"));
        viewModel.ApplyProduct(new ProductPageState
        {
            ProductId = "1046554919824",
            Title = "测试商品",
            Price = 299m,
            PropertyGroups =
            [
                new ProductPropertyGroup("color", "颜色分类",
                [
                    new ProductPropertyOption("pearl", "珠光白（敬请期待）", true, false)
                ]),
                new ProductPropertyGroup("plan", "套餐",
                [
                    new ProductPropertyOption("care-2", "随心换2年版", false, false)
                ])
            ]
        });
        Assert.Empty(viewModel.PropertyGroups[0].Options);
        Assert.False(viewModel.PropertyGroups[0].HasOptions);
        Assert.Null(viewModel.PropertyGroups[0].SelectedOption);
        Assert.Single(viewModel.PropertyGroups[1].Options);
    }

    [Fact]
    public void DynamicPropertyGroups_MissingAnySelectionCannotSave()
    {
        var clock = new FakeClock(new DateTimeOffset(2026, 8, 8, 1, 0, 0, TimeSpan.Zero));
        var viewModel = new MainWindowViewModel(clock, TimeZoneInfo.FindSystemTimeZoneById("China Standard Time"))
        {
            ProductUrl = "https://detail.tmall.com/item.htm?id=1046554919824",
            ScheduledAtText = "2026-08-08 10:00:00",
            AddressSummary = "上海市 **路"
        };
        viewModel.ApplyProduct(new ProductPageState
        {
            ProductId = "1046554919824",
            Title = "测试多属性商品",
            Price = 399m,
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
    public void DynamicPropertyGroups_DisabledOptionIsOmittedAndCannotBeSaved()
    {
        var clock = new FakeClock(new DateTimeOffset(2026, 8, 8, 1, 0, 0, TimeSpan.Zero));
        var viewModel = new MainWindowViewModel(clock, TimeZoneInfo.FindSystemTimeZoneById("China Standard Time"))
        {
            ProductUrl = "https://detail.tmall.com/item.htm?id=1046554919824",
            ScheduledAtText = "2026-08-08 10:00:00",
            AddressSummary = "上海市***路"
        };
        viewModel.ApplyProduct(new ProductPageState
        {
            ProductId = "1046554919824",
            Title = "测试多属性商品",
            Price = 399m,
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

        Assert.Equal(["standard"], viewModel.PropertyGroups[0].Options.Select(option => option.Id));
        Assert.DoesNotContain(viewModel.PropertyGroups[0].Options, option => option.Disabled);
        Assert.False(viewModel.CanSave);
    }

    [Fact]
    public void ApplyProduct_DisabledLegacySkuIsNotOffered()
    {
        var clock = new FakeClock(new DateTimeOffset(2026, 8, 8, 1, 0, 0, TimeSpan.Zero));
        var viewModel = new MainWindowViewModel(clock, TimeZoneInfo.FindSystemTimeZoneById("China Standard Time"));

        viewModel.ApplyProduct(new ProductPageState
        {
            ProductId = "1046554919824",
            Title = "测试商品",
            Price = 399m,
            SkuOptions =
            [
                new SkuOption("sku-red", "红色", false, true),
                new SkuOption("sku-blue", "蓝色", true, false)
            ]
        });

        Assert.Equal(["sku-red"], viewModel.SkuOptions.Select(option => option.Id));
        Assert.Equal("sku-red", viewModel.SelectedSku?.Id);
    }

    [Fact]
    public void CanSave_RequiresEveryConfirmedFieldAndFutureTime()
    {
        var clock = new FakeClock(new DateTimeOffset(2026, 8, 8, 1, 0, 0, TimeSpan.Zero));
        var viewModel = new MainWindowViewModel(clock, TimeZoneInfo.FindSystemTimeZoneById("China Standard Time"));

        Assert.False(viewModel.CanSave);
        viewModel.ProductUrl = "https://detail.tmall.com/item.htm?id=1046554919824";
        viewModel.Quantity = 1;
        viewModel.ScheduledAtText = "2026-08-08 10:00:00";
        viewModel.AddressSummary = "上海市***路";
        viewModel.ApplyProduct(new ProductPageState
        {
            ProductId = "1046554919824",
            Title = "测试商品",
            Price = 299m,
            SkuOptions = [new SkuOption("sku-red", "红色", Disabled: false, Selected: true)]
        });

        Assert.True(viewModel.CanSave);
    }

    [Fact]
    public void CanSave_ActiveTask_DisablesCreatingSecondTask()
    {
        var clock = new FakeClock(new DateTimeOffset(2026, 8, 8, 1, 0, 0, TimeSpan.Zero));
        var viewModel = new MainWindowViewModel(clock, TimeZoneInfo.FindSystemTimeZoneById("China Standard Time"))
        {
            ProductUrl = "https://detail.tmall.com/item.htm?id=1046554919824",
            Quantity = 1,
            ScheduledAtText = "2026-08-08 10:00:00",
            AddressSummary = "上海市***路",
            HasActiveTask = true
        };
        viewModel.ApplyProduct(new ProductPageState
        {
            ProductId = "1046554919824",
            Title = "测试商品",
            Price = 299m,
            SkuOptions = [new SkuOption("sku-red", "红色", Disabled: false, Selected: true)]
        });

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
            Quantity = 1,
            ScheduledAtText = "2026-08-08 10:00:00",
            AddressSummary = "上海市***路"
        };
        viewModel.ApplyProduct(new ProductPageState
        {
            ProductId = "1046554919824",
            Title = "测试商品",
            Price = 299m,
            SkuOptions = [new SkuOption("sku-red", "红色", Disabled: false, Selected: true)]
        });

        var task = viewModel.BuildTask();

        Assert.Equal(new DateTimeOffset(2026, 8, 8, 10, 0, 0, TimeSpan.FromHours(8)), task.ScheduledAt);
        Assert.Equal(task.ScheduledAt.AddMinutes(10), task.Deadline);
    }

    [Fact]
    public void BuildTask_DateTimePickerValue_PreservesSelectedSeconds()
    {
        var clock = new FakeClock(new DateTimeOffset(2026, 8, 8, 1, 0, 0, TimeSpan.Zero));
        var viewModel = new MainWindowViewModel(clock, TimeZoneInfo.FindSystemTimeZoneById("China Standard Time"))
        {
            ProductUrl = "https://detail.tmall.com/item.htm?id=1046554919824",
            Quantity = 1,
            ScheduledLocalTime = new DateTime(2026, 8, 8, 10, 0, 37),
            AddressSummary = "上海市***路"
        };
        viewModel.ApplyProduct(new ProductPageState
        {
            ProductId = "1046554919824",
            Title = "测试商品",
            Price = 299m,
            SkuOptions = [new SkuOption("sku-red", "红色", false, true)]
        });

        var task = viewModel.BuildTask();

        Assert.Equal(new DateTimeOffset(2026, 8, 8, 10, 0, 37, TimeSpan.FromHours(8)), task.ScheduledAt);
        Assert.Equal("2026-08-08 10:00:37", viewModel.ScheduledAtDisplay);
    }

    [Fact]
    public void CanSave_InvalidDisplayedNumber_DoesNotUsePreviousNumericValue()
    {
        var clock = new FakeClock(new DateTimeOffset(2026, 8, 8, 1, 0, 0, TimeSpan.Zero));
        var viewModel = new MainWindowViewModel(clock, TimeZoneInfo.FindSystemTimeZoneById("China Standard Time"))
        {
            ProductUrl = "https://detail.tmall.com/item.htm?id=1046554919824",
            Quantity = 1,
            ScheduledAtText = "2026-08-08 10:00:00",
            AddressSummary = "上海市***路"
        };
        viewModel.ApplyProduct(new ProductPageState
        {
            ProductId = "1046554919824",
            Title = "测试商品",
            Price = 299m,
            SkuOptions = [new SkuOption("sku-red", "红色", Disabled: false, Selected: true)]
        });
        Assert.True(viewModel.CanSave);

        viewModel.QuantityText = "abc";

        Assert.False(viewModel.CanSave);
        Assert.NotEmpty(viewModel.QuantityError);
    }
}
