using System.IO.Compression;
using GTAIVDowngradeUtilityWPF.Services;

namespace GTAIVDowngradeUtilityWPF.Tests;

public sealed class SafeZipExtractorTests : IDisposable
{
    private readonly TempWorkspace _workspace = new();

    public void Dispose() => _workspace.Dispose();

    private string CreateZip(params (string Name, string Content)[] entries)
    {
        string path = _workspace.Combine("fixtures", Guid.NewGuid().ToString("N") + ".zip");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using FileStream stream = File.Create(path);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Create);
        foreach ((string name, string content) in entries)
        {
            ZipArchiveEntry entry = archive.CreateEntry(name);
            using StreamWriter writer = new(entry.Open());
            writer.Write(content);
        }

        return path;
    }

    [Fact]
    public void ExtractToDirectory_ExtractsFilesAndDirectories()
    {
        string zip = CreateZip(
            ("root.txt", "root"),
            ("plugins/", ""),
            ("plugins/mod.asi", "asi"),
            ("update/common/settings.ini", "ini"));
        string destination = _workspace.Combine("extract");

        SafeZipExtractor.ExtractToDirectory(zip, destination);

        Assert.Equal("root", File.ReadAllText(Path.Combine(destination, "root.txt")));
        Assert.Equal("asi", File.ReadAllText(Path.Combine(destination, "plugins", "mod.asi")));
        Assert.Equal("ini", File.ReadAllText(Path.Combine(destination, "update", "common", "settings.ini")));
    }

    [Theory]
    [InlineData("../evil.txt")]
    [InlineData("nested/../../evil.txt")]
    [InlineData("..\\evil.txt")]
    public void ExtractToDirectory_RejectsParentTraversal(string entryName)
    {
        string zip = CreateZip(("good.txt", "ok"), (entryName, "evil"));
        string destination = _workspace.Combine("extract");

        Assert.Throws<InvalidDataException>(() => SafeZipExtractor.ExtractToDirectory(zip, destination));
        Assert.False(File.Exists(Path.Combine(_workspace.Root, "evil.txt")));
        Assert.False(File.Exists(Path.Combine(destination, "evil.txt")));
    }

    [Fact]
    public void ExtractToDirectory_RejectsRootedEntryPath()
    {
        string zip = CreateZip(("C:/Temp/evil.txt", "evil"));
        string destination = _workspace.Combine("extract");

        Assert.Throws<InvalidDataException>(() => SafeZipExtractor.ExtractToDirectory(zip, destination));
    }
}
