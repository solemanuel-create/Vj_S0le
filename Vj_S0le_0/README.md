# Vj_S0le_0

**Plataforma audiovisual modular profissional para VJ, videoarte, videodanca, performance, instalacoes interativas, iluminacao cenica, Video Mapping e cinema ao vivo.**

**Status atual:** Fase 1 (Motor Basico) implementada e validada por smoke tests locais.  
**Stack:** C# / .NET 9.0 / WPF / SharpGL 3.1.1 / OpenGL 4.5+ / Windows 11 / GPL-3.0.

## Estado por fase (roteiro)

| Fase | Nome | Status | Evidencia |
|---|---|---:|---|
| 0 | Fundacao | Concluida (base) | Build Release OK, docs base, `.gitignore`, `LICENSE`, SharpGL fixado em 3.1.1 |
| 1 | Motor Basico | Concluida (smoke local) | WPF+OpenGL, loop manual, IModule/ModuleManager, logs, falha simulada isolada, 10x open/close OK |
| 2-7 | MVP restante | Pendente | Projetos, midia, saidas, cenas/presets, mapping, MIDI |

## Fase 1 - o que foi entregue

- Janela WPF com viewport OpenGL via `SharpGL.WPF.OpenGLControl` (`RenderContextType=FBO`, `RenderTrigger=Manual`).
- Loop de render em `CompositionTarget.Rendering` chamando `GlControl.DoRender()` (corrige gargalo do `DispatcherTimer` interno do SharpGL).
- `IModule`, `ModuleManager`, `FileLogger`, `FrameTimer`.
- Overlay de FPS/dt/OpenGL/status e botao de simulacao de falha de modulo.
- Smoke args: `--smoke-seconds`, `--simulate-failure-at`, `--smoke-exit`, `--no-dialog`.
- Logs em `bin/.../logs/session-*.log` com `[SMOKE-SUMMARY]`.

## Build e execucao

```powershell
dotnet restore Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj
dotnet build Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release
dotnet run --project Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release
```

## Testes periodicos (smoke)

```powershell
# 10 ciclos open/close, 5s cada, valida shutdown clean
powershell -ExecutionPolicy Bypass -File tools/smoke-phase1.ps1 -Iterations 10 -SmokeSeconds 5 -Configuration Release

# Smoke longo com falha simulada
dotnet run --project Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release -- --smoke-seconds 70 --simulate-failure-at 10 --smoke-exit --no-dialog
```

Ultima verificacao local (2026-12-03, Intel UHD, OpenGL 4.6.0): smoke 70s `fps_avg=98,85`, falha simulada isolada, shutdown limpo; 10x open/close ALL OK.

## Documentacao

- [ROADMAP.md](./ROADMAP.md) - fases e gates
- [PHASE1_PLAN.md](./PHASE1_PLAN.md) - plano detalhado da Fase 1
- [ARCHITECTURE.md](./ARCHITECTURE.md) - arquitetura/modulos
- [DECISIONS.md](./DECISIONS.md) - ADRs
- [AI_HANDOFF.md](./AI_HANDOFF.md) - continuidade entre sessoes
- [CHANGELOG.md](./CHANGELOG.md) - historico
