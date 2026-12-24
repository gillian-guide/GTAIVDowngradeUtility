using System.IO.Compression;

namespace GTAIVDowngradeUtilityWPF.Services;

/// <summary>
/// ZIP extraction with explicit path validation. Every entry must resolve inside the
/// destination directory; absolute paths, drive-rooted paths and ".." traversal are rejected.
/// </summary>
public static class SafeZipExtractor
{
    public static void ExtractToDirectory(string archivePath, string destinationDirectory)
    {
        string destinationRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(destinationDirectory));
        string destinationPrefix = destinationRoot + Path.DirectorySeparatorChar;
        Directory.CreateDirectory(destinationRoot);

        using ZipArchive archive = ZipFile.OpenRead(archivePath);
        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            string entryName = entry.FullName.Replace('/', Path.DirectorySeparatorChar);
            if (string.IsNullOrWhiteSpace(entryName))
                continue;

            string destinationPath = Path.GetFullPath(Path.Combine(destinationRoot, entryName));
            if (!destinationPath.StartsWith(destinationPrefix, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException(
                    $"Archive entry '{entry.FullName}' resolves outside the extraction directory.");
            }

            if (string.IsNullOrEmpty(entry.Name))
            {
                // Directory entry (ends with a separator).
                Directory.CreateDirectory(destinationPath);
                continue;
            }

            string? parentDirectory = Path.GetDirectoryName(destinationPath);
            if (!string.IsNullOrEmpty(parentDirectory))
                Directory.CreateDirectory(parentDirectory);

            entry.ExtractToFile(destinationPath, overwrite: true);
        }
    }
}
