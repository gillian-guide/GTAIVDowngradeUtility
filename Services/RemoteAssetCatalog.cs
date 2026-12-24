namespace GTAIVDowngradeUtilityWPF.Services;

/// <summary>
/// Remote repositories and the asset names the downloader expects. Keep release URLs and asset
/// names here so a changed upstream layout is a one-line fix and is easy to test.
/// </summary>
public static class RemoteAssetCatalog
{
    public const string FullDowngradeAssetsBase =
        "https://api.github.com/repos/gillian-guide/GTAIVFullDowngradeAssets/releases/tags/Base";

    public const string UltimateAsiLoaderLatest =
        "https://api.github.com/repos/ThirteenAG/Ultimate-ASI-Loader/releases/latest";

    public const string FusionFixLatest =
        "https://api.github.com/repos/ThirteenAG/GTAIV.EFLC.FusionFix/releases/latest";

    public const string FusionFixGfwlPatchLatest =
        "https://api.github.com/repos/gillian-guide/GTAIV.EFLC.FusionFix-GFWL/releases/latest";

    public const string FusionFixGfwlMinLatest =
        "https://api.github.com/repos/gillian-guide/GTAIV.EFLC.FusionFix-GFWLMin/releases/latest";

    public const string OpenPreCeLatest =
        "https://api.github.com/repos/gillian-guide/IV.EFLC.OpenPreCEPatch/releases/latest";

    public const string XlivelessAddonLatest =
        "https://api.github.com/repos/gillian-guide/XLivelessAddon/releases/latest";

    public const string RadioRestorationLatestPage =
        "https://github.com/Tomasak/GTA-Downgraders/releases/tag/iv-latest";

    public const string RadioDowngradeMegaFolder =
        "https://mega.nz/folder/Fn0Q3LhY#_0t1VZQFuQX22lMxRZNB1A/file/cnsk2bgb";

    public const string RadioDowngradeMegaWithNewVladivostok =
        "https://mega.nz/folder/Fn0Q3LhY#_0t1VZQFuQX22lMxRZNB1A/file/kvkmlRRY";

    public const string RadioDowngradeMegaOnlyOldVladivostok =
        "https://mega.nz/folder/Fn0Q3LhY#_0t1VZQFuQX22lMxRZNB1A/file/hj8WGZIT";

    public static readonly string[] BaseAssetsNames = ["BaseAssets.zip"];

    public static readonly string[] RedistNames = ["Redist.zip"];

    public static readonly string[] FullFiles1080Names = ["1080FullFiles.zip"];

    public static readonly string[] FullFiles1070Names = ["1070FullFiles.zip"];

    public static readonly string[] ShaderFixesNames = ["ShaderFixes.zip"];

    public static readonly string[] ZMenuNames = ["GTRF-ZMenu.zip"];

    public static readonly string[] UltimateAsiLoaderNames =
    [
        "Ultimate-ASI-Loader-NoPDB.zip",
        "Ultimate-ASI-Loader.zip"
    ];

    public static readonly string[] FusionFixOfficialNames = ["GTAIV.EFLC.FusionFix.zip"];

    public static readonly string[] FusionFixGfwlPatchNames = ["GTAIV.EFLC.FusionFix-GFWL.zip"];

    public static readonly string[] FusionFixGfwlMinNames = ["GTAIV.EFLC.FusionFix-GFWLMin.zip"];

    public static readonly string[] OpenPreCeNames = ["IV.EFLC.OpenPreCEPatch.zip"];

    public static readonly string[] XlivelessAddonNames = ["XLivelessAddon.zip"];

    /// <summary>
    /// Win32 Ultimate ASI Loader archives only; x64 builds cannot load in 32-bit GTA IV.
    /// </summary>
    public static bool IsWin32UltimateAsiLoaderAsset(Services.Network.GitHubAsset asset)
    {
        string? name = asset.Name;
        return name is not null &&
               name.StartsWith("Ultimate-ASI-Loader", StringComparison.OrdinalIgnoreCase) &&
               name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) &&
               !name.Contains("x64", StringComparison.OrdinalIgnoreCase);
    }
}
