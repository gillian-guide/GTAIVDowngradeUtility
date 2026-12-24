namespace GTAIVDowngradeUtilityWPF.Services;

public static class FileSystemService
{
    public static void CopyFolder(
        string sourceFolder,
        string destinationFolder,
        bool overwrite = true,
        IReadOnlyCollection<string>? excludedTopLevelFiles = null)
    {
        if (!Directory.Exists(sourceFolder))
            throw new DirectoryNotFoundException($"Source folder not found: {sourceFolder}");

        Directory.CreateDirectory(destinationFolder);

        foreach (string file in Directory.EnumerateFiles(sourceFolder))
        {
            string fileName = Path.GetFileName(file);
            if (excludedTopLevelFiles is not null &&
                excludedTopLevelFiles.Any(excluded => string.Equals(excluded, fileName, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            string destinationPath = Path.Combine(destinationFolder, fileName);
            File.Copy(file, destinationPath, overwrite);
        }

        foreach (string subFolder in Directory.EnumerateDirectories(sourceFolder))
        {
            string destinationSubFolder = Path.Combine(destinationFolder, Path.GetFileName(subFolder));
            CopyFolder(subFolder, destinationSubFolder, overwrite);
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
            subDirectory.Delete(recursive: true);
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
}
