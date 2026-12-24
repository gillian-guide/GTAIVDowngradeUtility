# Gillian's GTA IV Downgrade Utility

Semi-automatically downgrades your GTA IV installation to 1.0.8.0 or 1.0.7.0 and installs the selected
base mods. Built with .NET 10 and Avalonia 12 using MVVM.

## Usage
- Launch the tool. If `GTAIV.exe` is in the same folder as the utility, that folder is selected automatically.
  Otherwise select your game folder, the one that includes `GTAIV.exe`.
- If you plan to downgrade for singleplayer usage, stay on the same page. Otherwise, press `Switch to multiplayer`.
- Toggle things if your heart desires so. Default options are fine, usually. Don't use advanced mode unless you really need to.
- Press `Downgrade` and read the pop-out prompts if any appear.
- Done!

## Features
- Downgrading the game to 1.0.8.0 or 1.0.7.0 - quickly or fully.
- Singleplayer installs OpenPreCEPatch together with its XLivelessAddon companion (instead of the older
  ZolikaPatch). Multiplayer configurations keep using ZolikaPatch.
- XLivelessAddon can be installed on its own in singleplayer (uncheck `OpenPreCEPatch` in advanced mode) -
  no full downgrade is required. It is singleplayer-only and also works alongside GFWL compatibility.
- Separated options for singleplayer and multiplayer-oriented downgrading.
- Installing the base essential mods (FusionFix / FusionFix-GFWL / FusionFix-GFWLMin / Shader Fixes,
  ZMenu, XLivelessAddon). Steam achievements are mirrored by OpenPreCEPatch/XLivelessAddon, so the
  old separate Steam Achievements mod is no longer installed.
