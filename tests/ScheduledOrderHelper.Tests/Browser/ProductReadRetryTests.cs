using ScheduledOrderHelper.App.Browser;

namespace ScheduledOrderHelper.Tests.Browser;

public sealed class ProductReadRetryTests
{
    [Fact]
    public async Task ExecuteAsync_AmbiguousDomBecomesReady_RetriesUntilSuccess()
    {
        var attempts = 0;

        var result = await ProductReadRetry.ExecuteAsync(
            _ => Task.FromResult(++attempts < 3
                ? PageResult<ProductPageState>.Failure(PageFailureKind.Ambiguous, "DOM 尚未渲染")
                : PageResult<ProductPageState>.Success(new ProductPageState
                {
                    ProductId = "1046554919824",
                    Title = "测试商品"
                })),
            maxAttempts: 3,
            delay: (_, _) => Task.CompletedTask,
            CancellationToken.None);

        Assert.True(result.Ok);
        Assert.Equal(3, attempts);
    }

    [Fact]
    public async Task ExecuteAsync_NonAmbiguousFailure_DoesNotRetry()
    {
        var attempts = 0;

        var result = await ProductReadRetry.ExecuteAsync(
            _ =>
            {
                attempts++;
                return Task.FromResult(PageResult<ProductPageState>.Failure(
                    PageFailureKind.LoginRequired,
                    "请登录"));
            },
            maxAttempts: 20,
            delay: (_, _) => Task.CompletedTask,
            CancellationToken.None);

        Assert.False(result.Ok);
        Assert.Equal(1, attempts);
    }
}
