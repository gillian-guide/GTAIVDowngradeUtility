using System.Diagnostics;
using System.Text.RegularExpressions;
using GTAIVDowngradeUtilityWPF.Models;

namespace GTAIVDowngradeUtilityWPF.Services;

/// <summary>
/// Reads and normalizes GTAIV.exe file versions. FileVersionInfo returns localized strings such
/// as "1, 0, 8, 0" or "1.0.8.0", so comparisons are done on parsed numeric components.
/// </summary>
public static partial class GameVersionService
{
    private const string UnknownVersion = "0.0.0.0";

    [GeneratedRegex(@"\d+", RegexOptions.CultureInvariant)]
    private static partial Regex NumberRegex();

    public static string GetFileVersion(string filePath)
    {
        try
        {
            if (!File.Exists(filePath))
                return UnknownVersion;

            string? version = FileVersionInfo.GetVersionInfo(filePath).FileVersion;
            return string.IsNullOrWhiteSpace(version) ? UnknownVersion : version;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Debug.WriteLine("Error reading file version: " + ex.Message);
            return UnknownVersion;
        }
    }

    public static Version? ParseVersion(string? rawVersion)
    {
        if (string.IsNullOrWhiteSpace(rawVersion))
            return null;

        int[] numbers = NumberRegex()
            .Matches(rawVersion)
            .Select(match => int.TryParse(match.Value, out int value) ? value : -1)
            .Where(value => value >= 0)
            .Take(4)
            .ToArray();

        if (numbers.Length < 2)
            return null;

        int build = numbers.Length > 2 ? numbers[2] : 0;
        int revision = numbers.Length > 3 ? numbers[3] : 0;
        return new Version(numbers[0], numbers[1], build, revision);
    }

    public static GameInstallationInfo GetInstallationInfo(string directory)
    {
        string normalizedDirectory = directory.Trim();
        string exePath = Path.Combine(normalizedDirectory, "GTAIV.exe");
        string versionString = GetFileVersion(exePath);
        Version? parsed = ParseVersion(versionString);

        bool isRetail = parsed is { Major: 1, Minor: 0 };
        bool isSteamVersion = parsed is { Major: 1, Minor: 2 };
        bool isSupported = isRetail || isSteamVersion;
        bool isSteamDirectory = normalizedDirectory.Contains("steamapps", StringComparison.OrdinalIgnoreCase);

        return new GameInstallationInfo(
            normalizedDirectory,
            versionString,
            parsed,
            isRetail,
            isSteamVersion,
            isSupported,
            isSteamDirectory);
    }
}
