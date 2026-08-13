using ScheduledOrderHelper.App.Browser;

namespace ScheduledOrderHelper.App.Services;

internal static class AddressLoginWaitPolicy
{
    public static async Task<PageResult<DefaultAddressState>> ExecuteAsync(
        Func<CancellationToken, Task<PageResult<DefaultAddressState>>> read,
        int maxAttempts,
        Func<TimeSpan, CancellationToken, Task> delay,
        Action onLoginRequired,
        CancellationToken skipToken,
        CancellationToken operationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxAttempts, 1);
        var prompted = false;

        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            operationToken.ThrowIfCancellationRequested();
            if (skipToken.IsCancellationRequested)
            {
                return Skipped();
            }

            var result = await read(operationToken);
            if (result.Ok || result.Error?.Kind != PageFailureKind.LoginRequired)
            {
                return result;
            }

            if (!prompted)
            {
                prompted = true;
                onLoginRequired();
            }

            if (attempt == maxAttempts)
            {
                break;
            }

            using var delayCancellation = CancellationTokenSource.CreateLinkedTokenSource(
                skipToken,
                operationToken);
            try
            {
                await delay(TimeSpan.FromSeconds(1), delayCancellation.Token);
            }
            catch (OperationCanceledException) when (
                skipToken.IsCancellationRequested && !operationToken.IsCancellationRequested)
            {
                return Skipped();
            }
        }

        return PageResult<DefaultAddressState>.Failure(
            PageFailureKind.LoginRequired,
            "等待地址页登录超过 3 分钟。");
    }

    private static PageResult<DefaultAddressState> Skipped() =>
        PageResult<DefaultAddressState>.Failure(
            PageFailureKind.LoginRequired,
            "已跳过第一条地址读取。");
}
