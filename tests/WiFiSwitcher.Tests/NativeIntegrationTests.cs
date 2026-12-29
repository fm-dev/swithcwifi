using WiFiSwitcher.Infrastructure.NativeWifi;
using Xunit;
using Xunit.Abstractions;

namespace WiFiSwitcher.Tests;

public sealed class NativeIntegrationTests(ITestOutputHelper output)
{
    [NativeReadOnlyFact]
    [Trait("Category", "NativeIntegration")]
    public async Task CanReadWindowsAdaptersAndSavedProfiles()
    {
        var adapter = new NativeWiFiAdapter();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var interfaces = await adapter.GetInterfacesAsync(timeout.Token);
        var profiles = await adapter.GetProfilesAsync(timeout.Token);
        output.WriteLine($"Read-only WLAN: {interfaces.Count} adapter(s), {profiles.Count} saved profile(s).");
        Assert.All(interfaces, item => Assert.NotEqual(Guid.Empty, item.Id));
        Assert.All(profiles, item => Assert.Contains(interfaces, i => i.Id == item.InterfaceId));
    }

    [NativeReadOnlyFact]
    [Trait("Category", "NativeIntegration")]
    public async Task CanReadWindowsConnectionState()
    {
        var adapter = new NativeWiFiAdapter();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var interfaces = await adapter.GetInterfacesAsync(timeout.Token);
        foreach (var item in interfaces)
        {
            var status = await adapter.GetConnectionStatusAsync(item.Id, timeout.Token);
            Assert.Equal(item.Id, status.InterfaceId);
            output.WriteLine($"Adapter status: {status.State}");
        }
    }
}

public sealed class NativeReadOnlyFactAttribute : FactAttribute
{
    public NativeReadOnlyFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("WIFI_SWITCHER_NATIVE_SMOKE") != "1")
            Skip = "Opt in with WIFI_SWITCHER_NATIVE_SMOKE=1. Reads Windows WLAN; never switches networks.";
    }
}
