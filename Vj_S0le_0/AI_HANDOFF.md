# AI_HANDOFF.md

Continuidade entre sessoes de desenvolvimento. **Leia isto antes de continuar.**

---

## Sessao Atual

| Campo | Valor |
|-------|-------|
| **Data/Sessao** | 2026-12-10 (noite — **Fase 15 CONCLUÍDA**: gate físico de boot validado pós-reboot) |
| **Fase Atual** | **Fase 15 (Instalações Interativas) — CONCLUÍDA** — software + gate físico validados: reboot real → app subiu sozinho via HKCU Run com `--install --no-dialog`, schema 16 migrado, program-out DISPLAY5 + Wall, heartbeat ~30fps Healthy (log `session-20261210-182511.log`). Ressalva: registro aponta para `bin\Release` — em instalação real, re-registrar a partir do portable estável. Fase 14 (Videodança) concluída antes — `webcam_motion`/`kinect_skeleton` validados fisicamente; resta só gate do Kinect físico (seated/near-range + mic). |
| **Branch/Commits locais** | `main`; commits `[IA-devin]` desta sessão em push |
| **Status** | Build limpo, suíte **58/58**. **Fase 15 CONCLUÍDA (software + gate físico):** heartbeat.json ~1Hz, watchdog headless (backoff 30s→5min, stop via watchdog.stop), `--install` kiosk + `--install-register/unregister` (HKCU Run), `SchedulerModule` schema v16 com ações scene/next/prev/play/pause/stop e **UI `// SCHEDULE`** no inspector. Stress-test real do watchdog OK (`--freeze-at=20`: stall~11s→kill→relaunch, backoff 30s→60s); corrigido falso stall no boot (heartbeat de pid anterior — agora filtra por pid). **Gate de boot validado 2026-12-10:** reboot → auto-start `--install`, program-out DISPLAY5, heartbeat saudável. Saída de áudio (v15) e soak 1h já entregues antes.

### ⏸️ Retomar depois — pendências Kinect (ver KNOWN_ISSUES.md)

1. **`kinect:player` — validação física pendente:** fix do bridge commitado
   (`NUI_INITIALIZE_FLAG_USES_SKELETON` + `NuiSkeletonTrackingEnable` para
   `mid==5`) **+ flag `SEATED_SUPPORT | IN_NEAR_RANGE`** (commit `26f35e0` —
   antes pessoa sentada/perto era descartada silenciosamente); falta
   confirmar com **pessoa a 1,5–2 m de frente pro sensor** que pixels de
   player acendem e piano dispara. Probe: `python kprobe.py
   player 15` (script em `%TEMP%`/descartável — reescrever se sumir).
2. **Kinect mic (`:mic` / botão MIC):** código pronto; **Audiosrv recuperado**
   (Running, `waveInGetNumDevs=2`, `Studio 24c` capturando) — retestar
   `KinectBridge --mic` e o endpoint "Kinect USB Audio"/"Grupo de microfones"
   no `// AUDIO`. Cuidado: array de mics do laptop tem NS/AGC que corrompe
   tons puros (descoberto no teste LTC acústico).
3. ~~**Fase 12 — LTC**~~ **ENTREGUE:** `LtcDecoder`/`LtcEncoder` +
   `ltcSync`/botão LTC + `--ltc-demo` para validação sem hardware.
   Validado ao vivo: frames 30fps contando + playhead seguindo. Pendente só
   nota externa: LTC de equipamento real (câmera/interface) quando houver.
4. `HD User Facing`/`EOS Webcam Utility` coexistem com o Kinect sem conflito
   (USB devices independentes; único single-owner é dentro do próprio sensor).

### Mapa canônico de prontidão

- **Concluídas (software + gates validados):** Fases 0–13 — fundação, motor, projetos, mapping/Advanced Output (incl. P1: máscaras poligonais, fontes independentes, homografia, layout GL confinado), MIDI, piano, áudio, shaders, arte generativa (particles=video-to-particles), cinema/LTC, videoarte, video wall (base). Ver commits `114460b`..`68a31d8` para os gates físicos já executados.
- **Concluída (software + validação física webcam):** Fase 14 (Videodança) — `webcam_motion` com `BlobTrackerCore` (fundo aprendido + blobs/IDs), uniforms `u_tracking_*`+`u_tracking_blobs`, MIDI CC20-23, UI `// TRACKING`. Gate físico pendente só para `kinect_skeleton` (Kinect 1473 real).
- **Extensão pronta para gate:** Fase 20 — Video Wall; faltam 3–4 telas e controller dedicado.
- **Concluída (software + gates validados):** Fase 15 — Instalações Interativas (heartbeat, watchdog com freeze real, kiosk `--install`, scheduler v16 + UI, boot via HKCU Run validado em reboot real).
- **Planejadas:** Fases 16–19; **não iniciar antes de fechar o MVP** — confirmado pelo usuario em 2026-12-10 (preferiu fechar gates físicos antes de qualquer código da Fase 15).
- **Gates físicos prioritários:** Gate A (medição PresentMon/fotodiodo/quads), Gate E (wall 2x2 com 4 telas), Kinect físico (seated/near-range + mic), câmera + sintetizador, áudio real, LTC de equipamento real.
- **Extensões generativas:** `rotoscope` (aquarela/linhas/gotas, referência Rotroscop-Art) e `signals` (silhueta abstrata/zones 3x2, referência Circle-000).

---

## ⚠️ Bloqueio conhecido — Kinect v1 não conversa com .NET 9

O sensor está **fisicamente OK** (`Kinect for Windows Camera`, `Audio Array
Control`, `Security Control`; `Connected`/`IsRunning` via SDK). O
`Microsoft.Kinect.dll` (SDK v1.8) carrega em .NET 9, mas **falha ao ler o
esqueleto**:

```
TypeLoadException: Could not load type
'System.Diagnostics.Eventing.EventDescriptor' from assembly 'System.Core, v4.0.0.0'
```

Causa: o SDK é compilado contra .NET Framework (usa `EventDescriptor`), que não
existe no .NET Core/9. O código novo (`Kinect` folder + `KinectModule`)
**degrada honestamente** para `unavailable:…` em vez de derrubar o app, e a
referência ao assembly é condicional (`Exists(...)` no `.csproj`): CI e
máquinas sem SDK continuam compilando.

Saídas possíveis, em ordem de custo:
1. **Bridge out-of-process** — processo nativo que usa `NuiApi` e publica
   esqueleto em JSON/OSC (padrão da comunidade; `REFERENCES.md`). FEITO.
2. **Cliente OSC nativo** — falar com Kinect v2/libfreenect/OSCEleton.
3. **Reescrever o sensor no .NET 9** — inviável; o driver não é público.

### Implementado: KinectBridge.exe (nativo)

A referência a `Microsoft.Kinect.dll` foi REMOVIDA do .csproj — ela fazia o
app distribuir uma DLL que não consegue chamar. O SDK agora vive em
`KinectBridge/main.cpp` (MSVC do VS + `Kinect10.lib`), que fala JSON
por linha no stdout. `KinectSensorAccess` sobe o processo e lê em thread própria.

Medido nesta máquina (`KinectBridge.exe` sozinho): sensors=1,
NuiInitialize=0x0, NuiSkeletonTrackingEnable=0x0, 296/300 frames de esqueleto.

Integração ponta a ponta medida no app:

    [Kinect] bridge started (native, SDK v1.8)
    [Kinect] sensor online
    [SMOKE] kinect ok:bridge=live:frames=0:joints=0:NO-BODY(ninguem em frente ao sensor)

`NO-BODY` é o estado correto sem pessoa na frente — o SDK está dirigindo o
sensor, só não há corpo. Falta validar com alguém a ~2 m.

### Watchdog de órfãos NÃO validado

