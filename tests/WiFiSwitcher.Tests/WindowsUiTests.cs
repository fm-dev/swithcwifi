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
    static WindowsUiTests() => Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ThemeMenuRecolorsTheWidgetAndPersistsWithoutChangingTheConnection(bool light) => OnSta(() =>
    {
        var fake = new FakeWiFiAdapter { Status = new(FakeWiFiAdapter.AdapterId, ConnectionState.Connected, "Profile-A", "Office WiFi") };
        var settings = fake.Settings();
        settings.LightMode = !light;
        var configuration = new MemoryConfiguration(settings);
        var wifi = new WiFiService(fake);
        using var hotkeys = new HotkeyService();
        using var form = new FloatingWidgetForm(wifi, configuration, new(wifi), hotkeys, new(), new(settings), new FakeForegroundMonitor());
        form.Show();
        Application.DoEvents();
        var bounds = form.Bounds;
        var themes = form.ContextMenuStrip!.Items.OfType<ToolStripMenuItem>().Single(i => i.Text == "Tema");
        themes.DropDownItems.OfType<ToolStripMenuItem>().Single(i => i.Name == (light ? "LightTheme" : "DarkTheme")).PerformClick();
        Assert.Equal(light, configuration.Settings.LightMode);
        Assert.Equal(bounds, form.Bounds);
        Assert.Equal(CapsuleDrawing.Background, form.BackColor);
        Assert.Equal(light, form.BackColor.GetBrightness() > 0.5f);
        Assert.True(themes.DropDownItems.OfType<ToolStripMenuItem>().Single(i => i.Name == (light ? "LightTheme" : "DarkTheme")).Checked);
        var mode = light ? "light" : "dark";
        SaveScreenshot(form, $"theme-{mode}-capsule.png");
        ExpandNotch(form);
        var cards = Descendants(form).OfType<NetworkButton>().ToList();
        var automationRow = Descendants(form).OfType<TableLayoutPanel>().Single(p => p.Name == "WidgetAutomation");
        Assert.Equal(2, automationRow.ColumnCount);
        Assert.Empty(automationRow.Controls.OfType<Button>());
        cards.Single(c => c.Assignment.Number == 2).PerformClick();
        Assert.Equal(CapsuleDrawing.ActiveSurface, cards.Single(c => c.IsActive).BackColor);
        Assert.Equal(CapsuleDrawing.SelectedSurface, cards.Single(c => c.IsSelected).BackColor);
        Assert.All(cards, card => Assert.Equal(Theme.Text, card.ForeColor));
        SaveScreenshot(form, $"theme-{mode}-expanded.png");
        CollapseNotch(form);
        var positions = form.ContextMenuStrip.Items.OfType<ToolStripMenuItem>().Single(i => i.Text == "Posisi widget");
        positions.DropDownItems.OfType<ToolStripMenuItem>().Single(i => i.Text == "Kiri tengah").PerformClick();
        SaveScreenshot(form, $"theme-{mode}-sidebar.png");
        Assert.Equal(1, Descendants(form).OfType<NotchHeader>().Single().ProfileNumber);
        Assert.Empty(fake.Requests);
        form.Close();
        Assert.Equal(light, configuration.Load().Settings.Copy().LightMode);
    });

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void SettingsThemeChangesAreSavedOnlyOnConfirmation(bool light, bool confirm) => OnSta(() =>
    {
        var fake = new FakeWiFiAdapter();
        var settings = fake.Settings();
        settings.LightMode = !light;
        AppSettings? saved = null;
        using var form = new SettingsForm(new WiFiService(fake), settings, s => saved = s.Copy());
        form.Show();
        Application.DoEvents();
        Assert.Equal(!light, form.BackColor.GetBrightness() > 0.5f);
        var selector = Descendants(form).OfType<ComboBox>().Single(c => c.Name == "ColorMode");
        Assert.Equal(light ? 0 : 1, selector.SelectedIndex);
        SaveScreenshot(form, $"theme-{(!light ? "light" : "dark")}-settings.png");
        selector.SelectedIndex = light ? 1 : 0;
        Assert.Equal(!light, Theme.LightMode);
        Assert.True(form.RectangleToClient(selector.RectangleToScreen(selector.ClientRectangle)).Right <= form.ClientSize.Width);
        var grid = Descendants(form).OfType<DataGridView>().Single(g => g.Name == "ProfilesGrid");
        Assert.Equal(Theme.Background, grid.DefaultCellStyle.BackColor);
        Assert.Equal(Theme.Text, grid.DefaultCellStyle.ForeColor);
        Descendants(form).OfType<Button>().Single(b => b.Text == (confirm ? "Simpan" : "Batal")).PerformClick();
        if (confirm) { Assert.NotNull(saved); Assert.Equal(light, saved.LightMode); }
        else Assert.Null(saved);
        Assert.Equal(!light, settings.LightMode);
        Assert.Empty(fake.Requests);
    });

    [Theory]
    [InlineData("Tengah atas")]
    [InlineData("Kiri tengah")]
    [InlineData("Kanan tengah")]
    public void MinusReturnsToTheOriginalCapsuleWithoutHidingTheWidget(string menuText) => OnSta(() =>
    {
        var fake = new FakeWiFiAdapter();
        var settings = fake.Settings();
        var configuration = new MemoryConfiguration(settings);
        var wifi = new WiFiService(fake);
        using var hotkeys = new HotkeyService();
        using var form = new FloatingWidgetForm(wifi, configuration, new(wifi), hotkeys, new(), new(settings), new FakeForegroundMonitor());
        form.Show();
        Application.DoEvents();
        var positions = form.ContextMenuStrip!.Items.OfType<ToolStripMenuItem>().Single(i => i.Text == "Posisi widget");
        positions.DropDownItems.OfType<ToolStripMenuItem>().Single(i => i.Text == menuText).PerformClick();
        var compactBounds = form.Bounds;
        var savedPosition = configuration.Settings.WidgetPosition;
        for (var i = 0; i < 2; i++)
        {
            ExpandNotch(form);
            Assert.All(Descendants(form).OfType<NetworkButton>(), card => Assert.True(card.Visible));
            Descendants(form).OfType<Button>().Single(b => b.Text == "−").PerformClick();
            Application.DoEvents();
            Assert.True(form.Visible);
            Assert.Equal(FormWindowState.Normal, form.WindowState);
            Assert.Equal(compactBounds, form.Bounds);
            Assert.Equal(savedPosition, configuration.Settings.WidgetPosition);
            Assert.All(Descendants(form).OfType<NetworkButton>(), card => Assert.False(card.Visible));
            Assert.True(Descendants(form).Single(c => c.Name == "NotchToggle").Visible);
            Assert.True((GetWindowLong(form.Handle, -20) & 0x8) != 0);
        }
        form.Close();
        Assert.Empty(fake.Requests);
    });

    [Theory]
    [InlineData("Tengah atas", 0.95)]
    [InlineData("Kiri tengah", 1.0)]
    [InlineData("Kanan tengah", 0.65)]
    public void PinnedWidgetRecoversItsNativeTopLayerWithoutTakingFocus(string menuText, double opacity) => OnSta(() =>
    {
        var fake = new FakeWiFiAdapter();
        var settings = fake.Settings();
        settings.WidgetOpacity = opacity;
        var wifi = new WiFiService(fake);
        using var hotkeys = new HotkeyService();
        using var form = new FloatingWidgetForm(wifi, new MemoryConfiguration(settings), new(wifi), hotkeys, new(), new(settings), new FakeForegroundMonitor());
        Exception? failure = null;
        form.Shown += (_, _) => form.BeginInvoke(async () =>
        {
            using var other = new Form { Text = "Normal application window" };
            try
            {
                var positions = form.ContextMenuStrip!.Items.OfType<ToolStripMenuItem>().Single(i => i.Text == "Posisi widget");
                positions.DropDownItems.OfType<ToolStripMenuItem>().Single(i => i.Text == menuText).PerformClick();
                other.Show();
                other.Activate();
                await WaitUntilAsync(() => other.ContainsFocus);
                Assert.True((GetWindowLong(form.Handle, -20) & 0x8) != 0);
                Assert.Equal(0, GetWindowLong(other.Handle, -20) & 0x8);
                Assert.True(IsAbove(form.Handle, other.Handle));
                Assert.True(SetWindowPos(form.Handle, new IntPtr(-2), 0, 0, 0, 0, 0x0213));
                Assert.Equal(0, GetWindowLong(form.Handle, -20) & 0x8);
                var foreground = GetForegroundWindow();
                await WaitUntilAsync(() => (GetWindowLong(form.Handle, -20) & 0x8) != 0);
                Assert.True(IsAbove(form.Handle, other.Handle));
                Assert.Equal(foreground, GetForegroundWindow());
                Assert.True(other.ContainsFocus);
                Assert.True(form.Visible);
                Assert.Equal(FormWindowState.Normal, form.WindowState);
                Assert.Empty(fake.Requests);
            }
            catch (Exception ex) { failure = ex; }
            finally { form.Close(); }
        });
        Application.Run(form);
        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
    });

    [Fact]
    public void TrayRestoresAMinimizedWidgetInsteadOfHidingIt() => OnSta(() =>
    {
        var fake = new FakeWiFiAdapter();
        var settings = fake.Settings();
        var wifi = new WiFiService(fake);
        using var hotkeys = new HotkeyService();
        using var form = new FloatingWidgetForm(wifi, new MemoryConfiguration(settings), new(wifi), hotkeys, new(), new(settings), new FakeForegroundMonitor());
        form.Show();
        Application.DoEvents();
        form.WindowState = FormWindowState.Minimized;
        var toggle = (ToolStripMenuItem)form.ContextMenuStrip!.Items[0];
        toggle.PerformClick();
        Assert.Equal(FormWindowState.Normal, form.WindowState);
        Assert.True(form.Visible);
        Assert.True((GetWindowLong(form.Handle, -20) & 0x8) != 0);
        toggle.PerformClick();
        Assert.False(form.Visible);
        toggle.PerformClick();
        Assert.True(form.Visible);
        Assert.Equal(FormWindowState.Normal, form.WindowState);
        form.Close();
        Assert.Empty(fake.Requests);
    });

    [Fact]
    public void ExplicitlyHiddenWidgetStaysHiddenWhilePinIsEnabled() => OnSta(() =>
    {
        var fake = new FakeWiFiAdapter();
        var settings = fake.Settings();
        var wifi = new WiFiService(fake);
        using var hotkeys = new HotkeyService();
        using var form = new FloatingWidgetForm(wifi, new MemoryConfiguration(settings), new(wifi), hotkeys, new(), new(settings), new FakeForegroundMonitor());
        Exception? failure = null;
        form.Shown += (_, _) => form.BeginInvoke(async () =>
        {
            try
            {
                ((ToolStripMenuItem)form.ContextMenuStrip!.Items[0]).PerformClick();
                await Task.Delay(300);
                Assert.False(form.Visible);
                Assert.False(WindowHelper.TryRestoreTopMost(form));
                Assert.False(form.Visible);
            }
            catch (Exception ex) { failure = ex; }
            finally { form.Close(); }
        });
        Application.Run(form);
        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
    });

    [Fact]
    public void TopLayerRecoveryRespectsPinOff() => OnSta(() =>
    {
        var fake = new FakeWiFiAdapter();
        var settings = fake.Settings();
        var configuration = new MemoryConfiguration(settings);
        var wifi = new WiFiService(fake);
        using var hotkeys = new HotkeyService();
        using var form = new FloatingWidgetForm(wifi, configuration, new(wifi), hotkeys, new(), new(settings), new FakeForegroundMonitor());
        Exception? failure = null;
        form.Shown += (_, _) => form.BeginInvoke(async () =>
        {
            using var other = new Form { Text = "Normal application window" };
            try
            {
                ExpandNotch(form);
                Descendants(form).OfType<Button>().Single(b => b.AccessibleName == "Ubah Selalu di atas").PerformClick();
                other.Show();
                other.Activate();
                await Task.Delay(300);
                Assert.False(form.TopMost);
                Assert.False(configuration.Settings.AlwaysOnTop);
                Assert.Equal(0, GetWindowLong(form.Handle, -20) & 0x8);
                Assert.True(form.Visible);
            }
            catch (Exception ex) { failure = ex; }
            finally { form.Close(); }
        });
        Application.Run(form);
        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
    });

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr window, int index);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr window, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompactToggleKeepsFocusDrawingInsideTheSwitch(bool isChecked) => OnSta(() =>
    {
        using var form = new Form
        {
            FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false,
            BackColor = CapsuleDrawing.Background, Font = new Font("Segoe UI", 9)
        };
        using var toggle = new CapsuleToggle { Checked = isChecked, BackColor = CapsuleDrawing.Background };
        form.Controls.Add(toggle);
        form.Show();
        Application.DoEvents();
        var scale = toggle.DeviceDpi / 96f;
        form.ClientSize = new Size((int)(100 * scale), (int)(56 * scale));
        toggle.Bounds = new Rectangle((int)(16 * scale), (int)(16 * scale), (int)(42 * scale), (int)(22 * scale));
        Assert.True(toggle.Focus());
        SendMessage(toggle.Handle, 0x0127, (IntPtr)0x10002, IntPtr.Zero);
        using var rendered = new Bitmap(toggle.Width, toggle.Height);
        toggle.DrawToBitmap(rendered, toggle.ClientRectangle);
        SaveScreenshot(form, isChecked ? "toggle-focused-on.png" : "toggle-focused-off.png");
        var clearMargin = (int)Math.Round(2 * scale);
        for (var y = 0; y < toggle.Height; y++)
            for (var x = 0; x < clearMargin; x++)
            {
                Assert.Equal(toggle.BackColor.ToArgb(), rendered.GetPixel(x, y).ToArgb());
                Assert.Equal(toggle.BackColor.ToArgb(), rendered.GetPixel(toggle.Width - 1 - x, y).ToArgb());
            }
        Assert.Equal("Auto Switch", toggle.AccessibleName);
        Assert.Equal(isChecked, toggle.Checked);
        form.Close();
    });

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CardSelectionRequiresConfirmationAndOnlyHighlightsVerifiedConnection(bool failFirstAttempt) => OnSta(() =>
    {
        var fake = new FakeWiFiAdapter
        {
            Status = new(FakeWiFiAdapter.AdapterId, ConnectionState.Connected, "Profile-A", "Office WiFi")
        };
        var settings = fake.Settings();
        settings.Networks[0].DisplayName = "Internet";
        settings.Networks[1].DisplayName = "Development";
        settings.Networks[1].Number = 12;
        settings.Networks[2].DisplayName = "Hotspot";
        var wifi = new WiFiService(fake);
        using var hotkeys = new HotkeyService();
        using var form = new FloatingWidgetForm(wifi, new MemoryConfiguration(settings), new(wifi), hotkeys, new(), new(settings), new FakeForegroundMonitor());
        Exception? failure = null;
        form.Shown += (_, _) => form.BeginInvoke(async () =>
        {
            try
            {
                ExpandNotch(form);
                var cards = Descendants(form).OfType<NetworkButton>().ToList();
                var header = Descendants(form).OfType<NotchHeader>().Single();
                var internet = cards.Single(b => b.Assignment.Number == 1);
                var development = cards.Single(b => b.Assignment.Number == 12);
                var confirm = Descendants(form).OfType<Button>().Single(b => b.Name == "SwitchNetworkButton");
                Assert.False(confirm.Enabled);
                development.PerformClick();
                Assert.True(development.IsSelected);
                Assert.False(development.IsActive);
                Assert.True(internet.IsActive);
                Assert.Equal(1, header.ProfileNumber);
                Assert.Empty(fake.Requests);
                Assert.All(cards, card => Assert.Equal(cards[0].Top, card.Top));
                Assert.False(((FlowLayoutPanel)internet.Parent!).VerticalScroll.Visible);
                Assert.Equal("Alihkan ke Development", confirm.Text);
                Assert.True(confirm.Enabled);
                SaveScreenshot(form, "figma-expanded-manual.png");
                if (failFirstAttempt) fake.RequestError = new InvalidOperationException("Koneksi ditolak Windows.");
                confirm.PerformClick();
                if (failFirstAttempt)
                {
                    await WaitUntilAsync(() => confirm.Enabled);
                    Assert.False(development.IsActive);
                    Assert.True(development.IsSelected);
                    Assert.NotEqual(12, header.ProfileNumber);
                    Assert.Single(fake.Requests);
                    SaveScreenshot(form, "figma-connection-failed.png");
                    fake.RequestError = null;
                    confirm.PerformClick();
                }
                await WaitUntilAsync(() => development.IsActive);
                Assert.False(internet.IsActive);
                Assert.Equal(12, header.ProfileNumber);
                Assert.False(confirm.Enabled);
                Assert.Equal("Terhubung", confirm.Text);
                Assert.Equal(failFirstAttempt ? 2 : 1, fake.Requests.Count);
                Assert.All(fake.Requests, request => Assert.Equal("Profile-B", request.ProfileName));
            }
            catch (Exception ex) { failure = ex; }
            finally { form.Close(); }
        });
        Application.Run(form);
        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
    });

    [Theory]
    [InlineData(ConnectionState.Connected, "Profile-A", 1)]
    [InlineData(ConnectionState.Connected, "Profile-B", 2)]
    [InlineData(ConnectionState.Connected, "Unknown profile", null)]
    [InlineData(ConnectionState.Disconnected, "Profile-A", null)]
    [InlineData(ConnectionState.Connecting, "Profile-A", null)]
    [InlineData(ConnectionState.Failed, "Profile-A", null)]
    public void CapsuleNumberComesFromTheVerifiedProfile(ConnectionState state, string profile, int? expectedNumber) => OnSta(() =>
    {
        var fake = new FakeWiFiAdapter
        {
            Status = new(FakeWiFiAdapter.AdapterId, state, profile, "Same SSID")
        };
        var settings = fake.Settings();
        var wifi = new WiFiService(fake);
        using var hotkeys = new HotkeyService();
        using var form = new FloatingWidgetForm(wifi, new MemoryConfiguration(settings), new(wifi), hotkeys, new(), new(settings), new FakeForegroundMonitor());
        form.Show();
        Application.DoEvents();
        var header = Descendants(form).OfType<NotchHeader>().Single();
        Assert.Equal(expectedNumber, header.ProfileNumber);
        Assert.Equal(state == ConnectionState.Connected, header.Connected);
        if (expectedNumber is not null) Assert.Contains($"Profil {expectedNumber}", header.AccessibleDescription);
        Assert.Empty(fake.Requests);
        form.Close();
    });

    [Fact]
    public void RemovingSelectedProfileClearsThePendingChoice() => OnSta(() =>
    {
        var fake = new FakeWiFiAdapter();
        var settings = fake.Settings();
        var wifi = new WiFiService(fake);
        using var hotkeys = new HotkeyService();
        using var form = new FloatingWidgetForm(wifi, new MemoryConfiguration(settings), new(wifi), hotkeys, new(), new(settings), new FakeForegroundMonitor());
        form.Show();
        Application.DoEvents();
        ExpandNotch(form);
        Descendants(form).OfType<NetworkButton>().Single(b => b.Assignment.Number == 2).PerformClick();
        fake.Profiles.RemoveAll(p => p.ProfileName == "Profile-B");
        Descendants(form).OfType<Button>().Single(b => b.Text == "Perbarui").PerformClick();
        Application.DoEvents();
        var confirm = Descendants(form).OfType<Button>().Single(b => b.Name == "SwitchNetworkButton");
        Assert.False(confirm.Enabled);
        Assert.Equal("Alihkan", confirm.Text);
        Assert.DoesNotContain(Descendants(form).OfType<NetworkButton>(), b => b.IsSelected);
        Assert.Empty(fake.Requests);
        form.Close();
    });

    [Fact]
    public void AutomaticModeShowsTheApplicationAndItsTargetProfile() => OnSta(() =>
    {
        var fake = new FakeWiFiAdapter
        {
            Status = new(FakeWiFiAdapter.AdapterId, ConnectionState.Connected, "Profile-B", "Development WiFi")
        };
        var settings = fake.Settings();
        settings.Networks[0].DisplayName = "Internet";
        settings.Networks[1].DisplayName = "Development";
        settings.Networks[2].DisplayName = "Hotspot";
        settings.AutoSwitch.Enabled = settings.AutoSwitch.ConnectionImpactAcknowledged = true;
        var rule = AutoSwitchTests.Rule(AutoSwitchTests.Sql, "Profile-B");
        rule.DisplayName = "SSMS";
        settings.AutoSwitch.Rules.Add(rule);
        var monitor = new FakeForegroundMonitor();
        monitor.Focus(AutoSwitchTests.Sql);
        var wifi = new WiFiService(fake);
        using var hotkeys = new HotkeyService();
        using var form = new FloatingWidgetForm(wifi, new MemoryConfiguration(settings), new(wifi), hotkeys, new(), new(settings), monitor, new ManualTimeProvider());
        form.Show();
        Application.DoEvents();
        ExpandNotch(form);
        Assert.True(Descendants(form).OfType<CheckBox>().Single(c => c.Name == "AutoSwitchToggle").Checked);
        Assert.Equal("SSMS → Development", Descendants(form).OfType<Label>().Single(l => l.Name == "AutoSwitchStatus").Text);
        Assert.True(Descendants(form).OfType<NetworkButton>().Single(b => b.Assignment.Number == 2).IsActive);
        var cards = Descendants(form).OfType<NetworkButton>().ToList();
        Assert.All(cards, card => Assert.Equal(cards[0].Top, card.Top));
        Assert.False(((FlowLayoutPanel)cards[0].Parent!).VerticalScroll.Visible);
        SaveScreenshot(form, "figma-expanded-auto.png");
        Assert.Empty(fake.Requests);
        form.Close();
    });

    [Fact]
    public void ExpandedPanelScalesButtonsWithTextAndSeparatesAutomation() => OnSta(() =>
    {
        var fake = new FakeWiFiAdapter();
        var settings = fake.Settings();
        var wifi = new WiFiService(fake);
        using var hotkeys = new HotkeyService();
        using var form = new FloatingWidgetForm(wifi, new MemoryConfiguration(settings), new(wifi), hotkeys, new(), new(settings), new FakeForegroundMonitor());
        form.Show();
        Application.DoEvents();
        ExpandNotch(form);
        var controls = Descendants(form).ToList();
        var actions = controls.Single(c => c.Name == "WidgetActions");
        var automation = controls.Single(c => c.Name == "WidgetAutomation");
        Assert.True(actions.Bottom <= automation.Top);
        var scale = form.DeviceDpi / 96f;
        Assert.Equal((int)Math.Round(16 * scale), form.Padding.Left);
        Assert.Equal((int)Math.Round(12 * scale), form.Padding.Top);
        foreach (var button in controls.OfType<Button>().Where(b => b.Visible && b is not NetworkButton && b.Name != "NotchToggle"))
        {
            var text = TextRenderer.MeasureText(button.Text, button.Font, Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            var padding = (button.Width < 48 * scale ? 4 : 8) * scale;
            Assert.True(button.Width >= text.Width + padding * 2,
                $"Clipped text at {form.DeviceDpi} DPI: {button.Text}, button {button.Size}, text {text}.");
            Assert.True(button.Height >= button.Font.Height + 4 * scale);
        }
        var toggle = controls.OfType<CheckBox>().Single(c => c.Name == "AutoSwitchToggle");
        Assert.Same(automation, toggle.Parent);
        Assert.All(actions.Controls.Cast<Control>(), c => Assert.True(c.Bounds.Right <= actions.ClientSize.Width));
        SaveScreenshot(form, $"notch-panel-{form.DeviceDpi}-dpi.png");
        form.Close();
        Assert.Empty(fake.Requests);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NotchStartsCompactAtTopCenterAndTogglesWithoutChangingWiFi(bool connected) => OnSta(() =>
    {
        var fake = new FakeWiFiAdapter
        {
            Status = connected ? new(FakeWiFiAdapter.AdapterId, ConnectionState.Connected, "Profile-A", "Office WiFi")
                : new(FakeWiFiAdapter.AdapterId, ConnectionState.Disconnected)
        };
        var settings = fake.Settings();
        settings.WidgetPosition = null;
        var wifi = new WiFiService(fake);
        using var hotkeys = new HotkeyService();
        using var form = new FloatingWidgetForm(wifi, new MemoryConfiguration(settings), new(wifi), hotkeys, new(), new(settings), new FakeForegroundMonitor());
        form.Show();
        Application.DoEvents();
        var toggle = Descendants(form).OfType<Button>().Single(b => b.Name == "NotchToggle");
        var compactSize = form.Size;
        var area = Screen.FromControl(form).WorkingArea;
        Assert.Equal(WindowHelper.NotchPosition(area, form.Size), form.Location);
        Assert.True(form.TopMost);
        Assert.False(form.ShowInTaskbar);
        Assert.Equal(connected ? "Office WiFi" : "WiFi terputus", toggle.Text);
        Assert.Equal(Padding.Empty, form.Padding);
        Assert.Equal(toggle.Height, form.ClientSize.Height);
        Assert.All(Descendants(form).OfType<NetworkButton>(), b => Assert.False(b.Visible));
        SaveScreenshot(form, connected ? "figma-collapsed-connected.png" : "figma-collapsed-disconnected.png");
        toggle.PerformClick();
        Assert.True(form.Width > compactSize.Width);
        Assert.True(form.Height > compactSize.Height);
        Assert.Equal(WindowHelper.NotchPosition(area, form.Size), form.Location);
        Assert.All(Descendants(form).OfType<NetworkButton>(), b => Assert.True(b.Visible));
        CollapseNotch(form);
        Assert.Equal(compactSize, form.Size);
        Assert.Equal(WindowHelper.NotchPosition(area, compactSize), form.Location);
        Assert.All(Descendants(form).OfType<NetworkButton>(), b => Assert.False(b.Visible));
        ExpandNotch(form);
        CollapseNotch(form);
        Assert.Equal(compactSize, form.Size);
        form.Close();
        Assert.Empty(fake.Requests);
    });

    [Fact]
    public void HoverKeepsTheWidgetCompactAndSwitchingAppsCollapsesThePanel() => OnSta(() =>
    {
        var fake = new FakeWiFiAdapter();
        var settings = fake.Settings();
        var wifi = new WiFiService(fake);
        using var hotkeys = new HotkeyService();
        using var form = new FloatingWidgetForm(wifi, new MemoryConfiguration(settings), new(wifi), hotkeys, new(), new(settings), new FakeForegroundMonitor());
        var originalCursor = Cursor.Position;
        Exception? failure = null;
        form.Shown += (_, _) => form.BeginInvoke(async () =>
        {
            using var other = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual,
                Bounds = new Rectangle(Screen.FromControl(form).WorkingArea.Left, form.Bottom + 100, 160, 100) };
            try
            {
                other.Show();
                other.Activate();
                var compactSize = form.Size;
                Cursor.Position = new Point(other.Left + 40, other.Top + 40);
                await Task.Delay(150);
                Cursor.Position = new Point(form.Left + form.Width / 2, form.Top + form.Height / 2);
                await Task.Delay(300);
                Assert.Equal(compactSize, form.Size);
                Assert.False(form.ContainsFocus);
                ExpandNotch(form);
                await WaitUntilAsync(() => form.ContainsFocus);
                Assert.True(form.Height > compactSize.Height);
                other.Activate();
                await WaitUntilAsync(() => form.Size == compactSize);
                await Task.Delay(150);
                Assert.Equal(compactSize, form.Size);
                Assert.Empty(fake.Requests);
            }
            catch (Exception ex) { failure = ex; }
            finally { Cursor.Position = originalCursor; form.Close(); }
        });
        Application.Run(form);
        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
    });

    [Theory]
    [InlineData(0, 0, 1920, 1080)]
    [InlineData(-1920, 40, 1920, 1040)]
    [InlineData(1920, -1080, 2560, 1080)]
    public void NotchCentersOnTheChosenMonitor(int x, int y, int width, int height)
    {
        var area = new Rectangle(x, y, width, height);
        foreach (var size in new[] { new Size(320, 40), new Size(640, 280) })
        {
            var location = WindowHelper.NotchPosition(area, size);
            Assert.Equal(y, location.Y);
            Assert.Equal(x + (width - size.Width) / 2, location.X);
            Assert.True(area.Contains(new Rectangle(location, size)));
        }
    }

    [Theory]
    [InlineData(0, 0, 1920, 1080)]
    [InlineData(-1920, 40, 1920, 1040)]
    [InlineData(1920, -1080, 2560, 1080)]
    public void FloatingPositionsStayOnScreenAndPreserveTheCompactAnchor(int x, int y, int width, int height)
    {
        var area = new Rectangle(x, y, width, height);
        var compact = new Size(300, 36);
        foreach (var alignment in new[] { HorizontalAlignment.Left, HorizontalAlignment.Center, HorizontalAlignment.Right })
        {
            var position = WindowHelper.DockPosition(area, compact, alignment, 12);
            var collapsed = WindowHelper.FloatingPosition(area, compact, compact.Width, position);
            Assert.Equal(new Point(position.X, position.Y), collapsed);
            Assert.True(area.Contains(new Rectangle(collapsed, compact)));
            var expanded = WindowHelper.FloatingPosition(area, new Size(440, 300), compact.Width, position);
            Assert.True(area.Contains(new Rectangle(expanded, new Size(440, 300))));
            Assert.Equal(collapsed, WindowHelper.FloatingPosition(area, compact, compact.Width, position));
            Assert.Equal(alignment == HorizontalAlignment.Center ? y + 12 : y + (height - compact.Height) / 2, position.Y);
        }
        var restored = WindowHelper.FloatingPosition(area, compact, compact.Width, new(-100000, 100000));
        Assert.True(area.Contains(new Rectangle(restored, compact)));
    }

    [Theory]
    [InlineData(HorizontalAlignment.Left, "Kiri tengah")]
    [InlineData(HorizontalAlignment.Center, "Tengah atas")]
    [InlineData(HorizontalAlignment.Right, "Kanan tengah")]
    public void PositionPresetsAreSavedAndRestoredAfterOpeningThePanel(HorizontalAlignment alignment, string menuText) => OnSta(() =>
    {
        var fake = new FakeWiFiAdapter();
        var settings = fake.Settings();
        var configuration = new MemoryConfiguration(settings);
        var wifi = new WiFiService(fake);
        using var hotkeys = new HotkeyService();
        using var form = new FloatingWidgetForm(wifi, configuration, new(wifi), hotkeys, new(), new(settings), new FakeForegroundMonitor());
        form.Show();
        Application.DoEvents();
        var positions = form.ContextMenuStrip!.Items.OfType<ToolStripMenuItem>().Single(i => i.Text == "Posisi widget");
        positions.DropDownItems.OfType<ToolStripMenuItem>().Single(i => i.Text == menuText).PerformClick();
        var area = Screen.FromControl(form).WorkingArea;
        var compactSize = form.Size;
        var horizontal = new Size((int)Math.Round(300 * form.DeviceDpi / 96f), (int)Math.Round(36 * form.DeviceDpi / 96f));
        var target = WindowHelper.DockPosition(area, horizontal, alignment, (int)Math.Round(12 * form.DeviceDpi / 96f));
        var compactLocation = WindowHelper.DockedPosition(area, compactSize, horizontal, alignment, target);
        Assert.Equal(target, configuration.Settings.WidgetPosition);
        Assert.Equal(compactLocation, form.Location);
        Assert.Equal(alignment != HorizontalAlignment.Center, form.Height > form.Width);
        ExpandNotch(form);
        Assert.Equal(WindowHelper.DockedPosition(area, form.Size, horizontal, alignment, target), form.Location);
        CollapseNotch(form);
        Assert.Equal(compactLocation, form.Location);
        form.Close();
        using var restoredHotkeys = new HotkeyService();
        using var restored = new FloatingWidgetForm(wifi, configuration, new(wifi), restoredHotkeys, new(), configuration.Load(), new FakeForegroundMonitor());
        restored.Show();
        Application.DoEvents();
        Assert.Equal(compactLocation, restored.Location);
        Assert.Equal(compactSize, restored.Size);
        restored.Close();
        Assert.Empty(fake.Requests);
    });

    [Fact]
    public void MovingTheWidgetSavesItsPositionWithoutDriftingWhenExpanded() => OnSta(() =>
    {
        var fake = new FakeWiFiAdapter();
        var settings = fake.Settings();
        var configuration = new MemoryConfiguration(settings);
        var wifi = new WiFiService(fake);
        using var hotkeys = new HotkeyService();
        using var form = new FloatingWidgetForm(wifi, configuration, new(wifi), hotkeys, new(), new(settings), new FakeForegroundMonitor());
        form.Show();
        Application.DoEvents();
        var area = Screen.FromControl(form).WorkingArea;
        var target = new Point(area.Left + 24, area.Top + (area.Height - form.Height) / 2);
        var horizontal = form.Size;
        form.Location = target;
        SendMessage(form.Handle, 0x0232, IntPtr.Zero, IntPtr.Zero);
        Assert.Equal(new WidgetPosition(target.X, target.Y), configuration.Settings.WidgetPosition);
        Assert.True(form.Height > form.Width);
        var compactSize = form.Size;
        ExpandNotch(form);
        SendMessage(form.Handle, 0x0232, IntPtr.Zero, IntPtr.Zero);
        var saved = configuration.Settings.WidgetPosition!;
        var expected = WindowHelper.DockedPosition(area, compactSize, horizontal, HorizontalAlignment.Left, saved);
        CollapseNotch(form);
        Assert.Equal(expected, form.Location);
        ExpandNotch(form);
        CollapseNotch(form);
        Assert.Equal(expected, form.Location);
        form.Location = new Point(area.Left + (area.Width - form.Width) / 2, area.Top + (area.Height - form.Height) / 2);
        SendMessage(form.Handle, 0x0232, IntPtr.Zero, IntPtr.Zero);
        Assert.True(form.Width > form.Height);
        Assert.Equal(horizontal, form.Size);
        form.Close();
        Assert.Empty(fake.Requests);
    });

    [Theory]
    [InlineData(HorizontalAlignment.Left, "Kiri tengah", 0)]
    [InlineData(HorizontalAlignment.Left, "Kiri tengah", 3)]
    [InlineData(HorizontalAlignment.Left, "Kiri tengah", 13)]
    [InlineData(HorizontalAlignment.Right, "Kanan tengah", 0)]
    [InlineData(HorizontalAlignment.Right, "Kanan tengah", 3)]
    [InlineData(HorizontalAlignment.Right, "Kanan tengah", 13)]
    public void SideDockingUsesAVerticalCapsuleAndASingleColumnPanel(HorizontalAlignment alignment, string menuText, int profileCount) => OnSta(() =>
    {
        var fake = new FakeWiFiAdapter
        {
            Status = new(FakeWiFiAdapter.AdapterId, ConnectionState.Connected, "Profile-A", "BRI-Digital")
        };
        for (var i = 4; i <= profileCount; i++) fake.Profiles.Add(new(FakeWiFiAdapter.AdapterId, $"Profile-{i}"));
        var settings = fake.Settings();
        settings.Networks[0].DisplayName = "Internet";
        settings.Networks[1].DisplayName = "Development";
        settings.Networks[2].DisplayName = "Hotspot";
        if (profileCount == 0) settings.Networks.ForEach(n => n.Enabled = false);
        var wifi = new WiFiService(fake);
        using var hotkeys = new HotkeyService();
        using var form = new FloatingWidgetForm(wifi, new MemoryConfiguration(settings), new(wifi), hotkeys, new(), new(settings), new FakeForegroundMonitor());
        form.Show();
        Application.DoEvents();
        var positions = form.ContextMenuStrip!.Items.OfType<ToolStripMenuItem>().Single(i => i.Text == "Posisi widget");
        positions.DropDownItems.OfType<ToolStripMenuItem>().Single(i => i.Text == menuText).PerformClick();
        var compactBounds = form.Bounds;
        var header = (NotchHeader)Descendants(form).OfType<Button>().Single(b => b.Name == "NotchToggle");
        Assert.True(header.Vertical);
        Assert.Equal(new Size((int)Math.Round(44 * form.DeviceDpi / 96f), (int)Math.Round(124 * form.DeviceDpi / 96f)), form.ClientSize);
        Assert.Equal(profileCount == 0 ? (int?)null : 1, header.ProfileNumber);
        Assert.Equal(form.ClientRectangle, header.Bounds);
        Assert.Equal(alignment, header.Alignment);
        Assert.True(header.IsTogglePoint(new Point(header.Width / 2, header.Height - 8)));
        Assert.False(header.IsTogglePoint(new Point(header.Width / 2, 20)));
        var area = Screen.FromControl(form).WorkingArea;
        Assert.True(area.Contains(form.Bounds));
        if (profileCount == 3) SaveScreenshot(form, $"slim-sidebar-{alignment}.png");
        ExpandNotch(form);
        Assert.True(form.Height > form.Width);
        Assert.True(area.Contains(form.Bounds));
        var cards = Descendants(form).OfType<NetworkButton>().ToList();
        Assert.Equal(profileCount, cards.Count);
        if (cards.Count > 0)
        {
            Assert.All(cards, card => Assert.Equal(cards[0].Left, card.Left));
            Assert.True(cards[1].Top > cards[0].Top);
            Assert.Equal(profileCount > 3, ((FlowLayoutPanel)cards[0].Parent!).VerticalScroll.Visible);
        }
        foreach (var button in Descendants(form).OfType<Button>().Where(b => b.Visible && b is not NetworkButton))
        {
            var bounds = form.RectangleToClient(button.RectangleToScreen(button.ClientRectangle));
            Assert.True(form.ClientRectangle.Contains(bounds), $"Clipped side action: {button.Text}, {bounds}.");
            var text = TextRenderer.MeasureText(button.Text, button.Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            Assert.True(button.Width >= text.Width + 8 * form.DeviceDpi / 96f, $"Clipped side action text: {button.Text}.");
        }
        if (profileCount == 3)
        {
            cards[1].PerformClick();
            var confirm = Descendants(form).OfType<Button>().Single(b => b.Name == "SwitchNetworkButton");
            Assert.True(confirm.Enabled);
            Assert.Equal("Alihkan ke Development", confirm.Text);
        }
        SaveScreenshot(form, $"vertical-panel-{alignment}-{profileCount}-profiles.png");
        if (profileCount == 3)
        {
            Descendants(form).OfType<Button>().Single(b => b.Name == "SwitchNetworkButton").PerformClick();
            Application.DoEvents();
            Assert.True(cards[1].IsActive);
            Assert.Equal(2, header.ProfileNumber);
            Assert.Equal("Profile-B", Assert.Single(fake.Requests).ProfileName);
        }
        CollapseNotch(form);
        Assert.Equal(compactBounds, form.Bounds);
        form.Close();
        Assert.Equal(profileCount == 3 ? 1 : 0, fake.Requests.Count);
    });

    [Theory]
    [InlineData(0, 0, 1920, 1080)]
    [InlineData(-1920, 40, 1920, 1040)]
    [InlineData(1920, -1080, 2560, 1080)]
    public void SideDockingPreservesItsEdgeAndAnchorAcrossOrientationChanges(int x, int y, int width, int height)
    {
        var area = new Rectangle(x, y, width, height);
        var horizontal = new Size(300, 36);
        foreach (var alignment in new[] { HorizontalAlignment.Left, HorizontalAlignment.Right })
        {
            var anchor = WindowHelper.DockPosition(area, horizontal, alignment, 12);
            Assert.Equal(alignment, WindowHelper.SideAlignment(area, new Rectangle(new Point(anchor.X, anchor.Y), horizontal), 32));
            foreach (var size in new[] { new Size(44, 124), new Size(320, 514) })
            {
                var point = WindowHelper.DockedPosition(area, size, horizontal, alignment, anchor);
                var bounds = new Rectangle(point, size);
                Assert.True(area.Contains(bounds));
                Assert.Equal(anchor, WindowHelper.CompactAnchor(bounds, horizontal, alignment));
                if (alignment == HorizontalAlignment.Left) Assert.Equal(area.Left + 12, bounds.Left);
                else Assert.Equal(area.Right - 12, bounds.Right);
            }
        }
    }

    [Fact]
    public void CollapsingLeavesOnlyTheCapsuleWindowAndNoExtraRectangleBelowIt() => OnSta(() =>
    {
        var fake = new FakeWiFiAdapter();
        var settings = fake.Settings();
        var wifi = new WiFiService(fake);
        using var hotkeys = new HotkeyService();
        using var form = new FloatingWidgetForm(wifi, new MemoryConfiguration(settings), new(wifi), hotkeys, new(), new(settings), new FakeForegroundMonitor());
        form.Show();
        Application.DoEvents();
        for (var i = 0; i < 3; i++)
        {
            ExpandNotch(form);
            CollapseNotch(form);
            Application.DoEvents();
            var header = Descendants(form).OfType<Button>().Single(b => b.Name == "NotchToggle");
            Assert.True(GetWindowRect(form.Handle, out var window));
            Assert.True(GetClientRect(form.Handle, out var client));
            Assert.Equal(header.Height, window.Bottom - window.Top);
            Assert.Equal(header.Height, client.Bottom - client.Top);
            Assert.Equal(form.Width, window.Right - window.Left);
            Assert.Equal(Padding.Empty, form.Padding);
            Assert.False(form.Region!.IsVisible(form.Width / 2, header.Height + 1));
            Assert.All(Descendants(form).OfType<NetworkButton>(), card => Assert.False(card.Visible));
        }
        SaveScreenshot(form, "movable-capsule.png");
        form.Close();
    });

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRectangle { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr window, out NativeRectangle bounds);

    [DllImport("user32.dll")]
    private static extern bool GetClientRect(IntPtr window, out NativeRectangle bounds);

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(13)]
    public void ExpandedNotchKeepsActionsVisibleAndUsesRoundedHitRegions(int profileCount) => OnSta(() =>
    {
        var fake = new FakeWiFiAdapter();
        for (var i = 4; i <= profileCount; i++) fake.Profiles.Add(new(FakeWiFiAdapter.AdapterId, $"Profile-{i}"));
        fake.Status = profileCount == 0 ? new(FakeWiFiAdapter.AdapterId, ConnectionState.Disconnected)
            : new(FakeWiFiAdapter.AdapterId, ConnectionState.Connected, "Profile-A", "Office WiFi");
        var settings = fake.Settings();
        settings.Networks[0].DisplayName = "Internet";
        settings.Networks[1].DisplayName = "Development";
        settings.Networks[2].DisplayName = "Hotspot";
        if (profileCount == 0) settings.Networks.ForEach(n => n.Enabled = false);
        var wifi = new WiFiService(fake);
        using var hotkeys = new HotkeyService();
        using var form = new FloatingWidgetForm(wifi, new MemoryConfiguration(settings), new(wifi), hotkeys, new(), new(settings), new FakeForegroundMonitor());
        form.Show();
        ExpandNotch(form);
        Application.DoEvents();
        Assert.NotNull(form.Region);
        Assert.False(form.Region.IsVisible(0, 0));
        Assert.True(form.Region.IsVisible(form.Width / 2, form.Height / 2));
        var controls = Descendants(form).ToList();
        Assert.Equal(profileCount, controls.OfType<NetworkButton>().Count());
        var firstRow = controls.OfType<NetworkButton>().Take(3).ToList();
        if (firstRow.Count > 0)
        {
            Assert.All(firstRow, card => Assert.Equal(firstRow[0].Top, card.Top));
            Assert.All(firstRow, card => Assert.True(card.Parent!.ClientRectangle.Contains(card.Bounds)));
            Assert.Equal(profileCount > 9, ((FlowLayoutPanel)firstRow[0].Parent!).VerticalScroll.Visible);
        }
        Assert.Equal(profileCount == 0, controls.Single(c => c.Name == "EmptyNetworksMessage").Visible);
        foreach (var headerItem in controls.Where(c => c.Name == "ApplicationLogo" || c is ConnectionIndicator))
        {
            for (var item = headerItem; item.Parent is not null && item.Parent != form; item = item.Parent)
                Assert.True(item.Parent.ClientRectangle.Contains(item.Bounds), $"Header clipped: {headerItem.Name}, {item.Bounds}.");
        }
        foreach (var button in controls.OfType<Button>().Where(b => b.Visible && b is not NetworkButton && b.Name != "NotchToggle"))
        {
            Assert.True(button.Visible);
            var bounds = form.RectangleToClient(button.RectangleToScreen(button.ClientRectangle));
            Assert.True(form.ClientRectangle.Contains(bounds), $"Action clipped: {button.Text}, {bounds}.");
            Assert.True(form.Region.IsVisible(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2));
            Assert.NotNull(button.Region);
            Assert.False(button.Region.IsVisible(0, 0));
        }
        var toggle = controls.OfType<CheckBox>().Single(c => c.Name == "AutoSwitchToggle");
        Assert.True(toggle.Visible);
        Assert.False(toggle.Checked);
        var toggleBounds = form.RectangleToClient(toggle.RectangleToScreen(toggle.ClientRectangle));
        Assert.True(form.ClientRectangle.Contains(toggleBounds));
        if (profileCount > 0)
            Assert.True(controls.OfType<NetworkButton>().Single(b => b.Assignment.Number == 1).IsActive);
        SaveScreenshot(form, profileCount == 3 ? "notch-expanded.png" : $"notch-{profileCount}-profiles.png");
        form.Close();
        Assert.Empty(fake.Requests);
    });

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
    public void ManualSelectionTurnsTheToggleOffAndTheToggleCanResumeAutomaticMode() => OnSta(() =>
    {
        var fake = new FakeWiFiAdapter { RequestGate = new(TaskCreationOptions.RunContinuationsAsynchronously) };
        var settings = fake.Settings();
        settings.AutoSwitch.Enabled = settings.AutoSwitch.ConnectionImpactAcknowledged = true;
        settings.AutoSwitch.Rules.Add(AutoSwitchTests.Rule(AutoSwitchTests.Sql, "Profile-B"));
        var monitor = new FakeForegroundMonitor();
        monitor.Focus(AutoSwitchTests.Sql);
        var clock = new ManualTimeProvider();
        var wifi = new WiFiService(fake);
        var configuration = new MemoryConfiguration(settings);
        using var hotkeys = new HotkeyService();
        using var form = new FloatingWidgetForm(wifi, configuration, new(wifi), hotkeys, new(), new(settings), monitor, clock);
        Exception? failure = null;
        form.Shown += (_, _) => form.BeginInvoke(async () =>
        {
            try
            {
                ExpandNotch(form);
                clock.Advance(1500);
                await WaitUntilAsync(() => fake.Requests.Count == 1);
                var controls = Descendants(form).ToList();
                Assert.Contains("Menghubungkan", controls.OfType<ConnectionIndicator>().Single().Text);
                SaveScreenshot(form, "notch-connecting.png");
                var manual = controls.OfType<NetworkButton>().Single(b => b.Assignment.Number == 1);
                Assert.True(manual.Enabled);
                manual.PerformClick();
                controls.OfType<Button>().Single(b => b.Name == "SwitchNetworkButton").PerformClick();
                var toggle = controls.OfType<CheckBox>().Single(c => c.Name == "AutoSwitchToggle");
                Assert.Contains("Manual mode", controls.OfType<Label>().Single(l => l.Name == "AutoSwitchStatus").Text);
                Assert.False(toggle.Checked);
                Assert.False(monitor.Running);
                Assert.Single(fake.Requests);
                fake.RequestGate.SetResult();
                await WaitUntilAsync(() => fake.Requests.Count == 2 && fake.Status.ActiveProfileName == "Profile-A" && manual.Enabled);
                Assert.DoesNotContain(controls.OfType<Button>(), b => b.Text is "Jeda" or "Lanjut");
                SaveScreenshot(form, "widget-manual-toggle-off.png");
                toggle.Checked = true;
                Assert.True(toggle.Checked);
                Assert.True(monitor.Running);
                clock.Advance(10000);
                await WaitUntilAsync(() => fake.Requests.Count == 3 && fake.Status.ActiveProfileName == "Profile-B");
                Assert.Equal("Profile-B", fake.Requests[2].ProfileName);
                toggle.Checked = false;
                Assert.False(configuration.Settings.AutoSwitch.Enabled);
                Assert.False(monitor.Running);
                clock.Advance(30000);
                await Task.Delay(350);
                Assert.Equal(3, fake.Requests.Count);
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
        ExpandNotch(form);
        Application.DoEvents();
        var controls = Descendants(form).ToList();
        var buttons = controls.OfType<NetworkButton>().ToList();
        Assert.Equal(13, buttons.Count);
        Assert.Equal(2, buttons.Single(b => b.IsActive).Assignment.Number);
        Assert.Contains("Verified SSID", Assert.Single(controls.OfType<ConnectionIndicator>()).Text);
        Assert.True(buttons[0].Parent is FlowLayoutPanel { AutoScroll: true, WrapContents: true });
        var cycle = controls.OfType<Button>().Single(b => b.Name == "SwitchNetworkButton");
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
    public void EmptyWidgetOffersProfileSetup() => OnSta(() =>
    {
        var fake = new FakeWiFiAdapter();
        var settings = fake.Settings();
        settings.Networks.ForEach(n => n.Enabled = false);
        var wifi = new WiFiService(fake);
        using var hotkeys = new HotkeyService();
        using var form = new FloatingWidgetForm(wifi, new MemoryConfiguration(settings), new(wifi), hotkeys, new(), new(settings));
        form.Show();
        ExpandNotch(form);
        Application.DoEvents();
        var primary = Descendants(form).OfType<Button>().Single(b => b.Name == "SwitchNetworkButton");
        Assert.True(primary.Enabled);
        Assert.Equal("Tambah profil", primary.Text);
        Assert.Empty(Descendants(form).OfType<NetworkButton>());
        var refresh = Descendants(form).OfType<Button>().Single(b => b.Text == "Perbarui");
        Assert.True(refresh.Visible);
        Assert.True(refresh.Width > 50 * form.DeviceDpi / 96f);
        SaveScreenshot(form, "figma-no-profiles.png");
        var openedSettings = false;
        form.BeginInvoke(() =>
        {
            var dialog = Application.OpenForms.OfType<SettingsForm>().Single();
            openedSettings = true;
            dialog.Close();
        });
        primary.PerformClick();
        Assert.True(openedSettings);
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

    private static void ExpandNotch(Form form)
    {
        form.Activate();
        Descendants(form).OfType<Button>().Single(b => b.Name == "NotchToggle").PerformClick();
    }

    private static void CollapseNotch(Form form)
    {
        var escape = Message.Create(form.Handle, 0x0100, (IntPtr)Keys.Escape, IntPtr.Zero);
        Assert.True(form.PreProcessMessage(ref escape));
    }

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
        using var exported = new Bitmap(form.Width, form.Height);
        using (var graphics = Graphics.FromImage(exported))
        {
            graphics.Clear(Color.Transparent);
            if (form.Region is not null) graphics.SetClip(form.Region, System.Drawing.Drawing2D.CombineMode.Replace);
            graphics.DrawImageUnscaled(bitmap, Point.Empty);
        }
        exported.Save(Path.Combine(directory, name));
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
            finally { Theme.LightMode = false; }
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
