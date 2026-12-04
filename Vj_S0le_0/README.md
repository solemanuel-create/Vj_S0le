# Vj_S0le_0

**Plataforma audiovisual modular profissional para VJ, videoarte, videodanca, performance, instalacoes interativas, iluminacao cenica, Video Mapping e cinema ao vivo.**

**Status atual:** Fase 7 (MIDI) implementada e validada por smoke local; Fases 1-6 validadas (Gates 3/4/6 dependem de hardware fisico: projetor, webcam, teclado MIDI).  
**Stack:** C# / .NET 9.0 / WPF / SharpGL 3.1.1 / OpenGL 4.5+ / Windows 11 / GPL-3.0.

## Estado por fase (roteiro)

| Fase | Nome | Status | Evidencia |
|---|---|---:|---|
| 0 | Fundacao | Concluida (base) | Build Release OK, docs base, `.gitignore`, `LICENSE`, SharpGL fixado em 3.1.1 |
| 1 | Motor Basico | Concluida (smoke local) | WPF+OpenGL, loop manual, IModule/ModuleManager, logs, falha simulada isolada, 10x open/close OK |
| 2 | Projetos | Concluida (smoke local) | `ProjectDocument` JSON schema v1, save/load atomico, backup rotativo, autosave 30s, recovery, roundtrip smoke |
| 3 | Midia/Codecs | Smoke ok (fisico pendente) | PNG/JPG/BMP, textura GL, webcam MediaCapture, video por **MF SourceReader + NV12 na GPU** (fallback WPF); Gate 1080p medido a ~91 FPS |
| 4 | Saidas | Smoke ok (fisico pendente) | Preview/fullscreen/segunda tela, hot-plug com fallback, `F11`, latencia GPU p95 ~2,2ms |
| 5 | Performance VJ | Concluida | Cenas com layers, crossfade em FBOs (sonda de pixel), presets, banco; soak 1h `fps_avg=110,10` |
| 6 | Video Mapping | Smoke ok (fisico pendente) | Schema v3, homografia, mascaras rect/ellipse, editor `M`; 8 quads a 86,6 FPS |
| 7 | MIDI | Smoke ok (fisico pendente) | winmm in/out, learn, mapeamentos no schema v4, hot-plug; smoke com latencia fila->dispatch ~1,5ms |

## Fase 1 - base estavel

- Janela WPF com viewport OpenGL via `SharpGL.WPF.OpenGLControl` (`RenderContextType=FBO`, `RenderTrigger=Manual`).
- Loop de render em `CompositionTarget.Rendering` chamando `GlControl.DoRender()` (corrige gargalo do `DispatcherTimer` interno do SharpGL).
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

## Fase 3 - Midia/Codecs (em andamento)

- `ImageMediaSource`: PNG/JPG/JPEG/BMP -> BGRA via WPF BitmapDecoder.
- `RenderModule`: upload de textura GL e quad aspect-fit no viewport.
- `WebcamMediaSource`: Windows MediaCapture/FrameReader (BGRA8) + retry 5s em falha.
- `MediaFoundationVideoSource`: MP4/MOV/AVI via **MF SourceReader**, negocia **NV12** e envia os planos Y/UV como duas texturas GL; um shader GLSL converte YUV->RGB na GPU (BT.601/BT.709 e range limitado/full detectados no media type). Se o shader nao compilar ou o arquivo nao aceitar NV12, cai para RGB32; `VideoMediaSource` (WPF MediaPlayer + RenderTargetBitmap) continua como fallback final.
- Cores verificadas com um video de quadrantes: vermelho/verde/azul/amarelo saem `#FE0000 / #00FF00 / #0000FF / #FFFF00` no framebuffer. Arquivos sem tag de cor usam BT.601+limited por padrao (caso do MPEG-4), e arquivos taggeados como BT.709 sao respeitados.
- Midia ausente/nao suportada -> `MissingMediaSource` (placeholder, sem crash).
- Smokes nao bloqueiam mais a UI: o timer de smoke usa prioridade Normal e os checks de video/webcam/midia sao feitos em pool no tick. Antes disso o smoke esperava ~50s e derrubava o FPS medido.
- `--media-file <caminho>` / `--media=<caminho>` abre um video especifico para teste (senao usa o sample padrao).
- Escolha de camera: `--webcam 0` (indice), `--webcam EOS` (trecho do nome) ou `--webcam default`. `--list-cameras` lista tudo que o Windows enxerga, na ordem dos indices.
- Diagnostico por frame no log: `mf_ms <leitura>/<copia>`, `up_ms <upload>` e `MF color: matrix=... range=...`.

### Video 1080p - diagnostico medido (Intel UHD, OpenGL 4.6)

| Backend | 1080p | FPS medio | Leitura do frame |
|---|---|---|---|
| WPF/RTB (antigo) | 1080p | ~38-45 | copia CPU do bitmap |
| MF RGB32 | 1920x1080 | ~33 | ~20 ms (conversao YUV->RGB em CPU) |
| MF NV12 + shader (atual) | 1920x1080 | **~91** | ~2-3 ms (decode + copia dos planos) |

