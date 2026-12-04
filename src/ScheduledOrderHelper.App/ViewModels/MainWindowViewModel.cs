using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using ScheduledOrderHelper.App.Browser;
using ScheduledOrderHelper.App.Domain;
using ScheduledOrderHelper.App.Scheduling;
using ScheduledOrderHelper.App.Security;

namespace ScheduledOrderHelper.App.ViewModels;

public sealed class MainWindowViewModel : INotifyPropertyChanged
{
    private readonly IClock _clock;
    private readonly TimeZoneInfo _timeZone;
    private string _productUrl = string.Empty;
    private string _productId = string.Empty;
    private string _productTitle = string.Empty;
    private SkuOption? _selectedSku;
    private string _quantityText = "1";
    private string _scheduledAtText = string.Empty;
    private string _maximumAmountText = string.Empty;
    private string _addressSummary = string.Empty;
    private decimal? _baselineUnitPrice;
    private decimal? _currentUnitPrice;
    private ProductPriceSource _priceSource = ProductPriceSource.DisplayedPriceFallback;
    private long _priceResolutionVersion;
    private string _priceResolutionError = string.Empty;
    private bool _combinationPriceFallback;
    private bool _isStartingPrice;
    private bool _hasActiveTask;
    private bool _isWaitingForAddressLogin;
    private string _statusText = "请先在右侧登录淘宝，然后输入商品链接。";

