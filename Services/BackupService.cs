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

        if (Directory.Exists(backupFolder) && clearExisting)
            FileSystemService.ClearDirectory(backupFolder);

        Directory.CreateDirectory(backupFolder);

        var counter = new CopyCounter();

        foreach (string file in Directory.EnumerateFiles(gameDirectory))
        {
            string destination = Path.Combine(backupFolder, Path.GetFileName(file));
            File.Copy(file, destination, overwrite: true);
            counter.Copied++;
        }

        string pluginsFolder = Path.Combine(gameDirectory, "plugins");
        if (Directory.Exists(pluginsFolder))
            FileSystemService.CopyFolder(pluginsFolder, Path.Combine(backupFolder, "plugins"));
        else
            counter.Skipped++;

        foreach (string shaderFolder in ShaderFolders)
        {
            foreach (string shaderFile in ShaderFiles)
            {
                CopyIfExists(
                    Path.Combine(gameDirectory, "common", "shaders", shaderFolder, shaderFile),
                    Path.Combine(backupFolder, "common", "shaders", shaderFolder, shaderFile),
                    counter);
            }
        }

        CopyIfExists(
            Path.Combine(gameDirectory, "common", "data", "cdimages", "script.img"),
            Path.Combine(backupFolder, "common", "data", "cdimages", "script.img"),
            counter);
        CopyIfExists(
            Path.Combine(gameDirectory, "common", "data", "cdimages", "script_network.img"),
            Path.Combine(backupFolder, "common", "data", "cdimages", "script_network.img"),
            counter);
        CopyIfExists(
            Path.Combine(gameDirectory, "common", "data", "frontend_menus.xml"),
            Path.Combine(backupFolder, "common", "data", "frontend_menus.xml"),
            counter);

        string textFolder = Path.Combine(gameDirectory, "common", "text");
        if (Directory.Exists(textFolder))
            FileSystemService.CopyFolder(textFolder, Path.Combine(backupFolder, "common", "text"));
        else
            counter.Skipped++;

        if (includeAudio)
        {
            foreach (string fileName in RadioSfxFiles)
            {
                CopyIfExists(
                    Path.Combine(gameDirectory, "pc", "audio", "sfx", fileName),
                    Path.Combine(backupFolder, "pc", "audio", "sfx", fileName),
                    counter);
            }

            foreach (string fileName in RadioConfigFiles)
            {
                CopyIfExists(
                    Path.Combine(gameDirectory, "pc", "audio", "config", fileName),
                    Path.Combine(backupFolder, "pc", "audio", "config", fileName),
                    counter);
            }
        }

        Logger.Info($" Backup complete ({counter.Copied} files copied, {counter.Skipped} optional files skipped).");
        return new BackupSummary(counter.Copied, counter.Skipped);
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

        File.Copy(source, destination, overwrite: true);
        counter.Copied++;
    }

    private sealed class CopyCounter
    {
        public int Copied;
        public int Skipped;
    }
}
