using System.Text.Json;
using WiFiSwitcher.Models;
using WiFiSwitcher.Services;
using Xunit;

namespace WiFiSwitcher.Tests;

public sealed class ConfigurationTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "WiFiSwitcher.Tests", Guid.NewGuid().ToString("N"));
    private string SettingsPath => Path.Combine(directory, "settings.json");

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(null)]
    public void EnabledProfilesNeedPositiveInteger(int? number)
    {
        var settings = new FakeWiFiAdapter().Settings();
        settings.Networks[0].Number = number;
        Assert.Throws<ArgumentException>(() => SettingsValidator.Validate(settings));
    }

    [Fact]
    public void DuplicateEnabledNumbersRejectSaveBeforeReplacingFile()
    {
        var configuration = new ConfigurationService(SettingsPath);
        var settings = new FakeWiFiAdapter().Settings();
        configuration.Save(settings);
        var original = File.ReadAllText(SettingsPath);
        settings.Networks[1].Number = 1;
        Assert.Throws<ArgumentException>(() => configuration.Save(settings));
        Assert.Equal(original, File.ReadAllText(SettingsPath));
        settings.Networks[1].Enabled = false;
        configuration.Save(settings);
    }

    [Theory]
    [InlineData(0.1)]
    [InlineData(1.5)]
    [InlineData(double.NaN)]
    public void OpacityMustBeReadableAndFinite(double opacity)
    {
        Assert.Throws<ArgumentException>(() => SettingsValidator.Validate(new() { WidgetOpacity = opacity }));
    }

    [Fact]
    public void SaveLoadPreservesAllAssignmentsAndPreferences()
    {
        var configuration = new ConfigurationService(SettingsPath);
        var settings = new FakeWiFiAdapter().Settings();
        settings.Networks[0].DisplayName = "Internet pribadi — 東京";
        settings.Networks[1].Enabled = false;
        settings.Networks[2].Number = 9;
        settings.AlwaysOnTop = false;
        settings.LightMode = true;
        settings.RunOnStartup = true;
        settings.EnableGlobalHotkeys = true;
        settings.WidgetOpacity = 0.78;
        settings.RefreshIntervalSeconds = 7;
        settings.WidgetPosition = new(-500, 400);
        configuration.Save(settings);
        configuration.Save(settings); // Exercise atomic replacement of an existing file.
        var loaded = configuration.Load();
        Assert.Null(loaded.Warning);
        Assert.Equal(JsonSerializer.Serialize(settings), JsonSerializer.Serialize(loaded.Settings));
        Assert.Empty(Directory.GetFiles(directory, "*.tmp"));
        Assert.DoesNotContain("password", File.ReadAllText(SettingsPath), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void FirstRunCreatesDefaultSettings()
    {
        var result = new ConfigurationService(SettingsPath).Load();
        Assert.True(File.Exists(SettingsPath));
        Assert.Empty(result.Settings.Networks);
        Assert.True(result.Settings.AlwaysOnTop);
        Assert.False(result.Settings.RunOnStartup);
        Assert.False(result.Settings.LightMode);
    }

    [Fact]
    public void OlderConfigurationWithoutThemeKeepsDarkModeAndPreferences()
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(SettingsPath, "{\"schemaVersion\":1,\"alwaysOnTop\":false,\"widgetOpacity\":0.8}");
        var result = new ConfigurationService(SettingsPath).Load();
        Assert.Null(result.Warning);
        Assert.False(result.Settings.LightMode);
        Assert.False(result.Settings.AlwaysOnTop);
        Assert.Equal(0.8, result.Settings.WidgetOpacity);
    }

    [Theory]
    [InlineData("{not json")]
    [InlineData("null")]
    [InlineData("{\"schemaVersion\":99}")]
    [InlineData("{\"networks\":null}")]
    [InlineData("{\"networks\":[null]}")]
    [InlineData("{\"autoSwitch\":null}")]
    [InlineData("{\"autoSwitch\":{\"rules\":null}}")]
    [InlineData("{\"autoSwitch\":{\"rules\":[null]}}")]
    public void InvalidConfigurationIsPreservedAndDefaultsRecovered(string invalid)
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(SettingsPath, invalid);
        var result = new ConfigurationService(SettingsPath).Load();
        Assert.NotNull(result.Warning);
        Assert.Empty(result.Settings.Networks);
        var recovery = Assert.Single(Directory.GetFiles(directory, "*.invalid-*.json"));
        Assert.Equal(invalid, File.ReadAllText(recovery));
        Assert.Equal(invalid, File.ReadAllText(SettingsPath));
    }

    [Fact]
    public void RefreshRetainsAssignmentsAndRemovedProfiles()
    {
        var fake = new FakeWiFiAdapter();
        var settings = fake.Settings();
        settings.Networks[1].Enabled = false;
        settings.Networks[1].DisplayName = "Disabled label";
        fake.Profiles.RemoveAt(2);
        fake.Profiles.Add(new(FakeWiFiAdapter.AdapterId, "New profile"));
        ProfileAssignments.Merge(settings, fake.Profiles, fake.Interfaces);
        Assert.Equal(4, settings.Networks.Count);
        Assert.Equal("Disabled label", settings.Networks[1].DisplayName);
        Assert.Equal(2, settings.Networks[1].Number);
        Assert.Contains(settings.Networks, n => n.ProfileName == "Profile-C");
        Assert.False(settings.Networks.Single(n => n.ProfileName == "New profile").Enabled);
        Assert.Single(ProfileAssignments.Eligible(settings, fake.Profiles, FakeWiFiAdapter.AdapterId));
    }

    [Fact]
    public void AdapterlessAssignmentsResolveOnlyWithOneAdapter()
    {
        var fake = new FakeWiFiAdapter();
        var settings = fake.Settings();
        settings.Networks.ForEach(n => n.InterfaceId = null);
        fake.Interfaces.Add(new(Guid.NewGuid(), "Other"));
        ProfileAssignments.Merge(settings, fake.Profiles, fake.Interfaces);
        Assert.Null(settings.Networks[0].InterfaceId);
        fake.Interfaces.RemoveAt(1);
        var legacyOnly = new AppSettings { Networks = [new() { ProfileName = "Legacy", Enabled = true, Number = 7 }] };
        ProfileAssignments.Merge(legacyOnly, fake.Profiles, fake.Interfaces);
        Assert.Equal(FakeWiFiAdapter.AdapterId, legacyOnly.Networks[0].InterfaceId);
    }

    [Fact]
    public void NextAvailableNumberUsesFirstGap()
    {
        var settings = new FakeWiFiAdapter().Settings();
        settings.Networks[1].Enabled = false;
        Assert.Equal(2, ProfileAssignments.NextNumber(settings.Networks));
    }

    [Fact]
    public void LegacySettingsLoadWithAutomationOffAndPreservePreviousValues()
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(SettingsPath, """
            {"schemaVersion":1,"alwaysOnTop":false,"widgetOpacity":0.75,"refreshIntervalSeconds":8,
             "widgetPosition":{"x":45,"y":65},"networks":[{"profileName":"Legacy","displayName":"Internet","number":7,"enabled":true}]}
            """);
        var result = new ConfigurationService(SettingsPath).Load();
        Assert.Null(result.Warning);
        Assert.False(result.Settings.AutoSwitch.Enabled);
        Assert.Empty(result.Settings.AutoSwitch.Rules);
        Assert.False(result.Settings.AlwaysOnTop);
        Assert.Equal(0.75, result.Settings.WidgetOpacity);
        Assert.Equal(8, result.Settings.RefreshIntervalSeconds);
        Assert.Equal(new WidgetPosition(45, 65), result.Settings.WidgetPosition);
        Assert.Equal(7, Assert.Single(result.Settings.Networks).Number);
    }

    [Fact]
    public void AutoRulesRoundTripAndSettingsDraftHasIndependentCopies()
    {
        var settings = new FakeWiFiAdapter().Settings();
        settings.AutoSwitch.Enabled = true;
        settings.AutoSwitch.ConnectionImpactAcknowledged = true;
        settings.AutoSwitch.FocusDwellMilliseconds = 2500;
        settings.AutoSwitch.MinSwitchIntervalSeconds = 25;
        settings.AutoSwitch.Rules.Add(AutoSwitchTests.Rule(AutoSwitchTests.Sql, "Profile-B"));
        var configuration = new ConfigurationService(SettingsPath);
        configuration.Save(settings);
        var loaded = configuration.Load();
        Assert.Null(loaded.Warning);
        Assert.Equal(JsonSerializer.Serialize(settings), JsonSerializer.Serialize(loaded.Settings));
        var copy = loaded.Settings.Copy();
        copy.AutoSwitch.Rules[0].TargetProfileName = "Profile-C";
        copy.AutoSwitch.Enabled = false;
        Assert.True(loaded.Settings.AutoSwitch.Enabled);
        Assert.Equal("Profile-B", loaded.Settings.AutoSwitch.Rules[0].TargetProfileName);
        Assert.Contains("ExecutablePath", File.ReadAllText(SettingsPath));
    }

    [Fact]
    public void LegacyApplicationTargetResolvesOnlyWhenThePhysicalAdapterIsUnambiguous()
    {
        var adapter = new FakeWiFiAdapter();
        var settings = adapter.Settings();
        var rule = AutoSwitchTests.Rule(AutoSwitchTests.Sql, "Profile-B") with { TargetInterfaceId = null };
        settings.AutoSwitch.Rules.Add(rule);
        adapter.Interfaces.Add(new(Guid.NewGuid(), "Second adapter"));
        ProfileAssignments.Merge(settings, adapter.Profiles, adapter.Interfaces);
        Assert.Null(rule.TargetInterfaceId);
        adapter.Interfaces.RemoveAt(1);
        ProfileAssignments.Merge(settings, adapter.Profiles, adapter.Interfaces);
        Assert.Equal(FakeWiFiAdapter.AdapterId, rule.TargetInterfaceId);
    }

    [Theory]
    [InlineData("duplicate")]
    [InlineData("overlap")]
    [InlineData("relative-path")]
    [InlineData("invalid-process")]
    [InlineData("unknown-type")]
    [InlineData("invalid-dwell")]
    [InlineData("invalid-cooldown")]
    public void InvalidOrAmbiguousApplicationRulesAreRejected(string scenario)
    {
        var settings = new FakeWiFiAdapter().Settings();
        var rule = AutoSwitchTests.Rule(AutoSwitchTests.Sql, "Profile-B");
        settings.AutoSwitch.Rules.Add(rule);
        switch (scenario)
        {
            case "duplicate": settings.AutoSwitch.Rules.Add(rule with { ExecutablePath = rule.ExecutablePath!.ToUpperInvariant() }); break;
            case "overlap": settings.AutoSwitch.Rules.Add(rule with { MatchType = ApplicationMatchType.ProcessName }); break;
            case "relative-path": rule.ExecutablePath = "relative.exe"; break;
            case "invalid-process": rule.MatchType = ApplicationMatchType.ProcessName; rule.ProcessName = @"..\ssms.exe"; break;
            case "unknown-type": rule.MatchType = (ApplicationMatchType)99; break;
            case "invalid-dwell": settings.AutoSwitch.FocusDwellMilliseconds = 0; break;
            case "invalid-cooldown": settings.AutoSwitch.MinSwitchIntervalSeconds = 0; break;
        }
        Assert.Throws<ArgumentException>(() => SettingsValidator.Validate(settings));
    }

    public void Dispose()
    {
        if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
    }
}
