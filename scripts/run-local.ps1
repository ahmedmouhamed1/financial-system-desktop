# Build the Windows desktop client and its local API using cached dependencies, then run the app.
# No internet connection is used. A Flutter SDK and .NET SDK must already be available locally.
#
# Usage:
#   powershell -ExecutionPolicy Bypass -File scripts\run-local.ps1
#   powershell -ExecutionPolicy Bypass -File scripts\run-local.ps1 -RunOnly
#   powershell -ExecutionPolicy Bypass -File scripts\run-local.ps1 -BuildOnly

[CmdletBinding()]
param(
    [switch]$RunOnly,
    [switch]$BuildOnly,
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$apiOut = Join-Path $root 'publish\local\api'
$appOut = Join-Path $root 'publish\local\app'
$apiExe = Join-Path $apiOut 'FinanceApp.Api.exe'
$appExe = Join-Path $appOut 'finance_workspace.exe'
$healthUrl = 'http://127.0.0.1:5080/health'
$buildRoot = $root
$buildDrive = $null
$substExe = Join-Path $env:SystemRoot 'System32\subst.exe'
$apiProcess = $null
$startedHere = $false
$previousPubCache = $env:PUB_CACHE
$previousFlutterRoot = $env:FLUTTER_ROOT
$previousAppData = $env:APPDATA
$previousCi = $env:CI
$previousPath = $env:PATH
$previousTemp = $env:TEMP
$previousTmp = $env:TMP
$previousCl = $env:CL

function Find-Flutter {
    $bundled = Join-Path $root '.flutter\flutter\bin\flutter.bat'
    if (Test-Path $bundled) { return $bundled }
    $installed = Get-Command flutter -ErrorAction SilentlyContinue
    if ($installed) { return $installed.Source }
    throw 'Flutter was not found. Install Flutter with Windows desktop support or place it at .flutter\flutter.'
}

function Find-Git {
    $installed = Get-Command git -ErrorAction SilentlyContinue
    if ($installed -and $installed.Source -and (Test-Path $installed.Source)) { return $installed.Source }

    $candidates = @(
        (Join-Path $env:ProgramFiles 'Git\cmd\git.exe'),
        (Join-Path $env:ProgramFiles 'GitHub Desktop\resources\app\git\cmd\git.exe'),
        (Join-Path $env:LOCALAPPDATA 'Programs\Git\cmd\git.exe')
    )
    $desktopRoot = Join-Path $env:LOCALAPPDATA 'GitHubDesktop'
    if (Test-Path $desktopRoot) {
        $versions = Get-ChildItem $desktopRoot -Directory -Filter 'app-*' -ErrorAction SilentlyContinue |
            Sort-Object Name -Descending
        foreach ($version in $versions) {
            $candidates += (Join-Path $version.FullName 'resources\app\git\cmd\git.exe')
        }
    }

    foreach ($candidate in $candidates) {
        if ($candidate -and (Test-Path $candidate)) { return $candidate }
    }
    throw 'Git was not found. Install Git or GitHub Desktop, or add git.exe to PATH, then rerun.'
}

function Ensure-OfflineFlutterTool([string]$flutterRoot, [string]$dart, [string]$gitExe) {
    $revision = (& $gitExe -C $flutterRoot rev-parse HEAD 2>$null | Select-Object -First 1)
    if (-not $revision) {
        throw 'Git could not read the Flutter SDK revision. Check the Git installation and Flutter SDK checkout.'
    }
    $stampPath = Join-Path $flutterRoot 'bin\cache\flutter_tools.stamp'
    $markerPath = Join-Path $flutterRoot 'bin\cache\flutter_tools.offline-revision'
    # Flutter 3.47's Windows wrapper computes an empty revision in shared.bat, so it expects the
    # stamp to contain just the tool-argument separator. Keep the real revision in our own marker.
    $expectedStamp = '":"'
    if ((Test-Path $stampPath) -and (Test-Path $markerPath) -and
        ((Get-Content $stampPath -Raw).Trim() -eq $expectedStamp) -and
        ((Get-Content $markerPath -Raw).Trim() -eq $revision.Trim())) { return }

    Write-Host 'Refreshing Flutter build tools from the local cache (offline)...' -ForegroundColor Cyan
    $toolDirectory = Join-Path $flutterRoot 'packages\flutter_tools'
    Push-Location $toolDirectory
    try {
        & $dart pub upgrade --offline --suppress-analytics
        if ($LASTEXITCODE -ne 0) { throw 'Flutter build-tool packages are missing from the local Pub cache.' }

        $snapshot = Join-Path $flutterRoot 'bin\cache\flutter_tools.snapshot'
        $packageConfig = Join-Path $toolDirectory '.dart_tool\package_config.json'
        $entryPoint = Join-Path $toolDirectory 'bin\flutter_tools.dart'
        & $dart '--verbosity=error' "--snapshot=$snapshot" '--snapshot-kind=app-jit' `
            "--packages=$packageConfig" '--no-enable-mirrors' $entryPoint
        if ($LASTEXITCODE -ne 0) { throw 'Flutter build-tool snapshot compilation failed.' }
        Set-Content -LiteralPath $stampPath -Value $expectedStamp -NoNewline -Encoding Ascii
        Set-Content -LiteralPath $markerPath -Value $revision.Trim() -NoNewline -Encoding Ascii
    }
    finally { Pop-Location }
}

function Ensure-WindowsPluginJunctions([string]$projectRoot, [string]$pubCacheRoot) {
    $metadataPath = Join-Path $projectRoot '.flutter-plugins-dependencies'
    if (-not (Test-Path $metadataPath)) { throw 'Flutter plugin metadata is missing; offline package resolution did not complete.' }
    $metadata = Get-Content -LiteralPath $metadataPath -Raw | ConvertFrom-Json
    $linkDirectory = Join-Path $projectRoot 'windows\flutter\ephemeral\.plugin_symlinks'
    New-Item -ItemType Directory -Force $linkDirectory | Out-Null

    foreach ($plugin in $metadata.plugins.windows) {
        $packageFolder = Split-Path $plugin.path.TrimEnd('\') -Leaf
        $target = Join-Path $pubCacheRoot "hosted\pub.dev\$packageFolder"
        if (-not (Test-Path $target)) { throw "Cached Windows plugin package is missing: $target" }
        $linkPath = Join-Path $linkDirectory $plugin.name
        $currentLink = Get-Item -LiteralPath $linkPath -Force -ErrorAction SilentlyContinue
        if ($currentLink -and $currentLink.LinkType) {
            $currentTarget = @($currentLink.Target)[0]
            if ([string]::Equals([string]$currentTarget, $target, [StringComparison]::OrdinalIgnoreCase) -and
                (Test-Path -LiteralPath $target)) { continue }

            # A junction whose target was on a temporary subst drive may now be broken.
            # Remove the reparse point itself without traversing its (possibly missing) target.
            [System.IO.Directory]::Delete($linkPath, $false)
        }
        elseif ($currentLink) {
            Remove-Item -LiteralPath $linkPath -Recurse -Force
        }
        # Directory junctions need no Developer Mode and are understood by CMake and Dart's
        # filesystem APIs. Flutter otherwise insists on a symbolic link for each plugin folder.
        New-Item -ItemType Junction -Path $linkPath -Target $target | Out-Null
    }
}

function Test-LocalApi {
    try {
        $response = Invoke-RestMethod -Uri $healthUrl -TimeoutSec 2
        return $response.status -eq 'ok'
    }
    catch { return $false }
}

try {
    if (-not $RunOnly) {
        $flutter = Find-Flutter
        $gitExe = Find-Git
        $env:PATH = (Split-Path $gitExe -Parent) + ';' + $env:PATH
        $env:CI = 'true' # Prevent Flutter's background Git update check during an offline build.

        # Native asset hooks in this dependency set mishandle paths containing spaces. Give the
        # workspace a temporary drive letter so Flutter, Dart, MSBuild and Pub all see short paths.
        foreach ($letter in @('Z', 'Y', 'X', 'W', 'V', 'U', 'T')) {
            if (-not (Get-PSDrive -Name $letter -ErrorAction SilentlyContinue)) {
                $buildDrive = "${letter}:"
                break
            }
        }
        if (-not $buildDrive) { throw 'No free drive letter is available for the temporary build path.' }
        & $substExe $buildDrive $root
        if ($LASTEXITCODE -ne 0) { throw 'Could not create a temporary drive alias for the build.' }
        $buildRoot = "$buildDrive\"
        $buildTemp = Join-Path $buildRoot ".build-temp-$PID"
        New-Item -ItemType Directory -Force $buildTemp | Out-Null
        $env:TEMP = $buildTemp
        $env:TMP = $buildTemp

        $flutterRoot = Join-Path $buildRoot '.flutter\flutter'
        if (-not (Test-Path $flutterRoot)) {
            $flutterRoot = Split-Path (Split-Path $flutter -Parent) -Parent
        }
        $dart = Join-Path $flutterRoot 'bin\cache\dart-sdk\bin\dart.exe'
        $flutterSnapshot = Join-Path $flutterRoot 'bin\cache\flutter_tools.snapshot'
        if (-not (Test-Path $dart) -or -not (Test-Path $flutterSnapshot)) {
            throw "The Flutter SDK's local Dart or Flutter tool cache is incomplete at $flutterRoot. This script will not download toolchain files."
        }
        $env:FLUTTER_ROOT = $flutterRoot
        $repoPubCache = Join-Path $buildRoot '.flutter-home\.pub-cache'
        $env:PUB_CACHE = $repoPubCache
        $env:APPDATA = Join-Path $buildRoot '.flutter-home'
        Ensure-OfflineFlutterTool $flutterRoot $dart $gitExe
        if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
            throw '.NET SDK was not found. Install the SDK required by this project before building.'
        }

        Write-Host 'Publishing the local API...' -ForegroundColor Cyan
        New-Item -ItemType Directory -Force $apiOut | Out-Null
        & dotnet publish (Join-Path $root 'src\FinanceApp.Api') -c $Configuration `
            --self-contained false -o $apiOut --no-restore --nologo -m:1
        if ($LASTEXITCODE -ne 0 -or -not (Test-Path $apiExe)) {
            throw 'API publish failed. Run dotnet restore using the available offline NuGet feed, then retry.'
        }

        if (-not (Test-Path $repoPubCache)) { throw "Local Flutter package cache not found at $repoPubCache." }

        Write-Host 'Building the Windows desktop app from cached Flutter packages...' -ForegroundColor Cyan
        Push-Location (Join-Path $buildRoot 'client')
        try {
            if (-not (Test-Path 'windows\CMakeLists.txt')) {
                & $dart $flutterSnapshot create --platforms=windows .
                if ($LASTEXITCODE -ne 0) { throw 'Flutter Windows runner setup failed.' }
            }

            if (Test-Path (Join-Path (Get-Location) '.flutter-plugins-dependencies')) {
                Ensure-WindowsPluginJunctions (Get-Location).Path $repoPubCache
            }
            & $dart $flutterSnapshot --suppress-analytics pub get --offline
            if ($LASTEXITCODE -ne 0) {
                Ensure-WindowsPluginJunctions (Get-Location).Path $repoPubCache
                & $dart $flutterSnapshot --suppress-analytics pub get --offline
                if ($LASTEXITCODE -ne 0) {
                    throw 'Flutter package resolution failed in offline mode. Confirm Git works and the required packages are cached.'
                }
            }
            Ensure-WindowsPluginJunctions (Get-Location).Path $repoPubCache
            $shimDirectory = Join-Path $buildTemp 'atl-shim'
            New-Item -ItemType Directory -Force $shimDirectory | Out-Null
            $atlShim = @'
#pragma once
#include <windows.h>
class CA2W {
public:
  wchar_t* m_psz;
  explicit CA2W(const char* value) : m_psz(nullptr) {
    if (!value) return;
    const int length = MultiByteToWideChar(CP_ACP, 0, value, -1, nullptr, 0);
    if (length > 0) { m_psz = new wchar_t[length]; MultiByteToWideChar(CP_ACP, 0, value, -1, m_psz, length); }
  }
  ~CA2W() { delete[] m_psz; }
  CA2W(const CA2W&) = delete;
  CA2W& operator=(const CA2W&) = delete;
};
class CW2A {
  char* m_psz;
public:
  explicit CW2A(const wchar_t* value) : m_psz(nullptr) {
    if (!value) return;
    const int length = WideCharToMultiByte(CP_ACP, 0, value, -1, nullptr, 0, nullptr, nullptr);
    if (length > 0) { m_psz = new char[length]; WideCharToMultiByte(CP_ACP, 0, value, -1, m_psz, length, nullptr, nullptr); }
  }
  ~CW2A() { delete[] m_psz; }
  operator const char*() const { return m_psz ? m_psz : ""; }
  CW2A(const CW2A&) = delete;
  CW2A& operator=(const CW2A&) = delete;
};
'@
            Set-Content -LiteralPath (Join-Path $shimDirectory 'atlstr.h') -Value $atlShim -Encoding Ascii
            $env:CL = "/I$shimDirectory $previousCl"
            & $dart $flutterSnapshot --suppress-analytics gen-l10n
            if ($LASTEXITCODE -ne 0) { throw 'Flutter localization generation failed.' }
            & $dart $flutterSnapshot --suppress-analytics build windows --release --no-pub
            if ($LASTEXITCODE -ne 0) {
                throw 'Flutter Windows build failed. If the output mentions symlink support, enable Windows Developer Mode in Settings > System > For developers, then rerun. Otherwise install the Visual Studio C++ desktop workload.'
            }
        }
        finally { Pop-Location }

        $builtApp = Join-Path $buildRoot 'client\build\windows\x64\runner\Release'
        if (-not (Test-Path (Join-Path $builtApp 'finance_workspace.exe'))) {
            throw "Flutter did not produce finance_workspace.exe at $builtApp"
        }
        New-Item -ItemType Directory -Force $appOut | Out-Null
        Copy-Item (Join-Path $builtApp '*') $appOut -Recurse -Force
    }

    if (-not (Test-Path $appExe)) { throw "Desktop executable is missing: $appExe. Run without -RunOnly to build it." }
    if (-not (Test-Path $apiExe)) { throw "Local API executable is missing: $apiExe. Run without -RunOnly to build it." }
    if ($BuildOnly) {
        Write-Host "Build complete. Executables are under $root\publish\local" -ForegroundColor Green
        return
    }

    if (-not (Test-LocalApi)) {
        Write-Host 'Starting the local API (SQLite data is stored in your Local AppData)...' -ForegroundColor Cyan
        $apiProcess = Start-Process -FilePath $apiExe -WorkingDirectory $apiOut `
            -PassThru -WindowStyle Hidden
        $startedHere = $true

        $deadline = (Get-Date).AddSeconds(45)
        while ((Get-Date) -lt $deadline -and -not (Test-LocalApi)) {
            if ($apiProcess.HasExited) { throw "The local API stopped during startup (exit code $($apiProcess.ExitCode))." }
            Start-Sleep -Milliseconds 500
        }
        if (-not (Test-LocalApi)) { throw 'The local API did not become healthy within 45 seconds.' }
    }

    Write-Host "Launching $appExe" -ForegroundColor Green
    $uiProcess = Start-Process -FilePath $appExe -WorkingDirectory $appOut -PassThru -Wait
    if ($uiProcess.ExitCode -ne 0) { throw "The desktop app exited with code $($uiProcess.ExitCode)." }
}
finally {
    if ($startedHere -and $apiProcess -and -not $apiProcess.HasExited) {
        Stop-Process -Id $apiProcess.Id -Force -ErrorAction SilentlyContinue
    }
    $env:PUB_CACHE = $previousPubCache
    $env:FLUTTER_ROOT = $previousFlutterRoot
    $env:APPDATA = $previousAppData
    $env:CI = $previousCi
    $env:PATH = $previousPath
    $env:TEMP = $previousTemp
    $env:TMP = $previousTmp
    $env:CL = $previousCl
    if ($buildDrive) {
        $tempToRemove = Join-Path $buildRoot ".build-temp-$PID"
        if (Test-Path -LiteralPath $tempToRemove) { Remove-Item -LiteralPath $tempToRemove -Recurse -Force }
    }
    if ($buildDrive) { & $substExe $buildDrive /D }
}
