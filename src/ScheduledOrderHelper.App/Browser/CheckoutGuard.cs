using ScheduledOrderHelper.App.Domain;

namespace ScheduledOrderHelper.App.Browser;

public static class CheckoutGuard
{
    public static bool CanSubmit(CheckoutState state, OrderTask task) =>
        state.CanSubmit &&
        !state.Ambiguous &&
        string.Equals(state.ProductId, task.ProductId, StringComparison.Ordinal) &&
        MatchesSkuEvidence(state.SkuText, task) &&
        state.Quantity == task.Quantity &&
        state.Amount <= task.MaximumAmount &&
        string.Equals(Normalize(state.AddressSummary), Normalize(task.AddressSummary), StringComparison.Ordinal);

    private static bool MatchesSkuEvidence(string evidence, OrderTask task) =>
        task.PropertySelections.Count > 0
            ? PropertyEvidenceMatcher.MatchesInOrder(evidence, task.PropertySelections)
            : string.Equals(Normalize(evidence), Normalize(task.SkuText), StringComparison.Ordinal);

    private static string Normalize(string value) =>
        string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
