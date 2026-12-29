using System.Text.Json.Serialization;

namespace WiFiSwitcher.Models;

[JsonConverter(typeof(JsonStringEnumConverter<ApplicationMatchType>))]
public enum ApplicationMatchType { ExecutablePath, ProcessName }

public sealed record ApplicationWiFiRule
{
    public bool Enabled { get; set; } = true;
    public string DisplayName { get; set; } = "";
    public ApplicationMatchType MatchType { get; set; }
    public string? ExecutablePath { get; set; }
    public string? ProcessName { get; set; }
    public Guid? TargetInterfaceId { get; set; }
    public string TargetProfileName { get; set; } = "";
}

public sealed class AutoSwitchSettings
{
    public bool Enabled { get; set; }
    public bool ConnectionImpactAcknowledged { get; set; }
    public int FocusDwellMilliseconds { get; set; } = 1500;
    public int MinSwitchIntervalSeconds { get; set; } = 10;
    public List<ApplicationWiFiRule> Rules { get; set; } = [];

    public AutoSwitchSettings Copy() => new()
    {
        Enabled = Enabled, ConnectionImpactAcknowledged = ConnectionImpactAcknowledged,
        FocusDwellMilliseconds = FocusDwellMilliseconds, MinSwitchIntervalSeconds = MinSwitchIntervalSeconds,
        Rules = Rules.Select(r => r with { }).ToList()
    };
}

public sealed record ForegroundApplication(string DisplayName, string ProcessName, string? ExecutablePath)
{
    public string Identity => ExecutablePath is null ? ProcessName : Path.GetFullPath(ExecutablePath);
    public override string ToString() => $"{DisplayName} · {ExecutablePath ?? ProcessName + " (path tidak tersedia)"}";
}

public enum AutoSwitchState { Off, Monitoring, Connecting, Paused, Error }
