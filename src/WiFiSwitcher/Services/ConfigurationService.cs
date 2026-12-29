using System.Text.Json;
using System.Text.Json.Serialization;
using WiFiSwitcher.Interfaces;
using WiFiSwitcher.Models;

namespace WiFiSwitcher.Services;

public sealed class ConfigurationService(string? path = null) : IConfigurationService
{
    public string SettingsPath { get; } = path ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WiFiSwitcher", "settings.json");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public SettingsLoadResult Load()
    {
        if (!File.Exists(SettingsPath))
        {
            var defaults = new AppSettings();
            Save(defaults);
            return new(defaults);
        }
        try
        {
            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(SettingsPath), JsonOptions)
                ?? throw new JsonException("Konfigurasi kosong.");
            SettingsValidator.Validate(settings);
            return new(settings);
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException)
        {
            var recovery = SettingsPath + $".invalid-{DateTime.UtcNow:yyyyMMddHHmmssfff}-{Guid.NewGuid():N}.json";
            File.Copy(SettingsPath, recovery);
            return new(new AppSettings(), $"Konfigurasi tidak valid. Salinan disimpan di {recovery}\n{ex.Message}");
        }
    }

    public void Save(AppSettings settings)
    {
        SettingsValidator.Validate(settings);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(SettingsPath))!);
        var temporary = SettingsPath + $".{Guid.NewGuid():N}.tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, settings, JsonOptions);
                stream.Flush(flushToDisk: true);
            }
            if (File.Exists(SettingsPath)) File.Replace(temporary, SettingsPath, null);
            else File.Move(temporary, SettingsPath);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }
}
