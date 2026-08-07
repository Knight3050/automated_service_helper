using ScheduledOrderHelper.App.Services;

namespace ScheduledOrderHelper.Tests.Services;

public sealed class SingleInstanceGuardTests
{
    [Fact]
    public void TryAcquire_SameNameTwice_AllowsOnlyFirstOwner()
    {
        var name = $"Local\\ScheduledOrderHelper.Tests.{Guid.NewGuid():N}";

        using var first = SingleInstanceGuard.TryAcquire(name);
        using var second = SingleInstanceGuard.TryAcquire(name);

        Assert.NotNull(first);
        Assert.Null(second);
    }
}
