#requires -Version 5.1

[CmdletBinding()]
param(
    [switch]$SkipVerification
)

$ErrorActionPreference = "Stop"
$projectRoot = Split-Path -Parent $PSScriptRoot
$assets = Join-Path $projectRoot "assets"
$ffmpegDestination = Join-Path $assets "ffmpeg\bin"
$temporaryDirectory = Join-Path ([System.IO.Path]::GetTempPath()) ("set-snatcher-tools-" + [Guid]::NewGuid())

New-Item -ItemType Directory -Path $assets -Force | Out-Null
New-Item -ItemType Directory -Path $ffmpegDestination -Force | Out-Null
New-Item -ItemType Directory -Path $temporaryDirectory -Force | Out-Null

try {
    Write-Host "Downloading yt-dlp..."
    Invoke-WebRequest `
        -Uri "https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe" `
        -OutFile (Join-Path $assets "yt-dlp.exe") `
        -UseBasicParsing

    Write-Host "Downloading Deno..."
    $denoArchive = Join-Path $temporaryDirectory "deno.zip"
    Invoke-WebRequest `
        -Uri "https://github.com/denoland/deno/releases/latest/download/deno-x86_64-pc-windows-msvc.zip" `
        -OutFile $denoArchive `
        -UseBasicParsing
    Expand-Archive -LiteralPath $denoArchive -DestinationPath (Join-Path $temporaryDirectory "deno") -Force
    Copy-Item -LiteralPath (Join-Path $temporaryDirectory "deno\deno.exe") -Destination (Join-Path $assets "deno.exe") -Force

    Write-Host "Downloading FFmpeg Essentials..."
    $ffmpegArchive = Join-Path $temporaryDirectory "ffmpeg.zip"
    $ffmpegExtracted = Join-Path $temporaryDirectory "ffmpeg"
    Invoke-WebRequest `
        -Uri "https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip" `
        -OutFile $ffmpegArchive `
        -UseBasicParsing
    Expand-Archive -LiteralPath $ffmpegArchive -DestinationPath $ffmpegExtracted -Force

    $ffmpeg = Get-ChildItem -LiteralPath $ffmpegExtracted -Filter "ffmpeg.exe" -File -Recurse | Select-Object -First 1
    $ffprobe = Get-ChildItem -LiteralPath $ffmpegExtracted -Filter "ffprobe.exe" -File -Recurse | Select-Object -First 1
    if (-not $ffmpeg -or -not $ffprobe) {
        throw "The downloaded FFmpeg archive does not contain ffmpeg.exe and ffprobe.exe."
    }
    Copy-Item -LiteralPath $ffmpeg.FullName -Destination (Join-Path $ffmpegDestination "ffmpeg.exe") -Force
    Copy-Item -LiteralPath $ffprobe.FullName -Destination (Join-Path $ffmpegDestination "ffprobe.exe") -Force
}
finally {
    if (Test-Path -LiteralPath $temporaryDirectory) {
        Remove-Item -LiteralPath $temporaryDirectory -Recurse -Force
    }
}

if (-not $SkipVerification) {
    & (Join-Path $assets "yt-dlp.exe") --version
    & (Join-Path $assets "deno.exe") --version | Select-Object -First 1
    & (Join-Path $ffmpegDestination "ffmpeg.exe") -version | Select-Object -First 1
}

Write-Host "Set Snatcher runtime tools are ready."
