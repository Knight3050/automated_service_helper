using ScheduledOrderHelper.App.Domain;

namespace ScheduledOrderHelper.App.Browser;

public enum ProductSelectionState
{
    Ready,
    Waiting,
    SoldOut,
    Mismatch,
    Ambiguous
}

public sealed record ProductSelectionEvaluation(
    ProductSelectionState State,
    string Message,
    bool FullyAvailable = true);

public static class ProductSelectionGuard
{
    public static ProductSelectionEvaluation Evaluate(ProductPageState product, OrderTask task, bool requirePrice)
    {
        if (product.Ambiguous)
        {
            return Result(ProductSelectionState.Ambiguous, "商品页面存在无法唯一确认的内容。");
        }

        if (!string.Equals(product.ProductId, task.ProductId, StringComparison.Ordinal))
        {
            return Result(ProductSelectionState.Mismatch, "商品 ID 与已确认任务不一致。");
        }

        if (product.SoldOut)
        {
            return Result(ProductSelectionState.SoldOut, "商品已明确售罄或下架。");
        }

        var pathResult = task.PropertySelections.Count > 0
            ? EvaluateDynamicPath(product, task.PropertySelections)
            : EvaluateLegacySku(product, task);
        if (pathResult.State != ProductSelectionState.Ready)
        {
            return pathResult;
        }

        if (!pathResult.FullyAvailable)
        {
            return pathResult;
        }

        if (product.Price is null)
        {
            return requirePrice
                ? Result(ProductSelectionState.Ambiguous, "目标组合已可用，但无法确认当前价格。")
                : pathResult;
        }

        if (product.Price <= 0)
        {
            return Result(ProductSelectionState.Ambiguous, "商品价格无效。");
        }

        return product.Price > task.MaximumAmount
            ? Result(ProductSelectionState.Mismatch, "当前价格超过任务设置的最高金额。")
            : pathResult;
    }

    private static ProductSelectionEvaluation EvaluateDynamicPath(
        ProductPageState product,
        IReadOnlyList<ProductPropertySelection> selections)
    {
        var groups = product.PropertyGroups;
        if (groups.Count != selections.Count)
        {
            return Result(ProductSelectionState.Mismatch, "商品属性组数量与已确认任务不一致。");
        }

        if (groups.Select(group => group.Key).Distinct(StringComparer.Ordinal).Count() != groups.Count ||
            groups.Select(group => Normalize(group.Name)).Distinct(StringComparer.Ordinal).Count() != groups.Count ||
            groups.Any(group => group.Options
                .GroupBy(option => $"{option.Id}\0{Normalize(option.Text)}", StringComparer.Ordinal)
                .Any(matches => matches.Count() > 1)))
        {
            return Result(ProductSelectionState.Ambiguous, "商品属性组或选项无法唯一确认。");
        }

        var hasEarlierTargetToSelect = false;
        for (var index = 0; index < selections.Count; index++)
        {
            var group = groups[index];
            var selection = selections[index];
            if (!string.Equals(NormalizePropertyLabel(group.Name), NormalizePropertyLabel(selection.GroupName), StringComparison.Ordinal))
            {
                return Result(ProductSelectionState.Mismatch,
                    $"第 {index + 1} 个商品属性组与任务不一致（页面：{NormalizePropertyLabel(group.Name)}；任务：{NormalizePropertyLabel(selection.GroupName)}）。");
            }

            var targets = group.Options.Where(option =>
                string.Equals(option.Id, selection.OptionId, StringComparison.Ordinal) &&
                string.Equals(Normalize(option.Text), Normalize(selection.OptionText), StringComparison.Ordinal)).ToArray();
            if (targets.Length == 0)
            {
                return Result(ProductSelectionState.Mismatch, "已确认的商品属性选项已不存在。");
            }

            if (targets.Length > 1)
            {
                return Result(ProductSelectionState.Ambiguous, "已确认的商品属性选项无法唯一定位。");
            }

            if (targets[0].Disabled)
            {
                return hasEarlierTargetToSelect
                    ? Result(ProductSelectionState.Ready, "先恢复前序属性，再重新确认后续选项。", fullyAvailable: false)
                    : Result(ProductSelectionState.Waiting, "目标商品属性组合当前不可购买，继续等待。");
            }

            hasEarlierTargetToSelect |= !targets[0].Selected;
        }

        return Result(ProductSelectionState.Ready, "目标商品属性组合已可购买。");
    }

    private static ProductSelectionEvaluation EvaluateLegacySku(ProductPageState product, OrderTask task)
    {
        var targets = product.SkuOptions.Where(option =>
            string.Equals(option.Id, task.SkuId, StringComparison.Ordinal) &&
            string.Equals(Normalize(option.Text), Normalize(task.SkuText), StringComparison.Ordinal)).ToArray();
        if (targets.Length == 0)
        {
            return Result(ProductSelectionState.Mismatch, "已确认的商品规格已不存在。");
        }

        if (targets.Length > 1)
        {
            return Result(ProductSelectionState.Ambiguous, "已确认的商品规格无法唯一定位。");
        }

        return targets[0].Disabled
            ? Result(ProductSelectionState.Waiting, "目标商品规格当前不可购买，继续等待。")
            : Result(ProductSelectionState.Ready, "目标商品规格已可购买。");
    }

    private static ProductSelectionEvaluation Result(
        ProductSelectionState state,
        string message,
        bool fullyAvailable = true) => new(state, message, fullyAvailable);

    private static string Normalize(string value) => string.Join(' ',
        value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    public static string NormalizePropertyLabel(string value) => Normalize(value)
        .Replace("切换大图模式", string.Empty, StringComparison.Ordinal)
        .Trim();
}
