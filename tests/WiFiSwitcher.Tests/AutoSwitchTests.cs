using WiFiSwitcher.Interfaces;
using WiFiSwitcher.Models;
using WiFiSwitcher.Services;
using Xunit;

namespace WiFiSwitcher.Tests;

internal sealed class FakeForegroundMonitor : IForegroundApplicationMonitor
{
    internal ForegroundApplication? Current { get; private set; }
    internal bool Running { get; private set; }
    internal bool Disposed { get; private set; }
    public event EventHandler<ForegroundApplication?>? ApplicationChanged;
    public ForegroundApplication? GetCurrentApplication() => Current;
    public void Start() => Running = true;
    public void Stop() => Running = false;
    public void Dispose() { Running = false; Disposed = true; }
    internal void Focus(ForegroundApplication? app, bool notify = true)
    {
        Current = app;
        if (Running && notify) ApplicationChanged?.Invoke(this, app);
    }
}

internal sealed class ManualTimeProvider : TimeProvider
{
    private long ticks;
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;
    public override long GetTimestamp() => ticks;
    internal void Advance(int milliseconds) => ticks += TimeSpan.FromMilliseconds(milliseconds).Ticks;
}

public sealed class AutoSwitchTests
{
    internal static readonly ForegroundApplication Sql = new("SQL Server Management Studio", "ssms.exe", @"C:\Apps\SSMS.exe");
    internal static readonly ForegroundApplication Edge = new("Microsoft Edge", "msedge.exe", @"C:\Apps\msedge.exe");
    private static readonly ForegroundApplication Other = new("Other", "other.exe", @"C:\Apps\other.exe");

    internal static ApplicationWiFiRule Rule(ForegroundApplication app, string target) => new()
    {
        DisplayName = app.DisplayName, ExecutablePath = app.ExecutablePath, ProcessName = app.ProcessName,
        TargetInterfaceId = FakeWiFiAdapter.AdapterId, TargetProfileName = target
    };

    private sealed class Session : IDisposable
    {
        internal FakeWiFiAdapter Adapter { get; } = new();
        internal FakeForegroundMonitor Monitor { get; } = new();
        internal ManualTimeProvider Clock { get; } = new();
        internal AppSettings Settings { get; }
        internal AutoSwitchCoordinator Auto { get; }

        internal Session(bool enabled = true)
        {
            Settings = Adapter.Settings();
            Settings.AutoSwitch.Enabled = enabled;
            Settings.AutoSwitch.Rules = [Rule(Sql, "Profile-B"), Rule(Edge, "Profile-A")];
            var wifi = new WiFiService(Adapter, TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(2));
            Auto = new(Monitor, wifi, new(wifi), Clock);
            Auto.Configure(Settings);
        }

        internal async Task Dwell(ForegroundApplication? app, int milliseconds = 1500)
        {
            Monitor.Focus(app);
            Clock.Advance(milliseconds);
            await Auto.TickAsync();
        }

        public void Dispose() => Auto.Dispose();
    }

    [Fact]
    public async Task OffDoesNotMonitorOrSwitchAndManualControlsStillWork()
    {
        using var s = new Session(enabled: false);
        await s.Dwell(Sql, 30000);
        Assert.Empty(s.Adapter.Requests);
        Assert.False(s.Monitor.Running);
        Assert.Equal(AutoSwitchState.Off, s.Auto.State);
        Assert.Equal("Profile-B", (await s.Auto.ManualSwitchAsync(2, default))!.ActiveProfileName);
        Assert.Equal(AutoSwitchState.Off, s.Auto.State);
    }

    [Fact]
    public async Task StableFocusDebouncesAndConnectsVerifiedMappedNetwork()
    {
        using var s = new Session();
        await s.Dwell(Sql, 1499);
        Assert.Empty(s.Adapter.Requests);
        s.Clock.Advance(1);
        await s.Auto.TickAsync();
        Assert.Equal("Profile-B", Assert.Single(s.Adapter.Requests).ProfileName);
        Assert.Equal(ConnectionState.Connected, s.Adapter.Status.State);
        Assert.Equal(AutoSwitchState.Monitoring, s.Auto.State);
        await s.Dwell(Edge, 10000);
        Assert.Equal(new[] { "Profile-B", "Profile-A" }, s.Adapter.Requests.Select(p => p.ProfileName));
    }

