namespace GTAIVDowngradeUtilityWPF.Services;

/// <summary>
/// Detects radio restoration installed for FusionFix. Windows file systems are case-insensitive
/// while Linux/Proton file systems are not, so every path component is matched ignoring case.
/// </summary>
public static class RadioRestorationDetector
{
    public const string RestorationFileName = "RADIO_RESTORATION.rpf";

    public static bool HasFusionFixRadioRestoration(string gameDirectory)
    {
        if (string.IsNullOrWhiteSpace(gameDirectory) || !Directory.Exists(gameDirectory))
            return false;

        try
        {
            if (FindFileIgnoringCase(gameDirectory, ["update", "pc", "audio", "sfx"], RestorationFileName) is not null)
                return true;

            if (FindFileIgnoringCase(gameDirectory, ["pc", "audio", "sfx"], RestorationFileName) is not null)
                return true;

            // Fall back to a recursive search of the update folder in case an installer nests it differently.
            string? updateDirectory = FindDirectoryIgnoringCase(gameDirectory, "update");
            if (updateDirectory is null)
                return false;

            return Directory
                .EnumerateFiles(updateDirectory, "*", SearchOption.AllDirectories)
                .Any(path => string.Equals(Path.GetFileName(path), RestorationFileName, StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or DirectoryNotFoundException)
        {
            return false;
        }
    }

    public static string? FindFileIgnoringCase(string root, IReadOnlyList<string> directorySegments, string fileName)
    {
        string? current = root;
        foreach (string segment in directorySegments)
        {
            if (current is null)
                return null;

            current = FindDirectoryIgnoringCase(current, segment);
        }

        if (current is null || !Directory.Exists(current))
            return null;

        return Directory
            .EnumerateFiles(current, "*", SearchOption.TopDirectoryOnly)
            .FirstOrDefault(path => string.Equals(Path.GetFileName(path), fileName, StringComparison.OrdinalIgnoreCase));
    }

    private static string? FindDirectoryIgnoringCase(string parent, string name)
    {
        if (!Directory.Exists(parent))
            return null;

        string direct = Path.Combine(parent, name);
        if (Directory.Exists(direct))
            return direct;

        return Directory
            .EnumerateDirectories(parent, "*", SearchOption.TopDirectoryOnly)
            .FirstOrDefault(path => string.Equals(Path.GetFileName(path), name, StringComparison.OrdinalIgnoreCase));
    }
}
