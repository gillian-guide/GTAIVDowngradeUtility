using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml.Linq;
using GTAIVDowngradeUtilityWPF.Models;
using NLog;

namespace GTAIVDowngradeUtilityWPF.Services;

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    WriteIndented = true)]
[JsonSerializable(typeof(AppSettings))]
internal sealed partial class SettingsJsonContext : JsonSerializerContext
{
}

/// <summary>
/// Persists user settings as JSON under LocalAppData. Also imports the legacy App.config
/// appSettings once, so existing installations keep their saved directory and cached versions.
/// </summary>
public sealed class SettingsService
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

    public SettingsService(string settingsPath, string? legacyConfigPath = null)
    {
        SettingsPath = settingsPath;
        LegacyConfigPath = legacyConfigPath;
    }

    public string SettingsPath { get; }

    public string? LegacyConfigPath { get; }

    public static string DefaultSettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "GTAIVDowngradeUtilityWPF",
        "settings.json");

    public static string DefaultLegacyConfigPath => Path.Combine(
        AppContext.BaseDirectory, "GTAIVDowngradeUtilityWPF.dll.config");

    public AppSettings Load()
    {
        if (File.Exists(SettingsPath))
        {
            try
            {
                string json = File.ReadAllText(SettingsPath);
                AppSettings? settings = JsonSerializer.Deserialize(json, SettingsJsonContext.Default.AppSettings);
                if (settings is not null)
                    return settings;
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
            {
                Logger.Warn(ex, $" Could not read settings at {SettingsPath}; using defaults.");
            }
        }

        if (!string.IsNullOrWhiteSpace(LegacyConfigPath) && File.Exists(LegacyConfigPath))
        {
            AppSettings? imported = ImportLegacyConfig(LegacyConfigPath);
            if (imported is not null)
            {
                try
                {
                    Save(imported);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Logger.Warn(ex, " Could not save imported legacy settings.");
                }

                return imported;
            }
        }

        return new AppSettings();
    }

    public void Save(AppSettings settings)
    {
        string? directory = Path.GetDirectoryName(SettingsPath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        string json = JsonSerializer.Serialize(settings, SettingsJsonContext.Default.AppSettings);
        string temporaryPath = $"{SettingsPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(temporaryPath, json);
            File.Move(temporaryPath, SettingsPath, overwrite: true);
        }
        finally
        {
            try
            {
                if (File.Exists(temporaryPath))
                    File.Delete(temporaryPath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Logger.Debug(ex, $" Could not remove temporary settings file {temporaryPath}.");
            }
        }
    }

    /// <summary>
    /// Reads the legacy &lt;appSettings&gt; keys. Missing keys (including the old
    /// fusionfix-ver key that was never declared in App.config) are treated as empty.
    /// </summary>
    public static AppSettings? ImportLegacyConfig(string configPath)
    {
        try
        {
            XDocument document = XDocument.Load(configPath);
            Dictionary<string, string> values = (document.Root?.Element("appSettings")?.Elements("add") ?? [])
                .Where(element => element.Attribute("key") is not null)
                .GroupBy(element => element.Attribute("key")!.Value, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(
                    group => group.Key,
                    group => group.Last().Attribute("value")?.Value ?? string.Empty,
                    StringComparer.OrdinalIgnoreCase);

            return new AppSettings
            {
                Directory = values.GetValueOrDefault("directory", string.Empty),
                UltimateAsiLoaderVersion = values.GetValueOrDefault("ultimate-asi-loader", string.Empty),
                FusionFixVersion = values.GetValueOrDefault("fusionfix", string.Empty),
                FusionFixVariant = values.GetValueOrDefault("fusionfix-ver", string.Empty),
                DebugLogs = values.TryGetValue("debug-logs", out string? debug) &&
                            debug.Equals("true", StringComparison.OrdinalIgnoreCase)
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Xml.XmlException)
        {
            Logger.Warn(ex, $" Could not import legacy configuration at {configPath}.");
            return null;
        }
    }
}
