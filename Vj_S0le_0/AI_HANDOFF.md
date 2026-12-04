# AI_HANDOFF.md

Continuidade entre sessoes de desenvolvimento. **Leia isto antes de continuar.**

---

## Sessao Atual

| Campo | Valor |
|-------|-------|
| **Data/Sessao** | 2026-12-04 |
| **Fase Atual** | 5 - Performance VJ (cenas/presets/fade/banco ok; crossfade e soak pendentes) |
| **Branch/Commits locais** | `main` (Fase 4 commitada; Fase 5 pronta para commit) |
| **Status** | Em progresso - Fase 5 implementada e medida em smoke; Gates 3/4 aguardam hardware fisico |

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

### Fase 3 - Midia/Codecs (em andamento)
- `ImageMediaSource`, `WebcamMediaSource` (MediaCapture/FrameReader), `MissingMediaSource`.
- `MediaFoundationVideoSource`: SourceReader com NV12 preferido (planos Y/UV) + RGB32 como fallback; le matriz/range do media type nativo/negociado; stride/orientacao normalizados; fallback WPF automatico.
- `INv12Source`: contrato `TryConsumeNv12`/`UsesBt709`/`UsesFullRange`; `IMediaSource.HasFrame` para fontes sem BGRA.
- `RenderModule`: shader GLSL `#version 120` converte NV12->RGB na GPU; texturas Y (luminance) e UV (luminance/alpha); matriz BT.601/BT.709 com range limited/full; caminho BGRA mantido.
- `MediaFoundationInterop`: interfaces COM achatadas; runtime MFStartup/MFShutdown com contador; GUIDs NV12/matriz/range.
- Loop de render: upload GL + quad aspect-fit; timestamp de decode/copia/upload no log de FPS.
- Smokes nao bloqueantes (timer Normal + polling), `--media-file`, `--screen`.

### Fase 4 - Saidas (em andamento)
- `Output/OutputModule.cs`: preview no primario, fullscreen na segunda tela, `F11` alterna, HUD/botoes ocultos na saida.
- `DisplaySettingsChanged` reaplica o destino; tela inexistente -> fallback primaria sem crash.
- `--fullscreen` e `--smoke-output`; `--screen <indice>` ja existia.
- Selecao de camera em `WebcamMediaSource` (`webcam:0`, `webcam:Nome`, `webcam:default`) + `--list-cameras`/`--webcam`.
- `--smoke-latency`: `RenderModule.MeasureLatency` liga `glFinish` por frame e coleta p50/p95 (`GetLatencyStats`) no `SMOKE-SUMMARY`.

### Fase 5 - Performance VJ (em andamento)
- Schema JSON v2: `SceneData.Layers`, `PresetData`, `MediaBank`, `Settings.ActiveScene`; migracao automatica v1->v2 no `ProjectStore`.
- `Scenes/SceneModule.cs`: cenas como containers de layers, `SwitchTo` com fade-to-black (out 60ms -> commit -> in 140ms), `EnsureScenes`, `CapturePreset`/`ApplyPreset`, `ScanMediaBank` (varredura recursiva), `LastSwitchMs`.
- Renderer multi-camada: `RenderModule.DrawMedia` desenha `_scenes.Layers` com alpha por layer x alpha global; cache de texturas por layer (Bgra + NV12, matriz de cor por source); fallback para `PrimarySource` quando nao ha layers; blend SRC_ALPHA/ONE_MINUS_SRC_ALPHA.
- Teclas `1`-`9` e numpad trocam de cena; `F11` mantem toggle de saida.
- `--smoke-scenes`: cria 2 cenas, alterna com medicao, captura/aplica preset e varre banco de midia temporal.

---

## Evidencias de Verificacao

**[EXECUTADO]** `dotnet build Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release` -> 0 erros, 0 avisos.

**[EXECUTADO]** Smoke Fase 1/2 app: `--smoke-seconds 8 --smoke-project-roundtrip --smoke-exit --no-dialog`  
- `project roundtrip ok`, `project_health=Healthy`, `render_health=Healthy`, `shutdown clean`.

**[EXECUTADO]** `tools/smoke-phase1.ps1 -Iterations 3 -SmokeSeconds 5 -Configuration Release` -> **ALL OK**.

**[EXECUTADO]** Smoke Fase 2 autosave: `--smoke-seconds 50 --smoke-autosave` -> `autosave=ok`, shutdown clean. Project roundtrip smoke ok.

**[EXECUTADO]** Fase 4 - smoke de saida (2 monitores):
- `--smoke-output --smoke-seconds 10` -> `output=ok:screens=2:preview={X=0,Y=0,Width=1920,Height=1032};second=\\.\DISPLAY5:{X=-1920,Y=0,Width=1920,Height=1080};fallback=\\.\DISPLAY1`, `shutdown clean`. (FPS baixa no trecho porque mover/redimensionar a janela e proposital no teste.)
- `--list-cameras` -> 6 dispositivos: `0:EOS Webcam Utility, 1-4:NDI Webcam Video 1-4, 5:HD User Facing`.
- `--smoke-webcam --webcam 5` -> `webcam ok 1280x720` (camera integrada), `fps_avg=98,77`, clean.
- `--smoke-webcam` (default) -> `webcam ok 1280x720` (EOS Webcam Utility), `fps_avg=100,28`, clean.

