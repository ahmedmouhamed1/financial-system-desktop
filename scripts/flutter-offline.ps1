# Run a Flutter command for the client fully offline, with the workspace mapped to a temporary drive
# letter (the native-asset hooks of some packages break on paths that contain spaces).
#
# Usage (from the repository root):
#   powershell -ExecutionPolicy Bypass -File scripts\flutter-offline.ps1 pub get --offline
#   powershell -ExecutionPolicy Bypass -File scripts\flutter-offline.ps1 analyze
#   powershell -ExecutionPolicy Bypass -File scripts\flutter-offline.ps1 test
[CmdletBinding()]
param([Parameter(ValueFromRemainingArguments = $true)][string[]]$FlutterArgs)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$substExe = Join-Path $env:SystemRoot 'System32\subst.exe'
$drive = $null
$script:code = 1
foreach ($letter in @('Z', 'Y', 'X', 'W', 'V', 'U', 'T')) {
    if (-not (Get-PSDrive -Name $letter -ErrorAction SilentlyContinue)) { $drive = "${letter}:"; break }
}
if (-not $drive) { throw 'No free drive letter is available.' }

& $substExe $drive $root
if ($LASTEXITCODE -ne 0) { throw 'Could not map the temporary drive.' }
$saved = @{ LOCALAPPDATA = $env:LOCALAPPDATA; TEMP = $env:TEMP; TMP = $env:TMP; PUB_CACHE = $env:PUB_CACHE; FLUTTER_ROOT = $env:FLUTTER_ROOT; APPDATA = $env:APPDATA; CI = $env:CI; PATH = $env:PATH }
try {
    $buildRoot = "$drive\"
    $temp = Join-Path $buildRoot ".build-temp-$PID"
    New-Item -ItemType Directory -Force $temp | Out-Null
    $env:TEMP = $temp; $env:TMP = $temp
    $flutterRoot = Join-Path $buildRoot '.flutter\flutter'
    $env:FLUTTER_ROOT = $flutterRoot
    $env:PUB_CACHE = Join-Path $buildRoot '.flutter-home\.pub-cache'
    $env:APPDATA = Join-Path $buildRoot '.flutter-home'
    $env:LOCALAPPDATA = Join-Path $buildRoot '.flutter-home\local'
    $env:CI = 'true'
    $git = Get-Command git -ErrorAction SilentlyContinue
    if ($git) { $env:PATH = (Split-Path $git.Source -Parent) + ';' + $env:PATH }
    $dart = Join-Path $flutterRoot 'bin\cache\dart-sdk\bin\dart.exe'
    $snapshot = Join-Path $flutterRoot 'bin\cache\flutter_tools.snapshot'
    Push-Location (Join-Path $buildRoot 'client')
    try {
        & $dart $snapshot --suppress-analytics @FlutterArgs
        $script:code = $LASTEXITCODE
    }
    finally { Pop-Location }
    Remove-Item -Recurse -Force $temp -ErrorAction SilentlyContinue
}
finally {
    foreach ($key in $saved.Keys) { Set-Item "env:$key" $saved[$key] }
    & $substExe $drive /D | Out-Null
}
exit $script:code
