# KinectBridge

Processo nativo que traduz o esqueleto do Kinect v1 (modelo 1473) em linhas JSON.

## Por que existe

`Microsoft.Kinect.dll` (SDK v1.8) é compilado contra .NET Framework e lança
`TypeLoadException` (`System.Diagnostics.Eventing.EventDescriptor`) quando
dirigido do .NET 10 LTS. A `NuiApi` que ele embrulha é a mesma que o
`solemanuel-create/Circle-000` usa — em processo nativo.

## Build

```
build.bat
```

Requer SRD v1.8 (`C:\Program Files\Microsoft SDKs\Kinect\v1.8`) e MSVC.

## Saída (stdout, uma linha por frame)

```json
{"ready":true,"sensors":1}
{"tracked":1,"frame":4412,"joints":[[0,1.234,-0.512,2.004], ...]}
```

`joints` = `[indice NuiSkeletonPosition, x, y, z]` em metros, no espaço da câmera.

Os modos GPU `pointcloud3d` (KFB1 `mid=9`, RGB real), `pointcloud3d-depth` (`mid=10`, heat por distância) e `pointcloud3d-ir` (`mid=11`) emitem grade fixa 320×240 (`step=2` sobre depth 640×480): `u32 count` + registros de 16 B (`f32 x,y,z` em metros + `u8 r,g,b,a`; `a=255` válido, `a=0` slot inválido), reutilizando `pointBuf` entre frames. A máscara usa player-index do esqueleto quando disponível, com fallback por camada de profundidade mais próxima (~20 s de aquecimento); joints suavizados são acrescentados ao fim do buffer como marcadores 3D. O renderer liga vizinhos da grade em `GL_LINES` com corte em salto de profundidade e desenha sprites `GL_POINTS` por cima com auto-órbita suave.
`pointcloud3d-ir` captura o frame IR e usa sua luminância real com a rampa iron-bow `#0d1b3e→#1f9e8f→#f2d8a0` (corrigido em `1819512` — antes o frame IR era descartado). O SDK v1 não captura RGB e IR ao mesmo tempo; escolha um dos modos de cor. O sufixo `:mic` da URI pode ativar também o microfone Kinect para os sinais reativos.

## Sonda física (2026-12-22)

No Kinect 1473 deste projeto, `color`, `depth`, `rawdepth`, `infrared`,
`pointcloud3d-depth`, `pointcloud3d` e `pointcloud3d-ir` abriram e emitiram
pacotes KFB1 em sondas separadas. A pessoa sentada em frente apareceu no RGB
e no depth. O tracking teve aquecimento: 0 corpos em ~6 s, depois 143 frames
rastreados em 20 s. PointCloud RGB em 25 s entregou 614 pacotes; a contagem
caiu de 19.111 pontos (fallback inicial) para 9.680 no último pacote (máscara
ativa). A projeção XYZ do pacote final mostrou a pessoa isolada. Mantenha a
camada ativa cerca de 20 s antes de avaliar skeleton/player-index; use a
contagem de pontos para observar a transição do fallback para a máscara.

**Revalidação 2026-12-22/25 (Kinect Remold, HVCI ligado):** `pointcloud3d` e
`pointcloud3d-depth` streamaram dados reais no app (~20,6 MB e ~8,1 MB em 6 s),
com capturas em `D:\Kinect\capturas\pointcloud3d_0*.png`. A grade fixa, o
wire/mesh e a auto-órbita foram consolidados no commit `1498374`; medição de
FPS/latência e parallax ao vivo segue pendente.
