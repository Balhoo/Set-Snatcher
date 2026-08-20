param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Debug",
    [ValidateSet("x64", "x86", "ARM64")]
    [string]$Platform = "x64",
    [switch]$NoBuild
)

$ErrorActionPreference = "Stop"

$projectRoot = Split-Path -Parent $PSScriptRoot
$localDotnet = Join-Path (Split-Path -Parent (Split-Path -Parent $projectRoot)) ".dotnet\dotnet.exe"
$projectFile = Join-Path $projectRoot "src\SetSnatcher.App\SetSnatcher.App.csproj"

if (-not (Test-Path -LiteralPath $localDotnet)) {
    $dotnetCommand = Get-Command dotnet -ErrorAction SilentlyContinue
    if (-not $dotnetCommand) {
        throw "No se encontró .NET SDK. Instala .NET 10 o conserva el SDK local en C:\Development\Projects\.dotnet."
    }

    $localDotnet = $dotnetCommand.Source
}

if (-not $NoBuild) {
    Get-Process -Name "SetSnatcher.App" -ErrorAction SilentlyContinue | Stop-Process
    & $localDotnet build $projectFile -c $Configuration -p:Platform=$Platform
    if ($LASTEXITCODE -ne 0) {
        throw "La compilación de Set Snatcher falló con código $LASTEXITCODE."
    }
}

$targetFramework = "net10.0-windows10.0.26100.0"
$runtimeIdentifier = "win-$($Platform.ToLowerInvariant())"
$outputFolder = Join-Path $projectRoot "src\SetSnatcher.App\bin\$Platform\$Configuration\$targetFramework\$runtimeIdentifier"
$manifestPath = Join-Path $outputFolder "AppxManifest.xml"

if (-not (Test-Path -LiteralPath $manifestPath)) {
    throw "No se encontró el manifiesto compilado en $manifestPath."
}

$developerMode = Get-ItemPropertyValue -Path "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\AppModelUnlock" -Name "AllowDevelopmentWithoutDevLicense" -ErrorAction SilentlyContinue
if ($developerMode -ne 1) {
    throw "Developer Mode debe estar habilitado para registrar el paquete de depuración."
}

Add-AppxPackage -Register $manifestPath -ForceApplicationShutdown

$manifest = [xml](Get-Content -Raw -LiteralPath $manifestPath)
$identityName = $manifest.Package.Identity.Name
$applicationId = $manifest.Package.Applications.Application.Id
$package = Get-AppxPackage -Name $identityName | Select-Object -First 1

if (-not $package) {
    throw "Set Snatcher se compiló, pero Windows no devolvió el paquete registrado."
}

$aumid = "$($package.PackageFamilyName)!$applicationId"
Start-Process explorer.exe "shell:AppsFolder\$aumid"
Write-Host "Set Snatcher iniciado: $aumid"
