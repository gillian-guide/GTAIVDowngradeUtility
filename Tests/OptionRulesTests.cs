using GTAIVDowngradeUtilityWPF.Models;
using GTAIVDowngradeUtilityWPF.Services;

namespace GTAIVDowngradeUtilityWPF.Tests;

public sealed class OptionRulesTests
{
    [Fact]
    public void SingleplayerDefaults_UseOpenPreCeWithItsXlivelessCompanion()
    {
        DowngradeOptions options = DowngradeOptionRules.DefaultsFor(DowngradeMode.Singleplayer);

        Assert.Equal(DowngradeMode.Singleplayer, options.Mode);
        Assert.Equal(GameVersion.Patch1080, options.Version);
        Assert.True(options.InstallOpenPreCe);
        Assert.True(options.InstallXLiveless);
        Assert.True(options.InstallFusionFix);
        Assert.False(options.InstallZolikaPatch);
        Assert.False(options.InstallFusionFixMin);
        Assert.False(options.InstallZMenu);
        Assert.False(options.DowngradeRadio);
        Assert.False(options.FullDowngrade);
        Assert.False(options.IsGfwl);
        Assert.True(options.InstallOfficialFusionFix);
        Assert.True(options.InstallUltimateAsiLoader);
        Assert.Equal("FusionFix", options.FusionFixLabel);
    }

    [Fact]
    public void MultiplayerDefaults_UseZolikaPatchAndDisableSingleplayerOnlyMods()
    {
        DowngradeOptions options = DowngradeOptionRules.DefaultsFor(DowngradeMode.Multiplayer);

        Assert.True(options.IsMultiplayer);
        Assert.Equal(MultiplayerTarget.Gfwl, options.MultiplayerTarget);
        Assert.True(options.InstallZolikaPatch);
        Assert.False(options.InstallOpenPreCe);
        Assert.False(options.InstallXLiveless);
        Assert.True(options.InstallFusionFix);
        Assert.False(options.InstallFusionFixMin);
        Assert.True(options.InstallZMenu);
        Assert.True(options.InstallOfficialFusionFix);
        Assert.True(options.InstallGfwlPatch);
        Assert.False(options.InstallFusionFixMinVariant);
        Assert.False(options.InstallShaderFixes);
        Assert.Equal("FusionFix + GFWL Patch", options.FusionFixLabel);
    }

    [Fact]
    public void Normalize_MultiplayerForcesZolikaAndDropsSingleplayerOnlySelections()
    {
        DowngradeOptions options = DowngradeOptionRules.DefaultsFor(DowngradeMode.Multiplayer) with
        {
            InstallZolikaPatch = false,
            InstallOpenPreCe = true,
            InstallXLiveless = true
        };

        DowngradeOptions normalized = DowngradeOptionRules.Normalize(options);

        Assert.True(normalized.InstallZolikaPatch);
        Assert.False(normalized.InstallOpenPreCe);
        Assert.False(normalized.InstallXLiveless);
    }

    [Fact]
    public void Normalize_IsIdempotent()
    {
        DowngradeOptions[] samples =
        [
            DowngradeOptionRules.DefaultsFor(DowngradeMode.Singleplayer) with
            {
                FullDowngrade = true,
                DowngradeRadio = true,
                InstallOpenPreCe = false,
                InstallXLiveless = false
            },
            DowngradeOptionRules.DefaultsFor(DowngradeMode.Multiplayer) with
            {
                MultiplayerTarget = MultiplayerTarget.Both,
                InstallOpenPreCe = true,
                InstallXLiveless = true
            }
        ];

        foreach (DowngradeOptions sample in samples)
        {
            DowngradeOptions once = DowngradeOptionRules.Normalize(sample);
            Assert.Equal(once, DowngradeOptionRules.Normalize(once));
        }
    }

