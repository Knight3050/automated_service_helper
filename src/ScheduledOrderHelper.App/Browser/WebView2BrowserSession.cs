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

    public Task NavigateAsync(Uri uri, CancellationToken cancellationToken)
    {
        if (!BrowserNavigationPolicy.IsAllowedTopLevelUri(uri))
        {
            throw new InvalidOperationException("Top-level browser navigation is restricted to Taobao and Tmall HTTPS pages.");
        }

        return OnUiThreadAsync(async () =>
        {
            var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void Completed(object? sender, CoreWebView2NavigationCompletedEventArgs args)
            {
                _webView.NavigationCompleted -= Completed;
                if (args.IsSuccess)
                {
                    completion.TrySetResult();
                }
                else
                {
                    completion.TrySetException(new InvalidOperationException(
                        $"Browser navigation failed: {args.WebErrorStatus}."));
                }
            }

            _webView.NavigationCompleted += Completed;
            _webView.CoreWebView2.Navigate(uri.AbsoluteUri);
            using var registration = cancellationToken.Register(() =>
            {
                _webView.NavigationCompleted -= Completed;
                completion.TrySetCanceled(cancellationToken);
            });
            await completion.Task;
        }, cancellationToken);
    }

    public async Task<bool> IsLoggedInAsync(CancellationToken cancellationToken)
    {
        var result = await ExecuteEmbeddedAsync<LoginState>("common.js", null, cancellationToken);
        return result.Ok && result.Data?.LoggedIn == true;
    }

    public Task<PageResult<ProductPageState>> ReadProductAsync(CancellationToken cancellationToken) =>
        ExecuteEmbeddedAsync<ProductPageState>("product-page.js", null, cancellationToken);

    public Task<PageResult<PurchaseStartResult>> BeginPurchaseAsync(
        OrderTask task,
        CancellationToken cancellationToken) => ExecuteEmbeddedAsync<PurchaseStartResult>(
            "product-page.js",
            new { action = "beginPurchase", task },
            cancellationToken);

    public Task<PageResult<CheckoutState>> PrepareCheckoutAsync(
        OrderTask task,
        CancellationToken cancellationToken) => ExecuteEmbeddedAsync<CheckoutState>(
            "checkout-page.js",
            new { action = "prepare", task },
            cancellationToken);

    public Task<PageResult<SubmitResult>> SubmitOnceAsync(CancellationToken cancellationToken) =>
        ExecuteEmbeddedAsync<SubmitResult>(
            "checkout-page.js",
            new { action = "submit" },
            cancellationToken);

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
