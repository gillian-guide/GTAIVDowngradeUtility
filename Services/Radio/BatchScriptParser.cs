using System.Text;

namespace GTAIVDowngradeUtilityWPF.Services.Radio;

public enum BatchCommandKind
{
    Jptch,
    Rename,
    Delete,
    Copy,
    Move,
    MakeDirectory,
    ChangeDirectory,
    Unsupported
}

public sealed record BatchCommand(BatchCommandKind Kind, IReadOnlyList<string> Arguments, int LineNumber, string RawLine);

/// <summary>
/// Parses the small command subset used by radio downgrader install.bat scripts. Tokens are
/// split like cmd.exe does for quoted paths; comments, @echo and similar directives are ignored.
/// </summary>
public static class BatchScriptParser
{
    public static IReadOnlyList<BatchCommand> Parse(IEnumerable<string> lines)
    {
        var commands = new List<BatchCommand>();
        int lineNumber = 0;

        foreach (string line in lines)
        {
            lineNumber++;
            string trimmed = line.Trim();
            if (trimmed.Length == 0)
                continue;

            string lower = trimmed.ToLowerInvariant();
            if (lower.StartsWith("@echo", StringComparison.Ordinal) ||
                lower.StartsWith("echo", StringComparison.Ordinal) ||
                lower.StartsWith("rem ", StringComparison.Ordinal) ||
                lower.StartsWith("::", StringComparison.Ordinal) ||
                lower is "pause" or "@pause" or "cls" or "@cls" or "exit" or "@exit" or "exit /b" or
                    "setlocal" or "endlocal" or "setlocal enabledelayedexpansion" or "@setlocal" or
                    "setlocal enabledelayedexpansion & endlocal")
            {
                continue;
            }

            if (trimmed.StartsWith(':') || trimmed.StartsWith('@') && trimmed.StartsWith("@rem", StringComparison.OrdinalIgnoreCase))
                continue;

            List<string> tokens = Tokenize(trimmed);
            if (tokens.Count == 0)
                continue;

            string verb = tokens[0].TrimStart('@').ToLowerInvariant();
            List<string> arguments = tokens.Skip(1).ToList();

            BatchCommandKind kind = verb switch
            {
                "jptch" or "jptch.exe" => BatchCommandKind.Jptch,
                "rename" or "ren" => BatchCommandKind.Rename,
                "del" or "erase" => BatchCommandKind.Delete,
                "copy" => BatchCommandKind.Copy,
                "move" => BatchCommandKind.Move,
                "md" or "mkdir" => BatchCommandKind.MakeDirectory,
                "cd" or "chdir" => BatchCommandKind.ChangeDirectory,
                _ => BatchCommandKind.Unsupported
            };

            commands.Add(new BatchCommand(kind, arguments, lineNumber, trimmed));
        }

        return commands;
    }

    public static List<string> Tokenize(string line)
    {
        var tokens = new List<string>();
        var current = new StringBuilder();
        bool inQuotes = false;
        bool hasToken = false;

        foreach (char c in line)
        {
            if (c == '"')
            {
                inQuotes = !inQuotes;
                hasToken = true;
                continue;
            }

            if (char.IsWhiteSpace(c) && !inQuotes)
            {
                if (hasToken)
                {
                    tokens.Add(current.ToString());
                    current.Clear();
                    hasToken = false;
                }

                continue;
            }

            current.Append(c);
            hasToken = true;
        }

        if (hasToken)
            tokens.Add(current.ToString());

        return tokens;
    }
}
