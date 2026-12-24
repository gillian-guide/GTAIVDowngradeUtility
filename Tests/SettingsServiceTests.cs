using GTAIVDowngradeUtilityWPF.Models;
using GTAIVDowngradeUtilityWPF.Services;

namespace GTAIVDowngradeUtilityWPF.Tests;

public sealed class SettingsServiceTests : IDisposable
{
    private readonly TempWorkspace _workspace = new();

    public void Dispose() => _workspace.Dispose();

    [Fact]
    public void SaveAndLoad_RoundTripsAllSettings()
    {
        string path = _workspace.Combine("nested", "settings.json");
        var service = new SettingsService(path);
        var settings = new AppSettings
        {
            Directory = @"D:\Games\GTAIV",
            UltimateAsiLoaderVersion = "v10.1.4",
            FusionFixVersion = "v5.1.2",
            FusionFixVariant = "official",
            OpenPreCeVersion = "v1.2.1",
            XlivelessAddonVersion = "v2.2",
            FusionFixGfwlPatchVersion = "v3.5.1-patch",
            DebugLogs = true
        };

        service.Save(settings);
        AppSettings loaded = new SettingsService(path).Load();

        Assert.Equal(settings.Directory, loaded.Directory);
        Assert.Equal(settings.UltimateAsiLoaderVersion, loaded.UltimateAsiLoaderVersion);
        Assert.Equal(settings.FusionFixVersion, loaded.FusionFixVersion);
        Assert.Equal(settings.FusionFixVariant, loaded.FusionFixVariant);
        Assert.Equal(settings.OpenPreCeVersion, loaded.OpenPreCeVersion);
        Assert.Equal(settings.XlivelessAddonVersion, loaded.XlivelessAddonVersion);
        Assert.Equal(settings.FusionFixGfwlPatchVersion, loaded.FusionFixGfwlPatchVersion);
        Assert.True(loaded.DebugLogs);
        Assert.False(File.Exists(path + ".tmp"));
        Assert.DoesNotContain(
            Directory.EnumerateFiles(Path.GetDirectoryName(path)!),
            file => file.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Load_ReturnsDefaultsWhenFileDoesNotExist()
    {
        AppSettings loaded = new SettingsService(_workspace.Combine("missing.json")).Load();

        Assert.Equal(string.Empty, loaded.Directory);
        Assert.Equal(string.Empty, loaded.OpenPreCeVersion);
        Assert.False(loaded.DebugLogs);
    }

    [Fact]
    public void DefaultSettingsPath_IsNextToTheExecutable()
    {
        string expected = Path.Combine(AppContext.BaseDirectory, "GTAIVDowngradeUtilityWPF.settings.json");
        Assert.Equal(expected, SettingsService.DefaultSettingsPath);
        Assert.Equal(
            Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory),
            Path.TrimEndingDirectorySeparator(Path.GetDirectoryName(SettingsService.DefaultSettingsPath)!));
    }

    [Fact]
    public void Load_ImportsLegacyAppConfigOnceAndSavesJson()
    {
        string legacyPath = _workspace.WriteFile(
            "GTAIVDowngradeUtilityWPF.dll.config",
            """
            <?xml version="1.0" encoding="utf-8" ?>
            <configuration>
              <appSettings>
                <add key="ultimate-asi-loader" value="v10.0.0" />
                <add key="fusionfix" value="v4.0.5" />
                <add key="fusionfix-ver" value="official" />
                <add key="directory" value="D:\SteamLibrary\steamapps\common\Grand Theft Auto IV\GTAIV" />
                <add key="debug-logs" value="true" />
              </appSettings>
            </configuration>
            """);
        string settingsPath = _workspace.Combine("settings.json");

        var service = new SettingsService(settingsPath, legacyPath);
        AppSettings imported = service.Load();

        Assert.Equal("v10.0.0", imported.UltimateAsiLoaderVersion);
        Assert.Equal("v4.0.5", imported.FusionFixVersion);
        Assert.Equal("official", imported.FusionFixVariant);
        Assert.Equal(@"D:\SteamLibrary\steamapps\common\Grand Theft Auto IV\GTAIV", imported.Directory);
        Assert.True(imported.DebugLogs);
        Assert.True(File.Exists(settingsPath));

        // New JSON wins after migration even if the legacy file changes.
        File.WriteAllText(legacyPath, "<configuration><appSettings><add key=\"directory\" value=\"changed\" /></appSettings></configuration>");
        AppSettings loadedAgain = new SettingsService(settingsPath, legacyPath).Load();
        Assert.Equal(@"D:\SteamLibrary\steamapps\common\Grand Theft Auto IV\GTAIV", loadedAgain.Directory);
    }

    [Fact]
    public void ImportLegacyConfig_HandlesMissingFusionFixVariantKey()
    {
        string legacyPath = _workspace.WriteFile(
            "old.config",
            """
            <configuration>
              <appSettings>
                <add key="ultimate-asi-loader" value="" />
                <add key="fusionfix" value="" />
                <add key="directory" value="" />
                <add key="debug-logs" value="false" />
              </appSettings>
            </configuration>
            """);

        AppSettings? imported = SettingsService.ImportLegacyConfig(legacyPath);

        Assert.NotNull(imported);
        Assert.Equal(string.Empty, imported.FusionFixVariant);
        Assert.False(imported.DebugLogs);
    }

    [Fact]
    public void Load_FallsBackToDefaultsOnCorruptJson()
    {
        string path = _workspace.WriteFile("settings.json", "{ this is not valid json");

        AppSettings loaded = new SettingsService(path).Load();

        Assert.Equal(string.Empty, loaded.Directory);
    }

    [Fact]
    public void ImportLegacyConfig_ReturnsNullForMalformedXml()
    {
        string path = _workspace.WriteFile("broken.config", "<configuration>");

        Assert.Null(SettingsService.ImportLegacyConfig(path));
    }
}
