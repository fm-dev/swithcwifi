using WiFiSwitcher.Models;

namespace WiFiSwitcher.Services;

public static class SettingsValidator
{
    public static void Validate(AppSettings settings)
    {
        if (settings.SchemaVersion != 1)
            throw new ArgumentException("Versi konfigurasi tidak didukung.");
        if (!double.IsFinite(settings.WidgetOpacity) || settings.WidgetOpacity is < 0.35 or > 1)
            throw new ArgumentException("Opacity harus antara 35% dan 100%.");
        if (settings.RefreshIntervalSeconds is < 1 or > 60)
            throw new ArgumentException("Interval pembaruan harus antara 1 dan 60 detik.");
        if (settings.SelectedInterfaceId == Guid.Empty)
            throw new ArgumentException("Identitas adapter tidak valid.");
        if (settings.Networks is null)
            throw new ArgumentException("Daftar profil tidak valid.");

        var identities = new HashSet<(Guid?, string)>();
        var numbers = new HashSet<int>();
        foreach (var network in settings.Networks)
        {
            if (network is null || string.IsNullOrWhiteSpace(network.ProfileName) ||
                network.ProfileName.Length > 255 || network.ProfileName.Contains('\0') ||
                network.InterfaceId == Guid.Empty || network.DisplayName is null ||
                network.DisplayName.Length > 120)
                throw new ArgumentException("Identitas profil atau nama tampilan tidak valid (maksimal 120 karakter).");
            if (!identities.Add((network.InterfaceId, network.ProfileName)))
                throw new ArgumentException($"Profil '{network.ProfileName}' tercatat dua kali pada adapter yang sama.");
            if (network.Number is <= 0 || (network.Enabled && network.Number is null))
                throw new ArgumentException($"Nomor '{network.ProfileName}' harus berupa bilangan bulat positif.");
            if (network.Enabled && !numbers.Add(network.Number!.Value))
                throw new ArgumentException($"Nomor {network.Number} dipakai oleh lebih dari satu profil aktif.");
        }
        ApplicationRuleService.Validate(settings.AutoSwitch);
    }
}
