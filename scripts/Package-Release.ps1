#Requires -Version 5.1
<#
.SYNOPSIS
    Bundles a built GoTweaks package into the release zip layout.

.DESCRIPTION
    Takes a built AppPackages folder (defaults to the newest one) and
    produces GoTweaks_Release_<version>.zip with this structure:

      GoTweaks_Release_<version>.zip
      ├── XboxGamingBarPackage_<version>.zip     full installer: msixbundle +
      │                                          Dependencies + Install GoTweaks.ps1 +
      │                                          Add-AppDevPackage.ps1 (fresh installs)
      ├── XboxGamingBarPackage_<version>_x64.msixbundle
      │                                          bare bundle (existing users
      │                                          just updating)
      └── Uninstall-GoTweaks.ps1                 clean uninstall + system
                                                 restoration script

.PARAMETER PackageFolder
    Path to a specific built package folder
    (e.g. ...\AppPackages\XboxGamingBarPackage_0.3.2563.0_Test).
    Defaults to the newest folder under XboxGamingBarPackage\AppPackages.

.PARAMETER OutputDir
    Where to write the release zip. Defaults to the repo's 'dist' folder.

.PARAMETER NewCertificate
    Use for the first release signed with a new certificate. Existing users don't trust it yet,
    so their in-app updater can't install the bundle, and up to V15.2 the updater also shuts the
    helper down when that fails. The bundle ships as .appxbundle (same format), which those
    updaters don't look for, and no bare bundle is included. Users run the installer once.
    Keep using it while V15.2 is still in use, and attach the .msixbundle to the release as a
    second file: 16.0.0 updates from that one, later versions can read both.

.EXAMPLE
    .\Package-Release.ps1
    .\Package-Release.ps1 -PackageFolder ..\XboxGamingBarPackage\AppPackages\XboxGamingBarPackage_0.3.2600.0_Test
