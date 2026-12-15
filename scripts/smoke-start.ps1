<#
.SYNOPSIS
    Starts the built application in an empty folder and checks that its first window appears.

.DESCRIPTION
    Copies nothing: the executable runs from its build folder with an empty temporary working
    directory, so it creates a fresh database there. Waits for a top-level window whose title
    starts with "LightPOS", prints the title, stops the process it started and exits with 0.
    Exits with 1 if the process ends early or no window appears in time.

.EXAMPLE
    ./scripts/smoke-start.ps1 -Executable LightPOS/bin/Release/net10.0-windows/LightPOS.exe
#>
[CmdletBinding()]
param(
    [string] $Executable = (Join-Path $PSScriptRoot '..\LightPOS\bin\Release\net10.0-windows\LightPOS.exe'),
    [int] $TimeoutSeconds = 30
)

$ErrorActionPreference = 'Stop'
$exe = (Resolve-Path $Executable).Path
$work = Join-Path ([IO.Path]::GetTempPath()) ("lightpos-smoke-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $work | Out-Null

$process = Start-Process -FilePath $exe -WorkingDirectory $work -PassThru
try {
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        $process.Refresh()
        if ($process.HasExited) {
            Write-Host "FAIL: the process exited with code $($process.ExitCode) before showing a window."
            exit 1
        }
        if ($process.MainWindowTitle -like 'LightPOS*') {
            Write-Host "OK: window '$($process.MainWindowTitle)' after $([int]((Get-Date) - $process.StartTime).TotalSeconds) s; responding: $($process.Responding)."
            exit 0
        }
        Start-Sleep -Milliseconds 500
    }
    Write-Host "FAIL: no LightPOS window within $TimeoutSeconds s."
    exit 1
}
finally {
    if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force }
    $process.WaitForExit()
    Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue
}
