using Microsoft.Win32;
using System.Drawing.Drawing2D;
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
    private readonly CheckBox autoSwitch = new CapsuleToggle { Name = "AutoSwitchToggle" };
    private readonly System.Windows.Forms.Timer pulseTimer = new() { Interval = 50 };
    private readonly System.Windows.Forms.Timer notchTimer = new() { Interval = 100 };
    private readonly NotchHeader notchHeader = new();
    private readonly TableLayoutPanel islandLayout = new();
    private readonly TableLayoutPanel actions = new();
    private readonly Label autoStatus = new() { Dock = DockStyle.Fill, AutoEllipsis = true, Name = "AutoSwitchStatus", ForeColor = Theme.Muted, Margin = Padding.Empty };
    private readonly ToolTip tooltips = new() { AutoPopDelay = 15000 };
    private readonly NotifyIcon tray = new();
    private readonly ToolStripMenuItem lightTheme = new("Light mode") { Name = "LightTheme" };
    private readonly ToolStripMenuItem darkTheme = new("Dark mode") { Name = "DarkTheme" };
    private readonly FlowLayoutPanel networks = new();
    private readonly EmptyNetworkPanel emptyNetworks = new();
    private readonly WiFiSymbol signalIcon = new();
    private readonly TableLayoutPanel profileCaption = new();
    private readonly ConnectionIndicator indicator = new();
    private readonly Label detail = new();
    private readonly Button cycle = IslandButton("Alihkan", 200);
    private readonly Button settingsButton = IslandButton("⚙  Pengaturan", 104);
    private readonly Button refreshButton = IslandButton("Perbarui", 88);
    private readonly Button pinButton = IslandButton("Pin", 54);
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
    private bool expanded;
    private bool pointerWasInside;
    private long pointerLeftAt;
    private Screen dockScreen;
    private NetworkAssignment? selectedNetwork;
    private bool showDetail;
    private WidgetPosition? preferredPosition;
    private bool dragging;
    private bool changingLayout;
    private HorizontalAlignment dockAlignment = HorizontalAlignment.Center;
    private bool SideDocked => dockAlignment != HorizontalAlignment.Center;
    private Size HorizontalCompactSize => new(Dpi(300), Dpi(36));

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
        Theme.LightMode = settings.LightMode;
        preferredPosition = settings.WidgetPosition;
        dockScreen = settings.WidgetPosition is { } saved
            ? Screen.FromPoint(new Point(saved.X, saved.Y)) : Screen.PrimaryScreen!;
        automation = new(foregroundMonitor ?? new ForegroundWindowMonitor(), wifi, switching, clock);
        loadWarning = loaded.Warning;
        SuspendLayout();
        Text = "WiFi Switcher";
        Icon = AppBranding.Icon;
        FormBorderStyle = FormBorderStyle.None;
        MaximizeBox = false;
        MinimizeBox = false;
        Font = new Font("Segoe UI", 9f);
        BackColor = CapsuleDrawing.Background;
        ForeColor = Theme.Text;
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.Manual;
        DoubleBuffered = true;
        ShowInTaskbar = false;
        TopMost = settings.AlwaysOnTop;
        ClientSize = new Size(300, 36);
        Padding = new Padding(16, 12, 16, 12);
        BuildLayout();
        BuildTray();
        Theme.Apply(this, widget: true);
        notchTimer.Tick += (_, _) => UpdateNotchInteraction();
        VisibleChanged += (_, _) =>
        {
            notchTimer.Enabled = Visible && !closing;
            RestoreTopLayer();
        };
        pulseTimer.Tick += (_, _) => Invalidate();
        VisibleChanged += (_, _) => UpdatePulse();
        switching.StatusChanged += OnSwitchStatus;
        automation.Changed += (_, _) => { if (!closing) { RenderAutoState(); UpdateEnabled(); } };
        autoTimer.Tick += async (_, _) =>
        {
            await automation.TickAsync(lifetime.Token);
            if (!closing) UpdateEnabled();
        };
        timer.Tick += async (_, _) => await RefreshAsync();
        Shown += async (_, _) => await InitializeAsync();
        ResizeEnd += (_, _) => { if (!dragging) CaptureMovedPosition(); };
        FormClosing += (_, _) =>
        {
            closing = true;
            timer.Stop();
            autoTimer.Stop();
            pulseTimer.Stop();
            notchTimer.Stop();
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
            pulseTimer.Dispose();
            notchTimer.Dispose();
            tooltips.Dispose();
            tray.Visible = false;
            tray.ContextMenuStrip?.Dispose();
            tray.Dispose();
        };
        SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
        Disposed += (_, _) => { automation.Dispose(); autoTimer.Dispose(); pulseTimer.Dispose(); notchTimer.Dispose(); };
        AutoScaleDimensions = new SizeF(96, 96);
        ResumeLayout(false);
    }

    private void BuildLayout()
    {
        var root = islandLayout;
        root.Dock = DockStyle.Fill;
        root.ColumnCount = 1;
        root.RowCount = 6;
        root.Margin = Padding.Empty;
        root.BackColor = Color.Transparent;
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 0));
        var header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 5, RowCount = 1, Margin = Padding.Empty };
        header.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 44));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 60));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 30));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 30));
        signalIcon.Name = "ApplicationLogo";
        signalIcon.Dock = DockStyle.Fill;
        signalIcon.Margin = new Padding(0, 4, 8, 8);
        signalIcon.AccessibleName = "Status sinyal WiFi";
        signalIcon.Cursor = Cursors.SizeAll;
        signalIcon.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) DragWidget(); };
        var title = Theme.Label("WiFi Switcher");
        title.Font = new Font(Font.FontFamily, 10f, FontStyle.Bold);
        title.Dock = DockStyle.Fill;
        title.TextAlign = ContentAlignment.MiddleLeft;
        title.Margin = Padding.Empty;
        title.Cursor = Cursors.SizeAll;
        title.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) DragWidget(); };
        tooltips.SetToolTip(title, "Geser untuk memindahkan widget · Escape untuk meringkas");
        header.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) DragWidget(); };
        pinButton.AccessibleName = "Ubah Selalu di atas";
        pinButton.Click += (_, _) =>
        {
            var previous = settings.AlwaysOnTop;
            settings.AlwaysOnTop = !previous;
            try { configuration.Save(settings); ApplyAppearance(); }
            catch (Exception ex) { settings.AlwaysOnTop = previous; ShowError(ex.Message); }
        };
        pinButton.Font = new Font(Font.FontFamily, 7.5f);
        pinButton.Margin = new Padding(0, 10, 6, 14);
        var collapse = IslandButton("−", 24);
        collapse.Name = "CollapseWidgetButton";
        collapse.AccessibleName = "Ringkas kembali ke kapsul";
        collapse.Click += (_, _) => SetExpanded(false);
        var exit = IslandButton("×", 24);
        exit.AccessibleName = "Keluar dari WiFi Switcher";
        exit.Click += (_, _) => Close();
        tooltips.SetToolTip(collapse, "Ringkas kembali ke kapsul di posisi semula");
        tooltips.SetToolTip(exit, "Keluar");
        foreach (var button in new[] { pinButton, collapse, exit })
        {
            button.Dock = DockStyle.Fill;
            button.Margin = new Padding(0, 10, 6, 14);
            ((CapsuleButton)button).CornerRadius = 100;
        }
        var identity = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty };
        identity.RowStyles.Add(new RowStyle(SizeType.Absolute, 20));
        identity.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        identity.Controls.Add(title, 0, 0);
        indicator.Dock = DockStyle.Fill;
        indicator.Margin = Padding.Empty;
        indicator.Font = new Font(Font.FontFamily, 7.5f);
        indicator.Cursor = Cursors.SizeAll;
        indicator.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) DragWidget(); };
        identity.Controls.Add(indicator, 0, 1);
        header.Controls.Add(signalIcon, 0, 0);
        header.Controls.Add(identity, 1, 0);
        header.Controls.Add(pinButton, 2, 0);
        header.Controls.Add(collapse, 3, 0);
        header.Controls.Add(exit, 4, 0);
        root.Controls.Add(header, 0, 0);
        header.Paint += (_, e) => PaintSeparator(header, e);
        profileCaption.Dock = DockStyle.Fill;
        profileCaption.ColumnCount = 2;
        profileCaption.RowCount = 1;
        profileCaption.Margin = Padding.Empty;
        profileCaption.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        profileCaption.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        profileCaption.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var profilesTitle = Theme.Label("Profil WiFi", true);
        var profilesHint = Theme.Label("Pilih jaringan", true);
        foreach (var label in new[] { profilesTitle, profilesHint })
        {
            label.Font = new Font(Font.FontFamily, 7.5f);
            label.Dock = DockStyle.Fill;
            label.Margin = Padding.Empty;
            label.TextAlign = ContentAlignment.MiddleLeft;
        }
        profilesHint.TextAlign = ContentAlignment.MiddleRight;
        profileCaption.Controls.Add(profilesTitle, 0, 0);
        profileCaption.Controls.Add(profilesHint, 1, 0);
        root.Controls.Add(profileCaption, 0, 1);
        networks.Dock = DockStyle.Fill;
        networks.AutoScroll = true;
        networks.WrapContents = true;
        networks.Margin = Padding.Empty;
        var networkArea = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 4) };
        networkArea.Controls.Add(networks);
        networkArea.Controls.Add(emptyNetworks);
        root.Controls.Add(networkArea, 0, 2);
        detail.Dock = DockStyle.Fill;
        detail.ForeColor = Theme.Muted;
        detail.AutoEllipsis = true;
        detail.Margin = Padding.Empty;
        detail.Font = new Font(Font.FontFamily, 7.5f);
        detail.TextAlign = ContentAlignment.MiddleLeft;
        actions.Dock = DockStyle.Fill;
        actions.Name = "WidgetActions";
        actions.ColumnCount = 3;
        actions.RowCount = 1;
        actions.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 26));
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24));
        actions.Margin = Padding.Empty;
        cycle.Name = "SwitchNetworkButton";
        cycle.Click += async (_, _) =>
        {
            if (networks.Controls.Count == 0) OpenSettings();
            else if (selectedNetwork is not null) await SwitchAsync(selectedNetwork.Number);
        };
        settingsButton.Click += (_, _) => OpenSettings();
        refreshButton.Click += async (_, _) => { failureVisible = false; await RefreshAsync(); };
        foreach (var button in new[] { cycle, settingsButton, refreshButton })
        {
            button.Font = new Font(Font.FontFamily, 8f);
            button.Dock = DockStyle.Fill;
            button.Margin = new Padding(button == cycle ? 0 : 4, 4, button == refreshButton ? 0 : 4, 6);
            actions.Controls.Add(button, button == cycle ? 0 : button == settingsButton ? 1 : 2, 0);
        }
        root.Controls.Add(actions, 0, 3);
        AcceptButton = cycle;
        autoSwitch.CheckedChanged += (_, _) =>
        {
            if (renderingAutoState || closing) return;
            if (autoSwitch.Checked && automation.IsPaused)
            {
                automation.Resume();
                return;
            }
            var updated = settings.Copy();
            updated.AutoSwitch.Enabled = autoSwitch.Checked;
            try { SaveSettings(updated); }
            catch (OperationCanceledException) { RenderAutoState(); }
            catch (Exception ex) { ShowError(ex.Message); RenderAutoState(); }
        };
        var autoActions = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty,
            Padding = new Padding(0, 8, 0, 0), Name = "WidgetAutomation"
        };
        autoActions.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        autoActions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        autoActions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 42));
        autoSwitch.Dock = DockStyle.Fill;
        autoSwitch.Margin = new Padding(0, 14, 0, 14);
        var autoIdentity = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty };
        autoIdentity.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        autoIdentity.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        var autoTitle = Theme.Label("Auto Switch");
        autoTitle.Font = new Font(Font.FontFamily, 8.5f, FontStyle.Bold);
        autoTitle.Dock = DockStyle.Fill;
        autoTitle.TextAlign = ContentAlignment.BottomLeft;
        autoTitle.Margin = Padding.Empty;
        autoStatus.Font = new Font(Font.FontFamily, 7.5f);
        autoStatus.TextAlign = ContentAlignment.MiddleLeft;
        autoIdentity.Controls.Add(autoTitle, 0, 0);
        autoIdentity.Controls.Add(autoStatus, 0, 1);
        autoActions.Controls.Add(autoIdentity, 0, 0);
        autoActions.Controls.Add(autoSwitch, 1, 0);
        autoActions.Paint += (_, e) => PaintSeparator(autoActions, e, true);
        root.Controls.Add(autoActions, 0, 4);
        detail.Visible = false;
        root.Controls.Add(detail, 0, 5);
        RenderAutoState();
        Controls.Add(root);
        root.Visible = false;
        notchHeader.Click += (_, _) => SetExpanded(!expanded);
        notchHeader.MouseDown += (_, e) =>
        {
            if (e.Button == MouseButtons.Left && !notchHeader.IsTogglePoint(e.Location)) DragWidget();
        };
        notchHeader.MouseMove += (_, e) => notchHeader.Cursor = notchHeader.IsTogglePoint(e.Location) ? Cursors.Hand : Cursors.SizeAll;
        Controls.Add(notchHeader);
        tooltips.SetToolTip(notchHeader, "Geser untuk memindahkan · Klik panah untuk membuka · Klik kanan untuk posisi");
    }

    private static void PaintSeparator(Control control, PaintEventArgs e, bool top = false)
    {
        using var pen = new Pen(CapsuleDrawing.Border);
        var y = top ? 0 : control.Height - 1;
        e.Graphics.DrawLine(pen, 0, y, control.Width, y);
    }

    private void BuildTray()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Tampilkan / sembunyikan", null, (_, _) => ToggleVisibility());
        menu.Items.Add("Pengaturan", null, (_, _) => OpenSettings());
        var positionMenu = new ToolStripMenuItem("Posisi widget");
        positionMenu.DropDownItems.Add("Kiri tengah", null, (_, _) => DockWidget(HorizontalAlignment.Left));
        positionMenu.DropDownItems.Add("Tengah atas", null, (_, _) => DockWidget(HorizontalAlignment.Center));
        positionMenu.DropDownItems.Add("Kanan tengah", null, (_, _) => DockWidget(HorizontalAlignment.Right));
        menu.Items.Add(positionMenu);
        var themeMenu = new ToolStripMenuItem("Tema");
        lightTheme.Click += (_, _) => SetLightMode(true);
        darkTheme.Click += (_, _) => SetLightMode(false);
        themeMenu.DropDownItems.AddRange([lightTheme, darkTheme]);
        menu.Items.Add(themeMenu);
        menu.Opening += (_, _) => themeMenu.Enabled = settingsForm is null;
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Keluar", null, (_, _) => Close());
        tray.Icon = Icon;
        tray.Text = "WiFi Switcher";
        tray.ContextMenuStrip = menu;
        ContextMenuStrip = menu;
        notchHeader.ContextMenuStrip = menu;
        tray.DoubleClick += (_, _) => ToggleVisibility();
    }

    private async Task InitializeAsync()
    {
        initialized = true;
        tray.Visible = true;
        ApplyAppearance();
        UpdateIslandLayout();
        ConfigureHotkeys();
        if (loadWarning is not null)
            MessageBox.Show(this, loadWarning, "Pemulihan pengaturan", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        await RefreshAsync();
        if (closing) return;
        UpdateIslandLayout();
        // Settings imported without UI consent must not silently opt the user in.
        if (settings.AutoSwitch.Enabled && !settings.AutoSwitch.ConnectionImpactAcknowledged)
            settings.AutoSwitch.Enabled = false;
        ApplyAutoSettings();
        timer.Interval = settings.RefreshIntervalSeconds * 1000;
        timer.Start();
    }

    private void ApplyAppearance()
    {
        Theme.LightMode = settings.LightMode;
        Theme.Apply(this, widget: true);
        lightTheme.Checked = settings.LightMode;
        darkTheme.Checked = !settings.LightMode;
        tooltips.BackColor = Theme.Surface;
        tooltips.ForeColor = Theme.Text;
        Opacity = settings.WidgetOpacity;
        TopMost = settings.AlwaysOnTop;
        RestoreTopLayer();
        pinButton.Text = settings.AlwaysOnTop ? "Pin ✓" : "Pin";
        pinButton.ForeColor = settings.AlwaysOnTop ? CapsuleDrawing.Accent : Theme.Muted;
        pinButton.BackColor = settings.AlwaysOnTop ? CapsuleDrawing.ActiveSurface : CapsuleDrawing.Surface;
        pinButton.FlatAppearance.BorderSize = 0;
        RenderStatus();
        RenderAutoState();
        detail.ForeColor = failureVisible ? Theme.Red : Theme.Muted;
        UpdateEnabled();
    }

    private void SetLightMode(bool light)
    {
        var updated = settings.Copy();
        updated.LightMode = light;
        try
        {
            configuration.Save(updated);
            settings = updated;
            ApplyAppearance();
        }
        catch (Exception ex) { ShowError("Tema gagal disimpan: " + ex.Message); }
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
        emptyNetworks.Visible = eligible.Count == 0;
        networks.Visible = eligible.Count > 0;
        profileCaption.Visible = eligible.Count > 0;
        selectedNetwork = selectedNetwork is null ? null : eligible.FirstOrDefault(n =>
            n.InterfaceId == selectedNetwork.InterfaceId && n.ProfileName == selectedNetwork.ProfileName);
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
            button.Click += (_, _) =>
            {
                selectedNetwork = assignment;
                RenderStatus();
                UpdateEnabled();
            };
            tooltips.SetToolTip(button, $"{assignment.Number}: {assignment.DisplayName}\nProfil Windows: {assignment.ProfileName}");
            networks.Controls.Add(button);
        }
        networks.ResumeLayout(false);
        UpdateIslandLayout();
    }

    private void RenderStatus()
    {
        indicator.SetStatus(current);
        notchHeader.Text = current.State switch
        {
            ConnectionState.Connected => current.ActiveSsid ?? current.ActiveProfileName ?? "Terhubung",
            ConnectionState.Connecting => "Menghubungkan…",
            ConnectionState.Failed => "Koneksi gagal",
            ConnectionState.Disconnected => "WiFi terputus",
            _ => "WiFi Switcher"
        };
        notchHeader.StatusColor = indicator.ForeColor;
        notchHeader.Connected = current.State == ConnectionState.Connected;
        notchHeader.ProfileNumber = networks.Controls.OfType<NetworkButton>()
            .FirstOrDefault(button => IsConnected(button.Assignment))?.Assignment.Number;
        notchHeader.ConnectionLabel = current.State switch
        {
            ConnectionState.Connected => "Terhubung",
            ConnectionState.Connecting => "Menghubungkan",
            ConnectionState.Failed => "Gagal",
            _ => "Terputus"
        };
        signalIcon.Connected = notchHeader.Connected;
        signalIcon.Invalidate();
        var profileDescription = notchHeader.ProfileNumber is { } number ? $"Profil {number} · {indicator.AccessibleName}" : indicator.AccessibleName;
        notchHeader.AccessibleDescription = profileDescription;
        tooltips.SetToolTip(notchHeader, profileDescription + "\nGeser untuk memindahkan · Klik panah untuk membuka · Klik kanan untuk posisi");
        notchHeader.Invalidate();
        UpdatePulse();
        Invalidate();
        tooltips.SetToolTip(indicator, indicator.Text + (current.ErrorMessage is null ? "" : "\n" + current.ErrorMessage));
        foreach (var button in networks.Controls.OfType<NetworkButton>())
            button.SetState(IsConnected(button.Assignment), selectedNetwork is { } selected &&
                selected.InterfaceId == button.Assignment.InterfaceId && selected.ProfileName == button.Assignment.ProfileName);
    }

    private bool IsConnected(NetworkAssignment assignment) => current.State == ConnectionState.Connected &&
        current.InterfaceId == assignment.InterfaceId && current.ActiveProfileName == assignment.ProfileName;

    private void UpdateEnabled()
    {
        var enabled = !switching.IsSwitching && !closing;
        var manualEnabled = !closing && (enabled || automation.IsAutomaticSwitchInProgress);
        var hasProfiles = networks.Controls.Count > 0;
        cycle.Enabled = hasProfiles ? manualEnabled && selectedNetwork is not null && !IsConnected(selectedNetwork) : enabled;
        var selectedLabel = string.IsNullOrWhiteSpace(selectedNetwork?.DisplayName) ? selectedNetwork?.ProfileName : selectedNetwork.DisplayName;
        cycle.Text = !hasProfiles ? "Tambah profil" : selectedNetwork is null ? "Alihkan" :
            IsConnected(selectedNetwork) ? "Terhubung" : $"Alihkan ke {selectedLabel}";
        cycle.AccessibleName = cycle.Text;
        tooltips.SetToolTip(cycle, cycle.Text);
        cycle.BackColor = CapsuleDrawing.Accent;
        cycle.ForeColor = CapsuleDrawing.OnAccent;
        cycle.FlatAppearance.BorderColor = CapsuleDrawing.Accent;
        settingsButton.Visible = hasProfiles;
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
        detail.Visible = error;
        if (showDetail != error)
        {
            showDetail = error;
            UpdateIslandLayout();
        }
    }

    private void OpenSettings()
    {
        if (closing) return;
        if (settingsForm is not null) { WindowHelper.ActivateDialog(settingsForm); return; }
        if (switching.IsSwitching) return;
        RestoreWidget();
        settingsForm = new SettingsForm(wifi, settings, SaveSettings) { TopMost = TopMost };
        try { settingsForm.ShowDialog(this); }
        finally { settingsForm.Dispose(); settingsForm = null; RestoreTopLayer(); }
    }

    private void SaveSettings(AppSettings updated)
    {
        if (updated.AutoSwitch.Enabled && !updated.AutoSwitch.ConnectionImpactAcknowledged)
        {
            if (MessageBox.Show(this,
                "Auto Switch mengganti WiFi untuk seluruh komputer saat aplikasi aktif berubah. Query/transaksi SQL, VPN, API dan download dapat terputus. Aktifkan hanya pada jaringan yang diizinkan; matikan toggle Auto Switch sebelum pekerjaan penting.\n\nAktifkan Auto Switch?",
                "Aktifkan Auto Switch", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                throw new OperationCanceledException("Auto Switch belum diaktifkan.");
            updated.AutoSwitch.ConnectionImpactAcknowledged = true;
        }
        updated.WidgetPosition = preferredPosition ?? CompactPosition();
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
        autoSwitch.Checked = settings.AutoSwitch.Enabled && !automation.IsPaused;
        renderingAutoState = false;
        autoSwitch.AccessibleDescription = autoSwitch.Checked ? "Mode otomatis aktif" : "Mode manual aktif";
        tooltips.SetToolTip(autoSwitch, autoSwitch.Checked ? "Matikan untuk mode manual" : "Aktifkan mode otomatis");
        var rule = ApplicationRuleService.Match(settings.AutoSwitch, automation.ActiveApplication);
        var target = rule is null ? null : settings.Networks.FirstOrDefault(n => n.Enabled && n.ProfileName == rule.TargetProfileName &&
            (rule.TargetInterfaceId is null || n.InterfaceId == rule.TargetInterfaceId));
        autoStatus.Text = !settings.AutoSwitch.Enabled ? "Manual mode • Off" : automation.IsPaused ? "Manual mode • Pilihan manual" :
            automation.Error is not null ? "Error • " + automation.Error : automation.ActiveApplication is null ? "Auto mode • Menunggu aplikasi" :
            $"{rule?.DisplayName ?? automation.ActiveApplication.DisplayName} → {target?.DisplayName ?? "Tanpa aturan"}";
        autoStatus.ForeColor = automation.State switch
        {
            AutoSwitchState.Error => Theme.Red,
            AutoSwitchState.Connecting => Theme.Amber,
            AutoSwitchState.Monitoring => CapsuleDrawing.Accent,
            _ => Theme.Muted
        };
        tooltips.SetToolTip(autoStatus, autoStatus.Text);
    }

    private void SavePosition()
    {
        if (!initialized) return;
        settings.WidgetPosition = preferredPosition ?? CompactPosition();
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
        if (Visible && WindowState != FormWindowState.Minimized) Hide();
        else
        {
            RestoreWidget();
            Activate();
        }
    }

    private void RestoreWidget()
    {
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        UpdateIslandLayout();
        if (!Visible) Show();
        RestoreTopLayer();
    }

    private void RestoreTopLayer()
    {
        if (closing || dragging || changingLayout || !Enabled || settingsForm is not null || settings?.AlwaysOnTop != true) return;
        if (!TopMost) TopMost = true;
        WindowHelper.TryRestoreTopMost(this);
    }

    private void OnDisplayChanged(object? sender, EventArgs e)
    {
        if (!closing && IsHandleCreated)
            BeginInvoke((Action)(() =>
            {
                if (closing) return;
                dockScreen = Screen.FromPoint(Location);
                UpdateIslandLayout();
            }));
    }

    private static Button IslandButton(string text, int width) => new CapsuleButton { Text = text, Width = width };

    private int Dpi(float value) => (int)Math.Round(value * DeviceDpi / 96f);

    protected override bool ShowWithoutActivation => true;

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        RestoreTopLayer();
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var parameters = base.CreateParams;
            parameters.ExStyle |= 0x80; // Floating tool windows stay out of Alt+Tab.
            return parameters;
        }
    }

    private WidgetPosition CompactPosition() => WindowHelper.CompactAnchor(Bounds, HorizontalCompactSize, dockAlignment);

    private void CaptureMovedPosition()
    {
        dockScreen = Screen.FromControl(this);
        Location = WindowHelper.ClampPosition(dockScreen.WorkingArea, Size, Location);
        var alignment = WindowHelper.SideAlignment(dockScreen.WorkingArea, Bounds, Dpi(32));
        var anchor = WindowHelper.CompactAnchor(Bounds, HorizontalCompactSize, alignment);
        if (SideDocked && alignment == HorizontalAlignment.Center)
            anchor = anchor with { Y = Top + (Height - HorizontalCompactSize.Height) / 2 };
        preferredPosition = anchor;
        dockAlignment = alignment;
        UpdateIslandLayout();
        SavePosition();
    }

    private void DragWidget()
    {
        var origin = Location;
        dragging = true;
        try { WindowHelper.Drag(this); }
        finally
        {
            dragging = false;
            if (Location != origin) CaptureMovedPosition();
        }
    }

    private void DockWidget(HorizontalAlignment alignment)
    {
        dockAlignment = alignment;
        preferredPosition = WindowHelper.DockPosition(dockScreen.WorkingArea, HorizontalCompactSize, alignment, Dpi(12));
        SetExpanded(false);
        UpdateIslandLayout();
        SavePosition();
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        if (preferredPosition is { } position)
            dockAlignment = WindowHelper.SideAlignment(dockScreen.WorkingArea,
                new Rectangle(new Point(position.X, position.Y), HorizontalCompactSize), Dpi(32));
        UpdateIslandLayout();
    }

    private void SetExpanded(bool value)
    {
        if (changingLayout) return;
        changingLayout = true;
        try
        {
            expanded = value;
            pointerWasInside = PointerInsideNotch();
            islandLayout.Visible = value;
            notchHeader.Visible = !value;
            UpdateIslandLayout();
            ApplyWindowRegion();
            Invalidate(true);
            notchHeader.Invalidate();
        }
        finally { changingLayout = false; }
        RestoreTopLayer();
    }

    private bool PointerInsideNotch()
    {
        var point = PointToClient(Cursor.Position);
        return ClientRectangle.Contains(point) && (Region?.IsVisible(point) ?? true);
    }

    private void UpdateNotchInteraction()
    {
        RestoreTopLayer();
        if (closing || dragging || settingsForm is not null || !Enabled) return;
        var inside = PointerInsideNotch();
        if (!inside && pointerWasInside) pointerLeftAt = Environment.TickCount64;
        if (!inside && expanded && !ContainsFocus && Environment.TickCount64 - pointerLeftAt >= 650)
            SetExpanded(false);
        pointerWasInside = inside;
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        if (!closing && !dragging && !changingLayout && settingsForm is null && expanded) SetExpanded(false);
    }

    protected override bool ProcessCmdKey(ref Message message, Keys keyData)
    {
        if (keyData == Keys.Escape && expanded)
        {
            SetExpanded(false);
            notchHeader.Focus();
            return true;
        }
        return base.ProcessCmdKey(ref message, keyData);
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        UpdateIslandLayout();
    }

    private void UpdateIslandLayout()
    {
        var screen = dockScreen.WorkingArea;
        var width = Math.Min(Dpi(expanded ? SideDocked ? 320 : 440 : SideDocked ? 44 : 300), screen.Width);
        Padding = expanded ? new Padding(Dpi(16), Dpi(12), Dpi(16), Dpi(12)) : Padding.Empty;
        notchHeader.Vertical = SideDocked;
        notchHeader.Alignment = dockAlignment;
        if (!expanded)
        {
            ClientSize = new Size(width, Math.Min(Dpi(SideDocked ? 124 : 36), screen.Height));
            notchHeader.Bounds = SideDocked ? ClientRectangle : new Rectangle(Dpi(6), 0, Math.Max(1, width - Dpi(12)), Dpi(36));
            if (!dragging) Location = WindowHelper.DockedPosition(screen, Size, HorizontalCompactSize, dockAlignment, preferredPosition);
            ApplyWindowRegion();
            notchHeader.Invalidate();
            return;
        }
        networks.SuspendLayout();
        // Settle the card rows before scrollbars can shrink the available width.
        networks.AutoScroll = false;
        var available = Math.Max(1, width - Padding.Horizontal);
        var columns = SideDocked ? 1 : Math.Clamp(available / Math.Max(1, Dpi(120)), 1, 3);
        var maxRows = Math.Clamp((screen.Height - Dpi(SideDocked ? 290 : 230)) / Math.Max(1, Dpi(88)), 1, 3);
        var needsScroll = networks.Controls.Count > columns * maxRows;
        var networkSpace = Math.Max(1, available - (needsScroll ? SystemInformation.VerticalScrollBarWidth : 0));
        var index = 0;
        foreach (var button in networks.Controls.OfType<NetworkButton>())
        {
            button.Size = new Size(Math.Max(Dpi(64), (networkSpace - (columns - 1) * Dpi(8)) / columns), Dpi(80));
            button.Margin = new Padding(0, 0, ++index % columns == 0 ? 0 : Dpi(8), Dpi(8));
        }
        var hasProfiles = networks.Controls.Count > 0;
        ConfigureActionLayout(hasProfiles);
        islandLayout.RowStyles[0].Height = Dpi(48);
        islandLayout.RowStyles[1].Height = Dpi(hasProfiles ? 28 : 8);
        islandLayout.RowStyles[3].Height = Dpi(SideDocked ? 84 : 44);
        islandLayout.RowStyles[4].Height = Dpi(58);
        islandLayout.RowStyles[5].Height = Dpi(showDetail ? 32 : 0);
        var fixedHeight = Padding.Vertical + Dpi(48 + (hasProfiles ? 28 : 8) + (SideDocked ? 84 : 44) + 58 + 8 + (showDetail ? 32 : 0));
        var rows = Math.Clamp((networks.Controls.Count + columns - 1) / columns, 1, maxRows);
        ClientSize = new Size(width, fixedHeight + (hasProfiles ? rows * Dpi(88) : Dpi(98)));
        islandLayout.PerformLayout();
        networks.ResumeLayout(true);
        networks.AutoScroll = true;
        networks.PerformLayout();
        if (!dragging) Location = WindowHelper.DockedPosition(screen, Size, HorizontalCompactSize, dockAlignment, preferredPosition);
    }

    private void ConfigureActionLayout(bool hasProfiles)
    {
        actions.SuspendLayout();
        actions.RowCount = SideDocked ? 2 : 1;
        actions.RowStyles.Clear();
        actions.RowStyles.Add(new RowStyle(SizeType.Percent, SideDocked ? 50 : 100));
        if (SideDocked) actions.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        actions.ColumnStyles[0].Width = SideDocked ? 50 : hasProfiles ? 50 : 76;
        actions.ColumnStyles[1].Width = SideDocked ? 0 : hasProfiles ? 26 : 0;
        actions.ColumnStyles[2].Width = SideDocked ? 50 : 24;
        actions.SetColumnSpan(cycle, SideDocked ? 3 : 1);
        actions.SetColumnSpan(settingsButton, SideDocked ? 2 : 1);
        actions.SetColumnSpan(refreshButton, SideDocked && !hasProfiles ? 3 : 1);
        actions.SetCellPosition(cycle, new(0, 0));
        actions.SetCellPosition(settingsButton, new(SideDocked ? 0 : 1, SideDocked ? 1 : 0));
        actions.SetCellPosition(refreshButton, new(SideDocked && !hasProfiles ? 0 : 2, SideDocked ? 1 : 0));
        cycle.Margin = new Padding(0, Dpi(4), SideDocked ? 0 : Dpi(4), Dpi(6));
        refreshButton.Margin = new Padding(SideDocked && !hasProfiles ? 0 : Dpi(4), Dpi(4), 0, Dpi(6));
        actions.ResumeLayout(true);
    }

    private void UpdatePulse()
    {
        if (closing || IsDisposed) return;
        pulseTimer.Enabled = Visible && current.State == ConnectionState.Connecting && SystemInformation.UIEffectsEnabled;
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        ApplyWindowRegion();
    }

    private void ApplyWindowRegion()
    {
        if (ClientSize.Width < 2 || ClientSize.Height < 2) return;
        using var path = CapsuleDrawing.Round(ClientRectangle, Dpi(expanded ? 20 : SideDocked ? 32 : 18));
        var old = Region;
        Region = new Region(path);
        old?.Dispose();
        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (ClientSize.Width < 1 || ClientSize.Height < 1) return;
        e.Graphics.Clear(CapsuleDrawing.Background);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var tint = current.State == ConnectionState.Failed ? Theme.Red : current.State == ConnectionState.Connecting ? Theme.Amber : Theme.Accent;
        var amount = pulseTimer.Enabled ? 0.35 + 0.25 * (Math.Sin(Environment.TickCount64 / 240d) + 1) / 2 : 0;
        using var path = CapsuleDrawing.Round(new RectangleF(0.75f, 0.75f, ClientSize.Width - 1.5f, ClientSize.Height - 1.5f),
            Dpi(expanded ? 20 : SideDocked ? 32 : 18));
        using var border = new Pen(CapsuleDrawing.Blend(CapsuleDrawing.Border, tint, amount), Math.Max(1, DeviceDpi / 96f));
        e.Graphics.DrawPath(border, path);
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
