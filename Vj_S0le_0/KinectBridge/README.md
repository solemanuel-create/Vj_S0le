# KinectBridge

Processo nativo que traduz o esqueleto do Kinect v1 (modelo 1473) em linhas JSON.

## Por que existe

`Microsoft.Kinect.dll` (SDK v1.8) é compilado contra .NET Framework e lança
`TypeLoadException` (`System.Diagnostics.Eventing.EventDescriptor`) quando
dirigido do .NET 9. A `NuiApi` que ele embrulha é a mesma que o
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

O stream `pointcloud3d` combina depth, índice/player do esqueleto e RGB; os
joints rastreados são adicionados como marcadores XYZ ao mesmo point cloud.
`pointcloud3d-ir` mantém depth + esqueleto e colore pelo infravermelho. O SDK
v1 não captura RGB e IR ao mesmo tempo; escolha um dos modos de cor. O sufixo
`:mic` da URI pode ativar também o microfone Kinect para os sinais reativos.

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
