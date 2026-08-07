using ScheduledOrderHelper.App.Browser;

namespace ScheduledOrderHelper.App.Services;

public sealed record ProductSetupResult(
    ProductPageState Product,
    string? DefaultAddress,
    string? AddressWarning);

public sealed class ProductSetupWorkflow
{
    public static Uri DefaultAddressUri { get; } = new(
        "https://member1.taobao.com/member/fresh/deliver_address.htm");

    private readonly IBrowserSession _browser;

    public ProductSetupWorkflow(IBrowserSession browser)
    {
        _browser = browser;
    }

    public async Task<PageResult<ProductSetupResult>> RunAsync(
        Uri productUri,
        CancellationToken cancellationToken)
    {
        ProductPageState product;
        try
        {
            await _browser.NavigateAsync(productUri, cancellationToken);
            var productResult = await _browser.ReadProductAsync(cancellationToken);
            if (!productResult.Ok)
            {
                return PageResult<ProductSetupResult>.Failure(
                    productResult.Error!.Kind,
                    productResult.Error.Message);
            }

            product = productResult.Data!;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return PageResult<ProductSetupResult>.Failure(
                PageFailureKind.Navigation,
                $"读取商品页失败：{exception.Message}");
        }

        string? defaultAddress = null;
        string? warning = null;
        try
        {
            await _browser.NavigateAsync(DefaultAddressUri, cancellationToken);
            var addressResult = await _browser.ReadDefaultAddressAsync(cancellationToken);
            if (addressResult.Ok)
            {
                defaultAddress = addressResult.Data!.Summary.Trim();
            }
            else
            {
                warning = $"{addressResult.Error!.Message} 请手动填写收货地址摘要。";
            }
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            warning = $"默认地址读取失败（{exception.Message}），请手动填写收货地址摘要。";
        }
        finally
        {
            try
            {
                await _browser.NavigateAsync(productUri, cancellationToken);
                var stableProduct = await _browser.ReadProductAsync(cancellationToken);
                if (stableProduct.Ok)
                {
                    product = stableProduct.Data!;
                }
                else
                {
                    warning = AppendWarning(warning, "返回商品页失败，请重新读取商品后再确认价格。");
                }
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                warning = AppendWarning(warning, "返回商品页失败，请重新读取商品后再确认价格。");
            }
        }

        return PageResult<ProductSetupResult>.Success(
            new ProductSetupResult(product, defaultAddress, warning));
    }

    private static string AppendWarning(string? current, string next) =>
        string.IsNullOrWhiteSpace(current) ? next : $"{current} {next}";
}
