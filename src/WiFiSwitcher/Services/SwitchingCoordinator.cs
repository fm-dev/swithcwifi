using WiFiSwitcher.Interfaces;
using WiFiSwitcher.Models;

namespace WiFiSwitcher.Services;

public sealed class SwitchingCoordinator(IWiFiService wifi)
{
    private readonly SemaphoreSlim gate = new(1, 1);
    public bool IsSwitching { get; private set; }
    public event EventHandler<ConnectionStatus>? StatusChanged;

    public Task<ConnectionStatus?> SwitchAsync(AppSettings settings, int? number, CancellationToken ct,
        bool waitForTurn = false, Func<bool>? canProceed = null) =>
        SwitchCoreAsync(settings, number, null, ct, waitForTurn, canProceed, null);

    public Task<ConnectionStatus?> SwitchToProfileAsync(AppSettings settings, WiFiProfile target, CancellationToken ct,
        Func<bool> canProceed, Action connectionRequested) =>
        SwitchCoreAsync(settings, null, target, ct, false, canProceed, connectionRequested);

    private async Task<ConnectionStatus?> SwitchCoreAsync(AppSettings settings, int? number, WiFiProfile? requested,
        CancellationToken ct, bool waitForTurn, Func<bool>? canProceed, Action? connectionRequested)
    {
        if (waitForTurn) await gate.WaitAsync(ct);
        else if (!await gate.WaitAsync(0, ct)) return null;
        try
        {
            if (canProceed?.Invoke() == false) return null;
            IsSwitching = true;
            SettingsValidator.Validate(settings);
            var interfaces = await wifi.GetInterfacesAsync(ct);
            var id = (requested?.InterfaceId ?? ProfileAssignments.ResolveInterface(settings, interfaces))
                ?? throw new InvalidOperationException("Pilih adapter WiFi yang tersedia di Pengaturan.");
            if (interfaces.All(i => i.Id != id))
                throw new InvalidOperationException("Adapter target tidak tersedia.");
            var profiles = await wifi.GetProfilesAsync(ct);
            var eligible = ProfileAssignments.Eligible(settings, profiles, id);
            var actual = await wifi.GetConnectionStatusAsync(id, ct);
            if (canProceed?.Invoke() == false) return null;
            var target = requested is not null
                ? eligible.FirstOrDefault(n => ProfileAssignments.Matches(n, requested))
                : number.HasValue
                ? eligible.FirstOrDefault(n => n.Number == number)
                : ProfileAssignments.Next(eligible, actual);
            if (target is null)
                throw new InvalidOperationException("Profil tidak aktif atau tidak tersedia. Periksa Pengaturan.");
            var profile = profiles.Single(p => ProfileAssignments.Matches(target, p));
            if (actual.IsConnectedTo(profile)) return actual;
            var result = await wifi.ConnectAsync(profile, ct, canProceed, () =>
            {
                connectionRequested?.Invoke();
                StatusChanged?.Invoke(this, actual with { State = ConnectionState.Connecting, RequestedProfileName = profile.ProfileName });
            });
            StatusChanged?.Invoke(this, result);
            return result;
        }
        finally
        {
            IsSwitching = false;
            gate.Release();
        }
    }
}
