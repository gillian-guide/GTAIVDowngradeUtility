using GTAIVDowngradeUtilityWPF.Services;

namespace GTAIVDowngradeUtilityWPF.Tests;

public sealed class GameInstallationServiceTests : IDisposable
{
    private readonly TempWorkspace _workspace = new();

    public void Dispose() => _workspace.Dispose();

    [Theory]
    [InlineData("1, 0, 8, 0", 1, 0, 8, 0)]
    [InlineData("1.0.7.0", 1, 0, 7, 0)]
    [InlineData("1.2.0.43", 1, 2, 0, 43)]
    [InlineData("1.2.0.59", 1, 2, 0, 59)]
    [InlineData("FileVersion 1.0.8.0 (extra)", 1, 0, 8, 0)]
    public void ParseVersion_NormalizesDotAndCommaFormats(string raw, int major, int minor, int build, int revision)
    {
        Version? parsed = GameVersionService.ParseVersion(raw);
        Assert.Equal(new Version(major, minor, build, revision), parsed);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not a version")]
    [InlineData("1")]
    public void ParseVersion_ReturnsNullForInvalidInput(string? raw)
    {
        Assert.Null(GameVersionService.ParseVersion(raw));
    }

    [Fact]
    public void GetFileVersion_ReturnsUnknownForMissingFile()
    {
        Assert.Equal("0.0.0.0", GameVersionService.GetFileVersion(Path.Combine(_workspace.Root, "missing.exe")));
    }

    [Fact]
    public void GetInstallationInfo_ReportsMissingExecutableAsUnsupported()
    {
        var info = GameVersionService.GetInstallationInfo(_workspace.Combine("steamapps", "common", "GTAIV"));

        Assert.False(info.IsSupported);
        Assert.False(info.IsRetail);
        Assert.False(info.IsSteamVersion);
        Assert.Equal("0.0.0.0", info.VersionString);
        Assert.Equal(info.Directory.Contains("steamapps", StringComparison.OrdinalIgnoreCase), info.IsSteamDirectory);
    }

    [Fact]
    public void IsSteamDirectory_IsCaseInsensitive()
    {
        Assert.True(GameInstallationService.IsSteamDirectory(@"D:\SteamLibrary\steamapps\common\Grand Theft Auto IV\GTAIV"));
        Assert.True(GameInstallationService.IsSteamDirectory(@"D:\SteamLibrary\SteamApps\common\GTAIV"));
        Assert.False(GameInstallationService.IsSteamDirectory(@"D:\Games\GTAIV"));
    }

    [Fact]
    public void PathRequiresElevation_DetectsProgramFilesOnly()
    {
        Assert.True(GameInstallationService.PathRequiresElevation(@"C:\Program Files (x86)\Steam\steamapps\common\Grand Theft Auto IV\GTAIV"));
        Assert.True(GameInstallationService.PathRequiresElevation(@"C:\Program Files\Rockstar Games\Grand Theft Auto IV\GTAIV"));
        Assert.False(GameInstallationService.PathRequiresElevation(@"D:\Games\Grand Theft Auto IV\GTAIV"));
        Assert.False(GameInstallationService.PathRequiresElevation(string.Empty));
    }

    [Fact]
    public void HasBackup_DetectsBackupFolder()
    {
        string gameDir = _workspace.CreateDirectory("game");
        Assert.False(GameInstallationService.HasBackup(gameDir));
        _workspace.CreateDirectory("game", "backup");
        Assert.True(GameInstallationService.HasBackup(gameDir));
    }
}
