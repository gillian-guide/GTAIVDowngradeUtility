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
}
