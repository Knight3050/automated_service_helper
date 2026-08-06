using ScheduledOrderHelper.App.Domain;

namespace ScheduledOrderHelper.App.Browser;

public static class CheckoutGuard
{
    public static bool CanSubmit(CheckoutState state, OrderTask task) =>
        state.CanSubmit &&
        !state.Ambiguous &&
        string.Equals(state.ProductId, task.ProductId, StringComparison.Ordinal) &&
        string.Equals(Normalize(state.SkuText), Normalize(task.SkuText), StringComparison.Ordinal) &&
        state.Quantity == task.Quantity &&
        state.Amount <= task.MaximumAmount &&
        string.Equals(Normalize(state.AddressSummary), Normalize(task.AddressSummary), StringComparison.Ordinal);

    private static string Normalize(string value) =>
        string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
