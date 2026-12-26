# package-portable.ps1 — build portable do Vj_S0le_0 para levar ao evento.
#
# Gera um ZIP autocontido para Windows. Inclui o runtime .NET, conteúdo
# rastreado do projeto e um instalador por utilizador, sem privilégios admin.
#
# Uso:  powershell -ExecutionPolicy Bypass -File tools/package-portable.ps1
# Saída: dist/VjS0le-win-x64.zip

param(
    [string]$Configuration = "Release",
    [string]$RuntimeIdentifier = "win-x64"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$csproj = Join-Path $root "Vj_S0le_0\Vj_S0le_0.csproj"
$dist = Join-Path $root "dist\VjS0le-portable"
$pubDir = Join-Path $dist "app"
if (Test-Path -LiteralPath $pubDir) {
    Remove-Item -LiteralPath $pubDir -Recurse -Force
}
New-Item -ItemType Directory -Path $pubDir -Force | Out-Null

Write-Host "== publish self-contained $RuntimeIdentifier ==" -ForegroundColor Cyan
dotnet publish $csproj -c $Configuration -r $RuntimeIdentifier --self-contained `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -o "$dist\app"
if ($LASTEXITCODE -ne 0) { throw "dotnet publish falhou" }

# Conteúdo de dados: copiar apenas ficheiros rastreados, nunca resíduos de
# smoke, projetos locais ou media que existam apenas no bin/ do desenvolvedor.
$trackedProjects = git -C $root ls-files -- "Vj_S0le_0/projects/*.vjs0le.json"
if ($LASTEXITCODE -ne 0) { throw "git ls-files falhou ao listar projetos de exemplo" }
if ($trackedProjects.Count -gt 0) {
    $projectDir = Join-Path $pubDir "projects"
    New-Item -ItemType Directory -Path $projectDir -Force | Out-Null
    foreach ($relativePath in $trackedProjects) {
        $sourcePath = Join-Path $root ($relativePath -replace '/', '\')
        Copy-Item -LiteralPath $sourcePath -Destination $projectDir -Force
    }
}
if (-not (Test-Path (Join-Path $pubDir "shaders") -PathType Container)) {
    throw "Publish output is missing the shaders directory."
}
$binDir = Join-Path $root "Vj_S0le_0\bin\$Configuration\net10.0-windows10.0.22621"
$bridgePath = Join-Path $binDir "KinectBridge.exe"
if (Test-Path -LiteralPath $bridgePath -PathType Leaf) {
    Copy-Item -LiteralPath $bridgePath -Destination $pubDir -Force
}

# O pacote pode ser executado diretamente (portable) ou instalado no perfil
# do utilizador. --data-dir mantém projetos e logs graváveis sem privilégios.
Copy-Item (Join-Path $PSScriptRoot "install-portable.ps1") $pubDir -Force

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

Instalação por utilizador (sem administrador):
  powershell -ExecutionPolicy Bypass -File .\install-portable.ps1
  Instala em %LOCALAPPDATA%\Programs\Vj_S0le_0 e cria atalho no Desktop.
"@ | Set-Content (Join-Path $pubDir "LEIA-ME.txt") -Encoding UTF8

$archive = Join-Path $root "dist\VjS0le-$RuntimeIdentifier.zip"
if (Test-Path $archive) { Remove-Item $archive -Force }
Compress-Archive -Path (Join-Path $pubDir "*") -DestinationPath $archive -CompressionLevel Optimal

$size = (Get-ChildItem $pubDir -Recurse -File | Measure-Object Length -Sum).Sum / 1MB
Write-Host ""
Write-Host "Pronto: $pubDir  ($([math]::Round($size,1)) MB)" -ForegroundColor Green
Write-Host "Pacote instalável: $archive"
