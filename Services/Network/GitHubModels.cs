using System.Text.Json.Serialization;

namespace GTAIVDowngradeUtilityWPF.Services.Network;

/// <summary>
/// The subset of the GitHub release payload the downloader reads.
/// </summary>
public sealed class GitHubRelease
{
    public string? TagName { get; init; }

    public string? Name { get; init; }

    public List<GitHubAsset>? Assets { get; init; }
}

public sealed class GitHubAsset
{
    public string? Name { get; init; }

    public string? BrowserDownloadUrl { get; init; }

    public long Size { get; init; }
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower,
    PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(GitHubRelease))]
[JsonSerializable(typeof(GitHubAsset))]
public sealed partial class GitHubJsonContext : JsonSerializerContext
{
}
