# CHANGELOG.md

Historico de mudancas no formato Keep a Changelog.

## [0.1.0-phase1] - 2026-12-03

### Added
- Bootstrap da Fase 1 (Motor Basico): `App.xaml/.cs`, `MainWindow.xaml/.cs` com SharpGL.WPF OpenGLControl (FBO).
- `Core/`: `IModule`, `ModuleManager`, `FileLogger`, `FrameTimer`.
- `Render/RenderModule.cs` com inicializacao GL, clear, viewport, log de versao/renderer e falha simulada recuperavel.
- Smoke test harness por args: `--smoke-seconds`, `--simulate-failure-at`, `--smoke-exit`, `--no-dialog`.
- Script de teste periodico: `tools/smoke-phase1.ps1`.
- `.gitignore` e `LICENSE` (GPL-3.0).

### Changed
- Loop de render migrado para `CompositionTarget.Rendering + OpenGLControl.DoRender()` com `RenderTrigger=Manual` (remove gargalo do DispatcherTimer interno do SharpGL).
- `.csproj`: `Microsoft.NET.Sdk` + `UseWPF`; SharpGL/SharpGL.WPF fixados em `3.1.1`.
- READMEs, ROADMAP e AI_HANDOFF atualizados para refletir estado real da Fase 0/1.

### Removed
- `bin/`, `obj/`, `Dockerfile` e `.csproj.user` removidos do controle de versao.

### Verification (executado localmente)
- `dotnet build -c Release`: 0 erros, 0 avisos.
- Smoke 70s com falha simulada: `fps_avg=98,85`, `render_health=Healthy`, `shutdown clean`.
- 10 ciclos open/close (5s): ALL OK.

## [0.0.1] - 2026-12-03

### Added (Fase 0 - Fundacao)
- Estrutura inicial de repositorio e documentacao base.
- Stack tecnico definida: C#/.NET 9.0, WPF, SharpGL, Windows 11, GPL v3.
- Documentos: README, ARCHITECTURE, DECISIONS, DEPENDENCIES, ROADMAP, KNOWN_ISSUES, COMPATIBILITY_MATRIX, AI_HANDOFF.
