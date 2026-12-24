using GTAIVDowngradeUtilityWPF.Models;
using GTAIVDowngradeUtilityWPF.Services;
using GTAIVDowngradeUtilityWPF.Services.Radio;

namespace GTAIVDowngradeUtilityWPF.Tests;

public sealed class DowngradeServiceTests : IDisposable
{
    private readonly TempWorkspace _workspace = new();

    public void Dispose() => _workspace.Dispose();

    private sealed class TestEnvironment
    {
        public required string FilesRoot { get; init; }
        public required string GameDirectory { get; init; }
        public required FakeReleaseService Releases { get; init; }
        public required AppSettings Settings { get; init; }
        public required SettingsService SettingsService { get; init; }
        public required PackageService Packages { get; init; }
        public required FakeRedistributableService Redist { get; init; }
        public required FakeDialogs Dialogs { get; init; }
        public required FakeProcessRunner ProcessRunner { get; init; }

        public DowngradeService CreateService() => new(
            Dialogs,
            Packages,
            Redist,
            new NativeRadioInstaller(ProcessRunner));
    }

    private TestEnvironment CreateEnvironment(bool includeFusionFixCache = true)
    {
        string filesRoot = _workspace.Combine("Files");
        string gameDirectory = _workspace.Combine("game");
        Directory.CreateDirectory(gameDirectory);

        // Base assets that would normally come from BaseAssets.zip / the release pack.
        string[] baseFiles =
        [
            "1080/GTAIV.exe",
            "1070/GTAIV.exe",
            "Shared/PlayGTAIV.exe",
            "Shared/binkw32.dll",
            "ZolikaPatch/ZolikaPatch.asi",
            "ZolikaPatch/ZolikaPatch.ini",
            "ZolikaPatch/SteamAchievements.asi",
            "XLivelessAddon/XLivelessAddon.asi",
            "GFWL/Shared/GFWLProtectionDisabler2019.asi",
            "GFWL/1080/GTAIV.exe.cat",
            "GFWL/1070/GTAIV.exe.cat"
        ];
        foreach (string file in baseFiles)
            Write(filesRoot, file, file.EndsWith("GTAIV.exe", StringComparison.Ordinal) ? Path.GetFileName(Path.GetDirectoryName(file)) + "-exe" : "base-" + Path.GetFileName(file));

        Write(filesRoot, "Shared/play.dll", "shared-play");
        Write(filesRoot, "Shared/common/text/american.gxt", "shared-gxt");
        Write(filesRoot, "Shared/dinput8.dll", "stale-shared-loader");
        Write(filesRoot, "Shared/xlive.dll", "stale-shared-loader");

        Write(filesRoot, "UltimateAsiLoader/dinput8.dll", "new-ual");
        Write(filesRoot, "OpenPreCEPatch/IV.EFLC.OpenPreCEPatch.asi", "opcep-asi");
        Write(filesRoot, "OpenPreCEPatch/IV.EFLC.OpenPreCEPatch.ini", "opcep-ini");
        Write(filesRoot, "OpenPreCEPatch/XLivelessAddon.asi", "bundled-xl-asi");
        Write(filesRoot, "OpenPreCEPatch/XLivelessAddon.ini", "bundled-xl-ini");
        Write(filesRoot, "XLivelessAddonFork/XLivelessAddon.asi", "standalone-xl-asi");
        Write(filesRoot, "XLivelessAddonFork/XLivelessAddon.ini", "standalone-xl-ini");
        Write(filesRoot, "FusionFixGfwlPatch/update/GTAIV.EFLC.FusionFix/IV/!GTAIV.GFWLPatch.img", "gfwl-iv-patch");
        Write(filesRoot, "FusionFixGfwlPatch/update/GTAIV.EFLC.FusionFix/TBoGT/!TBOGT.GFWLPatch.img", "gfwl-tbogt-patch");
        Write(filesRoot, "FusionFixGfwlPatch/update/GTAIV.EFLC.FusionFix/TLAD/!TLAD.GFWLPatch.img", "gfwl-tlad-patch");

        if (includeFusionFixCache)
        {
            Write(filesRoot, "FusionFix/plugins/GTAIV.EFLC.FusionFix.asi", "ff-asi");
            Write(filesRoot, "FusionFix/plugins/GTAIV.EFLC.FusionFix.ini", "ff-ini");
            Write(filesRoot, "FusionFix/update/common/shaders/rmptfx_default.fxc", "ff-shader");
            Write(filesRoot, "FusionFix/d3d9.dll", "ff-d3d9");
            Write(filesRoot, "FusionFix/vulkan.dll", "ff-vulkan");
            Write(filesRoot, "FusionFix.layout-v2", "layout");
        }

        var settings = new AppSettings
        {
            UltimateAsiLoaderVersion = "v10.1.4",
            FusionFixVersion = "v5.1.2",
            FusionFixVariant = "official",
            FusionFixGfwlPatchVersion = "v3.5.1-patch",
            OpenPreCeVersion = "v1.2.1",
            XlivelessAddonVersion = "v2.2"
        };
        var settingsService = new SettingsService(_workspace.Combine("settings.json"));
        settingsService.Save(settings);

        var releases = new FakeReleaseService();
        releases.AddRelease(
            RemoteAssetCatalog.UltimateAsiLoaderLatest,
            "v10.1.4",
            ("Ultimate-ASI-Loader-NoPDB.zip", "https://fake.invalid/ual.zip"));
        releases.AddRelease(
            RemoteAssetCatalog.OpenPreCeLatest,
            "v1.2.1",
            ("IV.EFLC.OpenPreCEPatch.zip", "https://fake.invalid/opcep.zip"));
        releases.AddRelease(
            RemoteAssetCatalog.XlivelessAddonLatest,
            "v2.2",
            ("XLivelessAddon.zip", "https://fake.invalid/xl.zip"));
        releases.AddRelease(
            RemoteAssetCatalog.FusionFixLatest,
            "v5.1.2",
            ("GTAIV.EFLC.FusionFix.zip", "https://fake.invalid/ff.zip"));
        releases.AddRelease(
            RemoteAssetCatalog.FusionFixGfwlPatchLatest,
            "v3.5.1-patch",
            ("GTAIV.EFLC.FusionFix-GFWL.zip", "https://fake.invalid/gfwlpatch.zip"));

        var packages = new PackageService(filesRoot, releases, settingsService, settings);
        var redist = new FakeRedistributableService { VcInstalled = true, GfwlInstalled = true };
        var dialogs = new FakeDialogs();
        var processRunner = new FakeProcessRunner();

        Write(gameDirectory, "GTAIV.exe", "old-exe");
        Write(gameDirectory, "OldMod.asi", "old-asi");
        Write(gameDirectory, "OldMod.ini", "old-ini");
        Write(gameDirectory, "plugins/OldPlugin.asi", "old-plugin");
        Write(gameDirectory, "launc.dll", "old-launcher");
        Write(gameDirectory, "dsound.dll", "old-dsound");
        Write(gameDirectory, "backup/old-backup.txt", "backup");

        return new TestEnvironment
        {
            FilesRoot = filesRoot,
            GameDirectory = gameDirectory,
            Releases = releases,
            Settings = settings,
            SettingsService = settingsService,
            Packages = packages,
            Redist = redist,
            Dialogs = dialogs,
            ProcessRunner = processRunner
        };
    }