    public MainWindowViewModel(IClock clock, TimeZoneInfo? timeZone = null)
    {
        _clock = clock;
        _timeZone = timeZone ?? TimeZoneInfo.Local;
        var initial = TimeZoneInfo.ConvertTime(_clock.UtcNow, _timeZone).DateTime.AddMinutes(5);
        _scheduledAtText = initial.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public event EventHandler<ProductPriceResolutionRequest>? PriceResolutionRequested;

    public ObservableCollection<SkuOption> SkuOptions { get; } = [];

    public ObservableCollection<ProductPropertyGroupViewModel> PropertyGroups { get; } = [];

    public ObservableCollection<string> AddressOptions { get; } = [];

    public bool HasDynamicProperties => PropertyGroups.Count > 0;

    public IReadOnlyList<ProductPropertySelection> SelectedPropertyPath => PropertyGroups
        .Select(group => group.ToSelection())
        .Where(selection => selection is not null)
        .Cast<ProductPropertySelection>()
        .ToArray();

    public string ProductUrl
    {
        get => _productUrl;
        set => SetField(ref _productUrl, value);
    }

    public string ProductId
    {
        get => _productId;
        set => SetField(ref _productId, value);
    }

    public string ProductTitle
    {
        get => _productTitle;
        set => SetField(ref _productTitle, value);
    }

    public SkuOption? SelectedSku
    {
        get => _selectedSku;
        set => SetField(ref _selectedSku, value);
    }

    public int Quantity
    {
        get => TryParseQuantity(out var value) ? value : 0;
        set => QuantityText = value.ToString(CultureInfo.InvariantCulture);
    }

    public string QuantityText
    {
        get => _quantityText;
        set
        {
            SetField(ref _quantityText, value);
            OnPropertyChanged(nameof(Quantity));
            OnPropertyChanged(nameof(QuantityError));
            RecalculateMaximumAmount();
        }
    }

    public string ScheduledAtText
    {
        get => _scheduledAtText;
        set
        {
            SetField(ref _scheduledAtText, value);
            OnPropertyChanged(nameof(ScheduledAtError));
            OnPropertyChanged(nameof(ScheduledLocalTime));
            OnPropertyChanged(nameof(ScheduledAtDisplay));
        }
    }

    public DateTime ScheduledLocalTime
    {
        get => DateTime.TryParseExact(
            ScheduledAtText.Trim(),
            "yyyy-MM-dd HH:mm:ss",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var value)
            ? value
            : default;
        set => ScheduledAtText = DateTime.SpecifyKind(value, DateTimeKind.Unspecified)
            .ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    }

    public string ScheduledAtDisplay => ScheduledAtText;

    public decimal MaximumAmount => TryParseMaximumAmount(out var value) ? value : 0;

    public string MaximumAmountText => _maximumAmountText;

    public ProductPriceSource PriceSource => _priceSource;

    public long BeginPriceResolution()
    {
        _priceResolutionError = string.Empty;
        _combinationPriceFallback = false;
        _isStartingPrice = false;
        OnPropertyChanged(nameof(MaximumAmountError));
        OnPropertyChanged(nameof(MaximumAmountHint));
        return ++_priceResolutionVersion;
    }

    public bool TryApplyResolvedPrice(
        long version,
        decimal unitPrice,
        ProductPriceSource source,
        bool isStartingPrice = false)
    {
        if (version != _priceResolutionVersion || unitPrice <= 0m)
        {
            return false;
        }

        _currentUnitPrice = unitPrice;
        _priceSource = source;
        _priceResolutionError = string.Empty;
        _combinationPriceFallback = false;
        _isStartingPrice = isStartingPrice;
        OnPropertyChanged(nameof(PriceSource));
        OnPropertyChanged(nameof(MaximumAmountHint));
        RecalculateMaximumAmount();
        return true;
    }

    public bool TryApplyPriceFailure(long version, string message)
    {
        if (version != _priceResolutionVersion)
        {
            return false;
        }

        if (_baselineUnitPrice is > 0m)
        {
            _currentUnitPrice = _baselineUnitPrice;
            _priceSource = ProductPriceSource.DisplayedPriceFallback;
            _priceResolutionError = string.Empty;
            _combinationPriceFallback = true;
            _isStartingPrice = false;
            StatusText = "组合价格无法确认，按商品展示价计算。";
            OnPropertyChanged(nameof(PriceSource));
            OnPropertyChanged(nameof(MaximumAmountHint));
            RecalculateMaximumAmount();
            OnPropertyChanged(nameof(MaximumAmountError));
            return true;
        }

        _currentUnitPrice = null;
        _priceResolutionError = message.Trim();
        _combinationPriceFallback = false;
        _isStartingPrice = false;
        StatusText = _priceResolutionError;
        RecalculateMaximumAmount();
        OnPropertyChanged(nameof(MaximumAmountError));
        return true;
    }

    public string QuantityError => TryParseQuantity(out _) ? string.Empty : "请输入大于 0 的整数。";

    public string MaximumAmountError => !string.IsNullOrWhiteSpace(_priceResolutionError)
        ? _priceResolutionError
        : TryParseMaximumAmount(out _) ? string.Empty : "无法计算有效的最高订单金额。";

    public string MaximumAmountHint => _combinationPriceFallback
        ? "组合价格无法确认，按商品展示价计算"
        : PriceSource == ProductPriceSource.ExactCombination && _isStartingPrice
            ? "按所选属性组合展示价（起）计算，确认订单金额不得超过此上限"
        : PriceSource == ProductPriceSource.ExactCombination
            ? "按所选属性组合价格计算"
            : "按当前展示价计算";

    public string ScheduledAtError => TryParseScheduledAt(out var value) && value > _clock.UtcNow
        ? string.Empty
        : "请选择有效的未来时间（yyyy-MM-dd HH:mm:ss）。";

    public string AddressSummary
    {
        get => _addressSummary;
        set => SetField(ref _addressSummary, value);
    }

    public void ApplyAddresses(IEnumerable<string> addresses)
    {
        AddressOptions.Clear();
        foreach (var address in addresses
                     .Select(value => value.Trim())
                     .Where(value => !string.IsNullOrWhiteSpace(value))
                     .Distinct(StringComparer.Ordinal))
        {
            AddressOptions.Add(address);
        }

        AddressSummary = AddressOptions.FirstOrDefault() ?? string.Empty;
        OnPropertyChanged(nameof(AddressOptions));
    }

    public bool HasActiveTask
    {
        get => _hasActiveTask;
        set => SetField(ref _hasActiveTask, value);
    }

    public bool IsWaitingForAddressLogin
    {
        get => _isWaitingForAddressLogin;
        set => SetField(ref _isWaitingForAddressLogin, value);
    }

    public string StatusText
    {
        get => _statusText;
        set => SetField(ref _statusText, value);
    }

    public string TimeZoneDisplay => _timeZone.DisplayName;

    public bool CanSave =>
        !HasActiveTask &&
        TaobaoUrlPolicy.TryNormalize(ProductUrl, out _, out _) &&
        HasCompleteProductSelection() &&
        TryParseQuantity(out _) &&
        TryParseScheduledAt(out var scheduledAt) &&
        scheduledAt > _clock.UtcNow &&
        TryParseMaximumAmount(out _) &&
        !string.IsNullOrWhiteSpace(AddressSummary);

    public void ApplyProduct(ProductPageState product)
    {
        _combinationPriceFallback = false;
        ProductId = product.ProductId;
        ProductTitle = product.Title;
        PropertyGroups.Clear();
        foreach (var group in product.PropertyGroups)
        {
            PropertyGroups.Add(new ProductPropertyGroupViewModel(group, OnPropertySelectionChanged));
        }

        SkuOptions.Clear();
        foreach (var sku in product.SkuOptions.Where(sku => !sku.Disabled))
        {
            SkuOptions.Add(sku);
        }

        SelectedSku = SkuOptions.SingleOrDefault(sku => sku.Selected);
        OnPropertyChanged(nameof(PropertyGroups));
        OnPropertyChanged(nameof(HasDynamicProperties));
        OnPropertyChanged(nameof(SelectedPropertyPath));
        OnPropertyChanged(nameof(CanSave));
        if (product.Price is > 0)
        {
            _baselineUnitPrice = product.Price.Value;
            _currentUnitPrice = product.Price.Value;
            _priceSource = ProductPriceSource.DisplayedPriceFallback;
            OnPropertyChanged(nameof(PriceSource));
            OnPropertyChanged(nameof(MaximumAmountHint));
            RecalculateMaximumAmount();
        }

        if (product.ParsedSaleTime is not null)
        {
            ScheduledLocalTime = TimeZoneInfo.ConvertTime(product.ParsedSaleTime.Value, _timeZone).DateTime;
        }
        StatusText = product.SoldOut ? "商品当前显示售罄。" : "商品信息已读取，请逐项确认。";
    }

    public OrderTask BuildTask()
    {
        if (!CanSave ||
            !TryParseScheduledAt(out var scheduledAt) ||
            !TryParseQuantity(out var quantity) ||
            !TryParseMaximumAmount(out var maximumAmount))
        {
            throw new InvalidOperationException("任务信息不完整或执行时间无效。");
        }

        if (!TaobaoUrlPolicy.TryNormalize(ProductUrl, out var link, out var error))
        {
            throw new InvalidOperationException(error);
        }

        var productId = string.IsNullOrWhiteSpace(ProductId) ? link!.ProductId : ProductId;
        if (HasDynamicProperties)
        {
            return OrderTask.Create(
                link!.Uri.AbsoluteUri,
                productId,
                SelectedPropertyPath,
                quantity,
                maximumAmount,
                AddressSummary.Trim(),
                scheduledAt);
        }

        return OrderTask.Create(
            link!.Uri.AbsoluteUri,
            productId,
            SelectedSku!.Id,
            SelectedSku.Text,
            quantity,
            maximumAmount,
            AddressSummary.Trim(),
            scheduledAt);
    }

    private bool HasCompleteProductSelection() => HasDynamicProperties
        ? PropertyGroups.All(group => group.SelectedOption is not null)
        : SelectedSku is { Disabled: false };

    private void OnPropertySelectionChanged()
    {
        OnPropertyChanged(nameof(SelectedPropertyPath));
        OnPropertyChanged(nameof(CanSave));
        var version = BeginPriceResolution();
        if (!HasCompleteProductSelection())
        {
            _currentUnitPrice = null;
            RecalculateMaximumAmount();
            return;
        }

        _currentUnitPrice = null;
        RecalculateMaximumAmount();
        PriceResolutionRequested?.Invoke(
            this,
            new ProductPriceResolutionRequest(
                version,
                ProductId,
                SelectedPropertyPath.ToArray(),
                HasDisabledOption: false));
    }

    private bool TryParseScheduledAt(out DateTimeOffset value)
    {
        value = default;
        if (!DateTime.TryParseExact(
                ScheduledAtText.Trim(),
                "yyyy-MM-dd HH:mm:ss",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var localTime))
        {
            return false;
        }

        return ScheduledTimeValue.TryConvert(localTime, _timeZone, out value);
    }

    private bool TryParseQuantity(out int value) =>
        int.TryParse(QuantityText.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out value) && value > 0;

    private bool TryParseMaximumAmount(out decimal value) =>
        (decimal.TryParse(MaximumAmountText.Trim(), NumberStyles.Number, CultureInfo.CurrentCulture, out value) ||
         decimal.TryParse(MaximumAmountText.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out value)) &&
        value > 0;

    private void RecalculateMaximumAmount()
    {
        if (_currentUnitPrice is not { } unitPrice ||
            !TryParseQuantity(out var quantity) ||
            !OrderAmountCalculation.TryCreate(unitPrice, quantity, out var amount))
        {
            SetMaximumAmountText(string.Empty);
            return;
        }

        SetMaximumAmountText(amount.ToString("0.##", CultureInfo.InvariantCulture));
    }

    private void SetMaximumAmountText(string value)
    {
        if (_maximumAmountText == value)
        {
            return;
        }

        _maximumAmountText = value;
        OnPropertyChanged(nameof(MaximumAmountText));
        OnPropertyChanged(nameof(MaximumAmount));
        OnPropertyChanged(nameof(MaximumAmountError));
        OnPropertyChanged(nameof(CanSave));
    }

    private void SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        OnPropertyChanged(propertyName);
        OnPropertyChanged(nameof(CanSave));
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
