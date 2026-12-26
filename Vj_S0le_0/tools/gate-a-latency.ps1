# gate-a-latency.ps1 - Gate A measurement harness (TV-first, projector-ready)
#
# Runs Vj_S0le_0 with --program-out on a chosen display + --smoke-latency for
# N seconds, then extracts SMOKE-SUMMARY and gpu-pipeline latency from the
# newest session log. Optionally wraps PresentMon for scanout/input-to-photon
# metrics when presentmon is on PATH.
#
# Usage (from repo root Vj_S0le_0\):
#   .\tools\gate-a-latency.ps1                      # 30s on out-screen 1 (TV)
#   .\tools\gate-a-latency.ps1 -Seconds 60 -OutScreen 1
#   .\tools\gate-a-latency.ps1 -PresentMon          # also capture PresentMon CSV
#   .\tools\gate-a-latency.ps1 -FullscreenPrimary   # fullscreen main window instead of program-out
#
# Notes:
#   - --smoke-latency measures submit->glFinish (GPU pipeline), NOT scanout.
#     For real input-to-photon you need PresentMon (MsBetweenPresents /
#     InputToPhotonLatency) or a photodiode on the projector.
#   - -OutScreen indexes System.Windows.Forms.Screen.AllScreens (0 = primary).
#     DISPLAY5/TV here is normally index 1 - verify with Windows display settings.
#   - The app writes logs to <exeDir>\logs\session-*.log.

[CmdletBinding()]
param(
    [int]$Seconds = 30,
    [int]$OutScreen = 1,
    [string]$ExePath = "",
    [switch]$PresentMon,
    [switch]$FullscreenPrimary,
    [switch]$KeepOpen
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
$releaseDir = Join-Path $repoRoot "Vj_S0le_0\bin\Release\net10.0-windows10.0.22621"

if ([string]::IsNullOrWhiteSpace($ExePath)) {
    $ExePath = Join-Path $releaseDir "Vj_S0le_0.exe"
}
if (-not (Test-Path $ExePath)) {
    Write-Error "Exe not found: $ExePath - run 'dotnet build -c Release' first."
    exit 1
}
$exeDir = Split-Path -Parent $ExePath
$logDir = Join-Path $exeDir "logs"

# newest log BEFORE run so we can diff afterwards
$before = @()
if (Test-Path $logDir) { $before = Get-ChildItem $logDir -Filter "session-*.log" | Select-Object -ExpandProperty FullName }

# build args
if ($FullscreenPrimary) {
    $appArgs = @("--fullscreen", "--smoke-latency", "--smoke-seconds", "$Seconds", "--smoke-exit", "--no-dialog")
} else {
    $appArgs = @("--program-out", "--out-screen", "$OutScreen", "--smoke-latency", "--smoke-seconds", "$Seconds", "--smoke-exit", "--no-dialog")
}

Write-Host "=== Gate A latency harness ===" -ForegroundColor Cyan
Write-Host "Exe        : $ExePath"
Write-Host "Duration   : ${Seconds}s"
if ($FullscreenPrimary) { Write-Host "Mode       : fullscreen primary" }
else { Write-Host "Mode       : program-out on screen index $OutScreen" }
Write-Host "App args   : $($appArgs -join ' ')"

# optional PresentMon wrapper (ETW trace -> CSV) - best effort
$pmProc = $null
$pmCsv = Join-Path $env:TEMP "gate-a-presentmon-$([DateTime]::Now.ToString('yyyyMMdd-HHmmss')).csv"
if ($PresentMon) {
    $pm = Get-Command presentmon,presentmon64 -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($pm) {
        Write-Host "PresentMon : $($pm.Source) -> $pmCsv"
        $pmProc = Start-Process -FilePath $pm.Source -PassThru -ArgumentList @(
            "--process_name", "Vj_S0le_0.exe",
            "--output_csv", $pmCsv,
            "--terminate_after_ten_seconds"
        )
        Start-Sleep -Milliseconds 800  # let ETW session attach before app starts
    } else {
        Write-Warning "PresentMon not found on PATH - skipping ETW capture."
        Write-Warning "Download: https://github.com/GameTechDev/PresentMon/releases (PresentMon.exe)"
        Write-Warning "Then re-run with -PresentMon, or use a photodiode on the display."
    }
}

try {
    $p = Start-Process -FilePath $ExePath -ArgumentList $appArgs -PassThru -Wait
    Write-Host "App exited : code $($p.ExitCode)"
} finally {
    if ($pmProc -and -not $pmProc.HasExited) { Stop-Process -Id $pmProc.Id -Force -ErrorAction SilentlyContinue }
}

# find the new session log
$after = @(Get-ChildItem $logDir -Filter "session-*.log" -ErrorAction SilentlyContinue | Select-Object -ExpandProperty FullName)
$newLog = $after | Where-Object { $before -notcontains $_ } | Sort-Object | Select-Object -Last 1
if (-not $newLog) { $newLog = $after | Sort-Object | Select-Object -Last 1 }
if (-not $newLog) { Write-Error "No session log found in $logDir"; exit 1 }

Write-Host "`n=== Log: $newLog ===" -ForegroundColor Cyan
$lines = Get-Content $newLog
$summary = $lines | Where-Object { $_ -match "SMOKE-SUMMARY" } | Select-Object -Last 1
$latency = $lines | Where-Object { $_ -match "gpu pipeline latency" } | Select-Object -Last 1
$output  = $lines | Where-Object { $_ -match "\[Output\]" } | Select-Object -Last 5

if ($latency) { Write-Host $latency }
if ($summary)  { Write-Host $summary }
$output | ForEach-Object { Write-Host $_ }

# health checks
$bad = $lines | Where-Object { $_ -match "health=(Degraded|Failed)|FATAL|Unhandled" } | Select-Object -Last 10
if ($bad) { Write-Host "`n=== Health warnings ===" -ForegroundColor Yellow; $bad | ForEach-Object { Write-Host $_ } }

if ($PresentMon -and (Test-Path $pmCsv)) {
    Write-Host "`n=== PresentMon CSV ===" -ForegroundColor Cyan
    Write-Host $pmCsv
    $csv = Import-Csv $pmCsv -ErrorAction SilentlyContinue
    if ($csv) {
        $mp = $csv | Where-Object { $_.MsBetweenPresents } | Measure-Object -Property MsBetweenPresents -Average -Maximum
        $itp = $csv | Where-Object { $_.InputToPhotonLatency } | Measure-Object -Property InputToPhotonLatency -Average -Maximum
        if ($mp.Count -gt 0) { Write-Host ("MsBetweenPresents : avg={0:N2}ms max={1:N2}ms n={2}" -f $mp.Average, $mp.Maximum, $mp.Count) }
        if ($itp.Count -gt 0) { Write-Host ("InputToPhoton     : avg={0:N2}ms max={1:N2}ms n={2}" -f $itp.Average, $itp.Maximum, $itp.Count) }
        else { Write-Host "(no InputToPhotonLatency column - depends on PresentMon version/ETW)" }
    }
}

Write-Host "`n=== Gate A notes ===" -ForegroundColor Cyan
Write-Host "- latency=p50/p95 above = GPU pipeline only (submit->glFinish)."
Write-Host "- For scanout/tearing judgement: watch the TV/projector during scene switches (keys 1-9)."
Write-Host "- Hot-unplug test: pull the display cable ~5s, reconnect, confirm '[Output] Display settings changed' in log and no crash."

if ($KeepOpen) { Read-Host "Press Enter to close" }
