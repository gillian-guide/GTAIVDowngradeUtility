using GTAIVDowngradeUtilityWPF.Models;
using GTAIVDowngradeUtilityWPF.Services;

namespace GTAIVDowngradeUtilityWPF.Tests;

public sealed class PackageServiceTests : IDisposable
{
    private readonly TempWorkspace _workspace = new();

    public void Dispose() => _workspace.Dispose();

    private (PackageService Service, FakeReleaseService Releases, AppSettings Settings, SettingsService SettingsService) CreateService(string filesRoot)
    {
        var releases = new FakeReleaseService();
        var settingsService = new SettingsService(_workspace.Combine("settings.json"));
        var settings = new AppSettings();
        var service = new PackageService(filesRoot, releases, settingsService, settings);
        return (service, releases, settings, settingsService);
    }

    [Fact]
    public async Task EnsureBaseAssetsAsync_DownloadsBaseAssetsAndRepairsSourceCheckoutMissingFiles()
    {
        string filesRoot = _workspace.Combine("Files");
        (PackageService service, FakeReleaseService releases, AppSettings _, SettingsService _) = CreateService(filesRoot);

        Assert.NotEmpty(PackageService.GetMissingBaseAssets(filesRoot));

        string zipPath = _workspace.Combine("fixtures", "BaseAssets.zip");
        ZipTestHelper.CreateZip(
            zipPath,
            ("1070/GTAIV.exe", "1070exe"),
            ("1080/GTAIV.exe", "1080exe"),
            ("Shared/PlayGTAIV.exe", "play"),
            ("ZolikaPatch/ZolikaPatch.asi", "zasi"),
            ("ZolikaPatch/ZolikaPatch.ini", "zini"),
            ("ZolikaPatch/SteamAchievements.asi", "steamasi"),
            ("XLivelessAddon/XLivelessAddon.asi", "xlasi"),
            ("GFWL/Shared/GFWLProtectionDisabler2019.asi", "gfwlasi"),
            ("GFWL/1080/GTAIV.exe.cat", "cat1080"),
            ("GFWL/1070/GTAIV.exe.cat", "cat1070"));

        const string assetUrl = "https://fake.invalid/downloads/BaseAssets.zip";
        releases.AddRelease(
            RemoteAssetCatalog.FullDowngradeAssetsBase,
            "Base",
            ("1070FullFiles.zip", "https://fake.invalid/downloads/1070FullFiles.zip"),
            ("1080FullFiles.zip", "https://fake.invalid/downloads/1080FullFiles.zip"),
            ("BaseAssets.zip", assetUrl),
            ("GTRF-ZMenu.zip", "https://fake.invalid/downloads/GTRF-ZMenu.zip"),
            ("Redist.zip", "https://fake.invalid/downloads/Redist.zip"),
            ("ShaderFixes.zip", "https://fake.invalid/downloads/ShaderFixes.zip"));
        releases.AddDownloadSource(assetUrl, zipPath);

        await service.EnsureBaseAssetsAsync();

        Assert.Empty(PackageService.GetMissingBaseAssets(filesRoot));
        Assert.Equal("1080exe", File.ReadAllText(Path.Combine(filesRoot, "1080", "GTAIV.exe")));
        Assert.Equal("play", File.ReadAllText(Path.Combine(filesRoot, "Shared", "PlayGTAIV.exe")));
        Assert.Equal(1, releases.DownloadCounts[assetUrl]);
        Assert.Contains(RemoteAssetCatalog.FullDowngradeAssetsBase, releases.RequestedReleases);

        int requestsAfterFirst = releases.RequestedReleases.Count;
        await service.EnsureBaseAssetsAsync();
        Assert.Equal(requestsAfterFirst, releases.RequestedReleases.Count);
        Assert.Equal(1, releases.DownloadCounts[assetUrl]);
    }

