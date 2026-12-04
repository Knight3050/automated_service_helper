using ScheduledOrderHelper.App.Browser;
using ScheduledOrderHelper.App.Domain;

namespace ScheduledOrderHelper.Tests.Fakes;

internal sealed class FakeBrowserSession : IBrowserSession
{
    private readonly Queue<SubmitResult> _submits;
    private readonly Queue<IReadOnlyList<PendingOrder>> _orders;
    private IReadOnlyList<PendingOrder> _lastOrders = [];

    public FakeBrowserSession(
        IEnumerable<SubmitResult> submits,
        IEnumerable<IReadOnlyList<PendingOrder>> orders)
    {
        _submits = new Queue<SubmitResult>(submits);
        _orders = new Queue<IReadOnlyList<PendingOrder>>(orders);
    }

    public int SubmitCalls { get; private set; }

    public int PurchaseCalls { get; private set; }

    public Queue<PageResult<PurchaseStartResult>> PurchaseResults { get; } = new();

    public Queue<ProductPageState> ProductStates { get; } = new();

    public ProductPageState? DefaultProductState { get; set; }

    public int NavigationCalls { get; private set; }

    public IList<Uri> NavigationHistory { get; } = new List<Uri>();

    public ISet<int> NavigationFailures { get; } = new HashSet<int>();

    public bool ThrowOnLoginCheck { get; set; }

    public PageError? SubmitPageFailure { get; set; }

    public Func<ProductPriceRequest, CancellationToken, Task<PageResult<ProductPriceResult>>>? ProductPriceResolver { get; set; }

    public PageResult<DefaultAddressState> DefaultAddressResult { get; set; } =
        PageResult<DefaultAddressState>.Success(new DefaultAddressState("张** / 138****0000 / 上海市***路"));

    public Queue<PageResult<DefaultAddressState>> DefaultAddressResults { get; } = new();

    public int AddressReadCalls { get; private set; }

    public Task InitializeAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task NavigateAsync(Uri uri, CancellationToken cancellationToken)
    {
        NavigationCalls++;
        NavigationHistory.Add(uri);
        return NavigationFailures.Contains(NavigationCalls)
            ? Task.FromException(new InvalidOperationException("simulated navigation failure"))
            : Task.CompletedTask;
    }

    public Task<bool> IsLoggedInAsync(CancellationToken cancellationToken) => ThrowOnLoginCheck
        ? Task.FromException<bool>(new InvalidOperationException("simulated script failure"))
        : Task.FromResult(true);

    public Task<PageResult<ProductPageState>> ReadProductAsync(CancellationToken cancellationToken)
    {
        var product = ProductStates.Count > 0
            ? ProductStates.Dequeue()
            : DefaultProductState ?? new ProductPageState
        {
            ProductId = "1046554919824",
            Title = "测试商品",
            Price = 299m,
            SoldOut = false,
            SkuOptions = [new SkuOption("sku-red", "红色", Disabled: false, Selected: true)],
            SelectedSkuId = "sku-red",
            Ambiguous = false
        };
        return Task.FromResult(PageResult<ProductPageState>.Success(product));
    }

    public Task<PageResult<ProductPriceResult>> ResolveProductPriceAsync(
        ProductPriceRequest request,
        CancellationToken cancellationToken) => ProductPriceResolver is not null
            ? ProductPriceResolver(request, cancellationToken)
            : Task.FromResult(
                PageResult<ProductPriceResult>.Success(
                    new ProductPriceResult(299m, request.PropertySelections)));

    public Task<PageResult<DefaultAddressState>> ReadDefaultAddressAsync(
        CancellationToken cancellationToken)
    {
        AddressReadCalls++;
        return Task.FromResult(
            DefaultAddressResults.Count > 0
                ? DefaultAddressResults.Dequeue()
                : DefaultAddressResult);
    }

    public Task<PageResult<PurchaseStartResult>> BeginPurchaseAsync(
        OrderTask task,
        CancellationToken cancellationToken)
    {
        PurchaseCalls++;
        if (PurchaseResults.Count > 0)
        {
            return Task.FromResult(PurchaseResults.Dequeue());
        }

        return Task.FromResult(
            PageResult<PurchaseStartResult>.Success(new PurchaseStartResult(true, task.SkuId, task.Quantity)
            {
                SelectedProperties = task.PropertySelections
            }));
    }

    public Task<PageResult<CheckoutState>> PrepareCheckoutAsync(
        OrderTask task,
        CancellationToken cancellationToken) => Task.FromResult(
            PageResult<CheckoutState>.Success(new CheckoutState
            {
                ProductId = task.ProductId,
                SkuText = task.SkuText,
                Quantity = task.Quantity,
                Amount = 299m,
                AddressSummary = task.AddressSummary,
                CanSubmit = true,
                Ambiguous = false
            }));

    public Task<PageResult<SubmitResult>> SubmitOnceAsync(CancellationToken cancellationToken)
    {
        SubmitCalls++;
        if (SubmitPageFailure is not null)
        {
            var failure = SubmitPageFailure;
            SubmitPageFailure = null;
            return Task.FromResult(PageResult<SubmitResult>.Failure(failure.Kind, failure.Message));
        }

        var result = _submits.Count > 0
            ? _submits.Dequeue()
            : new SubmitResult(true, false, PageFailureKind.None, "accepted");
        return Task.FromResult(PageResult<SubmitResult>.Success(result));
    }

    public Task<PageResult<IReadOnlyList<PendingOrder>>> ReadPendingOrdersAsync(
        CancellationToken cancellationToken)
    {
        if (_orders.Count > 0)
        {
            _lastOrders = _orders.Dequeue();
        }

        return Task.FromResult(PageResult<IReadOnlyList<PendingOrder>>.Success(_lastOrders));
    }
}
