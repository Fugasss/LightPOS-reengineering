<#
.SYNOPSIS
    Rehearses the legacy database migration and the way back, and writes a log.

.DESCRIPTION
    Works on a copy of tests/fixtures/legacy/POS.db in a temporary folder:
      1. Inspects the legacy database read-only and records its SHA-256.
      2. Runs the import with a failure injected after the products step: it must fail, leave no
         new database and leave the legacy file unchanged.
      3. Starts the legacy application on the legacy database: it must show its users, not the
         first-run window.
      4. Runs the import for real, inspects the new database and starts the new application on it:
         it must show the imported users, not the first-run window.
      5. Runs the import again: nothing may change.
      6. Rolls back as docs/rollback.md describes: sets the new database aside, checks the legacy
         file and the backup against the recorded hash, and starts the legacy application again.
    Every step is logged with its result; the script exits with 1 at the first failed check.

    Since phase 6 the application in this repository uses only the new database, so the legacy
    application is built from -LegacyCommit, the last commit that still read POS.db, in a
    temporary git worktree. -LegacyExecutable skips that build.

.EXAMPLE
    ./scripts/rollback-drill.ps1 -Log docs/evidence/phase6/rollback-drill.log
#>
[CmdletBinding()]
param(
    [string] $Log = (Join-Path $PSScriptRoot '..\docs\evidence\phase6\rollback-drill.log'),
    [switch] $NoBuild,
    [string] $LegacyCommit = '51ccabe',
    [string] $LegacyExecutable
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$lines = [System.Collections.Generic.List[string]]::new()
function Write-Log([string] $text) {
    $temp = [IO.Path]::GetTempPath()
    $line = $text.Replace($repo + '\', '').Replace($temp, '<temp>\').Replace($temp.Replace('\', '\\'), '<temp>\\').Replace($env:USERPROFILE, '<home>')
    $lines.Add($line)
    Write-Host $line
}
function Save-Log { [IO.File]::WriteAllLines([IO.Path]::GetFullPath($Log), [string[]]$lines, (New-Object Text.UTF8Encoding $false)) }
function Assert-That([bool] $condition, [string] $what) {
    if ($condition) { Write-Log "  CHECK OK: $what" }
    else { Write-Log "  CHECK FAILED: $what"; Save-Log; exit 1 }
}
function Get-Hash([string] $path) { (Get-FileHash $path -Algorithm SHA256).Hash.ToLowerInvariant() }

Write-Log "# Rollback drill, $([DateTime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ')), commit $(git -C $repo rev-parse --short HEAD)"
if (-not $NoBuild) {
    dotnet build (Join-Path $repo 'LightPOS.sln') -c Release --nologo -v:quiet | Out-Null
    if ($LASTEXITCODE -ne 0) { Write-Log "Build failed."; Save-Log; exit 1 }
}
$migrator = Join-Path $repo 'src\LightPOS.Migrator\bin\Release\net10.0\lightpos-migrate.exe'
$application = Join-Path $repo 'LightPOS\bin\Release\net10.0-windows\LightPOS.exe'
# The migrator reports failures on stderr, which Windows PowerShell would turn into terminating
# errors under 'Stop'; every exit code is checked explicitly instead.
$ErrorActionPreference = 'Continue'
$smoke = Join-Path $PSScriptRoot 'smoke-start.ps1'

$work = Join-Path ([IO.Path]::GetTempPath()) ("lightpos-drill-" + [guid]::NewGuid().ToString('N'))
$legacyTree = $null
if (-not $LegacyExecutable) {
    $legacyTree = Join-Path ([IO.Path]::GetTempPath()) ("lightpos-legacy-" + [guid]::NewGuid().ToString('N'))
    git -C $repo worktree add --detach $legacyTree $LegacyCommit 2>&1 | Out-Null
    dotnet build (Join-Path $legacyTree 'LightPOS\LightPOS.csproj') -c Release --nologo -v:quiet | Out-Null
    $LegacyExecutable = Join-Path $legacyTree 'LightPOS\bin\Release\net10.0-windows\LightPOS.exe'
    if (-not (Test-Path $LegacyExecutable)) {
        Write-Log "Building the legacy application at $LegacyCommit failed."
        git -C $repo worktree remove --force $legacyTree 2>&1 | Out-Null
        Save-Log; exit 1
    }
    Write-Log "Legacy application: built from commit $LegacyCommit"
}
$legacyFolder = Join-Path $work 'legacy'
$dataFolder = Join-Path $work 'data'
New-Item -ItemType Directory $legacyFolder, $dataFolder | Out-Null
$legacy = Join-Path $legacyFolder 'POS.db'
$target = Join-Path $dataFolder 'LightPOS.db'
Copy-Item (Join-Path $repo 'tests\fixtures\legacy\POS.db') $legacy

try {
    Write-Log ""
    Write-Log "## 1. Legacy database before the migration"
    $legacyHash = Get-Hash $legacy
    Write-Log "  sha256: $legacyHash"
    & $migrator inspect --database $legacy | ForEach-Object { Write-Log "  $_" }

    Write-Log ""
    Write-Log "## 2. Import with a failure injected after the products step"
    $out = & $migrator import --legacy $legacy --target $target --time-zone UTC --fail-after products 2>&1
    $exit = $LASTEXITCODE
    $out | ForEach-Object { Write-Log "  $_" }
    Assert-That ($exit -ne 0) "the import reports failure (exit code $exit)"
    Assert-That (-not (Test-Path $target)) "no new database exists"
    Assert-That (-not (Test-Path "$target.importing")) "no temporary file is left"
    Assert-That ((Get-Hash $legacy) -eq $legacyHash) "the legacy file is unchanged"

    Write-Log ""
    Write-Log "## 3. The legacy application still works on the legacy database"
    $run = Join-Path $work 'run-before'
    New-Item -ItemType Directory $run | Out-Null
    Copy-Item $legacy (Join-Path $run 'POS.db')
    $out = & $smoke -Executable $LegacyExecutable -WorkingDirectory $run -ForbiddenTitle 'LightPOS - User Management' 6>&1
    $exit = $LASTEXITCODE
    $out | ForEach-Object { Write-Log "  $_" }
    Assert-That ($exit -eq 0) "the application opens the legacy users instead of the first-run window"

    Write-Log ""
    Write-Log "## 4. Import"
    $out = & $migrator import --legacy $legacy --target $target --time-zone UTC 2>&1
    $exit = $LASTEXITCODE
    $out | ForEach-Object { Write-Log "  $_" }
    Assert-That ($exit -eq 0) "the import succeeds"
    & $migrator inspect --database $target | ForEach-Object { Write-Log "  $_" }
    Assert-That ((Get-Hash $legacy) -eq $legacyHash) "the legacy file is unchanged"
    $backup = Get-ChildItem (Join-Path $dataFolder 'backups') -Filter '*.db' | Select-Object -First 1
    Assert-That ($null -ne $backup -and (Get-Hash $backup.FullName) -eq $legacyHash) "the backup matches the legacy file"
    $run = Join-Path $work 'run-new'
    New-Item -ItemType Directory $run | Out-Null
    $env:Database__Path = $target
    $out = & $smoke -Executable $application -WorkingDirectory $run -ForbiddenTitle 'LightPOS - User Management' 6>&1
    $exit = $LASTEXITCODE
    Remove-Item Env:\Database__Path
    $out | ForEach-Object { Write-Log "  $_" }
    Assert-That ($exit -eq 0) "the new application opens the imported users instead of the first-run window"

    Write-Log ""
    Write-Log "## 5. Import again"
    $before = Get-Hash $target
    $out = & $migrator import --legacy $legacy --target $target --time-zone UTC 2>&1
    $exit = $LASTEXITCODE
    $out | Select-Object -Last 1 | ForEach-Object { Write-Log "  $_" }
    Assert-That ($exit -eq 0 -and (Get-Hash $target) -eq $before) "a second run changes nothing"

    Write-Log ""
    Write-Log "## 6. Roll back"
    $aside = "$target.rolled-back"
    Move-Item $target $aside
    Write-Log "  new database set aside as $([IO.Path]::GetFileName($aside))"
    Assert-That ((Get-Hash $legacy) -eq $legacyHash) "the legacy file still matches the hash recorded before the migration"
    $run = Join-Path $work 'run-after'
    New-Item -ItemType Directory $run | Out-Null
    Copy-Item $backup.FullName (Join-Path $run 'POS.db')
    $out = & $smoke -Executable $LegacyExecutable -WorkingDirectory $run -ForbiddenTitle 'LightPOS - User Management' 6>&1
    $exit = $LASTEXITCODE
    $out | ForEach-Object { Write-Log "  $_" }
    Assert-That ($exit -eq 0) "the legacy application works on the restored backup"

    Write-Log ""
    Write-Log "Result: all checks passed."
    Save-Log
    exit 0
}
finally {
    Microsoft.PowerShell.Management\Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue
    if ($legacyTree) { git -C $repo worktree remove --force $legacyTree 2>&1 | Out-Null }
}
