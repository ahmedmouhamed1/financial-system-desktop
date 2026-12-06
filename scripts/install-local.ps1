# Launch the single-file installer with a writable extraction folder.
# Useful on machines where the user's normal %TEMP% directory is blocked by policy.

[CmdletBinding()]
param(
    [string]$SetupPath
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

if ([string]::IsNullOrWhiteSpace($SetupPath)) {
    # The newest setup in publish\local.
    $latest = Get-ChildItem (Join-Path $root 'publish\local') -Filter 'FinancialWorkspace-*-setup.exe' |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1
    $SetupPath = if ($latest) { $latest.FullName } else { '' }
}

if (-not (Test-Path -LiteralPath $SetupPath -PathType Leaf)) {
    throw "Setup executable was not found: $SetupPath"
}

$SetupPath = (Resolve-Path -LiteralPath $SetupPath).Path
$setupDirectory = Split-Path -Parent $SetupPath
$installerTemp = Join-Path $setupDirectory 'installer-temp'
New-Item -ItemType Directory -Path $installerTemp -Force | Out-Null

$oldTemp = $env:TEMP
$oldTmp = $env:TMP
try {
    # Inno Setup's loader uses GetTempPath2, which checks TMP before TEMP.
    $env:TEMP = $installerTemp
    $env:TMP = $installerTemp
    Write-Host "Launching setup with temporary files under: $installerTemp" -ForegroundColor Cyan

    $installer = Start-Process -FilePath $SetupPath -Wait -PassThru
    if ($installer.ExitCode -ne 0) {
        throw "Setup exited with code $($installer.ExitCode)."
    }
}
finally {
    $env:TEMP = $oldTemp
    $env:TMP = $oldTmp
}
