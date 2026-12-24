namespace GTAIVDowngradeUtilityWPF.Models;

public sealed record GameInstallationInfo(
    string Directory,
    string VersionString,
    Version? ParsedVersion,
    bool IsRetail,
    bool IsSteamVersion,
    bool IsSupported,
    bool IsSteamDirectory);