#>
[CmdletBinding()]
param(
    [string]$PackageFolder,
    [string]$OutputDir,
    [switch]$NewCertificate
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot

if (-not $PackageFolder) {
    $appPackages = Join-Path $repoRoot 'XboxGamingBarPackage\AppPackages'
    $PackageFolder = Get-ChildItem $appPackages -Directory |
        Where-Object { $_.Name -match '^XboxGamingBarPackage_[\d.]+_(Debug_)?Test$' } |
        Sort-Object LastWriteTime -Descending |
        Select-Object -First 1 -ExpandProperty FullName
    if (-not $PackageFolder) { throw "No built package folder found under $appPackages - build first." }
}

if (-not (Test-Path -LiteralPath $PackageFolder -PathType Container)) { throw "Package folder not found: $PackageFolder" }
$PackageFolder = (Get-Item -LiteralPath $PackageFolder).FullName
if ((Split-Path -Leaf $PackageFolder) -match 'Debug') { throw "Cannot release a Debug folder: $PackageFolder" }

$bundles = @(Get-ChildItem -LiteralPath $PackageFolder -File -Filter '*.msixbundle')
if ($bundles.Name -match 'Debug') { throw "Cannot release a Debug bundle in $PackageFolder" }
if ($bundles.Count -ne 1) { throw "Expected exactly one .msixbundle in $PackageFolder" }
$bundle = $bundles[0]

# Check the actual signer before creating or replacing any release files.
$signature = Get-AuthenticodeSignature -LiteralPath $bundle.FullName
$signer = $signature.SignerCertificate
if (-not $signer) { throw "Cannot read the signer of $($bundle.Name)" }
$now = Get-Date
if ($signer.NotAfter -le $now) { throw "Signing certificate expired on $($signer.NotAfter)" }
if ($signer.NotAfter -lt $now.AddDays(60)) { throw "Signing certificate has less than 60 days left (expires $($signer.NotAfter))" }
if (-not $signature.TimeStamperCertificate) { throw "Missing timestamp on $($bundle.Name). Re-sign with a timestamp." }

$certificates = @(Get-ChildItem -LiteralPath $PackageFolder -File -Filter '*.cer')
if ($certificates.Count -ne 1) { throw "Expected one .cer for fresh installs in $PackageFolder" }
$cert = Get-PfxCertificate -FilePath $certificates[0].FullName
if ($cert.Thumbprint -ne $signer.Thumbprint) { throw "The .cer does not match the bundle signer." }

if ($bundle.Name -notmatch '_([\d.]+)_') { throw "Could not parse version from $($bundle.Name)" }
$version = $Matches[1]
if ($version -notmatch '^(\d+\.\d+\.\d+)\.0$') { throw "$version is a test build. For a release, set X.Y.Z.0 in Package.appxmanifest and build again." }
$version = $Matches[1]
Write-Host "Tag this release v$version" -ForegroundColor Cyan

if (-not $OutputDir) { $OutputDir = Join-Path $repoRoot 'dist' }
New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null

$staging = Join-Path $env:TEMP "GoTweaksRelease_$version"
if (Test-Path $staging) { Remove-Item $staging -Recurse -Force }
New-Item -ItemType Directory -Path $staging | Out-Null

Write-Host "Packaging GoTweaks $version from $PackageFolder" -ForegroundColor Cyan

if ($NewCertificate) {
    # One flat zip: extract, then double-click Install.cmd.
    $flat = Join-Path $staging 'GoTweaks'
    New-Item -ItemType Directory -Path $flat | Out-Null
    Copy-Item -Path (Join-Path $PackageFolder '*') -Destination $flat -Recurse -Exclude '*.appxsym', 'Install.ps1', 'Install.exe', 'Add-AppDevPackage*', 'TelemetryDependencies'
    Get-ChildItem -LiteralPath $flat -Filter '*.msixbundle' | Rename-Item -NewName { [IO.Path]::ChangeExtension($_.Name, '.appxbundle') }
    Copy-Item -LiteralPath (Join-Path $repoRoot 'XboxGamingBarPackage\InstallTemplate\Install GoTweaks.ps1') -Destination $flat -Force
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Uninstall-GoTweaks.ps1') -Destination $flat
    Set-Content -LiteralPath (Join-Path $flat 'Install.cmd') -Encoding ASCII -Value '@powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Install GoTweaks.ps1"'

    $releaseZip = Join-Path $OutputDir "GoTweaks_Installer_$version.zip"
    if (Test-Path -LiteralPath $releaseZip) { Remove-Item -LiteralPath $releaseZip -Force }
    Compress-Archive -Path (Join-Path $flat '*') -DestinationPath $releaseZip -CompressionLevel Optimal
    Remove-Item -LiteralPath $staging -Recurse -Force
    Write-Host "Done: $releaseZip" -ForegroundColor Green
    return
}

# 1. Inner zip: the whole package folder (fresh-install path).
$innerZip = Join-Path $staging "XboxGamingBarPackage_$version.zip"
Write-Host "  creating full-installer zip..."
$files = @(Get-ChildItem -LiteralPath $PackageFolder | Select-Object -ExpandProperty FullName)
if (-not (Test-Path -LiteralPath (Join-Path $PackageFolder 'Install GoTweaks.ps1') -PathType Leaf)) {
    $files += Join-Path $repoRoot 'XboxGamingBarPackage\InstallTemplate\Install GoTweaks.ps1'
}

# The build normally compiles the script with ps2exe. Keep a double-click
# entry point even when that step was skipped.
$launcher = Join-Path $staging 'Install.cmd'
if (-not (Test-Path -LiteralPath (Join-Path $PackageFolder 'Install.exe') -PathType Leaf) -and
    -not (Test-Path -LiteralPath (Join-Path $PackageFolder 'Install.cmd') -PathType Leaf)) {
    Set-Content -LiteralPath $launcher -Encoding ASCII -Value '@powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Install GoTweaks.ps1"'
    $files += $launcher
}
Compress-Archive -LiteralPath $files -DestinationPath $innerZip -CompressionLevel Optimal
if (Test-Path -LiteralPath $launcher) { Remove-Item -LiteralPath $launcher }

# 2. Bare msixbundle for updaters.
Write-Host "  copying bare msixbundle for updaters..."
Copy-Item $bundle.FullName -Destination $staging

# 3. Uninstall / restoration script.
$uninstall = Join-Path $PSScriptRoot 'Uninstall-GoTweaks.ps1'
if (Test-Path $uninstall) {
    Copy-Item $uninstall -Destination $staging
} else {
    Write-Warning "Uninstall-GoTweaks.ps1 not found next to this script - release will ship without it"
}

# 4. Outer release zip.
$releaseZip = Join-Path $OutputDir "GoTweaks_Release_$version.zip"
if (Test-Path $releaseZip) { Remove-Item $releaseZip -Force }
Write-Host "  creating $releaseZip..."
Compress-Archive -Path (Join-Path $staging '*') -DestinationPath $releaseZip -CompressionLevel Optimal

Remove-Item $staging -Recurse -Force

$size = [math]::Round((Get-Item $releaseZip).Length / 1MB, 1)
Write-Host "Done: $releaseZip ($size MB)" -ForegroundColor Green
Write-Host "Attach this single zip to the GitHub release." -ForegroundColor Green