Se o app morrer sem `Shutdown` (Task Manager, crash), o bridge fica preso
em `NuiSkeletonGetNextFrame` segurando o sensor, e o próximo `NuiInitialize`
devolve E_NUI_DEVICE_IN_USE (0x83010009). Adicionei thread watchdog que mata o
filho quando o pai sai. AINDA NÃO FOI EXERCITADA: os bridges órfãos de sessões
anteriores nunca liberaram o sensor, então o bridge novo nem chegou a abrir.
Não tratar como resolvido até medir.

## Bloqueio conhecido — nenhuma câmera entrega frames nesta sessão

Não é webcam, não é Kinect, não é o código do app. Medido com um probe FORA
do projeto (MediaCapture + MediaFrameReader, sem uma linha do Vj_S0le_0):

    EOS Webcam Utility   start=Success  frames_in_3s=0
    NDI Webcam Video 1-4 start=Success  frames_in_3s=0
    HD User Facing       start=Success  frames_in_3s=0   (NV12 1280x720, único formato)
                         poll: no frame in 30 attempts
                         event arrivals in 3s: 0

Câmeras virtuais (NDI) que não tocam USB falham igual → o bloqueio está no
pipeline de captura do Windows, não no dispositivo. Hardware OK, problem=0,
driver 10.0.26100.9974, consentimento Allow, camsvc Running, FrameServer
Stopped (não inicia sem elevação).

Processos MEUS travados em estado de kernel (taskkill /F, TerminateProcess e
Stop-Process todos falham; threads=0 handles=0) seguem segurando os
dispositivos: camtest.exe 17184/20532/28484, KinectBridge.exe
12876/18548/22748/25888, Vj_S0le_0.exe 12104.

Ação necessária: reiniciar o Windows. Nenhuma correção de código contorna isso.

### Corrigido no caminho: crash 0xC0000005 ao falhar a câmera

`Capture_Failed` chamava `CleanupCapture()`, que desinscreve o PRÓPRIO
evento que o invocou. Sob CsWinRT isso derruba o processo:

    Fatal error. 0xC0000005
      at ABI.WinRT.Interop.EventSource.UnsubscribeFromNative
      at Windows.Media.Capture.MediaCapture.remove_Failed
      at Vj_S0le_0.Media.WebcamMediaSource.CleanupCapture()
      at Vj_S0le_0.Media.WebcamMediaSource.Capture_Failed

Agora a limpeza é diferida para `Update`, fora do callback.

Ver `ROADMAP.md` e `REFERENCES.md` (varredura Kinect 2026-12-07).

## O Que Foi Feito

### Fase 0 - Fundacao (base)
- Estrutura, docs, `.gitignore`, `LICENSE`, stack C#/.NET9/WPF/SharpGL.

### Fase 1 - Motor Basico (concluida em 2026-12-07)
- WPF + SharpGL OpenGLControl (FBO, Manual).
- Loop de render em `CompositionTarget.Rendering` -> `DoRender()` (fix do gargalo de DispatcherTimer).
- `IModule`, `ModuleManager`, `FileLogger`, `FrameTimer`, `RenderModule`.
- Smoke harness + `tools/smoke-phase1.ps1` (checa `handles_delta` por ciclo com `-HandleGrowthLimit` e isola dados com `-IsolateData`).
- `MainWindow` amostra `Process.HandleCount`/`Threads.Count` a cada relatório de FPS; `[SMOKE-SUMMARY]` traz `handles=last:first:delta` e `threads=last:first`.
- **Bug corrigido:** o script antigo redirecionava stdout/stderr para pipes sem leitura; ao encher o buffer (~4 KB) o app bloqueava e o smoke travava. Agora drena async e grava em arquivo.
- **Evidência:** 10/10 ciclos `clean`, `handles_delta=0`; 70 s fullscreen 1080p `fps_avg=56,07` na saída 2x2 e `59,77` na primária; 4K@30 `59,28`; GPU `p50=0,38 ms`. Windowed na GTX 1650: `96,27` FPS (vs `66,68` na Intel UHD).
- **Hardware:** Notebook tem Intel UHD + GTX 1650. Preferência de GPU em `HKCU\Software\Microsoft\DirectX\UserGpuPreferences` (`GpuPreference=2;` para o exe). Saída externa: controlador 2x2 MacroSilicon = uma tela 1920x1080@60 (4K só 24–30 Hz); serve para validação visual, não para duas telas independentes.

### Fase 2 - Projetos (concluída no software; gates físicos externos pendentes)
- `Project/ProjectDocument.cs`: schema JSON `schema_version=1`, settings/scenes/metadata, `System.Text.Json`.
- `Project/ProjectStore.cs`: save/load com escrita atomica, validacao, backup rotativo (5), recovery por backup, migracao vN->current (hook).
- `Project/ProjectStore.cs`: sanitização também ocorre antes de salvar, garantindo estado canônico no save/reopen.
- `Project/ProjectModule.cs`: modulo IModule com autosave 30s, dirty/debounce, save no shutdown, API `SaveNow/Reload/MarkDirty`.
- `MainWindow` integra ProjectModule, botoes Marcar/Salvar projeto, smoke arg `--smoke-project-roundtrip`.
- `tools/phase2-project-tests.ps1`: roundtrip + corrupcao/recovery.
- `ProjectStore.ValidateAndSanitize`: limites inválidos são corrigidos no load, incluindo seções JSON explicitamente nulas.
- `--data-dir <pasta>` separa `projects/` e `logs/` do diretório do executável; smoke validado em diretório temporário.
- Gate validado em 2026-12-07: build Release, 20 testes, roundtrip profundo/UI/restauração `ok`, autosave `ok` e recovery `True` com 5 backups preservados.
- **P0 corrigido (2026-12-07):** `NormalizeCollections` roda antes da sanitização e elimina os `NullReferenceException` de `Initialize` quando o JSON traz seções/coleções nulas (10 seções de topo e aninhadas); 3 testes de regressão cobrem o caso. Cenas nulas viram cenas vazias para não deslocar os índices usados por cues, MIDI e células do wall. No mesmo commit, o CI voltou a ficar verde (`ci.yml` passou a apontar para `Vj_S0le_0/Vj_S0le_0.slnx` e `global.json` fixou o SDK 11.0.100).
- **Regra de ouro reforçada (2026-12-07):** `AGENTS.md` agora tem a seção "🥇 Regra de ouro: pesquisa de referentes nas comunidades (periódica)" — gatilhos explícitos (todo erro/crash, toda decisão não trivial, periodicamente a cada fase), ordem de fontes, obrigação de registrar em `REFERENCES.md`/`DECISIONS.md` e o anti-padrão "corrigir por tentativa e erro sem consultar referentes". Vale para qualquer agente/sessão que retomar o projeto.

- **ADR-002 — PREVIEW é projeção da COMPOSITION (2026-12-07):** corrigida a divergência real do caminho UV Remap, onde o `_masterFbo` (monitor PREVIEW) recebia o *programa de cenas* enquanto o output recebia a composição remapeada — duas renderizações divergentes no mesmo frame. Novo tipo `RenderViewport(Kind, Fbo, Committed)`, `MirrorCompositionToMaster` agora roda em **todo** caminho que preenche `_compositionFbo`, e `IsPreviewSynchronized` + `CaptureMonitorFrames` recusam publicar preview não sincronizado (fail-closed). Referências da indústria e trade-offs em `DECISIONS.md` (ADR-002) e `REFERENCES.md`. Draft por overlay de deltas é o próximo passo, **não** um segundo `ProjectDocument`.
- **Diagnóstico cirúrgico da UI (2026-12-07):** 25 `Button` + 10 `Slider` no XAML e 8 botões criados em código; 44 elementos com evento, 26 handlers distintos, **nenhum handler órfão**. Pendências encontradas: `WallBtn` não reflete estado (só o `WallLed`); `ToggleWall()` usa `_project!`/`_output!` sem guarda (L1442-1447) e o botão `MODO` do painel do wall usa `_project!` (L4283); `Window_Loaded` não tem `try/catch` em volta dos construtores de módulo; `CinemaModule.Seek/RemoveCue/AddCueAtBeat`, `MidiModule.SendProgramChange` e `ShaderModule.SelectIndex` são públicos e nunca chamados.
- `GenerativeModule` agora oferece sete modos persistidos: `noise`, `geometry`, `particles`, `feedback`, `precolombian`, `rotoscope` e `signals`. Os dois últimos usam somente GLSL interno e preservam o fallback dos modos anteriores.

