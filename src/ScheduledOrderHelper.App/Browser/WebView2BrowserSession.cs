using System.Text.Json;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using ScheduledOrderHelper.App.Domain;

namespace ScheduledOrderHelper.App.Browser;

public sealed class WebView2BrowserSession : IBrowserSession
{
    private static readonly JsonSerializerOptions InputJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };
    private readonly WebView2 _webView;
    private readonly string _userDataDirectory;
    private readonly SemaphoreSlim _operationGate = new(1, 1);

    public WebView2BrowserSession(WebView2 webView, string userDataDirectory)
    {
        _webView = webView;
        _userDataDirectory = userDataDirectory;
    }

    public Task InitializeAsync(CancellationToken cancellationToken) => OnUiThreadAsync(async () =>
    {
        try
        {
            var environment = await CoreWebView2Environment.CreateAsync(
                browserExecutableFolder: null,
                userDataFolder: _userDataDirectory);
            await _webView.EnsureCoreWebView2Async(environment);
        }
        catch (WebView2RuntimeNotFoundException exception)
        {
            throw new WebViewRuntimeMissingException(exception);
        }

#if DEBUG
        _webView.CoreWebView2.Settings.AreDevToolsEnabled = true;
#else
        _webView.CoreWebView2.Settings.AreDevToolsEnabled = false;
#endif
        _webView.CoreWebView2.DownloadStarting += (_, args) => args.Cancel = true;
        _webView.CoreWebView2.NavigationStarting += (_, args) =>
        {
            if (!Uri.TryCreate(args.Uri, UriKind.Absolute, out var uri) ||
                !BrowserNavigationPolicy.IsAllowedTopLevelUri(uri))
            {
                args.Cancel = true;
            }
        };
        _webView.CoreWebView2.NewWindowRequested += (_, args) =>
        {
            args.Handled = true;
            if (Uri.TryCreate(args.Uri, UriKind.Absolute, out var uri) &&
                BrowserNavigationPolicy.IsAllowedTopLevelUri(uri))
            {
                _webView.CoreWebView2.Navigate(uri.AbsoluteUri);
            }
        };
    }, cancellationToken);

    public async Task NavigateAsync(Uri uri, CancellationToken cancellationToken)
    {
        if (!BrowserNavigationPolicy.IsAllowedTopLevelUri(uri))
        {
            throw new InvalidOperationException("Top-level browser navigation is restricted to Taobao and Tmall HTTPS pages.");
        }

        await _operationGate.WaitAsync(cancellationToken);
        try
        {
            await OnUiThreadAsync(async () =>
            {
                var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                ulong? currentNavigationId = null;
                void Started(object? sender, CoreWebView2NavigationStartingEventArgs args)
                {
                    currentNavigationId = args.NavigationId;
                }

                void Completed(object? sender, CoreWebView2NavigationCompletedEventArgs args)
                {
                    if (currentNavigationId is null || args.NavigationId != currentNavigationId)
                    {
                        return;
                    }

                    if (args.IsSuccess)
                    {
                        completion.TrySetResult();
                    }
                    else if (NavigationCompletionPolicy.ShouldWaitForFollowUp(args.WebErrorStatus))
                    {
                        currentNavigationId = null;
                    }
                    else
                    {
                        completion.TrySetException(new InvalidOperationException(
                            $"Browser navigation failed: {args.WebErrorStatus}."));
                    }
                }

                _webView.CoreWebView2.NavigationStarting += Started;
                _webView.CoreWebView2.NavigationCompleted += Completed;
                _webView.CoreWebView2.Navigate(uri.AbsoluteUri);
                using var registration = cancellationToken.Register(() =>
                {
                    _webView.CoreWebView2.NavigationStarting -= Started;
                    _webView.CoreWebView2.NavigationCompleted -= Completed;
                    completion.TrySetCanceled(cancellationToken);
                });
                try
                {
                    await completion.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
                }
                finally
                {
                    _webView.CoreWebView2.NavigationStarting -= Started;
                    _webView.CoreWebView2.NavigationCompleted -= Completed;
                }
            }, cancellationToken);
        }
        finally
        {
            _operationGate.Release();
        }
    }

    public async Task<bool> IsLoggedInAsync(CancellationToken cancellationToken)
    {
        var result = await ExecuteEmbeddedAsync<LoginState>("common.js", null, cancellationToken);
        return result.Ok && result.Data?.LoggedIn == true;
    }

    public Task<PageResult<ProductPageState>> ReadProductAsync(CancellationToken cancellationToken) =>
        ProductReadRetry.ExecuteAsync(
            token => ExecuteEmbeddedAsync<ProductPageState>("product-page.js", null, token),
            maxAttempts: 20,
            delay: Task.Delay,
            cancellationToken);

    public Task<PageResult<ProductPriceResult>> ResolveProductPriceAsync(
        ProductPriceRequest request,
        CancellationToken cancellationToken) => ProductPriceRetry.ExecuteAsync(
            token => ExecuteEmbeddedAsync<ProductPriceResult>(
                "product-page.js",
                new { action = "resolvePrice", request },
                token),
            maxAttempts: 12,
            delay: Task.Delay,
            cancellationToken);

    public Task<PageResult<DefaultAddressState>> ReadDefaultAddressAsync(
        CancellationToken cancellationToken) => ExecuteEmbeddedAsync<DefaultAddressState>(
            "address-page.js",
            null,
            cancellationToken);

    public async Task<PageResult<PurchaseStartResult>> BeginPurchaseAsync(
        OrderTask task,
        CancellationToken cancellationToken)
    {
        await _operationGate.WaitAsync(cancellationToken);
        try
        {
            var purchase = await ExecuteEmbeddedAsync<PurchaseStartResult>(
                "product-page.js",
                new { action = "beginPurchase", task },
                cancellationToken);
            if (!purchase.Ok)
            {
                return purchase;
            }

            if (purchase.Data?.Clicked != true)
            {
                return purchase;
            }

            var deadline = DateTimeOffset.UtcNow.AddSeconds(15);
            while (DateTimeOffset.UtcNow < deadline)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    var checkout = await ExecuteEmbeddedAsync<CheckoutState>(
                        "checkout-page.js",
                        new { action = "prepare", task },
                        cancellationToken);
                    if (checkout.Ok && CheckoutGuard.CanSubmit(checkout.Data!, task))
                    {
                        return purchase;
                    }
                }
                catch (Exception) when (!cancellationToken.IsCancellationRequested)
                {
                    // The document can be temporarily unavailable while WebView2 commits navigation.
                }

                await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken);
            }

            return PageResult<PurchaseStartResult>.Failure(
                PageFailureKind.Navigation,
                "点击立即购买后，确认订单页未在限定时间内准备完成。");
        }
        finally
        {
            _operationGate.Release();
        }
    }

    public Task<PageResult<CheckoutState>> PrepareCheckoutAsync(
        OrderTask task,
        CancellationToken cancellationToken) => ExecuteEmbeddedAsync<CheckoutState>(
            "checkout-page.js",
            new { action = "prepare", task },
            cancellationToken);

    public async Task<PageResult<SubmitResult>> SubmitOnceAsync(CancellationToken cancellationToken)
    {
        await _operationGate.WaitAsync(cancellationToken);
        ulong? submitNavigationId = null;
        var navigationStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var navigationCompleted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void Started(object? sender, CoreWebView2NavigationStartingEventArgs args)
        {
            submitNavigationId ??= args.NavigationId;
            navigationStarted.TrySetResult();
        }

        void Completed(object? sender, CoreWebView2NavigationCompletedEventArgs args)
        {
            if (submitNavigationId == args.NavigationId)
            {
                navigationCompleted.TrySetResult();
            }
        }

        try
        {
            await OnUiThreadAsync(() =>
            {
                _webView.CoreWebView2.NavigationStarting += Started;
                _webView.CoreWebView2.NavigationCompleted += Completed;
                return Task.CompletedTask;
            }, cancellationToken);

            var submitted = await ExecuteEmbeddedAsync<SubmitResult>(
                "checkout-page.js",
                new { action = "submit" },
                cancellationToken);
            if (!submitted.Ok)
            {
                return submitted;
            }

            var result = submitted;
            var deadline = DateTimeOffset.UtcNow.AddSeconds(5);
            while (DateTimeOffset.UtcNow < deadline)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    var observed = await ExecuteEmbeddedAsync<SubmitResult>(
                        "checkout-page.js",
                        new { action = "observe" },
                        cancellationToken);
                    if (!observed.Ok || observed.Data!.ExplicitFailure || observed.Data.ExplicitlyAccepted)
                    {
                        result = observed;
                        break;
                    }
                }
                catch (Exception) when (!cancellationToken.IsCancellationRequested)
                {
                    // A submit-triggered navigation may briefly make script execution unavailable.
                }

                await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken);
            }

            if (!navigationStarted.Task.IsCompleted)
            {
                await Task.WhenAny(
                    navigationStarted.Task,
                    Task.Delay(TimeSpan.FromSeconds(1), cancellationToken));
            }

            if (navigationStarted.Task.IsCompleted)
            {
                try
                {
                    await navigationCompleted.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
                }
                catch (TimeoutException)
                {
                    return PageResult<SubmitResult>.Failure(
                        PageFailureKind.Ambiguous,
                        "提交触发的页面跳转仍未完成，已停止自动操作以避免中断提交或重复下单。");
                }
            }

            return result;
        }
        finally
        {
            await OnUiThreadAsync(() =>
            {
                _webView.CoreWebView2.NavigationStarting -= Started;
                _webView.CoreWebView2.NavigationCompleted -= Completed;
                return Task.CompletedTask;
            }, CancellationToken.None);
            _operationGate.Release();
        }
    }

    public Task<PageResult<IReadOnlyList<PendingOrder>>> ReadPendingOrdersAsync(
        CancellationToken cancellationToken) => ExecuteEmbeddedAsync<IReadOnlyList<PendingOrder>>(
            "orders-page.js",
            null,
            cancellationToken);

    private Task<PageResult<T>> ExecuteEmbeddedAsync<T>(
        string fileName,
        object? input,
        CancellationToken cancellationToken) => OnUiThreadAsync(async () =>
    {
        var script = PageScriptRunner.LoadEmbeddedScript(fileName);
        var inputJson = JsonSerializer.Serialize(input, InputJsonOptions);
        return await PageScriptRunner.ExecuteAsync<T>(
            _webView,
            $"window.__scheduledOrderInput = {inputJson};\n{script}",
            cancellationToken);
    }, cancellationToken);

    private Task OnUiThreadAsync(Func<Task> action, CancellationToken cancellationToken)
    {
        if (_webView.Dispatcher.CheckAccess())
        {
            return action();
        }

        return _webView.Dispatcher
            .InvokeAsync(action, DispatcherPriority.Normal, cancellationToken)
            .Task
            .Unwrap();
    }

    private Task<T> OnUiThreadAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken)
    {
        if (_webView.Dispatcher.CheckAccess())
        {
            return action();
        }

        return _webView.Dispatcher
            .InvokeAsync(action, DispatcherPriority.Normal, cancellationToken)
            .Task
            .Unwrap();
    }
}
