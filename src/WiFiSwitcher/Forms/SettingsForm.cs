using System.ComponentModel;
using WiFiSwitcher.Controls;
using WiFiSwitcher.Interfaces;
using WiFiSwitcher.Models;
using WiFiSwitcher.Services;

namespace WiFiSwitcher.Forms;

public sealed class SettingsForm : Form
{
    private readonly IWiFiService wifi;
    private readonly Action<AppSettings> save;
    private readonly CancellationTokenSource lifetime = new();
    private readonly DataGridView grid = new();
    private readonly DataGridView rulesGrid = new() { Name = "ApplicationRulesGrid" };
    private readonly CheckBox autoSwitch = new() { Text = "Aktifkan Auto Switch", AutoSize = true, Name = "EnableAutoSwitch" };
    private readonly NumericUpDown focusDwell = new() { Minimum = 250, Maximum = 30000, Increment = 250, Width = 80 };
    private readonly NumericUpDown switchInterval = new() { Minimum = 1, Maximum = 600, Width = 65 };
    private BindingList<RuleRow> ruleRows = [];
    private List<TargetChoice> ruleTargets = [];
    private IReadOnlyList<WiFiProfile> availableProfiles = [];
    private readonly ComboBox adapters = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 440 };
    private readonly CheckBox pin = new() { Text = "Selalu di atas", AutoSize = true };
    private readonly CheckBox hotkeys = new() { Text = "Aktifkan pintasan global", AutoSize = true };
    private readonly CheckBox startup = new() { Text = "Jalankan saat masuk Windows", AutoSize = true };
    private readonly NumericUpDown opacity = new() { Minimum = 35, Maximum = 100, Width = 65 };
    private readonly NumericUpDown refreshInterval = new() { Minimum = 1, Maximum = 60, Width = 60 };
    private readonly ComboBox colorMode = new() { Name = "ColorMode", AccessibleName = "Tema tampilan", DropDownStyle = ComboBoxStyle.DropDownList, Width = 130 };
    private readonly Label message = new() { AutoSize = false, Dock = DockStyle.Fill, ForeColor = Theme.Muted };
    private readonly Button refresh = Theme.Button("Muat ulang profil", 145);
    private readonly Button saveButton = Theme.Button("Simpan", 100);
    private readonly AppSettings draft;
    private BindingList<ProfileRow> rows = [];
    private bool refreshing;

    public SettingsForm(IWiFiService wifi, AppSettings settings, Action<AppSettings> save)
    {
        this.wifi = wifi;
        this.save = save;
        draft = settings.Copy();
        Theme.LightMode = settings.LightMode;
        Text = "Pengaturan · WiFi Switcher";
        Icon = AppBranding.Icon;
        Font = new Font("Segoe UI", 10);
        BackColor = Theme.Background;
        ForeColor = Theme.Text;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;
        MinimumSize = new Size(800, 590);
        Size = new Size(930, 670);
        AutoScaleMode = AutoScaleMode.Dpi;
        pin.Checked = draft.AlwaysOnTop;
        hotkeys.Checked = draft.EnableGlobalHotkeys;
        startup.Checked = draft.RunOnStartup;
        opacity.Value = (decimal)(draft.WidgetOpacity * 100);
        refreshInterval.Value = draft.RefreshIntervalSeconds;
        colorMode.Items.AddRange(["Dark mode", "Light mode"]);
        colorMode.SelectedIndex = draft.LightMode ? 1 : 0;
        autoSwitch.Checked = draft.AutoSwitch.Enabled;
        focusDwell.Value = draft.AutoSwitch.FocusDwellMilliseconds;
        switchInterval.Value = draft.AutoSwitch.MinSwitchIntervalSeconds;
        BuildLayout();
        Theme.Apply(this);
        Shown += async (_, _) => { Theme.Apply(this); await RefreshProfilesAsync(); };
        refresh.Click += async (_, _) => await RefreshProfilesAsync();
        saveButton.Click += (_, _) => SaveSettings();
        FormClosing += (_, _) => lifetime.Cancel();
        FormClosed += (_, _) => lifetime.Dispose();
    }

    private void BuildLayout()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(22), ColumnCount = 1, RowCount = 7
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        var title = Theme.Label("Kelola profil WiFi");
        title.Font = new Font(Font.FontFamily, 16, FontStyle.Bold);
        var heading = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        heading.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 44));
        heading.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        heading.Controls.Add(new PictureBox
        {
            Image = AppBranding.Logo, SizeMode = PictureBoxSizeMode.Zoom, Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 12, 8), AccessibleName = "Logo WiFi Switcher", TabStop = false
        }, 0, 0);
        heading.Controls.Add(title, 1, 0);
        layout.Controls.Add(heading, 0, 0);
        var adapterRow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        adapterRow.Controls.Add(Theme.Label("Adapter untuk widget:"));
        adapterRow.Controls.Add(adapters);
        layout.Controls.Add(adapterRow, 0, 1);

        grid.Name = "ProfilesGrid";
        grid.Dock = DockStyle.Fill;
        grid.AutoGenerateColumns = false;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.AllowUserToResizeRows = false;
        grid.RowHeadersVisible = false;
        grid.BackgroundColor = Theme.Surface;
        grid.BorderStyle = BorderStyle.None;
        grid.GridColor = Theme.Border;
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        { BackColor = Theme.Surface, ForeColor = Theme.Muted, Padding = new Padding(4) };
        grid.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Theme.Background, ForeColor = Theme.Text,
            SelectionBackColor = Theme.Selection, SelectionForeColor = Theme.Text,
            Padding = new Padding(4), NullValue = ""
        };
        grid.RowTemplate.Height = 36;
        grid.ColumnHeadersHeight = 36;
        grid.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Aktif", DataPropertyName = nameof(ProfileRow.Enabled), Width = 55 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Nomor", DataPropertyName = nameof(ProfileRow.Number), Width = 70 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Nama tampilan", DataPropertyName = nameof(ProfileRow.DisplayName), AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, FillWeight = 120, MaxInputLength = 120 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Profil Windows", DataPropertyName = nameof(ProfileRow.ProfileName), ReadOnly = true, AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Adapter", DataPropertyName = nameof(ProfileRow.AdapterName), ReadOnly = true, Width = 150 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Status", DataPropertyName = nameof(ProfileRow.Availability), ReadOnly = true, Width = 110 });
        grid.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (grid.CurrentCell is DataGridViewCheckBoxCell && grid.IsCurrentCellDirty)
                grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        grid.CellValueChanged += (_, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex != 0 || e.RowIndex >= rows.Count) return;
            var row = rows[e.RowIndex];
            if (row.Enabled && (row.Number is null || rows.Any(r => r != row && r.Enabled && r.Number == row.Number)))
            {
                row.Number = ProfileAssignments.NextNumber(rows.Where(r => r != row).Select(r => r.Assignment));
                grid.InvalidateRow(e.RowIndex);
            }
        };
        grid.DataError += (_, e) =>
        {
            e.ThrowException = false;
            e.Cancel = true;
            ShowMessage("Nomor harus berupa bilangan bulat positif atau kosong untuk profil nonaktif.", true);
        };
        var tabs = new TabControl { Dock = DockStyle.Fill, Name = "SettingsTabs", DrawMode = TabDrawMode.OwnerDrawFixed };
        tabs.DrawItem += (_, e) =>
        {
            using var background = new SolidBrush(e.Index == tabs.SelectedIndex ? Theme.Selection : Theme.Surface);
            e.Graphics.FillRectangle(background, e.Bounds);
            TextRenderer.DrawText(e.Graphics, tabs.TabPages[e.Index].Text, tabs.Font, e.Bounds, Theme.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };
        var profileTab = new TabPage("Profil WiFi") { BackColor = Theme.Background };
        profileTab.Controls.Add(grid);
        var applicationTab = new TabPage("Aturan aplikasi") { BackColor = Theme.Background };
        applicationTab.Controls.Add(BuildApplicationRules());
        tabs.TabPages.AddRange([profileTab, applicationTab]);
        tabs.SelectedIndexChanged += (_, _) => { if (grid.EndEdit()) RefreshRuleTargets(); };
        layout.Controls.Add(tabs, 0, 2);

        var options = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(0, 8, 0, 0) };
        options.Controls.AddRange([pin, startup, hotkeys]);
        layout.Controls.Add(options, 0, 3);
        var appearance = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        appearance.Controls.AddRange([Theme.Label("Tema"), colorMode, Theme.Label("Opacity (%)"), opacity, Theme.Label("Perbarui (detik)"), refreshInterval]);
        layout.Controls.Add(appearance, 0, 4);
        layout.Controls.Add(message, 0, 5);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        var cancel = Theme.Button("Batal");
        cancel.Click += (_, _) => Close();
        buttons.Controls.AddRange([refresh, saveButton, cancel]);
        layout.Controls.Add(buttons, 0, 6);
        Controls.Add(layout);
        CancelButton = cancel;
    }

    private async Task RefreshProfilesAsync()
    {
        if (refreshing || !grid.EndEdit()) return;
        refreshing = true;
        refresh.Enabled = saveButton.Enabled = false;
        ShowMessage("Membaca profil tersimpan di Windows…");
        try
        {
            var selected = (adapters.SelectedItem as AdapterChoice)?.Id ?? draft.SelectedInterfaceId;
            var interfaces = await wifi.GetInterfacesAsync(lifetime.Token);
            var profiles = await wifi.GetProfilesAsync(lifetime.Token);
            if (IsDisposed || lifetime.IsCancellationRequested) return;
            availableProfiles = profiles;
            ProfileAssignments.Merge(draft, profiles, interfaces);
            adapters.Items.Clear();
            adapters.Items.Add(new AdapterChoice(null, "Pilih adapter…"));
            foreach (var adapter in interfaces) adapters.Items.Add(new AdapterChoice(adapter.Id, adapter.Description));
            if (selected.HasValue && interfaces.All(i => i.Id != selected))
                adapters.Items.Add(new AdapterChoice(selected, $"Tidak tersedia ({selected})"));
            adapters.SelectedIndex = 0;
            if (selected is null && interfaces.Count == 1) selected = interfaces[0].Id;
            for (var i = 0; i < adapters.Items.Count; i++)
                if (adapters.Items[i] is AdapterChoice choice && choice.Id == selected) adapters.SelectedIndex = i;
            rows = new BindingList<ProfileRow>(draft.Networks.Select(n => new ProfileRow(n,
                profiles.Any(p => ProfileAssignments.Matches(n, p)),
                interfaces.FirstOrDefault(i => i.Id == n.InterfaceId)?.Description ?? "Tidak tersedia / belum dipilih")).ToList());
            grid.DataSource = rows;
            RefreshRuleTargets();
            ShowMessage(interfaces.Count == 0
                ? "Tidak ada adapter WiFi. Periksa perangkat dan layanan WLAN AutoConfig."
                : "Nomor harus unik untuk semua profil aktif. Profil tidak tersedia tetap disimpan. Ctrl+Alt+1–9 / W / H.");
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
        catch (Exception ex) { ShowMessage(ex.Message, true); }
        finally
        {
            refreshing = false;
            if (!IsDisposed) refresh.Enabled = saveButton.Enabled = true;
        }
    }

    private void SaveSettings()
    {
        if (!grid.EndEdit() || !rulesGrid.EndEdit()) return;
        try
        {
            draft.SelectedInterfaceId = (adapters.SelectedItem as AdapterChoice)?.Id;
            if (draft.SelectedInterfaceId is null)
                throw new ArgumentException("Pilih adapter WiFi untuk widget terlebih dahulu.");
            draft.AlwaysOnTop = pin.Checked;
            draft.LightMode = colorMode.SelectedIndex == 1;
            draft.RunOnStartup = startup.Checked;
            draft.EnableGlobalHotkeys = hotkeys.Checked;
            draft.WidgetOpacity = (double)opacity.Value / 100;
            draft.RefreshIntervalSeconds = (int)refreshInterval.Value;
            draft.AutoSwitch.Enabled = autoSwitch.Checked;
            draft.AutoSwitch.FocusDwellMilliseconds = (int)focusDwell.Value;
            draft.AutoSwitch.MinSwitchIntervalSeconds = (int)switchInterval.Value;
            SettingsValidator.Validate(draft);
            save(draft);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex) { ShowMessage(ex.Message, true); }
    }

    private void ShowMessage(string text, bool error = false)
    {
        if (IsDisposed) return;
        message.Text = text;
        message.ForeColor = error ? Theme.Red : Theme.Muted;
    }

    private Control BuildApplicationRules()
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(6) };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        layout.Controls.Add(autoSwitch, 0, 0);
        var timing = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        timing.Controls.AddRange([Theme.Label("Fokus stabil (ms)"), focusDwell, Theme.Label("   Jeda otomatis (detik)"), switchInterval]);
        layout.Controls.Add(timing, 0, 1);
        rulesGrid.Dock = DockStyle.Fill;
        rulesGrid.AutoGenerateColumns = false;
        rulesGrid.AllowUserToAddRows = rulesGrid.AllowUserToDeleteRows = rulesGrid.AllowUserToResizeRows = false;
        rulesGrid.RowHeadersVisible = false;
        rulesGrid.MultiSelect = false;
        rulesGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        rulesGrid.BackgroundColor = Theme.Surface;
        rulesGrid.GridColor = Theme.Border;
        rulesGrid.EnableHeadersVisualStyles = false;
        rulesGrid.ColumnHeadersDefaultCellStyle = new() { BackColor = Theme.Surface, ForeColor = Theme.Muted };
        rulesGrid.DefaultCellStyle = new() { BackColor = Theme.Background, ForeColor = Theme.Text, SelectionBackColor = Theme.Border, SelectionForeColor = Theme.Text };
        rulesGrid.RowTemplate.Height = 32;
        rulesGrid.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Aktif", DataPropertyName = nameof(RuleRow.Enabled), Width = 48 });
        rulesGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Aplikasi", DataPropertyName = nameof(RuleRow.DisplayName), Width = 150, MaxInputLength = 120 });
        rulesGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Executable / proses", DataPropertyName = nameof(RuleRow.Identity), ReadOnly = true, AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        rulesGrid.Columns.Add(new DataGridViewComboBoxColumn
        {
            HeaderText = "Target WiFi", DataPropertyName = nameof(RuleRow.TargetKey), Width = 230,
            DisplayMember = nameof(TargetChoice.Label), ValueMember = nameof(TargetChoice.Key), FlatStyle = FlatStyle.Flat
        });
        rulesGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Status target", DataPropertyName = nameof(RuleRow.Availability), ReadOnly = true, Width = 105 });
        rulesGrid.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (rulesGrid.IsCurrentCellDirty && rulesGrid.CurrentCell is DataGridViewCheckBoxCell or DataGridViewComboBoxCell)
                rulesGrid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        rulesGrid.DataError += (_, e) => { e.ThrowException = false; ShowMessage("Pilih target WiFi yang tersedia pada aturan aplikasi.", true); };
        ruleRows = new(draft.AutoSwitch.Rules.Select(r => new RuleRow(r, key => ruleTargets.FirstOrDefault(t => t.Key == key))).ToList());
        RefreshRuleTargets();
        rulesGrid.DataSource = ruleRows;
        layout.Controls.Add(rulesGrid, 0, 2);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        var running = Theme.Button("Aplikasi berjalan…", 165);
        running.Click += (_, _) =>
        {
            using var picker = new ApplicationPickerForm { TopMost = TopMost };
            if (picker.ShowDialog(this) == DialogResult.OK && picker.SelectedApplication is { } app) AddRule(app);
        };
        var browse = Theme.Button("Browse .exe…", 135);
        browse.Click += (_, _) =>
        {
            using var dialog = new OpenFileDialog { Filter = "Aplikasi Windows (*.exe)|*.exe", CheckFileExists = true, Title = "Pilih aplikasi" };
            if (dialog.ShowDialog(this) == DialogResult.OK)
                AddRule(new(Path.GetFileNameWithoutExtension(dialog.FileName), Path.GetFileName(dialog.FileName), dialog.FileName));
        };
        var remove = Theme.Button("Hapus aturan", 130);
        remove.Click += (_, _) =>
        {
            if (rulesGrid.CurrentRow?.DataBoundItem is not RuleRow row) return;
            draft.AutoSwitch.Rules.Remove(row.Rule);
            ruleRows.Remove(row);
        };
        buttons.Controls.AddRange([running, browse, remove]);
        layout.Controls.Add(buttons, 0, 3);
        var note = Theme.Label("Berlaku ke seluruh komputer: koneksi SQL, VPN, API atau download bisa terputus.\nPilihan WiFi manual mematikan toggle; aktifkan lagi untuk mode otomatis. Target tidak tersedia tidak dijalankan.", true);
        note.AutoSize = false;
        note.Dock = DockStyle.Fill;
        layout.Controls.Add(note, 0, 4);
        return layout;
    }

    private void AddRule(ForegroundApplication app)
    {
        if (app.ExecutablePath is null && MessageBox.Show(this,
            "Path aplikasi tidak dapat dibaca. Cocokkan hanya nama proses? Executable lain dengan nama sama juga dapat cocok.",
            "Pencocokan nama proses", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        var rule = new ApplicationWiFiRule
        {
            Enabled = false, DisplayName = app.DisplayName, ExecutablePath = app.ExecutablePath,
            ProcessName = app.ProcessName,
            MatchType = app.ExecutablePath is null ? ApplicationMatchType.ProcessName : ApplicationMatchType.ExecutablePath
        };
        draft.AutoSwitch.Rules.Add(rule);
        ruleRows.Add(new(rule, key => ruleTargets.FirstOrDefault(t => t.Key == key)));
        rulesGrid.CurrentCell = rulesGrid.Rows[^1].Cells[3];
        ShowMessage("Pilih target WiFi dan centang Aktif. Nama aplikasi dapat diedit; gunakan Hapus lalu tambah ulang untuk mengganti executable.");
    }

    private void RefreshRuleTargets()
    {
        if (rulesGrid.Columns.Count < 4) return;
        rulesGrid.EndEdit();
        ruleTargets = [new(null, "", "Pilih WiFi", false)];
        foreach (var network in draft.Networks.Where(n => n.Enabled && n.Number > 0 && availableProfiles.Any(p => ProfileAssignments.Matches(n, p))))
            ruleTargets.Add(new(network.InterfaceId, network.ProfileName, $"{network.Number}: {network.DisplayName} · {network.ProfileName}", true));
        foreach (var rule in draft.AutoSwitch.Rules.Where(r => !string.IsNullOrEmpty(r.TargetProfileName)))
        {
            var key = TargetChoice.MakeKey(rule.TargetInterfaceId, rule.TargetProfileName);
            if (ruleTargets.All(t => t.Key != key))
                ruleTargets.Add(new(rule.TargetInterfaceId, rule.TargetProfileName, $"[Tidak tersedia/nonaktif] {rule.TargetProfileName}", false));
        }
        ((DataGridViewComboBoxColumn)rulesGrid.Columns[3]).DataSource = ruleTargets;
        ruleRows.ResetBindings();
    }

    private sealed record TargetChoice(Guid? InterfaceId, string ProfileName, string Label, bool Available)
    {
        public string Key => MakeKey(InterfaceId, ProfileName);
        public static string MakeKey(Guid? id, string profile) => string.IsNullOrEmpty(profile) ? "" : $"{id}\n{profile}";
    }

    private sealed class RuleRow(ApplicationWiFiRule rule, Func<string, TargetChoice?> findTarget)
    {
        public ApplicationWiFiRule Rule => rule;
        public bool Enabled { get => rule.Enabled; set => rule.Enabled = value; }
        public string DisplayName { get => rule.DisplayName; set => rule.DisplayName = value; }
        public string Identity => rule.MatchType == ApplicationMatchType.ExecutablePath ? rule.ExecutablePath! : rule.ProcessName + " (nama proses saja)";
        public string TargetKey
        {
            get => TargetChoice.MakeKey(rule.TargetInterfaceId, rule.TargetProfileName);
            set { if (findTarget(value) is { } target) { rule.TargetInterfaceId = target.InterfaceId; rule.TargetProfileName = target.ProfileName; } }
        }
        public string Availability => findTarget(TargetKey)?.Available == true ? "Tersedia" : "Tidak tersedia";
    }

    private sealed record AdapterChoice(Guid? Id, string Name)
    {
        public override string ToString() => Name;
    }

    private sealed class ProfileRow(NetworkAssignment assignment, bool available, string adapterName)
    {
        public NetworkAssignment Assignment => assignment;
        public bool Enabled { get => assignment.Enabled; set => assignment.Enabled = value; }
        public int? Number { get => assignment.Number; set => assignment.Number = value; }
        public string DisplayName { get => assignment.DisplayName; set => assignment.DisplayName = value; }
        public string ProfileName => assignment.ProfileName;
        public string AdapterName => adapterName;
        public string Availability => available ? "Tersedia" : "Tidak tersedia";
    }
}
