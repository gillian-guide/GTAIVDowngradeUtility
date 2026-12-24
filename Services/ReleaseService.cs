using GTAIVDowngradeUtilityWPF.Services.Network;

namespace GTAIVDowngradeUtilityWPF.Services;

internal interface IReleaseService
{
    Task<GitHubRelease> GetReleaseAsync(string url, CancellationToken cancellationToken = default);

    Task DownloadFileAsync(
        string url,
        string destination,
        IProgress<int>? progress,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Fetches GitHub release metadata (cached per URL for the session to avoid burning the
/// unauthenticated API rate limit) and streams release assets.
/// </summary>
internal sealed class GitHubReleaseService : IReleaseService
{
    private readonly Dictionary<string, GitHubRelease> _cache = new(StringComparer.OrdinalIgnoreCase);

    public async Task<GitHubRelease> GetReleaseAsync(string url, CancellationToken cancellationToken = default)
    {
        if (_cache.TryGetValue(url, out GitHubRelease? cached))
            return cached;

        GitHubRelease? release = await HttpService
            .GetJsonAsync(url, GitHubJsonContext.Default.GitHubRelease, cancellationToken)
            .ConfigureAwait(false);

        if (release is null)
            throw new InvalidOperationException($"GitHub returned an empty release payload for {url}.");

        _cache[url] = release;
        return release;
    }

    public Task DownloadFileAsync(
        string url,
        string destination,
        IProgress<int>? progress,
        CancellationToken cancellationToken = default) =>
        HttpService.DownloadFileAsync(url, destination, progress, cancellationToken);
}
