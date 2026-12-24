using GTAIVDowngradeUtilityWPF.Models;
using NLog;

namespace GTAIVDowngradeUtilityWPF.Services.Radio;

public sealed record NativeRadioResult(int JptchOperations, int FileOperations, int Warnings, IReadOnlyList<string> Messages);

/// <summary>
/// Applies the legacy (non-FusionFix) radio downgrader without launching a visible batch file.
/// The install.bat commands are executed one by one, hidden and awaited, and jptch failures are
/// treated as errors so the downgrade cannot silently continue with a half-patched radio.
/// </summary>
public sealed class NativeRadioInstaller
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
    private static readonly string[] RequiredEntries = ["install.bat", "jptch.exe", "pc", "common", "tlad", "tbogt"];

    private readonly IProcessRunner _processRunner;

    public NativeRadioInstaller(IProcessRunner processRunner)
    {
        _processRunner = processRunner;
    }

    public static bool IsCompleteSource(string sourceDirectory)
    {
        if (string.IsNullOrWhiteSpace(sourceDirectory) || !Directory.Exists(sourceDirectory))
            return false;

        return RequiredEntries.All(entry => EntryExists(sourceDirectory, entry));
    }

    private static bool EntryExists(string directory, string name)
    {
        if (File.Exists(Path.Combine(directory, name)) || Directory.Exists(Path.Combine(directory, name)))
            return true;

        try
        {
            return Directory.EnumerateFileSystemEntries(directory, "*", SearchOption.TopDirectoryOnly)
                .Any(path => string.Equals(Path.GetFileName(path), name, StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public async Task<NativeRadioResult> InstallAsync(
        string gameDirectory,
        string sourceDirectory,
        CancellationToken cancellationToken = default)
    {
        string fullGameDirectory = Path.GetFullPath(gameDirectory);
        string fullSourceDirectory = Path.GetFullPath(sourceDirectory);

        if (!IsCompleteSource(fullSourceDirectory))
        {
            throw new InvalidOperationException(
                $"The legacy radio downgrader files are incomplete in '{fullSourceDirectory}'. " +
                "Expected install.bat, jptch.exe and the pc, common, tlad and tbogt folders.");
        }

        Logger.Info(" Copying legacy radio downgrader files into the game folder...");
        FileSystemService.CopyFolder(fullSourceDirectory, fullGameDirectory);

        string batchPath = ResolveExisting(fullGameDirectory, "install.bat")
            ?? throw new FileNotFoundException("install.bat was not copied into the game folder.", fullGameDirectory);
        string jptchPath = ResolveExisting(fullGameDirectory, "jptch.exe")
            ?? throw new FileNotFoundException("jptch.exe was not copied into the game folder.", fullGameDirectory);

        try
        {
            IReadOnlyList<BatchCommand> commands = BatchScriptParser.Parse(await File.ReadAllLinesAsync(batchPath, cancellationToken));
            var messages = new List<string>();
            string currentDirectory = fullGameDirectory;
            int jptchCount = 0;
            int fileOperations = 0;
            int warnings = 0;

            void Warn(string message)
            {
                warnings++;
                messages.Add(message);
                Logger.Warn($" {message}");
            }

            foreach (BatchCommand command in commands)
            {
                cancellationToken.ThrowIfCancellationRequested();

                switch (command.Kind)
                {
                    case BatchCommandKind.ChangeDirectory:
                        {
                            string? target = command.Arguments.FirstOrDefault(argument =>
                                !argument.StartsWith('/') && !argument.StartsWith('-'));
                            if (target is null)
                                break;

                            string resolved = ResolveWithin(fullGameDirectory, currentDirectory, target);
                            if (Directory.Exists(resolved))
                                currentDirectory = resolved;
                            else
                                Warn($"install.bat line {command.LineNumber}: directory '{target}' was not found; staying in '{Path.GetRelativePath(fullGameDirectory, currentDirectory)}'.");
                            break;
                        }

                    case BatchCommandKind.Jptch:
                        {
                            if (command.Arguments.Count < 3)
                            {
                                throw new InvalidDataException(
                                    $"install.bat line {command.LineNumber} has an invalid jptch command: {command.RawLine}");
                            }

                            string firstInput = ResolveWithin(fullGameDirectory, currentDirectory, command.Arguments[0]);
                            string secondInput = ResolveWithin(fullGameDirectory, currentDirectory, command.Arguments[1]);
                            if (!File.Exists(firstInput) || !File.Exists(secondInput))
                            {
                                throw new FileNotFoundException(
                                    $"install.bat line {command.LineNumber}: a file needed for radio patching is missing " +
                                    $"({(File.Exists(firstInput) ? secondInput : firstInput)}).");
                            }

                            string workingDirectory = currentDirectory;
                            Logger.Info($" Radio patch: {Path.GetFileName(command.Arguments[0])} -> {Path.GetFileName(command.Arguments[2])}");
                            int exitCode = await _processRunner
                                .RunAsync(jptchPath, command.Arguments, workingDirectory, cancellationToken)
                                .ConfigureAwait(false);

                            if (exitCode != 0)
                            {
                                throw new InvalidOperationException(
                                    $"jptch failed with exit code {exitCode} while patching '{command.Arguments[0]}' " +
                                    $"(install.bat line {command.LineNumber}).");
                            }

                            jptchCount++;
                            break;
                        }

                    case BatchCommandKind.Rename:
                        {
                            if (command.Arguments.Count < 2)
                            {
                                Warn($"install.bat line {command.LineNumber}: rename needs two arguments; skipped.");
                                break;
                            }

                            string source = ResolveWithin(fullGameDirectory, currentDirectory, command.Arguments[0]);
                            string newName = command.Arguments[1];
                            string destination = Path.IsPathRooted(newName) ||
                                                 newName.Contains('\\') || newName.Contains('/')
                                ? ResolveWithin(fullGameDirectory, currentDirectory, newName)
                                : Path.Combine(Path.GetDirectoryName(source)!, newName);

                            EnsureWithin(fullGameDirectory, destination);

                            if (!File.Exists(source))
                            {
                                Warn($"install.bat line {command.LineNumber}: '{command.Arguments[0]}' was not found for renaming; skipped.");
                                break;
                            }

                            Logger.Info($" Radio file rename: {Path.GetFileName(source)} -> {Path.GetFileName(destination)}");
                            File.Move(source, destination, overwrite: false);
                            fileOperations++;
                            break;
                        }

                    case BatchCommandKind.Delete:
                        {
                            List<string> targets = command.Arguments.Where(argument => !IsSwitch(argument)).ToList();
                            if (targets.Count == 0)
                            {
                                Warn($"install.bat line {command.LineNumber}: del has no file arguments; skipped.");
                                break;
                            }

                            bool recursive = command.Arguments.Any(argument =>
                                argument.StartsWith('/') && argument.Contains('s', StringComparison.OrdinalIgnoreCase));

                            foreach (string target in targets)
                            {
                                bool deletedAny = false;
                                foreach (string path in ExpandTargets(fullGameDirectory, currentDirectory, target, recursive))
                                {
                                    Logger.Info($" Radio file delete: {Path.GetRelativePath(fullGameDirectory, path)}");
                                    File.Delete(path);
                                    fileOperations++;
                                    deletedAny = true;
                                }

                                // Missing files are optional: cmd.exe would report an error but keep running.
                                if (!deletedAny && !ContainsWildcard(target))
                                    Warn($"install.bat line {command.LineNumber}: '{target}' was not found for deletion; skipped.");
                            }

                            break;
                        }

                    case BatchCommandKind.Copy:
                    case BatchCommandKind.Move:
                        {
                            List<string> paths = command.Arguments.Where(argument => !IsSwitch(argument)).ToList();
                            if (paths.Count < 2)
                            {
                                Warn($"install.bat line {command.LineNumber}: {command.Kind.ToString().ToLowerInvariant()} needs source and destination; skipped.");
                                break;
                            }

                            string source = ResolveWithin(fullGameDirectory, currentDirectory, paths[^2]);
                            string destinationArgument = paths[^1];
                            string destination = ResolveWithin(fullGameDirectory, currentDirectory, destinationArgument);

                            if (!File.Exists(source))
                            {
                                Warn($"install.bat line {command.LineNumber}: source '{paths[^2]}' was not found; skipped.");
                                break;
                            }

                            if (Directory.Exists(destination) || destinationArgument.EndsWith('\\') || destinationArgument.EndsWith('/'))
                                destination = Path.Combine(destination, Path.GetFileName(source));

                            string? destinationDirectory = Path.GetDirectoryName(destination);
                            if (!string.IsNullOrEmpty(destinationDirectory))
                                Directory.CreateDirectory(destinationDirectory);

                            Logger.Info($" Radio file {command.Kind.ToString().ToLowerInvariant()}: {Path.GetRelativePath(fullGameDirectory, source)} -> {Path.GetRelativePath(fullGameDirectory, destination)}");
                            FileSystemService.CopyFileAtomic(source, destination, overwrite: true);
                            if (command.Kind == BatchCommandKind.Move)
                                File.Delete(source);

                            fileOperations++;
                            break;
                        }

                    case BatchCommandKind.MakeDirectory:
                        {
                            List<string> paths = command.Arguments.Where(argument => !IsSwitch(argument)).ToList();
                            foreach (string path in paths)
                                Directory.CreateDirectory(ResolveWithin(fullGameDirectory, currentDirectory, path));
                            fileOperations += paths.Count;
                            break;
                        }

                    default:
                        Warn($"install.bat line {command.LineNumber}: unsupported command '{command.RawLine}'; skipped.");
                        break;
                }
            }

            Logger.Info($" Legacy radio downgrade finished ({jptchCount} patches, {fileOperations} file operations, {warnings} warnings).");
            return new NativeRadioResult(jptchCount, fileOperations, warnings, messages);
        }
        finally
        {
            // The installer script and patcher executable are never needed by the game itself.
            TryDeleteInstallerArtifact(batchPath);
            TryDeleteInstallerArtifact(jptchPath);
        }
    }

    private static void TryDeleteInstallerArtifact(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Logger.Debug(ex, $" Could not clean installer artifact {path}.");
        }
    }

    private static bool IsSwitch(string argument) =>
        argument.StartsWith('/') || argument.StartsWith('-');

    private static bool ContainsWildcard(string value) => value.Contains('*') || value.Contains('?');

    private static IEnumerable<string> ExpandTargets(string root, string currentDirectory, string target, bool recursive)
    {
        if (!ContainsWildcard(target))
        {
            string path = ResolveWithin(root, currentDirectory, target);
            if (File.Exists(path))
                yield return path;
            yield break;
        }

        string? directoryPart = Path.GetDirectoryName(target);
        string pattern = Path.GetFileName(target);
        string searchDirectory = directoryPart is null
            ? currentDirectory
            : ResolveWithin(root, currentDirectory, directoryPart);

        if (!Directory.Exists(searchDirectory))
            yield break;

        foreach (string path in Directory.EnumerateFiles(
                     searchDirectory,
                     pattern,
                     recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly))
        {
            yield return path;
        }
    }

    private static string? ResolveExisting(string root, string fileName)
    {
        string direct = Path.Combine(root, fileName);
        if (File.Exists(direct))
            return direct;

        return Directory.EnumerateFiles(root, "*", SearchOption.TopDirectoryOnly)
            .FirstOrDefault(path => string.Equals(Path.GetFileName(path), fileName, StringComparison.OrdinalIgnoreCase));
    }

    private static string ResolveWithin(string root, string currentDirectory, string path)
    {
        string combined = Path.IsPathRooted(path) ? path : Path.Combine(currentDirectory, path);
        string full = Path.GetFullPath(combined);
        EnsureWithin(root, full);
        return full;
    }

    private static void EnsureWithin(string root, string path)
    {
        string normalizedRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)) + Path.DirectorySeparatorChar;
        string normalizedPath = Path.GetFullPath(path);
        if (!normalizedPath.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(Path.TrimEndingDirectorySeparator(normalizedPath), Path.TrimEndingDirectorySeparator(normalizedRoot), StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"install.bat tried to access a path outside the game folder: {path}");
        }
    }
}