    [Fact]
    public async Task EnsureOpenPreCeAsync_ExtractsFourFilesTracksVersionAndUpdates()
    {
        string filesRoot = _workspace.Combine("Files");
        (PackageService service, FakeReleaseService releases, AppSettings settings, SettingsService settingsService) =
            CreateService(filesRoot);

        string zipV1 = _workspace.Combine("fixtures", "opcep-v1.zip");
        ZipTestHelper.CreateZip(
            zipV1,
            ("IV.EFLC.OpenPreCEPatch.asi", "asi-v1"),
            ("IV.EFLC.OpenPreCEPatch.ini", "ini-v1"),
            ("XLivelessAddon.asi", "xl-v1"),
            ("XLivelessAddon.ini", "xlini-v1"));

        string zipV2 = _workspace.Combine("fixtures", "opcep-v2.zip");
        ZipTestHelper.CreateZip(
            zipV2,
            ("nested/IV.EFLC.OpenPreCEPatch.asi", "asi-v2"),
            ("nested/IV.EFLC.OpenPreCEPatch.ini", "ini-v2"),
            ("nested/XLivelessAddon.asi", "xl-v2"),
            ("nested/XLivelessAddon.ini", "xlini-v2"));

        const string assetUrl = "https://fake.invalid/downloads/IV.EFLC.OpenPreCEPatch.zip";
        releases.AddRelease(RemoteAssetCatalog.OpenPreCeLatest, "v1.2.1", ("IV.EFLC.OpenPreCEPatch.zip", assetUrl));
        releases.AddDownloadSource(assetUrl, zipV1);

        await service.EnsureOpenPreCeAsync();

        string cache = Path.Combine(filesRoot, "OpenPreCEPatch");
        Assert.Equal("asi-v1", File.ReadAllText(Path.Combine(cache, "IV.EFLC.OpenPreCEPatch.asi")));
        Assert.Equal("ini-v1", File.ReadAllText(Path.Combine(cache, "IV.EFLC.OpenPreCEPatch.ini")));
        Assert.Equal("xl-v1", File.ReadAllText(Path.Combine(cache, "XLivelessAddon.asi")));
        Assert.Equal("xlini-v1", File.ReadAllText(Path.Combine(cache, "XLivelessAddon.ini")));
        Assert.Equal("v1.2.1", settings.OpenPreCeVersion);
        Assert.Contains("v1.2.1", File.ReadAllText(settingsService.SettingsPath));

        await service.EnsureOpenPreCeAsync();
        Assert.Equal(1, releases.DownloadCounts[assetUrl]);

        releases.AddRelease(RemoteAssetCatalog.OpenPreCeLatest, "v1.3.0", ("IV.EFLC.OpenPreCEPatch.zip", assetUrl));
        releases.AddDownloadSource(assetUrl, zipV2);

        await service.EnsureOpenPreCeAsync();

        Assert.Equal(2, releases.DownloadCounts[assetUrl]);
        Assert.Equal("asi-v2", File.ReadAllText(Path.Combine(cache, "IV.EFLC.OpenPreCEPatch.asi")));
        Assert.Equal("xl-v2", File.ReadAllText(Path.Combine(cache, "XLivelessAddon.asi")));
        Assert.Equal("v1.3.0", settings.OpenPreCeVersion);
    }

    [Fact]
    public async Task EnsureXlivelessAddonAsync_DownloadsStandalonePackage()
    {
        string filesRoot = _workspace.Combine("Files");
        (PackageService service, FakeReleaseService releases, AppSettings settings, SettingsService _) =
            CreateService(filesRoot);
        string zip = _workspace.Combine("fixtures", "xliveless.zip");
        ZipTestHelper.CreateZip(zip, ("XLivelessAddon.asi", "standalone-asi"), ("XLivelessAddon.ini", "standalone-ini"));
        const string assetUrl = "https://fake.invalid/downloads/XLivelessAddon.zip";
        releases.AddRelease(RemoteAssetCatalog.XlivelessAddonLatest, "v2.2", ("XLivelessAddon.zip", assetUrl));
        releases.AddDownloadSource(assetUrl, zip);

        await service.EnsureXlivelessAddonAsync();

        string cache = Path.Combine(filesRoot, "XLivelessAddonFork");
        Assert.Equal("standalone-asi", File.ReadAllText(Path.Combine(cache, "XLivelessAddon.asi")));
        Assert.Equal("standalone-ini", File.ReadAllText(Path.Combine(cache, "XLivelessAddon.ini")));
        Assert.Equal("v2.2", settings.XlivelessAddonVersion);
        Assert.Equal(1, releases.DownloadCounts[assetUrl]);
    }

