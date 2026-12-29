using WiFiSwitcher.Models;
using WiFiSwitcher.Services;
using Xunit;

namespace WiFiSwitcher.Tests;

public sealed class SwitchingTests
{
    private static WiFiService Service(FakeWiFiAdapter fake) =>
        new(fake, TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(5));

    [Fact]
    public async Task CycleUsesNumericOrderAndWraps()
    {
        var fake = new FakeWiFiAdapter();
        var settings = fake.Settings();
        settings.Networks.Reverse();
        var coordinator = new SwitchingCoordinator(Service(fake));
        foreach (var expected in new[] { "Profile-A", "Profile-B", "Profile-C", "Profile-A" })
        {
            var result = await coordinator.SwitchAsync(settings, null, default);
            Assert.Equal(expected, result!.ActiveProfileName);
            Assert.Equal(ConnectionState.Connected, result.State);
        }
    }

    [Fact]
    public async Task DisabledAndRemovedProfilesAreExcluded()
    {
        var fake = new FakeWiFiAdapter();
        var settings = fake.Settings();
        settings.Networks[1].Enabled = false;
        var coordinator = new SwitchingCoordinator(Service(fake));
        Assert.Equal("Profile-A", (await coordinator.SwitchAsync(settings, null, default))!.ActiveProfileName);
        Assert.Equal("Profile-C", (await coordinator.SwitchAsync(settings, null, default))!.ActiveProfileName);
        Assert.Equal("Profile-A", (await coordinator.SwitchAsync(settings, null, default))!.ActiveProfileName);
        fake.Profiles.RemoveAt(2);
        await Assert.ThrowsAsync<InvalidOperationException>(() => coordinator.SwitchAsync(settings, 3, default));
        await Assert.ThrowsAsync<InvalidOperationException>(() => coordinator.SwitchAsync(settings, 2, default));
    }

    [Theory]
    [InlineData(ConnectionState.Connected, "Unassigned")]
    [InlineData(ConnectionState.Disconnected, "Profile-B")]
    public async Task UnassignedOrDisconnectedStartsAtFirst(ConnectionState state, string profile)
    {
        var fake = new FakeWiFiAdapter { Status = new(FakeWiFiAdapter.AdapterId, state, profile) };
        var result = await new SwitchingCoordinator(Service(fake)).SwitchAsync(fake.Settings(), null, default);
        Assert.Equal("Profile-A", result!.ActiveProfileName);
    }

    [Fact]
    public async Task DirectSelectionRespectsNumberGaps()
    {
        var fake = new FakeWiFiAdapter();
        var settings = fake.Settings();
        settings.Networks[2].Number = 12;
        var coordinator = new SwitchingCoordinator(Service(fake));
        var result = await coordinator.SwitchAsync(settings, 12, default);
        Assert.Equal("Profile-C", Assert.Single(fake.Requests).ProfileName);
        Assert.Equal("Actual SSID", result!.ActiveSsid);
    }

    [Fact]
    public async Task AlreadyConnectedDoesNotIssueAnotherRequest()
    {
        var fake = new FakeWiFiAdapter { Status = new(FakeWiFiAdapter.AdapterId, ConnectionState.Connected, "Profile-B", "SSID-B") };
        var result = await new SwitchingCoordinator(Service(fake)).SwitchAsync(fake.Settings(), 2, default);
        Assert.Equal("Profile-B", result!.ActiveProfileName);
        Assert.Empty(fake.Requests);
    }

    [Fact]
    public async Task NoEnabledProfilesRejectsSwitch()
    {
        var fake = new FakeWiFiAdapter();
        var settings = fake.Settings();
        settings.Networks.ForEach(n => n.Enabled = false);
        var coordinator = new SwitchingCoordinator(Service(fake));
        await Assert.ThrowsAsync<InvalidOperationException>(() => coordinator.SwitchAsync(settings, null, default));
        Assert.False(coordinator.IsSwitching);
        Assert.Empty(fake.Requests);
    }

