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