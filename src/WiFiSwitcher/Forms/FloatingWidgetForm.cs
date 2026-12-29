using Microsoft.Win32;
using WiFiSwitcher.Controls;
using WiFiSwitcher.Helpers;
using WiFiSwitcher.Infrastructure.Windows;
using WiFiSwitcher.Interfaces;
using WiFiSwitcher.Models;
using WiFiSwitcher.Services;

namespace WiFiSwitcher.Forms;

public sealed class FloatingWidgetForm : Form
{
    private readonly IWiFiService wifi;
    private readonly IConfigurationService configuration;
    private readonly SwitchingCoordinator switching;
    private readonly IHotkeyService hotkeys;
    private readonly StartupService startup;
    private readonly CancellationTokenSource lifetime = new();
    private readonly System.Windows.Forms.Timer timer = new();
    private readonly System.Windows.Forms.Timer autoTimer = new() { Interval = 250 };
    private readonly AutoSwitchCoordinator automation;
    private readonly CheckBox autoSwitch = new() { Text = "Auto Switch", AutoSize = true, Name = "AutoSwitchToggle", Margin = new Padding(0, 7, 12, 0) };
    private readonly Button pauseAuto = Theme.Button("Pause", 100);
    private readonly Label autoStatus = new() { Dock = DockStyle.Fill, AutoEllipsis = true, Name = "AutoSwitchStatus", ForeColor = Theme.Muted, Margin = Padding.Empty };
    private readonly ToolTip tooltips = new() { AutoPopDelay = 15000 };
    private readonly NotifyIcon tray = new();
    private readonly FlowLayoutPanel networks = new();
    private readonly ConnectionIndicator indicator = new();
    private readonly Label detail = new();
    private readonly Button cycle = Theme.Button("Switch →", 112);
    private readonly Button settingsButton = Theme.Button("Pengaturan", 100);
    private readonly Button pinButton = Theme.Button("Pin", 62);
    private readonly string? loadWarning;
    private readonly SemaphoreSlim pollingGate = new(1, 1);
    private AppSettings settings;
    private IReadOnlyList<WiFiProfile> profiles = [];
    private IReadOnlyList<WiFiInterface> interfaces = [];
    private ConnectionStatus current = new(null, ConnectionState.Unknown);
    private SettingsForm? settingsForm;
    private bool closing;
    private bool initialized;
    private bool automationConfigured;
    private bool renderingAutoState;
    private bool failureVisible;
    private string buttonSignature = "";

