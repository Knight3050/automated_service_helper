using ScheduledOrderHelper.App.Browser;

namespace ScheduledOrderHelper.Tests.Browser;

public sealed class ProductPriceRetryTests
{
    [Fact]
    public async Task ExecuteAsync_ReactSelectionSettlesAcrossAttempts_ReturnsConfirmedPrice()
    {
        var attempts = 0;
        var expected = new ProductPriceResult(
            399m,
            [new ProductPropertySelection("color", "颜色分类", "vlog", "Vlog套装")]);

        var result = await ProductPriceRetry.ExecuteAsync(
            _ => Task.FromResult(++attempts < 3
                ? PageResult<ProductPriceResult>.Failure(
                    PageFailureKind.Ambiguous,
                    "选择属性后页面没有唯一选中价格请求选项。")
                : PageResult<ProductPriceResult>.Success(expected)),
            maxAttempts: 3,
            delay: (_, _) => Task.CompletedTask,
            CancellationToken.None);

        Assert.True(result.Ok);
        Assert.Equal(expected, result.Data);
        Assert.Equal(3, attempts);
    }

    [Fact]
    public async Task ExecuteAsync_LoginFailure_DoesNotRetry()
    {
        var attempts = 0;

        var result = await ProductPriceRetry.ExecuteAsync(
            _ =>
            {
                attempts++;
                return Task.FromResult(PageResult<ProductPriceResult>.Failure(
                    PageFailureKind.LoginRequired,
                    "请登录"));
            },
            maxAttempts: 12,
            delay: (_, _) => Task.CompletedTask,
            CancellationToken.None);

        Assert.False(result.Ok);
        Assert.Equal(1, attempts);
    }
}
