namespace WiFiSwitcher.Models;

public sealed record WiFiInterface(Guid Id, string Description);

public sealed record WiFiProfile(Guid InterfaceId, string ProfileName, string? Ssid = null);
