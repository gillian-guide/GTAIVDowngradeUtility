using GTAIVDowngradeUtilityWPF.Services.Network;

namespace GTAIVDowngradeUtilityWPF.Services;

public sealed class ReleaseAssetMissingException : InvalidOperationException
{
    public ReleaseAssetMissingException(string message) : base(message)
    {
    }
}

/// <summary>
/// Selects release assets by name. GitHub does not guarantee asset ordering, so index-based
/// selection silently hands the wrong archive to the installer whenever upstream adds a file.
/// </summary>
public static class ReleaseAssetSelector
{
    public static GitHubAsset SelectAsset(
        GitHubRelease release,
        string displayName,
        IReadOnlyList<string> preferredNames,
        Func<GitHubAsset, bool>? fallback = null)
    {
        List<GitHubAsset> assets = release.Assets ?? [];

        foreach (string preferredName in preferredNames)
        {
            GitHubAsset? match = assets.FirstOrDefault(asset =>
                string.Equals(asset.Name, preferredName, StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(asset.BrowserDownloadUrl));

            if (match is not null)
                return match;
        }

        if (fallback is not null)
        {
            GitHubAsset? match = assets.FirstOrDefault(asset =>
                !string.IsNullOrWhiteSpace(asset.BrowserDownloadUrl) && fallback(asset));
            if (match is not null)
                return match;
        }

        string available = assets.Count == 0
            ? "(none)"
            : string.Join(", ", assets.Select(asset => asset.Name ?? "(unnamed)"));
        string expected = string.Join(" or ", preferredNames);

        throw new ReleaseAssetMissingException(
            $"The release '{release.TagName ?? release.Name ?? "unknown"}' does not provide the {displayName} asset " +
            $"(expected {expected}). Available assets: {available}.");
    }

    public static string GetDownloadUrl(
        GitHubRelease release,
        string displayName,
        IReadOnlyList<string> preferredNames,
        Func<GitHubAsset, bool>? fallback = null) =>
        SelectAsset(release, displayName, preferredNames, fallback).BrowserDownloadUrl!;
}
