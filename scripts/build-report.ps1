<#
.SYNOPSIS
    Builds docs/report/report.pdf from docs/report/report.md.
.DESCRIPTION
    Converts the Markdown with Markdig (scripts/report/ReportToHtml.cs, a .NET file-based app) and
    prints the HTML to PDF with Microsoft Edge in headless mode. Needs the .NET 10 SDK and Edge.
#>
param(
    [string]$BaseUrl = 'https://github.com/Fugasss/LightPOS-reengineering/blob/master/docs/report/'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$source = Join-Path $root 'docs/report/report.md'
$pdf = Join-Path $root 'docs/report/report.pdf'
$work = Join-Path $root 'artifacts/report'
New-Item -ItemType Directory -Force $work | Out-Null
$html = Join-Path $work 'report.html'

dotnet run (Join-Path $PSScriptRoot 'report/ReportToHtml.cs') -- $source $html $BaseUrl
if ($LASTEXITCODE -ne 0) { throw "ReportToHtml failed with exit code $LASTEXITCODE" }

$edge = @(
    "${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe",
    "$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $edge) { throw 'Microsoft Edge was not found.' }

# A separate profile keeps the headless run away from the user's browser profile.
$profileDir = Join-Path $work 'edge-profile'
$htmlUri = ([Uri](Resolve-Path $html).Path).AbsoluteUri
# Start-Process joins the arguments with spaces and does not quote them; the paths may contain spaces.
$arguments = @('--headless', '--disable-gpu', '--no-first-run', "--user-data-dir=`"$profileDir`"",
    '--no-pdf-header-footer', "--print-to-pdf=`"$pdf`"", "`"$htmlUri`"")
$process = Start-Process -FilePath $edge -ArgumentList $arguments -Wait -PassThru -WindowStyle Hidden
if ($process.ExitCode -ne 0 -or -not (Test-Path $pdf)) { throw "Edge did not write the PDF (exit code $($process.ExitCode))." }

Write-Host "Wrote $pdf ($((Get-Item $pdf).Length) bytes)"
