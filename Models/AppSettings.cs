namespace GTAIVDowngradeUtilityWPF.Models;

public sealed class AppSettings
{
    public string Directory { get; set; } = string.Empty;

    public string UltimateAsiLoaderVersion { get; set; } = string.Empty;

    public string FusionFixVersion { get; set; } = string.Empty;

    public string FusionFixVariant { get; set; } = string.Empty;

    public string OpenPreCeVersion { get; set; } = string.Empty;

    public string XlivelessAddonVersion { get; set; } = string.Empty;

    public string FusionFixGfwlPatchVersion { get; set; } = string.Empty;

    public bool DebugLogs { get; set; }
}
