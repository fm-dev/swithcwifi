namespace WiFiSwitcher.Models;

public enum ConnectionState { Unknown, Disconnected, Connecting, Connected, Failed }

public sealed record ConnectionStatus(
    Guid? InterfaceId,
    ConnectionState State,
    string? ActiveProfileName = null,
    string? ActiveSsid = null,
    string? RequestedProfileName = null,
    string? ErrorMessage = null)
{
    public bool IsConnectedTo(WiFiProfile profile) =>
        State == ConnectionState.Connected && InterfaceId == profile.InterfaceId &&
        string.Equals(ActiveProfileName, profile.ProfileName, StringComparison.Ordinal);
}
