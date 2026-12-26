param(
  [string]$Configuration = "Release",
  [string]$ProjectPath
)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$proj = Join-Path $root "Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj"
if (-not $ProjectPath) {
  $ProjectPath = Join-Path $root "Vj_S0le_0/Vj_S0le_0/bin/$Configuration/net10.0-windows10.0.22621/projects/default.vjs0le.json"
}
if (-not (Test-Path $ProjectPath)) { throw "Project file not found: $ProjectPath" }
$backupDir = Join-Path (Split-Path $ProjectPath -Parent) "backups"

dotnet build $proj -c $Configuration -nologo | Out-Null

# 1) Save/Load roundtrip
$doc = Get-Content $ProjectPath -Raw | ConvertFrom-Json
$doc.name = "Phase2Test_" + [DateTimeOffset]::UtcNow.ToString("yyyyMMddHHmmss")
if (-not $doc.metadata) { $doc | Add-Member -NotePropertyName metadata -NotePropertyValue (@{}) }
$doc.metadata | Add-Member -NotePropertyName last_test -NotePropertyValue ([DateTimeOffset]::UtcNow.ToString("o")) -Force
$json = $doc | ConvertTo-Json -Depth 20
$tmp = "$ProjectPath.tmp"
$utf8 = New-Object System.Text.UTF8Encoding($false)
[System.IO.File]::WriteAllText($tmp, $json, $utf8)
Move-Item -Force $tmp $ProjectPath
$re = Get-Content $ProjectPath -Raw | ConvertFrom-Json
if ($re.name -ne $doc.name) { throw "Roundtrip mismatch" }

# 2) Corruption recovery
$before = @(Get-ChildItem $backupDir -Filter "*.bak" -ErrorAction SilentlyContinue).Count
"{ not valid json" | Set-Content -Path $ProjectPath -Encoding utf8
$psi = New-Object System.Diagnostics.ProcessStartInfo
$psi.FileName = "dotnet"
$psi.Arguments = "run --project `"$proj`" -c $Configuration --no-build -- --smoke-seconds 6 --smoke-exit --no-dialog"
$psi.WorkingDirectory = $root
$psi.RedirectStandardOutput = $true
$psi.RedirectStandardError = $true
$psi.UseShellExecute = $false
$psi.CreateNoWindow = $true
$p = [System.Diagnostics.Process]::Start($psi); $p.WaitForExit()
$log = Get-ChildItem (Join-Path $root "Vj_S0le_0/Vj_S0le_0/bin/$Configuration/net10.0-windows10.0.22621/logs/session-*.log") | Sort-Object LastWriteTime -Desc | Select-Object -First 1
$recovered = Select-String -Path $log.FullName -Pattern "Recovered project from backup|Backup recovered" -Quiet
$valid = $false
try { Get-Content $ProjectPath -Raw | ConvertFrom-Json | Out-Null; $valid = $true } catch {}
$after = @(Get-ChildItem $backupDir -Filter "*.bak" -ErrorAction SilentlyContinue).Count

[pscustomobject]@{
  Roundtrip = "OK"
  CorruptionRecoveryLog = $recovered
  ProjectValidAfterRecovery = $valid
  BackupCountBefore = $before
  BackupCountAfter = $after
  Log = $log.Name
} | Format-List
if (-not $recovered -or -not $valid) { exit 1 }
