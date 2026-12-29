using System.ComponentModel;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;
using WiFiSwitcher.Interfaces;
using WiFiSwitcher.Models;

namespace WiFiSwitcher.Infrastructure.Windows;

public sealed class ForegroundWindowMonitor : IForegroundApplicationMonitor
{
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 250 };
    private static readonly ConcurrentDictionary<string, string> FriendlyNames = new(StringComparer.OrdinalIgnoreCase);
    private ForegroundApplication? previous;
    public event EventHandler<ForegroundApplication?>? ApplicationChanged;

    public ForegroundWindowMonitor() => timer.Tick += (_, _) =>
    {
        var app = GetCurrentApplication();
        if (string.Equals(previous?.Identity, app?.Identity, StringComparison.OrdinalIgnoreCase)) return;
        previous = app;
        ApplicationChanged?.Invoke(this, app);
    };

    public ForegroundApplication? GetCurrentApplication() => ReadApplication(GetForegroundWindow());
    public void Start() { previous = GetCurrentApplication(); timer.Start(); }
    public void Stop() { timer.Stop(); previous = null; }
    public void Dispose() => timer.Dispose();

    public static IReadOnlyList<ForegroundApplication> DiscoverApplications()
    {
        var apps = new Dictionary<string, ForegroundApplication>(StringComparer.OrdinalIgnoreCase);
        EnumWindows((window, _) =>
        {
            var app = ReadApplication(window);
            if (app is not null) apps.TryAdd(app.Identity, app);
            return true;
        }, IntPtr.Zero);
        return apps.Values.OrderBy(a => a.DisplayName, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    internal static ForegroundApplication? ReadApplication(IntPtr window)
    {
        if (window == IntPtr.Zero || !IsWindowVisible(window) || IsIconic(window) ||
            window == GetShellWindow() || window == GetDesktopWindow() || GetWindow(window, 4) != IntPtr.Zero ||
            (GetWindowLong(window, -20) & 0x80) != 0)
            return null;
        var className = new StringBuilder(256);
        GetClassName(window, className, className.Capacity);
        if (className.ToString() is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "Progman" or "WorkerW" or "#32770")
            return null;
        GetWindowThreadProcessId(window, out var processId);
        if (processId == 0 || processId == Environment.ProcessId) return null;
        try
        {
            using var process = Process.GetProcessById((int)processId);
            var name = process.ProcessName + ".exe";
            if (name is "ShellExperienceHost.exe" or "StartMenuExperienceHost.exe" or "SearchHost.exe" or "TextInputHost.exe")
                return null;
            using var handle = OpenProcess(0x1000, false, processId);
            var buffer = new StringBuilder(32768);
            var length = buffer.Capacity;
            var path = !handle.IsInvalid && QueryFullProcessImageName(handle, 0, buffer, ref length)
                ? Path.GetFullPath(buffer.ToString()) : null;
            var fallback = Path.GetFileNameWithoutExtension(name);
            var label = path is null ? fallback : FriendlyNames.GetOrAdd(path, file =>
            {
                try
                {
                    var description = FileVersionInfo.GetVersionInfo(file).FileDescription?.Trim();
                    return string.IsNullOrEmpty(description) ? fallback : description[..Math.Min(120, description.Length)];
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Win32Exception) { return fallback; }
            });
            return new(label, name, path);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception or NotSupportedException)
        { return null; }
    }

    private delegate bool EnumWindowsCallback(IntPtr window, IntPtr parameter);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] private static extern IntPtr GetDesktopWindow();
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr window, uint command);
    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr window, int index);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, StringBuilder value, int size);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsCallback callback, IntPtr parameter);
    [DllImport("kernel32.dll")] private static extern SafeProcessHandle OpenProcess(uint access, bool inherit, uint processId);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern bool QueryFullProcessImageName(SafeProcessHandle process, uint flags, StringBuilder path, ref int size);
}
