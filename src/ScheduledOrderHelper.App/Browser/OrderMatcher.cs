using ScheduledOrderHelper.App.Domain;

namespace ScheduledOrderHelper.App.Browser;

public enum OrderMatchKind
{
    NoMatch,
    UniqueMatch,
    Ambiguous
}

public sealed record OrderMatchResult(OrderMatchKind Kind, PendingOrder? Order)
{
    public static OrderMatchResult NoMatch { get; } = new(OrderMatchKind.NoMatch, null);

    public static OrderMatchResult Ambiguous { get; } = new(OrderMatchKind.Ambiguous, null);

    public static OrderMatchResult Unique(PendingOrder order) => new(OrderMatchKind.UniqueMatch, order);
}

public static class OrderMatcher
{
    public static OrderMatchResult Match(
        OrderSnapshot baseline,
        IReadOnlyList<PendingOrder> current,
        OrderTask task)
    {
        var relevantNewOrders = current
            .Where(order => !string.IsNullOrWhiteSpace(order.OrderId))
            .Where(order => !baseline.OrderIds.Contains(order.OrderId))
            .Where(order => string.Equals(order.ProductId, task.ProductId, StringComparison.Ordinal))
            .ToList();

        var hasIncompleteEvidence = relevantNewOrders.Any(order =>
            order.CreatedAt is null ||
            string.IsNullOrWhiteSpace(order.SkuText) ||
            order.Quantity is null ||
            order.Amount is null ||
            (task.PropertySelections.Count > 0 &&
             PropertyEvidenceMatcher.ContainsAny(order.SkuText!, task.PropertySelections) &&
             !PropertyEvidenceMatcher.ContainsAll(order.SkuText!, task.PropertySelections)));

        if (hasIncompleteEvidence)
        {
            return OrderMatchResult.Ambiguous;
        }

        var candidates = relevantNewOrders
            .Where(order => order.CreatedAt >= task.ScheduledAt)
            .Where(order => task.PropertySelections.Count > 0 ||
                            string.IsNullOrWhiteSpace(order.SkuId) ||
                            string.Equals(order.SkuId, task.SkuId, StringComparison.Ordinal))
            .Where(order => task.PropertySelections.Count > 0
                ? PropertyEvidenceMatcher.MatchesInOrder(order.SkuText!, task.PropertySelections)
                : string.Equals(Normalize(order.SkuText!), Normalize(task.SkuText), StringComparison.Ordinal))
            .Where(order => order.Quantity == task.Quantity)
            .Where(order => order.Amount is > 0 && order.Amount <= task.MaximumAmount)
            .ToList();

        return candidates.Count switch
        {
            0 => OrderMatchResult.NoMatch,
            1 => OrderMatchResult.Unique(candidates[0]),
            _ => OrderMatchResult.Ambiguous
        };
    }

    private static string Normalize(string value) =>
        string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
