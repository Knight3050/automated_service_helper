using ScheduledOrderHelper.App.Browser;
using ScheduledOrderHelper.App.Services;

namespace ScheduledOrderHelper.Tests.Services;

public sealed class AddressLoginWaitPolicyTests
{
    [Fact]
    public async Task ExecuteAsync_LoginThenAddress_ReturnsAddressAndPromptsOnce()
    {
        var results = new Queue<PageResult<DefaultAddressState>>(
        [
            LoginRequired(),
            PageResult<DefaultAddressState>.Success(new DefaultAddressState("张** / 138****0000 / 上海市***路"))
        ]);
        var prompts = 0;

        var result = await AddressLoginWaitPolicy.ExecuteAsync(
            _ => Task.FromResult(results.Dequeue()),
            maxAttempts: 3,
            (_, _) => Task.CompletedTask,
            () => prompts++,
            CancellationToken.None,
            CancellationToken.None);

        Assert.True(result.Ok, result.Error?.Message);
        Assert.Equal("张** / 138****0000 / 上海市***路", result.Data!.Summary);
        Assert.Equal(1, prompts);
    }

    [Fact]
    public async Task ExecuteAsync_NonLoginFailureReturnsImmediately()
    {
        var reads = 0;
        var expected = PageResult<DefaultAddressState>.Failure(PageFailureKind.Ambiguous, "无法确认地址。");

        var result = await AddressLoginWaitPolicy.ExecuteAsync(
            _ => { reads++; return Task.FromResult(expected); },
            3,
            (_, _) => Task.CompletedTask,
            () => { },
            CancellationToken.None,
            CancellationToken.None);

        Assert.Same(expected, result);
        Assert.Equal(1, reads);
    }

    [Fact]
    public async Task ExecuteAsync_LoginNeverCompletesReturnsTimeoutAfterMaximumAttempts()
    {
        var reads = 0;

        var result = await AddressLoginWaitPolicy.ExecuteAsync(
            _ => { reads++; return Task.FromResult(LoginRequired()); },
            3,
            (_, _) => Task.CompletedTask,
            () => { },
            CancellationToken.None,
            CancellationToken.None);

        Assert.False(result.Ok);
        Assert.Equal(PageFailureKind.LoginRequired, result.Error!.Kind);
        Assert.Contains("3 分钟", result.Error.Message);
        Assert.Equal(3, reads);
    }

    [Fact]
    public async Task ExecuteAsync_SkipReturnsManualFallbackWithoutReading()
    {
        using var skip = new CancellationTokenSource();
        skip.Cancel();
        var reads = 0;

        var result = await AddressLoginWaitPolicy.ExecuteAsync(
            _ => { reads++; return Task.FromResult(LoginRequired()); },
            3,
            (_, _) => Task.CompletedTask,
            () => { },
            skip.Token,
            CancellationToken.None);

        Assert.False(result.Ok);
        Assert.Equal(PageFailureKind.LoginRequired, result.Error!.Kind);
        Assert.Contains("已跳过", result.Error.Message);
        Assert.Equal(0, reads);
    }

    [Fact]
    public async Task ExecuteAsync_OperationCancellationPropagates()
    {
        using var operation = new CancellationTokenSource();
        operation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            AddressLoginWaitPolicy.ExecuteAsync(
                _ => Task.FromResult(LoginRequired()),
                3,
                (_, _) => Task.CompletedTask,
                () => { },
                CancellationToken.None,
                operation.Token));
    }

    private static PageResult<DefaultAddressState> LoginRequired() =>
        PageResult<DefaultAddressState>.Failure(PageFailureKind.LoginRequired, "请在右侧完成地址页登录。");
}
