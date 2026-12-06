# Builds a release of the desktop app and its API, then the Inno Setup installer.
#
# Prerequisites on the build machine:
#   * Flutter SDK with Windows desktop support + Visual Studio 2022 "Desktop development with C++"
#   * .NET SDK (10 here, 8 per the document) and network access for the first NuGet restore
#   * Inno Setup 6 (iscc.exe on PATH) for the installer
#   * client/assets/fonts/*.ttf (Inter + IBM Plex Sans Arabic) if the reference typography is required
#
# Usage:
#   powershell -ExecutionPolicy Bypass -File scripts\publish.ps1
#   powershell -ExecutionPolicy Bypass -File scripts\publish.ps1 -SkipClient

param(
    [string]$Configuration = 'Release',
    [string]$OutputRoot = 'publish',
    [switch]$SkipApi,
    [switch]$SkipClient
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root

try {
    $apiOut = Join-Path $root "$OutputRoot\api"
    $appOut = Join-Path $root "$OutputRoot\app"

    # ---------------------------------------------------------------- API
    if (-not $SkipApi) {
        if (Test-Path $apiOut) { Remove-Item $apiOut -Recurse -Force }

        # A self-contained publish needs the win-x64 runtime packs, which are downloaded from NuGet.
        # When that is not possible (offline machine), fall back to a framework-dependent build and say so.
        Write-Host '-> publishing the API (win-x64, self-contained)' -ForegroundColor Cyan
        & dotnet publish src\FinanceApp.Api -c $Configuration -r win-x64 --self-contained true `
            -o $apiOut --nologo -m:1
        $selfContained = ($LASTEXITCODE -eq 0) -and (Test-Path (Join-Path $apiOut 'FinanceApp.Api.exe'))

        if (-not $selfContained) {
            Write-Warning 'Self-contained publish failed (runtime packs unavailable). Falling back to framework-dependent.'
            Write-Warning 'The target PC then needs the ASP.NET Core Runtime 8/10 installed. A portable build is used,'
            Write-Warning 'which runs on any CPU architecture and needs no RID-specific runtime pack.'

            # The failed self-contained attempt can leave RID-specific assets behind, so restore plainly first
            # and publish a portable (no -r) framework-dependent build, which only needs cached packs.
            & dotnet restore src\FinanceApp.Api --nologo -p:RestoreUseStaticGraphEvaluation=true
            if ($LASTEXITCODE -ne 0) { throw 'dotnet restore failed' }

            & dotnet publish src\FinanceApp.Api -c $Configuration --self-contained false `
                -o $apiOut --nologo --no-restore -m:1
            if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed' }
        }

        if (-not (Test-Path (Join-Path $apiOut 'FinanceApp.Api.exe'))) {
            throw "FinanceApp.Api.exe was not produced in $apiOut"
        }

        Write-Host "   API ready: $apiOut\FinanceApp.Api.exe" -ForegroundColor DarkGray
    }

    # ---------------------------------------------------------------- Flutter client
    if (-not $SkipClient) {
        if (-not (Get-Command flutter -ErrorAction SilentlyContinue)) {
            Write-Warning 'Flutter is not installed: skipping the desktop client. See docs/PACKAGING.md.'
        }
        else {
            $fontDir = Join-Path $root 'client\assets\fonts'
            if (-not (Test-Path $fontDir)) {
                Write-Warning 'client/assets/fonts is missing: the app builds with the system font. Add the Inter and IBM Plex Sans Arabic files and re-enable the fonts block in pubspec.yaml for the reference typography.'
            }

            Write-Host '-> building the Flutter Windows client' -ForegroundColor Cyan
            Push-Location client
            try {
                if (-not (Test-Path 'windows')) {
                    Write-Host '   generating the Windows runner (flutter create --platforms=windows .)' -ForegroundColor DarkGray
                    flutter create --platforms=windows .
                }

                flutter pub get
                flutter gen-l10n
                flutter analyze
                flutter build windows --release
                if ($LASTEXITCODE -ne 0) { throw 'flutter build failed' }
            }
            finally {
                Pop-Location
            }

            $built = Join-Path $root 'client\build\windows\x64\runner\Release'
            if (Test-Path $built) {
                New-Item -ItemType Directory -Force $appOut | Out-Null
                Copy-Item "$built\*" $appOut -Recurse -Force
            }
            else {
                throw "Expected the Flutter release output at $built"
            }
        }
    }

    # ---------------------------------------------------------------- installer
    if (Get-Command iscc -ErrorAction SilentlyContinue) {
        Write-Host '-> building the Inno Setup installer' -ForegroundColor Cyan
        iscc "/DSourceRoot=$root" "/DOutputRoot=$root\$OutputRoot" "installer\FinanceApp.iss"
        if ($LASTEXITCODE -ne 0) { throw 'Inno Setup failed' }
        Write-Host "Installer: $root\$OutputRoot\FinancialWorkspace-1.5.0-setup.exe" -ForegroundColor Green
    }
    else {
        Write-Warning 'iscc.exe not found: skipping the installer. Install Inno Setup 6 to build it.'
    }

    Write-Host ''
    Write-Host "Done. Artefacts are under $root\$OutputRoot" -ForegroundColor Green
}
finally {
    Pop-Location
}
