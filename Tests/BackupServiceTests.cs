using GTAIVDowngradeUtilityWPF.Models;
using GTAIVDowngradeUtilityWPF.Services;

namespace GTAIVDowngradeUtilityWPF.Tests;

public sealed class BackupServiceTests : IDisposable
{
    private readonly TempWorkspace _workspace = new();

    public void Dispose() => _workspace.Dispose();

    private string CreateGameDirectory()
    {
        string gameDir = _workspace.CreateDirectory("game");
        _workspace.WriteFile("game/GTAIV.exe", "exe");
        _workspace.WriteFile("game/commandline.txt", "-norestrictions");
        _workspace.WriteFile("game/plugins/mod.asi", "asi");
        _workspace.WriteFile("game/common/shaders/win32_30/gpuptfx_update.fxc", "shader");
        _workspace.WriteFile("game/common/shaders/nv6_missing_folder_file.fxc", "ignored");
        _workspace.WriteFile("game/common/data/cdimages/script.img", "img");
        _workspace.WriteFile("game/common/data/frontend_menus.xml", "menu");
        _workspace.WriteFile("game/common/text/american.gxt", "gxt");
        _workspace.WriteFile("game/pc/audio/sfx/radio_vladivostok.rpf", "radio");
        _workspace.WriteFile("game/pc/audio/config/GAME.DAT16", "config");
        _workspace.WriteFile("game/pc/audio/sfx/not_in_list.rpf", "skip");
        return gameDir;
    }

    [Fact]
    public void CreateBackup_CopiesBaseFilesAndSkipsMissingOptionalOnes()
    {
        string gameDir = CreateGameDirectory();

        BackupSummary summary = BackupService.CreateBackup(gameDir, includeAudio: false, clearExisting: false);

        Assert.True(summary.CopiedFiles > 0);
        Assert.True(summary.SkippedOptionalFiles > 0);
        string backup = Path.Combine(gameDir, "backup");
        Assert.Equal("exe", File.ReadAllText(Path.Combine(backup, "GTAIV.exe")));
        Assert.Equal("-norestrictions", File.ReadAllText(Path.Combine(backup, "commandline.txt")));
        Assert.Equal("asi", File.ReadAllText(Path.Combine(backup, "plugins", "mod.asi")));
        Assert.Equal("shader", File.ReadAllText(Path.Combine(backup, "common", "shaders", "win32_30", "gpuptfx_update.fxc")));
        Assert.Equal("img", File.ReadAllText(Path.Combine(backup, "common", "data", "cdimages", "script.img")));
        Assert.Equal("menu", File.ReadAllText(Path.Combine(backup, "common", "data", "frontend_menus.xml")));
        Assert.Equal("gxt", File.ReadAllText(Path.Combine(backup, "common", "text", "american.gxt")));
        Assert.False(Directory.Exists(Path.Combine(backup, "pc")));
        Assert.False(File.Exists(Path.Combine(backup, "pc", "audio", "sfx", "radio_vladivostok.rpf")));
        AssertNoTemporaryBackupFolders(gameDir);
    }

    [Fact]
    public void CreateBackup_IncludesAudioWhenRequested()
    {
        string gameDir = CreateGameDirectory();

        BackupService.CreateBackup(gameDir, includeAudio: true, clearExisting: false);

        string backup = Path.Combine(gameDir, "backup");
        Assert.Equal("radio", File.ReadAllText(Path.Combine(backup, "pc", "audio", "sfx", "radio_vladivostok.rpf")));
        Assert.Equal("config", File.ReadAllText(Path.Combine(backup, "pc", "audio", "config", "GAME.DAT16")));
        Assert.False(File.Exists(Path.Combine(backup, "pc", "audio", "sfx", "not_in_list.rpf")));
        AssertNoTemporaryBackupFolders(gameDir);
    }

    [Fact]
    public void CreateBackup_ClearsExistingBackupWhenRequested()
    {
        string gameDir = _workspace.CreateDirectory("game");
        _workspace.WriteFile("game/GTAIV.exe", "new");
        _workspace.WriteFile("game/backup/stale.asi", "old");
        _workspace.WriteFile("game/backup/GTAIV.exe", "old");

        BackupService.CreateBackup(gameDir, includeAudio: false, clearExisting: true);

        string backup = Path.Combine(gameDir, "backup");
        Assert.False(File.Exists(Path.Combine(backup, "stale.asi")));
        Assert.Equal("new", File.ReadAllText(Path.Combine(backup, "GTAIV.exe")));
        AssertNoTemporaryBackupFolders(gameDir);
    }

    [Fact]
    public void CreateBackup_WithoutClearingExistingBackup_PreservesOldFiles()
    {
        string gameDir = _workspace.CreateDirectory("game");
        _workspace.WriteFile("game/GTAIV.exe", "new");
        _workspace.WriteFile("game/backup/keep.txt", "old");

        BackupService.CreateBackup(gameDir, includeAudio: false, clearExisting: false);

        Assert.Equal("old", File.ReadAllText(Path.Combine(gameDir, "backup", "keep.txt")));
        Assert.Equal("new", File.ReadAllText(Path.Combine(gameDir, "backup", "GTAIV.exe")));
        AssertNoTemporaryBackupFolders(gameDir);
    }

    [Fact]
    public void CreateBackup_FailureLeavesExistingBackupUntouchedAndCleansStaging()
    {
        string gameDir = _workspace.CreateDirectory("game");
        string lockedFile = _workspace.WriteFile("game/GTAIV.exe", "new");
        _workspace.WriteFile("game/backup/keep.txt", "old");

        using (new FileStream(lockedFile, FileMode.Open, FileAccess.Write, FileShare.None))
        {
            Assert.ThrowsAny<IOException>(() =>
                BackupService.CreateBackup(gameDir, includeAudio: false, clearExisting: true));
        }

        Assert.Equal("old", File.ReadAllText(Path.Combine(gameDir, "backup", "keep.txt")));
        Assert.False(File.Exists(Path.Combine(gameDir, "backup", "GTAIV.exe")));
        AssertNoTemporaryBackupFolders(gameDir);
    }

    private static void AssertNoTemporaryBackupFolders(string gameDir)
    {
        Assert.DoesNotContain(
            Directory.EnumerateDirectories(gameDir),
            path => Path.GetFileName(path).StartsWith("backup.staging-", StringComparison.Ordinal) ||
                    Path.GetFileName(path).StartsWith("backup.old-", StringComparison.Ordinal));
    }
}
