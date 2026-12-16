<#
.SYNOPSIS
    Breaks the lines and complexity of two metrics runs down by project, for the evaluation.

.DESCRIPTION
    Reads lines.csv and functions.csv of a baseline and an after folder written by metrics.ps1 and
    prints Markdown tables: physical and code lines per project (designer files apart), generated
    EF Core migrations apart, and every function with a cyclomatic complexity above 10. Nothing is
    measured again; the numbers come from those files only.

.EXAMPLE
    ./scripts/metrics-breakdown.ps1 > docs/evidence/after/breakdown.md
#>
[CmdletBinding()]
param(
    [string] $Baseline = (Join-Path $PSScriptRoot '..\docs\evidence\baseline'),
    [string] $After = (Join-Path $PSScriptRoot '..\docs\evidence\after')
)

$ErrorActionPreference = 'Stop'

function Get-Project([string] $file) {
    $parts = $file -split '[\\/]'
    if ($parts[0] -eq 'src' -or $parts[0] -eq 'external') { return "$($parts[0])/$($parts[1])" }
    return $parts[0]
}

function Write-LineTable([string] $title, [string] $folder) {
    $rows = Import-Csv (Join-Path $folder 'lines.csv') | Where-Object group -eq 'application'
    "### $title"
    ''
    '| Project | Files | Lines (no designer) | Code lines (no designer) | Designer lines |'
    '|---|---|---|---|---|'
    $groups = $rows | ForEach-Object {
        $project = Get-Project $_.file
        if ($_.file -match 'Migrations[\\/]') { $project = "$project (generated migrations)" }
        $_ | Add-Member -NotePropertyName project -NotePropertyValue $project -PassThru
    } | Group-Object project | Sort-Object Name
    foreach ($g in $groups) {
        $plain = @($g.Group | Where-Object designer -eq 'False')
        $designer = @($g.Group | Where-Object designer -eq 'True')
        $lines = ($plain | Measure-Object lines -Sum).Sum
        $code = ($plain | Measure-Object code -Sum).Sum
        $designerLines = ($designer | Measure-Object lines -Sum).Sum
        "| $($g.Name) | $($g.Count) | $([int]$lines) | $([int]$code) | $([int]$designerLines) |"
    }
    $plainAll = @($rows | Where-Object designer -eq 'False')
    "| **Total** | $($rows.Count) | $([int]($plainAll | Measure-Object lines -Sum).Sum) | $([int]($plainAll | Measure-Object code -Sum).Sum) | $([int](@($rows | Where-Object designer -eq 'True') | Measure-Object lines -Sum).Sum) |"
    ''
}

function Write-ComplexTable([string] $title, [string] $folder) {
    $functions = Import-Csv (Join-Path $folder 'functions.csv') | Where-Object { [int]$_.ccn -gt 10 } | Sort-Object { [int]$_.ccn } -Descending
    "### $title"
    ''
    '| CCN | NLOC | Function | File |'
    '|---|---|---|---|'
    foreach ($f in $functions) { "| $($f.ccn) | $($f.nloc) | ``$($f.function)`` | ``$($f.file -replace '\\', '/')`` |" }
    ''
}

'# Lines and complexity by project'
''
"Derived by ``scripts/metrics-breakdown.ps1`` from ``lines.csv`` and ``functions.csv`` of $((Resolve-Path $Baseline -Relative) -replace '\\', '/') and $((Resolve-Path $After -Relative) -replace '\\', '/'). Generated EF Core migrations are listed apart."
''
Write-LineTable 'Baseline' $Baseline
Write-LineTable 'After' $After
Write-ComplexTable 'Functions with CCN above 10, baseline' $Baseline
Write-ComplexTable 'Functions with CCN above 10, after' $After
