namespace GTAIVDowngradeUtilityWPF.Models;

/// <summary>
/// Immutable snapshot of every option that influences a downgrade. UI visibility such as
/// advanced mode is intentionally not part of this type; see <see cref="DowngradeOptionRules"/>.
/// </summary>
public sealed record DowngradeOptions
{
    public DowngradeMode Mode { get; init; } = DowngradeMode.Singleplayer;

    public GameVersion Version { get; init; } = GameVersion.Patch1080;

    public bool FullDowngrade { get; init; }

    public bool DowngradeRadio { get; init; }

    public bool MakeGfwlCompatible { get; init; }

    public MultiplayerTarget MultiplayerTarget { get; init; } = MultiplayerTarget.Gfwl;

    public bool InstallOpenPreCe { get; init; } = true;

    public bool InstallZolikaPatch { get; init; }

    public bool InstallFusionFix { get; init; } = true;

    public bool InstallFusionFixMin { get; init; }

    public bool InstallZMenu { get; init; }

    public bool InstallXLiveless { get; init; } = true;

    public bool IsMultiplayer => Mode == DowngradeMode.Multiplayer;

    public bool IsGtac => IsMultiplayer && MultiplayerTarget is MultiplayerTarget.Gtac or MultiplayerTarget.Both;

    public bool IsGtacOnly => IsMultiplayer && MultiplayerTarget == MultiplayerTarget.Gtac;

    public bool IsGfwl => Mode == DowngradeMode.Singleplayer
        ? MakeGfwlCompatible
        : MultiplayerTarget is MultiplayerTarget.Gfwl or MultiplayerTarget.Both;

    /// <summary>
    /// Official FusionFix archive: always used in singleplayer, and as the base for the GFWL
    /// patch overlay in multiplayer GFWL/Both targets unless the outdated GFWLMin option is chosen.
    /// </summary>
    public bool InstallOfficialFusionFix =>
        InstallFusionFix && (!IsMultiplayer || (IsGfwl && !InstallFusionFixMin));

    /// <summary>
    /// Small GFWL patch archive extracted on top of the official FusionFix install.
    /// </summary>
    public bool InstallGfwlPatch =>
        IsMultiplayer && IsGfwl && InstallFusionFix && !InstallFusionFixMin;

    /// <summary>
    /// Outdated full FusionFix-GFWLMin fork, offered only as an opt-in alternative.
    /// </summary>
    public bool InstallFusionFixMinVariant =>
        IsMultiplayer && IsGfwl && InstallFusionFix && InstallFusionFixMin;

    public bool InstallShaderFixes => IsGtac && InstallFusionFix;

    public bool InstallUltimateAsiLoader =>
        InstallOpenPreCe || InstallZolikaPatch || InstallFusionFix || InstallXLiveless || InstallZMenu;

    public string FusionFixLabel => Mode switch
    {
        DowngradeMode.Singleplayer => "FusionFix",
        DowngradeMode.Multiplayer when MultiplayerTarget == MultiplayerTarget.Gfwl => "FusionFix + GFWL Patch",
        DowngradeMode.Multiplayer when MultiplayerTarget == MultiplayerTarget.Gtac => "Shader Fixes",
        _ => "FusionFix + GFWL Patch & SF"
    };

    public static string VersionLabel(GameVersion version) => version switch
    {
        GameVersion.Patch1070 => "1.0.7.0",
        _ => "1.0.8.0"
    };
}
