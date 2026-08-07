using ScheduledOrderHelper.App.Browser;
using ScheduledOrderHelper.App.Services;
using ScheduledOrderHelper.App.ViewModels;
using ScheduledOrderHelper.Tests.Fakes;

namespace ScheduledOrderHelper.Tests.Services;

public sealed class ProductPriceCoordinatorTests
{
    [Fact]
    public async Task ResolveAsync_NewerSelectionSupersedesOlderPriceResult()
    {
        var viewModel = CreateViewModel();
        var firstCompletion = new TaskCompletionSource<PageResult<ProductPriceResult>>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var secondCompletion = new TaskCompletionSource<PageResult<ProductPriceResult>>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        var browser = new FakeBrowserSession([], [])
        {
            ProductPriceResolver = (_, token) =>
            {
                var completion = ++calls == 1 ? firstCompletion : secondCompletion;
                return completion.Task.WaitAsync(token);
            }
        };
        using var coordinator = new ProductPriceCoordinator(browser, viewModel);
        var firstVersion = viewModel.BeginPriceResolution();
        var secondVersion = viewModel.BeginPriceResolution();
        var firstRequest = Request(firstVersion, "vlog");
        var secondRequest = Request(secondVersion, "standard");

        var first = coordinator.ResolveAsync(firstRequest, CancellationToken.None);
        var second = coordinator.ResolveAsync(secondRequest, CancellationToken.None);
        secondCompletion.SetResult(PageResult<ProductPriceResult>.Success(
            new ProductPriceResult(399m, secondRequest.PropertySelections)));
        await second;
        firstCompletion.TrySetResult(PageResult<ProductPriceResult>.Success(
            new ProductPriceResult(299m, firstRequest.PropertySelections)));
        await first;

        Assert.Equal(399m, viewModel.MaximumAmount);
        Assert.Equal(ProductPriceSource.ExactCombination, viewModel.PriceSource);
    }

    [Fact]
    public async Task ResolveAsync_CurrentAmbiguousResultClearsAmountAndExposesError()
    {
        var viewModel = CreateViewModel();
        var browser = new FakeBrowserSession([], [])
        {
            ProductPriceResolver = (_, _) => Task.FromResult(
                PageResult<ProductPriceResult>.Failure(
                    PageFailureKind.Ambiguous,
                    "无法唯一确认所选属性组合的单价。"))
        };
        using var coordinator = new ProductPriceCoordinator(browser, viewModel);
        var request = Request(viewModel.BeginPriceResolution(), "vlog");

        await coordinator.ResolveAsync(request, CancellationToken.None);

        Assert.Equal(string.Empty, viewModel.MaximumAmountText);
        Assert.Equal("无法唯一确认所选属性组合的单价。", viewModel.MaximumAmountError);
        Assert.Equal(viewModel.MaximumAmountError, viewModel.StatusText);
        Assert.False(viewModel.CanSave);
    }

    [Fact]
    public async Task ResolveAsync_BrowserThrows_ClearsAmountWithoutPropagatingException()
    {
        var viewModel = CreateViewModel();
        var browser = new FakeBrowserSession([], [])
        {
            ProductPriceResolver = (_, _) => Task.FromException<PageResult<ProductPriceResult>>(
                new InvalidOperationException("simulated navigation race"))
        };
        using var coordinator = new ProductPriceCoordinator(browser, viewModel);
        var request = Request(viewModel.BeginPriceResolution(), "vlog");

        await coordinator.ResolveAsync(request, CancellationToken.None);

        Assert.Equal(string.Empty, viewModel.MaximumAmountText);
        Assert.Equal("组合价格读取失败，请重新选择商品属性。", viewModel.MaximumAmountError);
    }

    private static MainWindowViewModel CreateViewModel()
    {
        var viewModel = new MainWindowViewModel(
            new FakeClock(new DateTimeOffset(2026, 8, 8, 1, 0, 0, TimeSpan.Zero)),
            TimeZoneInfo.FindSystemTimeZoneById("China Standard Time"));
        viewModel.ApplyProduct(new ProductPageState
        {
            ProductId = "1046554919824",
            Title = "测试商品",
            Price = 199m,
            SkuOptions = [new SkuOption("sku", "测试规格", false, true)]
        });
        return viewModel;
    }

    private static ProductPriceResolutionRequest Request(long version, string optionId) => new(
        version,
        "1046554919824",
        [new ProductPropertySelection("color", "颜色分类", optionId, optionId)],
        HasDisabledOption: false);
}
