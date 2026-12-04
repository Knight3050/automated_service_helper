using System.Text.Json.Serialization;

namespace ScheduledOrderHelper.App.Browser;

[JsonConverter(typeof(JsonStringEnumConverter<PageFailureKind>))]
public enum PageFailureKind
{
    None,
    Navigation,
    Network,
    LoginRequired,
    CaptchaRequired,
    SoldOut,
    RiskControl,
    Ambiguous,
    Unsupported,
    RuntimeMissing
}

public sealed record PageError(PageFailureKind Kind, string Message);

public sealed record PageResult<T>(bool Ok, T? Data, PageError? Error)
{
    public static PageResult<T> Success(T data) => new(true, data, null);

    public static PageResult<T> Failure(PageFailureKind kind, string message) =>
        new(false, default, new PageError(kind, message));
}

public sealed record SkuOption(string Id, string Text, bool Disabled, bool Selected);

public sealed record LoginState(bool LoggedIn);

public sealed record DefaultAddressState(string Summary)
{
    public IReadOnlyList<string> Addresses { get; init; } = [];
}

public sealed record PurchaseStartResult(bool Clicked, string SelectedSkuId, int Quantity)
{
    public IReadOnlyList<ProductPropertySelection> SelectedProperties { get; init; } = [];

    public string? WaitReason { get; init; }
}

public sealed class ProductPageState
{
    public required string ProductId { get; init; }

    public required string Title { get; init; }

    public decimal? Price { get; init; }

    public bool SoldOut { get; init; }

    public IReadOnlyList<SkuOption> SkuOptions { get; init; } = [];

    public IReadOnlyList<ProductPropertyGroup> PropertyGroups { get; init; } = [];

    public string? SelectedSkuId { get; init; }

    public string? SaleTimeText { get; init; }

    public DateTimeOffset? ParsedSaleTime { get; init; }

    public bool Ambiguous { get; init; }
}

public sealed class CheckoutState
{
    public required string ProductId { get; init; }

    public required string SkuText { get; init; }

    public int Quantity { get; init; }

    public decimal Amount { get; init; }

    public required string AddressSummary { get; init; }

    public bool CanSubmit { get; init; }

    public bool Ambiguous { get; init; }
}

public sealed record SubmitResult(
    bool ExplicitlyAccepted,
    bool ExplicitFailure,
    PageFailureKind FailureKind,
    string Message);

public sealed record PendingOrder(
    string OrderId,
    string ProductId,
    string? SkuId,
    string? SkuText,
    int? Quantity,
    decimal? Amount,
    DateTimeOffset? CreatedAt);

public sealed class PageContractException : Exception
{
    public PageContractException(string message)
        : base(message)
    {
    }

    public PageContractException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

public sealed class WebViewRuntimeMissingException : Exception
{
    public static Uri OfficialDownloadUri { get; } = new(
        "https://developer.microsoft.com/microsoft-edge/webview2/#download-section");

    public WebViewRuntimeMissingException(Exception innerException)
        : base("Microsoft Edge WebView2 Runtime is required.", innerException)
    {
    }
}
