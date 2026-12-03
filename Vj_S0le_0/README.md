# Vj_S0le_0

**Plataforma audiovisual modular profissional para VJ, videoarte, videodanca, performance, instalacoes interativas, iluminacao cenica, Video Mapping e cinema ao vivo.**

**Status atual:** Fase 3 (Midia/Codecs) em andamento; 60 FPS passou em 1280×720. Em 1920×1080, o FBO teve 37,79 FPS na Intel UHD e medias de 57,36–59,66 na GTX 1650, mas com amostras instaveis; Gate 1 permanece aberto.
**Stack:** C# / .NET 9.0 / WPF / SharpGL 3.1.1 / OpenGL 4.5+ / Windows 11 / GPL-3.0.

## Estado por fase (roteiro)

| Fase | Nome | Status | Evidencia |
|---|---|---:|---|
| 0 | Fundacao | Concluida (base) | Build Release OK, docs base, `.gitignore`, `LICENSE`, SharpGL fixado em 3.1.1 |
| 1 | Motor Basico | Gate 1 parcialmente validado | 1280×720 atingiu alvo; FBO em 1920×1080: Intel UHD 37,79 FPS; GTX 1650 57,36–59,66 de media, mas amostras 47,25–64,17 |
| 2 | Projetos | Em andamento | `ProjectDocument` JSON schema v1, `ProjectStore` save/load atomico, backup rotativo, autosave 30s, recovery de corrupcao, smoke roundtrip |
| 3 | Midia/Codecs | Em andamento | MediaModule scaffold, fallback placeholder para midia ausente, smoke --smoke-media |
| 4-7 | MVP restante | Pendente | Saidas, cenas/presets, mapping, MIDI |

## Fase 1 - base estavel

- Janela WPF com viewport OpenGL via `SharpGL.WPF.OpenGLControl` (`RenderContextType=FBO`, `RenderTrigger=Manual`).
- Loop de render com `DispatcherTimer` (prioridade Render) e acumulador de fase a 60 Hz, chamando `GlControl.DoRender()` manualmente. Smoke de 60 s em 1280×720 mediu 59,96 FPS. Em 1920×1080, o FBO mediu 37,79 FPS na Intel UHD; na GTX 1650, tres smokes ficaram em 57,36–59,66 de media, com amostras ate 47,25–64,17. O callback de desenho levou 0,04 ms em media, contra 9,26 ms de `DoRender`; o FBO faz readback para DIB/WPF. `DIBSection` usa `GDI Generic` por software e nao foi mantido.
- `IModule`, `ModuleManager`, `FileLogger`, `FrameTimer`.
- Overlay de FPS/dt/OpenGL/status e simulacao de falha de modulo.
- Smoke args: `--smoke-seconds`, `--simulate-failure-at`, `--smoke-exit`, `--no-dialog`.

## Fase 2 - Projetos (em andamento)

- **Formato:** JSON versionado (`schema_version=1`) com `System.Text.Json`.
- **Persistencia:** escrita atomica (`.tmp` + replace/move), validacao de parse antes de aceitar.
- **Autosave:** a cada 30s quando ha alteracao dirty (debounce de 1s).
- **Backups:** copia rotativa em `projects/backups/` (max 5 por padrao).
- **Recuperacao:** falha de load tenta backups mais recentes; backup valido restaura o arquivo principal.
- **Smoke:** `--smoke-project-roundtrip` valida save/reload no runtime.

Arquivo padrao: `bin/.../projects/default.vjs0le.json`.

## Build e execucao

```powershell
dotnet restore Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj
dotnet build Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release
dotnet run --project Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release
```

## Fase 3 - Midia/Codecs (iniciada)

- Scaffold MediaModule/IMediaSource registrado no ModuleManager.
- Midia ausente/nao suportada (por enquanto) resolve para placeholder MissingMediaSource (sem crash).
- Smoke: --smoke-media valida fallback e registra media=placeholder-ok.
- Proximo: decodificacao real PNG/JPG/MP4/WebM e webcam.

## Testes periodicos

```powershell
# Fase 1: 10 ciclos open/close
powershell -ExecutionPolicy Bypass -File tools/smoke-phase1.ps1 -Iterations 10 -SmokeSeconds 5 -Configuration Release

# Fase 2: roundtrip + corrupcao/recovery
powershell -ExecutionPolicy Bypass -File tools/phase2-project-tests.ps1 -Configuration Release

# Smoke app com roundtrip/autosave/midia/webcam
dotnet run --project Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release -- --smoke-seconds 50 --smoke-autosave --smoke-exit --no-dialog
dotnet run --project Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release -- --smoke-seconds 8 --smoke-media --smoke-exit --no-dialog
dotnet run --project Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release -- --smoke-seconds 20 --smoke-webcam --smoke-exit --no-dialog
dotnet run --project Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release -- --smoke-seconds 20 --smoke-video --smoke-exit --no-dialog
```

## Referentes (comunidades/projetos similares)

Usados como referencia de ecossistema e praticas (nao como dependencia direta):

| Projeto | Stack/licenca | O que observar |
|---|---|---|
| [Vorce](https://github.com/Vorce-Studios/Vorce) | Rust, WGPU/Bevy, GPL-3.0 | Pipeline de VJ/mapping moderno, modularidade e docs de usuario/dev |
| [OpenVJ](https://github.com/openvj-org/openvj) / [vjs](https://github.com/vjs-org/vjs) | Web/JS, open source | Ecossistema web de VJ, formatos e comunidade |
| [awesome-vjing](https://github.com/LimeLimeW/awesome-vjing) | Curadoria | Lista de softwares, ferramentas e comunidades VJ/visuals |
| [hydra](https://github.com/hydra-synth/hydra) | JS/WebGL, open source | Live coding visual, comunidade ativa |
| [ossia score](https://github.com/ossia/score) | C++/Qt, open source | Sequenciamento/interop midia, modelo de projeto e automacao |

## Documentacao

- [ROADMAP.md](./ROADMAP.md) - fases e gates
- [PHASE1_PLAN.md](./PHASE1_PLAN.md) - plano Fase 1
- [ARCHITECTURE.md](./ARCHITECTURE.md) - arquitetura/modulos
- [DECISIONS.md](./DECISIONS.md) - ADRs
- [AI_HANDOFF.md](./AI_HANDOFF.md) - continuidade entre sessoes
- [CHANGELOG.md](./CHANGELOG.md) - historico
