param(
  [int]$Iterations = 10,
  [int]$SmokeSeconds = 5,
  [string]$Configuration = "Release",
  # Limite de crescimento de handles dentro de cada ciclo. Acima disso o smoke acusa vazamento.
  [int]$HandleGrowthLimit = 120,
  # Pasta de dados isolada por ciclo (evita herdar projeto/wall salvos da sessao anterior).
  [switch]$IsolateData
)
$ErrorActionPreference = "Stop"
$proj = "Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj"
$root = (Get-Location).Path
$tmp = Join-Path $env:TEMP "vj_smoke_phase1"
New-Item -ItemType Directory -Force -Path $tmp | Out-Null
$results = @()
for ($i = 1; $i -le $Iterations; $i++) {
  # stdout/stderr vao para ARQUIVO (nunca para pipe sem leitura): com pipe cheio o app
  # bloqueia no Write e o smoke "trava" sem log. Este era o bug do harness antigo.
  $stdout = Join-Path $tmp "iter$i.out.txt"
  $stderr = Join-Path $tmp "iter$i.err.txt"
  $arguments = "run --project $proj -c $Configuration --no-build -- --smoke-seconds $SmokeSeconds --smoke-exit --no-dialog"
  if ($IsolateData) {
    $dataDir = Join-Path $tmp "data$i"
    New-Item -ItemType Directory -Force -Path $dataDir | Out-Null
    $arguments += " --data-dir `"$dataDir`""
  }
  $psi = New-Object System.Diagnostics.ProcessStartInfo
  $psi.FileName = "dotnet"
  $psi.Arguments = $arguments
  $psi.UseShellExecute = $false
  $psi.CreateNoWindow = $true
  $psi.RedirectStandardOutput = $true
  $psi.RedirectStandardError = $true
  $p = [System.Diagnostics.Process]::Start($psi)
  # Drena os pipes em paralelo (segunda camada de protecao) e grava em arquivo.
  $outTask = $p.StandardOutput.ReadToEndAsync()
  $errTask = $p.StandardError.ReadToEndAsync()
  $p.WaitForExit()
  $stdoutText = $outTask.Result
  $stderrText = $errTask.Result
  Set-Content -Path $stdout -Value $stdoutText -Encoding utf8
  if ($stderrText) { Set-Content -Path $stderr -Value $stderrText -Encoding utf8 }
  $exit = $p.ExitCode
  $log = Get-ChildItem "Vj_S0le_0/Vj_S0le_0/bin/$Configuration/net10.0-windows10.0.22621/logs/session-*.log" -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 1
  $summary = if ($stdoutText -match "(?m)^.*\[SMOKE-SUMMARY\].*$") { $Matches[0] } elseif ($log) { Select-String -Path $log.FullName -Pattern "\[SMOKE-SUMMARY\]" | Select-Object -Last 1 | ForEach-Object { $_.Line } } else { "" }
  $clean = ($stdoutText -match "shutdown clean") -or ($log -and (Select-String -Path $log.FullName -Pattern "shutdown clean" -Quiet))
  $gl = if ($summary -match "gl=([^\r\n]+)") { $Matches[1] } else { "" }
  $fps = if ($summary -match "fps_avg=([0-9.,]+)") { $Matches[1] } else { "" }
  # handles=last:first:delta e threads=last:first (amostrados durante o ciclo)
  $handleDelta = if ($summary -match "handles=[0-9]+:[0-9]+:(-?[0-9]+)") {
    [int]([regex]::Match($summary, "handles=[0-9]+:[0-9]+:(-?[0-9]+)").Groups[1].Value)
  } elseif ($summary -match "delta=(-?[0-9]+)") { [int]$Matches[1] } else { $null }
  $threads = if ($summary -match "threads=([0-9]+):([0-9]+)") {
    "{0}->{1}" -f $Matches[2], $Matches[1]
  } else { "" }
  $leak = ($null -ne $handleDelta -and $handleDelta -gt $HandleGrowthLimit)
  $results += [pscustomobject]@{ Iter=$i; Exit=$exit; Clean=[bool]$clean; FpsAvg=$fps; HandleDelta=$handleDelta; Threads=$threads; Leak=$leak; GL=$gl; Log=($log.Name) }
  [Console]::WriteLine(("[{0}/{1}] exit={2} clean={3} fps_avg={4} handles_delta={5} threads={6} gl={7}" -f $i,$Iterations,$exit,$clean,$fps,$handleDelta,$threads,$gl))
}
$results | Format-Table -AutoSize | Out-String | ForEach-Object { [Console]::WriteLine($_) }
$bad = $results | Where-Object { -not $_.Clean -or $_.Leak }
$avgDelta = ($results | Where-Object { $null -ne $_.HandleDelta } | Measure-Object -Property HandleDelta -Average).Average
if ($null -ne $avgDelta) { [Console]::WriteLine(("handles delta medio por ciclo: {0:N1} (limite {1})" -f $avgDelta, $HandleGrowthLimit)) }
if ($bad) { [Console]::WriteLine("FAILURES:"); $bad | Format-Table -AutoSize | Out-String | ForEach-Object { [Console]::WriteLine($_) }; exit 1 } else { [Console]::WriteLine("ALL OK"); exit 0 }

