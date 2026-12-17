<#
.SYNOPSIS
    Checks the links of every tracked Markdown file outside external/.
.DESCRIPTION
    Relative links must point to an existing file or folder; a #anchor must match a heading of the
    target, using GitHub's rule for heading ids. With -External, http(s) links are requested too
    and must answer with a status below 400. Exits with 1 when a link is broken.
#>
param(
    [string]$Root = (Split-Path -Parent $PSScriptRoot),
    [switch]$External
)

$ErrorActionPreference = 'Stop'
Push-Location $Root
try {
    $files = git ls-files '*.md' | Where-Object { $_ -notlike 'external/*' }
    # A link must point to a file in the repository, not to a file that exists only on this
    # computer (an ignored or local file), so the targets are compared with the tracked files.
    $tracked = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    foreach ($path in git ls-files) {
        $full = [IO.Path]::GetFullPath((Join-Path $Root $path))
        [void]$tracked.Add($full)
        $folder = Split-Path $full
        while ($folder.Length -gt $Root.Length -and $tracked.Add($folder)) { $folder = Split-Path $folder }
    }
} finally {
    Pop-Location
}

function Get-Slug([string]$heading) {
    $text = $heading.Trim().ToLowerInvariant()
    $text = [regex]::Replace($text, '[^\p{L}\p{N}\s_-]', '')
    return ($text -replace ' ', '-')
}

$anchorCache = @{}
function Get-Anchors([string]$path) {
    if (-not $anchorCache.ContainsKey($path)) {
        $inFence = $false
        $slugs = [Collections.Generic.HashSet[string]]::new()
        foreach ($line in Get-Content -LiteralPath $path -Encoding UTF8) {
            if ($line -match '^\s*```') { $inFence = -not $inFence; continue }
            if (-not $inFence -and $line -match '^#{1,6}\s+(.+?)\s*#*\s*$') {
                $base = Get-Slug $Matches[1]
                $slug = $base
                $n = 1
                while (-not $slugs.Add($slug)) { $slug = "$base-$n"; $n++ }
            }
        }
        $anchorCache[$path] = $slugs
    }
    return $anchorCache[$path]
}

$broken = 0
$checked = 0
$externalLinks = @{}
foreach ($file in $files) {
    $full = Join-Path $Root $file
    $inFence = $false
    $lineNumber = 0
    foreach ($line in Get-Content -LiteralPath $full -Encoding UTF8) {
        $lineNumber++
        if ($line -match '^\s*```') { $inFence = -not $inFence; continue }
        if ($inFence) { continue }
        # Inline code is not a link.
        $text = [regex]::Replace($line, '`[^`]*`', '')
        foreach ($match in [regex]::Matches($text, '\]\(([^)\s]+)(?:\s+"[^"]*")?\)')) {
            $target = $match.Groups[1].Value
            if ($target -match '^(https?):') { $externalLinks[$target] = "${file}:$lineNumber"; continue }
            if ($target -match '^mailto:') { continue }
            $checked++
            $path, $anchor = $target -split '#', 2
            $resolved = if ($path) { [IO.Path]::GetFullPath((Join-Path (Split-Path $full) ([Uri]::UnescapeDataString($path)))) } else { $full }
            if (-not $tracked.Contains($resolved.TrimEnd('\', '/'))) {
                Write-Host "BROKEN ${file}:$lineNumber $target (not a file of the repository)"
                $broken++
                continue
            }
            if ($anchor -and $resolved -like '*.md' -and -not (Get-Anchors $resolved).Contains($anchor)) {
                Write-Host "BROKEN ${file}:$lineNumber $target (no heading '#$anchor')"
                $broken++
            }
        }
    }
}

if ($External) {
    foreach ($link in $externalLinks.Keys | Sort-Object) {
        $checked++
        try {
            $response = Invoke-WebRequest -Uri $link -Method Head -UseBasicParsing -MaximumRedirection 5 -TimeoutSec 20
            $status = [int]$response.StatusCode
        } catch {
            $status = if ($_.Exception.Response) { [int]$_.Exception.Response.StatusCode } else { 0 }
        }
        if ($status -eq 0 -or $status -ge 400) {
            Write-Host "BROKEN $($externalLinks[$link]) $link (status $status)"
            $broken++
        }
    }
}

Write-Host "$($files.Count) files, $checked links checked, $broken broken$(if (-not $External) { ' (external links not requested)' })."
if ($broken -gt 0) { exit 1 }