    [Fact]
    public async Task RapidFocusChangesRestartDwellAndOnlyLatestAppWins()
    {
        using var s = new Session();
        await s.Dwell(Sql, 1000);
        await s.Dwell(Edge, 1000);
        Assert.Empty(s.Adapter.Requests);
        s.Clock.Advance(500);
        await s.Auto.TickAsync();
        Assert.Equal("Profile-A", Assert.Single(s.Adapter.Requests).ProfileName);
    }

    [Fact]
    public async Task CooldownRevalidatesOnlyLatestFocusAndUnmappedAppCancelsPendingTarget()
    {
        using var s = new Session();
        await s.Dwell(Sql);
        await s.Dwell(Edge);
        Assert.Single(s.Adapter.Requests);
        await s.Dwell(Other, 12000);
        Assert.Single(s.Adapter.Requests);
        await s.Dwell(Edge);
        Assert.Equal("Profile-A", s.Adapter.Requests.Last().ProfileName);
        Assert.Equal(2, s.Adapter.Requests.Count);
    }

    [Fact]
    public async Task CooldownKeepsLatestMappedTargetUntilMinimumIntervalExpires()
    {
        using var s = new Session();
        s.Settings.AutoSwitch.Rules.Add(Rule(Other, "Profile-C"));
        await s.Dwell(Sql);
        await s.Dwell(Edge, 2000);
        await s.Dwell(Other, 2000);
        Assert.Single(s.Adapter.Requests);
        s.Clock.Advance(5999);
        await s.Auto.TickAsync();
        Assert.Single(s.Adapter.Requests);
        s.Clock.Advance(1);
        await s.Auto.TickAsync();
        Assert.Equal(new[] { "Profile-B", "Profile-C" }, s.Adapter.Requests.Select(p => p.ProfileName));
    }

    [Fact]
    public async Task TabAndWindowTitleChangesWithinSameExecutableDoNotRetrigger()
    {
        using var s = new Session();
        await s.Dwell(Edge);
        s.Adapter.Status = new(FakeWiFiAdapter.AdapterId, ConnectionState.Disconnected);
        await s.Dwell(Edge with { DisplayName = "Another tab" }, 30000);
        Assert.Single(s.Adapter.Requests);
    }

    [Fact]
    public async Task UnknownWidgetAndUnapprovedPathlessApplicationsKeepCurrentWifi()
    {
        using var s = new Session();
        await s.Dwell(null);
        await s.Dwell(Other);
        await s.Dwell(Sql with { ExecutablePath = null });
        Assert.Empty(s.Adapter.Requests);
    }

    [Fact]
    public async Task NameOnlyMatchingRequiresAnExplicitRule()
    {
        using var s = new Session();
        var rule = s.Settings.AutoSwitch.Rules[0];
        rule.MatchType = ApplicationMatchType.ProcessName;
        await s.Dwell(Sql with { ExecutablePath = null });
        Assert.Equal("Profile-B", Assert.Single(s.Adapter.Requests).ProfileName);
    }

