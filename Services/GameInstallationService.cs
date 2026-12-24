using Microsoft.Win32;

namespace GTAIVDowngradeUtilityWPF.Services;

public static class GameInstallationService
{
    public static bool IsRunningAsAdministrator()
    {
        using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
        var principal = new System.Security.Principal.WindowsPrincipal(identity);
        return principal.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
    }

    public static bool PathRequiresElevation(string directory)
    {
        if (string.IsNullOrWhiteSpace(directory))
            return false;

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(directory);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            fullPath = directory;
        }

        if (fullPath.Contains("Program Files", StringComparison.OrdinalIgnoreCase))
            return true;

        foreach (string? specialFolder in new[]
                 {
                     Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                     Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
                 })
        {
            if (string.IsNullOrWhiteSpace(specialFolder))
                continue;

            string prefix = Path.TrimEndingDirectorySeparator(specialFolder) + Path.DirectorySeparatorChar;
            if (fullPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    public static bool HasBackup(string directory) =>
        Directory.Exists(Path.Combine(directory, "backup"));

    public static bool IsSteamDirectory(string directory) =>
        directory.Contains("steamapps", StringComparison.OrdinalIgnoreCase);

    public static bool IsGfwlInstalled()
    {
        const string keyPath = @"SOFTWARE\Classes\Installer\Products\";
        const string gfwlKeyName = "Microsoft Games for Windows - LIVE Redistributable";

        try
        {
            using RegistryKey? dependencies = Registry.LocalMachine.OpenSubKey(keyPath);
            if (dependencies is null)
                return false;

            foreach (string subkeyName in dependencies.GetSubKeyNames())
            {
                using RegistryKey? subkey = dependencies.OpenSubKey(subkeyName);
                if (subkey?.GetValue("ProductName") is string displayName &&
                    displayName.Contains(gfwlKeyName, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            NLog.LogManager.GetCurrentClassLogger().Debug(ex, " Could not read the GFWL registry key.");
        }

        return false;
    }
}
