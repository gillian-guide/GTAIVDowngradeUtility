using GTAIVDowngradeUtilityWPF.Models;
using NLog;

namespace GTAIVDowngradeUtilityWPF.Services;

/// <summary>
/// Backs up every file the downgrade can replace. Optional files that do not exist in a
/// particular installation are counted and skipped instead of aborting the backup.
/// </summary>
public static class BackupService
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

    private static readonly string[] ShaderFiles =
    [
        "gpuptfx_simplerender.fxc",
        "gpuptfx_update.fxc",
        "gta_rmptfx_litsprite.fxc",
        "gta_trees.fxc",
        "rage_atmoscatt_clouds.fxc",
        "rage_billboard_nobump.fxc",
        "rage_bink.fxc",
        "rage_perlinnoise.fxc",
        "rmptfx_collision.fxc",
        "rmptfx_default.fxc",
        "rmptfx_litsprite.fxc"
    ];

    private static readonly string[] ShaderFolders =
    [
        "win32_30",
        "win32_30_atidx10",
        "win32_30_low_ati",
        "win32_30_nv6",
        "win32_30_nv7",
        "win32_30_nv8"
    ];

    private static readonly string[] RadioSfxFiles =
    [
        "LOADING.rpf",
        "radio_afro_beat.rpf",
        "radio_beat_95.rpf",
        "radio_classical_ambient.rpf",
        "radio_dance_rock.rpf",
        "radio_extratracks.rpf",
        "radio_hardcore.rpf",
        "radio_k109_the_studio.rpf",
        "radio_liberty_rock.rpf",
        "radio_ny_classics.rpf",
        "radio_san_juan_sounds.rpf",
        "radio_the_vibe.rpf",
        "radio_vladivostok.rpf"
    ];

    private static readonly string[] RadioConfigFiles =
    [
        "CATEGORIES.DAT15",
        "CURVES.DAT12",
        "GAME.DAT16",
        "rpf.xml",
        "SOUNDS.DAT15",
        "speech.dat"
    ];

    public static BackupSummary CreateBackup(string gameDirectory, bool includeAudio, bool clearExisting)
    {
        Logger.Debug(" Starting backup...");
        string backupFolder = Path.Combine(gameDirectory, "backup");
        string stagingFolder = Path.Combine(
            gameDirectory,
            "backup.staging-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(stagingFolder);

        var counter = new CopyCounter();

        try
        {
            // Preserve an existing backup when replacing is disabled; clearExisting starts fresh.
            if (!clearExisting && Directory.Exists(backupFolder))
                FileSystemService.CopyFolder(backupFolder, stagingFolder);

            foreach (string file in Directory.EnumerateFiles(gameDirectory))
            {
                string destination = Path.Combine(stagingFolder, Path.GetFileName(file));
                FileSystemService.CopyFileAtomic(file, destination);
                counter.Copied++;
            }

            string pluginsFolder = Path.Combine(gameDirectory, "plugins");
            if (Directory.Exists(pluginsFolder))
                FileSystemService.CopyFolder(pluginsFolder, Path.Combine(stagingFolder, "plugins"));
            else
                counter.Skipped++;

            foreach (string shaderFolder in ShaderFolders)
            {
                foreach (string shaderFile in ShaderFiles)
                {
                    CopyIfExists(
                        Path.Combine(gameDirectory, "common", "shaders", shaderFolder, shaderFile),
                        Path.Combine(stagingFolder, "common", "shaders", shaderFolder, shaderFile),
                        counter);
                }
            }

            CopyIfExists(
                Path.Combine(gameDirectory, "common", "data", "cdimages", "script.img"),
                Path.Combine(stagingFolder, "common", "data", "cdimages", "script.img"),
                counter);
            CopyIfExists(
                Path.Combine(gameDirectory, "common", "data", "cdimages", "script_network.img"),
                Path.Combine(stagingFolder, "common", "data", "cdimages", "script_network.img"),
                counter);
            CopyIfExists(
                Path.Combine(gameDirectory, "common", "data", "frontend_menus.xml"),
                Path.Combine(stagingFolder, "common", "data", "frontend_menus.xml"),
                counter);

            string textFolder = Path.Combine(gameDirectory, "common", "text");
            if (Directory.Exists(textFolder))
                FileSystemService.CopyFolder(textFolder, Path.Combine(stagingFolder, "common", "text"));
            else
                counter.Skipped++;

            if (includeAudio)
            {
                foreach (string fileName in RadioSfxFiles)
                {
                    CopyIfExists(
                        Path.Combine(gameDirectory, "pc", "audio", "sfx", fileName),
                        Path.Combine(stagingFolder, "pc", "audio", "sfx", fileName),
                        counter);
                }

                foreach (string fileName in RadioConfigFiles)
                {
                    CopyIfExists(
                        Path.Combine(gameDirectory, "pc", "audio", "config", fileName),
                        Path.Combine(stagingFolder, "pc", "audio", "config", fileName),
                        counter);
                }
            }

            // Swap the completed staging folder into place; the previous backup is only removed
            // after the new one is safely moved in, and is restored if the move fails.
            string? previousBackup = null;
            if (Directory.Exists(backupFolder))
            {
                previousBackup = backupFolder + ".old-" + Guid.NewGuid().ToString("N");
                Directory.Move(backupFolder, previousBackup);
            }

            try
            {
                Directory.Move(stagingFolder, backupFolder);
            }
            catch
            {
                if (previousBackup is not null &&
                    Directory.Exists(previousBackup) &&
                    !Directory.Exists(backupFolder))
                {
                    try
                    {
                        Directory.Move(previousBackup, backupFolder);
                    }
                    catch (Exception rollbackException) when (rollbackException is IOException or UnauthorizedAccessException)
                    {
                        Logger.Error(rollbackException, " Could not restore the previous backup after a failed swap.");
                    }
                }

                throw;
            }

            if (previousBackup is not null)
                TryDeleteDirectory(previousBackup);

            Logger.Info($" Backup complete ({counter.Copied} files copied, {counter.Skipped} optional files skipped).");
            return new BackupSummary(counter.Copied, counter.Skipped);
        }
        finally
        {
            TryDeleteDirectory(stagingFolder);
        }
    }

    private static void CopyIfExists(string source, string destination, CopyCounter counter)
    {
        if (!File.Exists(source))
        {
            counter.Skipped++;
            Logger.Debug($" Backup skipped missing optional file: {source}");
            return;
        }

        string? destinationDirectory = Path.GetDirectoryName(destination);
        if (!string.IsNullOrEmpty(destinationDirectory))
            Directory.CreateDirectory(destinationDirectory);

        FileSystemService.CopyFileAtomic(source, destination);
        counter.Copied++;
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
                FileSystemService.DeleteDirectoryTree(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Logger.Debug(ex, $" Could not clean temporary backup directory {path}.");
        }
    }

    private sealed class CopyCounter
    {
        public int Copied;
        public int Skipped;
    }
}
