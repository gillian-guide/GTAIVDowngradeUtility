<#
.SYNOPSIS
Builds the complete GTAIVDowngradeUtilityWPF release asset.

.DESCRIPTION
Takes the newly published GTAIVDowngradeUtilityWPF.exe and combines it with the
same additional files the previous releases shipped (the Files pack containing
1080/1070 game executables, GFWL files, Shared base files, ZolikaPatch, the
legacy XLivelessAddon files, RadioDowngrade folder and the legacy App.config).

The previous release archive is only used as the source of that Files pack and
the legacy config; its old executable is ignored.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$ExecutablePath,

    [Parameter(Mandatory = $true)]
    [string]$LegacyReleaseZip,

    [Parameter(Mandatory = $true)]
    [string]$OutputZip
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$resolvedExecutable = (Resolve-Path -LiteralPath $ExecutablePath).Path
$resolvedLegacyZip = (Resolve-Path -LiteralPath $LegacyReleaseZip).Path
$outputFullPath = [System.IO.Path]::GetFullPath($OutputZip)
$stagingDirectory = Join-Path ([System.IO.Path]::GetTempPath()) ('GTAIVDowngradeUtilityWPF-release-' + [guid]::NewGuid().ToString('N'))

try {
    New-Item -ItemType Directory -Path $stagingDirectory -Force | Out-Null

    $legacyArchive = [System.IO.Compression.ZipFile]::OpenRead($resolvedLegacyZip)
    try {
        foreach ($entry in $legacyArchive.Entries) {
            $entryName = $entry.FullName
            $isFilesEntry = $entryName -eq 'Files/' -or $entryName.StartsWith('Files/')
            $isLegacyConfig = $entryName -eq 'GTAIVDowngradeUtilityWPF.dll.config'
            if (-not ($isFilesEntry -or $isLegacyConfig)) {
                continue
            }

            $destination = [System.IO.Path]::GetFullPath((Join-Path $stagingDirectory $entryName))
            $stagingPrefix = $stagingDirectory + [System.IO.Path]::DirectorySeparatorChar
            if (-not $destination.StartsWith($stagingPrefix, [System.StringComparison]::OrdinalIgnoreCase)) {
                throw "Unexpected entry in legacy release archive: $entryName"
            }

            if ([string]::IsNullOrEmpty($entry.Name)) {
                New-Item -ItemType Directory -Path $destination -Force | Out-Null
            }
            else {
                $parent = [System.IO.Path]::GetDirectoryName($destination)
                if ($parent) {
                    New-Item -ItemType Directory -Path $parent -Force | Out-Null
                }

                [System.IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $destination, $true)
            }
        }
    }
    finally {
        $legacyArchive.Dispose()
    }

    $requiredEntries = @(
        'Files/1070/GTAIV.exe',
        'Files/1080/GTAIV.exe',
        'Files/GFWL/1070/GTAIV.exe.cat',
        'Files/GFWL/1080/GTAIV.exe.cat',
        'Files/GFWL/Shared/GFWLProtectionDisabler2019.asi',
        'Files/Shared/PlayGTAIV.exe',
        'Files/Shared/binkw32.dll',
        'Files/Shared/play.dll',
        'Files/Shared/common/data/cdimages/script.img',
        'Files/Shared/common/text/american.gxt',
        'Files/XLivelessAddon/XLivelessAddon.asi',
        'Files/XLivelessAddon/XLivelessAddon.ini',
        'Files/ZolikaPatch/SteamAchievements.asi',
        'Files/ZolikaPatch/ZolikaPatch.asi',
        'Files/ZolikaPatch/ZolikaPatch.ini',
        'GTAIVDowngradeUtilityWPF.dll.config'
    )

    foreach ($required in $requiredEntries) {
        $requiredPath = Join-Path $stagingDirectory $required
        if (-not (Test-Path -LiteralPath $requiredPath -PathType Leaf)) {
            throw "Legacy release archive is missing required release file: $required"
        }
    }

    $radioDowngradeDirectory = Join-Path $stagingDirectory 'Files/RadioDowngrade'
    if (-not (Test-Path -LiteralPath $radioDowngradeDirectory -PathType Container)) {
        throw 'Legacy release archive is missing required release directory: Files/RadioDowngrade/'
    }

    Copy-Item -LiteralPath $resolvedExecutable -Destination (Join-Path $stagingDirectory 'GTAIVDowngradeUtilityWPF.exe') -Force

    $outputDirectory = [System.IO.Path]::GetDirectoryName($outputFullPath)
    if ($outputDirectory) {
        New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
    }

    if (Test-Path -LiteralPath $outputFullPath) {
        Remove-Item -LiteralPath $outputFullPath -Force
    }

    # Create entries manually so archives always use forward slashes on both Windows
    # PowerShell 5.1 and PowerShell 7, and include directory entries (including the empty
    # RadioDowngrade folder) exactly like the previous release assets.
    $stagingRoot = [System.IO.Path]::GetFullPath($stagingDirectory)
    $outputArchive = [System.IO.Compression.ZipFile]::Open(
        $outputFullPath,
        [System.IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($directory in Get-ChildItem -LiteralPath $stagingDirectory -Recurse -Directory) {
            $relativeDirectory = $directory.FullName.Substring($stagingRoot.Length).TrimStart('\', '/').Replace('\', '/') + '/'
            $outputArchive.CreateEntry($relativeDirectory, [System.IO.Compression.CompressionLevel]::NoCompression) | Out-Null
        }

        foreach ($file in Get-ChildItem -LiteralPath $stagingDirectory -Recurse -File) {
            $relativeFile = $file.FullName.Substring($stagingRoot.Length).TrimStart('\', '/').Replace('\', '/')
            [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
                $outputArchive,
                $file.FullName,
                $relativeFile,
                [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
        }
    }
    finally {
        $outputArchive.Dispose()
    }

    $outputArchive = [System.IO.Compression.ZipFile]::OpenRead($outputFullPath)
    try {
        $entryNames = @($outputArchive.Entries | ForEach-Object { $_.FullName })
        if ($entryNames -notcontains 'GTAIVDowngradeUtilityWPF.exe') {
            throw 'Built release archive does not contain the executable.'
        }

        foreach ($required in $requiredEntries) {
            if ($entryNames -notcontains $required) {
                throw "Built release archive is missing: $required"
            }
        }
    }
    finally {
        $outputArchive.Dispose()
    }

    $fileCount = @(Get-ChildItem -LiteralPath $stagingDirectory -Recurse -File).Count
    $sizeMb = [Math]::Round((Get-Item -LiteralPath $outputFullPath).Length / 1MB, 2)
    Write-Host "Built $outputFullPath ($sizeMb MB, $fileCount files including the executable)."
}
finally {
    if (Test-Path -LiteralPath $stagingDirectory) {
        Remove-Item -LiteralPath $stagingDirectory -Recurse -Force
    }
}
