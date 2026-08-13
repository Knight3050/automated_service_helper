using ScheduledOrderHelper.App.Browser;
using ScheduledOrderHelper.App.ViewModels;

namespace ScheduledOrderHelper.App.Services;

public sealed class ProductPriceCoordinator : IDisposable
{
    private readonly IBrowserSession _browser;
    private readonly MainWindowViewModel _viewModel;
    private readonly object _sync = new();
    private CancellationTokenSource? _pending;

    public ProductPriceCoordinator(IBrowserSession browser, MainWindowViewModel viewModel)
    {
        _browser = browser;
        _viewModel = viewModel;
    }

    public async Task ResolveAsync(
        ProductPriceResolutionRequest request,
        CancellationToken cancellationToken)
    {
        CancellationTokenSource current;
        lock (_sync)
        {
            _pending?.Cancel();
            _pending?.Dispose();
            _pending = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            current = _pending;
        }

        try
        {
            var result = await _browser.ResolveProductPriceAsync(
                new ProductPriceRequest(request.ProductId, request.PropertySelections),
                current.Token);
            if (!result.Ok)
            {
                _viewModel.TryApplyPriceFailure(
                    request.Version,
                    result.Error?.Message ?? "无法确认所选属性组合的单价。");
                return;
            }

            if (!result.Data!.SelectedProperties.SequenceEqual(request.PropertySelections))
            {
                _viewModel.TryApplyPriceFailure(
                    request.Version,
                    "商品页确认的属性路径与当前选择不一致。");
                return;
            }

            _viewModel.TryApplyResolvedPrice(
                request.Version,
                result.Data.UnitPrice,
                ProductPriceSource.ExactCombination,
                result.Data.IsStartingPrice);
        }
        catch (OperationCanceledException) when (current.IsCancellationRequested)
        {
        }
        catch (Exception) when (!current.IsCancellationRequested)
        {
            _viewModel.TryApplyPriceFailure(
                request.Version,
                "组合价格读取失败，请重新选择商品属性。");
        }
        finally
        {
            lock (_sync)
            {
                if (ReferenceEquals(_pending, current))
                {
                    _pending = null;
                }
            }

            current.Dispose();
        }
    }

    public void Cancel()
    {
        lock (_sync)
        {
            _pending?.Cancel();
            _pending?.Dispose();
            _pending = null;
        }
    }

    public void Dispose() => Cancel();
}
