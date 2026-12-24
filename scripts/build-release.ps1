<#
.SYNOPSIS
Builds the complete GTAIVDowngradeUtilityWPF release asset.

.DESCRIPTION
Combines the newly published GTAIVDowngradeUtilityWPF.exe with:

  * BaseAssets.zip from gillian-guide/GTAIVFullDowngradeAssets (the Files pack:
    1070/1080 executables, GFWL files, Shared base files, RadioDowngrade folder,
    ZolikaPatch and legacy XLivelessAddon files).
  * The one additional legacy release item that BaseAssets.zip does not carry:
    Files/Shared/binkw32.dll, taken from the previous v3.2.1 release archive.

Settings live next to the tool at runtime, so no settings/config file is bundled in the
release asset.

The old executable from the legacy archive is ignored.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$ExecutablePath,

    [Parameter(Mandatory = $true)]
    [string]$BaseAssetsZip,

    [Parameter(Mandatory = $true)]
    [string]$LegacyReleaseZip,

    [Parameter(Mandatory = $true)]
    [string]$OutputZip,

    # Optional persistent release layout directory (exe + Files at its root). CI uploads this
    # directory directly as the artifact, so the artifact zip contains no nested zip/duplicate exe.
    [string]$ReleaseDirectory
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$resolvedExecutable = (Resolve-Path -LiteralPath $ExecutablePath).Path
$resolvedBaseAssetsZip = (Resolve-Path -LiteralPath $BaseAssetsZip).Path
$resolvedLegacyZip = (Resolve-Path -LiteralPath $LegacyReleaseZip).Path
$outputFullPath = [System.IO.Path]::GetFullPath($OutputZip)
$useTemporaryStaging = [string]::IsNullOrWhiteSpace($ReleaseDirectory)
if ($useTemporaryStaging) {
    $stagingDirectory = Join-Path ([System.IO.Path]::GetTempPath()) ('GTAIVDowngradeUtilityWPF-release-' + [guid]::NewGuid().ToString('N'))
}
else {
    $stagingDirectory = [System.IO.Path]::GetFullPath($ReleaseDirectory)
}
$stagingPrefix = $stagingDirectory + [System.IO.Path]::DirectorySeparatorChar

function Get-StagingDestination([string]$relativePath) {
    $destination = [System.IO.Path]::GetFullPath((Join-Path $stagingDirectory $relativePath))
    if (-not $destination.StartsWith($stagingPrefix, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "Unexpected entry path outside staging directory: $relativePath"
    }
    return $destination
}

try {
    if (-not $useTemporaryStaging -and (Test-Path -LiteralPath $stagingDirectory)) {
        Remove-Item -LiteralPath $stagingDirectory -Recurse -Force
    }
    New-Item -ItemType Directory -Path $stagingDirectory -Force | Out-Null

    # 1) Extract the Files pack from the assets repository's BaseAssets.zip into Files/.
    $baseArchive = [System.IO.Compression.ZipFile]::OpenRead($resolvedBaseAssetsZip)
    try {
        foreach ($entry in $baseArchive.Entries) {
            $entryName = $entry.FullName.TrimStart('/')
            if ([string]::IsNullOrWhiteSpace($entryName)) {
                continue
            }

            $relativePath = if ($entryName.StartsWith('Files/')) { $entryName } else { 'Files/' + $entryName }
            $destination = Get-StagingDestination $relativePath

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
        $baseArchive.Dispose()
    }

    # 2) Extract the legacy-only binkw32.dll from the previous full release archive.
    $legacyExtras = @(
        'Files/Shared/binkw32.dll'
    )
    $legacyArchive = [System.IO.Compression.ZipFile]::OpenRead($resolvedLegacyZip)
    try {
        foreach ($entry in $legacyArchive.Entries) {
            if ($legacyExtras -notcontains $entry.FullName -or [string]::IsNullOrEmpty($entry.Name)) {
                continue
            }

            $destination = Get-StagingDestination $entry.FullName
            $parent = [System.IO.Path]::GetDirectoryName($destination)
            if ($parent) {
                New-Item -ItemType Directory -Path $parent -Force | Out-Null
            }

            [System.IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $destination, $true)
        }
    }
    finally {
        $legacyArchive.Dispose()
    }

    $requiredEntries = @(
        'Files/1070/GTAIV.exe',
        'Files/1080/GTAIV.exe',
        'Files/GFWL/1070/GTAIV.exe.cat',
        'Files/GFWL/1070/GTAIV.exe.cfg',
        'Files/GFWL/1080/GTAIV.exe.cat',
        'Files/GFWL/1080/GTAIV.exe.cfg',
        'Files/GFWL/Shared/GFWLProtectionDisabler2019.asi',
        'Files/GFWL/Shared/GTAIV.exe.cdf',
        'Files/Shared/PlayGTAIV.exe',
        'Files/Shared/binkw32.dll',
        'Files/Shared/play.dll',
        'Files/Shared/common/data/cdimages/script.img',
        'Files/Shared/common/text/american.gxt',
        'Files/Shared/common/text/french.gxt',
        'Files/Shared/common/text/german.gxt',
        'Files/Shared/common/text/italian.gxt',
        'Files/Shared/common/text/japanese.gxt',
        'Files/Shared/common/text/spanish.gxt',
        'Files/XLivelessAddon/XLivelessAddon.asi',
        'Files/XLivelessAddon/XLivelessAddon.ini',
        'Files/ZolikaPatch/SteamAchievements.asi',
        'Files/ZolikaPatch/ZolikaPatch.asi',
        'Files/ZolikaPatch/ZolikaPatch.ini'
    )

    foreach ($required in $requiredEntries) {
        $requiredPath = Join-Path $stagingDirectory $required
        if (-not (Test-Path -LiteralPath $requiredPath -PathType Leaf)) {
            throw "Release inputs are missing required file: $required"
        }
    }

    $radioDowngradeDirectory = Join-Path $stagingDirectory 'Files/RadioDowngrade'
    if (-not (Test-Path -LiteralPath $radioDowngradeDirectory -PathType Container)) {
        throw 'Release inputs are missing required directory: Files/RadioDowngrade/'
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

        if ($entryNames -contains 'GTAIVDowngradeUtilityWPF.dll.config' -or
            $entryNames -contains 'GTAIVDowngradeUtilityWPF.settings.json') {
            throw 'Built release archive must not bundle a settings/config file.'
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
    if ($useTemporaryStaging -and (Test-Path -LiteralPath $stagingDirectory)) {
        Remove-Item -LiteralPath $stagingDirectory -Recurse -Force
    }
}
