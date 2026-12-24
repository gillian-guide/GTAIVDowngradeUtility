using System.IO.Compression;
using GTAIVDowngradeUtilityWPF.Models;
using GTAIVDowngradeUtilityWPF.Services;
using GTAIVDowngradeUtilityWPF.Services.Network;

namespace GTAIVDowngradeUtilityWPF.Tests;

internal sealed class TempWorkspace : IDisposable
{
    public TempWorkspace()
    {
        Root = Path.Combine(Path.GetTempPath(), "GTAIVDowngradeUtilityWPF.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
    }

    public string Root { get; }

    public string Combine(params string[] parts) => Path.Combine([Root, .. parts]);

    public string CreateDirectory(params string[] parts)
    {
        string path = Combine(parts);
        Directory.CreateDirectory(path);
        return path;
    }

    public string WriteFile(string relativePath, string content = "test")
    {
        string path = Path.Combine(Root, relativePath);
        string? directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);
        File.WriteAllText(path, content);
        return path;
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(Root))
                Directory.Delete(Root, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best-effort cleanup.
        }
    }
}

internal sealed class FakeReleaseService : IReleaseService
{
    private readonly Dictionary<string, GitHubRelease> _releases = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _downloadSources = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Exception> _releaseErrors = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Exception> _downloadErrors = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _downloadCounts = new(StringComparer.OrdinalIgnoreCase);

    public List<string> RequestedReleases { get; } = [];

    public IReadOnlyDictionary<string, int> DownloadCounts => _downloadCounts;

    public void AddRelease(string url, string tagName, params (string Name, string Url)[] assets)
    {
        _releases[url] = new GitHubRelease
        {
            TagName = tagName,
            Assets = assets.Select(asset => new GitHubAsset
            {
                Name = asset.Name,
                BrowserDownloadUrl = asset.Url
            }).ToList()
        };
    }

    public void AddDownloadSource(string assetUrl, string localZipPath)
    {
        _downloadSources[assetUrl] = localZipPath;
    }

    public void SetReleaseError(string url, Exception error)
    {
        _releaseErrors[url] = error;
    }

    public void SetDownloadError(string assetUrl, Exception error)
    {
        _downloadErrors[assetUrl] = error;
    }

    public Task<GitHubRelease> GetReleaseAsync(string url, CancellationToken cancellationToken = default)
    {
        RequestedReleases.Add(url);
        if (_releaseErrors.TryGetValue(url, out Exception? error))
            throw error;

        if (!_releases.TryGetValue(url, out GitHubRelease? release))
            throw new InvalidOperationException($"No fake release registered for {url}");

        return Task.FromResult(release);
    }

    public Task DownloadFileAsync(
        string url,
        string destination,
        IProgress<int>? progress,
        CancellationToken cancellationToken = default)
    {
        _downloadCounts[url] = _downloadCounts.GetValueOrDefault(url) + 1;

        if (_downloadErrors.TryGetValue(url, out Exception? error))
            throw error;

        if (!_downloadSources.TryGetValue(url, out string? source))
            throw new InvalidOperationException($"No fake download registered for {url}");

        string? directory = Path.GetDirectoryName(destination);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        File.Copy(source, destination, overwrite: true);
        progress?.Report(100);
        return Task.CompletedTask;
    }
}

internal sealed class FakeProcessRunner : IProcessRunner
{
    public List<(string FileName, IReadOnlyList<string> Arguments, string WorkingDirectory)> Calls { get; } = [];

    public int ExitCode { get; set; }

    public Task<int> RunAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        CancellationToken cancellationToken = default)
    {
        Calls.Add((fileName, arguments.ToList(), workingDirectory));
        return Task.FromResult(ExitCode);
    }
}

internal sealed class FakeRedistributableService : IRedistributableService
{
    public bool VcInstalled { get; set; } = true;

    public bool GfwlInstalled { get; set; } = true;

    public List<string> Installed { get; } = [];

    public bool IsVc2005Installed() => VcInstalled;

    public bool IsGfwlInstalled() => GfwlInstalled;

    public Task InstallVcAsync(string installerPath, CancellationToken cancellationToken = default)
    {
        Installed.Add(installerPath);
        return Task.CompletedTask;
    }

    public Task InstallGfwlAsync(string installerPath, CancellationToken cancellationToken = default)
    {
        Installed.Add(installerPath);
        return Task.CompletedTask;
    }
}

internal sealed class FakeDialogs : IDowngradeDialogs
{
    public Queue<bool> ConfirmAnswers { get; } = new();

    public List<string> ConfirmMessages { get; } = [];

    public List<string> InfoMessages { get; } = [];

    public Task<bool> ConfirmAsync(string title, string message)
    {
        ConfirmMessages.Add($"{title}: {message}");
        return Task.FromResult(ConfirmAnswers.Count > 0 && ConfirmAnswers.Dequeue());
    }

    public Task ShowInfoAsync(string title, string message)
    {
        InfoMessages.Add($"{title}: {message}");
        return Task.CompletedTask;
    }
}

internal static class ZipTestHelper
{
    public static void CreateZip(string zipPath, params (string Name, string Content)[] entries)
    {
        string? directory = Path.GetDirectoryName(zipPath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        using FileStream stream = File.Create(zipPath);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Create);
        foreach ((string name, string content) in entries)
        {
            ZipArchiveEntry entry = archive.CreateEntry(name);
            using StreamWriter writer = new(entry.Open());
            writer.Write(content);
        }
    }
}
