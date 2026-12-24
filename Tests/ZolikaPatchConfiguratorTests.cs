using GTAIVDowngradeUtilityWPF.Models;
using GTAIVDowngradeUtilityWPF.Services;

namespace GTAIVDowngradeUtilityWPF.Tests;

public sealed class ZolikaPatchConfiguratorTests : IDisposable
{
    private readonly TempWorkspace _workspace = new();

    public void Dispose() => _workspace.Dispose();

    private string CreateIni() => _workspace.WriteFile(
        "ZolikaPatch.ini",
        "[Options]\n" +
        "; compatibility test\n" +
        "SkipIntro = 1 // keep inline\n" +
        "BorderlessWindowed = 0\n" +
        "DoNotPauseOnMinimize = 0\n" +
        "FastLoading = 1\n" +
        "RemoveGFWLUpdatePopup = 1\n" +
        "SuperLODFix = 0\n" +
        "BetterMPSync = 0\n" +
        "MPNikoCrashFix = 0\n" +
        "IncreasePtrNodes = 0\n" +
        "LoadDLCs = 1\n" +
        "MiscFixes = 1\n" +
        "NewFilesCompatibility = 1\n" +
        "SMPA60Fix = 1\n" +
        "VSyncFix = 0\n" +
        "Other = keep\n");

    [Fact]
    public void Apply_MultiplayerGfwlWithFusionFix_DisablesFusionFixConflictsAndEnablesMultiplayer()
    {
        string path = CreateIni();
        DowngradeOptions options = DowngradeOptionRules.DefaultsFor(DowngradeMode.Multiplayer);

        bool changed = ZolikaPatchConfigurator.Apply(path, options);

        Assert.True(changed);
        var ini = new IniEditorService(path);
        Assert.Equal("0", ini.ReadValue("Options", "SkipIntro"));
        Assert.Equal("0", ini.ReadValue("Options", "BorderlessWindowed"));
        Assert.Equal("0", ini.ReadValue("Options", "DoNotPauseOnMinimize"));
        Assert.Equal("1", ini.ReadValue("Options", "BetterMPSync"));
        Assert.Equal("1", ini.ReadValue("Options", "IncreasePtrNodes"));
        Assert.Equal("1", ini.ReadValue("Options", "SuperLODFix"));
        Assert.Equal("1", ini.ReadValue("Options", "FastLoading"));
        Assert.Equal("1", ini.ReadValue("Options", "LoadDLCs"));
        Assert.Equal("1", ini.ReadValue("Options", "MiscFixes"));
        Assert.Equal("0", ini.ReadValue("Options", "VSyncFix"));
        Assert.Equal("keep", ini.ReadValue("Options", "Other"));
        string text = File.ReadAllText(path);
        Assert.Contains("; compatibility test", text);
        Assert.Contains("SkipIntro = 0 // keep inline", text);
    }

    [Fact]
    public void Apply_MultiplayerGtac_AppliesGtacOnlyIncompatibilities()
    {
        string path = CreateIni();
        DowngradeOptions options = DowngradeOptionRules.WithMultiplayerTarget(
            DowngradeOptionRules.DefaultsFor(DowngradeMode.Multiplayer), MultiplayerTarget.Gtac);

        ZolikaPatchConfigurator.Apply(path, options);

        var ini = new IniEditorService(path);
        Assert.Equal("0", ini.ReadValue("Options", "FastLoading"));
        Assert.Equal("0", ini.ReadValue("Options", "RemoveGFWLUpdatePopup"));
        Assert.Equal("0", ini.ReadValue("Options", "SuperLODFix"));
        Assert.Equal("0", ini.ReadValue("Options", "SkipIntro"));
        Assert.Equal("0", ini.ReadValue("Options", "LoadDLCs"));
        Assert.Equal("0", ini.ReadValue("Options", "IncreasePtrNodes"));
        Assert.Equal("0", ini.ReadValue("Options", "MiscFixes"));
        Assert.Equal("0", ini.ReadValue("Options", "MPNikoCrashFix"));
        Assert.Equal("0", ini.ReadValue("Options", "NewFilesCompatibility"));
        Assert.Equal("0", ini.ReadValue("Options", "SMPA60Fix"));
        Assert.Equal("1", ini.ReadValue("Options", "BorderlessWindowed"));
        Assert.Equal("1", ini.ReadValue("Options", "DoNotPauseOnMinimize"));
        Assert.Equal("1", ini.ReadValue("Options", "BetterMPSync"));
    }

    [Fact]
    public void Apply_MultiplayerBoth_KeepsGtacExtrasAndFusionFixMinCompatibility()
    {
        string path = CreateIni();
        DowngradeOptions options = DowngradeOptionRules.WithMultiplayerTarget(
            DowngradeOptionRules.DefaultsFor(DowngradeMode.Multiplayer), MultiplayerTarget.Both);

        ZolikaPatchConfigurator.Apply(path, options);

        var ini = new IniEditorService(path);
        Assert.Equal("0", ini.ReadValue("Options", "FastLoading"));
        Assert.Equal("0", ini.ReadValue("Options", "RemoveGFWLUpdatePopup"));
        Assert.Equal("0", ini.ReadValue("Options", "SuperLODFix"));
        Assert.Equal("0", ini.ReadValue("Options", "SkipIntro"));
        Assert.Equal("1", ini.ReadValue("Options", "LoadDLCs"));
        Assert.Equal("1", ini.ReadValue("Options", "IncreasePtrNodes"));
        Assert.Equal("1", ini.ReadValue("Options", "BorderlessWindowed"));
        Assert.Equal("1", ini.ReadValue("Options", "DoNotPauseOnMinimize"));
    }

    [Fact]
    public void Apply_Patch1070_SetsVSyncFix()
    {
        string path = CreateIni();
        DowngradeOptions options = DowngradeOptionRules.WithVersion(
            DowngradeOptionRules.DefaultsFor(DowngradeMode.Multiplayer), GameVersion.Patch1070);

        ZolikaPatchConfigurator.Apply(path, options);

        Assert.Equal("1", new IniEditorService(path).ReadValue("Options", "VSyncFix"));
    }

    [Fact]
    public void Apply_IsNoOpWhenFileAlreadyMatches()
    {
        string path = _workspace.WriteFile(
            "ZolikaPatch.ini",
            "[Options]\nBetterMPSync=1\n");
        DowngradeOptions options = DowngradeOptionRules.DefaultsFor(DowngradeMode.Multiplayer) with
        {
            InstallFusionFix = false,
            InstallFusionFixMin = false
        };
        options = DowngradeOptionRules.Normalize(options);

        // First apply sets the remaining multiplayer options; second apply must not rewrite anything.
        ZolikaPatchConfigurator.Apply(path, options);
        string afterFirst = File.ReadAllText(path);
        bool changed = ZolikaPatchConfigurator.Apply(path, options);

        Assert.False(changed);
        Assert.Equal(afterFirst, File.ReadAllText(path));
    }
}
