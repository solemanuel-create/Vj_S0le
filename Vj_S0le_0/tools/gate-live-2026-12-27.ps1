# gate-live-2026-12-27.ps1 - Harness unico para os gates fisicos pendentes
#
# Roda somente o executavel Release ja compilado e le os logs gerados.
# Nao altera drivers, HVCI, projeto do artista nem configuracoes do Windows.
#
# Uso (a partir da raiz do repo Vj_S0le_0\):
#   powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools\gate-live-2026-12-27.ps1
#   ... -Mode PointCloud -KinectMode pointcloud3d -Seconds 20
#   ... -Mode PointCloud -KinectMode pointcloud-color -Seconds 20
#   ... -Mode Audio -Backend MME -Seconds 20
#   ... -Mode Audio -Backend WASAPI -Seconds 20
#   ... -Mode All -Seconds 20
#
# Antes de -Mode PointCloud/-Audio/-All:
#   - Conectar Kinect 1473 e Studio 24c (verificar com -Mode Preflight).
#   - Fechar qualquer instancia aberta de Vj_S0le_0.exe (este script nao mata
#     processos do usuario).
#   - Para PointCloud: posicionar pessoa a 1,5-2 m e mover durante os ~20 s.
#   - Para Audio: injetar sinal controlado em Input 1, depois Input 2, a ~48 kHz.

