# Publica o exe (Release, self-contained) e compila o instalador com o Inno Setup 6.
# Uso: .\build-installer.ps1 [-SkipPublish]
param([switch]$SkipPublish)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent

if (-not $SkipPublish) {
    Write-Host "Publicando..." -ForegroundColor Cyan
    & dotnet publish (Join-Path $root 'TufLc3Control.csproj') -c Release -o (Join-Path $root 'publish')
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish falhou" }
}

$iscc = @(
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw "Inno Setup 6 nao encontrado. Instale com: winget install --id JRSoftware.InnoSetup --scope user" }

Write-Host "Compilando instalador..." -ForegroundColor Cyan
& $iscc (Join-Path $PSScriptRoot 'TufLc3Control.iss')
if ($LASTEXITCODE -ne 0) { throw "ISCC falhou" }
Get-ChildItem (Join-Path $PSScriptRoot 'output') -Filter *.exe | ForEach-Object { Write-Host ("Instalador: {0} ({1:N1} MB)" -f $_.FullName, ($_.Length / 1MB)) -ForegroundColor Green }
