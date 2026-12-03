# Vj_S0le_0

**Plataforma audiovisual modular profissional para VJ, videoarte, videodanca, performance, instalacoes interativas, iluminacao cenica, Video Mapping e cinema ao vivo.**

**Status:** Fase 1 (Motor Basico) em desenvolvimento no branch local / workspace.  
**Stack:** C# / .NET 9.0 / WPF / SharpGL 3.1.1 / Windows 11.

## Build rapido

```powershell
dotnet restore Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj
dotnet build Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release
dotnet run --project Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release
```

## O que a Fase 1 entrega

- Janela WPF com viewport OpenGL (SharpGL.WPF)
- Loop de render via `OpenGLDraw` + `FrameTimer` (FPS/dt)
- `IModule` + `ModuleManager` com isolamento de falhas por modulo
- Logger em arquivo (`logs/session-*.log`) e overlay de FPS/GL/estado
- Botao para simular falha de modulo (core continua rodando)
- Encerramento limpo com shutdown de modulos e flush de log

Documentacao detalhada em `Vj_S0le_0/`.