    private static void AddFusionFixZip(string zipPath, string pluginContent)
    {
        ZipTestHelper.CreateZip(
            zipPath,
            ("d3d9.dll", "ff-d3d9"),
            ("dinput8.dll", "bundled-loader"),
            ("vulkan.dll", "ff-vulkan"),
            ("plugins/GTAIV.EFLC.FusionFix.asi", pluginContent),
            ("plugins/GTAIV.EFLC.FusionFix.ini", "ff-ini"),
            ("update/common/shaders/win32_30/rmptfx_default.fxc", "ff-shader"),
            ("update/update.txt", "update"));
    }

    [Fact]
    public async Task EnsureFusionFixAsync_PreservesArchiveLayoutAndRemovesBundledLoader()
    {
        string filesRoot = _workspace.Combine("Files");
        (PackageService service, FakeReleaseService releases, AppSettings settings, SettingsService _) =
            CreateService(filesRoot);
        string zip = _workspace.Combine("fixtures", "fusionfix.zip");
        AddFusionFixZip(zip, "official-asi");
        const string assetUrl = "https://fake.invalid/downloads/GTAIV.EFLC.FusionFix.zip";
        releases.AddRelease(
            RemoteAssetCatalog.FusionFixLatest,
            "v5.1.2",
            ("GTAIV.EFLC.FusionFix.zip", assetUrl),
            ("GTAIV.EFLC.FusionFixLegacyAddon.zip", "https://fake.invalid/downloads/legacy.zip"),
            ("GTAIV.EFLC.FusionFixOfflineInstaller.exe", "https://fake.invalid/downloads/offline.exe"));
        releases.AddDownloadSource(assetUrl, zip);

        await service.EnsureFusionFixAsync(FusionFixVariant.Official);

        string cache = Path.Combine(filesRoot, "FusionFix");
        Assert.Equal("official-asi", File.ReadAllText(Path.Combine(cache, "plugins", "GTAIV.EFLC.FusionFix.asi")));
        Assert.Equal("ff-ini", File.ReadAllText(Path.Combine(cache, "plugins", "GTAIV.EFLC.FusionFix.ini")));
        Assert.False(File.Exists(Path.Combine(cache, "GTAIV.EFLC.FusionFix.asi")));
        Assert.False(File.Exists(Path.Combine(cache, "dinput8.dll")));
        Assert.True(File.Exists(Path.Combine(cache, "d3d9.dll")));
        Assert.True(File.Exists(Path.Combine(cache, "vulkan.dll")));
        Assert.True(File.Exists(Path.Combine(cache, "update", "common", "shaders", "win32_30", "rmptfx_default.fxc")));
        Assert.True(File.Exists(Path.Combine(filesRoot, "FusionFix.layout-v2")));
        Assert.Equal("v5.1.2", settings.FusionFixVersion);
        Assert.Equal("official", settings.FusionFixVariant);
        Assert.Equal(1, releases.DownloadCounts[assetUrl]);

        await service.EnsureFusionFixAsync(FusionFixVariant.Official);
        Assert.Equal(1, releases.DownloadCounts[assetUrl]);
    }

