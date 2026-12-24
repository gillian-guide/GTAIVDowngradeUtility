using GTAIVDowngradeUtilityWPF.Services;

namespace GTAIVDowngradeUtilityWPF.Tests;

public sealed class FileSystemServiceTests : IDisposable
{
    private readonly TempWorkspace _workspace = new();

    public void Dispose() => _workspace.Dispose();

    [Fact]
    public void CopyFolder_SkipsExcludedTopLevelFilesButKeepsNestedAndOtherFiles()
    {
        string source = _workspace.CreateDirectory("source");
        _workspace.WriteFile("source/ZMenuIV.asi", "asi");
        _workspace.WriteFile("source/dinput8.dll", "old-loader");
        _workspace.WriteFile("source/xlive.dll", "old-loader2");
        _workspace.WriteFile("source/bass.dll", "bass");
        _workspace.WriteFile("source/ZMenuAssets/nested.dll", "nested");
        string destination = _workspace.Combine("destination");

        FileSystemService.CopyFolder(
            source,
            destination,
            overwrite: true,
            excludedTopLevelFiles: ["dinput8.dll", "xlive.dll"]);

        Assert.Equal("asi", File.ReadAllText(Path.Combine(destination, "ZMenuIV.asi")));
        Assert.Equal("bass", File.ReadAllText(Path.Combine(destination, "bass.dll")));
        Assert.Equal("nested", File.ReadAllText(Path.Combine(destination, "ZMenuAssets", "nested.dll")));
        Assert.False(File.Exists(Path.Combine(destination, "dinput8.dll")));
        Assert.False(File.Exists(Path.Combine(destination, "xlive.dll")));
    }

    [Fact]
    public void ClearDirectory_RemovesFilesAndSubdirectoriesButKeepsRoot()
    {
        string directory = _workspace.CreateDirectory("cache");
        _workspace.WriteFile("cache/file.txt", "a");
        _workspace.WriteFile("cache/sub/file.txt", "b");

        FileSystemService.ClearDirectory(directory);

        Assert.True(Directory.Exists(directory));
        Assert.Empty(Directory.EnumerateFileSystemEntries(directory));
    }

    [Fact]
    public void CopyFolderRoutingAsiToPlugins_MovesAsiIntoPluginsAndKeepsAssetsInGameRoot()
    {
        string source = _workspace.CreateDirectory("source");
        _workspace.WriteFile("source/ZMenuIV.asi", "zmenu-asi");
        _workspace.WriteFile("source/bass.dll", "bass");
        _workspace.WriteFile("source/dinput8.dll", "bundled-loader");
        _workspace.WriteFile("source/objects.ini", "objects");
        _workspace.WriteFile("source/ZMenuAssets/asset.txt", "asset");
        _workspace.WriteFile("source/Zmenu/TrainerSettings.ini", "settings");
        string gameDirectory = _workspace.CreateDirectory("game");

        FileSystemService.CopyFolderRoutingAsiToPlugins(
            source,
            gameDirectory,
            excludedTopLevelFiles: ["dinput8.dll"]);

        string plugins = Path.Combine(gameDirectory, "plugins");
        Assert.Equal("zmenu-asi", File.ReadAllText(Path.Combine(plugins, "ZMenuIV.asi")));
        Assert.False(File.Exists(Path.Combine(gameDirectory, "ZMenuIV.asi")));
        Assert.Equal("bass", File.ReadAllText(Path.Combine(gameDirectory, "bass.dll")));
        Assert.Equal("objects", File.ReadAllText(Path.Combine(gameDirectory, "objects.ini")));
        Assert.Equal("asset", File.ReadAllText(Path.Combine(gameDirectory, "ZMenuAssets", "asset.txt")));
        Assert.Equal("settings", File.ReadAllText(Path.Combine(gameDirectory, "Zmenu", "TrainerSettings.ini")));
        Assert.False(File.Exists(Path.Combine(gameDirectory, "dinput8.dll")));
        Assert.False(File.Exists(Path.Combine(plugins, "dinput8.dll")));
    }

    [Fact]
    public void CopyFileAtomic_ReplacesContentWithoutLeavingTemporaryFiles()
    {
        string source = _workspace.WriteFile("source.txt", "new");
        string destination = _workspace.WriteFile("destination.txt", "old");

        FileSystemService.CopyFileAtomic(source, destination);

        Assert.Equal("new", File.ReadAllText(destination));
        Assert.DoesNotContain(
            Directory.EnumerateFileSystemEntries(_workspace.Root),
            path => Path.GetFileName(path).Contains(".tmp", StringComparison.Ordinal));
    }

    [Fact]
    public void CopyFileAtomic_WithOverwriteDisabled_ThrowsAndKeepsDestination()
    {
        string source = _workspace.WriteFile("source.txt", "new");
        string destination = _workspace.WriteFile("destination.txt", "old");

        Assert.Throws<IOException>(() => FileSystemService.CopyFileAtomic(source, destination, overwrite: false));
        Assert.Equal("old", File.ReadAllText(destination));
        Assert.Equal("new", File.ReadAllText(source));
    }

    [Fact]
    public void CopyFolder_RejectsDestinationInsideSource()
    {
        string source = _workspace.CreateDirectory("source");
        _workspace.WriteFile("source/file.txt", "a");

        Assert.Throws<InvalidOperationException>(
            () => FileSystemService.CopyFolder(source, Path.Combine(source, "nested")));
        Assert.Throws<InvalidOperationException>(
            () => FileSystemService.CopyFolder(source, source));
    }

    [Fact]
    public void DeleteDirectoryTree_DeletesReadOnlyFilesAndTheTree()
    {
        string directory = _workspace.CreateDirectory("tree", "sub");
        string readOnly = _workspace.WriteFile("tree/sub/file.txt", "x");
        File.SetAttributes(readOnly, FileAttributes.ReadOnly);

        FileSystemService.DeleteDirectoryTree(Path.Combine(_workspace.Root, "tree"));

        Assert.False(Directory.Exists(Path.Combine(_workspace.Root, "tree")));
    }
}
