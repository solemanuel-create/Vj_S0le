# AI_HANDOFF.md

Continuidade entre sessoes de desenvolvimento. **Leia isto antes de continuar.**

---

## Sessao Atual

| Campo | Valor |
|-------|-------|
| **Data/Sessao** | 2026-12-03 |
| **Fase Atual** | 3 - Midia/Codecs (smokes formatos ok); otimizacao video/validacao manual pendentes |
| **Branch/Commits locais** | `main` sincronizado com `origin/main` |
| **Status** | Em progresso - Fase 3 funcional em smoke; Gate 3 parcial |

---

## O Que Foi Feito

### Fase 0 - Fundacao (base)
- Estrutura, docs, `.gitignore`, `LICENSE`, stack C#/.NET9/WPF/SharpGL.

### Fase 1 - Motor Basico (smoke local concluido)
- WPF + SharpGL OpenGLControl (FBO, Manual).
- Loop de render em `CompositionTarget.Rendering` -> `DoRender()` (fix do gargalo de DispatcherTimer).
- `IModule`, `ModuleManager`, `FileLogger`, `FrameTimer`, `RenderModule`.
- Smoke harness + `tools/smoke-phase1.ps1`.

### Fase 2 - Projetos (iniciada nesta sessao)
- `Project/ProjectDocument.cs`: schema JSON `schema_version=1`, settings/scenes/metadata, `System.Text.Json`.
- `Project/ProjectStore.cs`: save/load com escrita atomica, validacao, backup rotativo (5), recovery por backup, migracao vN->current (hook).
- `Project/ProjectModule.cs`: modulo IModule com autosave 30s, dirty/debounce, save no shutdown, API `SaveNow/Reload/MarkDirty`.
- `MainWindow` integra ProjectModule, botoes Marcar/Salvar projeto, smoke arg `--smoke-project-roundtrip`.
- `tools/phase2-project-tests.ps1`: roundtrip + corrupcao/recovery.

---

## Evidencias de Verificacao

**[EXECUTADO]** `dotnet build Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release` -> 0 erros, 0 avisos.

**[EXECUTADO]** Smoke Fase 1/2 app: `--smoke-seconds 8 --smoke-project-roundtrip --smoke-exit --no-dialog`  
- `project roundtrip ok`, `project_health=Healthy`, `render_health=Healthy`, `shutdown clean`.

**[EXECUTADO]** `tools/smoke-phase1.ps1 -Iterations 3 -SmokeSeconds 5 -Configuration Release` -> **ALL OK**.

**[EXECUTADO]** Smoke Fase 2 autosave: `--smoke-seconds 50 --smoke-autosave` -> `autosave=ok`, shutdown clean. Project roundtrip smoke ok.

**[EXECUTADO]** Fase 3 smokes:
- `--smoke-media` (estendido) -> `media=ok png=True jpg=True mp4=ok webm=n/a missing=True` (webm n/a por codec ausente no host), shutdown clean.
- `--smoke-webcam` -> `webcam=ok:1280x720` (EOS Webcam Utility), `fps_avg=94,66`, shutdown clean.
- `--smoke-video` -> `video=ok:1114x598`, `fps_avg~41` apos micro-otimizacao (reuso buffer, sem unpremultiply opaco); gargalo RTB/CPU permanece.

**[EXECUTADO]** Diagnostico visual em segunda tela: `--screen 1` -> `[UI] Window moved to screen 1 bounds={X=-1920,Y=0,Width=1920,Height=1080}`, `SMOKE-SUMMARY` limpo, shutdown clean.

**[CORRIGIDO]** Durante diagnostico, `Window_Loaded` criava dois `FileLogger` no mesmo segundo (mesmo arquivo) e travava a inicializacao; agora ha um unico logger. Smoke 3x/5s ALL OK apos correcao.

**[EXECUTADO]** Diagnostico periodico: `smoke-phase1.ps1 -Iterations 10 -SmokeSeconds 5 -Configuration Release` -> ALL OK.

**[NAO EXECUTADO / PENDENTE]**
- Otimizacao forte video 1080p (MF SourceReader/D3D11 ou FFmpeg opcional) para Gate 60 FPS com video.
- Validacao fisica desconexao/reconexao webcam.
- WebM: validar em host com codec (atualmente n/a, sem crash).
- Validacao handles/threads externa; maquina alvo/GPU alvo; CI GitHub Actions.

---

## Criterios de Gate

### Gate 0
- [x] README atualizado
- [x] DECISIONS stack confirmada
- [x] Build Release OK
- [x] Clone limpo + build (workspace)
- [ ] CI passa

### Gate 1
- [x] Loop compila/roda
- [x] FPS log valido (smoke)
- [x] Falha simulada isolada
- [x] 10 open/close shutdown limpo (smoke)
- [ ] Vazamento handles/threads monitorado externamente
- [ ] Validacao maquina alvo/visual

### Gate 2
- [x] JSON parse/serialize valido
- [x] Recovery de corrupcao por backup
- [x] Backup rotativo
- [x] Schema versionado
- [x] Roundtrip smoke completo
- [x] Autosave < 30s comprovado (smoke 50s)

### Gate 3
- [x] PNG/JPG/BMP carregam e renderizam
- [x] MP4 carrega/renderiza (smoke local)
- [ ] WebM validado em host com codec (n/a neste host; sem crash)
- [x] Webcam integra (MediaCapture) e smoke real ok
- [x] Fallback midia ausente (placeholder)
- [x] Retry/reconexao webcam implementado (validacao fisica pendente)
- [ ] Gate 60 FPS com video 1080p (gargalo RTB/CPU)

---

## Decisoes / Observacoes

- Persistencia usa JSON + escrita atomica; backups locais em `projects/backups`.
- Autosave roda no `Update()` do ProjectModule (30s, dirty, debounce 1s).
- Referentes de comunidade foram adicionados ao README (Vorce, awesome-vjing, hydra, ossia score, OpenVJ) como pesquisa, sem acoplamento.

---

## Como Compilar / Testar

```powershell
cd "C:\Users\sole8\OneDrive\Documentos\Projeto Padrão\Vj_S0le"
dotnet build Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release
powershell -ExecutionPolicy Bypass -File tools/smoke-phase1.ps1 -Iterations 3 -SmokeSeconds 5 -Configuration Release
powershell -ExecutionPolicy Bypass -File tools/phase2-project-tests.ps1 -Configuration Release
dotnet run --project Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release -- --smoke-seconds 8 --smoke-project-roundtrip --smoke-exit --no-dialog
```

---

## Proximo Passo

1. Fechar pendencias de Gate 3: otimizar pipeline de video (avaliar MF SourceReader nativo para BGRA; fallback FFmpeg opcional) e medir FPS.
2. Validar WebM em host com codec / documentar dependencia de codec.
3. Validacao fisica de desconexao/reconexao webcam.
4. Atualizar README/ROADMAP/CHANGELOG periodicamente; manter smokes periodicos.
5. Preparar Gate 4 (UI basica) apos Gate 3 aceitavel.
