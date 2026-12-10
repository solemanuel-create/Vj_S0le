# package-portable.ps1 — build portable do Vj_S0le_0 para levar ao evento.
#
# Gera dist/VjS0le-portable/ autocontido (self-contained single-file, sem
# precisar de .NET instalado na máquina do show). Inclui shaders/, o
# KinectBridge e um projects/ vazio — o app cria logs/ sozinho.
#
# Uso:  powershell -File tools/package-portable.ps1 [-Configuration Release]
# Saída: dist/VjS0le-portable/Vj_S0le_0.exe  (zipar a pasta inteira)

param(
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$csproj = Join-Path $root "Vj_S0le_0\Vj_S0le_0.csproj"
$dist = Join-Path $root "dist\VjS0le-portable"

Write-Host "== publish self-contained win-x64 ==" -ForegroundColor Cyan
dotnet publish $csproj -c $Configuration -r win-x64 --self-contained `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -o "$dist\app"
if ($LASTEXITCODE -ne 0) { throw "dotnet publish falhou" }

# Assets de runtime que o publish não copia como "content" do projeto.
$pubDir = "$dist\app"
$binDir = Join-Path $root "Vj_S0le_0\bin\$Configuration\net9.0-windows10.0.22621"

Write-Host "== copiando assets ==" -ForegroundColor Cyan
foreach ($asset in @("shaders", "projects", "media")) {
    $src = Join-Path $binDir $asset
    if (Test-Path $src) {
        Copy-Item $src $pubDir -Recurse -Force
        Write-Host "  + $asset/"
    }
}
foreach ($bridge in @("KinectBridge.exe", "Microsoft.Kinect.dll")) {
    $src = Join-Path $binDir $bridge
    if (Test-Path $src) { Copy-Item $src $pubDir -Force; Write-Host "  + $bridge" }
}

# Notas de dependências externas (não vão no pacote).
@"
Vj_S0le_0 portable — $(Get-Date -Format 'yyyy-MM-dd')
====================================================

Dependências externas (instalar na máquina do show se ainda não tiver):
  - NDI Runtime/Tools 6+   → fontes ndi:// e saída NDI OUT
                             (C:\Program Files\NDI\NDI 6 Runtime)
  - Microsoft.Kinect SDK   → só se usar Kinect (KinectBridge.exe incluso)
  - Drivers de câmera      → EOS Utility, webcams USB
  - Interface de áudio ASIO/WDM → bandas/BPM/onsets

Atalhos úteis:
  Vj_S0le_0.exe --screen 1 --fullscreen --no-dialog   → direto na saída
  Vj_S0le_0.exe --smoke-latency --smoke-seconds 15    → sanity check
"@ | Set-Content (Join-Path $pubDir "LEIA-ME.txt") -Encoding UTF8

$size = (Get-ChildItem $pubDir -Recurse -File | Measure-Object Length -Sum).Sum / 1MB
Write-Host ""
Write-Host "Pronto: $pubDir  ($([math]::Round($size,1)) MB)" -ForegroundColor Green
Write-Host "Zipar a pasta 'app' inteira para distribuir."
