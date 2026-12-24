namespace GTAIVDowngradeUtilityWPF.Models;

public enum FusionFixVariant
{
    Official,
    Gfwl,
    GfwlMin
}

public enum RadioDowngradeAction
{
    None,
    NativeInstaller
}

public sealed record DowngradeProgress(string Message, int? Percent = null);

public enum DowngradeOutcome
{
    Completed,
    Cancelled
}

public sealed record BackupSummary(int CopiedFiles, int SkippedOptionalFiles);
