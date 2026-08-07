namespace ScheduledOrderHelper.App.Browser;

internal static class ProductPriceRetry
{
    public static async Task<PageResult<ProductPriceResult>> ExecuteAsync(
        Func<CancellationToken, Task<PageResult<ProductPriceResult>>> read,
        int maxAttempts,
        Func<TimeSpan, CancellationToken, Task> delay,
        CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxAttempts, 1);

        PageResult<ProductPriceResult>? lastResult = null;
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            lastResult = await read(cancellationToken);
            if (lastResult.Ok ||
                lastResult.Error?.Kind != PageFailureKind.Ambiguous ||
                attempt == maxAttempts)
            {
                return lastResult;
            }

            await delay(TimeSpan.FromMilliseconds(250), cancellationToken);
        }

        return lastResult!;
    }
}
