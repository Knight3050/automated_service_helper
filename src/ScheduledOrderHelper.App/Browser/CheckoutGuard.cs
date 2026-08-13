using ScheduledOrderHelper.App.Domain;

namespace ScheduledOrderHelper.App.Browser;

public static class CheckoutGuard
{
    public static bool CanSubmit(CheckoutState state, OrderTask task) => Evaluate(state, task).CanSubmit;

    public static CheckoutEvaluation Evaluate(CheckoutState state, OrderTask task)
    {
        if (!state.CanSubmit) return Failure("确认订单页的提交按钮当前不可用。");
        if (state.Ambiguous) return Failure("确认订单页存在无法唯一确认的内容。");
        if (!string.Equals(state.ProductId, task.ProductId, StringComparison.Ordinal))
            return Failure("确认订单页的商品 ID 与任务不一致。");
        if (!MatchesSkuEvidence(state.SkuText, task))
            return Failure("确认订单页的商品属性与任务不一致。");
        if (state.Quantity != task.Quantity)
            return Failure($"确认订单页数量 {state.Quantity} 与任务数量 {task.Quantity} 不一致。");
        if (state.Amount > task.MaximumAmount)
            return Failure($"确认订单金额 {state.Amount:0.##} 超过任务上限 {task.MaximumAmount:0.##}。");
        if (!string.Equals(Normalize(state.AddressSummary), Normalize(task.AddressSummary), StringComparison.Ordinal))
            return Failure("确认订单页的收货地址与任务不一致。");
        return new CheckoutEvaluation(true, "确认订单页与任务一致。");
    }

    private static bool MatchesSkuEvidence(string evidence, OrderTask task) =>
        task.PropertySelections.Count > 0
            ? PropertyEvidenceMatcher.MatchesInOrder(evidence, task.PropertySelections)
            : string.Equals(Normalize(evidence), Normalize(task.SkuText), StringComparison.Ordinal);

    private static string Normalize(string value) =>
        string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static CheckoutEvaluation Failure(string message) => new(false, message);
}

public sealed record CheckoutEvaluation(bool CanSubmit, string Message);