    public FloatingWidgetForm(IWiFiService wifi, IConfigurationService configuration,
        SwitchingCoordinator switching, IHotkeyService hotkeys, StartupService startup,
        SettingsLoadResult loaded, IForegroundApplicationMonitor? foregroundMonitor = null, TimeProvider? clock = null)
    {
        this.wifi = wifi;
        this.configuration = configuration;
        this.switching = switching;
        this.hotkeys = hotkeys;
        this.startup = startup;
        settings = loaded.Settings;
        automation = new(foregroundMonitor ?? new ForegroundWindowMonitor(), wifi, switching, clock);
        loadWarning = loaded.Warning;
        Text = "WiFi Switcher";
        Icon = AppBranding.Icon;
        FormBorderStyle = FormBorderStyle.None;
        Font = new Font("Segoe UI", 9.5f);
        BackColor = Theme.Background;
        ForeColor = Theme.Text;
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.Manual;
        ClientSize = new Size(460, 326);
        Padding = new Padding(16);
        BuildLayout();
        BuildTray();
        switching.StatusChanged += OnSwitchStatus;
        automation.Changed += (_, _) => { if (!closing) { RenderAutoState(); UpdateEnabled(); } };
        autoTimer.Tick += async (_, _) =>
        {
            await automation.TickAsync(lifetime.Token);
            if (!closing) UpdateEnabled();
        };
        timer.Tick += async (_, _) => await RefreshAsync();
        Shown += async (_, _) => await InitializeAsync();
        ResizeEnd += (_, _) => SavePosition();
        FormClosing += (_, _) =>
        {
            closing = true;
            timer.Stop();
            autoTimer.Stop();
            automation.Dispose();
            lifetime.Cancel();
            SavePosition();
        };
        FormClosed += (_, _) =>
        {
            switching.StatusChanged -= OnSwitchStatus;
            SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
            hotkeys.Dispose();
            timer.Dispose();
            autoTimer.Dispose();
            tooltips.Dispose();
            tray.Visible = false;
            tray.ContextMenuStrip?.Dispose();
            tray.Dispose();
        };
        SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
        Disposed += (_, _) => { automation.Dispose(); autoTimer.Dispose(); };
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 7 };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        var header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 5, RowCount = 1, Margin = Padding.Empty };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 42));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 70));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 42));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 42));
        var logo = new PictureBox
        {
            Name = "ApplicationLogo", Image = AppBranding.Logo, SizeMode = PictureBoxSizeMode.Zoom,
            Dock = DockStyle.Fill, Margin = new Padding(0, 3, 8, 7), Cursor = Cursors.SizeAll,
            AccessibleName = "Logo WiFi Switcher", TabStop = false
        };
        logo.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) WindowHelper.Drag(this); };
        var title = Theme.Label("WiFi Switcher");
        title.Font = new Font(Font.FontFamily, 12, FontStyle.Bold);
        title.Cursor = Cursors.SizeAll;
        title.Dock = DockStyle.Fill;
        title.TextAlign = ContentAlignment.MiddleLeft;
        title.Margin = Padding.Empty;
        title.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) WindowHelper.Drag(this); };
        header.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) WindowHelper.Drag(this); };
        pinButton.AccessibleName = "Ubah Selalu di atas";
        pinButton.Click += (_, _) =>
        {
            var previous = settings.AlwaysOnTop;
            settings.AlwaysOnTop = !previous;
            try { configuration.Save(settings); ApplyAppearance(); }
            catch (Exception ex) { settings.AlwaysOnTop = previous; ShowError(ex.Message); }
        };
        var hide = Theme.Button("−", 34);
        hide.AccessibleName = "Sembunyikan ke system tray";
        hide.Click += (_, _) => Hide();
        var exit = Theme.Button("×", 34);
        exit.AccessibleName = "Keluar dari WiFi Switcher";
        exit.Click += (_, _) => Close();
        tooltips.SetToolTip(hide, "Sembunyikan; buka kembali melalui system tray");
        tooltips.SetToolTip(exit, "Keluar");
        header.Controls.Add(logo, 0, 0);
        header.Controls.Add(title, 1, 0);
        header.Controls.Add(pinButton, 2, 0);
        header.Controls.Add(hide, 3, 0);
        header.Controls.Add(exit, 4, 0);
        root.Controls.Add(header, 0, 0);
        indicator.Dock = DockStyle.Fill;
        indicator.Margin = Padding.Empty;
        root.Controls.Add(indicator, 0, 1);
        networks.Dock = DockStyle.Fill;
        networks.AutoScroll = true;
        networks.WrapContents = true;
        networks.Margin = new Padding(0, 4, 0, 0);
        root.Controls.Add(networks, 0, 2);
        detail.Dock = DockStyle.Fill;
        detail.ForeColor = Theme.Muted;
        detail.AutoEllipsis = true;
        detail.TextAlign = ContentAlignment.MiddleLeft;
        detail.Margin = Padding.Empty;
        root.Controls.Add(detail, 0, 3);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
        cycle.Click += async (_, _) => await SwitchAsync(null);
        settingsButton.Click += (_, _) => OpenSettings();
        var refresh = Theme.Button("Perbarui", 96);
        refresh.Click += async (_, _) => { failureVisible = false; await RefreshAsync(); };
        actions.Controls.AddRange([cycle, settingsButton, refresh]);
        root.Controls.Add(actions, 0, 4);
        var autoActions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
        autoSwitch.CheckedChanged += (_, _) =>
        {
            if (renderingAutoState || closing) return;
            var updated = settings.Copy();
            updated.AutoSwitch.Enabled = autoSwitch.Checked;
            try { SaveSettings(updated); }
            catch (OperationCanceledException) { RenderAutoState(); }
            catch (Exception ex) { ShowError(ex.Message); RenderAutoState(); }
        };
        pauseAuto.Click += (_, _) => { if (automation.IsPaused) automation.Resume(); else automation.Pause(); };
        autoActions.Controls.AddRange([autoSwitch, pauseAuto]);
        root.Controls.Add(autoActions, 0, 5);
        root.Controls.Add(autoStatus, 0, 6);
        RenderAutoState();
        Controls.Add(root);
        Paint += (_, e) => ControlPaint.DrawBorder(e.Graphics, ClientRectangle, Theme.Border, ButtonBorderStyle.Solid);
    }

    private void BuildTray()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Tampilkan / sembunyikan", null, (_, _) => ToggleVisibility());
        menu.Items.Add("Pengaturan", null, (_, _) => OpenSettings());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Keluar", null, (_, _) => Close());
        tray.Icon = Icon;
        tray.Text = "WiFi Switcher";
        tray.ContextMenuStrip = menu;
        tray.DoubleClick += (_, _) => ToggleVisibility();
    }

    private async Task InitializeAsync()
    {
        initialized = true;
        tray.Visible = true;
        ApplyAppearance();
        Location = WindowHelper.VisiblePosition(settings.WidgetPosition, Size);
        ConfigureHotkeys();
        if (loadWarning is not null)
            MessageBox.Show(this, loadWarning, "Pemulihan pengaturan", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        await RefreshAsync();
        if (closing) return;
        // Settings imported without UI consent must not silently opt the user in.
        if (settings.AutoSwitch.Enabled && !settings.AutoSwitch.ConnectionImpactAcknowledged)
            settings.AutoSwitch.Enabled = false;
        ApplyAutoSettings();
        timer.Interval = settings.RefreshIntervalSeconds * 1000;
        timer.Start();
    }

    private void ApplyAppearance()
    {
        TopMost = settings.AlwaysOnTop;
        Opacity = settings.WidgetOpacity;
        pinButton.Text = settings.AlwaysOnTop ? "Pin ✓" : "Pin";
        pinButton.ForeColor = settings.AlwaysOnTop ? Theme.Accent : Theme.Muted;
    }

    private void ConfigureHotkeys()
    {
        var conflicts = hotkeys.Configure(Handle, settings.EnableGlobalHotkeys);
        if (conflicts.Count > 0)
            MessageBox.Show(this, "Pintasan tidak tersedia: " + string.Join(", ", conflicts) +
                ". Tutup aplikasi yang memakai pintasan tersebut, lalu simpan ulang Pengaturan.",
                "Konflik pintasan", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private async Task RefreshAsync()
    {
        if (closing || switching.IsSwitching || !await pollingGate.WaitAsync(0)) return;
        try
        {
            interfaces = await wifi.GetInterfacesAsync(lifetime.Token);
            profiles = await wifi.GetProfilesAsync(lifetime.Token);
            if (closing || switching.IsSwitching) return;
            ProfileAssignments.Merge(settings, profiles, interfaces);
            var id = ProfileAssignments.ResolveInterface(settings, interfaces);
            var actual = id is { } value
                ? await wifi.GetConnectionStatusAsync(value, lifetime.Token)
                : new ConnectionStatus(null, ConnectionState.Unknown);
            if (closing || switching.IsSwitching) return;
            // Keep a failure visible until a successful connection or explicit refresh.
            if (!failureVisible) current = actual;
            else current = current with { InterfaceId = actual.InterfaceId, ActiveProfileName = actual.ActiveProfileName, ActiveSsid = actual.ActiveSsid };
            RenderButtons(id);
            RenderStatus();
            if (!failureVisible)
                SetDetail(id is null ? "Buka Pengaturan untuk memilih adapter WiFi."
                    : networks.Controls.Count == 0 ? "Buka Pengaturan untuk mengaktifkan profil." : "Profil tersimpan · koneksi dikonfirmasi Windows");
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (!closing)
            {
                current = new(null, ConnectionState.Unknown);
                profiles = [];
                RenderButtons(null);
                ShowError(ex.Message);
            }
        }
        finally
        {
            pollingGate.Release();
            if (!closing) UpdateEnabled();
        }
    }

    private void RenderButtons(Guid? id)
    {
        var eligible = id is { } value ? ProfileAssignments.Eligible(settings, profiles, value) : [];
        var signature = string.Join("\n", eligible.Select(n => $"{n.InterfaceId}\0{n.ProfileName}\0{n.Number}\0{n.DisplayName}"));
        if (signature == buttonSignature && networks.Controls.Count == eligible.Count) return;
        buttonSignature = signature;
        networks.SuspendLayout();
        foreach (Control control in networks.Controls.Cast<Control>().ToArray())
        {
            tooltips.SetToolTip(control, null);
            control.Dispose();
        }
        foreach (var assignment in eligible)
        {
            var button = new NetworkButton(assignment);
            button.Click += async (_, _) => await SwitchAsync(assignment.Number);
            tooltips.SetToolTip(button, $"{assignment.Number}: {assignment.DisplayName}\nProfil Windows: {assignment.ProfileName}");
            networks.Controls.Add(button);
        }
        // shortcut: cap the visible area at four rows; additional profiles use scrolling.
        var rows = Math.Clamp((eligible.Count + 1) / 2, 1, 4);
        ClientSize = new Size(ClientSize.Width, (int)Math.Round((326 + (rows - 1) * 50) * DeviceDpi / 96.0));
        networks.ResumeLayout();
        Location = WindowHelper.VisiblePosition(new(Location.X, Location.Y), Size);
    }

    private void RenderStatus()
    {
        indicator.SetStatus(current);
        tooltips.SetToolTip(indicator, indicator.Text + (current.ErrorMessage is null ? "" : "\n" + current.ErrorMessage));
        foreach (var button in networks.Controls.OfType<NetworkButton>())
            button.SetActive(current.State == ConnectionState.Connected &&
                current.InterfaceId == button.Assignment.InterfaceId && current.ActiveProfileName == button.Assignment.ProfileName);
    }

    private void UpdateEnabled()
    {
        var enabled = !switching.IsSwitching && !closing;
        var manualEnabled = !closing && (enabled || automation.IsAutomaticSwitchInProgress);
        cycle.Enabled = manualEnabled && networks.Controls.Count > 0;
        networks.Enabled = manualEnabled;
        settingsButton.Enabled = enabled;
        pinButton.Enabled = enabled;
    }

    private async Task SwitchAsync(int? number)
    {
        if (closing || !automationConfigured || (switching.IsSwitching && !automation.IsAutomaticSwitchInProgress) || settingsForm is not null) return;
        failureVisible = false;
        try
        {
            var task = automation.ManualSwitchAsync(number, lifetime.Token);
            UpdateEnabled();
            var result = await task;
            if (closing || result is null) return;
            current = result;
            failureVisible = result.State == ConnectionState.Failed;
            RenderStatus();
            SetDetail(result.ErrorMessage ?? "Terhubung · koneksi dikonfirmasi Windows", failureVisible);
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
        catch (Exception ex) { if (!closing) ShowError(ex.Message); }
        finally { if (!closing) { UpdateEnabled(); await RefreshAsync(); } }
    }

    private void OnSwitchStatus(object? sender, ConnectionStatus status)
    {
        if (closing || IsDisposed) return;
        if (InvokeRequired) { BeginInvoke((Action)(() => OnSwitchStatus(sender, status))); return; }
        current = status;
        failureVisible = status.State == ConnectionState.Failed;
        RenderStatus();
        SetDetail(status.ErrorMessage ?? (status.State == ConnectionState.Connecting
            ? "Menunggu konfirmasi profil dari Windows…"
            : status.State == ConnectionState.Connected ? "Terhubung · koneksi dikonfirmasi Windows" : "Status koneksi diperbarui."),
            status.State == ConnectionState.Failed);
        UpdateEnabled();
    }

    private void ShowError(string error)
    {
        failureVisible = true;
        current = current with { State = ConnectionState.Failed, ErrorMessage = error };
        RenderStatus();
        SetDetail(error, true);
    }

    private void SetDetail(string text, bool error = false)
    {
        detail.Text = text;
        detail.ForeColor = error ? Theme.Red : Theme.Muted;
        tooltips.SetToolTip(detail, text);
    }

    private void OpenSettings()
    {
        if (closing) return;
        if (settingsForm is not null) { WindowHelper.ActivateDialog(settingsForm); return; }
        if (switching.IsSwitching) return;
        if (!Visible) Show();
        settingsForm = new SettingsForm(wifi, settings, SaveSettings) { TopMost = TopMost };
        try { settingsForm.ShowDialog(this); }
        finally { settingsForm.Dispose(); settingsForm = null; }
    }

    private void SaveSettings(AppSettings updated)
    {
        if (updated.AutoSwitch.Enabled && !updated.AutoSwitch.ConnectionImpactAcknowledged)
        {
            if (MessageBox.Show(this,
                "Auto Switch mengganti WiFi untuk seluruh komputer saat aplikasi aktif berubah. Query/transaksi SQL, VPN, API dan download dapat terputus. Aktifkan hanya pada jaringan yang diizinkan; gunakan Pause sebelum pekerjaan penting.\n\nAktifkan Auto Switch?",
                "Aktifkan Auto Switch", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                throw new OperationCanceledException("Auto Switch belum diaktifkan.");
            updated.AutoSwitch.ConnectionImpactAcknowledged = true;
        }
        updated.WidgetPosition = new(Location.X, Location.Y);
        // Registry failure must not silently claim the startup option was saved.
        var startupChanged = updated.RunOnStartup != settings.RunOnStartup;
        if (startupChanged) startup.SetEnabled(updated.RunOnStartup);
        try { configuration.Save(updated); }
        catch
        {
            if (startupChanged) startup.SetEnabled(settings.RunOnStartup);
            throw;
        }
        settings = updated.Copy();
        ApplyAutoSettings();
        failureVisible = false;
        buttonSignature = "";
        ApplyAppearance();
        ConfigureHotkeys();
        timer.Interval = settings.RefreshIntervalSeconds * 1000;
        RenderButtons(ProfileAssignments.ResolveInterface(settings, interfaces));
        RenderStatus();
        UpdateEnabled();
        _ = RefreshAsync();
    }

    private void ApplyAutoSettings()
    {
        automation.Configure(settings);
        automationConfigured = true;
        autoTimer.Enabled = settings.AutoSwitch.Enabled;
        RenderAutoState();
    }

    private void RenderAutoState()
    {
        renderingAutoState = true;
        autoSwitch.Checked = settings.AutoSwitch.Enabled;
        renderingAutoState = false;
        pauseAuto.Enabled = settings.AutoSwitch.Enabled && !closing;
        pauseAuto.Text = automation.IsPaused ? "Resume" : "Pause";
        autoStatus.Text = $"Auto: {automation.State} · Aplikasi: {automation.ActiveApplication?.DisplayName ?? "—"}" +
            (automation.Error is null ? "" : $"\n{automation.Error}");
        autoStatus.ForeColor = automation.State == AutoSwitchState.Error ? Theme.Red : Theme.Muted;
        tooltips.SetToolTip(autoStatus, autoStatus.Text);
    }

    private void SavePosition()
    {
        if (!initialized) return;
        settings.WidgetPosition = new(Location.X, Location.Y);
        try { configuration.Save(settings); }
        catch (Exception ex)
        {
            if (!closing) ShowError("Posisi gagal disimpan: " + ex.Message);
            else MessageBox.Show("Pengaturan gagal disimpan: " + ex.Message, "WiFi Switcher", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void ToggleVisibility()
    {
        if (settingsForm is not null) { OpenSettings(); return; }
        if (Visible) Hide();
        else
        {
            Location = WindowHelper.VisiblePosition(new(Location.X, Location.Y), Size);
            Show();
            Activate();
        }
    }

    private void OnDisplayChanged(object? sender, EventArgs e)
    {
        if (!closing && IsHandleCreated)
            BeginInvoke((Action)(() => { if (!closing) Location = WindowHelper.VisiblePosition(new(Location.X, Location.Y), Size); }));
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == 0x0312 && hotkeys.TryGetAction(message.WParam.ToInt32(), out var action))
        {
            if (action == -1) ToggleVisibility();
            else if (action == 0) _ = SwitchAsync(null);
            else if (networks.Controls.OfType<NetworkButton>().Any(b => b.Assignment.Number == action)) _ = SwitchAsync(action);
        }
        base.WndProc(ref message);
    }
}