    private static void Write(string root, string relativePath, string content)
    {
        string path = Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar));
        string? directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);
        File.WriteAllText(path, content);
    }

    [Fact]
    public async Task SingleplayerDefault_InstallsOpenPreCeWithXlivelessCompanionAndOfficialFusionFix()
    {
        TestEnvironment env = CreateEnvironment();
        DowngradeOptions options = DowngradeOptionRules.DefaultsFor(DowngradeMode.Singleplayer);

        DowngradeOutcome outcome = await env.CreateService().RunAsync(options, env.GameDirectory);

        Assert.Equal(DowngradeOutcome.Completed, outcome);
        Assert.Empty(env.Dialogs.ConfirmMessages);
        Assert.Empty(env.Dialogs.InfoMessages);

        string gameDir = env.GameDirectory;
        Assert.Equal("1080-exe", File.ReadAllText(Path.Combine(gameDir, "GTAIV.exe")));
        Assert.Equal("new-ual", File.ReadAllText(Path.Combine(gameDir, "xlive.dll")));
        Assert.False(File.Exists(Path.Combine(gameDir, "dinput8.dll")));

        string plugins = Path.Combine(gameDir, "plugins");
        Assert.Equal("opcep-asi", File.ReadAllText(Path.Combine(plugins, "IV.EFLC.OpenPreCEPatch.asi")));
        Assert.Equal("opcep-ini", File.ReadAllText(Path.Combine(plugins, "IV.EFLC.OpenPreCEPatch.ini")));
        Assert.Equal("bundled-xl-asi", File.ReadAllText(Path.Combine(plugins, "XLivelessAddon.asi")));
        Assert.Equal("bundled-xl-ini", File.ReadAllText(Path.Combine(plugins, "XLivelessAddon.ini")));
        Assert.False(File.Exists(Path.Combine(gameDir, "IV.EFLC.OpenPreCEPatch.asi")));
        Assert.False(File.Exists(Path.Combine(gameDir, "IV.EFLC.OpenPreCEPatch.ini")));
        Assert.False(File.Exists(Path.Combine(gameDir, "XLivelessAddon.asi")));
        Assert.False(File.Exists(Path.Combine(gameDir, "XLivelessAddon.ini")));
        Assert.False(File.Exists(Path.Combine(gameDir, "ZolikaPatch.asi")));
        Assert.False(File.Exists(Path.Combine(gameDir, "ZolikaPatch.ini")));
        Assert.False(File.Exists(Path.Combine(plugins, "ZolikaPatch.asi")));
        Assert.False(File.Exists(Path.Combine(plugins, "ZolikaPatch.ini")));
        Assert.False(File.Exists(Path.Combine(plugins, "SteamAchievements.asi")));
        Assert.False(File.Exists(Path.Combine(gameDir, "SteamAchievements.asi")));

        Assert.Equal("ff-asi", File.ReadAllText(Path.Combine(plugins, "GTAIV.EFLC.FusionFix.asi")));
        Assert.Equal("ff-ini", File.ReadAllText(Path.Combine(plugins, "GTAIV.EFLC.FusionFix.ini")));
        Assert.Equal("ff-shader", File.ReadAllText(Path.Combine(gameDir, "update", "common", "shaders", "rmptfx_default.fxc")));
        Assert.Equal("ff-d3d9", File.ReadAllText(Path.Combine(gameDir, "d3d9.dll")));
        Assert.Equal("ff-vulkan", File.ReadAllText(Path.Combine(gameDir, "vulkan.dll")));
        Assert.False(File.Exists(Path.Combine(gameDir, "GTAIV.EFLC.FusionFix.asi")));

        Assert.Equal("shared-play", File.ReadAllText(Path.Combine(gameDir, "play.dll")));
        Assert.Equal("shared-gxt", File.ReadAllText(Path.Combine(gameDir, "common", "text", "american.gxt")));
        Assert.Equal("backup", File.ReadAllText(Path.Combine(gameDir, "backup", "old-backup.txt")));

        Assert.False(File.Exists(Path.Combine(gameDir, "OldMod.asi")));
        Assert.False(File.Exists(Path.Combine(gameDir, "OldMod.ini")));
        Assert.False(Directory.Exists(Path.Combine(gameDir, "plugins", "OldPlugin.asi")));
        Assert.False(File.Exists(Path.Combine(gameDir, "plugins", "OldPlugin.asi")));
        Assert.False(File.Exists(Path.Combine(gameDir, "launc.dll")));
        Assert.False(File.Exists(Path.Combine(gameDir, "dsound.dll")));
        Assert.Empty(env.Releases.DownloadCounts);
        Assert.Empty(env.Redist.Installed);
    }

    [Fact]
    public async Task Singleplayer_StandaloneXlivelessAddon_InstallsWithoutOpenPreCeOrFullDowngrade()
    {
        TestEnvironment env = CreateEnvironment();
        DowngradeOptions options = DowngradeOptionRules.WithOpenPreCe(
            DowngradeOptionRules.DefaultsFor(DowngradeMode.Singleplayer), false);
        Assert.False(options.FullDowngrade);
        Assert.False(options.InstallOpenPreCe);
        Assert.True(options.InstallXLiveless);

        DowngradeOutcome outcome = await env.CreateService().RunAsync(options, env.GameDirectory);

        Assert.Equal(DowngradeOutcome.Completed, outcome);
        string gameDir = env.GameDirectory;
        string plugins = Path.Combine(gameDir, "plugins");
        Assert.False(File.Exists(Path.Combine(gameDir, "IV.EFLC.OpenPreCEPatch.asi")));
        Assert.False(File.Exists(Path.Combine(gameDir, "IV.EFLC.OpenPreCEPatch.ini")));
        Assert.False(File.Exists(Path.Combine(plugins, "IV.EFLC.OpenPreCEPatch.asi")));
        Assert.False(File.Exists(Path.Combine(plugins, "IV.EFLC.OpenPreCEPatch.ini")));
        Assert.Equal("standalone-xl-asi", File.ReadAllText(Path.Combine(plugins, "XLivelessAddon.asi")));
        Assert.Equal("standalone-xl-ini", File.ReadAllText(Path.Combine(plugins, "XLivelessAddon.ini")));
        Assert.False(File.Exists(Path.Combine(gameDir, "XLivelessAddon.asi")));
        Assert.False(File.Exists(Path.Combine(gameDir, "XLivelessAddon.ini")));
        Assert.Equal("ff-asi", File.ReadAllText(Path.Combine(plugins, "GTAIV.EFLC.FusionFix.asi")));
        Assert.Equal("new-ual", File.ReadAllText(Path.Combine(gameDir, "xlive.dll")));
        Assert.False(File.Exists(Path.Combine(gameDir, "OldMod.asi")));
        Assert.Empty(env.Releases.DownloadCounts);
    }

    [Fact]
    public async Task Singleplayer_Gfwl_InstallsXlivelessAddonAlongsideGfwlCompatibility()
    {
        TestEnvironment env = CreateEnvironment();
        DowngradeOptions options = DowngradeOptionRules.WithGfwlCompatibility(
            DowngradeOptionRules.DefaultsFor(DowngradeMode.Singleplayer), true);
        Assert.True(options.IsGfwl);
        Assert.True(options.InstallOpenPreCe);
        Assert.True(options.InstallXLiveless);
        Assert.True(options.InstallFusionFix);

        DowngradeOutcome outcome = await env.CreateService().RunAsync(options, env.GameDirectory);

        Assert.Equal(DowngradeOutcome.Completed, outcome);
        string gameDir = env.GameDirectory;
        string plugins = Path.Combine(gameDir, "plugins");
        Assert.Equal("new-ual", File.ReadAllText(Path.Combine(gameDir, "dinput8.dll")));
        Assert.False(File.Exists(Path.Combine(gameDir, "xlive.dll")));
        Assert.Equal("opcep-asi", File.ReadAllText(Path.Combine(plugins, "IV.EFLC.OpenPreCEPatch.asi")));
        Assert.Equal("opcep-ini", File.ReadAllText(Path.Combine(plugins, "IV.EFLC.OpenPreCEPatch.ini")));
        Assert.Equal("bundled-xl-asi", File.ReadAllText(Path.Combine(plugins, "XLivelessAddon.asi")));
        Assert.Equal("bundled-xl-ini", File.ReadAllText(Path.Combine(plugins, "XLivelessAddon.ini")));
        Assert.False(File.Exists(Path.Combine(gameDir, "IV.EFLC.OpenPreCEPatch.asi")));
        Assert.False(File.Exists(Path.Combine(gameDir, "XLivelessAddon.asi")));
        Assert.True(File.Exists(Path.Combine(gameDir, "GTAIV.exe.cat")));
        Assert.True(File.Exists(Path.Combine(plugins, "GFWLProtectionDisabler2019.asi")));
        Assert.False(File.Exists(Path.Combine(gameDir, "GFWLProtectionDisabler2019.asi")));
        Assert.Equal("ff-asi", File.ReadAllText(Path.Combine(plugins, "GTAIV.EFLC.FusionFix.asi")));
        Assert.False(File.Exists(Path.Combine(gameDir, "OldMod.asi")));
        Assert.Empty(env.Releases.DownloadCounts);
    }

    [Fact]
    public async Task RunAsync_NetworkFailureWhilePreparingPackages_DoesNotTouchGameFiles()
    {
        TestEnvironment env = CreateEnvironment();
        Directory.Delete(Path.Combine(env.FilesRoot, "UltimateAsiLoader"), recursive: true);
        env.Settings.UltimateAsiLoaderVersion = string.Empty;
        env.Releases.SetReleaseError(RemoteAssetCatalog.UltimateAsiLoaderLatest, new HttpRequestException("offline"));

        await Assert.ThrowsAsync<HttpRequestException>(() => env.CreateService().RunAsync(
            DowngradeOptionRules.DefaultsFor(DowngradeMode.Singleplayer), env.GameDirectory));

        string gameDir = env.GameDirectory;
        Assert.Equal("old-exe", File.ReadAllText(Path.Combine(gameDir, "GTAIV.exe")));
        Assert.True(File.Exists(Path.Combine(gameDir, "OldMod.asi")));
        Assert.True(File.Exists(Path.Combine(gameDir, "OldMod.ini")));
        Assert.True(File.Exists(Path.Combine(gameDir, "launc.dll")));
        Assert.True(Directory.Exists(Path.Combine(gameDir, "plugins")));
    }

    [Fact]
    public async Task LegacyRadioDowngrade_IsAppliedNativelyDuringDowngradeWithoutLaunchingBatch()
    {
        TestEnvironment env = CreateEnvironment();
        string radioSource = Path.Combine(env.FilesRoot, "RadioDowngrade");
        Write(radioSource, "install.bat",
            "@echo off\n" +
            "jptch patch.bin target.bin patched.rpf\n" +
            "rename target.bin target.rpf\n" +
            "del obsolete.tmp\n");
        Write(radioSource, "jptch.exe", "fake-jptch");
        Write(radioSource, "patch.bin", "patch");
        Write(radioSource, "target.bin", "target-rpf");
        Write(radioSource, "obsolete.tmp", "remove");
        Directory.CreateDirectory(Path.Combine(radioSource, "pc"));
        Directory.CreateDirectory(Path.Combine(radioSource, "common"));
        Directory.CreateDirectory(Path.Combine(radioSource, "tlad"));
        Directory.CreateDirectory(Path.Combine(radioSource, "tbogt"));
        Write(env.GameDirectory, "old-radio.rpf", "old-radio");

        DowngradeOptions options = DowngradeOptionRules.WithFusionFix(
            DowngradeOptionRules.DefaultsFor(DowngradeMode.Singleplayer) with { DowngradeRadio = true },
            false);
        Assert.True(options.DowngradeRadio);
        Assert.False(options.InstallFusionFix);

        DowngradeOutcome outcome = await env.CreateService().RunAsync(options, env.GameDirectory);

        Assert.Equal(DowngradeOutcome.Completed, outcome);
        Assert.Empty(env.Dialogs.ConfirmMessages);
        Assert.Single(env.ProcessRunner.Calls);
        (string fileName, IReadOnlyList<string> arguments, string workingDirectory) = env.ProcessRunner.Calls[0];
        Assert.Equal(Path.Combine(env.GameDirectory, "jptch.exe"), fileName);
        Assert.Equal(["patch.bin", "target.bin", "patched.rpf"], arguments);
        Assert.Equal(env.GameDirectory, workingDirectory);

        Assert.False(File.Exists(Path.Combine(env.GameDirectory, "target.bin")));
        Assert.Equal("target-rpf", File.ReadAllText(Path.Combine(env.GameDirectory, "target.rpf")));
        Assert.False(File.Exists(Path.Combine(env.GameDirectory, "obsolete.tmp")));
        Assert.Equal("opcep-asi", File.ReadAllText(Path.Combine(env.GameDirectory, "plugins", "IV.EFLC.OpenPreCEPatch.asi")));
        Assert.False(File.Exists(Path.Combine(env.GameDirectory, "IV.EFLC.OpenPreCEPatch.asi")));
        Assert.False(File.Exists(Path.Combine(env.GameDirectory, "install.bat")));
        Assert.False(File.Exists(Path.Combine(env.GameDirectory, "jptch.exe")));
        Assert.False(File.Exists(Path.Combine(env.GameDirectory, "OldMod.asi")));
    }

    [Fact]
    public async Task RadioDowngrade_CancelledPrompt_ReturnsCancelledWithoutTouchingGame()
    {
        TestEnvironment env = CreateEnvironment();
        env.Dialogs.ConfirmAnswers.Enqueue(false);
        DowngradeOptions options = DowngradeOptionRules.DefaultsFor(DowngradeMode.Singleplayer) with
        {
            DowngradeRadio = true
        };

        DowngradeOutcome outcome = await env.CreateService().RunAsync(options, env.GameDirectory);

        Assert.Equal(DowngradeOutcome.Cancelled, outcome);
        Assert.Single(env.Dialogs.ConfirmMessages);
        Assert.Equal("old-exe", File.ReadAllText(Path.Combine(env.GameDirectory, "GTAIV.exe")));
        Assert.True(File.Exists(Path.Combine(env.GameDirectory, "OldMod.asi")));
        Assert.Empty(env.Releases.DownloadCounts);
    }

    [Fact]
    public async Task MultiplayerDefault_InstallsEveryAsiPluginUnderPluginsDirectory()
    {
        TestEnvironment env = CreateEnvironment();
        Write(env.FilesRoot, "ZMenu/ZMenuIV.asi", "zmenu-asi");
        Write(env.FilesRoot, "ZMenu/GFWLProtectionDisabler2019.asi", "zmenu-gfwl-asi");
        Write(env.FilesRoot, "ZMenu/bass.dll", "zmenu-bass");
        Write(env.FilesRoot, "ZMenu/objects.ini", "zmenu-objects");
        Write(env.FilesRoot, "ZMenu/dinput8.dll", "zmenu-old-loader");
        Write(env.FilesRoot, "ZMenu/ZMenuAssets/test.txt", "zmenu-asset");

        DowngradeOutcome outcome = await env.CreateService().RunAsync(
            DowngradeOptionRules.DefaultsFor(DowngradeMode.Multiplayer), env.GameDirectory);

        Assert.Equal(DowngradeOutcome.Completed, outcome);
        string gameDir = env.GameDirectory;
        string plugins = Path.Combine(gameDir, "plugins");

        Assert.Equal("new-ual", File.ReadAllText(Path.Combine(gameDir, "dinput8.dll")));
        Assert.False(File.Exists(Path.Combine(gameDir, "xlive.dll")));
        Assert.Equal("base-ZolikaPatch.asi", File.ReadAllText(Path.Combine(plugins, "ZolikaPatch.asi")));
        Assert.False(File.Exists(Path.Combine(gameDir, "ZolikaPatch.asi")));
        var zolikaIni = new IniEditorService(Path.Combine(plugins, "ZolikaPatch.ini"));
        Assert.Equal("1", zolikaIni.ReadValue("Options", "BetterMPSync"));
        Assert.Equal("0", zolikaIni.ReadValue("Options", "SkipIntro"));

        Assert.Equal("ff-asi", File.ReadAllText(Path.Combine(plugins, "GTAIV.EFLC.FusionFix.asi")));
        Assert.Equal("ff-ini", File.ReadAllText(Path.Combine(plugins, "GTAIV.EFLC.FusionFix.ini")));
        Assert.False(File.Exists(Path.Combine(gameDir, "GTAIV.EFLC.FusionFix.asi")));
        Assert.Equal("ff-shader", File.ReadAllText(
            Path.Combine(gameDir, "update", "common", "shaders", "rmptfx_default.fxc")));
        Assert.Equal("gfwl-iv-patch", File.ReadAllText(
            Path.Combine(gameDir, "update", "GTAIV.EFLC.FusionFix", "IV", "!GTAIV.GFWLPatch.img")));
        Assert.Equal("gfwl-tbogt-patch", File.ReadAllText(
            Path.Combine(gameDir, "update", "GTAIV.EFLC.FusionFix", "TBoGT", "!TBOGT.GFWLPatch.img")));
        Assert.Equal("gfwl-tlad-patch", File.ReadAllText(
            Path.Combine(gameDir, "update", "GTAIV.EFLC.FusionFix", "TLAD", "!TLAD.GFWLPatch.img")));

        Assert.Equal("zmenu-asi", File.ReadAllText(Path.Combine(plugins, "ZMenuIV.asi")));
        Assert.Equal("zmenu-gfwl-asi", File.ReadAllText(Path.Combine(plugins, "GFWLProtectionDisabler2019.asi")));
        Assert.False(File.Exists(Path.Combine(gameDir, "ZMenuIV.asi")));
        Assert.False(File.Exists(Path.Combine(gameDir, "GFWLProtectionDisabler2019.asi")));
        Assert.Equal("zmenu-bass", File.ReadAllText(Path.Combine(gameDir, "bass.dll")));
        Assert.Equal("zmenu-objects", File.ReadAllText(Path.Combine(gameDir, "objects.ini")));
        Assert.Equal("zmenu-asset", File.ReadAllText(Path.Combine(gameDir, "ZMenuAssets", "test.txt")));
        Assert.True(File.Exists(Path.Combine(gameDir, "GTAIV.exe.cat")));
        Assert.Empty(env.Releases.DownloadCounts);
        Assert.False(File.Exists(Path.Combine(plugins, "OpenPreCEPatch.asi")));
        Assert.False(File.Exists(Path.Combine(plugins, "SteamAchievements.asi")));
        Assert.DoesNotContain(
            Directory.EnumerateFiles(gameDir, "*.asi", SearchOption.TopDirectoryOnly),
            path => File.Exists(path));
    }

    [Fact]
    public async Task Multiplayer_GfwlMinOptIn_UsesOutdatedForkInsteadOfOfficialAndPatch()
    {
        TestEnvironment env = CreateEnvironment();
        string gfwlMinZip = _workspace.Combine("fixtures", "gfwlmin.zip");
        ZipTestHelper.CreateZip(
            gfwlMinZip,
            ("dinput8.dll", "bundled-loader"),
            ("plugins/GTAIV.EFLC.FusionFix.asi", "ff-gfwlmin-asi"),
            ("plugins/GTAIV.EFLC.FusionFix.ini", "ff-gfwlmin-ini"),
            ("update/update.txt", "ff-update"));
        const string gfwlMinUrl = "https://fake.invalid/gfwlmin.zip";
        env.Releases.AddRelease(
            RemoteAssetCatalog.FusionFixGfwlMinLatest,
            "v3.5.1-2",
            ("GTAIV.EFLC.FusionFix-GFWLMin.zip", gfwlMinUrl));
        env.Releases.AddDownloadSource(gfwlMinUrl, gfwlMinZip);

        DowngradeOptions options = DowngradeOptionRules.WithFusionFixMin(
            DowngradeOptionRules.WithZMenu(DowngradeOptionRules.DefaultsFor(DowngradeMode.Multiplayer), false),
            true);
        DowngradeOutcome outcome = await env.CreateService().RunAsync(options, env.GameDirectory);

        Assert.Equal(DowngradeOutcome.Completed, outcome);
        string gameDir = env.GameDirectory;
        string plugins = Path.Combine(gameDir, "plugins");
        Assert.Equal("ff-gfwlmin-asi", File.ReadAllText(Path.Combine(plugins, "GTAIV.EFLC.FusionFix.asi")));
        Assert.Equal("ff-gfwlmin-ini", File.ReadAllText(Path.Combine(plugins, "GTAIV.EFLC.FusionFix.ini")));
        Assert.False(File.Exists(Path.Combine(gameDir, "update", "GTAIV.EFLC.FusionFix", "IV", "!GTAIV.GFWLPatch.img")));
        Assert.Equal(1, env.Releases.DownloadCounts[gfwlMinUrl]);
    }
}
