<#
.SYNOPSIS
    Writes THIRD-PARTY-NOTICES.txt for the published desktop application.

.DESCRIPTION
    Lists every NuGet package that the restore of LightPOS/LightPOS.csproj resolved (from
    obj/project.assets.json), with the licence that the package declares in its .nuspec in the
    NuGet packages folder, and adds the components that do not come as a package: the .NET runtime
    and the vendored ModernUIDoneRight library. Run it after the release publish, so that the
    runtime-specific packages are included.

.EXAMPLE
    ./scripts/third-party-notices.ps1 -Output out/THIRD-PARTY-NOTICES.txt
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Output,
    [string] $Assets = (Join-Path $PSScriptRoot '..\LightPOS\obj\project.assets.json')
)

$ErrorActionPreference = 'Stop'
$assetsJson = Get-Content $Assets -Raw | ConvertFrom-Json
$packagesFolder = $assetsJson.project.restore.packagesPath
if (-not $packagesFolder) { $packagesFolder = Join-Path $HOME '.nuget\packages' }

$rows = foreach ($property in $assetsJson.libraries.PSObject.Properties) {
    if ($property.Value.type -ne 'package') { continue }
    $id, $version = $property.Name.Split('/')
    $nuspec = Join-Path $packagesFolder (Join-Path $property.Value.path ($id.ToLowerInvariant() + '.nuspec'))
    $license = 'unknown'
    $url = ''
    if (Test-Path $nuspec) {
        [xml] $spec = Get-Content $nuspec -Raw
        $metadata = $spec.package.metadata
        if ($metadata.license) {
            $license = if ($metadata.license.type -eq 'expression') { $metadata.license.'#text' } else { "file in the package: $($metadata.license.'#text')" }
        }
        elseif ($metadata.licenseUrl) { $license = "see $($metadata.licenseUrl)" }
        $url = $metadata.projectUrl
    }
    [pscustomobject]@{ Id = $id; Version = $version; License = $license; Url = $url }
}

$lines = [System.Collections.Generic.List[string]]::new()
$lines.Add('LightPOS - third-party notices')
$lines.Add('')
$lines.Add('LightPOS is published under the MIT licence (LICENSE). The release contains the components')
$lines.Add('below, each under its own licence. The NuGet packages are listed with the licence they declare.')
$lines.Add('')
$lines.Add('Components that are not NuGet packages:')
$lines.Add('  .NET runtime and Windows Desktop runtime (self-contained) - MIT - https://github.com/dotnet/runtime')
$lines.Add('  ModernUIDoneRight by NickAc, vendored in external/ModernUIDoneRight - MIT - https://github.com/NickAcPT/ModernUIDoneRight')
$lines.Add('  SQLite (inside SQLitePCLRaw.lib.e_sqlite3) - public domain - https://www.sqlite.org/copyright.html')
$lines.Add('')
$lines.Add('NuGet packages:')
foreach ($row in $rows | Sort-Object Id) {
    $lines.Add("  $($row.Id) $($row.Version) - $($row.License)$(if ($row.Url) { " - $($row.Url)" })")
}
$unknown = @($rows | Where-Object License -eq 'unknown')
New-Item -ItemType Directory -Force (Split-Path ([IO.Path]::GetFullPath($Output))) | Out-Null
[IO.File]::WriteAllLines([IO.Path]::GetFullPath($Output), [string[]]$lines, (New-Object Text.UTF8Encoding $false))
Write-Host "Wrote $($rows.Count) packages to $Output."
if ($unknown.Count -gt 0) {
    Write-Host "No licence found for: $(($unknown | ForEach-Object Id) -join ', ')"
    exit 1
}
