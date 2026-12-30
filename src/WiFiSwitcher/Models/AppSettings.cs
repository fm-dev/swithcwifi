namespace WiFiSwitcher.Models;

public sealed record WidgetPosition(int X, int Y);

public sealed class AppSettings
{
    public int SchemaVersion { get; set; } = 1;
    public bool AlwaysOnTop { get; set; } = true;
    public bool LightMode { get; set; }
    public bool RunOnStartup { get; set; }
    public bool EnableGlobalHotkeys { get; set; }
    public double WidgetOpacity { get; set; } = 0.95;
    public int RefreshIntervalSeconds { get; set; } = 3;
    public WidgetPosition? WidgetPosition { get; set; }
    public Guid? SelectedInterfaceId { get; set; }
    public List<NetworkAssignment> Networks { get; set; } = [];
    public AutoSwitchSettings AutoSwitch { get; set; } = new();

    public AppSettings Copy() => new()
    {
        SchemaVersion = SchemaVersion, AlwaysOnTop = AlwaysOnTop, LightMode = LightMode,
        RunOnStartup = RunOnStartup, EnableGlobalHotkeys = EnableGlobalHotkeys,
        WidgetOpacity = WidgetOpacity, RefreshIntervalSeconds = RefreshIntervalSeconds,
        WidgetPosition = WidgetPosition, SelectedInterfaceId = SelectedInterfaceId,
        Networks = Networks.Select(n => n with { }).ToList(),
        AutoSwitch = AutoSwitch.Copy()
    };
}