Conclusao: o decode ja era rapido; o custo era a conversao de cor em CPU. Com NV12 e conversao na GPU o video 1080p roda em ~91 FPS contra ~100 FPS do motor vazio, queda de ~8% (dentro do gate de 10%).

### Teste visual em segunda tela

O app aceita `--screen <indice>` (0 = primeiro monitor, 1 = segundo). Exemplo:

```powershell
dotnet run --project Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release -- --smoke-seconds 20 --smoke-media --screen 1 --no-dialog
```

Para testar um video especifico ja decodificando no monitor 1:

```powershell
dotnet run --project Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release -- --smoke-seconds 30 --smoke-video --media-file "C:\caminho\video.mp4" --screen 1 --no-dialog
```

Sem `--smoke-exit`, a janela permanece aberta no monitor escolhido para inspecao visual; use `--smoke-exit` para smoke automatico.

## Fase 4 - Saidas (em andamento)

- `OutputModule` cuida de onde a janela aparece: **preview** (monitor principal, com borda e controles) e **saida fullscreen** (segunda tela/projetor, sem HUD e sem botoes).
- Na saida fullscreen o HUD de FPS e os botoes somem automaticamente, deixando so a imagem.
- `F11` alterna fullscreen/preview; `--screen 1 --fullscreen` ja abre direto no projetor.
- `SystemEvents.DisplaySettingsChanged` reaplica o destino quando muda resolucao; se a tela pedida sumir, volta para a primaria sem crash.
- Smoke automatico: `--smoke-output` testa preview -> segunda tela -> tela inexistente (fallback) -> preview.
- `--smoke-latency` mede a latencia do pipeline GPU por frame (`glFinish`, p50/p95 no `SMOKE-SUMMARY`). Atencao: mede submit->GPU, **nao** inclui composicao/present/scanout, entao nao substitui a medicao fisica de exibicao.

```powershell
# lista as telas detectadas
dotnet "$out\Vj_S0le_0.dll" --smoke-seconds 6 --smoke-output --smoke-exit --no-dialog

# abre no projetor (segunda tela) em fullscreen
dotnet "$out\Vj_S0le_0.dll" --screen 1 --fullscreen --no-dialog

# mede latencia do pipeline GPU (motor puro e com video)
dotnet "$out\Vj_S0le_0.dll" --smoke-latency --smoke-seconds 10 --smoke-exit --no-dialog
dotnet "$out\Vj_S0le_0.dll" --media-file <video.mp4> --smoke-latency --smoke-seconds 15 --smoke-exit --no-dialog
```

Resultado medido nesta maquina (2 monitores): `output=ok:screens=2:preview={0,0,1920x1032};second=\\.\DISPLAY5:{-1920,0,1920x1080};fallback=\\.\DISPLAY1` e `shutdown clean`.

Latencia GPU medida: motor puro `p50=0,81ms p95=2,17ms` (1030 amostras); com video NV12 `p50=0,89ms p95=2,24ms` (1659 amostras), `shutdown clean` nos dois.

## Fase 5 - Cenas, Presets e Banco de Midia (concluida)

- Projeto agora em **schema v2**: cada cena tem camadas (`media_uri`, `opacity`, `visible`), mais `presets` e `media_bank`. Projetos v1 migram automaticamente.
- `SceneModule` controla a cena ativa: troca com **crossfade** (0,20s, duas FBOs: cena de saida e de entrada renderizadas separadas e misturadas por alpha), presets (capturar/aplicar) e varredura do banco de midia.
- Teclas `1`-`9` trocam de cena durante o playback; camadas sao desenhadas de tras para frente com opacidade.
- Cena sem camadas cai no comportamento anterior (midia primaria).
- Banco: arquivos de `media/bank` (recursivo) viram entradas em `media_bank`.

```powershell
# valida troca de cena (<100ms), preset e banco
dotnet "$out\Vj_S0le_0.dll" --smoke-scenes --smoke-seconds 10 --smoke-exit --no-dialog
```

Resultado medido: `scenes=ok:scenes=2:switch_ms=1,8:preset=ok:bank=1`, `fps_avg=111,65`, `shutdown clean`. A sonda de pixel no meio do crossfade confirma a mistura: cena A vermelho + cena B azul em `t=0,45` le `px=141,0,114` (R/B proporcionais a `1-t`/`t`, G=0). Cena com camada de video NV12 tambem validada (`nv12 bt709=True`, ~107 FPS); regressao NV12 1080p `fps_avg=105,46`.

Para soak: `--smoke-scenes --soak-switch-seconds 30 --smoke-seconds 3600` alterna as cenas durante a corrida e mede FPS de transicao.

Soak medido (1h): `elapsed_s=3600,8`, 396439 frames, `fps_avg=110,10`, `fps_min=55,79` (um unico segundo isolado; nenhum segundo <55), 121 trocas, 0 warnings, `shutdown clean`.