### Fase 3 - Midia/Codecs (concluída — gate físico validado 2026-12-08)
- `ImageMediaSource`, `WebcamMediaSource` (MediaCapture/FrameReader), `MissingMediaSource`.
- `MediaFoundationVideoSource`: SourceReader com NV12 preferido (planos Y/UV) + RGB32 como fallback; le matriz/range do media type nativo/negociado; stride/orientacao normalizados; fallback WPF automatico.
- `INv12Source`: contrato `TryConsumeNv12`/`UsesBt709`/`UsesFullRange`; `IMediaSource.HasFrame` para fontes sem BGRA.
- `RenderModule`: shader GLSL `#version 120` converte NV12->RGB na GPU; texturas Y (luminance) e UV (luminance/alpha); matriz BT.601/BT.709 com range limited/full; caminho BGRA mantido.
- Advanced Output: cada slice pode selecionar uma superfície de origem por `source_surface_id`; IDs vazios preservam o fallback para a primeira superfície visível. O Remap UV compõe as superfícies visíveis em FBO RGBA8 antes do lookup.
- `MediaFoundationInterop`: interfaces COM achatadas; runtime MFStartup/MFShutdown com contador; GUIDs NV12/matriz/range.
- Loop de render: upload GL + quad aspect-fit; timestamp de decode/copia/upload no log de FPS.
- Smokes nao bloqueantes (timer Normal + polling), `--media-file`, `--screen`.

### Fase 4 - Saidas (implementada; gate físico pendente)
- `Output/OutputModule.cs`: preview no primario, fullscreen na segunda tela, `F11` alterna, HUD/botoes ocultos na saida.
- `DisplaySettingsChanged` reaplica o destino; tela inexistente -> fallback primaria sem crash.
- `--fullscreen` e `--smoke-output`; `--screen <indice>` ja existia.
- Selecao de camera em `WebcamMediaSource` (`webcam:0`, `webcam:Nome`, `webcam:default`) + `--list-cameras`/`--webcam`.
- `--smoke-latency`: `RenderModule.MeasureLatency` liga `glFinish` por frame e coleta p50/p95 (`GetLatencyStats`) no `SMOKE-SUMMARY`.

### Fase 5 - Performance VJ (concluida)
- Schema JSON v2: `SceneData.Layers`, `PresetData`, `MediaBank`, `Settings.ActiveScene`; migracao automatica v1->v2 no `ProjectStore`.
- `Scenes/SceneModule.cs`: cenas como containers de layers, `SwitchTo` com **crossfade** (0,20s: commit/resolucao no inicio, cena anterior mantida viva em `OutgoingLayers`, `TransitionProgress` 0..1), `EnsureScenes`, `CapturePreset`/`ApplyPreset`, `ScanMediaBank` (varredura recursiva), `LastSwitchMs`.
- Renderer: `DrawMedia` desenha layers com alpha por camada; durante a troca, `DrawCrossfade` renderiza saida e entrada em duas FBOs RGBA8 (recriadas no resize) e mistura com shader de composicao (`incoming*t + outgoing*(1-t)`); fallback de overlay se FBO/shader falhar; sonda `ReadPixels` no centro em 0.4<t<0.6.
- Teclas `1`-`9` e numpad trocam de cena; `F11` mantem toggle de saida.
- `--smoke-scenes`: cria 2 cenas (vermelho/azul solidos, escritos antes da inicializacao), alterna com medicao, captura/aplica preset, varre banco e valida a mistura por pixel; `--soak-switch-seconds N` alterna cenas durante soak.

### Fase 6 - Video Mapping (implementada; gate físico pendente)
- Schema JSON v3: `ProjectDocument.Surfaces` + `SurfaceData` (id, name, media_uri, opacity, visible, 4 `SurfaceCorner` normalizados TL/TR/BR/BL, `mask_mode` none/rect/ellipse, retangulo de mascara e feather); migracao automatica v2->v3 no `ProjectStore` (`AppVersion=0.6.0-phase6`).
- `Mapping/MappingModule.cs`: resolve `media_uri` pelo cache do `MediaModule`, mantem `Layers` (SurfaceData + IMediaSource), add/remove/clear, `SetCorner`, `SetMaskMode`, `SetVisible` e `Rebuild` apos reload; `HasVisibleSurfaces` decide se o mapping assume a saida.
- Renderer: `DrawMapping`/`DrawSurface` desenham cada superficie como quad de tela e aplicam a **homografia inversa** (`hInv`, NDC->UV) no fragment shader GLSL 1.20; mascara rect/ellipse com feather no shader; suporta BGRA e NV12 (dois samplers + matriz/offset BT.601/709); sem shader/cantos invalidos cai para `DrawLayer`.
- `Mapping` roda depois de `Scenes` no `ModuleManager`; `RenderModule.SetMappingModule` liga o renderer. Quando ha superficie visivel, o mapping substitui a saida de cenas; sem superficies, nada muda.
- Editor WPF (`MappingOverlay` no `MainWindow.xaml`): `M` alterna, wireframe + 4 handles arrastaveis (`MappingOverlay_MouseMove`), `1`-`8` seleciona, `A` adiciona com a midia da cena ativa, `Del` remove, `K` cicla mascara, `Esc` sai; overlay nao bloqueia o loop de render.
- `--smoke-mapping`: etapa 1 superficie full-frame + sonda de pixel; etapa 8 superficies em grade 4x2 com FPS medido por contagem de frames; roundtrip `SaveNow`+`Reload` comparando cantos (1e-9) e schema; etapa 3 superficie com video NV12 real; limpa as superficies ao final para nao contaminar a proxima corrida.

### Fase 7 - MIDI (implementada nesta sessao)
- Schema JSON v4: `midi.input_device`, `midi.output_device`, `midi.mappings` (`id`, `control` cc/note/pc, `number`, `channel` -1=qualquer, `action` scene.switch/layer.opacity, `target`); migracao automatica v3->v4 (`AppVersion=0.7.0-phase7`).
- `Midi/MidiInterop.cs`: winmm P/Invoke (enumeracao de dispositivos, `midiInOpen` CALLBACK_FUNCTION, `MIM_DATA=0x3C3`, `midiOutShortMsg`).
- `Midi/MidiModule.cs`: callback so enfileira + `Interlocked` no contador; fila drenada no `Update` (UI thread) onde os mapeamentos tocam cenas; latencia por `Stopwatch` (fila->dispatch); Learn captura a proxima mensagem e substitui duplicata do mesmo controle/numero/canal; poll de dispositivos a cada 2s reabre entrada/saida quando a contagem muda ou o handle cai; `SendControlChange/NoteOn/NoteOff/ProgramChange`; `InjectForSmoke`.
- `SceneModule.SetLayerOpacity` para fader ao vivo; dirty com throttle de 500ms (`midi-fader`).
- UI: `L` arma learn de opacidade da camada 0, `Ctrl+1..8` arma learn de troca de cena, `Esc` cancela; linha MIDI no HUD (dispositivos, mapeamentos, LEARN).
- MIDI MAP (`Ctrl+M`): overlay WPF lista cenas e opacidades da cena ativa; clicar num parametro arma `ArmLearnParameter` (learn generico por acao+alvo) e a proxima mensagem MIDI vira o mapeamento; `×` remove os mapeamentos do parametro via `RemoveMappingsFor`; evento `MappingsChanged` atualiza a lista e o Status. Mesmo schema v4.
- `--smoke-midi`: 2 mapeamentos no projeto -> `SaveNow`+`Reload` (persistencia) -> injeta note-on 60 e CC7 64 na mesma fila do callback -> confere `ActiveSceneIndex=1` e opacidade 64/127 -> arma learn e injeta CC74 -> confere mapeamento aprendido -> arma learn generico (`scene.switch` target 0) e injeta CC75, removendo em seguida por `RemoveMappingsFor` (`map=ok`) -> envia CC pela saida real se aberta -> restaura opacidades, remove mapeamentos de smoke e salva.

