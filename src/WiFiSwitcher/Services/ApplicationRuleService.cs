using WiFiSwitcher.Models;

namespace WiFiSwitcher.Services;

public static class ApplicationRuleService
{
    public static void Validate(AutoSwitchSettings settings)
    {
        if (settings is null || settings.Rules is null || settings.FocusDwellMilliseconds is < 250 or > 30000 ||
            settings.MinSwitchIntervalSeconds is < 1 or > 600)
            throw new ArgumentException("Auto Switch: waktu fokus harus 250–30000 ms dan jeda 1–600 detik.");
        var identities = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var processNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var rule in settings.Rules)
        {
            if (rule is null || string.IsNullOrWhiteSpace(rule.DisplayName) || rule.DisplayName.Length > 120 ||
                rule.TargetProfileName is null || (rule.Enabled && string.IsNullOrWhiteSpace(rule.TargetProfileName)) || rule.TargetProfileName.Length > 255 ||
                rule.TargetProfileName.Contains('\0') || rule.TargetInterfaceId == Guid.Empty)
                throw new ArgumentException("Nama aplikasi atau target WiFi pada aturan tidak valid.");
            string identity;
            if (rule.MatchType == ApplicationMatchType.ExecutablePath)
            {
                if (string.IsNullOrWhiteSpace(rule.ExecutablePath) || !Path.IsPathFullyQualified(rule.ExecutablePath) ||
                    rule.ExecutablePath.Contains('\0') || !string.Equals(Path.GetExtension(rule.ExecutablePath), ".exe", StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("Pilih path lengkap executable (.exe) aplikasi.");
                identity = "path:" + Path.GetFullPath(rule.ExecutablePath);
                paths.Add(Path.GetFileName(rule.ExecutablePath));
            }
            else if (rule.MatchType == ApplicationMatchType.ProcessName)
            {
                if (string.IsNullOrWhiteSpace(rule.ProcessName) || rule.ProcessName.Length > 255 ||
                    rule.ProcessName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                    !rule.ProcessName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("Nama proses harus nama file .exe tanpa direktori.");
                identity = "process:" + rule.ProcessName;
                processNames.Add(rule.ProcessName);
            }
            else throw new ArgumentException("Jenis pencocokan aplikasi tidak dikenal.");
            if (!identities.Add(identity))
                throw new ArgumentException($"Aplikasi '{rule.DisplayName}' memiliki lebih dari satu aturan.");
        }
        if (paths.Overlaps(processNames))
            throw new ArgumentException("Aturan nama proses bertumpang tindih dengan aturan path executable yang sama.");
    }

    public static ApplicationWiFiRule? Match(AutoSwitchSettings settings, ForegroundApplication? app) => app is null ? null :
        settings.Rules.FirstOrDefault(r => r.Enabled && (r.MatchType == ApplicationMatchType.ExecutablePath
            ? app.ExecutablePath is not null && string.Equals(Path.GetFullPath(r.ExecutablePath!),
                Path.GetFullPath(app.ExecutablePath), StringComparison.OrdinalIgnoreCase)
            : string.Equals(r.ProcessName, app.ProcessName, StringComparison.OrdinalIgnoreCase)));

    public static WiFiProfile? ResolveTarget(AppSettings settings, ApplicationWiFiRule rule,
        IReadOnlyList<WiFiProfile> profiles, IReadOnlyList<WiFiInterface> interfaces)
    {
        var id = rule.TargetInterfaceId ?? (interfaces.Count == 1 ? interfaces[0].Id : (Guid?)null);
        if (id is null || interfaces.All(i => i.Id != id)) return null;
        var assignment = settings.Networks.FirstOrDefault(n => n.Enabled && n.Number > 0 &&
            n.InterfaceId == id && n.ProfileName == rule.TargetProfileName);
        return assignment is null ? null : profiles.FirstOrDefault(p => ProfileAssignments.Matches(assignment, p));
    }
}
