#requires -Version 5.1

[CmdletBinding()]
param()

$ErrorActionPreference = "Stop"
$releaseRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$manifestPath = Join-Path $releaseRoot "app\AppxManifest.xml"

if (-not (Test-Path -LiteralPath $manifestPath)) {
    throw "AppxManifest.xml was not found. Extract the complete release archive before running this script."
}

$developerMode = Get-ItemPropertyValue `
    -Path "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\AppModelUnlock" `
    -Name "AllowDevelopmentWithoutDevLicense" `
    -ErrorAction SilentlyContinue
if ($developerMode -ne 1) {
    throw "Windows Developer Mode is required for this unsigned portfolio build. Enable it in Settings and run this script again."
}

Add-AppxPackage -Register $manifestPath -ForceApplicationShutdown
$manifest = [xml](Get-Content -Raw -LiteralPath $manifestPath)
$identityName = $manifest.Package.Identity.Name
$applicationId = $manifest.Package.Applications.Application.Id
$package = Get-AppxPackage -Name $identityName | Select-Object -First 1
if (-not $package) {
    throw "Windows registered the manifest but did not return the Set Snatcher package."
}

$aumid = "$($package.PackageFamilyName)!$applicationId"
Start-Process explorer.exe "shell:AppsFolder\$aumid"
Write-Host "Set Snatcher installed and launched."