**[EXECUTADO]** Fase 3.6 - NV12 + shader na GPU (build `vjbuild-final`):
- `--smoke-video --media-file <1080p h264> --smoke-seconds 15` -> `video=ok:1920x1080:MediaFoundationVideoSource`, `MF color: matrix=1 range=2`, `fps_avg=91,64` (`fps_min=69,72`), `mf_ms ~2-3/2`, `up_ms ~0,6`, `shutdown clean`.
- `--smoke-video --media-file <1080p png> --smoke-seconds 8` -> `video=ok:1920x1080:ImageMediaSource`, `fps_avg=98,35`, `shutdown clean`.
- Cores no framebuffer (video de quadrantes, MPEG-4 sem tag -> BT.601): `TL=#FE0000 TR=#00FF00 BL=#0000FF BR=#FFFF00`.
- H.264 taggeado BT.709: `MF color: matrix=1 range=2` (respeitado).
- `--smoke-media --smoke-video --smoke-webcam --smoke-seconds 15` -> `media=ok`, `video=ok`, `webcam=ok:1280x720`, `fps_avg=96,09`, `shutdown clean`.
- Stress 3x/5s: exit 0, `shutdown clean`, `fps_avg 99,79 / 100,76 / 100,38`.
- Gate 1080p: queda de ~100 (motor) para ~91,6 (video) = ~8% (< 10%).

**[EXECUTADO]** Fase 4 - latencia GPU (`--smoke-latency`):
- Motor puro (sample png), 10s: `latency=p50_ms=0,81:p95_ms=2,17:samples=1030`, `fps_avg=100,54`, `shutdown clean`.
- Video NV12 (1114x598 via `--media-file`), 15s: `latency=p50_ms=0,89:p95_ms=2,24:samples=1659`, `mf_ms ~0,9/0,8`, `shutdown clean`.
- Ressalva: mede submit->`glFinish`; nao inclui composicao/present/scanout, logo o Gate 4 fisico (< 50ms de exibicao) continua aberto.

**[EXECUTADO]** Fase 5 - cenas/presets/banco (`--smoke-scenes`, build isolada):
- `--smoke-scenes --smoke-seconds 12` -> `scenes=ok:scenes=2:switch_ms=43,7:preset=ok:bank=1`, `fps_avg=111,65`, `shutdown clean`.
- Regressao de latencia apos o refactor de texturas: `latency=p50_ms=0,90:p95_ms=2,27` (motor), sem degradacao.
- Video NV12 dentro de layer de cena: `video=ok:1114x598:MediaFoundationVideoSource`, `nv12 bt709=True`, `fps_avg ~107`, clean (projeto schema 2 escrito a mao com layer de video).
- Migracao v1->v2: projeto antigo abre, `schema_version=2` persistido, roundtrip de projeto ok.
- Ressalva: troca de cena resolve a fonte de video sincronamente no commit (possivel hitch no primeiro open); crossfade e soak de 1h ainda nao existem.

**[EXECUTADO]** Fase 3 smokes apos backend MF e refatoracao (sem `--media-file`):
- `--smoke-media --smoke-video --smoke-webcam --smoke-seconds 15` -> `media=ok png=True jpg=True mp4=ok webm=n/a missing=True`, `video=ok:1114x598:MediaFoundationVideoSource`, `webcam=ok:1280x720`, `fps_avg=59,74`, `shutdown clean`.
- `--smoke-video --media-file <1080p h264> --smoke-seconds 12` -> `video=ok:1920x1080:MediaFoundationVideoSource`, `fps_avg=32,41`, `mf_ms ~21/3`, `up_ms ~1,5`, `shutdown clean`.
- Sonda NV12 (temporaria, revertida) no mesmo 1080p -> `fps_avg=79,87`, `ReadSample ~0,07 ms`, `mf_ms ~2-3`; prova que o custo e a conversao YUV->RGB32 em CPU.
- `smoke-phase1.ps1` equivalente com DLL isolada: 3 iteracoes/5s -> exit 0, `shutdown clean`, `fps_avg 84,92 / 80,46 / 80,54`.

**[EXECUTADO]** Build Release: 0 erros, 0 avisos (saida isolada em `%TEMP%\opencode\vjbuild-*`).

**[BLOQUEIO OPERACIONAL]** Dois processos `Vj_S0le_0.exe` antigos (PIDs 7268 e 9912) seguem vivos sem permissao de encerramento e travam a escrita no `bin\Release` padrao; por isso os smokes usam `dotnet <dll>` de uma saida isolada. Nao ha bloqueio de codigo.

