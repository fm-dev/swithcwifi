using WiFiSwitcher.Interfaces;
using WiFiSwitcher.Models;

namespace WiFiSwitcher.Services;

public sealed class WiFiService(IWiFiAdapter adapter, TimeSpan? connectionTimeout = null,
    TimeSpan? verificationInterval = null) : IWiFiService
{
    private readonly TimeSpan timeout = connectionTimeout ?? TimeSpan.FromSeconds(20);
    private readonly TimeSpan interval = verificationInterval ?? TimeSpan.FromMilliseconds(500);

    public Task<IReadOnlyList<WiFiInterface>> GetInterfacesAsync(CancellationToken ct) => adapter.GetInterfacesAsync(ct);
    public Task<IReadOnlyList<WiFiProfile>> GetProfilesAsync(CancellationToken ct) => adapter.GetProfilesAsync(ct);
    public Task<ConnectionStatus> GetConnectionStatusAsync(Guid id, CancellationToken ct) => adapter.GetConnectionStatusAsync(id, ct);

    public async Task<ConnectionStatus> ConnectAsync(WiFiProfile profile, CancellationToken ct,
        Func<bool>? canConnect = null, Action? connectionRequested = null)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(timeout);
        try
        {
            var available = await adapter.GetProfilesAsync(deadline.Token);
            if (!available.Contains(profile) && !available.Any(p => p.InterfaceId == profile.InterfaceId && p.ProfileName == profile.ProfileName))
                throw new InvalidOperationException("Profil tidak tersedia. Buka Pengaturan dan muat ulang profil.");
            var current = await adapter.GetConnectionStatusAsync(profile.InterfaceId, deadline.Token);
            if (current.IsConnectedTo(profile)) return current;
            // Revalidate immediately before committing; a submitted native connection must then settle.
            if (canConnect?.Invoke() == false) return current;
            connectionRequested?.Invoke();
            await adapter.RequestConnectionAsync(profile, deadline.Token);
            while (true)
            {
                var actual = await adapter.GetConnectionStatusAsync(profile.InterfaceId, deadline.Token);
                if (actual.IsConnectedTo(profile)) return actual;
                await Task.Delay(interval, deadline.Token);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            var error = ex is OperationCanceledException
                ? "Waktu koneksi habis. Periksa jangkauan WiFi dan adapter, lalu coba lagi."
                : ex.Message;
            ConnectionStatus actual;
            using var refresh = CancellationTokenSource.CreateLinkedTokenSource(ct);
            refresh.CancelAfter(TimeSpan.FromSeconds(3));
            try { actual = await adapter.GetConnectionStatusAsync(profile.InterfaceId, refresh.Token); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch { actual = new(profile.InterfaceId, ConnectionState.Unknown); }
            return actual with { State = ConnectionState.Failed, RequestedProfileName = profile.ProfileName, ErrorMessage = error };
        }
    }
}
