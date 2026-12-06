# Build and test helpers for this machine.
#
# The environment has three quirks that every command must respect (see docs/DECISIONS.md):
#   * restore needs NuGet static-graph evaluation, otherwise it fails silently;
#   * MSBuild must run single-threaded (-m:1), otherwise the build fails silently;
#   * tests run through tests/FinanceApp.TestRunner because the vstest host is broken.

param(
    [ValidateSet('restore', 'build', 'test', 'run-api', 'migrate', 'all')]
    [string]$Task = 'all',
    [string]$Filter = ''
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root

$efTool = Join-Path $root '.tools\dotnet-ef.exe'

function Invoke-Restore {
    Write-Host '-> restore (static graph)' -ForegroundColor Cyan
    dotnet restore FinanceApp.sln --nologo -p:RestoreUseStaticGraphEvaluation=true
    if ($LASTEXITCODE -ne 0) { throw 'restore failed' }
}

function Invoke-Build {
    Write-Host '-> build (-m:1)' -ForegroundColor Cyan
    dotnet build FinanceApp.sln --nologo --no-restore -m:1
    if ($LASTEXITCODE -ne 0) { throw 'build failed' }
}

function Invoke-Tests {
    Write-Host '-> tests (in-process xUnit runner)' -ForegroundColor Cyan
    $arguments = @('run', '--project', 'tests\FinanceApp.TestRunner', '--no-build')
    if ($Filter) { $arguments += '--'; $arguments += $Filter }
    & dotnet @arguments
    if ($LASTEXITCODE -ne 0) { throw 'tests failed' }
}

function Invoke-Api {
    Write-Host '-> api on http://localhost:5080' -ForegroundColor Cyan
    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    dotnet run --project src\FinanceApp.Api --no-build --no-launch-profile --urls 'http://localhost:5080'
}

function Invoke-Migration {
    param([Parameter(Mandatory = $true)][string]$Name)

    if (-not (Test-Path $efTool)) {
        throw "dotnet-ef not found at $efTool. Install it with: dotnet tool install dotnet-ef --version 10.0.14 --tool-path .tools --add-source `"$env:USERPROFILE\.nuget\packages`""
    }

    & $efTool migrations add $Name --project src\FinanceApp.Infrastructure --startup-project src\FinanceApp.Api --output-dir Persistence\Migrations
    if ($LASTEXITCODE -ne 0) { throw 'migration failed' }
}

switch ($Task) {
    'restore' { Invoke-Restore }
    'build' { Invoke-Build }
    'test' { Invoke-Tests }
    'run-api' { Invoke-Api }
    'migrate' { Invoke-Migration -Name $Filter }
    'all' { Invoke-Restore; Invoke-Build; Invoke-Tests }
}

Pop-Location
