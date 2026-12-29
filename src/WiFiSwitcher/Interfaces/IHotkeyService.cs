namespace WiFiSwitcher.Interfaces;

public interface IHotkeyService : IDisposable
{
    IReadOnlyList<string> Configure(IntPtr window, bool enabled);
    bool TryGetAction(int id, out int action);
}