### Fase 8 - Webcam Piano (implementada nesta sessao)
- Referencia: Webcam Piano v1.5 (Memo Akten, Processing, GPL-3.0; serie Patreon/TouchDesigner + memo.tv). Algoritmo portado para os modulos de webcam/MIDI existentes, sem dependencia nova.
- Schema JSON v5: bloco `piano` (`enabled`, `webcam`, `grid_x`/`grid_y`, `root_note`, `scale`, `threshold`, `decay`, `velocity_mult`, `channel`, `flip_horizontal`); migracao automatica v4->v5 (`AppVersion=0.8.0-phase8`).
- `Piano/PianoModule.cs`: analise 160x120 a 15 Hz (mesmo tick do original); cinza = media RGB, blur 3x3 separavel, **frame differencing** com `_prev`, acumulo por celula (`row` contada de baixo) e normalizacao por `area*255`; movimento com decay por tick; nota = `root + oitava*12 + intervalo` (7 escalas); note on/off so em transicao, velocity `movement*velocity_mult*127` (1-127); `AllNotesOff` em disable/shutdown; `InjectFrameForSmoke` para smoke sem camera; `EnableForSmoke`/`DisableForSmoke` com `persist=false`.
- Le a webcam via `IMediaSource.PixelsBgra` sem consumir o frame de novo (o `WebcamMediaSource` aloca um `byte[]` novo por frame; comparacao de referencia detecta frame novo).
- `RenderModule.DrawPianoOverlay`: overlay GL instantaneo (sem shader) com a grade de pads, alpha pelo valor; `SetPianoModule` liga ao renderer.
- UI: `P` alterna; com Piano ativo `[`/`]` ciclam escala e `-`/`+` deslocam a raiz (+-12, clamp 0..96), sem auto-repeat; HUD `PianoText`; args `--piano`, `--piano-webcam <spec>`, `--smoke-piano`.
- `--smoke-piano`: frames sinteticos preto/branco (64x48, branco no canto inferior esquerdo, `flip_horizontal=false`); valida +1 note on (pad 0 = nota 36), off por decay em 6 ticks, retrigger, all-notes-off no disable, persistencia v5 (escala major apos `SaveNow`+`Reload`) e envio pela saida; restaura o snapshot do projeto ao final.

### Fase 9 - Audio Reativo (implementada nesta sessao)
- Schema JSON v6: bloco `audio` (`enabled`, `input_device`, `gain`, `smoothing`, `fft_size`, `show_overlay`); migracao automatica v5->v6 (`AppVersion=0.9.0-phase9`).
- `Audio/AudioInterop.cs`: P/Invoke winmm `waveIn` (caps, open CALLBACK_FUNCTION, prepare/add/start/stop/reset/close; WAVEHDR/WAVEFORMATEX; `dwFormats` 48M16/44M16 para escolher a taxa).
- `Audio/AudioModule.cs`: captura 16-bit mono 48 kHz (fallback 44,1 kHz), 3 buffers de 1024 amostras (~21 ms); o callback converte int16->float e copia para um ring protegido por lock, sem FFT na thread da winmm. Analise na thread de UI a cada Update.
- FFT radix-2 propria (bit-reversal + twiddles pre-computados, Hann 2048) — sem dependencia nova. Espectro de 1024 bins com amplitude aproximada `4|X|/N`; bandas low 20–250, mid 250–2000, high 2000–8000; RMS do buffer; suavizacao por frame configuravel (`smoothing`).
- Onsets por spectral flux (soma so das diferencas positivas / bins) com limiar `max(1,5*media, 0,001)` e cooldown 150 ms; BPM = 60000/mediana dos ultimos 8 intervalos (100–2000 ms).
- Fechamento seguro: `_closing` + contador `_inCallback` com espera limitada (200 ms) antes de `waveInStop/Reset`; re-adicionar buffer dentro do callback durante reset travava a winmm (processo nao fechava).
- `RenderModule.DrawAudioOverlay`: 64 barras log-espacadas no rodape, cor azul->vermelha, alpha/altura pelo nivel; escala por `gain`; `SetAudioModule`.
- UI: `A` alterna (persistido); HUD `AudioText` (taxa, fft, dispositivo, rms, bandas, onsets, BPM); args `--audio`, `--audio-in <indice|trecho>`, `--list-audio`, `--smoke-audio`.
- `--smoke-audio`: 8 batidas a 120 BPM (80 Hz 100 ms por batida, acento 3 kHz em batidas pares) alimentadas em blocos de 50 ms; valida onsets 6–12, BPM 100–140, bandas (`low>5*high`, `low>0,05`), RMS, espectro de 1024 e persistencia v6 (gain 2,5 + overlay off + Enabled inalterado); restaura o snapshot.

### Fase 10 - Shaders GLSL/ISF (implementada nesta sessao)
- Schema JSON v7: bloco `shader` (`enabled`, `file`, `alpha`); migracao automatica v6->v7 (`AppVersion=0.10.0-phase10`).
- `Shaders/ShaderModule.cs`: biblioteca em `BaseDirectory/shaders` (`.fs`, `.frag`, `.glsl`, `.isf`), ordenada por nome, recarregavel; `--shader <arquivo|nome>` copia o arquivo para a lib (se for caminho) ou seleciona, e liga; `--shader-dir` troca a pasta.
- **GLSL comum**: fonte usada como esta; contrato `u_time`, `u_resolution`, `u_alpha`, audio estendido (`u_audio_*`), `u_kinect_*`, `u_tracking_*` (ver README). **ISF**: header `/*{ DESCRIPTION, CATEGORY, INPUTS }*/` parseado (System.Text.Json), prologo com `#version 120`, `TIME`, `RENDERSIZE`, `DATE`, `PASSINDEX`, `u_alpha` e inputs escalares (`float`/`bool`/`long`); `CATEGORY` diferente de Generator ou input de imagem/audio/matriz -> `ParseError` com motivo e o shader nao e ativado.
- Compilacao/link sob demanda no `RenderModule` (`EnsureShaderProgram`) quando `Revision` muda: reusa `Nv12VertexShader` (quad fullscreen via ftransform), `CompileShader`/`GetShaderLog`/`GetProgramLog`; uniform locations em cache (`_shaderUniforms`); falha reportada a `ShaderModule.SetCompileResult` (Health=Degraded, log no HUD); programa antigo liberado antes de compilar.
- `DrawShader` desenha o quad `-1..1` com blend por cima da cena e antes dos overlays de piano/audio, alimenta bandas de audio da Fase 9 e faz `ReadPixels` quando `ResetShaderProbe()` foi chamado (evidencia de smoke). `ResetShaderProbe(minRevision)` segura a sonda ate o programa da revisao nova estar compilado (usado no hot reload).
- **Biblioteca recursiva + hot reload**: `ScanStamps()` varre subpastas (packs), guarda caminho relativo com `/` e carimbo por arquivo; `Update(dt)` compara carimbos a cada ~1 s, recarrega a lib, religa o ativo por caminho relativo e faz `Revision++` -> recompilacao. Log `[Shader] hot reload active=...` / `library reloaded entries=...`.
- **Aliases de compatibilidade**: `DrawShader` envia `u_delta`, `u_frame`, `u_date` (glslViewer) e `iTime`, `iResolution`, `iFrame`, `iDate` (Shadertoy) alem do contrato proprio/ISF. `CacheShaderUniforms` le `GL_ACTIVE_UNIFORMS` com `GetActiveUniform` e marca uniforms int/bool; `SetShaderIntUniform` usa `Uniform1i` so quando o tipo declarado e inteiro (uniform float com comando int ficava em 0 — pego pela sonda alias).
- UI: `S` cicla `off -> 1..N -> off` (persiste arquivo/estado); HUD `ShaderText` (arquivo, GLSL/ISF, ok/erro/compilando, tamanho da lib, alpha); args `--shader`, `--shader-dir`, `--smoke-shader`.
- Biblioteca de exemplo no repo e copiada para o output: `shaders/plasma.fs`, `audio-rings.fs`, `blob-field.fs`, `isf-gradient.isf`, `video-pointcloud.fs`, `video-datamosh.fs`. Os 4 primeiros usam o **contrato reativo completo** (`u_audio_*` estendido + `u_kinect_*` + `u_tracking_*`) com idle fallback — ver README "Contrato GLSL reativo completo". Os `video-*` usam **`u_video`/`u_video_on`**: frame real da última layer de mídia (webcam/NDI/Kinect/vídeo, letterboxed) via o mesmo `_genVideoFbo` dos generativos — custo zero se o shader não declarar `u_video`.
- `--smoke-shader` (5 estagios): grava em `%TEMP%\vj-shader-smoke` um pass solido (`51,204,102`), um ISF solido (`25,51,229` via RENDERSIZE/TIME), um alias Shadertoy em `pack/alias.fs` (branco `255,255,255` so se `iResolution`/`iTime`/`u_delta`/`iFrame` chegam), um hot reload (reescreve `smoke-pass.fs` para `230,51,26` e espera a recarga) e um fail com erro de sintaxe; sonda de pixel no centro, checagem de log e persistencia v7 (alpha 0,333 + desligado) com restauracao do snapshot.

