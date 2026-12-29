using WiFiSwitcher.Models;

namespace WiFiSwitcher.Interfaces;

public interface IWiFiAdapter
{
    Task<IReadOnlyList<WiFiInterface>> GetInterfacesAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<WiFiProfile>> GetProfilesAsync(CancellationToken cancellationToken);
    Task<ConnectionStatus> GetConnectionStatusAsync(Guid interfaceId, CancellationToken cancellationToken);
    Task RequestConnectionAsync(WiFiProfile profile, CancellationToken cancellationToken);
}