    [Fact]
    public async Task WrongActiveProfileTimesOutAndRefreshesActualState()
    {
        var fake = new FakeWiFiAdapter
        {
            ConfirmTarget = false,
            Status = new(FakeWiFiAdapter.AdapterId, ConnectionState.Connected, "Profile-A", "SSID-A")
        };
        var coordinator = new SwitchingCoordinator(Service(fake));
        var states = new List<ConnectionState>();
        coordinator.StatusChanged += (_, s) => states.Add(s.State);
        var result = await coordinator.SwitchAsync(fake.Settings(), 2, default);
        Assert.Equal(ConnectionState.Failed, result!.State);
        Assert.Equal("Profile-A", result.ActiveProfileName);
        Assert.Equal("Profile-B", result.RequestedProfileName);
        Assert.Contains("Waktu koneksi habis", result.ErrorMessage);
        Assert.Equal(new[] { ConnectionState.Connecting, ConnectionState.Failed }, states);
        Assert.True(fake.StatusReads >= 4);
        Assert.False(coordinator.IsSwitching);
    }

    [Fact]
    public async Task RequestFailurePreservesActualConnectionWithoutFallback()
    {
        var fake = new FakeWiFiAdapter
        {
            RequestError = new InvalidOperationException("Access denied"),
            Status = new(FakeWiFiAdapter.AdapterId, ConnectionState.Connected, "Profile-A", "SSID-A")
        };
        var result = await new SwitchingCoordinator(Service(fake)).SwitchAsync(fake.Settings(), 2, default);
        Assert.Equal(ConnectionState.Failed, result!.State);
        Assert.Equal("Access denied", result.ErrorMessage);
        Assert.Equal("SSID-A", result.ActiveSsid);
        Assert.Single(fake.Requests);
    }

    [Fact]
    public async Task ConcurrentClicksHaveOnlyOneRequestInFlight()
    {
        var fake = new FakeWiFiAdapter { RequestGate = new(TaskCreationOptions.RunContinuationsAsynchronously) };
        var coordinator = new SwitchingCoordinator(new WiFiService(fake));
        var first = coordinator.SwitchAsync(fake.Settings(), 1, default);
        await fake.Requested.Task.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.True(coordinator.IsSwitching);
        Assert.Null(await coordinator.SwitchAsync(fake.Settings(), 2, default));
        fake.RequestGate.SetResult();
        Assert.Equal(ConnectionState.Connected, (await first)!.State);
        Assert.Single(fake.Requests);
        Assert.False(coordinator.IsSwitching);
    }

    [Fact]
    public async Task CancellationReleasesLockAndNextRequestWorks()
    {
        var fake = new FakeWiFiAdapter { RequestGate = new(TaskCreationOptions.RunContinuationsAsynchronously) };
        var coordinator = new SwitchingCoordinator(new WiFiService(fake));
        using var cancellation = new CancellationTokenSource();
        var task = coordinator.SwitchAsync(fake.Settings(), 1, cancellation.Token);
        await fake.Requested.Task.WaitAsync(TimeSpan.FromSeconds(2));
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        Assert.False(coordinator.IsSwitching);
        fake.RequestGate.SetResult();
        Assert.Equal(ConnectionState.Connected, (await coordinator.SwitchAsync(fake.Settings(), 2, default))!.State);
    }

    [Fact]
    public async Task MultiAdapterRequiresSelectionAndUsesCorrectIdentity()
    {
        var fake = new FakeWiFiAdapter();
        var otherId = Guid.NewGuid();
        fake.Interfaces.Add(new(otherId, "Second adapter"));
        fake.Profiles.Add(new(otherId, "Profile-A"));
        var settings = fake.Settings();
        settings.SelectedInterfaceId = null;
        var coordinator = new SwitchingCoordinator(Service(fake));
        await Assert.ThrowsAsync<InvalidOperationException>(() => coordinator.SwitchAsync(settings, 1, default));
        settings.SelectedInterfaceId = otherId;
        var result = await coordinator.SwitchAsync(settings, 4, default);
        Assert.Equal(otherId, result!.InterfaceId);
        Assert.Equal(otherId, Assert.Single(fake.Requests).InterfaceId);
    }

    [Fact]
    public async Task ServiceRejectsMissingProfileBeforeRequest()
    {
        var fake = new FakeWiFiAdapter();
        var result = await Service(fake).ConnectAsync(new(FakeWiFiAdapter.AdapterId, "Missing"), default);
        Assert.Equal(ConnectionState.Failed, result.State);
        Assert.Empty(fake.Requests);
    }
}