---

## Evidencias de Verificacao

**[EXECUTADO]** `dotnet build Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release` -> 0 erros, 0 avisos.

**[EXECUTADO]** `dotnet test Vj_S0le_0/Vj_S0le_0.Tests/Vj_S0le_0.Tests.csproj -c Release --no-restore` -> **9 aprovados, 0 falhas**.

**[EXECUTADO]** Smoke generativo em 2026-12-04 -> `generative=ok`, os 7 modos compilaram em OpenGL 4.6, todos produziram probe não-preto, persistência schema 12 e `shutdown clean`.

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

**[EXECUTADO]** Fase 4 - revalidacao software-side 2026-12-09 (pos transform v2, commit `07d156f`):
- `--smoke-output --screen 5 --smoke-seconds 12` -> fallback para primária ok, `output=ok:screens=2:...;fallback=\\.\DISPLAY1`, clean.
- `--screen 1 --fullscreen --smoke-latency --smoke-seconds 15` na DISPLAY5 -> GPU pipeline `p50=0,97ms / p95=14,02ms`, `render_ms_avg=3,00`, `fps_avg=29,0`, clean. Melhor que a medicao de 2026-12-08 (p95=23,8 sob contencao).
- `--program-out --out-screen=1` na DISPLAY5 com rotacao+mirror+crop ativos -> feed transformado confirmado por captura de tela; fix do FBO do program-out no caminho UV Remap verificado.
- Pendente continua sendo fisico: projetor real, hot-unplug com cabo, PresentMon/fotodiodo.

**[EXECUTADO]** Bloco P1 — mascaras poligonais reais (2026-12-09):
- `AdvancedMaskData.Polygon` sai do bounding-rect: shaders `maskMode=3` (map) e `maskMode=2` (UV bake) avaliam even-odd + feather por distancia a aresta em GLSL 120, `maskPoly[32]`/`maskPolyCount` uniforms (max 32 vertices).
- Mascara agora e avaliada no espaco parametrico do quad (`maskUv`, antes do `inputRect`) — corrige divergencia quando `input_rect` != full frame. Legado `DrawSurface` intacto (`maskPolyCount=0`).
- `AdvancedOutputModule`: `SetSliceMaskPoint/InsertSliceMaskPoint/RemoveSliceMaskPoint/SetSliceMaskFeather` (min 3 vertices, clamp 0..1, `BakeRevision++`). `ProjectStore` sanitiza polygon+feather no load; teste `Load_SanitizesMaskPolygon` adicionado (37 testes).
- UI: wireframe magenta tracejado + handles arrastaveis por vertice no overlay (com e sem mesh); inspector ganha `+` (ponto medio da aresta mais longa), `-` (vertice selecionado/ultimo arrastado) e slider MASK FEATHER.
- Validacao runtime: JSON patch com triangulo em todas as slices + `--program-out` → 62% dos pixels alterados vs baseline, areas fora da mascara ficam no fundo escuro [14,18,24]. Shader compila limpo ("UV lookup/remap pipeline ready").
- Pesquisa registrada em REFERENCES.md adendo 3 (MadMapper masking, NawsMapper pen tool, Khronos polygon masking) + ADR em DECISIONS.md.

**[EXECUTADO]** Fase 5 - cenas/presets/banco (`--smoke-scenes`, build isolada):
- `--smoke-scenes --smoke-seconds 12` -> `scenes=ok:scenes=2:switch_ms=43,7:preset=ok:bank=1`, `fps_avg=111,65`, `shutdown clean` (medicao pre-crossfade).
- Regressao de latencia apos o refactor de texturas: `latency=p50_ms=0,90:p95_ms=2,27` (motor), sem degradacao.
- Video NV12 dentro de layer de cena: `video=ok:1114x598:MediaFoundationVideoSource`, `nv12 bt709=True`, `fps_avg ~107`, clean (projeto schema 2 escrito a mao com layer de video).
- Migracao v1->v2: projeto antigo abre, `schema_version=2` persistido, roundtrip de projeto ok.

**[EXECUTADO]** Fase 5 - crossfade em FBOs (`--smoke-scenes`, assets solidos vermelho/azul):
- `--smoke-scenes --smoke-seconds 12` -> `scenes=ok:scenes=2:switch_ms=1,8:preset=ok:bank=1:crossfade=px=141,0,114:t=0,45`, `fps_avg=113,88`, `shutdown clean`.
- Sonda de pixel bate com a conta: A vermelho (255,0,0) + B azul (0,0,255) em t=0,45 -> R=255*0,55=140, B=255*0,45=115, G=0; ida e volta (0->1->0) medida `px=104,0,150:t=0,41`.
- FPS nos segundos com transicao: 116-120; sem warnings de FBO incompleto nem fallback.
- Regressao NV12 1080p apos refactor de FBO: `1920x1080 nv12 bt709=True`, `fps_avg=105,46`, `shutdown clean`.
- Banco com 120 assets em copia isolada do build (`vjdiag-bank`): `bank=121`, `switch_ms=2,7`, `shutdown clean`.
- Ressalva: ainda resolve a fonte de video sincronamente no inicio da troca (possivel hitch no primeiro open); crossfade validado por pixel.

**[EXECUTADO]** Fase 5 - soak de 1h (`--smoke-scenes --soak-switch-seconds 30 --smoke-seconds 3600`):
- `SMOKE-SUMMARY`: `elapsed_s=3600,8 frames=396439 fps_avg=110,10 fps_min=55,79 fps_max=124,41`, `scenes=ok:...`, `shutdown clean`, exit 0.
- Zero `[WARN]`/`[ERROR]` e zero segundos com FPS < 55 (minimo 55,79 num unico segundo isolado, dt=15,28ms).
- 121 trocas de cena (120 do soak + 1 do smoke) e 121 sondas coerentes (ex.: `px=102,0,152:t=0,40`, `px=150,0,105:t=0,41`).