[CmdletBinding()]
param(
    [ValidateSet('Preflight','PointCloud','Audio','All')]
    [string]$Mode = 'Preflight',
    [ValidateSet('pointcloud3d','pointcloud3d-depth','pointcloud-color')]
    [string]$KinectMode = 'pointcloud3d',
    [ValidateSet('MME','WASAPI')]
    [string]$Backend = 'MME',
    [string]$AudioIn = '',
    [int]$Seconds = 20,
    [string]$ExePath = ''
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$releaseDir = Join-Path $repoRoot 'Vj_S0le_0\bin\Release\net10.0-windows10.0.22621'
if ([string]::IsNullOrWhiteSpace($ExePath)) { $ExePath = Join-Path $releaseDir 'Vj_S0le_0.exe' }
$logDir = Join-Path (Split-Path -Parent $ExePath) 'logs'

function Write-Head($t) { Write-Host "`n=== $t ===" -ForegroundColor Cyan }
function Get-Present($pattern) {
    @(Get-PnpDevice -PresentOnly -ErrorAction SilentlyContinue |
        Where-Object { $_.FriendlyName -match $pattern })
}

Write-Head 'Preflight (somente leitura)'
$runtime = dotnet --list-runtimes | Select-String 'Microsoft.WindowsDesktop.App 10\.' | Select-Object -First 1
Write-Host "Runtime .NET 10 : $($runtime.Line.Trim())"
$kinect = Get-Present 'Kinect for Windows Camera|Kinect USB Audio'
$studio = Get-Present 'Studio 24c'
$realtek = Get-Present 'Realtek\(R\) Audio|Alto-falantes \(Realtek'
Write-Host "Kinect 1473     : $($kinect.Count) device(s) presentes"
Write-Host "Studio 24c      : $($studio.Count) device(s) presentes"
Write-Host "Realtek speakers: $($realtek.Count) device(s) presentes"
$dg = Get-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity' -ErrorAction SilentlyContinue
Write-Host "HVCI Enabled    : $($dg.Enabled) (decisao do usuario; nao alterado)"
if (Test-Path $logDir) {
    $lastLog = Get-ChildItem $logDir -Filter 'session-*.log' | Sort-Object LastWriteTime | Select-Object -Last 1
    if ($lastLog) {
        $gl = (Select-String -Path $lastLog.FullName -Pattern 'gl=\d+\.\d' | Select-Object -Last 1).Line
        Write-Host "Ultimo OpenGL   : $(if ($gl) { ($gl -split 'gl=')[-1].Trim() } else { '(sem amostra)' })"
    }
}
$running = @(Get-Process -Name Vj_S0le_0 -ErrorAction SilentlyContinue)
if ($running.Count -gt 0) {
    Write-Host "ATENCAO: Vj_S0le_0.exe ja esta em execucao (PID $($running.Id -join ',')). Feche antes de medir." -ForegroundColor Yellow
}

if ($Mode -eq 'Preflight') {
    Write-Host "`nComandos para fechar os gates quando o hardware estiver conectado:"
    Write-Host "  PointCloud 3D  : -Mode PointCloud -KinectMode pointcloud3d -Seconds 20   (pessoa em movimento, ~20 s)"
    Write-Host "  A/B color      : -Mode PointCloud -KinectMode pointcloud-color -Seconds 20"
    Write-Host "  Audio MME      : -Mode Audio -Backend MME -Seconds 20                    (sinal em Input 1, depois Input 2)"
    Write-Host "  Audio WASAPI   : -Mode Audio -Backend WASAPI -Seconds 20"
    Write-Host "  Tudo           : -Mode All -Seconds 20"
    Write-Host "`nGates visuais/manuais (nao automatizaveis):"
    Write-Host "  - Parallax/auto-orbita e cor RGB real no point cloud 3D com pessoa em movimento"
    Write-Host "  - Legibilidade DPI/distancia no monitor de palco"
    Write-Host "  - Confirmacao auditiva dos alto-falantes Realtek"
    Write-Host "  - Instalacao limpa .NET 10 no computador de palco"
    return
}

if (-not (Test-Path $ExePath)) { Write-Error "Exe nao encontrado: $ExePath (rode dotnet build -c Release)"; exit 1 }
if ($running.Count -gt 0) { Write-Error "Feche a instancia aberta de Vj_S0le_0.exe antes de rodar o gate."; exit 1 }

function Invoke-GateRun($label, $appArgs) {
    $before = @()
    if (Test-Path $logDir) { $before = @(Get-ChildItem $logDir -Filter 'session-*.log' | Select-Object -ExpandProperty FullName) }
    Write-Head "$label"
    Write-Host "Args: $($appArgs -join ' ')"
    $samples = @()
    $p = Start-Process -FilePath $ExePath -ArgumentList $appArgs -PassThru
    while (-not $p.HasExited) {
        try {
            $q = Get-Process -Id $p.Id -ErrorAction Stop
            $samples += [pscustomobject]@{ CPU_ms = $q.TotalProcessorTime.TotalMilliseconds; WS_MB = $q.WorkingSet64 / 1MB }
        } catch { break }
        Start-Sleep -Milliseconds 500
    }
    $p.WaitForExit()
    $cpu = if ($samples.Count -ge 2) { ($samples[-1].CPU_ms - $samples[0].CPU_ms) / (($samples.Count - 1) * 500.0) } else { 0 }
    $ws = if ($samples.Count -gt 0) { ($samples | Measure-Object WS_MB -Maximum).Maximum } else { 0 }
    $after = @(Get-ChildItem $logDir -Filter 'session-*.log' | Select-Object -ExpandProperty FullName)
    $newLog = $after | Where-Object { $before -notcontains $_ } | Sort-Object | Select-Object -Last 1
    Write-Host "Exit=$($p.ExitCode)  CPU=$([math]::Round($cpu,2)) nucleos  WS_max=$([math]::Round($ws,1)) MB"
    if (-not $newLog) { Write-Warning "Sem log novo em $logDir"; return }
    Write-Host "Log: $(Split-Path $newLog -Leaf)"
    $lines = Get-Content $newLog
    foreach ($pat in @('\[SMOKE-SUMMARY\]','\[PERF\]','\[Audio\] Input open','\[Audio\] no input','\[Kinect\]','\[Render\] monitor capture')) {
        $hits = $lines | Where-Object { $_ -match $pat } | Select-Object -Last 3
        foreach ($h in $hits) { Write-Host "  $($h.Substring(0, [Math]::Min(340, $h.Length)))" }
    }
    $bad = $lines | Where-Object { $_ -match 'FATAL|Unhandled|health=(Degraded|Failed)' } | Select-Object -Last 5
    if ($bad) { Write-Host 'SAUDE:' -ForegroundColor Yellow; $bad | ForEach-Object { Write-Host "  $_" } }
}

$baseArgs = @('--smoke-latency', '--smoke-seconds', "$Seconds", '--smoke-exit', '--no-dialog')
$runPointCloud = {
    param($m)
    Invoke-GateRun "PointCloud $m (~$Seconds s)" (@('--kinect', $m) + $baseArgs)
    Write-Host 'CHECK MANUAL: pessoa em movimento, parallax/auto-orbita, cor RGB real, sem queda de FPS/latencia.' -ForegroundColor Green
}
$runAudio = {
    param($b)
    $spec = if ([string]::IsNullOrWhiteSpace($AudioIn)) {
        if ($b -eq 'WASAPI') { 'Mic/Inst/Line In 1/2' } else { 'Mic/Inst/Line In 1/2 (3- Studio' }
    } else { $AudioIn }
    Invoke-GateRun "Audio $b / '$spec' (~$Seconds s)" (@('--audio', '--audio-driver', $b.ToLowerInvariant(), '--audio-in', $spec) + $baseArgs)
    Write-Host 'CHECK MANUAL: sinal controlado em Input 1 e depois Input 2; conferir rms/low/mid/high e ausencia de clipping.' -ForegroundColor Green
}

if ($Mode -eq 'PointCloud' -or $Mode -eq 'All') {
    & $runPointCloud $KinectMode
    if ($Mode -eq 'All') { & $runPointCloud 'pointcloud-color' }
}
if ($Mode -eq 'Audio' -or $Mode -eq 'All') {
    & $runAudio $Backend
    if ($Mode -eq 'All') {
        $saved = $Backend
        $Backend = if ($saved -eq 'MME') { 'WASAPI' } else { 'MME' }
        & $runAudio $Backend
        $Backend = $saved
    }
}
