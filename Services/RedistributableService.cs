using System.Diagnostics;
using NLog;
using RedistributableChecker;

namespace GTAIVDowngradeUtilityWPF.Services;

public interface IRedistributableService
{
    bool IsVc2005Installed();

    bool IsGfwlInstalled();

    Task InstallVcAsync(string installerPath, CancellationToken cancellationToken = default);

    Task InstallGfwlAsync(string installerPath, CancellationToken cancellationToken = default);
}

public sealed class RedistributableService : IRedistributableService
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

    public bool IsVc2005Installed() =>
        RedistributablePackage.IsInstalled(RedistributablePackageVersion.VC2005x86);

    public bool IsGfwlInstalled() => GameInstallationService.IsGfwlInstalled();

    public Task InstallVcAsync(string installerPath, CancellationToken cancellationToken = default) =>
        RunInstallerAsync(installerPath, "/Q", cancellationToken);

    public Task InstallGfwlAsync(string installerPath, CancellationToken cancellationToken = default) =>
        RunInstallerAsync(installerPath, string.Empty, cancellationToken);

    private static async Task RunInstallerAsync(string installerPath, string arguments, CancellationToken cancellationToken)
    {
        if (!File.Exists(installerPath))
            throw new FileNotFoundException("A required redistributable installer is missing.", installerPath);

        Logger.Info($" Running {Path.GetFileName(installerPath)} {arguments}".TrimEnd());
        var startInfo = new ProcessStartInfo
        {
            FileName = installerPath,
            Arguments = arguments,
            UseShellExecute = true
        };

        using Process process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"Could not start '{installerPath}'.");

        await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);

        // 3010 means a reboot is required; 1638 means a newer version is already installed.
        if (process.ExitCode is not (0 or 3010 or 1638))
            Logger.Warn($" {Path.GetFileName(installerPath)} exited with code {process.ExitCode}.");
        else
            Logger.Debug($" {Path.GetFileName(installerPath)} exited with code {process.ExitCode}.");
    }
}
