namespace GTAIVDowngradeUtilityWPF.Services;

/// <summary>
/// A throw-away working directory under the OS temp folder. Downloads are streamed there and
/// removed even when the operation fails or is cancelled.
/// </summary>
internal sealed class TempDirectory : IDisposable
{
    private TempDirectory(string path) => Path = path;

    public string Path { get; }

    public static TempDirectory Create() =>
        new(Directory.CreateTempSubdirectory("GTAIVDowngradeUtility-").FullName);

    public string CreateFile(string extension) =>
        System.IO.Path.Combine(Path, $"{Guid.NewGuid():N}{extension}");

    public void Dispose()
    {
        try
        {
            FileSystemService.DeleteDirectoryTree(Path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A file can still be locked by antivirus/indexers; the OS cleans %TEMP% eventually.
        }
    }
}
