using WiFiSwitcher.Forms;
using WiFiSwitcher.Infrastructure.NativeWifi;
using WiFiSwitcher.Services;

namespace WiFiSwitcher;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var instance = new Mutex(true, @"Local\WiFiSwitcher-" +
            System.Security.Principal.WindowsIdentity.GetCurrent().User?.Value, out var first);
        if (!first)
        {
            MessageBox.Show("WiFi Switcher sudah berjalan. Gunakan ikon di system tray untuk membuka widget.",
                "WiFi Switcher", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => MessageBox.Show(e.Exception.Message,
            "WiFi Switcher", MessageBoxButtons.OK, MessageBoxIcon.Error);
        try
        {
            var configuration = new ConfigurationService();
            var loaded = configuration.Load();
            var wifi = new WiFiService(new NativeWiFiAdapter());
            using var hotkeys = new HotkeyService();
            Application.Run(new FloatingWidgetForm(wifi, configuration, new SwitchingCoordinator(wifi),
                hotkeys, new StartupService(), loaded));
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "WiFi Switcher tidak dapat dimulai", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally { instance.ReleaseMutex(); }
    }
}
