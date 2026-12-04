using ScheduledOrderHelper.App.Browser;
using ScheduledOrderHelper.App.Services;
using ScheduledOrderHelper.Tests.Fakes;

namespace ScheduledOrderHelper.Tests.Services;

public sealed class ProductSetupWorkflowTests
{
    private static readonly Uri ProductUri = new(
        "https://detail.tmall.com/item.htm?id=1046554919824");

    [Fact]
    public void DefaultAddressUri_UsesReceiverAddressPcPage()
    {
        Assert.Equal(
            "https://i.taobao.com/my_itaobao/receiver-address-pc",
            ProductSetupWorkflow.DefaultAddressUri.AbsoluteUri);
    }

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
    public async Task RunAsync_ReturnsEntireAddressListInPageOrder()
    {
        var browser = new FakeBrowserSession([], [])
        {
            DefaultProductState = Product(),
            DefaultAddressResult = PageResult<DefaultAddressState>.Success(
                new DefaultAddressState("张** / 138****0000 / 上海市***路")
                {
                    Addresses =
                    [
                        "张** / 138****0000 / 上海市***路",
                        "李** / 139****1111 / 北京市***街"
                    ]
                })
        };
        var workflow = new ProductSetupWorkflow(browser);

        var result = await workflow.RunAsync(ProductUri, CancellationToken.None);

        Assert.True(result.Ok, result.Error?.Message);
        Assert.Equal(2, result.Data!.Addresses.Count);
        Assert.Equal("张** / 138****0000 / 上海市***路", result.Data.Addresses[0]);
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

    [Fact]
    public async Task RunAsync_AddressLoginThenSuccessWaitsAndReturnsAddress()
    {
        var browser = new FakeBrowserSession([], []) { DefaultProductState = Product() };
        browser.DefaultAddressResults.Enqueue(PageResult<DefaultAddressState>.Failure(
            PageFailureKind.LoginRequired,
            "请在右侧完成地址页登录。"));
        browser.DefaultAddressResults.Enqueue(PageResult<DefaultAddressState>.Success(
            new DefaultAddressState("张** / 138****0000 / 上海市***路")));
        var progress = new CapturingProgress();
        var workflow = new ProductSetupWorkflow(browser, 3, (_, _) => Task.CompletedTask);

        var result = await workflow.RunAsync(
            ProductUri,
            progress,
            CancellationToken.None,
            CancellationToken.None);

        Assert.True(result.Ok, result.Error?.Message);
        Assert.Equal("张** / 138****0000 / 上海市***路", result.Data!.DefaultAddress);
        Assert.Contains(progress.Values, value => value.WaitingForAddressLogin);
        Assert.False(progress.Values[^1].WaitingForAddressLogin);
        Assert.Equal(ProductUri, browser.NavigationHistory[^1]);
        Assert.Equal(0, browser.PurchaseCalls);
        Assert.Equal(0, browser.SubmitCalls);
    }

    [Fact]
    public async Task RunAsync_AddressLoginTimesOutReturnsManualFallback()
    {
        var browser = new FakeBrowserSession([], []) { DefaultProductState = Product() };
        browser.DefaultAddressResult = PageResult<DefaultAddressState>.Failure(
            PageFailureKind.LoginRequired,
            "请在右侧完成地址页登录。");
        var workflow = new ProductSetupWorkflow(browser, 3, (_, _) => Task.CompletedTask);

        var result = await workflow.RunAsync(
            ProductUri,
            null,
            CancellationToken.None,
            CancellationToken.None);

        Assert.True(result.Ok, result.Error?.Message);
        Assert.Null(result.Data!.DefaultAddress);
        Assert.Contains("手动填写", result.Data.AddressWarning);
        Assert.Equal(3, browser.AddressReadCalls);
        Assert.Equal(ProductUri, browser.NavigationHistory[^1]);
    }

    [Fact]
    public async Task RunAsync_AddressLoginSkipReturnsManualFallbackAndProductPage()
    {
        var browser = new FakeBrowserSession([], []) { DefaultProductState = Product() };
        using var skip = new CancellationTokenSource();
        skip.Cancel();
        var workflow = new ProductSetupWorkflow(browser, 3, (_, _) => Task.CompletedTask);

        var result = await workflow.RunAsync(ProductUri, null, skip.Token, CancellationToken.None);

        Assert.True(result.Ok, result.Error?.Message);
        Assert.Contains("已跳过", result.Data!.AddressWarning);
        Assert.Equal(0, browser.AddressReadCalls);
        Assert.Equal(ProductUri, browser.NavigationHistory[^1]);
    }

    private static ProductPageState Product() => new()
    {
        ProductId = "1046554919824",
        Title = "测试商品",
        Price = 299m,
        SkuOptions = [new SkuOption("sku-red", "红色", false, true)]
    };

    private sealed class CapturingProgress : IProgress<ProductSetupProgress>
    {
        public List<ProductSetupProgress> Values { get; } = [];

        public void Report(ProductSetupProgress value) => Values.Add(value);
    }
}
