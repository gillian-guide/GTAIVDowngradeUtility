using GTAIVDowngradeUtilityWPF.Models;
using GTAIVDowngradeUtilityWPF.Services.Radio;

namespace GTAIVDowngradeUtilityWPF.Tests;

public sealed class NativeRadioInstallerTests : IDisposable
{
    private readonly TempWorkspace _workspace = new();

    public void Dispose() => _workspace.Dispose();

    private string CreateSource(string installBat)
    {
        string source = _workspace.CreateDirectory("RadioDowngrade");
        _workspace.WriteFile("RadioDowngrade/install.bat", installBat);
        _workspace.WriteFile("RadioDowngrade/jptch.exe", "fake");
        _workspace.CreateDirectory("RadioDowngrade/pc");
        _workspace.CreateDirectory("RadioDowngrade/common");
        _workspace.CreateDirectory("RadioDowngrade/tlad");
        _workspace.CreateDirectory("RadioDowngrade/tbogt");
        return source;
    }

    [Fact]
    public void IsCompleteSource_RequiresAllExpectedEntries()
    {
        string source = CreateSource("@echo off");
        Assert.True(NativeRadioInstaller.IsCompleteSource(source));

        File.Delete(Path.Combine(source, "jptch.exe"));
        Assert.False(NativeRadioInstaller.IsCompleteSource(source));
        Assert.False(NativeRadioInstaller.IsCompleteSource(Path.Combine(_workspace.Root, "missing")));
    }

    [Fact]
    public async Task InstallAsync_ExecutesBatchCommandsDirectlyWithNoVisibleBatchProcess()
    {
        string source = CreateSource(
            "@echo off\n" +
            "rem legacy radio downgrader\n" +
            "jptch.exe \"regular\\patch.bin\" target.bin output.bin\n" +
            "rename \"old name.txt\" \"new name.txt\"\n" +
            "del temp.tmp\n" +
            "copy /y copy-source.txt copied.txt\n" +
            "move movement.txt sub\\moved.txt\n" +
            "md newdir\n" +
            "echo done\n" +
            "someunsupportedcommand value\n");
        _workspace.WriteFile("RadioDowngrade/regular/patch.bin", "patch");
        _workspace.WriteFile("RadioDowngrade/target.bin", "target");
        _workspace.WriteFile("RadioDowngrade/old name.txt", "old content");
        _workspace.WriteFile("RadioDowngrade/temp.tmp", "delete me");
        _workspace.WriteFile("RadioDowngrade/copy-source.txt", "copy me");
        _workspace.WriteFile("RadioDowngrade/movement.txt", "move me");

        string gameDir = _workspace.CreateDirectory("game");
        var runner = new FakeProcessRunner();
        var installer = new NativeRadioInstaller(runner);

        NativeRadioResult result = await installer.InstallAsync(gameDir, source);

        Assert.Equal(1, result.JptchOperations);
        Assert.Equal(1, result.Warnings);
        Assert.Contains(result.Messages, message => message.Contains("unsupported command", StringComparison.OrdinalIgnoreCase));

        Assert.Single(runner.Calls);
        (string fileName, IReadOnlyList<string> arguments, string workingDirectory) = runner.Calls[0];
        Assert.Equal(Path.Combine(gameDir, "jptch.exe"), fileName);
        Assert.Equal(["regular\\patch.bin", "target.bin", "output.bin"], arguments);
        Assert.Equal(gameDir, workingDirectory);

        Assert.False(File.Exists(Path.Combine(gameDir, "old name.txt")));
        Assert.Equal("old content", File.ReadAllText(Path.Combine(gameDir, "new name.txt")));
        Assert.False(File.Exists(Path.Combine(gameDir, "temp.tmp")));
        Assert.Equal("copy me", File.ReadAllText(Path.Combine(gameDir, "copied.txt")));
        Assert.False(File.Exists(Path.Combine(gameDir, "movement.txt")));
        Assert.Equal("move me", File.ReadAllText(Path.Combine(gameDir, "sub", "moved.txt")));
        Assert.True(Directory.Exists(Path.Combine(gameDir, "newdir")));
        Assert.True(Directory.Exists(Path.Combine(gameDir, "pc")));
        Assert.False(File.Exists(Path.Combine(gameDir, "install.bat")));
        Assert.False(File.Exists(Path.Combine(gameDir, "jptch.exe")));
    }

    [Fact]
    public async Task InstallAsync_ThrowsWhenJptchReturnsNonZeroExitCode()
    {
        string source = CreateSource("jptch patch.bin target.bin output.bin\n");
        _workspace.WriteFile("RadioDowngrade/patch.bin", "patch");
        _workspace.WriteFile("RadioDowngrade/target.bin", "target");
        string gameDir = _workspace.CreateDirectory("game");
        var runner = new FakeProcessRunner { ExitCode = 5 };

        var installer = new NativeRadioInstaller(runner);
        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => installer.InstallAsync(gameDir, source));

        Assert.Contains("exit code 5", error.Message);
    }

    [Fact]
    public async Task InstallAsync_ThrowsWhenJptchInputFileIsMissing()
    {
        string source = CreateSource("jptch missing.bin target.bin output.bin\n");
        _workspace.WriteFile("RadioDowngrade/target.bin", "target");
        string gameDir = _workspace.CreateDirectory("game");

        var installer = new NativeRadioInstaller(new FakeProcessRunner());
        await Assert.ThrowsAsync<FileNotFoundException>(() => installer.InstallAsync(gameDir, source));
    }

    [Fact]
    public async Task InstallAsync_RejectsPathsEscapingTheGameDirectory()
    {
        string source = CreateSource("del ..\\outside.txt\n");
        _workspace.WriteFile("outside.txt", "keep");
        string gameDir = _workspace.CreateDirectory("game");

        var installer = new NativeRadioInstaller(new FakeProcessRunner());
        await Assert.ThrowsAsync<InvalidOperationException>(() => installer.InstallAsync(gameDir, source));

        Assert.True(File.Exists(Path.Combine(_workspace.Root, "outside.txt")));
    }

    [Fact]
    public async Task InstallAsync_RejectsIncompleteSourceWithoutTouchingGameFolder()
    {
        string source = _workspace.CreateDirectory("broken");
        _workspace.WriteFile("broken/install.bat", "jptch a b c\n");
        string gameDir = _workspace.CreateDirectory("game");

        var installer = new NativeRadioInstaller(new FakeProcessRunner());
        await Assert.ThrowsAsync<InvalidOperationException>(() => installer.InstallAsync(gameDir, source));

        Assert.Empty(Directory.EnumerateFileSystemEntries(gameDir));
    }
}