**[EXECUTADO]** Diagnostico visual em segunda tela: `--screen 1` -> `[UI] Window moved to screen 1 bounds={X=-1920,Y=0,Width=1920,Height=1080}`, `SMOKE-SUMMARY` limpo, shutdown clean.

**[CORRIGIDO]** Durante diagnostico, `Window_Loaded` criava dois `FileLogger` no mesmo segundo (mesmo arquivo) e travava a inicializacao; agora ha um unico logger. Smoke 3x/5s ALL OK apos correcao.

**[CORRIGIDO]** Smoke de video/midia/webcam bloqueava a UI com `Dispatcher.Invoke(Background)` + `Thread.Sleep`; o `DispatcherTimer` tambem era Background. Agora o timer e Normal e os checks sao assincronos por tick. Smoke de 10s volta a fechar em ~10s.

**[EXECUTADO]** Diagnostico periodico: `smoke-phase1.ps1 -Iterations 10 -SmokeSeconds 5 -Configuration Release` -> ALL OK.

**[NAO EXECUTADO / PENDENTE]**
- MPEG-4 Part 2: um 1080p reencodado derrubou o processo dentro do ReadSample (acesso invalido); outro MPEG-4 de quadrantes decodificou normal. Investigar decoder antes de declarar o formato suportado.
- Validacao fisica desconexao/reconexao webcam.
- WebM: validar em host com codec (atualmente n/a, sem crash).
- Instrumentar latencia real de webcam (< 100 ms) e sincronia de video com audio (Fase 8).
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
- [x] Gate 60 FPS com video 1080p (NV12 + shader GL: ~91 FPS; queda ~8%)
- [x] Cores de video conferidas no framebuffer (BT.601/BT.709)

### Gate 4
- [x] Preview/fullscreen/segunda tela implementados (`OutputModule`)
- [x] Tela inexistente -> fallback primaria sem crash (`--smoke-output`)
- [x] Resolucao alterada -> reaplica destino (`DisplaySettingsChanged`)
- [x] HUD/botoes ocultos na saida fullscreen
- [ ] Projetor fisico 1920x1080@60Hz (falta hardware)
- [ ] Latencia de exibicao < 50ms (pipeline GPU instrumentado e medido: p95 ~2,2ms; present/scanout ainda nao instrumentados)

### Gate 5
- [x] Troca de cena < 100ms (medido 43,7ms)
- [x] Transicao sem quedas grosseiras (smoke rodou a ~111 FPS durante a troca)
- [x] Presets capturam/restauram estado (smoke `preset=ok`)
- [x] Banco de midia varre e indexa (`bank=1` no smoke)
- [ ] Crossfade real entre cenas (hoje fade-to-black)
- [ ] Soak de 1h sem intervencao, FPS estavel
- [ ] Banco com 100+ assets

---

## Decisoes / Observacoes

- Persistencia usa JSON + escrita atomica; backups locais em `projects/backups`.
- Autosave roda no `Update()` do ProjectModule (30s, dirty, debounce 1s).
- Referentes de comunidade foram adicionados ao README (Vorce, awesome-vjing, hydra, ossia score, OpenVJ) como pesquisa, sem acoplamento.
- Rotina permanente: varrer GitHub/comunidades VJ a cada fase e registrar em `REFERENCES.md`; ultima varredura 2026-12-04 (secao "Varredura de referencias").

---

## Como Compilar / Testar

```powershell
cd "C:\Users\sole8\source\repos\Vj_S0le_0"
dotnet build Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release
powershell -ExecutionPolicy Bypass -File tools/smoke-phase1.ps1 -Iterations 3 -SmokeSeconds 5 -Configuration Release
powershell -ExecutionPolicy Bypass -File tools/phase2-project-tests.ps1 -Configuration Release
dotnet run --project Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release -- --smoke-seconds 8 --smoke-project-roundtrip --smoke-exit --no-dialog
dotnet run --project Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release -- --smoke-scenes --smoke-seconds 12 --smoke-exit --no-dialog
```

---

## Proximo Passo

1. Crossfade real entre cenas (dois FBOs + mix de alpha) para fechar o nucleo da Fase 5.
2. Soak de 1h (`--smoke-seconds 3600 --smoke-scenes` ou variante) sem intervencao, FPS estavel - Gate 5 restante. Banco com 100+ assets tambem pendente.
3. Validar fisicamente desconexao/reconexao de webcam (EOS Webcam Utility ligada agora; teste em andamento).
4. Testar projetor/tela secundaria com conteudo real e medir latencia de exibicao fisica (pipeline GPU ja medido: p95 ~2,2ms; present/scanout pendentes) - Gate 4 restante.
5. Validar WebM em host com codec / documentar dependencia de codec.
6. Investigar MPEG-4 Part 2 que derrubou o processo num arquivo reencodado.
7. Fase 6: video mapping (aguarda Gate 5).