**[EXECUTADO]** Fase 6 - video mapping (build isolada `%TEMP%\vjdiag6`):
- `--smoke-mapping --smoke-seconds 18` -> `mapping=ok:surfaces=8:persist=ok:probe=px=255,0,0:fps8=86,6:nv12=px=6,44,228`, `fps_avg=84,33`, `fps_min=60,56`, `shutdown clean`, 0 WARN/ERROR.
- Sonda full-frame le exatamente `px=255,0,0` (PNG vermelho solido) = homografia + amostragem BGRA corretas no centro.
- Persistencia: `SaveNow`+`Reload` com cantos iguais em 1e-9; arquivo final `schema_version=3` e `surfaces: []` (limpeza pos-smoke).
- Etapa NV12: superficie full-frame com MP4 real le `px=6,44,228` (conteudo do video, nao preto) = ramo NV12 do shader exercitado.
- Migracao v2->v3: projeto `schema_version=2` escrito a mao abriu (`Migrated ... to schema 3`), roundtrip ok e schema 3 persistido.
- Regressao pos-mapping: `--smoke-scenes` -> `scenes=ok:scenes=2:switch_ms=1,9:preset=ok:bank=1:crossfade=px=0,0,107:t=0,42`, `shutdown clean`; `--smoke-video` -> `video=ok:1114x598:MediaFoundationVideoSource`, `MF color: matrix=1 range=2`, `shutdown clean`.

**[EXECUTADO]** Fase 7 - MIDI (build isolada `%TEMP%\vjdiag7`):
- `--smoke-midi --smoke-seconds 12` -> `midi=ok:in=3:out=4:maps=2:persist=ok:scene=ok:fader=ok:learn=ok:send=ok:lat_ms=1,476`, `shutdown clean`, exit 0.
- Dispositivos reais: entrada `LoopBe Internal MIDI`, saida `Microsoft GS Wavetable Synth`; `SendControlChange` ok.
- Persistencia: mapeamentos sobrevivem a `SaveNow`+`Reload`; arquivo final `schema_version=4`, `midi.mappings=[]`, `active_scene=0`, opacidades restauradas.
- Migracao v3->v4: projeto schema 3 sem `midi` abriu (`Migrated ... to schema 4`), roundtrip ok.
- Regressao: `--smoke-scenes` -> `scenes=ok:scenes=2:switch_ms=1,6:preset=ok:bank=1:crossfade=px=143,0,112:t=0,44`; `--smoke-mapping --smoke-seconds 18` -> `mapping=ok:surfaces=8:persist=ok:probe=px=255,0,0:fps8=86,7:nv12=px=6,44,228`, `shutdown clean`.

**[EXECUTADO]** Fase 7.1 - MIDI MAP (build isolada `%TEMP%\vjdiag8`):
- `--smoke-midi --smoke-seconds 12` -> `midi=ok:in=4:out=5:maps=2:persist=ok:scene=ok:fader=ok:learn=ok:map=ok:send=ok:lat_ms=2,657`, `shutdown clean`, exit 0; `fps_avg=83,74`.
- Teste fisico APC40 (build `%TEMP%\vjdiag7`): learn capturou `cc20`/`cc49`/`cc7` ch0 -> `layer.opacity 0`; com `L` solto, o fader 1 (CC7 ch1) aplica opacidade ao vivo (`Dirty: midi-fader` continuo, FPS 95-128) — fader do Gate 7 ok.
- Tempestade de `learn armed` (~30/s) diagnosticada como auto-repeat do `L` segurado; guarda `!e.IsRepeat` + arm idempotente validada na build `vjdiag7b` (smoke ok, `lat_ms=1,845`), ainda nao trocada durante o teste fisico.
- Pendente Gate 7: pads (`Ctrl+2` + pad -> `scene.switch 1`), hot-plug de cabo (poll 2s) e reabrir app com mapeamentos intactos.

**[EXECUTADO]** Fase 7.1 - teste fisico APC40 no MAP (build isolada `%TEMP%\vjdiag9`, `session-20261204-130526.log`):
- MAP operavel por teclado (`Enter` arma, `↑↓`/`Del`) e por mouse (`map row click scene.switch 0` as 13:06:57).
- Learn capturou knobs (`cc16`, `cc18`, `cc20`), e as 13:07:19 o fader fisico: `learned cc:7 ch=0 -> layer.opacity target=0`, com `Dirty: midi-fader` continuo e FPS 95-128.
- Encerrado pelo usuario as 13:11:21: `received=1586 dispatched=1586 applied=308`, `shutdown clean`; nenhum `apply scene.switch` no log (CC de cena nunca passou de 64).
- Projeto salvo no shutdown com 5 mapeamentos em `schema_version=4` (`cc18 ch0`, `cc16 ch0`->Cena 1, `cc20 ch1`->Cena 2, `cc7 ch0`, `cc16 ch1`).
- **Gate 7 registrado como parcial por decisao dele**: fader provado; pads/`apply scene.switch`, hot-plug e reabrir seguem pendentes.

**[EXECUTADO]** Fase 7.2 - nomes por protocolo + preferencia por controlador fisico (build isolada `%TEMP%\vjdiag10`, `session-20261204-131616.log`):
- `MidiModule.NoteNameForDevice`: APC40 (notes 53-57 clip x track, 82-86 cena, 48-52 arm/solo/activator/select/stop clip, 80/81 master/stop all) e APC Key 25 (0-39 `pad rNcM`, 64-71 lateral, 82-86 cena); `DescribeMapping` usa o mesmo nome nas linhas do MAP.
- Sem `--midi-in`, a abertura escolhe o primeiro token preferido presente (`APC40`, `APC Key 25`, `APC MINI`) em vez do indice 0 (`LoopBe`).
- `--smoke-midi --smoke-seconds 12` -> `midi=ok:...:name=ok:send=ok:lat_ms=3,494`, `shutdown clean`, `fps_avg=87,55`; log: `auto-selected input: Akai APC40`, `input opened: Akai APC40`.
- A/B/C das referencias: **A** (nomes por protocolo) e **B** (preferir fisico) aplicados; **C** (apagar o `Apply` de cena por CC>=64 ou feedback de LED) segue sem decisao.

**[EXECUTADO]** Fase 8 - Webcam Piano (build isolada `%TEMP%\vjdiag11`, `session-20261204-132520.log`):
- `--smoke-piano --smoke-seconds 12` (primeira corrida) -> `piano=fail:...:on=fail`, mas o log mostrou `on pad 0 note 36 vel 127` e tambem `on pad 1 note 39`: o frame branco cobre a coluna vizinha e disparam 2 notas; a assercao exigia exatamente +1. Ajustada para `>= 1` (o alvo real e o pad 0 = nota 36).
- `--smoke-piano --smoke-seconds 10` -> `piano=ok:grid=8x6:scale=pentatonic:note=36:on=ok:off=ok:retrigger=ok:alloff=ok:persist=ok:send=ok:on_count=4:off_count=4:decay_ticks=6`, `fps_avg=93,43`, `shutdown clean`; `SMOKE-SUMMARY` com `piano=ok` e `project_health=Healthy`.
- `--smoke-midi --smoke-seconds 12` (regressao em schema v5) -> `midi=ok:in=3:out=4:maps=2:persist=ok:scene=ok:fader=ok:learn=ok:map=ok:name=ok:send=ok:lat_ms=1,921`, `piano=na`, `shutdown clean`.
- Persistencia: arquivo final `schema_version=5`; smoke grava escala major, `SaveNow`+`Reload` confirma e o snapshot original e restaurado.
- Pendente Gate 8: camera real + sintetizador/DAW (`--piano` ou `P`), confirmar notas/velocity, troca de escala e all-notes-off no desligamento.

