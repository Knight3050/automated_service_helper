using ScheduledOrderHelper.App.Domain;

namespace ScheduledOrderHelper.App.Scheduling;

public static class ActiveTaskPolicy
{
    public static bool BlocksNewSetup(OrderTask? task) => task is { IsTerminal: false };
}
