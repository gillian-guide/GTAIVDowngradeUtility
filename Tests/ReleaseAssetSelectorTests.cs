using GTAIVDowngradeUtilityWPF.Services;
using GTAIVDowngradeUtilityWPF.Services.Network;

namespace GTAIVDowngradeUtilityWPF.Tests;

public sealed class ReleaseAssetSelectorTests
{
    private static GitHubRelease Release(string tag, params string[] assetNames) => new()
    {
        TagName = tag,
        Assets = assetNames.Select((name, index) => new GitHubAsset
        {
            Name = name,
            BrowserDownloadUrl = $"https://example.invalid/{index}/{name}"
        }).ToList()
    };

    [Fact]
    public void SelectAsset_UsesExactNameRegardlessOfOrder()
    {
        GitHubRelease release = Release(
            "v10.1.4",
            "Ultimate-ASI-Loader-NoPDB.zip",
            "Ultimate-ASI-Loader-NoPDB_x64.zip",
            "Ultimate-ASI-Loader.zip",
            "Ultimate-ASI-Loader_x64.zip");

        GitHubAsset selected = ReleaseAssetSelector.SelectAsset(
            release, "Ultimate ASI Loader", RemoteAssetCatalog.UltimateAsiLoaderNames);

        Assert.Equal("Ultimate-ASI-Loader-NoPDB.zip", selected.Name);
        Assert.Equal("https://example.invalid/0/Ultimate-ASI-Loader-NoPDB.zip", selected.BrowserDownloadUrl);
    }

    [Fact]
    public void SelectAsset_FallsBackToWin32ArchiveButNeverX64()
    {
        GitHubRelease release = Release(
            "v11.0.0",
            "Ultimate-ASI-Loader_x64.zip",
            "Ultimate-ASI-Loader-NoPDB_x64.zip",
            "Ultimate-ASI-Loader-v11.zip");

        GitHubAsset selected = ReleaseAssetSelector.SelectAsset(
            release,
            "Ultimate ASI Loader",
            RemoteAssetCatalog.UltimateAsiLoaderNames,
            RemoteAssetCatalog.IsWin32UltimateAsiLoaderAsset);

        Assert.Equal("Ultimate-ASI-Loader-v11.zip", selected.Name);
    }

    [Fact]
    public void SelectAsset_ThrowsWhenOnlyX64AssetsExist()
    {
        GitHubRelease release = Release(
            "v11.0.0",
            "Ultimate-ASI-Loader_x64.zip",
            "Ultimate-ASI-Loader-NoPDB_x64.zip");

        Assert.Throws<ReleaseAssetMissingException>(() => ReleaseAssetSelector.SelectAsset(
            release,
            "Ultimate ASI Loader",
            RemoteAssetCatalog.UltimateAsiLoaderNames,
            RemoteAssetCatalog.IsWin32UltimateAsiLoaderAsset));
    }

    [Fact]
    public void SelectAsset_IsCaseInsensitive()
    {
        GitHubRelease release = Release("v1", "gtAiv.eflc.fusionfix.ZIP");

        GitHubAsset selected = ReleaseAssetSelector.SelectAsset(
            release, "FusionFix", RemoteAssetCatalog.FusionFixOfficialNames);

        Assert.Equal("gtAiv.eflc.fusionfix.ZIP", selected.Name);
    }

    [Fact]
    public void SelectAsset_FindsFusionFixMainArchiveAmongInstallerAssets()
    {
        GitHubRelease release = Release(
            "v5.1.2",
            "GTAIV.EFLC.FusionFix.zip",
            "GTAIV.EFLC.FusionFixLegacyAddon.zip",
            "GTAIV.EFLC.FusionFixOfflineInstaller.exe",
            "GTAIV.EFLC.FusionFixWebInstaller.exe");

        GitHubAsset selected = ReleaseAssetSelector.SelectAsset(
            release, "FusionFix", RemoteAssetCatalog.FusionFixOfficialNames);

        Assert.Equal("GTAIV.EFLC.FusionFix.zip", selected.Name);
    }

    [Fact]
    public void SelectAsset_FindsEveryBaseReleaseAssetByName()
    {
        GitHubRelease release = Release(
            "Base",
            "1070FullFiles.zip",
            "1080FullFiles.zip",
            "BaseAssets.zip",
            "GTRF-ZMenu.zip",
            "Redist.zip",
            "ShaderFixes.zip");

        Assert.Equal("1070FullFiles.zip", ReleaseAssetSelector.SelectAsset(release, "1070", RemoteAssetCatalog.FullFiles1070Names).Name);
        Assert.Equal("1080FullFiles.zip", ReleaseAssetSelector.SelectAsset(release, "1080", RemoteAssetCatalog.FullFiles1080Names).Name);
        Assert.Equal("BaseAssets.zip", ReleaseAssetSelector.SelectAsset(release, "base", RemoteAssetCatalog.BaseAssetsNames).Name);
        Assert.Equal("GTRF-ZMenu.zip", ReleaseAssetSelector.SelectAsset(release, "ZMenu", RemoteAssetCatalog.ZMenuNames).Name);
        Assert.Equal("Redist.zip", ReleaseAssetSelector.SelectAsset(release, "redist", RemoteAssetCatalog.RedistNames).Name);
        Assert.Equal("ShaderFixes.zip", ReleaseAssetSelector.SelectAsset(release, "shader", RemoteAssetCatalog.ShaderFixesNames).Name);
    }

    [Fact]
    public void SelectAsset_ThrowsHelpfulErrorWhenMissing()
    {
        GitHubRelease release = Release("v1", "SomethingElse.zip", "Readme.txt");

        ReleaseAssetMissingException error = Assert.Throws<ReleaseAssetMissingException>(() =>
            ReleaseAssetSelector.SelectAsset(release, "FusionFix", RemoteAssetCatalog.FusionFixOfficialNames));

        Assert.Contains("FusionFix", error.Message);
        Assert.Contains("GTAIV.EFLC.FusionFix.zip", error.Message);
        Assert.Contains("SomethingElse.zip", error.Message);
    }

    [Fact]
    public void SelectAsset_ThrowsWhenReleaseHasNoAssets()
    {
        var release = new GitHubRelease { TagName = "empty" };

        Assert.Throws<ReleaseAssetMissingException>(() =>
            ReleaseAssetSelector.SelectAsset(release, "base", RemoteAssetCatalog.BaseAssetsNames));
    }
}
