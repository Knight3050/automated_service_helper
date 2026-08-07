using ScheduledOrderHelper.App.Browser;
using ScheduledOrderHelper.App.Services;
using ScheduledOrderHelper.Tests.Fakes;

namespace ScheduledOrderHelper.Tests.Services;

public sealed class ProductSetupWorkflowTests
{
    private static readonly Uri ProductUri = new(
        "https://detail.tmall.com/item.htm?id=1046554919824");

    [Fact]
    public async Task RunAsync_ReadsProductThenDefaultAddressAndReturnsToStableProductPage()
    {
        var browser = new FakeBrowserSession([], [])
        {
            DefaultProductState = Product(),
            DefaultAddressResult = PageResult<DefaultAddressState>.Success(
                new DefaultAddressState("张** / 138****0000 / 上海市***路"))
        };
        var workflow = new ProductSetupWorkflow(browser);

        var result = await workflow.RunAsync(ProductUri, CancellationToken.None);

        Assert.True(result.Ok, result.Error?.Message);
        Assert.Equal(
        [
            ProductUri,
            ProductSetupWorkflow.DefaultAddressUri,
            ProductUri
        ], browser.NavigationHistory);
        Assert.Equal("张** / 138****0000 / 上海市***路", result.Data!.DefaultAddress);
        Assert.Null(result.Data.AddressWarning);
    }

    [Fact]
    public async Task RunAsync_AddressReadFails_ReturnsProductWithManualEntryWarning()
    {
        var browser = new FakeBrowserSession([], [])
        {
            DefaultProductState = Product(),
            DefaultAddressResult = PageResult<DefaultAddressState>.Failure(
                PageFailureKind.Ambiguous,
                "无法唯一确认登录账号的默认收货地址。")
        };
        var workflow = new ProductSetupWorkflow(browser);

        var result = await workflow.RunAsync(ProductUri, CancellationToken.None);

        Assert.True(result.Ok, result.Error?.Message);
        Assert.Null(result.Data!.DefaultAddress);
        Assert.Contains("手动填写", result.Data.AddressWarning);
        Assert.Equal(ProductUri, browser.NavigationHistory[^1]);
    }

    [Fact]
    public async Task RunAsync_ReturnNavigationFails_KeepsProductAndReportsWarning()
    {
        var browser = new FakeBrowserSession([], [])
        {
            DefaultProductState = Product()
        };
        browser.NavigationFailures.Add(3);
        var workflow = new ProductSetupWorkflow(browser);

        var result = await workflow.RunAsync(ProductUri, CancellationToken.None);

        Assert.True(result.Ok, result.Error?.Message);
        Assert.Equal("1046554919824", result.Data!.Product.ProductId);
        Assert.Contains("返回商品页失败", result.Data.AddressWarning);
    }

    private static ProductPageState Product() => new()
    {
        ProductId = "1046554919824",
        Title = "测试商品",
        Price = 299m,
        SkuOptions = [new SkuOption("sku-red", "红色", false, true)]
    };
}
