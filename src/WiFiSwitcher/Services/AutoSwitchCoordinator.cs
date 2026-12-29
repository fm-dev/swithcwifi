using WiFiSwitcher.Interfaces;
using WiFiSwitcher.Models;

namespace WiFiSwitcher.Services;

// Called on the application thread; TickAsync also re-reads focus before every request.
public sealed class AutoSwitchCoordinator : IDisposable
{
    private readonly IForegroundApplicationMonitor monitor;
    private readonly IWiFiService wifi;
    private readonly SwitchingCoordinator switching;
    private readonly TimeProvider clock;
    private AppSettings settings = new();
    private long focusSince;
    private long? lastRequest;
    private long revision;
    private long manualRevision;
    private bool handledFocus;
    private bool evaluating;
    private bool nativeRequestStarted;
    private bool disposed;
    private int pendingManual;
    public AutoSwitchState State { get; private set; }
    public ForegroundApplication? ActiveApplication { get; private set; }
    public string? Error { get; private set; }
    public bool IsPaused { get; private set; }
    public bool IsAutomaticSwitchInProgress => evaluating;
    public event EventHandler? Changed;

    public AutoSwitchCoordinator(IForegroundApplicationMonitor monitor, IWiFiService wifi,
        SwitchingCoordinator switching, TimeProvider? clock = null)
    {
        this.monitor = monitor;
        this.wifi = wifi;
        this.switching = switching;
        this.clock = clock ?? TimeProvider.System;
        monitor.ApplicationChanged += OnApplicationChanged;
    }

    public void Configure(AppSettings updated)
    {
        var wasEnabled = settings.AutoSwitch.Enabled;
        settings = updated;
        revision++;
        handledFocus = false;
        Error = null;
        if (!settings.AutoSwitch.Enabled)
        {
            IsPaused = false;
            monitor.Stop();
            ActiveApplication = null;
            SetState(AutoSwitchState.Off);
        }
        else if (IsPaused && wasEnabled) SetState(AutoSwitchState.Paused);
        else Resume();
    }

    public void Pause()
    {
        revision++;
        if (!settings.AutoSwitch.Enabled) return;
        IsPaused = true;
        monitor.Stop();
        SetState(AutoSwitchState.Paused);
    }

    public void Resume()
    {
        if (disposed || !settings.AutoSwitch.Enabled) return;
        IsPaused = false;
        Error = null;
        monitor.Start();
        Observe(monitor.GetCurrentApplication(), force: true);
    }

    private void OnApplicationChanged(object? sender, ForegroundApplication? app) => Observe(app);

    private void Observe(ForegroundApplication? app, bool force = false)
    {
        if (!force && string.Equals(ActiveApplication?.Identity, app?.Identity, StringComparison.OrdinalIgnoreCase)) return;
        ActiveApplication = app;
        focusSince = clock.GetTimestamp();
        revision++;
        handledFocus = false;
        Error = null;
        if (!IsPaused && settings.AutoSwitch.Enabled)
            SetState(nativeRequestStarted ? AutoSwitchState.Connecting : AutoSwitchState.Monitoring);
    }

    public async Task TickAsync(CancellationToken ct = default)
    {
        if (disposed || !settings.AutoSwitch.Enabled || IsPaused || evaluating || pendingManual > 0) return;
        Observe(monitor.GetCurrentApplication());
        var rule = ApplicationRuleService.Match(settings.AutoSwitch, ActiveApplication);
        if (rule is null || handledFocus || switching.IsSwitching ||
            clock.GetElapsedTime(focusSince) < TimeSpan.FromMilliseconds(settings.AutoSwitch.FocusDwellMilliseconds) ||
            (lastRequest is { } last && clock.GetElapsedTime(last) < TimeSpan.FromSeconds(settings.AutoSwitch.MinSwitchIntervalSeconds))) return;
        evaluating = true;
        var attempt = revision;
        var appIdentity = ActiveApplication!.Identity;
        WiFiProfile? target = null;
        bool StillEligible() => !disposed && !ct.IsCancellationRequested && settings.AutoSwitch.Enabled && !IsPaused && revision == attempt &&
            string.Equals(monitor.GetCurrentApplication()?.Identity, appIdentity, StringComparison.OrdinalIgnoreCase) &&
            ReferenceEquals(ApplicationRuleService.Match(settings.AutoSwitch, ActiveApplication), rule) &&
            (target is null || (rule.TargetProfileName == target.ProfileName &&
                (rule.TargetInterfaceId is null || rule.TargetInterfaceId == target.InterfaceId) &&
                settings.Networks.Any(n => n.Enabled && n.Number > 0 && ProfileAssignments.Matches(n, target))));
        try
        {
            var interfaces = await wifi.GetInterfacesAsync(ct);
            var profiles = await wifi.GetProfilesAsync(ct);
            if (!StillEligible()) return;
            target = ApplicationRuleService.ResolveTarget(settings, rule, profiles, interfaces)
                ?? throw new InvalidOperationException($"Target WiFi untuk {rule.DisplayName} tidak aktif atau tidak tersedia. Periksa Aturan aplikasi.");
            var result = await switching.SwitchToProfileAsync(settings, target, ct, StillEligible, () =>
            {
                lastRequest = clock.GetTimestamp();
                nativeRequestStarted = true;
                SetState(AutoSwitchState.Connecting);
            });
            if (attempt != revision || result is null) return;
            handledFocus = true;
            Error = result.State == ConnectionState.Failed ? result.ErrorMessage : null;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (attempt == revision) { handledFocus = true; Error = ex.Message; }
        }
        finally
        {
            evaluating = false;
            nativeRequestStarted = false;
            if (!disposed && settings.AutoSwitch.Enabled && !IsPaused)
                SetState(Error is null ? AutoSwitchState.Monitoring : AutoSwitchState.Error);
        }
    }

    public async Task<ConnectionStatus?> ManualSwitchAsync(int? number, CancellationToken ct)
    {
        Pause();
        var request = ++manualRevision;
        pendingManual++;
        try
        {
            return await switching.SwitchAsync(settings, number, ct, waitForTurn: true,
                canProceed: () => !disposed && request == manualRevision);
        }
        finally { pendingManual--; Changed?.Invoke(this, EventArgs.Empty); }
    }

    private void SetState(AutoSwitchState state)
    {
        State = state;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        revision++;
        manualRevision++;
        monitor.ApplicationChanged -= OnApplicationChanged;
        monitor.Stop();
        monitor.Dispose();
    }
}
