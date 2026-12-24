using System.Diagnostics;

namespace GTAIVDowngradeUtilityWPF.Services;

/// <summary>
/// Small shell helpers. Kept separate from the view models so services can open links or restart
/// without taking a dependency on the UI layer.
/// </summary>
public static class ShellService
{
    public static void OpenUrl(string url)
    {
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }

    public static bool RestartElevated(string? workingDirectory = null)
    {
        string? executable = Environment.ProcessPath;
        if (string.IsNullOrEmpty(executable))
            return false;

        var startInfo = new ProcessStartInfo
        {
            FileName = executable,
            UseShellExecute = true,
            Verb = "runas",
            WorkingDirectory = workingDirectory ?? AppContext.BaseDirectory
        };
        Process.Start(startInfo);
        return true;
    }
}