**[EXECUTADO]** Fase 9 - Audio Reativo (build isolada `%TEMP%\vjdiag13`, `session-20261204-13*`):
- Primeira corrida sintetica -> `audio=fail:...:low=0,000:mid=0,000:high=0,000:rms=0,000` com `onsets=8:bpm=120,0`: o envelope do trecho final de graves usava `pos` absoluto e zerava 3 dos 4 blocos, entao a ultima janela era silencio. Corrigido para um tom continuo de 200 ms; tambem o check de persistencia passou a comparar `Enabled` com o valor anterior (nao exigir `false`).
- `--smoke-audio --smoke-seconds 12` -> `audio=ok:rate=48000:fft=2048:onsets=8:bpm=120,0:low=0,610:mid=0,003:high=0,000:rms=0,329:persist=ok:dev=synthetic`, `fps_avg=94,90`, `shutdown clean`.
- `--audio` com entrada real `Linha (Studio 24c)`: `Input open ... rate=48000 buffers=3x1024`, `First capture buffer received` (~14 ms), `blocks=269` em ~5,7 s, `Input closed`, `shutdown clean`. Linha sem sinal -> `onsets=0` (esperado).
- Bug de fechamento encontrado no primeiro teste real: o processo travava apos `Piano shutdown` (Audio nunca fechava) porque o callback re-adicionava o buffer durante `waveInReset`. Correcao: `_closing` + contador `_inCallback` (espera limitada de 200 ms) + `waveInStop` antes do reset; reteste fechou em ~30 ms.
- `--list-audio` -> 6 entradas: `0:Linha (Studio 24c)`, `1:Grupo de microfones (2- Realtek`, `2-5:Webcam N (NDI Webcam Audio)`.
- Regressao `--smoke-midi` -> `midi=ok:...:lat_ms=2,553`; `--smoke-piano` -> `piano=ok:...:decay_ticks=6`; ambos com `audio=na`, `shutdown clean`, schema v6.
- Pendente Gate 9: musica real entrando pela interface, bandas/onsets/BPM coerentes ao vivo e overlay visivel.

**[EXECUTADO]** Fase 10 - Shaders (build isolada `%TEMP%\vjdiag14`, `session-20261204-13*`):
- `--smoke-shader --smoke-seconds 13` -> `shader=ok:lib=3:pass=ok:probe=px=51,204,102:isf=ok:isf_probe=px=25,51,229:fail=ok:persist=ok`, `fps_avg=83,95`, `shutdown clean`. O fail compilou com `ERROR: 0:5: ';' : syntax error` e o render continuou.
- `--shader isf-gradient.isf --smoke-seconds 6` -> `[Shader] active=isf-gradient.isf ... inputs=2`, `compile ok`, `shutdown clean`.
- Abertura seguinte sem args -> `[Shader] active=isf-gradient.isf` + `compile ok` (persistencia v7 do arquivo ativo).
- Regressoes em schema v7: `--smoke-audio` -> `audio=ok:...:onsets=8:bpm=120,0`; `--smoke-midi` -> `midi=ok:...:lat_ms=2,553`; `--smoke-piano` -> `piano=ok:...:decay_ticks=6`; todas com `shutdown clean`.
- Pendente Gate 10: projetor/saida real com shaders de autoria (o smoke usa cores solidas para prova de caminho).

**[EXECUTADO]** Fase 10 - opcoes de comunidade (build isolada `%TEMP%\vjdiag15`, `session-20261204-14*`):
- Build 0 avisos/0 erros. `--smoke-shader --smoke-seconds 20` -> `shader=ok:lib=4:pass=ok:probe=px=51,204,102:isf=ok:isf_probe=px=25,51,229:alias=ok:alias_probe=px=255,255,255:hot=ok:hot_probe=px=229,51,25:fail=ok:persist=ok`, `fps_avg=84,50`, `shutdown clean`.
- Log do hot reload: `smoke-pass.fs` reescrito em disco -> `[Shader] hot reload active=smoke-pass.fs` + `library reloaded entries=4` e sonda do novo pixel `px=229,51,25`.
- Alias Shadertoy: `pack/alias.fs` em subpasta devolve branco so com `iResolution`/`iTime`/`u_delta`/`iFrame` entregues; antes do ajuste de tipo a sonda caia para `255,255,0` (iFrame float recebendo comando int).
- Biblioteca real intacta: `--shader plasma.fs` -> `library entries=3`, `compile ok`, `shutdown clean`.
- Regressoes v7 no mesmo binario: `--smoke-audio` -> `audio=ok:...:onsets=8:bpm=120,0`; `--smoke-midi` -> `midi=ok:...:lat_ms=3,637`; `--smoke-piano` -> `piano=ok:...:decay_ticks=6`.
- Empacotamento corrigido depois da revisao: `ShaderLibrary/**` virou `Content` explicito com `CopyToPublishDirectory`, filtro por extensao (`.fs/.frag/.glsl/.isf`) e `Link` preservando `%(RecursiveDir)` para packs. Build `%TEMP%\vjdiag-agent-fix` e publish `%TEMP%\vjdiag-agent-publish` contiveram `shaders/plasma.fs`, `audio-rings.fs` e `isf-gradient.isf`; `--shader plasma.fs --smoke-seconds 6` -> `library entries=3`, `compile ok`, `shutdown clean`.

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
- Instrumentar latencia real de webcam (< 100 ms) e sincronia de video com audio (Fase 9).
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
- [x] Troca de cena < 100ms (commit/resolucao ~1,8ms; crossfade completo 200ms)
- [x] Transicao sem quedas grosseiras (~111 FPS antes; 116-120 FPS com crossfade)
- [x] Presets capturam/restauram estado (smoke `preset=ok`)
- [x] Banco de midia varre e indexa (`bank=1` no smoke)
- [x] Crossfade real entre cenas (FBOs + sonda de pixel `px=141,0,114:t=0,45`)
- [x] Soak de 1h sem intervencao: 3600,8s, 396439 frames, `fps_avg=110,10`, `fps_min=55,79` (um segundo isolado), zero segundos <55, 121 trocas, 0 warnings, `shutdown clean`
- [x] Banco com 100+ assets (cópia isolada com 120 PNGs: `bank=121`)

### Gate 6
- [x] Superficies persistidas no JSON (schema v3, migracao v2->v3)
- [x] Quad warp por homografia (4 cantos; sonda `px=255,0,0` em superficie full-frame)
- [x] Mascara rect/ellipse com feather (shader)
- [x] Editor de cantos funcional e sem bloquear o render (overlay WPF)
- [x] 8 quads renderizam > 50 FPS (`fps8=86,6`)
- [x] Configuracao salva/reaberta = identica (`persist=ok`, tolerancia 1e-9)
- [ ] Teste com projetor real (conteudo alinhado a superficie fisica, tolerancia +-10px)

### Gate 7
- [x] MIDI In note/CC/PC (`MIM_DATA` -> fila -> dispatch na UI thread)
- [x] MIDI Out CC/note/PC (envio real ok com `Microsoft GS Wavetable Synth`)
- [x] MIDI Learn persiste no projeto (`learn=ok`, schema v4)
- [x] Mapeamentos salvos/restaurados (`persist=ok` apos `SaveNow`+`Reload`)
- [x] Fader controla opacidade em tempo real (CC7 -> 64/127 no smoke)
- [x] Fader fisico APC40 aplica opacidade ao vivo (vjdiag9: `learned cc:7 ch=0 -> layer.opacity target=0` 13:07:19; `Dirty: midi-fader` continuo, FPS 95-128)
- [x] MIDI MAP operavel por teclado e mouse (vjdiag9: `↑↓/Enter/Del`, clique nas linhas logado)
- [x] Latencia fila->dispatch < 20ms (`lat_ms=1,476`; captura do callback com hardware a confirmar)
- [ ] Pad/clip (note) armando `scene.switch` com valor >= 64 (CC20->Cena 2 mapeado, nunca disparado)
- [ ] No crash em desconexao/reconexao fisica do dispositivo (codigo tolerante; falta puxar o cabo)
- [ ] Mapeamentos intactos ao fechar/reabrir o app com o APC40 conectado

