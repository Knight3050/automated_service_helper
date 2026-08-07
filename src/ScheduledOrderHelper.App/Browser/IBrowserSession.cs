using ScheduledOrderHelper.App.Domain;

namespace ScheduledOrderHelper.App.Browser;

public interface IBrowserSession
{
    Task InitializeAsync(CancellationToken cancellationToken);

    Task NavigateAsync(Uri uri, CancellationToken cancellationToken);

    Task<bool> IsLoggedInAsync(CancellationToken cancellationToken);

    Task<PageResult<ProductPageState>> ReadProductAsync(CancellationToken cancellationToken);

    Task<PageResult<ProductPriceResult>> ResolveProductPriceAsync(
        ProductPriceRequest request,
        CancellationToken cancellationToken);

    Task<PageResult<DefaultAddressState>> ReadDefaultAddressAsync(CancellationToken cancellationToken);

    Task<PageResult<PurchaseStartResult>> BeginPurchaseAsync(OrderTask task, CancellationToken cancellationToken);

    Task<PageResult<CheckoutState>> PrepareCheckoutAsync(OrderTask task, CancellationToken cancellationToken);

    Task<PageResult<SubmitResult>> SubmitOnceAsync(CancellationToken cancellationToken);

    Task<PageResult<IReadOnlyList<PendingOrder>>> ReadPendingOrdersAsync(CancellationToken cancellationToken);
}

public static class BrowserNavigationPolicy
{
    public static bool IsAllowedTopLevelUri(Uri uri)
    {
        if (!uri.IsAbsoluteUri ||
            !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
            !uri.IsDefaultPort)
        {
            return false;
        }

        return IsDomainOrSubdomain(uri.Host, "taobao.com") ||
               IsDomainOrSubdomain(uri.Host, "tmall.com");
    }

    private static bool IsDomainOrSubdomain(string host, string root) =>
        host.Equals(root, StringComparison.OrdinalIgnoreCase) ||
        host.EndsWith('.' + root, StringComparison.OrdinalIgnoreCase);
}
