namespace ScheduledOrderHelper.App.Browser;

public enum ProductPriceSource
{
    ExactCombination,
    DisplayedPriceFallback
}

public sealed record ProductPriceResolutionRequest(
    long Version,
    string ProductId,
    IReadOnlyList<ProductPropertySelection> PropertySelections,
    bool HasDisabledOption);

public sealed record ProductPriceRequest(
    string ProductId,
    IReadOnlyList<ProductPropertySelection> PropertySelections);

public sealed record ProductPriceResult(
    decimal UnitPrice,
    IReadOnlyList<ProductPropertySelection> SelectedProperties,
    bool IsStartingPrice = false);