- GFWL multiplayer uses official FusionFix followed by the current
  [GFWL Patch](https://github.com/gillian-guide/GTAIV.EFLC.FusionFix-GFWL/releases/tag/v3.5.1-patch)
  extracted on top. The old full FusionFix-GFWL fork is no longer offered; FusionFix-GFWLMin remains
  only as an opt-in, labelled outdated fallback.
- Automatically backing up the files that could be potentially replaced.
- Cleaning up the game folder from potentially incompatible files before downgrading (they can be found in the backup).
- Taking the selected toggles into account to automatically adjust logic (the tool *shouldn't* let you make
  incompatible selections).
- Radio downgrade with FusionFix detects the restored radio case-insensitively (works on Linux/Proton file systems).
- The legacy radio downgrader (`Files\RadioDowngrade`) is applied directly by the tool: `install.bat` is parsed
  and its `jptch`, `rename`, `del`, `copy`, `move` and `md` commands are executed hidden and awaited. No batch
  window is launched, and a failing patch aborts the downgrade instead of silently continuing.
- All downloads are resolved from GitHub releases **by asset name** (never array index) and downloaded to the
  local `Files` cache before any game file is modified.
- All `.asi` mod plugins (OpenPreCEPatch, XLivelessAddon, ZolikaPatch, GFWL protection
  disabler, ZMenu) are installed into `plugins\`, with their paired INIs next to them. Non-ASI mod assets
  and the ASI loader DLL stay in the game root as required.
- File operations are safe and clean: downloads, INI edits and settings writes publish through temporary
  files; mod caches and backups are extracted/built in staging folders and swapped in with rollback;
  ZIP entries are validated against path traversal; temporary/stale artifacts are cleaned up; recursive
  deletes do not follow junctions/symlinks; the legacy radio installer removes its batch/patcher files.

## Features that require downloading
Downloads are one-time only (unless an update is detected for Ultimate ASI Loader, OpenPreCEPatch,
XLivelessAddon or FusionFix).
- Full downgrade
- Downgrade radio
- Any of the mods (OpenPreCEPatch/XLivelessAddon, FusionFix, UAL, ZMenu, Shader Fixes, redistributables)
- Base downgrade assets: if running from a source checkout without the `Files` pack, the tool fetches
  `BaseAssets.zip` from `GTAIVFullDowngradeAssets` automatically. If that is impossible it shows an error
  listing exactly which files are missing instead of crashing.

## Troubleshooting / notes
- **Antivirus warnings**: reports about `ZolikaPatch` being flagged are false positives from the bundled
  third-party mod, not the utility itself. The utility does not alter third-party binaries to evade heuristics.
- **FusionFix layout**: FusionFix archives are installed with their original layout (`plugins/`, `update/` and
  bundled files like `d3d9.dll`/`vulkan.dll`). Older flattened caches from the previous WPF build are refreshed
  automatically.
- **Steam Deck / Proton rendering or crash issues**: if you experience graphics regressions with a specific
  FusionFix/Proton combination, update FusionFix to the latest stable release and check the log. Upstream
  Steam Deck rendering behaviour could not be verified in this repository; report it with your log file.
- **Radio on Linux/Proton**: radio restoration is detected ignoring file-name casing.
- Logs are written to `GTAIVDowngradeUtilityLog.txt` next to the executable. Put a file called `DEBUG` next to
  the executable (or set `debugLogs` in the settings JSON) for debug-level logging.
- Settings are stored as JSON alongside the tool (`GTAIVDowngradeUtilityWPF.settings.json` next to the
  executable). Existing settings from an old installation's `GTAIVDowngradeUtilityWPF.dll.config` are
  imported once automatically; the release asset does not bundle any settings/config file.
- Option descriptions are shown as description-only hover tooltips, including on disabled options.

## Build
```
dotnet build GTAIVDowngradeUtilityWPF.csproj -c Debug
dotnet test Tests\GTAIVDowngradeUtilityWPF.Tests.csproj -c Debug
dotnet format GTAIVDowngradeUtilityWPF.sln --verify-no-changes
dotnet publish GTAIVDowngradeUtilityWPF.csproj -c Release -r win-x64 --self-contained true ^
  -p:PublishSingleFile=true -p:PublishTrimmed=true -p:TrimMode=link ^
  -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o publish
```

The release asset (`publish\GTAIVDowngradeUtilityWPF.zip`) contains the published executable plus the
same additional files previous releases shipped: the `Files` pack (`1070`/`1080` executables, GFWL files,
`Shared` base files including `binkw32.dll`, `ZolikaPatch`, legacy `XLivelessAddon`, `RadioDowngrade` folder)
but no settings/config file. `BaseAssets.zip` comes from the
`GTAIVFullDowngradeAssets` assets repository; the extra legacy `binkw32.dll` comes from the previous
release archive. Build it with:
```
pwsh ./scripts/build-release.ps1 -ExecutablePath ./publish/GTAIVDowngradeUtilityWPF.exe `
  -BaseAssetsZip path\to\BaseAssets.zip -LegacyReleaseZip path\to\previous-release.zip `
  -OutputZip ./publish/GTAIVDowngradeUtilityWPF.zip -ReleaseDirectory ./release
```

CI uploads the `release` directory directly as the Actions artifact, so the downloaded artifact ZIP has
`GTAIVDowngradeUtilityWPF.exe` and `Files/` at its root (no nested zip or duplicated executable).

## Contribution
Contribution is highly welcome. Option compatibility rules live in `Models/DowngradeOptionRules.cs`, network
packages in `Services/PackageService.cs` / `Services/RemoteAssetCatalog.cs`, and downgrade orchestration in
`Services/DowngradeService.cs`. Run the tests and formatting check before submitting changes.

## Attribution
Following packages were used to create this app:

- [Avalonia UI](https://docs.avaloniaui.net)
- [CommunityToolkit.Mvvm](https://www.nuget.org/packages/CommunityToolkit.Mvvm)
- [MessageBox.Avalonia](https://www.nuget.org/packages/MessageBox.Avalonia)
- [NLog](https://www.nuget.org/packages/NLog)
- [RedistributableChecker](https://github.com/bitbeans/RedistributableChecker) by bitbeans - checks for the installed VC++ redist.
- [xUnit](https://xunit.net) for the test suite.

Mods downloaded by the utility are credited to their respective authors:
[IV.EFLC.OpenPreCEPatch](https://github.com/gillian-guide/IV.EFLC.OpenPreCEPatch),
[XLivelessAddon](https://github.com/gillian-guide/XLivelessAddon),
[Ultimate ASI Loader](https://github.com/ThirteenAG/Ultimate-ASI-Loader),
[GTAIV.EFLC.FusionFix](https://github.com/ThirteenAG/GTAIV.EFLC.FusionFix) and the
[GFWL patches](https://github.com/gillian-guide/GTAIV.EFLC.FusionFix-GFWL).
