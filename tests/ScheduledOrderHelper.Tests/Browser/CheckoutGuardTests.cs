using ScheduledOrderHelper.App.Browser;
using ScheduledOrderHelper.App.Domain;

namespace ScheduledOrderHelper.Tests.Browser;

public sealed class CheckoutGuardTests
{
    [Fact]
    public void CanSubmit_DynamicPropertiesAcceptsCompleteOrderedEvidence()
    {
        var state = CreateCheckout(skuText: "颜色分类：Vlog套装 / 套餐：随心换2年版");

        Assert.True(CheckoutGuard.CanSubmit(state, CreateDynamicTask()));
    }

    [Fact]
    public void CanSubmit_DynamicPropertiesRejectsMissingOrReversedEvidence()
    {
        Assert.False(CheckoutGuard.CanSubmit(CreateCheckout(skuText: "Vlog套装"), CreateDynamicTask()));
        Assert.False(CheckoutGuard.CanSubmit(CreateCheckout(skuText: "随心换2年版 / Vlog套装"), CreateDynamicTask()));
    }

    [Theory]
    [InlineData(299.00, true)]
    [InlineData(299.01, false)]
    public void CanSubmit_AmountBoundary_RejectsOnlyAmountAboveMaximum(decimal amount, bool expected)
    {
        var state = CreateCheckout(amount: amount);

        Assert.Equal(expected, CheckoutGuard.CanSubmit(state, CreateTask()));
    }

    [Theory]
    [InlineData("other-product", "红色", 1, "上海市***路")]
    [InlineData("1046554919824", "蓝色", 1, "上海市***路")]
    [InlineData("1046554919824", "红色", 2, "上海市***路")]
    [InlineData("1046554919824", "红色", 1, "北京市***街")]
    public void CanSubmit_MismatchedConfirmedField_FailsClosed(
        string productId,
        string skuText,
        int quantity,
        string address)
    {
        var state = CreateCheckout(productId, skuText, quantity, 299m, address);

        Assert.False(CheckoutGuard.CanSubmit(state, CreateTask()));
    }

    [Fact]
    public void CanSubmit_AmbiguousPage_FailsClosed()
    {
        var state = CreateCheckout(ambiguous: true);

        Assert.False(CheckoutGuard.CanSubmit(state, CreateTask()));
    }

    [Fact]
    public void Evaluate_AddressMismatch_ReturnsSpecificReason()
    {
        var result = CheckoutGuard.Evaluate(
            CreateCheckout(address: "北京市***街"),
            CreateTask());

        Assert.False(result.CanSubmit);
        Assert.Contains("地址", result.Message);
    }

    [Fact]
    public void Evaluate_AmountAboveMaximum_ReturnsSpecificReason()
    {
        var result = CheckoutGuard.Evaluate(CreateCheckout(amount: 300m), CreateTask());

        Assert.False(result.CanSubmit);
        Assert.Contains("金额", result.Message);
        Assert.Contains("299", result.Message);
    }

    private static CheckoutState CreateCheckout(
        string productId = "1046554919824",
        string skuText = "红色",
        int quantity = 1,
        decimal amount = 299m,
        string address = "上海市***路",
        bool ambiguous = false) => new()
        {
            ProductId = productId,
            SkuText = skuText,
            Quantity = quantity,
            Amount = amount,
            AddressSummary = address,
            CanSubmit = true,
            Ambiguous = ambiguous
        };

    private static OrderTask CreateTask() => OrderTask.Create(
        "https://detail.tmall.com/item.htm?id=1046554919824",
        "1046554919824",
        "sku-red",
        "红色",
        1,
        299m,
        "上海市***路",
        new DateTimeOffset(2026, 8, 8, 10, 0, 0, TimeSpan.FromHours(8)));

    private static OrderTask CreateDynamicTask() => OrderTask.Create(
        "https://detail.tmall.com/item.htm?id=1046554919824",
        "1046554919824",
        [
            new ProductPropertySelection("color", "颜色分类", "vlog", "Vlog套装"),
            new ProductPropertySelection("plan", "套餐", "care-2", "随心换2年版")
        ],
        1,
        299m,
        "上海市***路",
        new DateTimeOffset(2026, 8, 8, 10, 0, 0, TimeSpan.FromHours(8)));
}
