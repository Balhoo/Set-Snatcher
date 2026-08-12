#requires -Version 5.1

$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$python = Join-Path $env:LOCALAPPDATA 'Programs\Python\Python313\python.exe'

if (-not (Test-Path -LiteralPath $python)) {
    throw 'Python 3.13 no está instalado en la ubicación esperada. Ejecuta scripts\setup.ps1.'
}

Push-Location $projectRoot
try {
    & $python -m set_snatcher
}
finally {
    Pop-Location
}
