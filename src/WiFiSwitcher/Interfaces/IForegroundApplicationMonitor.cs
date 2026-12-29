using WiFiSwitcher.Models;

namespace WiFiSwitcher.Interfaces;

public interface IForegroundApplicationMonitor : IDisposable
{
    event EventHandler<ForegroundApplication?>? ApplicationChanged;
    ForegroundApplication? GetCurrentApplication();
    void Start();
    void Stop();
}