    [Fact]
    public async Task EnsureFusionFixAsync_RefreshesOldFlattenedCacheLayout()
    {
        string filesRoot = _workspace.Combine("Files");
        (PackageService service, FakeReleaseService releases, AppSettings settings, SettingsService _) =
            CreateService(filesRoot);
        string oldCache = _workspace.CreateDirectory("Files", "FusionFix");
        _workspace.WriteFile("Files/FusionFix/GTAIV.EFLC.FusionFix.asi", "old-flat");
        _workspace.WriteFile("Files/FusionFix/GTAIV.EFLC.FusionFix.ini", "old-ini");
        settings.FusionFixVersion = "v5.1.2";
        settings.FusionFixVariant = "official";

        string zip = _workspace.Combine("fixtures", "fusionfix.zip");
        AddFusionFixZip(zip, "fresh-nested-asi");
        const string assetUrl = "https://fake.invalid/downloads/GTAIV.EFLC.FusionFix.zip";
        releases.AddRelease(RemoteAssetCatalog.FusionFixLatest, "v5.1.2", ("GTAIV.EFLC.FusionFix.zip", assetUrl));
        releases.AddDownloadSource(assetUrl, zip);

        await service.EnsureFusionFixAsync(FusionFixVariant.Official);

        Assert.Equal(1, releases.DownloadCounts[assetUrl]);
        Assert.False(File.Exists(Path.Combine(oldCache, "GTAIV.EFLC.FusionFix.asi")));
        Assert.Equal("fresh-nested-asi", File.ReadAllText(Path.Combine(oldCache, "plugins", "GTAIV.EFLC.FusionFix.asi")));
    }

    [Fact]
    public async Task EnsureUltimateAsiLoaderAsync_SelectsWin32AssetAndFallsBackToCacheWhenOffline()
    {
        string filesRoot = _workspace.Combine("Files");
        (PackageService service, FakeReleaseService releases, AppSettings settings, SettingsService _) =
            CreateService(filesRoot);
        string zip = _workspace.Combine("fixtures", "ual.zip");
        ZipTestHelper.CreateZip(zip, ("dinput8.dll", "ual-dll"));
        const string selectedUrl = "https://fake.invalid/downloads/Ultimate-ASI-Loader-NoPDB.zip";
        releases.AddRelease(
            RemoteAssetCatalog.UltimateAsiLoaderLatest,
            "v10.1.4",
            ("Ultimate-ASI-Loader-NoPDB.zip", selectedUrl),
            ("Ultimate-ASI-Loader-NoPDB_x64.zip", "https://fake.invalid/downloads/ual64.zip"),
            ("Ultimate-ASI-Loader.zip", "https://fake.invalid/downloads/Ultimate-ASI-Loader.zip"));
        releases.AddDownloadSource(selectedUrl, zip);

        await service.EnsureUltimateAsiLoaderAsync();

        string cacheDll = Path.Combine(filesRoot, "UltimateAsiLoader", "dinput8.dll");
        Assert.Equal("ual-dll", File.ReadAllText(cacheDll));
        Assert.Equal("v10.1.4", settings.UltimateAsiLoaderVersion);

        // Offline update check falls back to the cached loader instead of failing the downgrade.
        releases.SetReleaseError(RemoteAssetCatalog.UltimateAsiLoaderLatest, new HttpRequestException("offline"));
        await service.EnsureUltimateAsiLoaderAsync();
        Assert.Equal("ual-dll", File.ReadAllText(cacheDll));
    }

