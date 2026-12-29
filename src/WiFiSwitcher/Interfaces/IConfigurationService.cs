using WiFiSwitcher.Models;

namespace WiFiSwitcher.Interfaces;

public sealed record SettingsLoadResult(AppSettings Settings, string? Warning = null);

public interface IConfigurationService
{
    SettingsLoadResult Load();
    void Save(AppSettings settings);
}
