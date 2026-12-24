using NLog;

namespace GTAIVDowngradeUtilityWPF.Services;

public static class FileSystemService
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
    private static readonly StringComparison PathComparison = OperatingSystem.IsWindows()
        ? StringComparison.OrdinalIgnoreCase
        : StringComparison.Ordinal;

    /// <summary>
    /// Copies a file through a temporary file in the destination directory and moves it into
    /// place only after the copy completed. An interrupted copy never leaves a truncated target
    /// and the temporary file is always removed.
    /// </summary>
    public static void CopyFileAtomic(string sourceFile, string destinationFile, bool overwrite = true)
    {
        if (!File.Exists(sourceFile))
            throw new FileNotFoundException($"Source file not found: {sourceFile}", sourceFile);

        if (!overwrite && File.Exists(destinationFile))
            throw new IOException($"Destination file already exists: {destinationFile}");

        string destinationDirectory = Path.GetDirectoryName(Path.GetFullPath(destinationFile))
            ?? throw new InvalidOperationException($"Destination has no directory: {destinationFile}");
        Directory.CreateDirectory(destinationDirectory);

        string temporaryPath = Path.Combine(
            destinationDirectory,
            $".{Path.GetFileName(destinationFile)}.{Guid.NewGuid():N}.tmp");

        try
        {
            File.Copy(sourceFile, temporaryPath, overwrite: false);
            File.Move(temporaryPath, destinationFile, overwrite);
        }
        finally
        {
            TryDeleteFile(temporaryPath);
        }
    }

    public static void CopyFolder(
        string sourceFolder,
        string destinationFolder,
        bool overwrite = true,
        IReadOnlyCollection<string>? excludedTopLevelFiles = null)
    {
        if (!Directory.Exists(sourceFolder))
            throw new DirectoryNotFoundException($"Source folder not found: {sourceFolder}");

        EnsureCopyTargetOutsideSource(sourceFolder, destinationFolder);
        CopyFolderRecursive(sourceFolder, destinationFolder, overwrite, excludedTopLevelFiles, isRoot: true);
    }

    private static void CopyFolderRecursive(
        string sourceFolder,
        string destinationFolder,
        bool overwrite,
        IReadOnlyCollection<string>? excludedTopLevelFiles,
        bool isRoot)
    {
        Directory.CreateDirectory(destinationFolder);

        foreach (string file in Directory.EnumerateFiles(sourceFolder))
        {
            string fileName = Path.GetFileName(file);
            if (isRoot && excludedTopLevelFiles is not null &&
                excludedTopLevelFiles.Any(excluded =>
                    string.Equals(excluded, fileName, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            CopyFileAtomic(file, Path.Combine(destinationFolder, fileName), overwrite);
        }

        foreach (string subFolder in Directory.EnumerateDirectories(sourceFolder))
        {
            CopyFolderRecursive(
                subFolder,
                Path.Combine(destinationFolder, Path.GetFileName(subFolder)),
                overwrite,
                excludedTopLevelFiles: null,
                isRoot: false);
        }
    }

    public static void ClearDirectory(string directory)
    {
        if (!Directory.Exists(directory))
            return;

        var info = new DirectoryInfo(directory);
        foreach (FileInfo file in info.EnumerateFiles())
            file.Delete();

        foreach (DirectoryInfo subDirectory in info.EnumerateDirectories())
            DeleteDirectoryTree(subDirectory.FullName);
    }

    /// <summary>
    /// Deletes a directory tree without following reparse points (junctions/symlinks), so a
    /// linked folder outside the intended target can never be traversed and emptied.
    /// </summary>
    public static void DeleteDirectoryTree(string directory)
    {
        var info = new DirectoryInfo(directory);
        if (!info.Exists)
            return;

        if ((info.Attributes & FileAttributes.ReparsePoint) != 0)
        {
            info.Delete();
            return;
        }

        foreach (FileInfo file in info.EnumerateFiles())
        {
            if ((file.Attributes & FileAttributes.ReadOnly) != 0)
                file.Attributes &= ~FileAttributes.ReadOnly;
            file.Delete();
        }

        foreach (DirectoryInfo subDirectory in info.EnumerateDirectories())
            DeleteDirectoryTree(subDirectory.FullName);

        info.Delete();
    }

    public static bool HasAnyFile(string directory) =>
        Directory.Exists(directory) &&
        Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories).Any();

    public static string? FindFile(string directory, string fileName)
    {
        if (!Directory.Exists(directory))
            return null;

        return Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories)
            .FirstOrDefault(path => string.Equals(Path.GetFileName(path), fileName, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Copies a mod archive into the game folder while routing every .asi plugin into the
    /// plugins directory (paired INIs are installed there by the individual mod installers).
    /// Non-ASI files keep their relative layout so ZMenu assets and GFWL data still resolve.
    /// </summary>
    public static void CopyFolderRoutingAsiToPlugins(
        string sourceFolder,
        string gameDirectory,
        IReadOnlyCollection<string>? excludedTopLevelFiles = null)
    {
        if (!Directory.Exists(sourceFolder))
            throw new DirectoryNotFoundException($"Source folder not found: {sourceFolder}");

        EnsureCopyTargetOutsideSource(sourceFolder, gameDirectory);

        string pluginsDirectory = Path.Combine(gameDirectory, "plugins");
        CopyFolderRoutingRecursive(
            sourceFolder,
            gameDirectory,
            pluginsDirectory,
            relativeDirectory: string.Empty,
            excludedTopLevelFiles,
            isRoot: true);
    }

    private static void CopyFolderRoutingRecursive(
        string sourceDirectory,
        string gameDirectory,
        string pluginsDirectory,
        string relativeDirectory,
        IReadOnlyCollection<string>? excludedTopLevelFiles,
        bool isRoot)
    {
        string destinationDirectory = relativeDirectory.Length == 0
            ? gameDirectory
            : Path.Combine(gameDirectory, relativeDirectory);
        Directory.CreateDirectory(destinationDirectory);

        foreach (string file in Directory.EnumerateFiles(sourceDirectory))
        {
            string fileName = Path.GetFileName(file);
            if (isRoot && excludedTopLevelFiles is not null &&
                excludedTopLevelFiles.Any(excluded =>
                    string.Equals(excluded, fileName, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            if (fileName.EndsWith(".asi", StringComparison.OrdinalIgnoreCase))
            {
                string pluginDestinationDirectory = relativeDirectory.Length == 0
                    ? pluginsDirectory
                    : Path.Combine(pluginsDirectory, relativeDirectory);
                Directory.CreateDirectory(pluginDestinationDirectory);
                CopyFileAtomic(file, Path.Combine(pluginDestinationDirectory, fileName), overwrite: true);
            }
            else
            {
                CopyFileAtomic(file, Path.Combine(destinationDirectory, fileName), overwrite: true);
            }
        }

        foreach (string subDirectory in Directory.EnumerateDirectories(sourceDirectory))
        {
            CopyFolderRoutingRecursive(
                subDirectory,
                gameDirectory,
                pluginsDirectory,
                Path.Combine(relativeDirectory, Path.GetFileName(subDirectory)),
                excludedTopLevelFiles: null,
                isRoot: false);
        }
    }

    private static void EnsureCopyTargetOutsideSource(string sourceFolder, string destinationFolder)
    {
        string source = Path.TrimEndingDirectorySeparator(Path.GetFullPath(sourceFolder));
        string destination = Path.TrimEndingDirectorySeparator(Path.GetFullPath(destinationFolder));

        if (string.Equals(source, destination, PathComparison))
            throw new InvalidOperationException($"Source and destination are the same directory: {source}");

        string sourcePrefix = source + Path.DirectorySeparatorChar;
        if (destination.StartsWith(sourcePrefix, PathComparison))
        {
            throw new InvalidOperationException(
                $"Destination '{destination}' cannot be inside source directory '{source}'.");
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Logger.Debug(ex, $" Could not remove temporary file {path}.");
        }
    }
}
