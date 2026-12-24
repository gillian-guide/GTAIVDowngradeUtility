using GTAIVDowngradeUtilityWPF.Models;
using GTAIVDowngradeUtilityWPF.Services.Radio;
using NLog;

namespace GTAIVDowngradeUtilityWPF.Services;

/// <summary>
/// Orchestrates a complete downgrade. Network packages are resolved and downloaded before any
/// game file is touched, so an unavailable release or rate limit cannot leave a half-downgraded
/// installation after plugins were already deleted.
/// </summary>
internal sealed class DowngradeService
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

    private static readonly string[] RemovedExecutableFiles =
    [
        "launc.dll",
        "orig_socialclub.dll",
        "socialclub.dll",
        "1911.dll"
    ];

    private readonly IDowngradeDialogs _dialogs;
    private readonly PackageService _packages;
    private readonly IRedistributableService _redist;
    private readonly NativeRadioInstaller _radio;
    private readonly IProgress<DowngradeProgress>? _progress;
    private readonly string _filesRoot;

    public DowngradeService(
        IDowngradeDialogs dialogs,
        PackageService packages,
        IRedistributableService redist,
        NativeRadioInstaller radio,
        IProgress<DowngradeProgress>? progress = null)
    {
        _dialogs = dialogs;
        _packages = packages;
        _redist = redist;
        _radio = radio;
        _progress = progress;
        _filesRoot = packages.FilesRoot;
    }

    public async Task<DowngradeOutcome> RunAsync(
        DowngradeOptions options,
        string gameDirectory,
        CancellationToken cancellationToken = default)
    {
        string fullGameDirectory = Path.GetFullPath(gameDirectory);
        if (!File.Exists(Path.Combine(fullGameDirectory, "GTAIV.exe")))
            throw new InvalidOperationException($"GTAIV.exe was not found in '{fullGameDirectory}'.");

        LogOptions(options, fullGameDirectory);
        Report("Starting downgrade...");

        await HandleBackupAsync(fullGameDirectory, cancellationToken).ConfigureAwait(false);

        RadioPreparation radio = await PrepareRadioAsync(options, fullGameDirectory, cancellationToken)
            .ConfigureAwait(false);
        if (radio.Cancelled)
        {
            Logger.Info(" Downgrade cancelled during radio checks.");
            return DowngradeOutcome.Cancelled;
        }

        Report("Checking redistributables...");
        bool vcInstalled = _redist.IsVc2005Installed();
        bool gfwlInstalled = _redist.IsGfwlInstalled();
        bool needsRedistDownload = !vcInstalled || (options.IsGfwl && !gfwlInstalled);

        // Everything network-related happens before destructive changes.
        await _packages.EnsureBaseAssetsAsync(cancellationToken).ConfigureAwait(false);

        if (needsRedistDownload)
            await _packages.EnsureRedistAsync(cancellationToken).ConfigureAwait(false);

        if (options.InstallUltimateAsiLoader)
            await _packages.EnsureUltimateAsiLoaderAsync(cancellationToken).ConfigureAwait(false);

        if (options.InstallOfficialFusionFix)
        {
            await _packages.EnsureFusionFixAsync(FusionFixVariant.Official, cancellationToken)
                .ConfigureAwait(false);
        }
        else if (options.InstallFusionFixMinVariant)
        {
            await _packages.EnsureFusionFixAsync(FusionFixVariant.GfwlMin, cancellationToken)
                .ConfigureAwait(false);
        }

        if (options.InstallGfwlPatch)
            await _packages.EnsureFusionFixGfwlPatchAsync(cancellationToken).ConfigureAwait(false);

        if (!options.IsMultiplayer)
        {
            if (options.InstallOpenPreCe)
                await _packages.EnsureOpenPreCeAsync(cancellationToken).ConfigureAwait(false);
            if (options.InstallXLiveless && !options.InstallOpenPreCe)
                await _packages.EnsureXlivelessAddonAsync(cancellationToken).ConfigureAwait(false);
        }

        if (options.FullDowngrade)
            await _packages.EnsureFullFilesAsync(options.Version, cancellationToken).ConfigureAwait(false);

        if (options.InstallShaderFixes)
            await _packages.EnsureShaderFixesAsync(cancellationToken).ConfigureAwait(false);

        if (options.InstallZMenu)
            await _packages.EnsureZMenuAsync(cancellationToken).ConfigureAwait(false);

        ValidateRequiredLocalAssets(options, radio, !vcInstalled, gfwlInstalled);

        if (!vcInstalled)
        {
            Report("Installing Visual C++ 2005 redistributable...");
            Logger.Info(" Installing Visual C++ redistributable...");
            await _redist.InstallVcAsync(
                Path.Combine(_filesRoot, "Redist", "vcredist_x86.exe"), cancellationToken).ConfigureAwait(false);
            Logger.Debug(" VC++ install process finished.");
        }

        if (!gfwlInstalled && options.IsGfwl)
        {
            Report("Installing Games for Windows LIVE redistributable...");
            Logger.Info(" Installing GFWL redistributables...");
            await _redist.InstallGfwlAsync(
                Path.Combine(_filesRoot, "Redist", "gfwlivesetup.exe"), cancellationToken).ConfigureAwait(false);
            Logger.Debug(" GFWL install process finished.");
        }

        if (radio.Action == RadioDowngradeAction.NativeInstaller)
        {
            Report("Downgrading radio...");
            Logger.Info(" Applying the legacy radio downgrader...");
            NativeRadioResult result = await _radio
                .InstallAsync(fullGameDirectory, radio.SourceDirectory!, cancellationToken)
                .ConfigureAwait(false);
            Logger.Info($" Radio downgrade complete: {result.JptchOperations} patches, {result.Warnings} warnings.");
        }
        else if (options.DowngradeRadio &&
                 RadioRestorationDetector.HasFusionFixRadioRestoration(fullGameDirectory))
        {
            Logger.Info(" Radio restoration is already present.");
        }

        Report("Removing incompatible plugins...");
        Logger.Info(" Removing existing plugins to avoid incompatibility (can be found in the backup again).");
        await Task.Run(() => RemoveIncompatibleFiles(fullGameDirectory), cancellationToken).ConfigureAwait(false);

        if (options.InstallUltimateAsiLoader)
        {
            Report("Installing Ultimate ASI Loader...");
            Logger.Info(" Installing Ultimate ASI Loader...");
            await Task.Run(() => InstallUltimateAsiLoader(options, fullGameDirectory), cancellationToken)
                .ConfigureAwait(false);
        }

        string versionFolder = options.Version == GameVersion.Patch1080 ? "1080" : "1070";
        Report($"Installing GTAIV.exe ({DowngradeOptions.VersionLabel(options.Version)})...");
        Logger.Info($" Copying {DowngradeOptions.VersionLabel(options.Version)} GTAIV.exe...");
        FileSystemService.CopyFileAtomic(
            Path.Combine(_filesRoot, versionFolder, "GTAIV.exe"),
            Path.Combine(fullGameDirectory, "GTAIV.exe"));

        Report("Copying shared game files...");
        Logger.Info(" Copying shared files...");
        await Task.Run(() => CopySharedFiles(fullGameDirectory), cancellationToken).ConfigureAwait(false);

        if (options.IsGfwl)
        {
            Report("Copying GFWL files...");
            Logger.Info(" Copying shared GFWL files...");
            await Task.Run(() =>
            {
                FileSystemService.CopyFolderRoutingAsiToPlugins(
                    Path.Combine(_filesRoot, "GFWL", "Shared"), fullGameDirectory);
                Logger.Info($" Copying {DowngradeOptions.VersionLabel(options.Version)} GFWL files...");
                FileSystemService.CopyFolderRoutingAsiToPlugins(
                    Path.Combine(_filesRoot, "GFWL", versionFolder), fullGameDirectory);
            }, cancellationToken).ConfigureAwait(false);
        }

        if (options.FullDowngrade)
        {
            string fullFilesDirectory = Path.Combine(
                _filesRoot,
                options.Version == GameVersion.Patch1080 ? "1080FullFiles" : "1070FullFiles");
            Report("Copying full downgrade files...");
            Logger.Info($" Copying full files from {Path.GetFileName(fullFilesDirectory)}...");
            await Task.Run(() => FileSystemService.CopyFolder(fullFilesDirectory, fullGameDirectory), cancellationToken)
                .ConfigureAwait(false);
        }

        if (options.InstallZolikaPatch)
        {
            Report("Installing ZolikaPatch...");
            Logger.Info(" Installing ZolikaPatch...");
            string pluginsDirectory = Path.Combine(fullGameDirectory, "plugins");
            Directory.CreateDirectory(pluginsDirectory);
            FileSystemService.CopyFileAtomic(
                Path.Combine(_filesRoot, "ZolikaPatch", "ZolikaPatch.asi"),
                Path.Combine(pluginsDirectory, "ZolikaPatch.asi"));
            string iniPath = Path.Combine(pluginsDirectory, "ZolikaPatch.ini");
            FileSystemService.CopyFileAtomic(
                Path.Combine(_filesRoot, "ZolikaPatch", "ZolikaPatch.ini"), iniPath);
            bool changed = ZolikaPatchConfigurator.Apply(iniPath, options);
            Logger.Info(changed
                ? " ZolikaPatch.ini adjusted for the selected options."
                : " ZolikaPatch.ini already matched the selected options.");
        }

        if (!options.IsMultiplayer)
        {
            bool installOpenPreCe = options.InstallOpenPreCe;
            bool installXLiveless = options.InstallXLiveless;
            if (installOpenPreCe || installXLiveless)
            {
                string sourceDirectory = installOpenPreCe
                    ? Path.Combine(_filesRoot, "OpenPreCEPatch")
                    : Path.Combine(_filesRoot, "XLivelessAddonFork");
                string pluginsDirectory = Path.Combine(fullGameDirectory, "plugins");
                Directory.CreateDirectory(pluginsDirectory);

                if (installOpenPreCe)
                {
                    Report("Installing OpenPreCEPatch...");
                    Logger.Info(" Installing OpenPreCEPatch...");
                    FileSystemService.CopyFileAtomic(
                        Path.Combine(sourceDirectory, "IV.EFLC.OpenPreCEPatch.asi"),
                        Path.Combine(pluginsDirectory, "IV.EFLC.OpenPreCEPatch.asi"));
                    FileSystemService.CopyFileAtomic(
                        Path.Combine(sourceDirectory, "IV.EFLC.OpenPreCEPatch.ini"),
                        Path.Combine(pluginsDirectory, "IV.EFLC.OpenPreCEPatch.ini"));
                }

                if (installXLiveless)
                {
                    Report("Installing XLivelessAddon...");
                    Logger.Info(" Installing XLivelessAddon...");
                    FileSystemService.CopyFileAtomic(
                        Path.Combine(sourceDirectory, "XLivelessAddon.asi"),
                        Path.Combine(pluginsDirectory, "XLivelessAddon.asi"));
                    FileSystemService.CopyFileAtomic(
                        Path.Combine(sourceDirectory, "XLivelessAddon.ini"),
                        Path.Combine(pluginsDirectory, "XLivelessAddon.ini"));
                }
            }
        }

        if (options.InstallOfficialFusionFix || options.InstallFusionFixMinVariant)
        {
            Report("Installing FusionFix...");
            Logger.Info(" Copying FusionFix files...");
            await Task.Run(() => FileSystemService.CopyFolder(
                Path.Combine(_filesRoot, "FusionFix"), fullGameDirectory), cancellationToken).ConfigureAwait(false);
        }

        if (options.InstallGfwlPatch)
        {
            Report("Applying GFWL Patch...");
            Logger.Info(" Extracting the GFWL Patch on top of FusionFix...");
            await Task.Run(() => FileSystemService.CopyFolder(
                Path.Combine(_filesRoot, "FusionFixGfwlPatch"), fullGameDirectory), cancellationToken).ConfigureAwait(false);
        }

        if (options.InstallShaderFixes)
        {
            Report("Installing Shader Fixes...");
            Logger.Info(" Copying Shader Fixes...");
            await Task.Run(() => FileSystemService.CopyFolder(
                Path.Combine(_filesRoot, "ShaderFixes"), Path.Combine(fullGameDirectory, "Mods")),
                cancellationToken).ConfigureAwait(false);
        }

        if (options.InstallZMenu)
        {
            Report("Installing ZMenu...");
            Logger.Info(" Copying ZMenu...");
            // ZMenu bundles an old ASI loader; never let it overwrite the loader installed above.
            // Its ASI plugins are routed into plugins\; assets and data keep their archive layout.
            await Task.Run(() => FileSystemService.CopyFolderRoutingAsiToPlugins(
                Path.Combine(_filesRoot, "ZMenu"),
                fullGameDirectory,
                excludedTopLevelFiles: ["dinput8.dll", "xlive.dll"]),
                cancellationToken).ConfigureAwait(false);
        }

        Report("Finishing...");
        Logger.Info(" Successfully downgraded!");
        return DowngradeOutcome.Completed;
    }

    private static void LogOptions(DowngradeOptions options, string gameDirectory)
    {
        Logger.Info($" Starting the downgrade for '{gameDirectory}'...");
        Logger.Info($" Options: mode={options.Mode}, version={DowngradeOptions.VersionLabel(options.Version)}, " +
                    $"full={options.FullDowngrade}, radio={options.DowngradeRadio}, gfwl={options.IsGfwl}, " +
                    $"gtac={options.IsGtac}, openPreCe={options.InstallOpenPreCe}, " +
                    $"zolika={options.InstallZolikaPatch}, fusionfix={options.InstallFusionFix}, " +
                    $"fusionfixMin={options.InstallFusionFixMinVariant}, gfwlPatch={options.InstallGfwlPatch}, " +
                    $"zmenu={options.InstallZMenu}, " +
                    $"xliveless={options.InstallXLiveless}, " +
                    $"ual={options.InstallUltimateAsiLoader}, shaderFixes={options.InstallShaderFixes}.");
    }

    private void ValidateRequiredLocalAssets(
        DowngradeOptions options,
        RadioPreparation radio,
        bool vcMissing,
        bool gfwlInstalled)
    {
        var missing = new List<string>();

        void RequireFile(string relativePath)
        {
            if (!File.Exists(Path.Combine(_filesRoot, relativePath)))
                missing.Add(relativePath);
        }

        RequireFile(Path.Combine("1080", "GTAIV.exe"));
        RequireFile(Path.Combine("1070", "GTAIV.exe"));
        RequireFile(Path.Combine("Shared", "PlayGTAIV.exe"));

        if (options.InstallZolikaPatch)
        {
            RequireFile(Path.Combine("ZolikaPatch", "ZolikaPatch.asi"));
            RequireFile(Path.Combine("ZolikaPatch", "ZolikaPatch.ini"));
        }

        if (options.InstallOpenPreCe)
        {
            RequireFile(Path.Combine("OpenPreCEPatch", "IV.EFLC.OpenPreCEPatch.asi"));
            RequireFile(Path.Combine("OpenPreCEPatch", "IV.EFLC.OpenPreCEPatch.ini"));
            if (options.InstallXLiveless)
            {
                RequireFile(Path.Combine("OpenPreCEPatch", "XLivelessAddon.asi"));
                RequireFile(Path.Combine("OpenPreCEPatch", "XLivelessAddon.ini"));
            }
        }
        else if (options.InstallXLiveless && !options.IsMultiplayer)
        {
            RequireFile(Path.Combine("XLivelessAddonFork", "XLivelessAddon.asi"));
            RequireFile(Path.Combine("XLivelessAddonFork", "XLivelessAddon.ini"));
        }

        if (options.InstallUltimateAsiLoader)
            RequireFile(Path.Combine("UltimateAsiLoader", "dinput8.dll"));

        if (options.InstallOfficialFusionFix || options.InstallFusionFixMinVariant)
        {
            if (FileSystemService.FindFile(Path.Combine(_filesRoot, "FusionFix"), "GTAIV.EFLC.FusionFix.asi") is null)
                missing.Add(Path.Combine("FusionFix", "GTAIV.EFLC.FusionFix.asi"));
        }

        if (options.InstallGfwlPatch)
        {
            RequireFile(Path.Combine("FusionFixGfwlPatch", "update", "GTAIV.EFLC.FusionFix", "IV", "!GTAIV.GFWLPatch.img"));
            RequireFile(Path.Combine("FusionFixGfwlPatch", "update", "GTAIV.EFLC.FusionFix", "TBoGT", "!TBOGT.GFWLPatch.img"));
            RequireFile(Path.Combine("FusionFixGfwlPatch", "update", "GTAIV.EFLC.FusionFix", "TLAD", "!TLAD.GFWLPatch.img"));
        }

        if (options.InstallShaderFixes && !FileSystemService.HasAnyFile(Path.Combine(_filesRoot, "ShaderFixes")))
            missing.Add("ShaderFixes");

        if (options.InstallZMenu && !FileSystemService.HasAnyFile(Path.Combine(_filesRoot, "ZMenu")))
            missing.Add("ZMenu");

        if (options.FullDowngrade)
        {
            string fullFolder = options.Version == GameVersion.Patch1080 ? "1080FullFiles" : "1070FullFiles";
            if (!FileSystemService.HasAnyFile(Path.Combine(_filesRoot, fullFolder)))
                missing.Add(fullFolder);
        }

        if (vcMissing)
            RequireFile(Path.Combine("Redist", "vcredist_x86.exe"));
        if (!gfwlInstalled && options.IsGfwl)
            RequireFile(Path.Combine("Redist", "gfwlivesetup.exe"));

        if (radio.Action == RadioDowngradeAction.NativeInstaller &&
            !NativeRadioInstaller.IsCompleteSource(radio.SourceDirectory!))
        {
            missing.Add(Path.Combine("RadioDowngrade", "install.bat"));
        }

        if (missing.Count > 0)
        {
            throw new InvalidOperationException(
                "The downgrade files listed below are missing from the utility's Files folder:\n\n" +
                string.Join("\n", missing) +
                "\n\nRe-extract the release archive (or delete the affected cached folder) and try again.");
        }
    }

    private async Task HandleBackupAsync(string gameDirectory, CancellationToken cancellationToken)
    {
        Logger.Debug(" ### Backup checks. ###");
        if (GameInstallationService.HasBackup(gameDirectory))
        {
            Logger.Debug(" Backup already exists; skipping backup.");
            return;
        }

        Logger.Debug(" Backup not found, prompting to backup.");
        bool doBackup = await _dialogs.ConfirmAsync(
            "No backup found",
            "Backup not found. Do you wish to backup now?\n\nAny plugin mods found will be removed, but they can be found again in the backup.")
            .ConfigureAwait(false);

        if (!doBackup)
            return;

        bool includeAudio = await _dialogs.ConfirmAsync(
            "Backup radio?",
            "Do you also wish to backup the audio?\n\nThis may hang the app for a minute if using an HDD.\n\nThese files will not be replaced if you choose to downgrade radio with FusionFix, however.")
            .ConfigureAwait(false);

        Report("Backing up game files...");
        BackupSummary summary = await Task.Run(
            () => BackupService.CreateBackup(gameDirectory, includeAudio, clearExisting: false),
            cancellationToken).ConfigureAwait(false);

        Logger.Info($" Backup complete ({summary.CopiedFiles} files copied, {summary.SkippedOptionalFiles} optional files skipped).");
        await _dialogs.ShowInfoAsync("Backup", "Successfully backed up!").ConfigureAwait(false);
    }

    private async Task<RadioPreparation> PrepareRadioAsync(
        DowngradeOptions options,
        string gameDirectory,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!options.DowngradeRadio)
            return RadioPreparation.None;

        Logger.Debug(" ### Radio checks. ###");
        Report("Checking radio downgrade...");

        if (options.InstallFusionFix)
        {
            if (RadioRestorationDetector.HasFusionFixRadioRestoration(gameDirectory))
            {
                Logger.Info(" FusionFix radio restoration is already installed.");
                return RadioPreparation.None;
            }

            bool openPage = await _dialogs.ConfirmAsync(
                "No radio downgrader found",
                "You chose to downgrade radio, but you don't have any downgrader downloaded.\n\n" +
                "Do you wish to download one now? (you will be sent to download a downgrader that matches your options; selecting no will cancel downgrading)")
                .ConfigureAwait(false);
            if (!openPage)
                return RadioPreparation.CancelledPreparation;

            ShellService.OpenUrl(RemoteAssetCatalog.RadioRestorationLatestPage);

            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                bool confirmed = await _dialogs.ConfirmAsync(
                    "No radio downgrader found",
                    "Press 'Yes' after installing the downgrader manually.\n\nPress 'No' to cancel downgrading.")
                    .ConfigureAwait(false);
                if (!confirmed)
                    return RadioPreparation.CancelledPreparation;

                if (RadioRestorationDetector.HasFusionFixRadioRestoration(gameDirectory))
                    return RadioPreparation.None;

                await _dialogs.ShowInfoAsync(
                    "No radio downgrader found",
                    "Radio downgrader not detected in the game folder. Try again.").ConfigureAwait(false);
            }
        }

        string radioSourceDirectory = Path.Combine(_filesRoot, "RadioDowngrade");
        if (!NativeRadioInstaller.IsCompleteSource(radioSourceDirectory))
        {
            Logger.Info(" Legacy radio downgrader files not found; opening download pages...");
            ShellService.OpenUrl(RemoteAssetCatalog.RadioDowngradeMegaFolder);
            await _dialogs.ShowInfoAsync(
                "Radio downgrader download",
                "Download the radio downgrade archives from the opened page and extract the needed ones into:\n\n" +
                radioSourceDirectory +
                "\n\nThe folder should contain 'common', 'pc', 'tlad', 'tbogt', 'jptch.exe' and 'install.bat'.")
                .ConfigureAwait(false);

            bool withNewVladivostok = await _dialogs.ConfirmAsync(
                "No radio downgrader found",
                "Press 'Yes' if you want the new Vladivostok songs mixed in with the old ones. Press 'No' to only have the old Vladivostok songs.")
                .ConfigureAwait(false);

            ShellService.OpenUrl(withNewVladivostok
                ? RemoteAssetCatalog.RadioDowngradeMegaWithNewVladivostok
                : RemoteAssetCatalog.RadioDowngradeMegaOnlyOldVladivostok);

            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                bool confirmed = await _dialogs.ConfirmAsync(
                    "No radio downgrader found",
                    "Press 'Yes' after downloading both archives (the ones you need are highlighted) and extracting them to the opened 'Files\\RadioDowngrade' folder.\n\n" +
                    "The folder should have 'common', 'pc', 'tlad', 'tbogt' folders, 'jptch.exe' and an 'install.bat'.\n\n" +
                    "Press 'No' to cancel downgrading.")
                    .ConfigureAwait(false);
                if (!confirmed)
                    return RadioPreparation.CancelledPreparation;

                if (NativeRadioInstaller.IsCompleteSource(radioSourceDirectory))
                    return new RadioPreparation(false, RadioDowngradeAction.NativeInstaller, radioSourceDirectory);

                await _dialogs.ShowInfoAsync(
                    "No radio downgrader found",
                    "Radio downgrader not detected in the downgrader's Files folder. Try again.").ConfigureAwait(false);
            }
        }

        return new RadioPreparation(false, RadioDowngradeAction.NativeInstaller, radioSourceDirectory);
    }

    private static void RemoveIncompatibleFiles(string gameDirectory)
    {
        foreach (string pattern in new[] { "*.asi", "*.ini" })
        {
            foreach (string file in Directory.EnumerateFiles(gameDirectory, pattern, SearchOption.TopDirectoryOnly))
                File.Delete(file);
        }

        string pluginsFolder = Path.Combine(gameDirectory, "plugins");
        if (Directory.Exists(pluginsFolder))
            FileSystemService.DeleteDirectoryTree(pluginsFolder);

        foreach (string fileName in RemovedExecutableFiles)
        {
            string path = Path.Combine(gameDirectory, fileName);
            if (File.Exists(path))
                File.Delete(path);
        }
    }

    private void InstallUltimateAsiLoader(DowngradeOptions options, string gameDirectory)
    {
        string sourceDll = Path.Combine(_filesRoot, "UltimateAsiLoader", "dinput8.dll");
        if (!File.Exists(sourceDll))
            throw new FileNotFoundException("Ultimate ASI Loader is missing from the local cache.", sourceDll);

        // GFWL requires the loader to be named dinput8.dll so it does not look like xlive.dll;
        // non-GFWL setups use xlive.dll (the name xliveless-style setups expect).
        string targetName = options.IsGfwl ? "dinput8.dll" : "xlive.dll";
        string oppositeName = options.IsGfwl ? "xlive.dll" : "dinput8.dll";

        string oppositePath = Path.Combine(gameDirectory, oppositeName);
        if (File.Exists(oppositePath))
        {
            Logger.Debug($" Removing conflicting ASI loader file {oppositeName}...");
            File.Delete(oppositePath);
        }

        FileSystemService.CopyFileAtomic(sourceDll, Path.Combine(gameDirectory, targetName));
        Logger.Info($" Ultimate ASI Loader installed as {targetName}.");

        string dsound = Path.Combine(gameDirectory, "dsound.dll");
        if (File.Exists(dsound))
        {
            Logger.Debug(" Removing dsound.dll from the game folder to avoid incompatibility...");
            File.Delete(dsound);
        }

        // XLivelessAddon (the OpenPreCE companion or standalone fork) is installed with the patch files.
    }

    private void CopySharedFiles(string gameDirectory)
    {
        string sourceRoot = Path.Combine(_filesRoot, "Shared");
        if (!Directory.Exists(sourceRoot))
            throw new DirectoryNotFoundException($"Shared game files folder not found: {sourceRoot}");

        CopySharedRecursive(
            sourceRoot,
            gameDirectory,
            Path.Combine(gameDirectory, "plugins"),
            relativeDirectory: string.Empty,
            isRoot: true);
    }

    private static void CopySharedRecursive(
        string sourceDirectory,
        string gameDirectory,
        string pluginsDirectory,
        string relativeDirectory,
        bool isRoot)
    {
        string destinationDirectory = relativeDirectory.Length == 0
            ? gameDirectory
            : Path.Combine(gameDirectory, relativeDirectory);
        Directory.CreateDirectory(destinationDirectory);

        foreach (string file in Directory.EnumerateFiles(sourceDirectory))
        {
            string fileName = Path.GetFileName(file);
            if (isRoot && (fileName.Equals("dinput8.dll", StringComparison.OrdinalIgnoreCase) ||
                           fileName.Equals("xlive.dll", StringComparison.OrdinalIgnoreCase)))
            {
                // Older utility versions cached the ASI loader inside Shared. It is now cached and
                // installed separately so a stale loader can never overwrite the selected one.
                continue;
            }

            if (fileName.EndsWith(".asi", StringComparison.OrdinalIgnoreCase))
            {
                string pluginDestinationDirectory = relativeDirectory.Length == 0
                    ? pluginsDirectory
                    : Path.Combine(pluginsDirectory, relativeDirectory);
                Directory.CreateDirectory(pluginDestinationDirectory);
                FileSystemService.CopyFileAtomic(file, Path.Combine(pluginDestinationDirectory, fileName));
            }
            else
            {
                FileSystemService.CopyFileAtomic(file, Path.Combine(destinationDirectory, fileName));
            }
        }

        foreach (string subDirectory in Directory.EnumerateDirectories(sourceDirectory))
        {
            CopySharedRecursive(
                subDirectory,
                gameDirectory,
                pluginsDirectory,
                Path.Combine(relativeDirectory, Path.GetFileName(subDirectory)),
                isRoot: false);
        }
    }

    private void Report(string message) => _progress?.Report(new DowngradeProgress(message));

    private sealed record RadioPreparation(bool Cancelled, RadioDowngradeAction Action, string? SourceDirectory)
    {
        public static readonly RadioPreparation None = new(false, RadioDowngradeAction.None, null);

        public static readonly RadioPreparation CancelledPreparation = new(true, RadioDowngradeAction.None, null);
    }
}
