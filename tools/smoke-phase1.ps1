param(
  [int]$Iterations = 10,
  [int]$SmokeSeconds = 5,
  [string]$Configuration = "Release"
)
$ErrorActionPreference = "Stop"
$proj = "Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj"
$results = @()
for ($i = 1; $i -le $Iterations; $i++) {
  $psi = New-Object System.Diagnostics.ProcessStartInfo
  $psi.FileName = "dotnet"
  $psi.Arguments = "run --project $proj -c $Configuration --no-build -- --smoke-seconds $SmokeSeconds --smoke-exit --no-dialog"
  $psi.RedirectStandardOutput = $true
  $psi.RedirectStandardError = $true
  $psi.UseShellExecute = $false
  $psi.CreateNoWindow = $true
  $p = [System.Diagnostics.Process]::Start($psi)
  $p.WaitForExit()
  $exit = $p.ExitCode
  $log = Get-ChildItem "Vj_S0le_0/Vj_S0le_0/bin/$Configuration/net9.0-windows10.0.22621/logs/session-*.log" -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 1
  $summary = if ($log) { Select-String -Path $log.FullName -Pattern "\[SMOKE-SUMMARY\]" | Select-Object -Last 1 | ForEach-Object { $_.Line } } else { "" }
  $clean = if ($log) { Select-String -Path $log.FullName -Pattern "shutdown clean" -Quiet } else { $false }
  $gl = if ($summary -match "gl=([^\r\n]+)$") { $Matches[1] } else { "" }
  $fps = if ($summary -match "fps_avg=([0-9.,]+)") { $Matches[1] } else { "" }
  $results += [pscustomobject]@{ Iter=$i; Exit=$exit; Clean=$clean; FpsAvg=$fps; GL=$gl; Log=($log.Name) }
  [Console]::WriteLine(("[{0}/{1}] exit={2} clean={3} fps_avg={4} gl={5}" -f $i,$Iterations,$exit,$clean,$fps,$gl))
}
$results | Format-Table -AutoSize | Out-String | ForEach-Object { [Console]::WriteLine($_) }
$bad = $results | Where-Object { -not $_.Clean }
if ($bad) { [Console]::WriteLine("FAILURES:"); $bad | Format-Table -AutoSize | Out-String | ForEach-Object { [Console]::WriteLine($_) }; exit 1 } else { [Console]::WriteLine("ALL OK"); exit 0 }
