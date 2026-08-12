#requires -Version 5.1

[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$python = Join-Path $env:LOCALAPPDATA 'Programs\Python\Python313\python.exe'
$assets = Join-Path $projectRoot 'assets'
$ffmpegDestination = Join-Path $assets 'ffmpeg\bin'

if (-not (Test-Path -LiteralPath $python)) {
    throw 'Python 3.13 no está instalado en la ubicación esperada.'
}

New-Item -ItemType Directory -Path $assets -Force | Out-Null
New-Item -ItemType Directory -Path $ffmpegDestination -Force | Out-Null

Write-Host 'Instalando dependencias de Python...'
& $python -m pip install --upgrade -e $projectRoot
if ($LASTEXITCODE -ne 0) {
    throw 'No se pudieron instalar las dependencias de Python.'
}

$ytDlpPath = Join-Path $assets 'yt-dlp.exe'
Write-Host 'Descargando yt-dlp...'
Invoke-WebRequest `
    -Uri 'https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe' `
    -OutFile $ytDlpPath `
    -UseBasicParsing

$temporaryDirectory = Join-Path ([System.IO.Path]::GetTempPath()) ('set-snatcher-' + [Guid]::NewGuid())
$ffmpegArchive = Join-Path $temporaryDirectory 'ffmpeg.zip'
$ffmpegExtracted = Join-Path $temporaryDirectory 'ffmpeg'

try {
    New-Item -ItemType Directory -Path $temporaryDirectory -Force | Out-Null
    Write-Host 'Descargando FFmpeg Essentials...'
    Invoke-WebRequest `
        -Uri 'https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip' `
        -OutFile $ffmpegArchive `
        -UseBasicParsing
    Expand-Archive -LiteralPath $ffmpegArchive -DestinationPath $ffmpegExtracted -Force

    $ffmpeg = Get-ChildItem -LiteralPath $ffmpegExtracted -Filter 'ffmpeg.exe' -File -Recurse |
        Select-Object -First 1
    $ffprobe = Get-ChildItem -LiteralPath $ffmpegExtracted -Filter 'ffprobe.exe' -File -Recurse |
        Select-Object -First 1
    if (-not $ffmpeg -or -not $ffprobe) {
        throw 'El paquete descargado no contiene ffmpeg.exe y ffprobe.exe.'
    }

    Copy-Item -LiteralPath $ffmpeg.FullName -Destination (Join-Path $ffmpegDestination 'ffmpeg.exe') -Force
    Copy-Item -LiteralPath $ffprobe.FullName -Destination (Join-Path $ffmpegDestination 'ffprobe.exe') -Force
}
finally {
    if (Test-Path -LiteralPath $temporaryDirectory) {
        Remove-Item -LiteralPath $temporaryDirectory -Recurse -Force
    }
}

Write-Host 'Verificando herramientas...'
& $ytDlpPath --version
& (Join-Path $ffmpegDestination 'ffmpeg.exe') -version | Select-Object -First 1
Write-Host 'Set Snatcher quedó listo. Ejecuta scripts\run.ps1.'
