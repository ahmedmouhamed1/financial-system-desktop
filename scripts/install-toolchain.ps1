# Installs the two build-time tools this project needs on this PC:
#   1. Visual Studio 2022 Build Tools + the C++ workload  (compiles the Flutter Windows client)
#   2. Inno Setup 6                                      (compiles the setup .exe)
#
# Run it from Explorer (double-click install-toolchain.cmd), NOT from a terminal opened inside the app:
# those terminals inherit the app sandbox and cannot write outside the project folder.
# The script elevates itself (one UAC prompt) and keeps a transcript in toolchain-install.log.

$ErrorActionPreference = 'Continue'

$root = Split-Path -Parent $PSScriptRoot
$log = Join-Path $root 'toolchain-install.log'

function Test-Admin {
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = New-Object Security.Principal.WindowsPrincipal($identity)
    return $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

if (-not (Test-Admin)) {
    Write-Host 'Requesting administrator rights (click Yes on the UAC prompt)...'
    $arguments = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$PSCommandPath`"")
    try {
        Start-Process -FilePath 'powershell.exe' -ArgumentList $arguments -Verb RunAs -Wait
    } catch {
        Write-Host "Elevation was refused: $($_.Exception.Message)" -ForegroundColor Red
        Read-Host 'Press Enter to close'
        exit 1
    }
    exit 0
}

Start-Transcript -Path $log -Force | Out-Null

Write-Host ''
Write-Host '=== 1/2  Visual Studio 2022 Build Tools with the C++ workload ===' -ForegroundColor Cyan
Write-Host 'Expected time: 15-30 minutes. Do not close this window.' -ForegroundColor Yellow

$vsInstaller = Join-Path $root '.tools\vs_buildtools.exe'
if (-not (Test-Path $vsInstaller)) {
    Write-Host "Missing $vsInstaller" -ForegroundColor Red
} else {
    & $vsInstaller --quiet --wait --norestart --nocache --installPath 'C:\VS2022BuildTools' `
        --add Microsoft.VisualStudio.Workload.VCTools --includeRecommended
    Write-Host "VS installer exit code: $LASTEXITCODE"
}

Write-Host ''
Write-Host '=== 2/2  Inno Setup 6 ===' -ForegroundColor Cyan
$innoInstaller = Join-Path $root '.tools\innosetup-6.7.4.exe'
if (-not (Test-Path $innoInstaller)) {
    Write-Host "Missing $innoInstaller" -ForegroundColor Red
} else {
    & $innoInstaller /VERYSILENT /NORESTART /SUPPRESSMSGBOXES /SP-
    Write-Host "Inno Setup exit code: $LASTEXITCODE"
}

Write-Host ''
Write-Host '=== Verification ===' -ForegroundColor Cyan

$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
if (Test-Path $vswhere) {
    $vsPath = & $vswhere -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
    if ($vsPath) { Write-Host "MSVC toolchain : OK  ($vsPath)" -ForegroundColor Green }
    else { Write-Host 'MSVC toolchain : installed? no C++ component found' -ForegroundColor Red }
} else {
    Write-Host 'MSVC toolchain : NOT FOUND (vswhere.exe missing)' -ForegroundColor Red
}

$cl = Get-ChildItem 'C:\VS2022BuildTools' -Recurse -Filter cl.exe -ErrorAction SilentlyContinue | Select-Object -First 1
if ($cl) { Write-Host "cl.exe         : OK  ($($cl.FullName))" -ForegroundColor Green }
else { Write-Host 'cl.exe         : NOT FOUND' -ForegroundColor Red }

$isccCandidates = @(
    (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
    (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe'),
    (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe')
)
$iscc = $isccCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if ($iscc) { Write-Host "Inno Setup     : OK  ($iscc)" -ForegroundColor Green }
else { Write-Host 'Inno Setup     : NOT FOUND' -ForegroundColor Red }

Write-Host ''
Write-Host "Full log: $log" -ForegroundColor Cyan
Stop-Transcript | Out-Null

Write-Host ''
Read-Host 'Finished. Press Enter to close this window'
