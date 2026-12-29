namespace WiFiSwitcher.Controls;

internal static class AppBranding
{
    // Shared for the application lifetime, including every window and the tray.
    internal static Icon Icon { get; } = LoadIcon();
    internal static Bitmap Logo { get; } = Icon.ToBitmap();

    private static Icon LoadIcon()
    {
        using var stream = typeof(AppBranding).Assembly.GetManifestResourceStream("WiFiSwitcher.Assets.app.ico")
            ?? throw new InvalidOperationException("Ikon aplikasi tidak ditemukan.");
        using var icon = new Icon(stream, new Size(32, 32));
        return (Icon)icon.Clone();
    }
}
