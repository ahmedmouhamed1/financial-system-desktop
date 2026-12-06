# Daily database backup (Section 11 reliability, Section 17 desktop behaviours).
#
# Mode A installs the database locally, so a scheduled task runs this script once a day:
#   schtasks /Create /SC DAILY /TN "FinanceApp backup" /TR "powershell -ExecutionPolicy Bypass -File <repo>\scripts\backup.ps1" /ST 02:00
#
# The script keeps the last $Keep backups under %ProgramData%\FinancialWorkspace\backups.
#
# Prerequisites: sqlcmd (SQL Server) for the SqlServer provider. A SQLite deployment would copy the file
# instead - see docs/DECISIONS.md D3 for the provider decision on this machine.

param(
    [string]$Mode = 'sqlserver',
    [string]$ConnectionString = 'Server=(localdb)\MSSQLLocalDB;Database=FinanceApp;Trusted_Connection=True;TrustServerCertificate=True',
    [string]$TargetDirectory = "$env:ProgramData\FinancialWorkspace\backups",
    [int]$Keep = 14
)

$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force $TargetDirectory | Out-Null

$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'

switch ($Mode) {
    'sqlserver' {
        if (-not (Get-Command sqlcmd -ErrorAction SilentlyContinue)) {
            throw 'sqlcmd not found. Install the SQL Server command line tools, or run with -Mode file for a file-based database.'
        }

        $file = Join-Path $TargetDirectory "FinanceApp-$stamp.bak"
        $query = "BACKUP DATABASE [FinanceApp] TO DISK = N'$file' WITH INIT, COMPRESSION, STATS = 10"
        & sqlcmd -b -S ((($ConnectionString -split ';') | Where-Object { $_ -like 'Server=*' }).Replace('Server=', '')) -E -Q $query
        if ($LASTEXITCODE -ne 0) { throw 'BACKUP DATABASE failed' }
        Write-Host "Backup written to $file"
    }

    'file' {
        $source = Join-Path $env:ProgramData 'FinancialWorkspace\financeapp.db'
        if (-not (Test-Path $source)) { throw "No database file at $source" }

        $target = Join-Path $TargetDirectory "financeapp-$stamp.db"
        Copy-Item $source $target -Force
        Write-Host "Database copied to $target"
    }

    default { throw "Unknown mode '$Mode'. Use sqlserver or file." }
}

# Retention: keep the newest $Keep files.
Get-ChildItem $TargetDirectory -File |
    Sort-Object LastWriteTime -Descending |
    Select-Object -Skip $Keep |
    Remove-Item -Force

Write-Host "Retention keeps the newest $Keep backups in $TargetDirectory"
