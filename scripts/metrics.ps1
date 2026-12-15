<#
.SYNOPSIS
    Measures the code and saves the raw output of every tool to an evidence folder.

.DESCRIPTION
    Measures, for the projects of the application (every folder with a .csproj outside
    external/, tests/ and packages/), and for the vendored UI library separately:
      - lines: physical lines per file, designer files apart (lines.csv)
      - NLOC, cyclomatic complexity per function (lizard, functions.csv, lizard.txt)
      - duplicated code (lizard -Eduplicate, duplication.txt)
        lizard skips generated *.Designer.cs files; their lines are counted in lines.csv
      - ReSharper inspections (InspectCode, inspectcode.sarif, inspections.csv)
      - build result, compiler and analyzer warnings (build.log)
      - vulnerable packages (NuGet audit warnings in build.log; dotnet list package)
      - direct DataManager calls from forms and from the whole UI project (datamanager-calls.txt)
      - churn per file over the history up to -ChurnRef (churn.csv)
    summary.md is derived from these files only.

    The tool versions are pinned so that phase 10 can repeat the measurement with the same tools.

.EXAMPLE
    ./scripts/metrics.ps1 -OutDir docs/evidence/baseline
#>
[CmdletBinding()]
param(
    [string] $OutDir = (Join-Path $PSScriptRoot '..\docs\evidence\baseline'),
    [string] $LizardVersion = '1.26.1',
    [string] $InspectCodeVersion = '2026.3.1',
    # Churn is counted over the history up to this commit; use v0-legacy-baseline for the baseline.
    [string] $ChurnRef = 'HEAD'
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
New-Item -ItemType Directory -Force $OutDir | Out-Null
$OutDir = (Resolve-Path $OutDir).Path
$utf8 = New-Object Text.UTF8Encoding $false
function Save-Text([string] $name, $lines) {
    [IO.File]::WriteAllLines((Join-Path $OutDir $name), [string[]]@($lines), $utf8)
}
# Paths in the evidence are relative to the repository, never machine-specific.
function ConvertTo-RepoPath([string] $text) {
    $text.Replace($repo + '\', '').Replace($repo, '<repo>').Replace(($repo -replace '\\', '/') + '/', '').Replace($env:USERPROFILE, '<home>')
}

Push-Location $repo
try {
    # Tools ----------------------------------------------------------------------------------
    $tools = Join-Path $repo 'artifacts\.tools'
    $venv = Join-Path $tools 'venv'
    if (-not (Test-Path (Join-Path $venv 'Scripts\python.exe'))) {
        New-Item -ItemType Directory -Force $tools | Out-Null
        python -m venv $venv
    }
    $py = Join-Path $venv 'Scripts\python.exe'
    & $py -m pip install --quiet --disable-pip-version-check "lizard==$LizardVersion"
    if ($LASTEXITCODE -ne 0) { throw 'Installing lizard failed.' }

    $jbPath = Join-Path $tools 'jb'
    $jb = Join-Path $jbPath 'jb.exe'
    $installed = if (Test-Path $jb) { (dotnet tool list --tool-path $jbPath) -match [regex]::Escape($InspectCodeVersion) } else { $false }
    if (-not $installed) {
        dotnet tool install JetBrains.ReSharper.GlobalTools --version $InspectCodeVersion --tool-path $jbPath | Out-Null
        if ($LASTEXITCODE -ne 0) { throw 'Installing InspectCode failed.' }
    }

    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    $msbuild = & $vswhere -latest -products * -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1

    $commit = git rev-parse HEAD
    Save-Text 'environment.txt' @(
        "commit: $commit"
        "describe: $(git describe --tags --always)"
        "date (UTC): $([DateTime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ'))"
        "lizard: $(& $py -m lizard --version)"
        "inspectcode (JetBrains.ReSharper.GlobalTools): $InspectCodeVersion"
        "python: $(& $py --version)"
        "msbuild: $(& $msbuild -version -nologo | Select-Object -Last 1)"
        "dotnet sdk: $(dotnet --version)"
        "git: $(git --version)"
    )

    # Scope ----------------------------------------------------------------------------------
    $excluded = '^(external|tests|packages|artifacts)[\\/]'
    $projects = git ls-files '*.csproj' | Where-Object { $_ -notmatch $excluded }
    $appRoots = @($projects | ForEach-Object { ($_ -split '/')[0] } | Sort-Object -Unique)
    $libRoots = @(git ls-files 'external/*.csproj' | ForEach-Object { Split-Path $_ -Parent } | Sort-Object -Unique)
    Save-Text 'scope.txt' (@('application:') + ($appRoots | ForEach-Object { "  $_" }) + @('vendored library:') + ($libRoots | ForEach-Object { "  $_" }))

    # Physical lines ----------------------------------------------------------------------------
    $rows = foreach ($root in $appRoots + $libRoots) {
        foreach ($f in git ls-files "$root/*.cs") {
            $text = [IO.File]::ReadAllLines((Join-Path $repo $f))
            $blank = @($text | Where-Object { $_ -match '^\s*$' }).Count
            $comment = @($text | Where-Object { $_ -match '^\s*//' }).Count
            [pscustomobject]@{
                group    = if ($libRoots -contains $root) { 'library' } else { 'application' }
                root     = $root
                file     = $f
                designer = $f -like '*.Designer.cs'
                lines    = $text.Count
                blank    = $blank
                comment  = $comment
                code     = $text.Count - $blank - $comment
            }
        }
    }
    $rows | Export-Csv -NoTypeInformation -Encoding UTF8 (Join-Path $OutDir 'lines.csv')

    # Complexity and duplication -----------------------------------------------------------------
    $lizardArgs = @('-l', 'csharp', '-x', '*/obj/*', '-x', '*/bin/*', '-x', '*.Designer.cs')
    $appLizard = & $py -m lizard @lizardArgs --csv @appRoots
    Save-Text 'functions.csv' (@('nloc,ccn,tokens,params,length,location,file,function,long_name,start,end') + ($appLizard | ForEach-Object { ConvertTo-RepoPath $_ }))
    Save-Text 'lizard.txt' (& $py -m lizard @lizardArgs -C 10 @appRoots | ForEach-Object { ConvertTo-RepoPath $_ })
    Save-Text 'duplication.txt' (& $py -m lizard @lizardArgs -Eduplicate @appRoots | ForEach-Object { ConvertTo-RepoPath $_ })
    if ($libRoots) {
        Save-Text 'library-functions.csv' (@('nloc,ccn,tokens,params,length,location,file,function,long_name,start,end') + (& $py -m lizard @lizardArgs --csv @libRoots | ForEach-Object { ConvertTo-RepoPath $_ }))
    }

    # Build --------------------------------------------------------------------------------------
    $env:DOTNET_CLI_UI_LANGUAGE = 'en-US'
    $buildLog = Join-Path $OutDir 'build.raw.log'
    & $msbuild LightPOS.sln -restore -p:RestorePackagesConfig=true -p:Configuration=Release -t:Rebuild -nologo -v:quiet "-flp:logfile=$buildLog;verbosity=minimal;encoding=utf-8" | Out-Null
    $buildExit = $LASTEXITCODE
    $log = Get-Content -Encoding UTF8 $buildLog | ForEach-Object { ConvertTo-RepoPath $_ }
    Remove-Item $buildLog
    Save-Text 'build.log' (@("# MSBuild LightPOS.sln -restore -t:Rebuild -p:Configuration=Release", "# exit code: $buildExit", '') + $log)

    # A warning is reported once per project and once more per solution; count distinct lines.
    $warnings = @($log | Where-Object { $_ -match ': warning ([A-Z]+\d+)' } | Sort-Object -Unique)
    $errors = @($log | Where-Object { $_ -match ': error ' } | Sort-Object -Unique)
    $vulnerable = @($warnings | Where-Object { $_ -match 'warning NU190[1-4]' })

    # dotnet list package supports PackageReference only; its output is kept either way.
    $dotnetList = & dotnet list LightPOS.sln package --vulnerable --include-transitive 2>&1 | ForEach-Object { ConvertTo-RepoPath "$_" }
    Save-Text 'vulnerable-packages.txt' (@('# NuGet audit warnings from build.log (NU1901-NU1904)') + $vulnerable + @('', '# dotnet list LightPOS.sln package --vulnerable --include-transitive', "# exit code: $LASTEXITCODE") + $dotnetList)

    # InspectCode ------------------------------------------------------------------------------
    $sarifRaw = Join-Path $OutDir 'inspectcode.raw.sarif'
    # InspectCode reports warnings on stderr; Windows PowerShell turns them into terminating
    # errors under ErrorActionPreference Stop, so the exit code decides instead.
    $ErrorActionPreference = 'Continue'
    $inspectOut = & $jb inspectcode LightPOS.sln --no-build --severity=SUGGESTION --format=Sarif "--output=$sarifRaw" 2>&1 | ForEach-Object { ConvertTo-RepoPath "$_" }
    $inspectExit = $LASTEXITCODE
    $ErrorActionPreference = 'Stop'
    Save-Text 'inspectcode.log' (@("# jb inspectcode LightPOS.sln --no-build --severity=SUGGESTION --format=Sarif", "# exit code: $inspectExit") + $inspectOut)
    if ($inspectExit -ne 0 -or -not (Test-Path $sarifRaw)) { throw "InspectCode failed with exit code $inspectExit; see inspectcode.log." }
    $sarifText = ConvertTo-RepoPath ([IO.File]::ReadAllText($sarifRaw)).Replace('file:///' + ($repo -replace '\\', '/') + '/', '')
    Remove-Item $sarifRaw
    [IO.File]::WriteAllText((Join-Path $OutDir 'inspectcode.sarif'), $sarifText, $utf8)
    $sarif = $sarifText | ConvertFrom-Json
    $issues = foreach ($r in $sarif.runs[0].results) {
        $uri = [uri]::UnescapeDataString($r.locations[0].physicalLocation.artifactLocation.uri) -replace '\\', '/'
        [pscustomobject]@{
            group    = if ($uri -like 'external/*') { 'library' } elseif ($uri -like 'tests/*') { 'tests' } else { 'application' }
            designer = $uri -like '*.Designer.cs'
            level    = if ($r.level) { $r.level } else { 'warning' }
            rule     = $r.ruleId
            file     = $uri
            line     = $r.locations[0].physicalLocation.region.startLine
        }
    }
    $issues | Export-Csv -NoTypeInformation -Encoding UTF8 (Join-Path $OutDir 'inspections.csv')
    $appIssues = @($issues | Where-Object { $_.group -eq 'application' -and -not $_.designer })

    # DataManager calls from forms ---------------------------------------------------------------
    function Measure-Calls($lines) {
        $n = @($lines | ForEach-Object { ([regex]::Matches($_, 'DataManager\.')).Count } | Measure-Object -Sum).Sum
        if ($n) { $n } else { 0 }
    }
    $calls = git grep -n -E 'DataManager\.' -- '*Forms/*.cs' ':!*.Designer.cs' ':!external' ':!tests'
    $callCount = Measure-Calls $calls
    # The UI project is the one that contains the Forms folder.
    $uiRoots = @($appRoots | Where-Object { git ls-files "$_/Forms/*.cs" })
    $uiCalls = if ($uiRoots) { git grep -n -E 'DataManager\.' -- ($uiRoots | ForEach-Object { "$_/*.cs" }) ':!*.Designer.cs' } else { @() }
    $uiCallCount = Measure-Calls $uiCalls
    Save-Text 'datamanager-calls.txt' (@('# git grep -n -E "DataManager\." in Forms/*.cs, without designer files', "# occurrences: $callCount") + $calls +
        @('', "# the same in all files of the UI project ($($uiRoots -join ', '))", "# occurrences: $uiCallCount") + $uiCalls)

    # Churn ------------------------------------------------------------------------------------
    $churn = @{}
    $commitsPerFile = @{}
    foreach ($line in git log --numstat --format= --no-renames $ChurnRef) {
        if ($line -match '^(\d+|-)\t(\d+|-)\t(.+)$') {
            $f = $Matches[3]
            $added = if ($Matches[1] -eq '-') { 0 } else { [int]$Matches[1] }
            $deleted = if ($Matches[2] -eq '-') { 0 } else { [int]$Matches[2] }
            $churn[$f] = [int]$churn[$f] + $added + $deleted
            $commitsPerFile[$f] = [int]$commitsPerFile[$f] + 1
        }
    }
    $churn.Keys | Where-Object { $_ -like '*.cs' } | ForEach-Object {
        [pscustomobject]@{ file = $_; commits = $commitsPerFile[$_]; lines_changed = $churn[$_] }
    } | Sort-Object lines_changed -Descending | Export-Csv -NoTypeInformation -Encoding UTF8 (Join-Path $OutDir 'churn.csv')

    # Summary ------------------------------------------------------------------------------------
    $fn = Import-Csv (Join-Path $OutDir 'functions.csv')
    $ccn = $fn | ForEach-Object { [int]$_.ccn }
    $app = $rows | Where-Object group -eq 'application'
    $lib = $rows | Where-Object group -eq 'library'
    $dupLine = (Get-Content (Join-Path $OutDir 'duplication.txt') | Where-Object { $_ -match 'Total duplicate rate' }) -join ' '
    $topChurn = Import-Csv (Join-Path $OutDir 'churn.csv') | Select-Object -First 5

    $sum = @(
        "# Metrics summary"
        ""
        "Commit ``$commit``. Derived only from the files in this folder; tool versions in ``environment.txt``."
        ""
        "| Metric | Value | Source |"
        "|---|---|---|"
        "| Application projects | $($appRoots -join ', ') | scope.txt |"
        "| Application .cs files | $(@($app).Count) | lines.csv |"
        "| Application lines, without designer files (physical / code) | $(($app | Where-Object { -not $_.designer } | Measure-Object lines -Sum).Sum) / $(($app | Where-Object { -not $_.designer } | Measure-Object code -Sum).Sum) | lines.csv |"
        "| Application lines in designer files (physical) | $(($app | Where-Object designer | Measure-Object lines -Sum).Sum) | lines.csv |"
        "| Vendored library lines (physical) | $(($lib | Measure-Object lines -Sum).Sum) | lines.csv |"
        "| Functions (lizard) | $(@($fn).Count) | functions.csv |"
        "| NLOC in functions (lizard) | $(($fn | ForEach-Object { [int]$_.nloc } | Measure-Object -Sum).Sum) | functions.csv |"
        "| Cyclomatic complexity: mean / max | $([math]::Round(($ccn | Measure-Object -Average).Average, 2)) / $(($ccn | Measure-Object -Maximum).Maximum) | functions.csv |"
        "| Functions with CCN > 10 | $(@($ccn | Where-Object { $_ -gt 10 }).Count) | functions.csv |"
        "| Duplication | $(if ($dupLine) { $dupLine.Trim() } else { 'see duplication.txt' }) | duplication.txt |"
        "| Build exit code | $buildExit | build.log |"
        "| Build errors / distinct warnings | $($errors.Count) / $($warnings.Count) | build.log |"
        "| Vulnerable package warnings (NU1901-NU1904) | $($vulnerable.Count) | vulnerable-packages.txt |"
        "| Direct ``DataManager.`` calls in forms / in the whole UI project | $callCount / $uiCallCount | datamanager-calls.txt |"
        "| InspectCode exit code | $inspectExit | inspectcode.sarif |"
        "| InspectCode issues in application code, without designer files: error / warning / note | $(@($appIssues | Where-Object level -eq 'error').Count) / $(@($appIssues | Where-Object level -eq 'warning').Count) / $(@($appIssues | Where-Object level -eq 'note').Count) | inspections.csv |"
        ""
        "Warnings by code:"
        ""
        "| Code | Count |"
        "|---|---|"
    ) + ($warnings | ForEach-Object { [regex]::Match($_, 'warning ([A-Z]+\d+)').Groups[1].Value } | Group-Object | Sort-Object Count -Descending | ForEach-Object { "| $($_.Name) | $($_.Count) |" }) + @(
        ""
        "Most frequent InspectCode rules in application code, without designer files:"
        ""
        "| Rule | Level | Count |"
        "|---|---|---|"
    ) + ($appIssues | Group-Object rule, level | Sort-Object Count -Descending | Select-Object -First 10 | ForEach-Object { "| $($_.Group[0].rule) | $($_.Group[0].level) | $($_.Count) |" }) + @(
        ""
        "Files with the highest churn (all commits up to ``$ChurnRef``):"
        ""
        "| File | Commits | Lines changed |"
        "|---|---|---|"
    ) + ($topChurn | ForEach-Object { "| ``$($_.file)`` | $($_.commits) | $($_.lines_changed) |" })
    Save-Text 'summary.md' $sum
    $sum | ForEach-Object { Write-Host $_ }
}
finally {
    Pop-Location
}
