using WiFiSwitcher.Models;

namespace WiFiSwitcher.Interfaces;

public interface IWiFiService
{
    Task<IReadOnlyList<WiFiInterface>> GetInterfacesAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<WiFiProfile>> GetProfilesAsync(CancellationToken cancellationToken);
    Task<ConnectionStatus> GetConnectionStatusAsync(Guid interfaceId, CancellationToken cancellationToken);
    Task<ConnectionStatus> ConnectAsync(WiFiProfile profile, CancellationToken cancellationToken,
        Func<bool>? canConnect = null, Action? connectionRequested = null);
}
