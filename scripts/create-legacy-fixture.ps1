<#
.SYNOPSIS
    Creates the synthetic legacy database tests/fixtures/legacy/POS.db with the legacy backend.

.DESCRIPTION
    Builds the legacy solution, compiles tests/fixtures/legacy/CreateLegacyFixture.cs against
    its output, and runs it in a temporary folder, because the legacy backend works relative to
    the working directory (up to phase 2 it also wrote nh.config there). The console output is saved next to the database.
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

$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$msbuild = & $vswhere -latest -products * -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
if (-not $msbuild) { throw 'MSBuild not found. Install Visual Studio Build Tools 2022.' }
$csc = Join-Path (Split-Path $msbuild) 'Roslyn\csc.exe'

if (-not $NoBuild) {
    & $msbuild (Join-Path $repo 'LightPOS.sln') -restore -p:RestorePackagesConfig=true -p:Configuration=Release -nologo -v:quiet
    if ($LASTEXITCODE -ne 0) { throw "Build failed with exit code $LASTEXITCODE." }
}

$bin = Join-Path $repo 'LightPOS\bin\Release'
$work = Join-Path ([IO.Path]::GetTempPath()) ("lightpos-fixture-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $work | Out-Null
try {
    Copy-Item -Recurse (Join-Path $bin '*') $work
    # The application's binding redirects (NHibernate 4.0 -> 4.1) are needed by the generator as well.
    Copy-Item (Join-Path $bin 'LightPOS.exe.config') (Join-Path $work 'CreateLegacyFixture.exe.config')

    $refs = 'Backend.dll', 'NHibernate.dll', 'System.Data.SQLite.dll' | ForEach-Object { "-r:" + (Join-Path $work $_) }
    & $csc -nologo -target:exe -platform:anycpu "-out:$(Join-Path $work 'CreateLegacyFixture.exe')" @refs (Join-Path $repo 'tests\fixtures\legacy\CreateLegacyFixture.cs')
    if ($LASTEXITCODE -ne 0) { throw "Compiling the generator failed with exit code $LASTEXITCODE." }

    Push-Location $work
    try {
        $log = & (Join-Path $work 'CreateLegacyFixture.exe') 'POS.db' 2>&1 | ForEach-Object { "$_" }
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