    [Fact]
    public async Task EnsureFusionFixGfwlPatchAsync_DownloadsOverlayFilesAndTracksVersion()
    {
        string filesRoot = _workspace.Combine("Files");
        (PackageService service, FakeReleaseService releases, AppSettings settings, SettingsService _) =
            CreateService(filesRoot);
        string zip = _workspace.Combine("fixtures", "gfwlpatch.zip");
        ZipTestHelper.CreateZip(
            zip,
            ("update/GTAIV.EFLC.FusionFix/IV/!GTAIV.GFWLPatch.img", "iv-patch"),
            ("update/GTAIV.EFLC.FusionFix/TBoGT/!TBOGT.GFWLPatch.img", "tbogt-patch"),
            ("update/GTAIV.EFLC.FusionFix/TLAD/!TLAD.GFWLPatch.img", "tlad-patch"));
        const string assetUrl = "https://fake.invalid/downloads/GTAIV.EFLC.FusionFix-GFWL.zip";
        releases.AddRelease(
            RemoteAssetCatalog.FusionFixGfwlPatchLatest,
            "v3.5.1-patch",
            ("GTAIV.EFLC.FusionFix-GFWL.zip", assetUrl));
        releases.AddDownloadSource(assetUrl, zip);

        await service.EnsureFusionFixGfwlPatchAsync();

        string cache = Path.Combine(filesRoot, "FusionFixGfwlPatch", "update", "GTAIV.EFLC.FusionFix");
        Assert.Equal("iv-patch", File.ReadAllText(Path.Combine(cache, "IV", "!GTAIV.GFWLPatch.img")));
        Assert.Equal("tbogt-patch", File.ReadAllText(Path.Combine(cache, "TBoGT", "!TBOGT.GFWLPatch.img")));
        Assert.Equal("tlad-patch", File.ReadAllText(Path.Combine(cache, "TLAD", "!TLAD.GFWLPatch.img")));
        Assert.Equal("v3.5.1-patch", settings.FusionFixGfwlPatchVersion);
        Assert.Equal(1, releases.DownloadCounts[assetUrl]);

        await service.EnsureFusionFixGfwlPatchAsync();
        Assert.Equal(1, releases.DownloadCounts[assetUrl]);
    }

    [Fact]
    public async Task EnsureRedistAsync_DownloadsWhenCacheIncomplete()
    {
        string filesRoot = _workspace.Combine("Files");
        (PackageService service, FakeReleaseService releases, AppSettings _, SettingsService _) =
            CreateService(filesRoot);
        string zip = _workspace.Combine("fixtures", "Redist.zip");
        ZipTestHelper.CreateZip(zip, ("vcredist_x86.exe", "vc"), ("gfwlivesetup.exe", "gfwl"));
        const string assetUrl = "https://fake.invalid/downloads/Redist.zip";
        releases.AddRelease(RemoteAssetCatalog.FullDowngradeAssetsBase, "Base", ("Redist.zip", assetUrl));
        releases.AddDownloadSource(assetUrl, zip);

        await service.EnsureRedistAsync();

        Assert.Equal("vc", File.ReadAllText(Path.Combine(filesRoot, "Redist", "vcredist_x86.exe")));
        Assert.Equal("gfwl", File.ReadAllText(Path.Combine(filesRoot, "Redist", "gfwlivesetup.exe")));
        await service.EnsureRedistAsync();
        Assert.Equal(1, releases.DownloadCounts[assetUrl]);
    }

    [Fact]
    public void Constructor_CleansStaleStagingOldAndTemporaryFilesFromFailedRuns()
    {
        string filesRoot = _workspace.Combine("Files");
        _workspace.WriteFile("Files/FusionFix.staging-abandoned/file.txt", "stale");
        _workspace.WriteFile("Files/Redist.old-abandoned/file.txt", "stale");
        _workspace.WriteFile("Files/sub/.download.zip.abc.tmp", "partial");
        _workspace.WriteFile("Files/user.tmp", "keep");

        CreateService(filesRoot);

        Assert.False(Directory.Exists(Path.Combine(filesRoot, "FusionFix.staging-abandoned")));
        Assert.False(Directory.Exists(Path.Combine(filesRoot, "Redist.old-abandoned")));
        Assert.False(File.Exists(Path.Combine(filesRoot, "sub", ".download.zip.abc.tmp")));
        Assert.True(File.Exists(Path.Combine(filesRoot, "user.tmp")));
    }
}
