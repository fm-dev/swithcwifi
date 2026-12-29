using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using WiFiSwitcher.Controls;
using WiFiSwitcher.Forms;
using WiFiSwitcher.Helpers;
using WiFiSwitcher.Infrastructure.NativeWifi;
using WiFiSwitcher.Infrastructure.Windows;
using WiFiSwitcher.Interfaces;
using WiFiSwitcher.Models;
using WiFiSwitcher.Services;
using Xunit;

namespace WiFiSwitcher.Tests;

public sealed class WindowsUiTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ApplicationPickerStaysAboveSettingsAndCanSelectAfterOwnerRestore(bool pinned) => OnSta(() =>
    {
        var fake = new FakeWiFiAdapter();
        using var owner = new Form { TopMost = pinned, Text = "Dialog owner" };
        using var settings = new SettingsForm(new WiFiService(fake), fake.Settings(), _ => { }) { TopMost = pinned };
        Exception? failure = null;
        var selected = false;
        settings.Shown += (_, _) => settings.BeginInvoke(() =>
        {
            try
            {
                Assert.False(settings.ShowInTaskbar);
                Assert.False(settings.MinimizeBox);
                Descendants(settings).OfType<TabControl>().Single().SelectedIndex = 1;
                settings.BeginInvoke(() =>
                {
                    var picker = Application.OpenForms.OfType<ApplicationPickerForm>().Single();
                    picker.BeginInvoke(() =>
                    {
                        try
                        {
                            Assert.Same(settings, picker.Owner);
                            Assert.True(picker.Modal);
                            Assert.Equal(pinned, picker.TopMost);
                            Assert.False(picker.ShowInTaskbar);
                            Assert.False(picker.MinimizeBox);
                            Assert.False(picker.MaximizeBox);
                            Assert.False(IsWindowEnabled(settings.Handle));
                            settings.WindowState = FormWindowState.Minimized;
                            WindowHelper.ActivateDialog(settings);
                            Assert.Equal(FormWindowState.Normal, settings.WindowState);
                            Assert.True(picker.Visible);
                            Assert.True(IsAbove(picker.Handle, settings.Handle), "Picker must stay above its disabled owner.");
                            var list = Descendants(picker).OfType<ListBox>().Single();
                            list.DataSource = new[] { AutoSwitchTests.Edge };
                            list.SelectedIndex = 0;
                            Descendants(picker).OfType<Button>().Single(b => b.Text == "Pilih").PerformClick();
                            selected = true;
                        }
                        catch (Exception ex) { failure = ex; picker.Close(); }
                    });
                });
                Descendants(settings).OfType<Button>().Single(b => b.Text == "Aplikasi berjalan…").PerformClick();
                if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
                Assert.True(selected);
                var rules = Descendants(settings).OfType<DataGridView>().Single(g => g.Name == "ApplicationRulesGrid");
                Assert.Equal(AutoSwitchTests.Edge.ExecutablePath, Assert.Single(rules.Rows.Cast<DataGridViewRow>()).Cells[2].Value);
            }
            catch (Exception ex) { failure = ex; }
            finally { settings.Close(); }
        });
        owner.Shown += (_, _) => owner.BeginInvoke(() =>
        {
            try { settings.ShowDialog(owner); }
            catch (Exception ex) { failure = ex; }
            finally { owner.Close(); }
        });
        Application.Run(owner);
        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
        Assert.Empty(fake.Requests);
    });

    private static bool IsAbove(IntPtr window, IntPtr owner)
    {
        for (var next = GetWindow(window, 2); next != IntPtr.Zero; next = GetWindow(next, 2))
            if (next == owner) return true;
        return false;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr window, uint command);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowEnabled(IntPtr window);

    [Fact]
    public void ForegroundMonitorIgnoresOwnWindowsAndDiscoversOnlyApplicationIdentities() => OnSta(() =>
    {
        using var window = new Form { Text = "Private document contents must not be inspected" };
        window.Show();
        Application.DoEvents();
        Assert.Null(ForegroundWindowMonitor.ReadApplication(window.Handle));
        Assert.Null(ForegroundWindowMonitor.ReadApplication(IntPtr.Zero));
        var applications = ForegroundWindowMonitor.DiscoverApplications();
        Assert.Equal(applications.Count, applications.Select(a => a.Identity).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(applications, app =>
        {
            Assert.EndsWith(".exe", app.ProcessName, StringComparison.OrdinalIgnoreCase);
            Assert.True(app.ExecutablePath is null || Path.IsPathFullyQualified(app.ExecutablePath));
        });
        using var monitor = new ForegroundWindowMonitor();
        monitor.Start();
        monitor.Stop();
        window.Close();
    });

    [Fact]
    public void ApplicationRulesKeepProfileIdentityWhenNumbersChange() => OnSta(() =>
    {
        var fake = new FakeWiFiAdapter();
        var settings = fake.Settings();
        settings.AutoSwitch.Rules.Add(AutoSwitchTests.Rule(AutoSwitchTests.Sql, "Profile-B"));
        AppSettings? saved = null;
        using var form = new SettingsForm(new WiFiService(fake), settings, s => saved = s.Copy());
        form.Show();
        Application.DoEvents();
        var controls = Descendants(form).ToList();
        var profiles = controls.OfType<DataGridView>().Single(g => g.Name == "ProfilesGrid");
        profiles.Rows[1].Cells[1].Value = 9;
        controls.OfType<TabControl>().Single().SelectedIndex = 1;
        Application.DoEvents();
        var rules = controls.OfType<DataGridView>().Single(g => g.Name == "ApplicationRulesGrid");
        Assert.Single(rules.Rows.Cast<DataGridViewRow>());
        Assert.Equal($"{FakeWiFiAdapter.AdapterId}\nProfile-B", rules.Rows[0].Cells[3].Value);
        Assert.Contains("9:", rules.Rows[0].Cells[3].FormattedValue?.ToString());
        rules.Rows[0].Cells[1].Value = "Development tools";
        Assert.False(controls.OfType<CheckBox>().Single(c => c.Name == "EnableAutoSwitch").Checked);
        SaveScreenshot(form, "settings-application-rules.png");
        controls.OfType<Button>().Single(b => b.Text == "Simpan").PerformClick();
        Assert.NotNull(saved);
        Assert.Equal(9, saved.Networks[1].Number);
        var rule = Assert.Single(saved.AutoSwitch.Rules);
        Assert.Equal("Development tools", rule.DisplayName);
        Assert.Equal("Profile-B", rule.TargetProfileName);
        Assert.Equal(FakeWiFiAdapter.AdapterId, rule.TargetInterfaceId);
        Assert.False(saved.AutoSwitch.Enabled);
        Assert.Equal("SQL Server Management Studio", settings.AutoSwitch.Rules[0].DisplayName);
    });

    [Fact]
    public void ManualWidgetButtonOverridesAutomaticConnectionAndShowsPause() => OnSta(() =>
    {
        var fake = new FakeWiFiAdapter { RequestGate = new(TaskCreationOptions.RunContinuationsAsynchronously) };
        var settings = fake.Settings();
        settings.AutoSwitch.Enabled = settings.AutoSwitch.ConnectionImpactAcknowledged = true;
        settings.AutoSwitch.Rules.Add(AutoSwitchTests.Rule(AutoSwitchTests.Sql, "Profile-B"));
        var monitor = new FakeForegroundMonitor();
        monitor.Focus(AutoSwitchTests.Sql);
        var clock = new ManualTimeProvider();
        var wifi = new WiFiService(fake);
        using var hotkeys = new HotkeyService();
        using var form = new FloatingWidgetForm(wifi, new MemoryConfiguration(settings), new(wifi), hotkeys, new(), new(settings), monitor, clock);
        Exception? failure = null;
        form.Shown += (_, _) => form.BeginInvoke(async () =>
        {
            try
            {
                clock.Advance(1500);
                await WaitUntilAsync(() => fake.Requests.Count == 1);
                var controls = Descendants(form).ToList();
                var manual = controls.OfType<NetworkButton>().Single(b => b.Assignment.Number == 1);
                Assert.True(manual.Enabled);
                manual.PerformClick();
                Assert.Contains("Paused", controls.OfType<Label>().Single(l => l.Name == "AutoSwitchStatus").Text);
                Assert.Single(fake.Requests);
                fake.RequestGate.SetResult();
                await WaitUntilAsync(() => fake.Requests.Count == 2 && fake.Status.ActiveProfileName == "Profile-A" && manual.Enabled);
                Assert.Contains(controls.OfType<Button>(), b => b.Text == "Resume");
                SaveScreenshot(form, "widget-auto-paused.png");
            }
            catch (Exception ex) { failure = ex; }
            finally { fake.RequestGate.TrySetResult(); form.BeginInvoke(form.Close); }
        });
        Application.Run(form);
        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
        Assert.True(monitor.Disposed);
    });

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (!condition() && watch.Elapsed < TimeSpan.FromSeconds(3))
        {
            await Task.Delay(10);
        }
        Assert.True(condition(), "UI did not reach the expected state.");
    }

    [Fact]
    public void NativeStructuresMatchWindowsAbi()
    {
        Assert.Equal(532, Marshal.SizeOf<WlanApi.InterfaceInfo>());
        Assert.Equal(516, Marshal.SizeOf<WlanApi.ProfileInfo>());
        Assert.Equal(36, Marshal.SizeOf<WlanApi.Dot11Ssid>());
        Assert.Equal(68, Marshal.SizeOf<WlanApi.AssociationAttributes>());
        Assert.Equal(604, Marshal.SizeOf<WlanApi.ConnectionAttributes>());
        Assert.Equal(IntPtr.Size == 8 ? 40 : 24, Marshal.SizeOf<WlanApi.ConnectionParameters>());
    }

    [Fact]
    public void WidgetRendersManyProfilesAndHighlightsVerifiedConnection() => OnSta(() =>
    {
        var fake = new FakeWiFiAdapter();
        for (var i = 4; i <= 13; i++) fake.Profiles.Add(new(FakeWiFiAdapter.AdapterId, $"Profile-{i}"));
        fake.Status = new(FakeWiFiAdapter.AdapterId, ConnectionState.Connected, "Profile-B", "Verified SSID");
        var settings = fake.Settings();
        settings.Networks[0].DisplayName = new string('W', 110);
        var configuration = new MemoryConfiguration(settings);
        var wifi = new WiFiService(fake);
        using var hotkeys = new HotkeyService();
        using var form = new FloatingWidgetForm(wifi, configuration, new(wifi), hotkeys, new(), new(settings));
        form.Show();
        Application.DoEvents();
        var controls = Descendants(form).ToList();
        var buttons = controls.OfType<NetworkButton>().ToList();
        Assert.Equal(13, buttons.Count);
        Assert.Equal(2, buttons.Single(b => b.FlatAppearance.BorderSize == 2).Assignment.Number);
        Assert.Contains("Verified SSID", Assert.Single(controls.OfType<ConnectionIndicator>()).Text);
        Assert.True(buttons[0].Parent is FlowLayoutPanel { AutoScroll: true, WrapContents: true });
        var cycle = controls.OfType<Button>().Single(b => b.Text == "Switch →");
        var bounds = form.RectangleToClient(cycle.RectangleToScreen(cycle.ClientRectangle));
        Assert.True(form.ClientRectangle.Contains(bounds), $"Switch clipped: {bounds}; client: {form.ClientRectangle}");
        SaveScreenshot(form, "widget-many-profiles.png");
        form.Scale(new SizeF(1.5f, 1.5f));
        Application.DoEvents();
        SaveScreenshot(form, "widget-scaled.png");
        form.Close();
        Assert.NotNull(configuration.Settings.WidgetPosition);
    });

    [Fact]
    public void EmptyWidgetDisablesSwitching() => OnSta(() =>
    {
        var fake = new FakeWiFiAdapter();
        var settings = fake.Settings();
        settings.Networks.ForEach(n => n.Enabled = false);
        var wifi = new WiFiService(fake);
        using var hotkeys = new HotkeyService();
        using var form = new FloatingWidgetForm(wifi, new MemoryConfiguration(settings), new(wifi), hotkeys, new(), new(settings));
        form.Show();
        Application.DoEvents();
        Assert.False(Descendants(form).OfType<Button>().Single(b => b.Text == "Switch →").Enabled);
        Assert.Empty(Descendants(form).OfType<NetworkButton>());
        SaveScreenshot(form, "widget-empty.png");
        form.Close();
    });

    [Fact]
    public void SettingsPreservesRemovedProfilesAndRejectsDuplicateNumbers() => OnSta(() =>
    {
        var fake = new FakeWiFiAdapter();
        var settings = fake.Settings();
        fake.Profiles.RemoveAt(2);
        AppSettings? saved = null;
        using var form = new SettingsForm(new WiFiService(fake), settings, s => saved = s.Copy());
        form.Show();
        Application.DoEvents();
        var grid = Descendants(form).OfType<DataGridView>().Single(g => g.Name == "ProfilesGrid");
        Assert.Equal(3, grid.Rows.Count);
        Assert.Equal("Tidak tersedia", grid.Rows[2].Cells[5].Value);
        grid.Rows[1].Cells[1].Value = 1;
        var save = Descendants(form).OfType<Button>().Single(b => b.Text == "Simpan");
        save.PerformClick();
        Application.DoEvents();
        Assert.Null(saved);
        Assert.Contains(Descendants(form).OfType<Label>(), l => l.Text.Contains("Nomor 1 dipakai"));
        grid.Rows[1].Cells[1].Value = 8;
        grid.Rows[1].Cells[2].Value = "Development";
        foreach (var button in Descendants(form).OfType<Button>().Where(b => b.Text is "Simpan" or "Batal" or "Muat ulang profil"))
            Assert.True(form.ClientRectangle.Contains(form.RectangleToClient(button.RectangleToScreen(button.ClientRectangle))));
        SaveScreenshot(form, "settings.png");
        save.PerformClick();
        Assert.NotNull(saved);
        Assert.Equal(8, saved.Networks[1].Number);
        Assert.Equal("Development", saved.Networks[1].DisplayName);
        Assert.Equal(2, settings.Networks[1].Number); // Cancel/save draft never mutates the caller's settings.
    });

    [Fact]
    public void RestoredPositionFitsAVisibleMonitor() => OnSta(() =>
    {
        var size = new Size(460, 246);
        var position = WindowHelper.VisiblePosition(new(-100000, 100000), size);
        var bounds = new Rectangle(position, size);
        Assert.Contains(Screen.AllScreens, screen => screen.WorkingArea.Contains(bounds));
    });

    private static IEnumerable<Control> Descendants(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }

    private static void SaveScreenshot(Form form, string name)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "WiFiSwitcher.sln"))) root = root.Parent;
        if (root is null) return;
        var directory = Path.Combine(root.FullName, "artifacts", "screenshots");
        Directory.CreateDirectory(directory);
        using var bitmap = new Bitmap(form.Width, form.Height);
        form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size));
        bitmap.Save(Path.Combine(directory, name));
    }

    private static void OnSta(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException, threadScope: true);
                action();
            }
            catch (Exception ex) { failure = ex; }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(15)), "Windows UI test did not finish.");
        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
    }

    private sealed class MemoryConfiguration(AppSettings initial) : IConfigurationService
    {
        public AppSettings Settings { get; private set; } = initial.Copy();
        public SettingsLoadResult Load() => new(Settings.Copy());
        public void Save(AppSettings settings) => Settings = settings.Copy();
    }
}
