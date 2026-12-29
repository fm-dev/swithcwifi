using System.Runtime.InteropServices;
using WiFiSwitcher.Interfaces;

namespace WiFiSwitcher.Services;

public sealed class HotkeyService : IHotkeyService
{
    private readonly Dictionary<int, int> actions = [];
    private IntPtr window;

    public IReadOnlyList<string> Configure(IntPtr handle, bool enabled)
    {
        Dispose();
        window = handle;
        var conflicts = new List<string>();
        if (!enabled) return conflicts;
        for (var number = 1; number <= 9; number++)
            Register(0x5100 + number, (uint)Keys.D0 + (uint)number, number, $"Ctrl+Alt+{number}", conflicts);
        Register(0x5120, (uint)Keys.W, 0, "Ctrl+Alt+W", conflicts);
        Register(0x5121, (uint)Keys.H, -1, "Ctrl+Alt+H", conflicts);
        return conflicts;
    }

    private void Register(int id, uint key, int action, string label, List<string> conflicts)
    {
        const uint modifiers = 0x0001 | 0x0002 | 0x4000; // Alt, Ctrl, no repeat.
        if (RegisterHotKey(window, id, modifiers, key)) actions[id] = action;
        else conflicts.Add(label);
    }

    public bool TryGetAction(int id, out int action) => actions.TryGetValue(id, out action);

    public void Dispose()
    {
        foreach (var id in actions.Keys) UnregisterHotKey(window, id);
        actions.Clear();
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(IntPtr handle, int id, uint modifiers, uint key);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(IntPtr handle, int id);
}