    [Theory]
    [InlineData(GameVersion.Patch1080)]
    [InlineData(GameVersion.Patch1070)]
    public void SwitchMode_ResetsModeSpecificModsAndKeepsSelectedVersion(GameVersion version)
    {
        DowngradeOptions sp = DowngradeOptionRules.WithVersion(
            DowngradeOptionRules.DefaultsFor(DowngradeMode.Singleplayer), version);

        DowngradeOptions mp = DowngradeOptionRules.SwitchMode(sp, DowngradeMode.Multiplayer);
        Assert.True(mp.IsMultiplayer);
        Assert.Equal(version, mp.Version);
        Assert.True(mp.InstallZolikaPatch);
        Assert.False(mp.InstallOpenPreCe);
        Assert.False(mp.InstallXLiveless);
        Assert.False(mp.InstallFusionFixMin);
        Assert.True(mp.InstallZMenu);
        Assert.Equal(MultiplayerTarget.Gfwl, mp.MultiplayerTarget);

        DowngradeOptions backToSp = DowngradeOptionRules.SwitchMode(mp, DowngradeMode.Singleplayer);
        Assert.False(backToSp.IsMultiplayer);
        Assert.Equal(version, backToSp.Version);
        Assert.True(backToSp.InstallOpenPreCe);
        Assert.True(backToSp.InstallXLiveless);
        Assert.False(backToSp.InstallZolikaPatch);
        Assert.False(backToSp.InstallFusionFixMin);
        Assert.False(backToSp.InstallZMenu);
        Assert.False(backToSp.MakeGfwlCompatible);
    }

    [Fact]
    public void Singleplayer_CanInstallOnlyXlivelessAddonWithoutFullDowngradeOrOpenPreCe()
    {
        DowngradeOptions options = DowngradeOptionRules.DefaultsFor(DowngradeMode.Singleplayer);

        options = DowngradeOptionRules.WithOpenPreCe(options, false);

        Assert.False(options.FullDowngrade);
        Assert.False(options.InstallOpenPreCe);
        Assert.False(options.InstallZolikaPatch);
        Assert.True(options.InstallXLiveless);
        Assert.True(options.InstallFusionFix);
        Assert.True(options.InstallOfficialFusionFix);
        Assert.True(options.InstallUltimateAsiLoader);
    }

    [Fact]
    public void Singleplayer_CanAlsoInstallOnlyXlivelessAddonWithoutFusionFix()
    {
        DowngradeOptions options = DowngradeOptionRules.DefaultsFor(DowngradeMode.Singleplayer);

        options = DowngradeOptionRules.WithOpenPreCe(options, false);
        options = DowngradeOptionRules.WithFusionFix(options, false);

        Assert.False(options.InstallOpenPreCe);
        Assert.False(options.InstallFusionFix);
        Assert.True(options.InstallXLiveless);
        Assert.False(options.IsGfwl);
        Assert.True(options.InstallUltimateAsiLoader);
    }

    [Fact]
    public void Singleplayer_DisablingBothPatchAndXlivelessDisablesFusionFixCompatibilityMode()
    {
        DowngradeOptions options = DowngradeOptionRules.DefaultsFor(DowngradeMode.Singleplayer);
        options = DowngradeOptionRules.WithOpenPreCe(options, false);
        options = DowngradeOptionRules.WithXLiveless(options, false);

        Assert.False(options.InstallOpenPreCe);
        Assert.False(options.InstallXLiveless);
        Assert.False(options.InstallFusionFix);
        Assert.False(options.InstallOfficialFusionFix);
        Assert.False(options.InstallUltimateAsiLoader);
    }

    [Fact]
    public void Singleplayer_EnablingFusionFixInCompatibilityModeAutoEnablesXliveless()
    {
        DowngradeOptions options = DowngradeOptionRules.DefaultsFor(DowngradeMode.Singleplayer) with
        {
            InstallOpenPreCe = false,
            InstallXLiveless = false,
            InstallFusionFix = false
        };
        options = DowngradeOptionRules.Normalize(options);

        DowngradeOptions result = DowngradeOptionRules.WithFusionFix(options, true);

        Assert.True(result.InstallFusionFix);
        Assert.True(result.InstallXLiveless);
        Assert.False(result.InstallOpenPreCe);
    }

    [Fact]
    public void Xliveless_IsNeverAllowedInMultiplayer()
    {
        DowngradeOptions gtac = DowngradeOptionRules.WithMultiplayerTarget(
            DowngradeOptionRules.DefaultsFor(DowngradeMode.Multiplayer), MultiplayerTarget.Gtac);

        DowngradeOptions result = DowngradeOptionRules.WithXLiveless(gtac, true);

        Assert.False(result.InstallXLiveless);
        Assert.False(gtac.IsGfwl);
        Assert.False(result.InstallXLiveless);
    }

    [Fact]
    public void Singleplayer_GfwlKeepsXlivelessAddon()
    {
        DowngradeOptions options = DowngradeOptionRules.DefaultsFor(DowngradeMode.Singleplayer);

        DowngradeOptions gfwl = DowngradeOptionRules.WithGfwlCompatibility(options, true);
        Assert.True(gfwl.IsGfwl);
        Assert.True(gfwl.InstallXLiveless);
        Assert.True(gfwl.InstallOpenPreCe);
        Assert.True(gfwl.InstallFusionFix);

        DowngradeOptions back = DowngradeOptionRules.WithGfwlCompatibility(gfwl, false);
        Assert.False(back.IsGfwl);
        Assert.True(back.InstallXLiveless);
    }

