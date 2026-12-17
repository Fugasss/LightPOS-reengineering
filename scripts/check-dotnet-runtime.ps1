<#
.SYNOPSIS
    Fails when the pinned .NET SDK or runtime image misses a security release.
.DESCRIPTION
    `dotnet list package --vulnerable` checks NuGet packages only. The .NET runtime that the release
    bundles (self-contained publish with the SDK pinned in global.json) and the runtime image of the
    Dockerfile are not packages, so it cannot see their vulnerabilities. This script reads both
    versions, looks them up in Microsoft's release metadata for the channel and fails if a later
    servicing release of the channel fixed security issues.
#>
param(
    [string]$Root = (Split-Path -Parent $PSScriptRoot),
    [string]$MetadataUrl
)

$ErrorActionPreference = 'Stop'

$sdk = (Get-Content (Join-Path $Root 'global.json') -Raw | ConvertFrom-Json).sdk.version
$dockerfile = Get-Content (Join-Path $Root 'Dockerfile') -Raw
if ($dockerfile -notmatch 'RUNTIME_IMAGE=mcr\.microsoft\.com/dotnet/aspnet:(\d+\.\d+\.\d+)-') {
    throw 'The runtime image tag was not found in the Dockerfile.'
}
$imageRuntime = $Matches[1]

$channel = ($sdk -split '\.')[0..1] -join '.'
if (-not $MetadataUrl) {
    $MetadataUrl = "https://builds.dotnet.microsoft.com/dotnet/release-metadata/$channel/releases.json"
}
$metadata = Invoke-RestMethod -Uri $MetadataUrl
$releases = $metadata.releases

$sdkRelease = $releases | Where-Object { @($_.sdks.version) -contains $sdk -or $_.sdk.version -eq $sdk } | Select-Object -First 1
if (-not $sdkRelease) { throw "SDK $sdk is not listed in the $channel release metadata." }
$sdkRuntime = $sdkRelease.runtime.version

function Get-MissedSecurityReleases([string]$runtime) {
    $current = [version]$runtime
    # Previews and release candidates ("10.0.0-rc.2") are not servicing releases.
    $releases | Where-Object { $_.security -and $_.'release-version' -match '^\d+\.\d+\.\d+$' -and [version]$_.'release-version' -gt $current } |
        Sort-Object { [version]$_.'release-version' }
}

$failed = $false
foreach ($item in @(
        @{ Name = "SDK $sdk (global.json) bundles runtime"; Runtime = $sdkRuntime },
        @{ Name = 'Runtime image (Dockerfile)'; Runtime = $imageRuntime })) {
    $missed = @(Get-MissedSecurityReleases $item.Runtime)
    if ($missed.Count -eq 0) {
        Write-Host "OK: $($item.Name) $($item.Runtime); latest $channel runtime is $($metadata.'latest-runtime')."
        continue
    }
    $failed = $true
    Write-Host "FAIL: $($item.Name) $($item.Runtime) misses $($missed.Count) security release(s):"
    foreach ($release in $missed) {
        $cves = @($release.'cve-list' | ForEach-Object { $_.'cve-id' }) -join ', '
        Write-Host "  $($release.'release-version') ($($release.'release-date')): $cves"
    }
}

if ($failed) {
    Write-Host "Update global.json and the Dockerfile images to the latest $channel release ($($metadata.'latest-release'), SDK $($metadata.'latest-sdk'))."
    exit 1
}
