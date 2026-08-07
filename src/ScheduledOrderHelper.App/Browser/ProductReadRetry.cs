namespace ScheduledOrderHelper.App.Browser;

internal static class ProductReadRetry
{
    public static async Task<PageResult<ProductPageState>> ExecuteAsync(
        Func<CancellationToken, Task<PageResult<ProductPageState>>> read,
        int maxAttempts,
        Func<TimeSpan, CancellationToken, Task> delay,
        CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxAttempts, 1);

        PageResult<ProductPageState>? lastResult = null;
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            lastResult = await read(cancellationToken);
            if (lastResult.Ok || lastResult.Error?.Kind != PageFailureKind.Ambiguous || attempt == maxAttempts)
            {
                return lastResult;
            }

            await delay(TimeSpan.FromMilliseconds(500), cancellationToken);
        }

        return lastResult!;
    }
}
