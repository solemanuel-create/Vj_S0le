param(
    [string]$ExecutablePath,
    [switch]$Reset
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($ExecutablePath)) {
    $ExecutablePath = Join-Path $repoRoot 'Vj_S0le_0\bin\Release\net10.0-windows10.0.22621\Vj_S0le_0.exe'
}
if (-not (Test-Path -LiteralPath $ExecutablePath -PathType Leaf)) {
    throw "Executavel nao encontrado: $ExecutablePath. Passe -ExecutablePath para a build publicada."
}
$exe = (Resolve-Path -LiteralPath $ExecutablePath).Path
$key = 'HKCU:\Software\Microsoft\DirectX\UserGpuPreferences'

if ($Reset) {
    if (Test-Path -LiteralPath $key) {
        Remove-ItemProperty -LiteralPath $key -Name $exe -ErrorAction SilentlyContinue
    }
    Write-Host "Preferencia removida para $exe; o Windows volta a decidir."
    exit 0
}

$nvidiaSmi = Get-Command 'nvidia-smi.exe' -ErrorAction SilentlyContinue
$hasNvidia = $false
if ($null -ne $nvidiaSmi) {
    try {
        $gpuNames = @(& $nvidiaSmi.Source --query-gpu=name --format=csv,noheader 2>$null)
        $hasNvidia = ($LASTEXITCODE -eq 0) -and (($gpuNames -join "`n") -match '(?i)NVIDIA')
    }
    catch {
        $hasNvidia = $false
    }
}

if (-not $hasNvidia) {
    if (Test-Path -LiteralPath $key) {
        Remove-ItemProperty -LiteralPath $key -Name $exe -ErrorAction SilentlyContinue
    }
    Write-Host 'GPU NVIDIA nao detectada; preferencia removida e Windows decide automaticamente.'
    exit 0
}

New-Item -Path $key -Force | Out-Null
Set-ItemProperty -LiteralPath $key -Name $exe -Value 'GpuPreference=2;' -Type String
Write-Host "GPU NVIDIA detectada; Alto desempenho configurado para $exe."
Write-Host 'Feche e reabra o app para aplicar. A preferencia nao muda outros programas.'
