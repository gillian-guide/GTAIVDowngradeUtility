using GTAIVDowngradeUtilityWPF.Models;
using GTAIVDowngradeUtilityWPF.Services.Network;
using NLog;

namespace GTAIVDowngradeUtilityWPF.Services;

/// <summary>
/// Downloads and caches every remote package by asset name. All archive extraction happens in a
/// staging directory and only replaces the cache after validation, so an interrupted download
/// cannot leave a half-extracted mod that later looks installed.
/// </summary>
internal sealed class PackageService
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

    private static readonly string[] BaseAssetMarkers =
    [
        "1080/GTAIV.exe",
        "1070/GTAIV.exe",
        "Shared/PlayGTAIV.exe",
        "ZolikaPatch/ZolikaPatch.asi",
        "ZolikaPatch/ZolikaPatch.ini",
        "XLivelessAddon/XLivelessAddon.asi",
        "GFWL/Shared/GFWLProtectionDisabler2019.asi",
        "GFWL/1080/GTAIV.exe.cat",
        "GFWL/1070/GTAIV.exe.cat"
    ];

    private readonly string _filesRoot;
    private readonly IReleaseService _releases;
    private readonly SettingsService _settingsService;
    private readonly AppSettings _settings;
    private readonly IProgress<DowngradeProgress>? _progress;

    public PackageService(
        string filesRoot,
        IReleaseService releases,
        SettingsService settingsService,
        AppSettings settings,
        IProgress<DowngradeProgress>? progress = null)
    {
        _filesRoot = Path.GetFullPath(filesRoot);
        _releases = releases;
        _settingsService = settingsService;
        _settings = settings;
        _progress = progress;
        CleanupStaleCacheArtifacts();
    }

    public string FilesRoot => _filesRoot;

    public static IReadOnlyList<string> GetMissingBaseAssets(string filesRoot) =>
        BaseAssetMarkers
            .Where(marker => !File.Exists(Path.Combine(filesRoot, marker.Replace('/', Path.DirectorySeparatorChar))))
            .ToList();

    public async Task EnsureBaseAssetsAsync(CancellationToken cancellationToken = default)
    {
        if (GetMissingBaseAssets(_filesRoot).Count == 0)
            return;

        Logger.Info(" Base downgrade assets are missing from the local Files folder; fetching BaseAssets.zip...");
        Report("Preparing base assets...");
        (GitHubRelease _, GitHubAsset asset) = await ResolveAssetAsync(
            RemoteAssetCatalog.FullDowngradeAssetsBase,
            "base downgrade assets",
            RemoteAssetCatalog.BaseAssetsNames,
            fallback: null,
            cancellationToken).ConfigureAwait(false);

        using TempDirectory temp = TempDirectory.Create();
        string archivePath = temp.CreateFile(".zip");
        await DownloadAssetAsync(asset, "base assets", archivePath, cancellationToken).ConfigureAwait(false);

        Report("Extracting base assets...");
        string stagingRoot = Path.Combine(temp.Path, "extracted");
        await Task.Run(() =>
        {
            SafeZipExtractor.ExtractToDirectory(archivePath, stagingRoot);
            IReadOnlyList<string> stagingMissing = GetMissingBaseAssets(stagingRoot);
            if (stagingMissing.Count > 0)
            {
                throw new InvalidOperationException(
                    "The downloaded BaseAssets.zip is missing required files: " + string.Join(", ", stagingMissing));
            }

            // Only merge a fully validated archive, and replace individual files atomically.
            FileSystemService.CopyFolder(stagingRoot, _filesRoot, overwrite: true);
        }, cancellationToken).ConfigureAwait(false);

        IReadOnlyList<string> missing = GetMissingBaseAssets(_filesRoot);
        if (missing.Count > 0)
        {
            throw new InvalidOperationException(
                "Extracting BaseAssets.zip did not produce the required files: " + string.Join(", ", missing));
        }

        Logger.Info(" Base downgrade assets are ready.");
    }

    public Task EnsureRedistAsync(CancellationToken cancellationToken = default)
    {
        string targetDirectory = Path.Combine(_filesRoot, "Redist");
        return EnsureStandalonePackageAsync(
            targetDirectory,
            "redistributables",
            RemoteAssetCatalog.FullDowngradeAssetsBase,
            RemoteAssetCatalog.RedistNames,
            () => File.Exists(Path.Combine(targetDirectory, "vcredist_x86.exe")) &&
                  File.Exists(Path.Combine(targetDirectory, "gfwlivesetup.exe")),
            cancellationToken);
    }

    public Task EnsureFullFilesAsync(GameVersion version, CancellationToken cancellationToken = default)
    {
        (string folder, string[] assetNames, string displayName) = version == GameVersion.Patch1080
            ? ("1080FullFiles", RemoteAssetCatalog.FullFiles1080Names, "full downgrade files for 1.0.8.0")
            : ("1070FullFiles", RemoteAssetCatalog.FullFiles1070Names, "full downgrade files for 1.0.7.0");

        string targetDirectory = Path.Combine(_filesRoot, folder);
        return EnsureStandalonePackageAsync(
            targetDirectory,
            displayName,
            RemoteAssetCatalog.FullDowngradeAssetsBase,
            assetNames,
            () => FileSystemService.HasAnyFile(targetDirectory),
            cancellationToken);
    }

    public Task EnsureShaderFixesAsync(CancellationToken cancellationToken = default)
    {
        string targetDirectory = Path.Combine(_filesRoot, "ShaderFixes");
        return EnsureStandalonePackageAsync(
            targetDirectory,
            "Shader Fixes",
            RemoteAssetCatalog.FullDowngradeAssetsBase,
            RemoteAssetCatalog.ShaderFixesNames,
            () => FileSystemService.HasAnyFile(targetDirectory),
            cancellationToken);
    }

    public Task EnsureZMenuAsync(CancellationToken cancellationToken = default)
    {
        string targetDirectory = Path.Combine(_filesRoot, "ZMenu");
        return EnsureStandalonePackageAsync(
            targetDirectory,
            "ZMenu",
            RemoteAssetCatalog.FullDowngradeAssetsBase,
            RemoteAssetCatalog.ZMenuNames,
            () => FileSystemService.HasAnyFile(targetDirectory),
            cancellationToken);
    }

    public async Task EnsureUltimateAsiLoaderAsync(CancellationToken cancellationToken = default)
    {
        string targetDirectory = Path.Combine(_filesRoot, "UltimateAsiLoader");
        string cachedDll = Path.Combine(targetDirectory, "dinput8.dll");
        bool cacheUsable = File.Exists(cachedDll);

        async Task UpdateAsync()
        {
            Report("Checking Ultimate ASI Loader...");
            GitHubRelease release = await _releases
                .GetReleaseAsync(RemoteAssetCatalog.UltimateAsiLoaderLatest, cancellationToken)
                .ConfigureAwait(false);
            string latestTag = release.TagName ?? throw new InvalidOperationException(
                "The Ultimate ASI Loader release has no tag name.");

            if (cacheUsable &&
                string.Equals(_settings.UltimateAsiLoaderVersion, latestTag, StringComparison.OrdinalIgnoreCase))
            {
                Logger.Info($" Ultimate ASI Loader {latestTag} is already cached.");
                return;
            }

            GitHubAsset asset = ReleaseAssetSelector.SelectAsset(
                release,
                "Ultimate ASI Loader",
                RemoteAssetCatalog.UltimateAsiLoaderNames,
                RemoteAssetCatalog.IsWin32UltimateAsiLoaderAsset);

            using TempDirectory temp = TempDirectory.Create();
            string archivePath = temp.CreateFile(".zip");
            await DownloadAssetAsync(asset, $"Ultimate ASI Loader {latestTag}", archivePath, cancellationToken)
                .ConfigureAwait(false);

            Report("Extracting Ultimate ASI Loader...");
            string staging = CreateStagingDirectory(targetDirectory);
            try
            {
                await Task.Run(() => SafeZipExtractor.ExtractToDirectory(archivePath, staging), cancellationToken)
                    .ConfigureAwait(false);

                string? extracted = FileSystemService.FindFile(staging, "dinput8.dll")
                                    ?? FileSystemService.FindFile(staging, "xlive.dll");
                if (extracted is null)
                    throw new InvalidOperationException("The Ultimate ASI Loader archive did not contain dinput8.dll.");

                if (!string.Equals(Path.GetFileName(extracted), "dinput8.dll", StringComparison.OrdinalIgnoreCase))
                    File.Copy(extracted, Path.Combine(staging, "dinput8.dll"), overwrite: true);

                ReplaceDirectory(staging, targetDirectory);
            }
            finally
            {
                TryDeleteDirectory(staging);
            }

            _settings.UltimateAsiLoaderVersion = latestTag;
            _settingsService.Save(_settings);
            Logger.Info($" Ultimate ASI Loader {latestTag} downloaded and extracted.");
        }

        if (cacheUsable)
        {
            try
            {
                await UpdateAsync().ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Logger.Warn(ex, " Could not update Ultimate ASI Loader; using the cached copy.");
            }
        }
        else
        {
            await UpdateAsync().ConfigureAwait(false);
        }

        if (!File.Exists(cachedDll))
            throw new InvalidOperationException("Ultimate ASI Loader is not available in the local cache.");
    }

    public async Task EnsureFusionFixAsync(FusionFixVariant variant, CancellationToken cancellationToken = default)
    {
        (string variantKey, string releaseUrl, string[] assetNames, string displayName) = variant switch
        {
            FusionFixVariant.Official => (
                "official",
                RemoteAssetCatalog.FusionFixLatest,
                RemoteAssetCatalog.FusionFixOfficialNames,
                "FusionFix"),
            _ => (
                "gfwlmin",
                RemoteAssetCatalog.FusionFixGfwlMinLatest,
                RemoteAssetCatalog.FusionFixGfwlMinNames,
                "FusionFix-GFWLMin (outdated)")
        };

        string targetDirectory = Path.Combine(_filesRoot, "FusionFix");
        string layoutMarkerPath = Path.Combine(_filesRoot, "FusionFix.layout-v2");
        string? cachedAsi = FileSystemService.FindFile(targetDirectory, "GTAIV.EFLC.FusionFix.asi");
        // The old WPF build cached FusionFix in a flattened layout with plugins/ deleted. The
        // marker only exists in caches produced by this version, so such old caches are refreshed.
        bool cacheUsable = cachedAsi is not null &&
                           File.Exists(layoutMarkerPath);
        bool sameVariantCached = cacheUsable &&
                                 string.Equals(_settings.FusionFixVariant, variantKey, StringComparison.OrdinalIgnoreCase);

        async Task UpdateAsync()
        {
            Report($"Checking {displayName}...");
            GitHubRelease release = await _releases.GetReleaseAsync(releaseUrl, cancellationToken).ConfigureAwait(false);
            string latestTag = release.TagName ?? throw new InvalidOperationException(
                $"The {displayName} release has no tag name.");

            if (sameVariantCached &&
                string.Equals(_settings.FusionFixVersion, latestTag, StringComparison.OrdinalIgnoreCase))
            {
                Logger.Info($" {displayName} {latestTag} is already cached.");
                return;
            }

            GitHubAsset asset = ReleaseAssetSelector.SelectAsset(release, displayName, assetNames);
            using TempDirectory temp = TempDirectory.Create();
            string archivePath = temp.CreateFile(".zip");
            await DownloadAssetAsync(asset, $"{displayName} {latestTag}", archivePath, cancellationToken)
                .ConfigureAwait(false);

            Report($"Extracting {displayName}...");
            string staging = CreateStagingDirectory(targetDirectory);
            try
            {
                await Task.Run(() => SafeZipExtractor.ExtractToDirectory(archivePath, staging), cancellationToken)
                    .ConfigureAwait(false);

                // The archive ships its own copy of Ultimate ASI Loader. The utility installs UAL
                // itself (choosing xlive.dll or dinput8.dll depending on GFWL), so only the bundled
                // loader is removed. Everything else, including plugins/ and update/, stays intact.
                string bundledLoader = Path.Combine(staging, "dinput8.dll");
                if (File.Exists(bundledLoader))
                    File.Delete(bundledLoader);

                if (FileSystemService.FindFile(staging, "GTAIV.EFLC.FusionFix.asi") is null)
                    throw new InvalidOperationException($"The {displayName} archive did not contain GTAIV.EFLC.FusionFix.asi.");

                ReplaceDirectory(staging, targetDirectory);
                File.WriteAllText(layoutMarkerPath, "FusionFix archive is installed as shipped");
            }
            finally
            {
                TryDeleteDirectory(staging);
            }

            _settings.FusionFixVersion = latestTag;
            _settings.FusionFixVariant = variantKey;
            _settingsService.Save(_settings);
            Logger.Info($" {displayName} {latestTag} downloaded and extracted.");
        }

        // Falling back to a cached copy is only safe when it is the same FusionFix variant.
        if (sameVariantCached)
        {
            try
            {
                await UpdateAsync().ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Logger.Warn(ex, " Could not update FusionFix; using the cached copy.");
            }
        }
        else
        {
            await UpdateAsync().ConfigureAwait(false);
        }

        if (FileSystemService.FindFile(targetDirectory, "GTAIV.EFLC.FusionFix.asi") is null ||
            !File.Exists(layoutMarkerPath))
            throw new InvalidOperationException($"{displayName} is not available in the local cache.");
    }

    public async Task EnsureFusionFixGfwlPatchAsync(CancellationToken cancellationToken = default)
    {
        const string displayName = "GFWL Patch";
        string targetDirectory = Path.Combine(_filesRoot, "FusionFixGfwlPatch");
        string[] requiredFiles =
        [
            "update/GTAIV.EFLC.FusionFix/IV/!GTAIV.GFWLPatch.img",
            "update/GTAIV.EFLC.FusionFix/TBoGT/!TBOGT.GFWLPatch.img",
            "update/GTAIV.EFLC.FusionFix/TLAD/!TLAD.GFWLPatch.img"
        ];
        bool cacheUsable = requiredFiles
            .All(file => File.Exists(Path.Combine(targetDirectory, file.Replace('/', Path.DirectorySeparatorChar))));

        async Task UpdateAsync()
        {
            Report($"Checking {displayName}...");
            GitHubRelease release = await _releases
                .GetReleaseAsync(RemoteAssetCatalog.FusionFixGfwlPatchLatest, cancellationToken)
                .ConfigureAwait(false);
            string latestTag = release.TagName ?? throw new InvalidOperationException(
                "The GFWL Patch release has no tag name.");

            if (cacheUsable &&
                string.Equals(_settings.FusionFixGfwlPatchVersion, latestTag, StringComparison.OrdinalIgnoreCase))
            {
                Logger.Info($" {displayName} {latestTag} is already cached.");
                return;
            }

            GitHubAsset asset = ReleaseAssetSelector.SelectAsset(
                release, displayName, RemoteAssetCatalog.FusionFixGfwlPatchNames);
            using TempDirectory temp = TempDirectory.Create();
            string archivePath = temp.CreateFile(".zip");
            await DownloadAssetAsync(asset, $"{displayName} {latestTag}", archivePath, cancellationToken)
                .ConfigureAwait(false);

            Report($"Extracting {displayName}...");
            string staging = CreateStagingDirectory(targetDirectory);
            try
            {
                await Task.Run(() => SafeZipExtractor.ExtractToDirectory(archivePath, staging), cancellationToken)
                    .ConfigureAwait(false);

                List<string> missing = requiredFiles
                    .Where(file => !File.Exists(Path.Combine(staging, file.Replace('/', Path.DirectorySeparatorChar))))
                    .ToList();
                if (missing.Count > 0)
                {
                    throw new InvalidOperationException(
                        $"The {displayName} archive is missing: " + string.Join(", ", missing));
                }

                ReplaceDirectory(staging, targetDirectory);
            }
            finally
            {
                TryDeleteDirectory(staging);
            }

            _settings.FusionFixGfwlPatchVersion = latestTag;
            _settingsService.Save(_settings);
            Logger.Info($" {displayName} {latestTag} downloaded and extracted.");
        }

        if (cacheUsable)
        {
            try
            {
                await UpdateAsync().ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Logger.Warn(ex, " Could not update GFWL Patch; using the cached copy.");
            }
        }
        else
        {
            await UpdateAsync().ConfigureAwait(false);
        }

        if (requiredFiles.Any(file =>
                !File.Exists(Path.Combine(targetDirectory, file.Replace('/', Path.DirectorySeparatorChar)))))
        {
            throw new InvalidOperationException("GFWL Patch is not available in the local cache.");
        }
    }

    public async Task EnsureOpenPreCeAsync(CancellationToken cancellationToken = default)
    {
        string targetDirectory = Path.Combine(_filesRoot, "OpenPreCEPatch");
        string[] requiredFiles =
        [
            "IV.EFLC.OpenPreCEPatch.asi",
            "IV.EFLC.OpenPreCEPatch.ini",
            "XLivelessAddon.asi",
            "XLivelessAddon.ini"
        ];

        bool cacheUsable = requiredFiles.All(file => File.Exists(Path.Combine(targetDirectory, file)));

        async Task UpdateAsync()
        {
            Report("Checking OpenPreCEPatch...");
            GitHubRelease release = await _releases
                .GetReleaseAsync(RemoteAssetCatalog.OpenPreCeLatest, cancellationToken)
                .ConfigureAwait(false);
            string latestTag = release.TagName ?? throw new InvalidOperationException(
                "The OpenPreCEPatch release has no tag name.");

            if (cacheUsable &&
                string.Equals(_settings.OpenPreCeVersion, latestTag, StringComparison.OrdinalIgnoreCase))
            {
                Logger.Info($" OpenPreCEPatch {latestTag} is already cached.");
                return;
            }

            GitHubAsset asset = ReleaseAssetSelector.SelectAsset(
                release, "OpenPreCEPatch", RemoteAssetCatalog.OpenPreCeNames);

            using TempDirectory temp = TempDirectory.Create();
            string archivePath = temp.CreateFile(".zip");
            await DownloadAssetAsync(asset, $"OpenPreCEPatch {latestTag}", archivePath, cancellationToken)
                .ConfigureAwait(false);

            Report("Extracting OpenPreCEPatch...");
            string staging = CreateStagingDirectory(targetDirectory);
            try
            {
                await Task.Run(() => SafeZipExtractor.ExtractToDirectory(archivePath, staging), cancellationToken)
                    .ConfigureAwait(false);

                EnsureFilesAtRoot(staging, requiredFiles);
                ReplaceDirectory(staging, targetDirectory);
            }
            finally
            {
                TryDeleteDirectory(staging);
            }

            _settings.OpenPreCeVersion = latestTag;
            _settingsService.Save(_settings);
            Logger.Info($" OpenPreCEPatch {latestTag} downloaded and extracted.");
        }

        if (cacheUsable)
        {
            try
            {
                await UpdateAsync().ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Logger.Warn(ex, " Could not update OpenPreCEPatch; using the cached copy.");
            }
        }
        else
        {
            await UpdateAsync().ConfigureAwait(false);
        }

        List<string> missing = requiredFiles
            .Where(file => !File.Exists(Path.Combine(targetDirectory, file)))
            .ToList();
        if (missing.Count > 0)
        {
            throw new InvalidOperationException(
                "OpenPreCEPatch is not available in the local cache; missing: " + string.Join(", ", missing));
        }
    }

    public async Task EnsureXlivelessAddonAsync(CancellationToken cancellationToken = default)
    {
        string targetDirectory = Path.Combine(_filesRoot, "XLivelessAddonFork");
        string[] requiredFiles = ["XLivelessAddon.asi", "XLivelessAddon.ini"];
        bool cacheUsable = requiredFiles.All(file => File.Exists(Path.Combine(targetDirectory, file)));

        async Task UpdateAsync()
        {
            Report("Checking XLivelessAddon...");
            GitHubRelease release = await _releases
                .GetReleaseAsync(RemoteAssetCatalog.XlivelessAddonLatest, cancellationToken)
                .ConfigureAwait(false);
            string latestTag = release.TagName ?? throw new InvalidOperationException(
                "The XLivelessAddon release has no tag name.");

            if (cacheUsable &&
                string.Equals(_settings.XlivelessAddonVersion, latestTag, StringComparison.OrdinalIgnoreCase))
            {
                Logger.Info($" XLivelessAddon {latestTag} is already cached.");
                return;
            }

            GitHubAsset asset = ReleaseAssetSelector.SelectAsset(
                release, "XLivelessAddon", RemoteAssetCatalog.XlivelessAddonNames);

            using TempDirectory temp = TempDirectory.Create();
            string archivePath = temp.CreateFile(".zip");
            await DownloadAssetAsync(asset, $"XLivelessAddon {latestTag}", archivePath, cancellationToken)
                .ConfigureAwait(false);

            Report("Extracting XLivelessAddon...");
            string staging = CreateStagingDirectory(targetDirectory);
            try
            {
                await Task.Run(() => SafeZipExtractor.ExtractToDirectory(archivePath, staging), cancellationToken)
                    .ConfigureAwait(false);

                EnsureFilesAtRoot(staging, requiredFiles);
                ReplaceDirectory(staging, targetDirectory);
            }
            finally
            {
                TryDeleteDirectory(staging);
            }

            _settings.XlivelessAddonVersion = latestTag;
            _settingsService.Save(_settings);
            Logger.Info($" XLivelessAddon {latestTag} downloaded and extracted.");
        }

        if (cacheUsable)
        {
            try
            {
                await UpdateAsync().ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Logger.Warn(ex, " Could not update XLivelessAddon; using the cached copy.");
            }
        }
        else
        {
            await UpdateAsync().ConfigureAwait(false);
        }

        List<string> missing = requiredFiles
            .Where(file => !File.Exists(Path.Combine(targetDirectory, file)))
            .ToList();
        if (missing.Count > 0)
        {
            throw new InvalidOperationException(
                "XLivelessAddon is not available in the local cache; missing: " + string.Join(", ", missing));
        }
    }

    private async Task EnsureStandalonePackageAsync(
        string targetDirectory,
        string displayName,
        string releaseUrl,
        string[] assetNames,
        Func<bool> isUsable,
        CancellationToken cancellationToken)
    {
        if (isUsable())
            return;

        Report($"Preparing {displayName}...");
        (GitHubRelease _, GitHubAsset asset) = await ResolveAssetAsync(
            releaseUrl, displayName, assetNames, fallback: null, cancellationToken).ConfigureAwait(false);

        using TempDirectory temp = TempDirectory.Create();
        string archivePath = temp.CreateFile(".zip");
        await DownloadAssetAsync(asset, displayName, archivePath, cancellationToken).ConfigureAwait(false);

        Report($"Extracting {displayName}...");
        string staging = CreateStagingDirectory(targetDirectory);
        try
        {
            await Task.Run(() => SafeZipExtractor.ExtractToDirectory(archivePath, staging), cancellationToken)
                .ConfigureAwait(false);

            if (!FileSystemService.HasAnyFile(staging))
                throw new InvalidOperationException($"The downloaded {displayName} archive was empty.");

            ReplaceDirectory(staging, targetDirectory);
        }
        finally
        {
            TryDeleteDirectory(staging);
        }

        Logger.Info($" {displayName} downloaded and extracted.");
    }

    private async Task<(GitHubRelease Release, GitHubAsset Asset)> ResolveAssetAsync(
        string releaseUrl,
        string displayName,
        string[] assetNames,
        Func<GitHubAsset, bool>? fallback,
        CancellationToken cancellationToken)
    {
        GitHubRelease release = await _releases.GetReleaseAsync(releaseUrl, cancellationToken).ConfigureAwait(false);
        GitHubAsset asset = ReleaseAssetSelector.SelectAsset(release, displayName, assetNames, fallback);
        return (release, asset);
    }

    private async Task DownloadAssetAsync(
        GitHubAsset asset,
        string displayName,
        string destinationPath,
        CancellationToken cancellationToken)
    {
        string url = asset.BrowserDownloadUrl
                     ?? throw new InvalidOperationException($"Asset '{asset.Name}' has no download URL.");

        Logger.Info($" Downloading {displayName} ({asset.Name})...");
        var progress = new InlineProgress<int>(percent =>
            _progress?.Report(new DowngradeProgress($"Downloading {displayName}... ({percent}%)", percent)));

        await _releases.DownloadFileAsync(url, destinationPath, progress, cancellationToken).ConfigureAwait(false);

        if (!File.Exists(destinationPath) || new FileInfo(destinationPath).Length == 0)
            throw new InvalidOperationException($"Downloading {displayName} produced an empty file.");

        Logger.Info($" Downloaded {displayName}.");
    }

    private static string CreateStagingDirectory(string targetDirectory)
    {
        string? parent = Path.GetDirectoryName(targetDirectory);
        if (!string.IsNullOrEmpty(parent))
            Directory.CreateDirectory(parent);

        string staging = targetDirectory + ".staging-" + Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(staging);
        return staging;
    }

    private static void EnsureFilesAtRoot(string directory, IEnumerable<string> fileNames)
    {
        foreach (string fileName in fileNames)
        {
            string directPath = Path.Combine(directory, fileName);
            if (File.Exists(directPath))
                continue;

            string? nested = FileSystemService.FindFile(directory, fileName);
            if (nested is null)
                throw new InvalidOperationException($"The downloaded archive did not contain {fileName}.");

            FileSystemService.CopyFileAtomic(nested, directPath);
        }
    }

    private static void ReplaceDirectory(string staging, string targetDirectory)
    {
        string? previousDirectory = null;
        if (Directory.Exists(targetDirectory))
        {
            previousDirectory = targetDirectory + ".old-" + Guid.NewGuid().ToString("N");
            Directory.Move(targetDirectory, previousDirectory);
        }

        try
        {
            Directory.Move(staging, targetDirectory);
        }
        catch
        {
            if (previousDirectory is not null &&
                Directory.Exists(previousDirectory) &&
                !Directory.Exists(targetDirectory))
            {
                try
                {
                    Directory.Move(previousDirectory, targetDirectory);
                }
                catch (Exception rollbackException) when (rollbackException is IOException or UnauthorizedAccessException)
                {
                    Logger.Error(rollbackException, $" Could not restore previous cache directory {targetDirectory}.");
                }
            }

            throw;
        }

        if (previousDirectory is not null)
            TryDeleteDirectory(previousDirectory);
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
                FileSystemService.DeleteDirectoryTree(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Logger.Debug(ex, $" Could not clean temporary directory {path}.");
        }
    }

    private void CleanupStaleCacheArtifacts()
    {
        if (!Directory.Exists(_filesRoot))
            return;

        try
        {
            foreach (string directory in Directory.EnumerateDirectories(_filesRoot))
            {
                string name = Path.GetFileName(directory);
                if (name.Contains(".staging-", StringComparison.Ordinal) ||
                    name.Contains(".old-", StringComparison.Ordinal))
                {
                    Logger.Debug($" Cleaning stale cache artifact {directory}.");
                    TryDeleteDirectory(directory);
                }
            }

            foreach (string file in Directory.EnumerateFiles(_filesRoot, "*.tmp", SearchOption.AllDirectories))
            {
                string name = Path.GetFileName(file);
                if (!name.StartsWith('.') || !name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))
                    continue;

                try
                {
                    File.Delete(file);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Logger.Debug(ex, $" Could not clean stale temporary file {file}.");
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Logger.Debug(ex, " Could not scan the Files folder for stale cache artifacts.");
        }
    }

    private void Report(string message) => _progress?.Report(new DowngradeProgress(message));

    private sealed class InlineProgress<T> : IProgress<T>
    {
        private readonly Action<T> _handler;

        public InlineProgress(Action<T> handler) => _handler = handler;

        public void Report(T value) => _handler(value);
    }
}
