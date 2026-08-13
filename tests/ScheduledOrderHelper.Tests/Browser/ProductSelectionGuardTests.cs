using ScheduledOrderHelper.App.Browser;
using ScheduledOrderHelper.App.Domain;

namespace ScheduledOrderHelper.Tests.Browser;

public sealed class ProductSelectionGuardTests
{
    [Fact]
    public void Evaluate_AllExactTargetsEnabledAndPriceWithinLimit_ReturnsReady()
    {
        var result = ProductSelectionGuard.Evaluate(Product(disabledFirst: false, price: 299m), Task(), requirePrice: true);

        Assert.Equal(ProductSelectionState.Ready, result.State);
    }

    [Fact]
    public void Evaluate_ExactTargetDisabledWithoutSoldOutEvidence_ReturnsWaiting()
    {
        var result = ProductSelectionGuard.Evaluate(Product(disabledFirst: true, price: null), Task(), requirePrice: true);

        Assert.Equal(ProductSelectionState.Waiting, result.State);
    }

    [Fact]
    public void Evaluate_LaterTargetDisabledButEarlierTargetCanAdvance_ReturnsReadyForStagedSelection()
    {
        var product = Product(disabledFirst: false, price: null);
        var colorOptions = product.PropertyGroups[0].Options
            .Select(option => option with { Selected = false })
            .ToArray();
        product = new ProductPageState
        {
            ProductId = product.ProductId,
            Title = product.Title,
            Price = null,
            PropertyGroups =
            [
                product.PropertyGroups[0] with { Options = colorOptions },
                product.PropertyGroups[1] with
                {
                    Options = [product.PropertyGroups[1].Options[0] with { Disabled = true, Selected = false }]
                }
            ]
        };

        var result = ProductSelectionGuard.Evaluate(product, Task(), requirePrice: true);

        Assert.Equal(ProductSelectionState.Ready, result.State);
        Assert.False(result.FullyAvailable);
    }

    [Fact]
    public void Evaluate_ExplicitSoldOut_ReturnsSoldOut()
    {
        var result = ProductSelectionGuard.Evaluate(Product(disabledFirst: true, price: null, soldOut: true), Task(), true);

        Assert.Equal(ProductSelectionState.SoldOut, result.State);
    }

    [Fact]
    public void Evaluate_DuplicateTargetOption_ReturnsAmbiguous()
    {
        var product = Product(disabledFirst: false, price: 299m, duplicateTarget: true);

        var result = ProductSelectionGuard.Evaluate(product, Task(), true);

        Assert.Equal(ProductSelectionState.Ambiguous, result.State);
    }

    [Fact]
    public void Evaluate_MissingGroup_ReturnsMismatch()
    {
        var product = Product(disabledFirst: false, price: 299m, omitSecondGroup: true);

        var result = ProductSelectionGuard.Evaluate(product, Task(), true);

        Assert.Equal(ProductSelectionState.Mismatch, result.State);
    }

    public static TheoryData<decimal?> InvalidReadyPrices => new() { null, 301m };

    [Theory]
    [MemberData(nameof(InvalidReadyPrices))]
    public void Evaluate_ReadyPathWithMissingOrExcessPriceDoesNotProceed(decimal? price)
    {
        var result = ProductSelectionGuard.Evaluate(Product(disabledFirst: false, price), Task(), requirePrice: true);

        Assert.NotEqual(ProductSelectionState.Ready, result.State);
    }

    [Fact]
    public void Evaluate_LegacyExactSkuRemainsSupported()
    {
        var task = OrderTask.Create("https://detail.tmall.com/item.htm?id=1046554919824", "1046554919824",
            "sku-red", "红色", 1, 300m, "上海市 **路", DateTimeOffset.UtcNow.AddMinutes(1));
        var product = new ProductPageState
        {
            ProductId = task.ProductId,
            Title = "测试商品",
            Price = 299m,
            SkuOptions = [new SkuOption("sku-red", "红色", false, true)]
        };

        Assert.Equal(ProductSelectionState.Ready, ProductSelectionGuard.Evaluate(product, task, true).State);
    }

    [Fact]
    public void Evaluate_ControlTextPollutedSavedGroupName_MatchesCleanPageGroup()
    {
        var task = OrderTask.Create(
            "https://detail.tmall.com/item.htm?id=1046554919824",
            "1046554919824",
            [
                new ProductPropertySelection("颜色分类切换大图模式", "颜色分类切换大图模式", "vlog", "Vlog套装"),
                new ProductPropertySelection("套餐", "套餐", "care-2", "随心换2年版")
            ],
            1,
            300m,
            "上海市 **路",
            DateTimeOffset.UtcNow.AddMinutes(1));

        var result = ProductSelectionGuard.Evaluate(Product(false, 299m), task, requirePrice: true);

        Assert.Equal(ProductSelectionState.Ready, result.State);
    }

    [Fact]
    public void Evaluate_MissingPrice_ReturnsSpecificReason()
    {
        var result = ProductSelectionGuard.Evaluate(Product(false, null), Task(), requirePrice: true);

        Assert.Equal(ProductSelectionState.Ambiguous, result.State);
        Assert.Contains("价格", result.Message);
    }

    private static OrderTask Task() => OrderTask.Create(
        "https://detail.tmall.com/item.htm?id=1046554919824",
        "1046554919824",
        [
            new ProductPropertySelection("color", "颜色分类", "vlog", "Vlog套装"),
            new ProductPropertySelection("plan", "套餐", "care-2", "随心换2年版")
        ],
        1,
        300m,
        "上海市 **路",
        DateTimeOffset.UtcNow.AddMinutes(1));

    private static ProductPageState Product(
        bool disabledFirst,
        decimal? price,
        bool soldOut = false,
        bool duplicateTarget = false,
        bool omitSecondGroup = false)
    {
        var colorOptions = new List<ProductPropertyOption>
        {
            new("vlog", "Vlog套装", disabledFirst, !disabledFirst),
            new("standard", "标准套装", false, false)
        };
        if (duplicateTarget)
        {
            colorOptions.Add(new ProductPropertyOption("vlog", "Vlog套装", false, false));
        }

        var groups = new List<ProductPropertyGroup>
        {
            new("color", "颜色分类", colorOptions)
        };
        if (!omitSecondGroup)
        {
            groups.Add(new ProductPropertyGroup("plan", "套餐",
                [new ProductPropertyOption("care-2", "随心换2年版", false, true)]));
        }

        return new ProductPageState
        {
            ProductId = "1046554919824",
            Title = "测试商品",
            Price = price,
            SoldOut = soldOut,
            PropertyGroups = groups
        };
    }
}