## Fase 6 - Video Mapping (em andamento; validacao fisica pendente)

- Projeto em **schema v3**: lista `surfaces`, cada uma com `media_uri`, `opacity`, `visible`, quatro cantos normalizados (TL/TR/BR/BL) e mascara (`mask_mode` none/rect/ellipse + retangulo + feather). Projetos v2 migram automaticamente.
- Renderer desenha cada superficie como um quad de tela e aplica a **homografia inversa** no fragment shader (GLSL 1.20), entao a midia adere exatamente aos quatro cantos (corner pin). Aceita textura BGRA e video NV12 (mesma matriz BT.601/709 do caminho normal).
- Quando existem superficies visiveis, o mapping substitui a saida de cenas; sem superficies, tudo segue como na Fase 5.
- Editor visual: `M` entra/sai; arrastar os quatro handles ajusta os cantos; `1`-`8` seleciona a superficie; `A` adiciona uma com a midia da cena ativa; `Del` remove; `K` alterna a mascara; `Esc` sai. O editor e um overlay WPF e nao bloqueia o loop de render.

```powershell
# sonda de pixel (superficie full-frame vermelha), 8 superficies e persistencia
dotnet "$out\Vj_S0le_0.dll" --smoke-mapping --smoke-seconds 18 --smoke-exit --no-dialog
```

Medido nesta maquina: `mapping=ok:surfaces=8:persist=ok:probe=px=255,0,0:fps8=86,6:nv12=px=6,44,228`, `fps_avg=84,33`, `shutdown clean`, zero warnings. A troca de canto e persistida em JSON e comparada apos `SaveNow`+`Reload` (igualdade exata); o ramo NV12 do shader de mapping foi exercitado com um MP4 real.

## Fase 7 - MIDI (smoke local ok; teclado fisico pendente)

- Projeto em **schema v4**: `midi.input_device`, `midi.output_device` e `midi.mappings` (id, controle cc/note/pc, numero, canal, acao `scene.switch`/`layer.opacity`, alvo). Projetos v3 migram automaticamente.
- `MidiModule` usa **winmm** (P/Invoke): `midiInOpen` com callback que apenas enfileira (`MIM_DATA`), fila drenada no `Update` da UI thread; `midiOutShortMsg` para CC/note/program change. Hot-plug: poll de 2s por `midiInGetNumDevs`/`midiOutGetNumDevs`, reabre quando a contagem muda ou o handle cai.
- MIDI Learn: `L` arma aprendizado de opacidade da camada 0 da cena ativa; `Ctrl+1`-`Ctrl+8` arma aprendizado de troca de cena; `Esc` cancela. A proxima mensagem vira um mapeamento persistido (substitui duplicata do mesmo controle/numero/canal).
- Fader CC aplica opacidade em tempo real via `SceneModule.SetLayerOpacity` (dirty com throttle de 500ms para nao inundar o autosave).
- HUD mostra dispositivos, quantidade de mapeamentos e estado LEARN.

```powershell
# smoke MIDI: persistencia, troca de cena, fader, learn, envio de saida e latencia
dotnet "$out\Vj_S0le_0.dll" --smoke-midi --smoke-seconds 12 --smoke-exit --no-dialog
```

Medido nesta maquina: `midi=ok:in=3:out=4:maps=2:persist=ok:scene=ok:fader=ok:learn=ok:send=ok:lat_ms=1,476`, `shutdown clean`. O smoke injeta as mensagens na mesma fila que o callback usa (o teclado/pad fisico continua sendo o gate). Dispositivos reais detectados: `LoopBe Internal MIDI` (entrada) e `Microsoft GS Wavetable Synth` (saida).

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
| [openwave-studio/openvj](https://github.com/openwave-studio/openvj) | Rust, wgpu/Slint, open source | VJ mixer em GPU; FFmpeg para formatos gerais e textures comprimidas (DXV/HAP) para evitar decode CPU |
| [Unreal Engine VisualEffectGraph-Samples](https://github.com/Unity-Technologies/VisualEffectGraph-Samples) | C++/engine, amostras | Referencia de pipeline GPU/efeitos em tempo real |
| [VJ UNION - open source projects](https://vjun.io/vdmo/the-vj-creative-coders-treasure-map-50-incredible-open-source-visual-projects-on-github-581a) | Curadoria | Panorama de comunidade VJ (Spout/Syphon, NDI, ISF, live coding) |

## Documentacao

- [ROADMAP.md](./ROADMAP.md) - fases e gates
- [PHASE1_PLAN.md](./PHASE1_PLAN.md) - plano Fase 1
- [ARCHITECTURE.md](./ARCHITECTURE.md) - arquitetura/modulos
- [DECISIONS.md](./DECISIONS.md) - ADRs
- [AI_HANDOFF.md](./AI_HANDOFF.md) - continuidade entre sessoes
- [CHANGELOG.md](./CHANGELOG.md) - historico
