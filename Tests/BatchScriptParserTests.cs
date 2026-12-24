using GTAIVDowngradeUtilityWPF.Services.Radio;

namespace GTAIVDowngradeUtilityWPF.Tests;

public sealed class BatchScriptParserTests
{
    [Fact]
    public void Parse_RecognizesSupportedCommandsAndIgnoresBatchNoise()
    {
        string[] lines =
        [
            "@echo off",
            "rem comment",
            ":: another comment",
            "",
            "echo hello",
            "jptch.exe \"regular\\patch.bin\" \"target.bin\" \"output file.bin\"",
            "rename \"old name.txt\" \"new name.txt\"",
            "del /q temp.tmp",
            "copy /Y source.txt \"dest dir\\result.txt\"",
            "move movement.txt sub\\moved.txt",
            "md newdir",
            "cd sub",
            "pause",
            "mysterycommand arg1"
        ];

        IReadOnlyList<BatchCommand> commands = BatchScriptParser.Parse(lines);

        Assert.Collection(
            commands,
            command =>
            {
                Assert.Equal(BatchCommandKind.Jptch, command.Kind);
                Assert.Equal(["regular\\patch.bin", "target.bin", "output file.bin"], command.Arguments);
                Assert.Equal(6, command.LineNumber);
            },
            command =>
            {
                Assert.Equal(BatchCommandKind.Rename, command.Kind);
                Assert.Equal(["old name.txt", "new name.txt"], command.Arguments);
            },
            command =>
            {
                Assert.Equal(BatchCommandKind.Delete, command.Kind);
                Assert.Equal(["/q", "temp.tmp"], command.Arguments);
            },
            command =>
            {
                Assert.Equal(BatchCommandKind.Copy, command.Kind);
                Assert.Equal(["/Y", "source.txt", "dest dir\\result.txt"], command.Arguments);
            },
            command =>
            {
                Assert.Equal(BatchCommandKind.Move, command.Kind);
                Assert.Equal(["movement.txt", "sub\\moved.txt"], command.Arguments);
            },
            command =>
            {
                Assert.Equal(BatchCommandKind.MakeDirectory, command.Kind);
                Assert.Equal(["newdir"], command.Arguments);
            },
            command =>
            {
                Assert.Equal(BatchCommandKind.ChangeDirectory, command.Kind);
                Assert.Equal(["sub"], command.Arguments);
            },
            command =>
            {
                Assert.Equal(BatchCommandKind.Unsupported, command.Kind);
                Assert.Equal("mysterycommand arg1", command.RawLine);
                Assert.Equal(14, command.LineNumber);
            });
    }

    [Fact]
    public void Tokenize_HandlesQuotedPathsWithSpaces()
    {
        Assert.Equal(
            ["rename", "old file.txt", "new file.txt"],
            BatchScriptParser.Tokenize("rename \"old file.txt\" \"new file.txt\""));
    }
}
