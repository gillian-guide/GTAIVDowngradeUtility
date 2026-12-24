# Gillian's GTA IV Downgrade Utility

Semi-automatically downgrades your GTA IV installation to 1.0.8.0 or 1.0.7.0 and installs the selected base mods.

## Usage
- Launch the tool. If `GTAIV.exe` is in the same folder as the utility, that folder is selected automatically.
  Otherwise select your game folder, the one that includes `GTAIV.exe`.
- If you plan to downgrade for singleplayer usage, stay on the same page. Otherwise, press `Switch to multiplayer`.
- Toggle things if your heart desires so. Default options are fine, usually. Don't use advanced mode unless you really need to.
- Press `Downgrade` and read the pop-out prompts if any appear.
- Done!

## Features
- Downgrading the game to 1.0.8.0 or 1.0.7.0 - quickly or fully.
- Separated options for singleplayer and multiplayer-oriented downgrading.
- Installing the base essential mods (FusionFix / FusionFix-GFWL / FusionFix-GFWLMin / Shader Fixes, ZMenu, XLivelessAddon where supported).
- Automatically backing up the files that could be potentially replaced.
- Cleaning up the game folder from potentially incompatible files before downgrading (they can be found in the backup).
- Taking the selected toggles into account to automatically adjust logic (the tool *shouldn't* let you make incompatible selections).
- Radio downgrade with FusionFix detects the restored radio case-insensitively (works on Linux/Proton file systems).
- The legacy radio downgrader is applied directly by the tool.

## Features that require downloading
Downloads are one-time only (unless an update is detected for Ultimate ASI Loader, OpenPreCEPatch,
XLivelessAddon or FusionFix).
- Full downgrade
- Downgrade radio
- Any of the mods (OpenPreCEPatch/XLivelessAddon, FusionFix, UAL, ZMenu, Shader Fixes, redistributables)
- Base downgrade assets: if running from a source checkout without the `Files` pack, the tool fetches
  `BaseAssets.zip` from `GTAIVFullDowngradeAssets` automatically. If that is impossible it shows an error
  listing exactly which files are missing instead of crashing.

## Build
```
dotnet build GTAIVDowngradeUtilityWPF.csproj -c Debug
dotnet test Tests\GTAIVDowngradeUtilityWPF.Tests.csproj -c Debug
dotnet format GTAIVDowngradeUtilityWPF.sln --verify-no-changes
dotnet publish GTAIVDowngradeUtilityWPF.csproj -c Release -r win-x64 --self-contained true ^
  -p:PublishSingleFile=true -p:PublishTrimmed=true -p:TrimMode=link ^
  -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o publish
```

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
