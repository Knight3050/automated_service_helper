using Microsoft.Win32;

namespace ScheduledOrderHelper.App.Services;

public sealed class PowerModeMonitor : IDisposable
{
    private readonly Action _onResume;

    public PowerModeMonitor(Action onResume)
    {
        _onResume = onResume;
        SystemEvents.PowerModeChanged += SystemEvents_PowerModeChanged;
    }

    public void Dispose() => SystemEvents.PowerModeChanged -= SystemEvents_PowerModeChanged;

    private void SystemEvents_PowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
        {
            _onResume();
        }
    }
}