    [Fact]
    public async Task ManualOverrideWaitsForNativeConnectionAndOnlyLatestManualTargetExecutes()
    {
        using var s = new Session();
        s.Adapter.RequestGate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        s.Monitor.Focus(Sql);
        s.Clock.Advance(1500);
        var automatic = s.Auto.TickAsync();
        await s.Adapter.Requested.Task.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.True(s.Auto.IsAutomaticSwitchInProgress);
        var superseded = s.Auto.ManualSwitchAsync(3, default);
        var latest = s.Auto.ManualSwitchAsync(1, default);
        Assert.True(s.Auto.IsPaused);
        Assert.Single(s.Adapter.Requests);
        s.Adapter.RequestGate.SetResult();
        await automatic;
        Assert.Null(await superseded);
        Assert.Equal("Profile-A", (await latest)!.ActiveProfileName);
        Assert.Equal(new[] { "Profile-B", "Profile-A" }, s.Adapter.Requests.Select(p => p.ProfileName));
        Assert.Equal(AutoSwitchState.Paused, s.Auto.State);
        await s.Dwell(Sql, 30000);
        Assert.Equal(2, s.Adapter.Requests.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PauseAndOffSuppressPendingDwellAndReleaseMonitor(bool disable)
    {
        using var s = new Session();
        await s.Dwell(Sql, 1000);
        if (disable) { s.Settings.AutoSwitch.Enabled = false; s.Auto.Configure(s.Settings); }
        else s.Auto.Pause();
        s.Clock.Advance(30000);
        await s.Auto.TickAsync();
        Assert.Empty(s.Adapter.Requests);
        Assert.False(s.Monitor.Running);
        Assert.Equal(disable ? AutoSwitchState.Off : AutoSwitchState.Paused, s.Auto.State);
    }

    [Fact]
    public async Task OffDuringNativeConnectionLetsItSettleWithoutAnotherRequest()
    {
        using var s = new Session();
        s.Adapter.RequestGate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        s.Monitor.Focus(Sql);
        s.Clock.Advance(1500);
        var automatic = s.Auto.TickAsync();
        await s.Adapter.Requested.Task.WaitAsync(TimeSpan.FromSeconds(2));
        s.Settings.AutoSwitch.Enabled = false;
        s.Auto.Configure(s.Settings);
        s.Adapter.RequestGate.SetResult();
        await automatic;
        Assert.Single(s.Adapter.Requests);
        Assert.Equal(ConnectionState.Connected, s.Adapter.Status.State);
        Assert.Equal(AutoSwitchState.Off, s.Auto.State);
        Assert.False(s.Monitor.Running);
    }

    [Fact]
    public async Task ResumeReevaluatesOnlyCurrentForegroundApplication()
    {
        using var s = new Session();
        await s.Auto.ManualSwitchAsync(3, default);
        s.Monitor.Focus(Sql);
        s.Monitor.Focus(Edge);
        s.Auto.Resume();
        s.Clock.Advance(1500);
        await s.Auto.TickAsync();
        Assert.Equal(new[] { "Profile-C", "Profile-A" }, s.Adapter.Requests.Select(p => p.ProfileName));
        Assert.True(s.Monitor.Running);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DisabledOrRemovedTargetShowsErrorWithoutRequestOrRetryLoop(bool removed)
    {
        using var s = new Session();
        if (removed) s.Adapter.Profiles.RemoveAt(1);
        else s.Settings.Networks[1].Enabled = false;
        await s.Dwell(Sql);
        Assert.Empty(s.Adapter.Requests);
        Assert.Equal(AutoSwitchState.Error, s.Auto.State);
        Assert.Contains("tidak aktif atau tidak tersedia", s.Auto.Error);
        s.Clock.Advance(30000);
        await s.Auto.TickAsync();
        Assert.Empty(s.Adapter.Requests);
    }

    [Fact]
    public async Task DisabledRuleDoesNotSwitch()
    {
        using var s = new Session();
        s.Settings.AutoSwitch.Rules[0].Enabled = false;
        await s.Dwell(Sql);
        Assert.Empty(s.Adapter.Requests);
    }

    [Fact]
    public async Task RenumberingDoesNotChangeStableTargetIdentity()
    {
        using var s = new Session();
        s.Settings.Networks[1].Number = 9;
        await s.Dwell(Sql);
        Assert.Equal("Profile-B", Assert.Single(s.Adapter.Requests).ProfileName);
    }

    [Fact]
    public async Task RuleUsesItsOwnAdapterAndAmbiguousLegacyIdentityIsRejected()
    {
        using var s = new Session();
        var other = Guid.NewGuid();
        s.Adapter.Interfaces.Add(new(other, "Other adapter"));
        s.Adapter.Profiles.Add(new(other, "Profile-B"));
        s.Settings.Networks.Add(new() { InterfaceId = other, ProfileName = "Profile-B", Number = 4, Enabled = true });
        s.Settings.AutoSwitch.Rules[0].TargetInterfaceId = null;
        await s.Dwell(Sql);
        Assert.Empty(s.Adapter.Requests);
        s.Settings.AutoSwitch.Rules[0].TargetInterfaceId = other;
        s.Auto.Resume();
        s.Clock.Advance(1500);
        await s.Auto.TickAsync();
        Assert.Equal(other, Assert.Single(s.Adapter.Requests).InterfaceId);
    }

    [Fact]
    public async Task AlreadyConnectedDoesNotIssueRedundantNativeRequest()
    {
        using var s = new Session();
        s.Adapter.Status = new(FakeWiFiAdapter.AdapterId, ConnectionState.Connected, "Profile-B", "Actual SSID");
        await s.Dwell(Sql);
        Assert.Empty(s.Adapter.Requests);
        Assert.Equal(AutoSwitchState.Monitoring, s.Auto.State);
    }

    [Fact]
    public async Task FailureKeepsActualConnectionAndNeedsFreshFocusBeforeRetry()
    {
        using var s = new Session();
        s.Adapter.RequestError = new InvalidOperationException("Access denied");
        s.Adapter.Status = new(FakeWiFiAdapter.AdapterId, ConnectionState.Connected, "Profile-A", "Original SSID");
        await s.Dwell(Sql);
        Assert.Equal(AutoSwitchState.Error, s.Auto.State);
        Assert.Equal("Access denied", s.Auto.Error);
        Assert.Equal("Profile-A", s.Adapter.Status.ActiveProfileName);
        for (var i = 0; i < 3; i++) { s.Clock.Advance(30000); await s.Auto.TickAsync(); }
        Assert.Single(s.Adapter.Requests);
        await s.Dwell(Other);
        await s.Dwell(Sql);
        Assert.Equal(2, s.Adapter.Requests.Count);
    }

    [Theory]
    [InlineData("pause")]
    [InlineData("off")]
    [InlineData("focus")]
    [InlineData("disable-target")]
    public async Task PreflightIsRevalidatedImmediatelyBeforeNativeConnection(string action)
    {
        using var s = new Session();
        var waiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        s.Adapter.BeforeStatusRead = count =>
        {
            if (count != 2) return Task.CompletedTask;
            waiting.SetResult();
            return release.Task;
        };
        s.Monitor.Focus(Sql);
        s.Clock.Advance(1500);
        var task = s.Auto.TickAsync();
        await waiting.Task.WaitAsync(TimeSpan.FromSeconds(2));
        switch (action)
        {
            case "pause": s.Auto.Pause(); break;
            case "off": s.Settings.AutoSwitch.Enabled = false; s.Auto.Configure(s.Settings); break;
            case "focus": s.Monitor.Focus(Other, notify: false); break;
            case "disable-target": s.Settings.Networks[1].Enabled = false; break;
        }
        release.SetResult();
        await task;
        Assert.Empty(s.Adapter.Requests);
    }

    [Fact]
    public async Task ManualOverrideDuringAutomaticPreflightSuppressesNativeAutoRequest()
    {
        using var s = new Session();
        var waiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        s.Adapter.BeforeStatusRead = count =>
        {
            if (count != 2) return Task.CompletedTask;
            waiting.SetResult();
            return release.Task;
        };
        s.Monitor.Focus(Sql);
        s.Clock.Advance(1500);
        var automatic = s.Auto.TickAsync();
        await waiting.Task.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.True(s.Auto.IsAutomaticSwitchInProgress);
        var manual = s.Auto.ManualSwitchAsync(1, default);
        Assert.False(manual.IsCompleted);
        release.SetResult();
        await automatic;
        Assert.Equal("Profile-A", (await manual)!.ActiveProfileName);
        Assert.Equal("Profile-A", Assert.Single(s.Adapter.Requests).ProfileName);
        Assert.True(s.Auto.IsPaused);
    }

    [Fact]
    public async Task FocusChangesDuringConnectionAreSerializedAndLatestTargetIsRevalidated()
    {
        using var s = new Session();
        s.Adapter.RequestGate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        s.Monitor.Focus(Sql);
        s.Clock.Advance(1500);
        var first = s.Auto.TickAsync();
        await s.Adapter.Requested.Task.WaitAsync(TimeSpan.FromSeconds(2));
        s.Monitor.Focus(Edge);
        s.Clock.Advance(10000);
        await s.Auto.TickAsync();
        Assert.Single(s.Adapter.Requests);
        s.Adapter.RequestGate.SetResult();
        await first;
        await s.Auto.TickAsync();
        Assert.Equal(new[] { "Profile-B", "Profile-A" }, s.Adapter.Requests.Select(p => p.ProfileName));
    }

    [Fact]
    public async Task SavingOtherSettingsDoesNotResumeManualPauseAndDisposeStopsMonitoring()
    {
        using var s = new Session();
        await s.Auto.ManualSwitchAsync(3, default);
        var updated = s.Settings.Copy();
        updated.Networks[1].DisplayName = "Renamed";
        s.Auto.Configure(updated);
        Assert.Equal(AutoSwitchState.Paused, s.Auto.State);
        s.Auto.Dispose();
        s.Auto.Resume();
        await s.Dwell(Sql, 30000);
        Assert.Single(s.Adapter.Requests);
        Assert.True(s.Monitor.Disposed);
    }
}
