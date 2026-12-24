using GTAIVDowngradeUtilityWPF.Services;

namespace GTAIVDowngradeUtilityWPF.Tests;

public sealed class IniEditorServiceTests : IDisposable
{
    private readonly TempWorkspace _workspace = new();

    public void Dispose() => _workspace.Dispose();

    [Fact]
    public void EditValue_PreservesCommentsSpacingAndInlineComments()
    {
        string path = _workspace.WriteFile(
            "ZolikaPatch.ini",
            "[Options]\r\n" +
            "; keep this comment\r\n" +
            "BorderlessWindowed = 1 // inline comment\r\n" +
            "SkipIntro=0\r\n" +
            "\r\n" +
            "[Other]\r\n" +
            "Value = abc\r\n");

        var ini = new IniEditorService(path);
        Assert.Equal("1", ini.ReadValue("Options", "BorderlessWindowed"));
        Assert.Equal("0", ini.ReadValue("options", "skipintro"));

        ini.EditValue("Options", "BorderlessWindowed", "0");
        ini.SaveFile();

        string saved = File.ReadAllText(path);
        Assert.Contains("; keep this comment\r\n", saved);
        Assert.Contains("BorderlessWindowed = 0 // inline comment\r\n", saved);
        Assert.Contains("SkipIntro=0\r\n", saved);
        Assert.Contains("[Other]\r\nValue = abc\r\n", saved);
        Assert.DoesNotContain("\n\n", saved.Replace("\r\n", "\n").Replace("0\n\n[Other]", "0\n[Other]"));
        Assert.DoesNotContain(
            Directory.EnumerateFiles(_workspace.Root),
            path => Path.GetFileName(path).Contains(".tmp", StringComparison.Ordinal));
    }

    [Fact]
    public void EditValue_AddsMissingKeyInsideExistingSectionBeforeTrailingComments()
    {
        string path = _workspace.WriteFile(
            "ZolikaPatch.ini",
            "[Options]\n" +
            "A = 1\n" +
            "; trailing comment\n" +
            "\n" +
            "[Other]\n" +
            "B=2\n");

        var ini = new IniEditorService(path);
        ini.EditValue("Options", "Missing", "0");
        ini.SaveFile();

        string[] lines = File.ReadAllLines(path);
        int missingIndex = Array.IndexOf(lines, "Missing = 0");
        int commentIndex = Array.IndexOf(lines, "; trailing comment");
        int otherIndex = Array.IndexOf(lines, "[Other]");
        Assert.True(missingIndex > 0);
        Assert.True(commentIndex > missingIndex);
        Assert.True(otherIndex > commentIndex);
        Assert.Contains("A = 1", lines);
        Assert.Contains("B=2", lines);
        Assert.Equal("0", new IniEditorService(path).ReadValue("Options", "Missing"));
    }

    [Fact]
    public void EditValue_AddsMissingSectionUsingUnspacedStyle()
    {
        string path = _workspace.WriteFile("test.ini", "[Options]\nA=1\n");

        var ini = new IniEditorService(path);
        ini.EditValue("NewSection", "Key", "Value");
        ini.SaveFile();

        string saved = File.ReadAllText(path);
        Assert.Contains("[NewSection]\nKey=Value", saved.Replace("\r\n", "\n"));
        Assert.Equal("Value", new IniEditorService(path).ReadValue("NewSection", "Key"));
    }

    [Fact]
    public void ReadValue_ReturnsDefaultForMissingSectionOrKey()
    {
        string path = _workspace.WriteFile("test.ini", "[Options]\nA=1\n");
        var ini = new IniEditorService(path);

        Assert.Equal("N/A", ini.ReadValue("Options", "Missing"));
        Assert.Equal("N/A", ini.ReadValue("Missing", "A"));
        Assert.Equal("N/A", new IniEditorService(Path.Combine(_workspace.Root, "nope.ini")).ReadValue("Options", "A"));
    }

    [Fact]
    public void SaveFile_DoesNotCreateFileWhenNothingLoadedOrEdited()
    {
        string path = Path.Combine(_workspace.Root, "new.ini");
        var ini = new IniEditorService(path);
        ini.SaveFile();
        Assert.False(File.Exists(path));
    }

    [Fact]
    public void SaveFile_PreservesLineFeedAndMissingTrailingNewline()
    {
        string path = _workspace.WriteFile("lf.ini", "[Options]\nKey = old");
        var ini = new IniEditorService(path);
        ini.EditValue("Options", "Key", "new");
        ini.SaveFile();

        Assert.Equal("[Options]\nKey = new", File.ReadAllText(path));
    }

    [Fact]
    public void EditValueAnySection_EditsWhereverKeyLivesAndDoesNotCreateWithoutFallback()
    {
        string path = _workspace.WriteFile(
            "opcep.ini",
            "[GRAPHICS]\nCutsceneFixes = 1 // comment\n[STABILITY]\nSMPA60Fix = 1\n");

        var ini = new IniEditorService(path);
        Assert.True(ini.ContainsKey("CutsceneFixes"));
        Assert.Equal("1", ini.ReadValueAnySection("CutsceneFixes"));
        Assert.True(ini.EditValueAnySection("CutsceneFixes", "0"));
        Assert.False(ini.EditValueAnySection("NotThere", "0"));
        Assert.True(ini.EditValueAnySection("NotThere", "1", "STABILITY"));
        ini.SaveFile();

        var reloaded = new IniEditorService(path);
        Assert.Equal("0", reloaded.ReadValue("GRAPHICS", "CutsceneFixes"));
        Assert.Contains("CutsceneFixes = 0 // comment", File.ReadAllText(path));
        Assert.Equal("1", reloaded.ReadValue("STABILITY", "NotThere"));
    }
}
