namespace ScheduledOrderHelper.App.Domain;

public sealed record OrderSnapshot(IReadOnlySet<string> OrderIds)
{
    public static OrderSnapshot Empty { get; } = new(new HashSet<string>(StringComparer.Ordinal));
}
