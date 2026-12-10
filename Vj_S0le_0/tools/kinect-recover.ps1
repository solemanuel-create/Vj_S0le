#Requires -Version 5.1
<#
.SYNOPSIS
    Recupera o Kinect 1473 e os drivers locais de video/audio apos conflito USB.

.DESCRIPTION
    Sintoma tipico: Kinect plugado (LED apagado ou aceso) mas o app nao
    reconhece — dispositivos VID_045E ficam com codigo de erro no PnP ou
    somem do barramento. Este script:

      1. Reinicia todos os dispositivos VID_045E (Kinect camera/audio/security)
         via pnputil /restart-device (disable+enable controlado).
      2. Re-enumerar o barramento (pnputil /scan-devices) para que o Windows
         re-detecte o sensor e os drivers locais (HD UserFacing etc.).
      3. Opcional (-NoSelectiveSuspend): desativa USB selective suspend no
         plano de energia ativo — causa documentada de queda do Kinect.

    Precisa de administrador. Se rodar sem elevacao, o script se relanca
    com UAC uma unica vez.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File tools\kinect-recover.ps1
    powershell -ExecutionPolicy Bypass -File tools\kinect-recover.ps1 -NoSelectiveSuspend
#>
[CmdletBinding()]
param(
    [switch]$NoSelectiveSuspend
)

$ErrorActionPreference = 'Continue'

# --- auto-elevacao (UAC) -----------------------------------------------------
$principal = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Write-Host "Elevando para administrador (UAC)..."
    $argList = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$PSCommandPath`"")
    if ($NoSelectiveSuspend) { $argList += '-NoSelectiveSuspend' }
    Start-Process -FilePath 'powershell.exe' -ArgumentList $argList -Verb RunAs
    exit 0
}

Write-Host "=== Kinect USB recovery ===" -ForegroundColor Cyan

# --- 1. dispositivos VID_045E ------------------------------------------------
$kinect = @(Get-PnpDevice -ErrorAction SilentlyContinue |
    Where-Object { $_.InstanceId -like '*VID_045E*' })

if ($kinect.Count -eq 0) {
    Write-Host "Nenhum dispositivo VID_045E encontrado (Kinect desligado ou nao enumerado)."
    Write-Host "Dica: mantenha o Kinect plugado e na fonte AC, depois rode 'pnputil /scan-devices'."
} else {
    Write-Host "Dispositivos Kinect encontrados: $($kinect.Count)"
    foreach ($d in $kinect) {
        Write-Host ("  [{0}] {1}  ({2})" -f $d.Status, $d.FriendlyName, $d.InstanceId)
    }

    foreach ($d in $kinect) {
        Write-Host "Reiniciando $($d.FriendlyName)..." -NoNewline
        $out = & pnputil.exe /restart-device "$($d.InstanceId)" 2>&1 | Out-String
        if ($LASTEXITCODE -eq 0) {
            Write-Host " OK" -ForegroundColor Green
        } else {
            Write-Host " FALHOU" -ForegroundColor Red
            Write-Host ($out.Trim())
        }
    }
}

# --- 2. re-enumerar barramento ------------------------------------------------
Write-Host "`nRe-enumerando dispositivos USB (scan-devices)..."
& pnputil.exe /scan-devices | Out-Null
Write-Host "Scan concluido. Aguarde ~5s e confira o LED do Kinect."

# --- 3. USB selective suspend (opcional) --------------------------------------
if ($NoSelectiveSuspend) {
    Write-Host "`nDesativando USB selective suspend no plano ativo..."
    & powercfg.exe /setacvalueindex SCHEME_CURRENT 2a737441-1930-4402-8d77-b2bebba308a3 48e6b7a6-50f5-4782-a5d4-53bb8f07e226 0 | Out-Null
    & powercfg.exe /setdcvalueindex SCHEME_CURRENT 2a737441-1930-4402-8d77-b2bebba308a3 48e6b7a6-50f5-4782-a5d4-53bb8f07e226 0 | Out-Null
    & powercfg.exe /setactive SCHEME_CURRENT | Out-Null
    Write-Host "USB selective suspend = Disabled (AC e bateria)."
}

Write-Host "`n=== Fim. Se o LED verde nao acender: troque de porta USB 2.0" -ForegroundColor Cyan
Write-Host "(preta, traseira da placa-mae), confira a fonte AC do Kinect e o clipe do cabo."