    [Fact]
    public void Singleplayer_StandaloneXlivelessAddonIsAllowedAlongsideGfwl()
    {
        DowngradeOptions options = DowngradeOptionRules.WithOpenPreCe(
            DowngradeOptionRules.DefaultsFor(DowngradeMode.Singleplayer), false);
        options = DowngradeOptionRules.WithGfwlCompatibility(options, true);

        Assert.True(options.IsGfwl);
        Assert.False(options.InstallOpenPreCe);
        Assert.True(options.InstallXLiveless);
        Assert.True(options.InstallFusionFix);
        Assert.True(options.InstallOfficialFusionFix);

        DowngradeOptions disabled = DowngradeOptionRules.WithXLiveless(options, false);
        Assert.False(disabled.InstallXLiveless);
        // GFWL compatibility still satisfies the FusionFix compatibility requirement.
        Assert.True(disabled.InstallFusionFix);
    }

    [Fact]
    public void MultiplayerTargets_AdjustFusionFixVariantAndShaderFixes()
    {
        DowngradeOptions gfwlDefault = DowngradeOptionRules.DefaultsFor(DowngradeMode.Multiplayer);

        DowngradeOptions gtac = DowngradeOptionRules.WithMultiplayerTarget(gfwlDefault, MultiplayerTarget.Gtac);
        Assert.Equal(MultiplayerTarget.Gtac, gtac.MultiplayerTarget);
        Assert.True(gtac.IsGtac);
        Assert.False(gtac.IsGfwl);
        Assert.False(gtac.InstallFusionFixMin);
        Assert.True(gtac.InstallShaderFixes);
        Assert.False(gtac.InstallOfficialFusionFix);
        Assert.False(gtac.InstallGfwlPatch);
        Assert.False(gtac.InstallFusionFixMinVariant);
        Assert.Equal("Shader Fixes", gtac.FusionFixLabel);

        DowngradeOptions both = DowngradeOptionRules.WithMultiplayerTarget(gtac, MultiplayerTarget.Both);
        Assert.Equal(MultiplayerTarget.Both, both.MultiplayerTarget);
        Assert.True(both.IsGtac);
        Assert.True(both.IsGfwl);
        Assert.False(both.InstallFusionFixMin);
        Assert.True(both.InstallOfficialFusionFix);
        Assert.True(both.InstallGfwlPatch);
        Assert.False(both.InstallFusionFixMinVariant);
        Assert.True(both.InstallShaderFixes);
        Assert.Equal("FusionFix + GFWL Patch & SF", both.FusionFixLabel);

        DowngradeOptions gfwl = DowngradeOptionRules.WithMultiplayerTarget(both, MultiplayerTarget.Gfwl);
        Assert.True(gfwl.IsGfwl);
        Assert.False(gfwl.IsGtac);
        Assert.True(gfwl.InstallOfficialFusionFix);
        Assert.True(gfwl.InstallGfwlPatch);
        Assert.False(gfwl.InstallFusionFixMinVariant);
        Assert.False(gfwl.InstallShaderFixes);
        Assert.False(gfwl.InstallFusionFixMin);
        Assert.Equal("FusionFix + GFWL Patch", gfwl.FusionFixLabel);
    }

    [Fact]
    public void Multiplayer_GfwlMinIsOptInOutdatedAlternativeToOfficialPlusPatch()
    {
        DowngradeOptions official = DowngradeOptionRules.DefaultsFor(DowngradeMode.Multiplayer);
        Assert.True(official.InstallOfficialFusionFix);
        Assert.True(official.InstallGfwlPatch);
        Assert.False(official.InstallFusionFixMinVariant);

        DowngradeOptions min = DowngradeOptionRules.WithFusionFixMin(official, true);
        Assert.True(min.InstallFusionFixMin);
        Assert.False(min.InstallOfficialFusionFix);
        Assert.False(min.InstallGfwlPatch);
        Assert.True(min.InstallFusionFixMinVariant);

        DowngradeOptions back = DowngradeOptionRules.WithFusionFixMin(min, false);
        Assert.False(back.InstallFusionFixMin);
        Assert.True(back.InstallOfficialFusionFix);
        Assert.True(back.InstallGfwlPatch);
        Assert.False(back.InstallFusionFixMinVariant);
    }