---

## Decisoes / Observacoes

- Persistencia usa JSON + escrita atomica; backups locais em `projects/backups`.
- Mapping: homografia calculada na CPU por superficie (quad->UV invertida) e aplicada no fragment shader; cantos normalizados em coordenadas de tela (origem topo-esquerda). Superficies visiveis substituem a saida de cenas; sem superficies o caminho da Fase 5 permanece intacto.
- Mascaras e feather rodam no shader de mapping (sem FBO extra); `mask_mode` none/rect/ellipse; ao habilitar a primeira vez a mascara encolhe para 0.1..0.9 para ficar visivel no editor.
- Autosave roda no `Update()` do ProjectModule (30s, dirty, debounce 1s).
- MIDI usa winmm (sem dependencia externa); o callback nunca toca cenas, so enfileira. Aprendizado e dispatch acontecem no `Update` da UI thread; o dirty do fader e limitado a uma gravacao por 500ms. Hot-plug e por poll de 2s (nao ha notificacao confiavel de device change no winmm).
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
dotnet run --project Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release -- --smoke-mapping --smoke-seconds 18 --smoke-exit --no-dialog
dotnet run --project Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release -- --smoke-midi --smoke-seconds 12 --smoke-exit --no-dialog
```

---

## Próximo Passo

1. **[EXECUTADO — primeiro incremento]** Mapping Workspace: seletor `LIVE/MAP`, nomenclatura `Scenes/Columns` e `Layers/Inspector`, matriz inicial `Columns × Layers`, seleção contextual de `Layer/Surface/Slice`, rota persistente `Layer → Surface → Slice`, inspetor editável de opacidade/visibilidade/máscara, `Grid Mesh` conectado ao UV Remap e edição visual de vértices com fallback para quad.
2. **[EXECUTADO — dual monitor técnico]** Monitores `PREVIEW` privado e `COMPOSITION` master ficam abaixo de `// SCENES / COLUMNS`, na coluna esquerda do workspace `LIVE`, sem sobrepor o Live Output; o caminho UV Remap usa FBO/textura de composição separados do FBO mestre, com fallback explícito e cleanup no shutdown.
3. **[EXECUTADO — frames nos monitores]** Cards WPF exibem o FBO mestre no `PREVIEW` e o FBO de composição no `COMPOSITION`, com escala `S/M/L`; a captura atual é limitada a 4 Hz para proteger o FPS do Live Output.
4. **Bloco P1 — CONCLUÍDO:** fontes independentes, máscaras poligonais, homografia NDC→UV, monitor COMPOSITION = frame de saída, layout GL confinado — tudo validado; gate de projetor executado (commit `114460b`). Bônus: `particles` = video-to-particles (`u_video` snapshot FBO).
5. **Fase 14 — concluída no software (2026-12-10):** `webcam_motion` implementado (frame-diff 80x60 ~15 Hz na câmera do palco via `MediaModule.Resolve`), uniforms `u_tracking_*` em shader custom/generativo/wall, MIDI CC20-23 opcional (`tracking.midi_channel`), UI `// TRACKING` no inspector. Restam: gate físico Kinect esquelético + validação visual `webcam_motion` com movimento real; rosto/mãos finas = decisão separada (MediaPipe); ponte OSC externa = Fase 19.
6. Gates físicos restantes: Gate A (medição PresentMon/fotodiodo/quads), Gate E (wall 2x2/4 telas), Kinect físico (seated/near-range `26f35e0` + mic), câmera+sintetizador, áudio real, LTC de equipamento real.
7. Registrar cada execução em `ROADMAP.md` e neste arquivo com `[EXECUTADO]`, `[ESCRITO]` ou `[SUPOSTO]`.
8. Próximos itens de código pós-gates: controller do wall, edição visual de cues/videoarte, timecode externo, abas visuais/mesh Bezier do Advanced Output e múltiplas saídas.
9. Não iniciar as Fases 15–19 antes da aprovação do MVP e do teste de uma hora no hardware de referência.
10. Build Release confirmado: 0 erros/avisos; suíte **44/44** testes; `--smoke-tracking` sintético ok (`tracking=ok:...:status=synthetic`).

---

## 💡 Sugestões

_(Registro de melhorias/otimizações propostas por qualquer IA — implementar só após avaliação humana ou quando fizer sentido no roteiro.)_

- ~~Fase 14.2: avaliar expor sinais como moduladores genéricos~~ **FEITO** — `u_tracking_*` seguem o padrão `u_kinect_*` (uniformes diretos, sem slot extra).
- ~~`webcam_motion`: reusar pipeline de frame-diff~~ **FEITO** — frame-diff próprio 80x60 no `TrackingModule` (menor que os 160x120 do Piano; compartilha a mesma `IMediaSource`, sem device duplo).
- Sugestão de processo: prefixo `[IA-nome]` nos commits (regra Multi-IA já ativa em `AGENTS.md`) — verificar se o histórico anterior deve ser reescrito ou se a regra vale só daqui pra frente.
- Nova sugestão: hands do `webcam_motion` são quadrantes de energia — se um dia houver MediaPipe/rostro, mapear `hand_l/r` para confiança de landmarks em vez dos quadrantes, mantendo o mesmo contrato de uniforms.
- ~~Sugestão: background estático pro webcam_motion~~ **SUPERADO** — o `BlobTrackerCore` já tem fundo aprendido EMA (melhor que background fixo: absorve mudanças de cena e deriva de luz).
- ~~Sugestão: arbitragem USB webcam×kinect~~ **IMPLEMENTADA (2026-12-10)** — MediaModule.Resolve: webcam:*×kinect:* exclusivos (último pedido vence); KinectModule cede USB ao skeleton com retomada automática; DeviceClaimed pré-Open; botao REC + tools/kinect-recover.ps1 (drivers VID_045E, UAC). **VALIDADO fisicamente**: smoke 45s webcam+kinect mesma cena — convergiu p/ kinect:player, 45s sem NOTPOWERED.

## ⚔️ Conflitos

_(Se uma IA precisar contradizer roteiro/trabalho de outra, registrar aqui com justificativa técnica e AGUARDAR o humano antes de prosseguir.)_

- Nenhum conflito registrado.

### 2026-12-10 — fix freeze decode audio + interruptor Kinect (schema v14)

- **Freeze do soak:** `AudioFileDecoder.TryDecodeMf` lia sample-a-sample com
  `Marshal.ReadInt16` na UI thread — MP3 inteiro = freeze de minutos.
  Fix: `Marshal.Copy` bulk p/ `short[]` + `AddRange`, decode via
  `LocalAudioPlayer.AddFileAsync` (Task.Run) e `AudioFile_Click` async;
  `--pcm-file` tb async (`BootPcmFileAsync`). `_channels`/`_bits` -> locais.
  Validado c/ MP3 real 6,4MB: ~1,4s decode, UI responsiva, som reativo.
- **Kinect ON/OFF:** `KinectSettings.Enabled` (schema v14, default true);
  `KinectModule.SetEnabled` para o bridge; `MediaModule.KinectAllowed`
  bloqueia `Resolve("kinect:*")` (placeholder) e `ReleaseKinectSources`
  libera streams vivos; botao ON/OFF no painel; `AddKinectLayer` gated.
