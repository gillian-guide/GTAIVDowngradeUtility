using GTAIVDowngradeUtilityWPF.Models;

namespace GTAIVDowngradeUtilityWPF.Services;

/// <summary>
/// Applies the compatibility option sets to ZolikaPatch.ini. The lists mirror what the utility
/// has always written so multiplayer/GTAC/FusionFix combinations stay compatible.
/// </summary>
public static class ZolikaPatchConfigurator
{
    private const string OptionsSection = "Options";

    private static readonly string[] FusionFixIncompatibleOptions =
    [
        "BikePhoneAnimsFix",
        "BorderlessWindowed",
        "BuildingAlphaFix",
        "BuildingDynamicShadows",
        "CarDynamicShadowFix",
        "CarPartsShadowFix",
        "CutsceneFixes",
        "DoNotPauseOnMinimize",
        "DualVehicleHeadlights",
        "EmissiveLerpFix",
        "EpisodicVehicleSupport",
        "EpisodicWeaponSupport",
        "ForceCarHeadlightShadows",
        "ForceDynamicShadowsEverywhere",
        "ForceShadowsOnObjects",
        "HighFPSBikePhysicsFix",
        "HighFPSSpeedupFix",
        "HighQualityReflections",
        "ImprovedShaderStreaming",
        "MouseFix",
        "NewMemorySystem",
        "NoLiveryLimit",
        "OutOfCommissionFix",
        "PoliceEpisodicWeaponSupport",
        "RemoveBoundingBoxCulling",
        "ReversingLightFix",
        "SkipIntro",
        "SkipMenu"
    ];

    private static readonly string[] MultiplayerOptions =
    [
        "BetterMPSync",
        "MPNikoCrashFix",
        "GroupHackFix",
        "BadPlayerModelCrashFix",
        "BlackscreenFix",
        "CollisionDeadlockFix",
        "CrashMsgFix",
        "FreezeCarFix",
        "IncreasePtrNodes",
        "Patch6and7RemoveModChecks",
        "PathNodeCrashFix",
        "RemoveAllWeaponsProtection",
        "SuperLODFix",
        "TeleportProtection"
    ];

    private static readonly string[] GtacIncompatibleOptions =
    [
        "FastLoading",
        "RemoveGFWLUpdatePopup",
        "SuperLODFix"
    ];

    private static readonly string[] GtacOnlyIncompatibleOptions =
    [
        "SkipIntro",
        "LoadDLCs",
        "IncreasePtrNodes",
        "MiscFixes",
        "MPNikoCrashFix",
        "NewFilesCompatibility",
        "NewMemorySystem",
        "SMPA60Fix"
    ];

    /// <summary>
    /// Updates the game's ZolikaPatch.ini in place.
    /// </summary>
    /// <returns>True when at least one option value was changed and written.</returns>
    public static bool Apply(string iniPath, DowngradeOptions options)
    {
        var ini = new IniEditorService(iniPath);
        bool changed = false;

        if (options.InstallFusionFix && !options.IsGtacOnly)
        {
            foreach (string option in FusionFixIncompatibleOptions)
                SetValue(ini, option, "0", ref changed);
        }

        if (options.IsMultiplayer)
        {
            foreach (string option in MultiplayerOptions)
                SetValue(ini, option, "1", ref changed);
        }

        if (options.IsGtac)
        {
            foreach (string option in GtacIncompatibleOptions)
                SetValue(ini, option, "0", ref changed);

            if (options.IsGtacOnly)
            {
                foreach (string option in GtacOnlyIncompatibleOptions)
                    SetValue(ini, option, "0", ref changed);
            }

            SetValue(ini, "BorderlessWindowed", "1", ref changed);
            SetValue(ini, "DoNotPauseOnMinimize", "1", ref changed);
        }

        if (options.Version == GameVersion.Patch1070)
            SetValue(ini, "VSyncFix", "1", ref changed);

        if (changed)
            ini.SaveFile();

        return changed;
    }

    private static void SetValue(IniEditorService ini, string option, string value, ref bool changed)
    {
        if (string.Equals(ini.ReadValue(OptionsSection, option), value, StringComparison.Ordinal))
            return;

        ini.EditValue(OptionsSection, option, value);
        changed = true;
    }
}
