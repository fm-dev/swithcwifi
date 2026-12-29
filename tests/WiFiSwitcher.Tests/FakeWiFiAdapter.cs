using WiFiSwitcher.Interfaces;
using WiFiSwitcher.Models;

namespace WiFiSwitcher.Tests;

internal sealed class FakeWiFiAdapter : IWiFiAdapter
{
    public static readonly Guid AdapterId = Guid.Parse("c8b77f79-75c3-4167-8e77-95442490d57f");
    public List<WiFiInterface> Interfaces { get; } = [new(AdapterId, "Test adapter")];
    public List<WiFiProfile> Profiles { get; } =
    [new(AdapterId, "Profile-A"), new(AdapterId, "Profile-B"), new(AdapterId, "Profile-C")];
    public ConnectionStatus Status { get; set; } = new(AdapterId, ConnectionState.Disconnected);
    public List<WiFiProfile> Requests { get; } = [];
    public bool ConfirmTarget { get; set; } = true;
    public Exception? RequestError { get; set; }
    public TaskCompletionSource? RequestGate { get; set; }
    public TaskCompletionSource Requested { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public int StatusReads { get; private set; }
    public Func<int, Task>? BeforeStatusRead { get; set; }

    public Task<IReadOnlyList<WiFiInterface>> GetInterfacesAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<WiFiInterface>>(Interfaces);
    }

    public Task<IReadOnlyList<WiFiProfile>> GetProfilesAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<WiFiProfile>>(Profiles);
    }

    public async Task<ConnectionStatus> GetConnectionStatusAsync(Guid id, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        StatusReads++;
        if (BeforeStatusRead is not null) await BeforeStatusRead(StatusReads).WaitAsync(ct);
        return Status with { InterfaceId = id };
    }

    public async Task RequestConnectionAsync(WiFiProfile profile, CancellationToken ct)
    {
        Requests.Add(profile);
        Requested.TrySetResult();
        if (RequestError is not null) throw RequestError;
        if (RequestGate is not null) await RequestGate.Task.WaitAsync(ct);
        if (ConfirmTarget) Status = new(profile.InterfaceId, ConnectionState.Connected, profile.ProfileName, "Actual SSID");
    }

    public AppSettings Settings() => new()
    {
        SelectedInterfaceId = AdapterId,
        Networks = Profiles.Select((p, index) => new NetworkAssignment
        {
            InterfaceId = p.InterfaceId, ProfileName = p.ProfileName,
            DisplayName = $"Network {index + 1}", Number = index + 1, Enabled = true
        }).ToList()
    };
}