    [Fact]
    public void DisablingFusionFixInMultiplayer_ClearsFusionFixMin()
    {
        DowngradeOptions options = DowngradeOptionRules.DefaultsFor(DowngradeMode.Multiplayer);

        DowngradeOptions result = DowngradeOptionRules.WithFusionFix(options, false);

        Assert.False(result.InstallFusionFix);
        Assert.False(result.InstallFusionFixMin);
        Assert.False(result.InstallOfficialFusionFix);
        Assert.False(result.InstallGfwlPatch);
        Assert.False(result.InstallFusionFixMinVariant);
    }

    [Fact]
    public void LeaveAdvanced_RestoresModeDefaultsAndResetsHiddenToggles()
    {
        DowngradeOptions advanced = DowngradeOptionRules.DefaultsFor(DowngradeMode.Singleplayer) with
        {
            FullDowngrade = true,
            DowngradeRadio = true,
            Version = GameVersion.Patch1070,
            InstallOpenPreCe = false,
            InstallXLiveless = false
        };
        advanced = DowngradeOptionRules.Normalize(advanced);

        DowngradeOptions reset = DowngradeOptionRules.LeaveAdvanced(advanced);

        Assert.False(reset.FullDowngrade);
        Assert.False(reset.DowngradeRadio);
        Assert.Equal(GameVersion.Patch1080, reset.Version);
        Assert.True(reset.InstallOpenPreCe);
        Assert.True(reset.InstallXLiveless);
        Assert.False(reset.InstallZolikaPatch);

        DowngradeOptions mp = DowngradeOptionRules.DefaultsFor(DowngradeMode.Multiplayer) with
        {
            FullDowngrade = true,
            InstallFusionFixMin = true,
            Version = GameVersion.Patch1070
        };
        DowngradeOptions mpReset = DowngradeOptionRules.LeaveAdvanced(mp);
        Assert.True(mpReset.IsMultiplayer);
        Assert.True(mpReset.InstallZolikaPatch);
        Assert.False(mpReset.InstallOpenPreCe);
        Assert.False(mpReset.InstallXLiveless);
        Assert.False(mpReset.InstallFusionFixMin);
        Assert.False(mpReset.FullDowngrade);
        Assert.Equal(GameVersion.Patch1080, mpReset.Version);
    }

    [Fact]
    public void LeaveAdvanced_WithSingleplayerGfwl_KeepsXlivelessAddonSelected()
    {
        DowngradeOptions gfwl = DowngradeOptionRules.WithGfwlCompatibility(
            DowngradeOptionRules.DefaultsFor(DowngradeMode.Singleplayer), true);
        gfwl = gfwl with { FullDowngrade = true, InstallXLiveless = true };

        DowngradeOptions reset = DowngradeOptionRules.LeaveAdvanced(gfwl);

        Assert.False(reset.FullDowngrade);
        Assert.True(reset.IsGfwl);
        Assert.True(reset.InstallOpenPreCe);
        Assert.True(reset.InstallXLiveless);
        Assert.True(reset.InstallFusionFix);
    }

    [Fact]
    public void UltimateAsiLoader_IsNeededForOpenPreCeOrStandaloneXliveless()
    {
        DowngradeOptions bare = DowngradeOptionRules.Normalize(
            DowngradeOptionRules.DefaultsFor(DowngradeMode.Singleplayer) with
            {
                InstallOpenPreCe = false,
                InstallXLiveless = false,
                InstallFusionFix = false
            });
        Assert.False(bare.InstallUltimateAsiLoader);

        DowngradeOptions openPreCeOnly = DowngradeOptionRules.Normalize(
            bare with { InstallOpenPreCe = true });
        Assert.True(openPreCeOnly.InstallUltimateAsiLoader);

        DowngradeOptions xlivelessOnly = DowngradeOptionRules.Normalize(
            bare with { InstallXLiveless = true });
        Assert.True(xlivelessOnly.InstallUltimateAsiLoader);
    }

    [Fact]
    public void SingleplayerFullDowngrade_CanDisableOpenPreCeWithoutForcingFullDowngradeFlag()
    {
        DowngradeOptions options = DowngradeOptionRules.DefaultsFor(DowngradeMode.Singleplayer);
        options = DowngradeOptionRules.WithFullDowngrade(options, true);
        options = DowngradeOptionRules.WithOpenPreCe(options, false);
        Assert.True(options.FullDowngrade);
        Assert.False(options.InstallOpenPreCe);
        Assert.True(options.InstallXLiveless);

        options = DowngradeOptionRules.WithFullDowngrade(options, false);
        Assert.False(options.FullDowngrade);
        Assert.False(options.InstallOpenPreCe);
    }
}
