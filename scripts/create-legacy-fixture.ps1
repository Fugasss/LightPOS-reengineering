<#
.SYNOPSIS
    Creates the synthetic legacy database tests/fixtures/legacy/POS.db with the legacy backend.

.DESCRIPTION
    Builds tests/fixtures/legacy/CreateLegacyFixture.csproj, which uses the legacy backend, and
    runs it in a temporary folder, because the legacy backend works relative to the working
    directory (up to phase 2 it also wrote nh.config there). The console output is saved next to the database.
    Salts and audit timestamps differ on every run, so the bytes of the file differ as well.

.EXAMPLE
    ./scripts/create-legacy-fixture.ps1 -Force
#>
[CmdletBinding()]
param(
    [string] $Output = (Join-Path $PSScriptRoot '..\tests\fixtures\legacy\POS.db'),
    [switch] $Force,
    [switch] $NoBuild
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$Output = [IO.Path]::GetFullPath($Output)

if ((Test-Path $Output) -and -not $Force) {
    throw "$Output exists. Use -Force to replace it."
}

$project = Join-Path $repo 'tests\fixtures\legacy\CreateLegacyFixture.csproj'
if (-not $NoBuild) {
    dotnet build $project -c Release --nologo -v:quiet
    if ($LASTEXITCODE -ne 0) { throw "Building the generator failed with exit code $LASTEXITCODE." }
}

$bin = Join-Path $repo 'tests\fixtures\legacy\bin\Release\net10.0-windows'
$work = Join-Path ([IO.Path]::GetTempPath()) ("lightpos-fixture-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $work | Out-Null
try {
    Push-Location $work
    try {
        $log = & (Join-Path $bin 'CreateLegacyFixture.exe') 'POS.db' 2>&1 | ForEach-Object { "$_" }
        $exit = $LASTEXITCODE
    }
    finally { Pop-Location }

    $log | ForEach-Object { Write-Host $_ }
    if ($exit -ne 0) { throw "The generator failed with exit code $exit." }

    Copy-Item (Join-Path $work 'POS.db') $Output -Force
    $header = @(
        "# command: scripts/create-legacy-fixture.ps1"
        "# date (UTC): $([DateTime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ'))"
        "# exit code: $exit"
        "# sha256 of POS.db: $((Get-FileHash $Output -Algorithm SHA256).Hash.ToLowerInvariant())"
        ""
    )
    [IO.File]::WriteAllLines([IO.Path]::ChangeExtension($Output, '.log'), [string[]]($header + $log), (New-Object Text.UTF8Encoding $false))
}
finally {
    Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue
}
