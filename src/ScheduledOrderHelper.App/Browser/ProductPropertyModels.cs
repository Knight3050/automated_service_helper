namespace ScheduledOrderHelper.App.Browser;

public sealed record ProductPropertyOption(
    string Id,
    string Text,
    bool Disabled,
    bool Selected);

public sealed record ProductPropertyGroup(
    string Key,
    string Name,
    IReadOnlyList<ProductPropertyOption> Options);

public sealed record ProductPropertySelection(
    string GroupKey,
    string GroupName,
    string OptionId,
    string OptionText);

public static class ProductPropertyIdentity
{
    public static string Create(IEnumerable<ProductPropertySelection> selections) =>
        string.Join('|', selections.Select(selection =>
            $"{Uri.EscapeDataString(selection.GroupKey)}={Uri.EscapeDataString(selection.OptionId)}"));

    public static string Display(IEnumerable<ProductPropertySelection> selections) =>
        string.Join(" / ", selections.Select(selection => selection.OptionText.Trim()));
}
