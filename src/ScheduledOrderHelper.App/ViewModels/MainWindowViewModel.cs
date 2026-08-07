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
    private bool _hasActiveTask;
    private string _statusText = "请先在右侧登录淘宝，然后输入商品链接。";

    public MainWindowViewModel(IClock clock, TimeZoneInfo? timeZone = null)
    {
        _clock = clock;
        _timeZone = timeZone ?? TimeZoneInfo.Local;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<SkuOption> SkuOptions { get; } = [];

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
        }
    }

    public string ScheduledAtText
    {
        get => _scheduledAtText;
        set
        {
            SetField(ref _scheduledAtText, value);
            OnPropertyChanged(nameof(ScheduledAtError));
        }
    }

    public decimal MaximumAmount
    {
        get => TryParseMaximumAmount(out var value) ? value : 0;
        set => MaximumAmountText = value.ToString("0.##", CultureInfo.InvariantCulture);
    }

    public string MaximumAmountText
    {
        get => _maximumAmountText;
        set
        {
            SetField(ref _maximumAmountText, value);
            OnPropertyChanged(nameof(MaximumAmount));
            OnPropertyChanged(nameof(MaximumAmountError));
        }
    }

    public string QuantityError => TryParseQuantity(out _) ? string.Empty : "请输入大于 0 的整数。";

    public string MaximumAmountError => TryParseMaximumAmount(out _) ? string.Empty : "请输入大于 0 的金额。";

    public string ScheduledAtError => TryParseScheduledAt(out var value) && value > _clock.UtcNow
        ? string.Empty
        : "请输入有效的未来时间（yyyy-MM-dd HH:mm）。";

    public string AddressSummary
    {
        get => _addressSummary;
        set => SetField(ref _addressSummary, value);
    }

    public bool HasActiveTask
    {
        get => _hasActiveTask;
        set => SetField(ref _hasActiveTask, value);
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
        SelectedSku is { Disabled: false } &&
        TryParseQuantity(out _) &&
        TryParseScheduledAt(out var scheduledAt) &&
        scheduledAt > _clock.UtcNow &&
        TryParseMaximumAmount(out _) &&
        !string.IsNullOrWhiteSpace(AddressSummary);

    public void ApplyProduct(ProductPageState product)
    {
        ProductId = product.ProductId;
        ProductTitle = product.Title;
        SkuOptions.Clear();
        foreach (var sku in product.SkuOptions)
        {
            SkuOptions.Add(sku);
        }

        SelectedSku = product.SkuOptions.SingleOrDefault(sku => sku.Selected && !sku.Disabled);
        if (product.Price is > 0)
        {
            MaximumAmount = product.Price.Value;
        }

        if (product.ParsedSaleTime is not null)
        {
            ScheduledAtText = TimeZoneInfo.ConvertTime(product.ParsedSaleTime.Value, _timeZone)
                .ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        }
        StatusText = product.SoldOut ? "商品当前显示售罄。" : "商品信息已读取，请逐项确认。";
    }

    public OrderTask BuildTask()
    {
        if (!CanSave ||
            SelectedSku is null ||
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

        return OrderTask.Create(
            link!.Uri.AbsoluteUri,
            string.IsNullOrWhiteSpace(ProductId) ? link.ProductId : ProductId,
            SelectedSku.Id,
            SelectedSku.Text,
            quantity,
            maximumAmount,
            AddressSummary.Trim(),
            scheduledAt);
    }

    private bool TryParseScheduledAt(out DateTimeOffset value)
    {
        value = default;
        if (!DateTime.TryParseExact(
                ScheduledAtText.Trim(),
                "yyyy-MM-dd HH:mm",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var localTime))
        {
            return false;
        }

        localTime = DateTime.SpecifyKind(localTime, DateTimeKind.Unspecified);
        if (_timeZone.IsInvalidTime(localTime) || _timeZone.IsAmbiguousTime(localTime))
        {
            return false;
        }

        value = new DateTimeOffset(localTime, _timeZone.GetUtcOffset(localTime));
        return true;
    }

    private bool TryParseQuantity(out int value) =>
        int.TryParse(QuantityText.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out value) && value > 0;

    private bool TryParseMaximumAmount(out decimal value) =>
        (decimal.TryParse(MaximumAmountText.Trim(), NumberStyles.Number, CultureInfo.CurrentCulture, out value) ||
         decimal.TryParse(MaximumAmountText.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out value)) &&
        value > 0;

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
