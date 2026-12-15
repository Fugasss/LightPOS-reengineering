<#
.SYNOPSIS
    Starts the built application and checks that its first window appears.

.DESCRIPTION
    Runs the executable with an empty temporary working directory, or with -WorkingDirectory, so
    that it creates or opens the database there. Waits for a top-level window whose title starts
    with "LightPOS" and prints the title. With -ForbiddenTitle it then waits -SettleSeconds more and
    fails if a window with that title appears, for example the first-run window when a database
    with users was expected. Stops the process it started. Exits with 0 on success, 1 otherwise.

.EXAMPLE
    ./scripts/smoke-start.ps1
    ./scripts/smoke-start.ps1 -WorkingDirectory C:\drill\run -ForbiddenTitle 'LightPOS - User Management'
#>
[CmdletBinding()]
param(
    [string] $Executable = (Join-Path $PSScriptRoot '..\LightPOS\bin\Release\net10.0-windows\LightPOS.exe'),
    [int] $TimeoutSeconds = 30,
    [string] $WorkingDirectory,
    [string] $ForbiddenTitle,
    [int] $SettleSeconds = 5
)

$ErrorActionPreference = 'Stop'
$exe = (Resolve-Path $Executable).Path
$ownFolder = -not $WorkingDirectory
$work = if ($ownFolder) { Join-Path ([IO.Path]::GetTempPath()) ("lightpos-smoke-" + [guid]::NewGuid().ToString('N')) } else { (Resolve-Path $WorkingDirectory).Path }
if ($ownFolder) { New-Item -ItemType Directory $work | Out-Null }

Add-Type @'
using System; using System.Collections.Generic; using System.Runtime.InteropServices; using System.Text;
public static class SmokeWindows {
    private delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    public static List<string> Titles(int pid) {
        var titles = new List<string>();
        EnumWindows((h, l) => { uint p; GetWindowThreadProcessId(h, out p);
            if (p == pid && IsWindowVisible(h)) { var s = new StringBuilder(256); GetWindowText(h, s, 256); if (s.Length > 0) titles.Add(s.ToString()); }
            return true; }, IntPtr.Zero);
        return titles;
    }
}
'@

$process = Start-Process -FilePath $exe -WorkingDirectory $work -PassThru
try {
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    $first = $null
    while (-not $first -and (Get-Date) -lt $deadline) {
        $process.Refresh()
        if ($process.HasExited) {
            Write-Host "FAIL: the process exited with code $($process.ExitCode) before showing a window."
            exit 1
        }
        $first = [SmokeWindows]::Titles($process.Id) | Where-Object { $_ -like 'LightPOS*' } | Select-Object -First 1
        if (-not $first) { Start-Sleep -Milliseconds 500 }
    }
    if (-not $first) {
        Write-Host "FAIL: no LightPOS window within $TimeoutSeconds s."
        exit 1
    }
    Write-Host "OK: window '$first' after $([int]((Get-Date) - $process.StartTime).TotalSeconds) s."

    if ($ForbiddenTitle) {
        $settle = (Get-Date).AddSeconds($SettleSeconds)
        while ((Get-Date) -lt $settle) {
            $titles = [SmokeWindows]::Titles($process.Id)
            if ($titles -contains $ForbiddenTitle) {
                Write-Host "FAIL: the window '$ForbiddenTitle' appeared; windows: $($titles -join ', ')."
                exit 1
            }
            Start-Sleep -Milliseconds 500
        }
        Write-Host "OK: no '$ForbiddenTitle' window within $SettleSeconds s; windows: $(([SmokeWindows]::Titles($process.Id)) -join ', ')."
    }
    exit 0
}
finally {
    if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force }
    $process.WaitForExit()
    if ($ownFolder) { Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue }
}
