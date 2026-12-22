# CHANGELOG.md

Historico de mudancas no formato Keep a Changelog.

## [Unreleased]

### Added

- **Fase 23 — shader `.fs` da biblioteca como efeito de layer (`fs:`, modelo FF_EFFECT/Resolume) (`[IA-devin]`, 2026-12-22):** pendência do roadmap resolvida — efeitos de layer agora aceitam shaders da biblioteca (`.fs`/`.frag`/`.glsl`/`.isf`) como passes que **filtram a imagem acumulada** (mídia + efeitos anteriores), não só overlays generativos. **Schema:** novo "modo" `fs:<arquivo>` dentro de `LayerEffect.Mode` — sem campo novo, sem bump de `schema_version`; `LayerEffect.IsShaderMode`/`ShaderFile`/`ShaderPrefix`, `Normalize` valida prefixo case-insensitive + trim + ≤512 chars. **Render:** cadeia com ≥1 `fs:` habilitado desvia para `DrawSceneLayerFxChain` — dois FBOs ping-pong por layer (`__layerfx_<id>`/`_b`, aspecto do rect, base 1024 cap 2048); mídia desenha com `LayerData` rect-full clone (fit/cover/stretch preservados); generativos seguem sobrepondo via `DrawGenLayerClip`; cada `fs:` roda `DrawLayerFsPass` = blit do acumulado + `DrawShader` com **`u_input`/`u_input_on`** novos (sampler na unit 4, registrados em `CacheShaderUniforms`, cobertos pelo contract test). `u_alpha` = `effect.Opacity` via `_layerFxOpacity`; `blend:"add"` com save/restore de `BlendFunc`; compilação reusa `_wallShaders` via helper `EnsureShaderState` extraído do `DrawWallShader` (swap/save/restore de programa/uniforms/revision — lição `07dce4b`). Resultado compõe uma vez no rect com o alpha do caller; caminho sem `fs:` pixel-idêntico. **UI:** picker "Efeitos da camada" lista shaders da biblioteca como "fx: nome" após os generativos; `fs:` novo entra com opacidade 1. **Biblioteca:** `layer-fx.frag` ("Media Reactor" — vinheta/grão/hue reativos a áudio sobre `u_input`; `u_input_on=0` fora de cadeia degrada para generador) como consumidor de referência. **ADR:** `DECISIONS.md` 2026-12-22; pesquisa FFGL/Resolume/ping-pong em `REFERENCES.md`. **Testes:** `LayerEffectTests` +2, `LayerEffectCatalogTests` +1 — suíte **337/337** Release, build Debug/Release 0/0. **Smoke Release:** `[LayerFX] ready layer-fx.frag`, `fps_avg=30,15 render_ms_avg=1,66` com `fs:`+`noise` na layer. Pendente: validação visual do artista e medida com mídia real/fullscreen.

- **Fase 24.8 — emissores de dedo com modo selecionável: glow / orbe / portal (`[IA-devin]`, 2026-12-20):** pedido do usuário "implementar a opção de HandTracking com as esferas e não retângulos" — desta vez como **opção opt-in** (lição das fases revertidas). Novo setting `tracking.finger_mode` (`"glow"` default = comportamento validado da Fase 24, `"orb"`, `"portal"`) persistido no projeto, sanitizado no load, combo **DEDOS** no painel TRACKING, e uniform `u_finger_mode` (0/1/2) registrado/escrito no `DrawShader`. **GLSL (bloco idêntico nos 11 `.fs`):** modo 0 = glow radial original (pixel-idêntico); modo 1 = **orbe** — esfera sólida na ponta do indicador (núcleo translúcido + anel de borda com AA via `fwidth`), raio encolhe com o pinch, ESQ ciano / DIR âmbar; modo 2 = **portal** — o feed `u_video` (câmera/live) cobre a tela e o shader fica dentro das esferas das pontas dos dedos, com anel de borda; sem vídeo vivo o portal cai para orbe. `depth-fog.fs` ganhou `u_video`/`u_video_on`/`u_finger_mode` (único shader sem feed de vídeo — o binding de `u_video` já era automático ao declarar). Escopo: **só `.fs`** — generativo não declara `u_finger_*` (decisão do usuário). Referências: convenção TouchDesigner/MediaPipe de marcador de fingertip + pinch como gesto de controle (REFERENCES.md). Testes: `FingerModeContractTests` (3) + `Load_SanitizesTrackingFingerMode`. Verificado: `compile ok` ×11 shaders no hardware (GL 4.6), suíte **334/334** Debug+Release, build 0/0.

### Changed

- **Fase 23 — saneamento de estado + benchmark de FX por layer (`[IA-devin]`, 2026-12-22):** o `ROADMAP.md` marcava como pendente a "cadeia ordenável de múltiplos efeitos", mas ela já estava implementada desde 2026-12-18 (`LayerEffect[]` — até 4 efeitos/layer, ordem, escala/opacidade/blend normal|aditivo, janela "Efeitos da camada", migração do legado `gen_mode`; commits `4d5946a`/`2ffd604`, testes `LayerEffectTests`). Checkbox corrigido. **Medição de FPS com mídia+FX** (item pendente do roadmap) executada em bancada isolada (`--project`/`--data-dir` em `%TEMP%`, Release, Intel UHD GL 4.6, janela 1440×810, áudio/shader/generativo globais OFF): baseline `sample.png` `fps_avg=31,32 render_ms_avg=0,45`; mesma layer com 4 efeitos `fps_avg=31,09 render_ms_avg=2,90` — loop limitado por vsync ~32 fps, custo dos efeitos ~2,5 ms/frame dentro do budget (pico 75 ms = compile único dos programas). Resta apenas a validação visual da mistura pelo artista. Pesquisa FFGL/Resolume registrada em `REFERENCES.md` (2026-12-22) para a decisão pendente de `.fs` como efeito de layer.

- **Saneamento de diagnóstico (2026-12-22, `[IA-devin]`):** `AGENTS.md` atualizado para a contagem real de testes (**334/334** confirmado em Release); `ROADMAP.md` com data de atualização 2026-12-22; `Vj_S0le_0/.gitignore` passa a ignorar `_artifacts_test/` (resíduo de build de teste, diretório removido). Reparo de ambiente: `Vj_S0le_0/app.manifest.xml` havia sido renomeado acidentalmente — restaurado para `app.manifest` (nome trackeado), build Debug/Release volta a 0/0. Git for Windows 2.56 instalado via winget para permitir `git status` (WIP confirmado: apenas `exemplo-shader-trio-reativo.vjs0le.json` do usuário, preservado).

- **Hand tracking: frames 320×240 → 640×480 + esferas 50% maiores + sonda de detecção (`[IA-devin]`, 2026-12-20):** queixa "só reconhece uma mão / esfera maior". **(1) Resolução do frame forwarding:** `HandFwW/H` 320×240→640×480 — o detector de palma do MediaPipe trabalha em ~192×192; a 320×240 a segunda mão (menor/distante) perdia resolução e era descartada. **Nome do mmap versionado** `Local\VjSoleHandFrames_640x480` (app+sidecar) — lição do incidente anterior: `CreateOrOpen` ignorava o tamanho pedido quando um objeto stale existia → WinError 5 no sidecar. Downsample C# lê 1× por pixel fonte independente da saída (custo igual); payload ~230→900 KB. **(2) `min_tracking` 0.5→0.4** no sidecar — a segunda mão tem presença menor e era descartada em silêncio. **(3) Esfera/orbe ~50% maior:** raio base 0.034→0.052 (pinch continua encolhendo). **(4) Sonda:** sidecar loga `hands=N [labels]` a cada ~2 s — diagnóstico visível de quantas mãos o detector vê. Verificado: app+sidecar na versão nova, mmap `_640x480` com frames reais fluindo, detecção `hands=1 ['Left']` confirmada na sonda, suíte **334/334** Release, build 0/0.

### Fixed

- **`--smoke-midi` falhava `map=fail` com APC40 espetado (`[IA-devin]`, 2026-12-22):** o preset APC (ADR-006) semeia `note 82 → scene.switch target 0` ao abrir o input; o smoke esperava que `RemoveMappingsFor("scene.switch", 0)` removesse exatamente 1 mapping (o aprendido via CC75), mas removia 2 (seed + learn). Harness agora limpa mappings `scene.switch/0` pré-existentes antes de armar o learn de parâmetro — determinístico com ou sem preset semeado. Verificado no hardware: `midi=ok:in=2:out=3:...:map=ok:send=ok:lat_ms=6,553`, suíte 334/334.

- **Sidecar hand tracking quebrava no primeiro frame com mão (`[IA-devin]`, 2026-12-20):** `hand_track_osc.py` crashava com `AttributeError: 'list' object has no attribute 'landmark'` — no mediapipe 0.10.x `HandLandmarkerResult.hand_landmarks` é `List[List[NormalizedLandmark]]` (a lista de 21 pontos direto, sem wrapper `.landmark`). Corrigido para iterar `hand_lm` diretamente e parear `handedness` por índice (tolera lista mais curta — não descarta mão extra). Sem o sidecar vivo nenhum landmark chegava ao app → "não acontece nada" nos dedos. Verificado: sidecar sobe limpo, mmap `Local\VjSoleHandFrames` com seq avançando (~10 fps), OSC `/vj/hand/lm` transmitindo.

- **Geometry (Metatron) pixelava ao mexer na escala — anti-aliasing por footprint de pixel (`[IA-devin]`, 2026-12-20):** queixa do usuário "não deveria pixelar aos shaders quando mexo com a escala — verificar o SHAIDER GEOMETRY". Causa: larguras de traço fixas em unidades de mundo (`ringW`, `edgeW`, anel de batida, pulso kinect, linhas da grade) e `step`/`gfbm` cru — com `u_scale` alto cada traço cai abaixo de ~1px de tela e vira ruído sub-pixel (aliasing clássico de SDF/line rendering). Correção (só `GeometrySource`, GLSL do modo geometry — nenhum outro modo ou shader tocado): **(1)** `gfbmBand` — FBM com atenuação por banda (técnica iq): cada octava cuja feature fica menor que ~1px de tela é desativada via `smoothstep` sobre `fwidth`, normalizado para não escurecer a nebulosa; **(2)** `fpx = fwidth(p0.x)+fwidth(p0.y)` = pegada de pixel por unidade de coordenada — piso de largura `max(largura, fpx*1.5)` aplicado a anéis Metatron (`rw`, com `fpxF = fpx/fs` no espaço do padrão), arestas do tesseract (`ew`), anel de batida (`fwidth(bd)*0.75`) e pulso kinect (`fwidth(prd)*0.75`); **(3)** horizonte `step` duro → `smoothstep` de ~1px; **(4)** grade perspectiva usa `fwidth(gridD)*0.75` como piso (a frequência explode com `z→0` perto do horizonte — `fwidth` local é o termo correto). Larguras existentes que já compensavam `u_scale`/`u_detail` foram preservadas — os pisos só atuam quando a largura cai abaixo do pixel. Visual muda apenas no regime de aliasing (traços ganham AA em vez de serrilhar); em escala normal o piso raramente atua. Teste: `GeometryAntiAliasingContractTests` (3). Referências: iq band-limiting + pkh.me SDF AA (REFERENCES.md). Verificado: smoke generativo 9/9 modos `compile ok` + probe geometry `nonblack=100% lit=2304/2304`, suíte **330/330** Debug+Release, build 0/0.

- **Câmera OFF deixava imagem congelada (`[IA-devin]`, 2026-12-20):** diagnóstico cirúrgico — `CameraOff_Click` removia as layers e chamava `MediaModule.Release`→`Close()`, mas três furos mantinham o último frame vivo: **(1)** `WebcamMediaSource.Close()`/`KinectMediaSource.Close()` não zeravam `_latest`/`_newFrame`/`_w`/`_h` — `PixelsBgra`/`HasFrame` respondiam "vivo" para sempre (NdiMediaSource já fazia certo); **(2)** `RenderModule.DrawLayer` compunha a textura cacheada por `src.Id` sem checar `State` — fonte morta continuava desenhando o frame velho; **(3)** `_genVideoSrc` nunca era invalidado — o snapshot `u_video` dos shaders/generativo e a fusão `u_cam_on` ficavam congelados com a câmera "desligada". Correção: `Close()` das duas sources zera o buffer (padrão NDI); `DrawLayer` e `EnsureGenVideoFrame` ignoram `MediaSourceState.Unloaded` (e o snapshot limpa `_genVideoSrc` → `u_video_on`/`u_cam_on` voltam a neutro). Referências: OBS #6692 (frame velho ao reativar = bug reconhecido), DistroAV #1330 (keep-last-frame é opt-in, default limpa), vMix (input lost → preto). Teste: `MediaSourceCloseContractTests` (4). Verificado: suíte **327/327** Debug+Release, build 0/0.

- **Generativo "não funcionava" — era layering, não render (`[IA-devin]`, 2026-12-20):** diagnóstico com prova visual (captura de janela + grade de pixels): o generativo **renderiza** (smoke 9/9 modos `nonblack≈100%`, screenshot com ruído verde visível), mas o shader `.fs` desenha um **quad opaco por cima** — com os dois ligados, o generativo nunca era visível (estado do projeto do usuário: `shader.enabled=true` chakana.fs alpha=1). Correção em 3 camadas: **(1) exclusividade explícita** — `DisableExclusivePeer` nos dois módulos (wired em `MainWindow`): ligar generativo desliga shader e vice-versa, cobrindo todos os caminhos (menu Efeitos, teclas G/S, botões de modo, cues, `--generative`/`--shader`, forceEnable); **(2) `DrawProgramEffects`** pula o passe generativo quando o shader está ativo — mesmos pixels, menos GPU — e reseta `_genLastTime` para não herdar `u_delta` gigante ao religar; **(3) `ToggleVideoOnly`** restaura só o shader quando ambos estavam ligados (era o único visível). Faders FX intactos (`DrawShader` lê `GenerativeSettings` independente de `Enabled`). Teste de regressão: `FxExclusivityTests` (4 testes). Verificado: build Debug/Release 0/0, suíte **323/323**.

### Optimized

- **Generative — 3 otimizações semânticas (output idêntico) (`[IA-devin]`, 2026-12-20):** diagnóstico dos 9 modos — plumbing de uniforms **saudável** (todos declarados no prelude comum são registrados/escritos; nenhum morto, ao contrário do bug dos `.fs`). Otimizações aplicadas: **(1) particles** — `texture2D(u_video)` só executa com `u_video_on>0.5` (vid/luma só alimentam mixes já gated); **(2) rotoscope** — bloco Sobel 8-tap + cor local (9 fetches/pixel, o modo mais caro) dentro de `if (u_video_on>0.5)` com defaults zero — todos os consumidores multiplicam por `u_video_on`; **(3) geometry/Metatron** — máscaras `edgeOn`/`lOn` (`step` hashes) calculadas antes e `length`/`sdSeg`/`smoothstep` puladas quando a contribuição era 0 garantida (~30-50% menos evals quando MID fragmenta). Segurança: condições sobre uniform = fluxo uniforme, derivadas de textura definidas (refs Khronos/OpenGL.org em REFERENCES.md). Observação registrada (não alterada — estética validada): pointcloud `phi` cobre hemisfério. Suíte **319/319**.

### Fixed

- **14 uniforms mortos em TODOS os shaders da biblioteca (`[IA-devin]`, 2026-12-20):** diagnóstico cirúrgico a pedido do usuário ("parâmetros dos shaders não funcionam"). `CacheShaderUniforms` (RenderModule) só chamava `glGetUniformLocation` para a lista hardcoded — e ela não continha `u_scale`, `u_symmetry`, `u_color`, `u_detail` (os faders FX!), `u_cam_on`, `u_video_prev` e os 8 `u_finger_*`. `SetShaderUniform` faz no-op em nome ausente → todos ficavam **0 para sempre**: faders FX sem efeito, fusão câmera→shader morta (`if u_cam_on>0.5` nunca true), frame-diff morto, glow de dedo morto. Correção: +14 nomes na lista de registro (1 linha de dados, zero mudança em GLSL/C# lógica). Auditoria sistemática confirmou: generativo (`TryBuildGenerativeProgram`) já registrava tudo que seu prelude declara; `u_audio_bands[12]`/`u_sig_zone[6]` casam com `LogBandCount`/`Zones`. **Visual muda para o pretendido:** shaders passam a receber scale=1/sym=1/color=0.5/detail=1 default (antes 0 → kaleido degenerado, hue -1.0, desaturação 50%), fusão de câmera e dedo funcionam. Teste de regressão novo: `Every_Shader_Uniform_The_Renderer_Sets_Is_Registered` (varre RenderModule.cs e falha se um uniform setado não estiver registrado). Referência: Khronos GLSL wiki — locations são por-programa e todo uniform escrito precisa de `glGetUniformLocation`. Verificado: suíte **319/319**.

### Reverted

- **REVERT TOTAL para `5493be5` (estado ~15:40, Fase 24.1) (`[IA-devin]`, 2026-12-20):** usuário reportou shaders/parâmetros quebrados e ordenou recuperar o último estado bom. `git checkout 5493be5` restaurou **todos** os arquivos alterados depois desse commit: 11 `.fs` + `GenerativeModule` (remove TODA a injeção finger/video/glow/câmera-fusion das fases 24.2–24.7 — shaders voltam ao GLSL do estado 15:40), `RenderModule`, `ShaderModule`, `MainWindow.*`, `ProjectDocument`, `TrackingModule`, `HandLandmarkCore`, `WebcamMediaSource`, testes e `hand_track_osc.py`. **Permanecem** as Fases 24 e 24.1 (OSC/MediaPipe + frame forwarding mmap 320×240), já presentes às 15:40 — incluindo o glow `u_finger_*` da Fase 24 nos `.fs`. Fases 24.2–24.7 ficam no histórico git. Diff vs `5493be5` = 0 nos arquivos de código.

### Added

- **Fase 24.1 — frame forwarding app→sidecar (`[IA-devin]`, 2026-12-20):** a webcam UVC é exclusiva — o sidecar não pode abrir a mesma câmera que o app usa em layers/tracking. Solução: `TrackingModule.UpdateHandFrameForward` publica frames BGRA→BGR 320×240 a 30 Hz no `MemoryMappedFile Local\VjSoleHandFrames` (header `HSF1`+w+h+seq); `hand_track_osc.py --source app` (default) lê o mmap — app segue dono da câmera, layer de vídeo + hand tracking coexistem. `--source camera` preservado p/ standalone. `ProjectStore.Sanitize` aceita `hand_osc`. Verificado: `mmap ready` no log, sidecar MediaPipe Tasks API inferindo, suíte **318/318** (Debug — Release exe travado por processo elevado zombie PID 27224, build de validação saiu em `%TEMP%\vj-handbuild`).
- **Fase 24 — Hand Tracking via OSC + MediaPipe (`[IA-devin]`, 2026-12-20):** nova fonte `hand: osc` no painel TRACKING — landmarks de mão (21 pontos × 2 mãos) chegam por OSC `/vj/hand/lm` do sidecar `tools/handtrack/hand_track_osc.py` (MediaPipe Hands + OpenCV, `requirements.txt` incluso). **Contrato:** 87 floats/msg — `nHands, hasL, hasR` + 2 blocos de 21×(x,y); parse puro em `Tracking/HandLandmarkCore.cs` (pinch polegar↔indicador, dedos estendidos, centro de palma, ponta do indicador). **Reuso total dos sinais:** presença/movimento/centroide/mãos/bboxes alimentam os mesmos `u_tracking_*` — todos os shaders e modos generativos reagem sem edição; dedos estendidos viram `BlobCount` (0–8). **Novos uniforms `u_finger_*`** (8 floats: on/lx/ly/rx/ry/pinch_l/pinch_r) publicados no passe `.fs` — glow de "dedo emissor" (ESQ ciano / DIR âmbar, pulso com `u_time`, pinch intensifica) injetado nos **11 shaders `.fs`**; `isf-gradient.isf` ficou de fora (pipeline ISF separada). **Stale-safety:** sem pacote por 750 ms os sinais decaem; desligar tracking/OSC volta tudo a neutro. **UI:** opção `hand: osc` na combo; escolher a fonte liga o módulo OSC automaticamente (listener `:9001`). Sidecar envia pacote zero ao sair (Ctrl+C) para o app não ficar "stale". Testes: `HandLandmarkCoreTests` (6). Verificado: build 0/0, suíte **318/318**, `compile ok` ×11 shaders no hardware. Pendente: validação visual com câmera real; fonte Kinect (mesma ponte, outra câmera) é iteração seguinte.

### Changed

- **Faders "Ajustes do efeito" agora dirigem TODOS os efeitos (`[IA-devin]`, 2026-12-20):** auditoria apontou que os 9 sliders só alimentavam o passe generativo — com um `.fs` ativo estavam mortos. **C# (`DrawShader`):** SPEED escala `u_time`/`u_delta`, SEED desloca a fase (`+seed*0.618`), REACT multiplica a reatividade de áudio (`react *= settings.React`, mesmos defaults legados do generativo). **GLSL (12 shaders da biblioteca):** novo bloco `u_scale`/`u_symmetry`/`u_color`/`u_detail` + helpers `fxKaleido`/`fxHue` — SCALE=zoom no espaço de coordenadas centradas (semântica igual ao generativo: maior = mais campo), SYMMETRY=fold kaleido nas coords (datamosh/pointcloud/isf incluídos), COLOR=rotação de matiz no pixel final, DETAIL=contraste/definição. `depth-fog` só recebe COLOR/DETAIL (uv alimenta textura de depth — scale/symmetry não se aplicam). **Generativo:** `particles` e `pointcloud` ganharam `kaleido` (eram os 2 modos que ignoravam SYMMETRY). **UI:** faixa de parâmetros agora aparece com generativo OU shader ativo; fader **Rastro desabilitado** fora do modo `feedback` (único com buffer `u_prev`). Verificado: `compile ok` ×12 shaders + ×9 modos no hardware, suíte **312/312**, build 0/0.
- **CHAKANA v3.1 — rana reconhecível (`[IA-devin]`, 2026-12-20):** feedback "a rana não parece rana". Redesenho do `frogSDF` (referências: frog SDFs da comunidade — Jake Lem, ESSLab poison dart frog, stargazers frog SDF): corpo agora é torso largo sentado (ombros largos → quadris), **olhos-domos saltam ACIMA da silhueta da cabeça** (era o defeito principal — olhos ficavam enterrados dentro do corpo), focinho entre os olhos, **braços dianteiros** em elipses rotacionadas, coxas mais abertas, pés mais laterais, boca mais larga. Cores/reatividade (croak/dart/spots/throat) intactas. `compile ok chakana.fs`, suíte **312/312**, build 0/0.
- **CHAKANA v3 — degraus reais + pachas sonoras + olho Tiwanaku (`[IA-devin]`, 2026-12-20):** pedido: "aprimorar só o shader CHAKANA". Pesquisa de iconografia (RIMCI 2025, seiyaku, Wikipedia, fotw — detalhes em REFERENCES.md). Em `ShaderLibrary/chakana.fs`: (1) `chakanaSDF` ganha **2 degraus por canto** por nível (8 `sdBox` subtraídos) — silhueta escalonada de cruz andina real em vez de quadrados concêntricos lisos; (2) **pachas sonoras** — o tint de cada nível é modulada pela banda normalizada correspondente (exterior=Ukhu/LOW, médio=Kay/MID, interior=Hanan/HI), estendendo o contrato LOW=cor à cosmologia de 3 mundos; (3) **olho central** dos qirus Tiwanaku — anel + pupila que olha na direção do `u_audio_centroid`, mascarado ao corpo da cruz, com fade no morph rana→chakana. Frog↔chakana morph, chaos MID, hiWob HI e camera fusion intactos. `compile ok chakana.fs` no hardware, `fps_avg≈29`, suíte **312/312**, build 0/0.
- **GEOMETRY v5 — Cubo de Metatron protagonista (`[IA-devin]`, 2026-12-20):** pedido do usuário: "um metatron geométrico, LOW com cor, MID com escala e HI com quantidade de círculos". **Descoberta matemática:** a norma Eisenstein `i²+ij+j²` tem patamares 1→7 círculos (Seed of Life), 3→**13 (Metatron proper)**, 4→19 (Flower of Life) — HI quantiza o padrão entre eles (transições dramáticas = psicodélico). Círculos **respiram em sequência** (hash por centro); **glow nos pontos de cruzamento** (ponto médio da aresta = interseção real dos círculos, referência eskdale.net). MID abre o padrão (`fs`), LOW salta o matiz/brilho, `beat_phase`=anel+flare nos nós. Tesseract 4D **rebaixado a acento** (menor/dim/matiz +0.20) — profundidade 4D sem competir. Larguras compensadas por `lw` (u_scale) **e** `fs` (tamanho do padrão). Referência nova ISF "Fruit of Life to Metatron". `compile ok`, probe `avg=20 nonblack=44% lit=1008/2304`, `fps_avg=29,9`, suíte **312/312**, build 0/0.
- **GEOMETRY v4.1 — nitidez em zoom + Metatron como fundo permanente (`[IA-devin]`, 2026-12-20):** (1) **fix de borrão/moire**: todas as larguras de linha (Flower of Life, arestas do tesseract, halo, anel de batida, pulso kinect, linhas da grade) agora multiplicam por `lw = clamp(u_scale, 0.5, 6.0)` — em espaço `p0` a linha afinava na tela quando `scale` afastava o zoom; `tsize` do herói também responde parcialmente a `u_scale` para o hipercubo não virar ruído denso. (2) **Flower of Life sempre presente**: fade radial do campo suavizado (visível até ~0.30 do centro) e cor trocada para **matiz complementar** `hue+0.5` — o olho separa fundo sagrado × herói sem competir. (3) **depth-fog.fs sincronizado**: era o único shader da biblioteca sem as bandas normalizadas — agora declara `u_audio_low_n/mid_n/high_n`, `u_onset`, `u_beat_phase` (LOW=densidade do fog, MID=velocidade das ripples, HI=channel-shift, beat=flash, onset=flicker). Auditoria dos 9 modos generativos + 11 shaders: demais já usam `u_beat`/kinect; `_n`/`beat_phase` são opt-in por declaração. `compile ok`, probe `avg=27 nonblack=22% lit=504/2304`, suíte **312/312**, build 0/0, `--smoke-shader` ok.
- **Fase 13 concluída; Gate A aberto (`[IA-opencode]`, 2026-12-20):** o artista confirmou que o ping-pong com vídeo real validado em 2026-12-09 (e reforçado em 2026-12-18) é suficiente; o resumo do `ROADMAP.md` foi alinhado à seção detalhada, encerrando o conflito documental registrado em `AI_HANDOFF.md`. Nenhum código de transporte/render/áudio/DMX/shader/projeto aprovado foi alterado. Gate A revalidado em Release com projeto isolado: `program-out on \\.\DISPLAY5 1920x1080` (confirmado 60 Hz), `latency=p50_ms=12,62:p95_ms=24,50:samples=940`, `fps_avg=30,91`, `app_exit=0`, `shutdown clean`, sem `ERROR`/Fatal. PresentMon local encerrou `exit=1` sem CSV; medição de scanout/input-to-photon e inspeção visual no projetor seguem com o artista. ADR em `DECISIONS.md`, fontes em `REFERENCES.md`, checklist em `PHYSICAL_GATES.md`.

### Fixed

- **`--smoke-scenes` com transição longa (`[IA-opencode]`, 2026-12-20):** o harness usava deadline fixo de 2 s no reset e no switch; com `transition_ms=5000` do projeto aprovado abortava em `timeout:active=1:phase=Crossfade` antes do probe de `t≈0,4–0,6`. `SceneSmokeTimeoutMs` agora deriva o timeout de `TransitionMs` (mínimo 2 s, margem 1 s e clamp contra overflow), sem tocar em cenas/render/áudio/DMX/shaders/projeto. `SceneSmokeTimeoutContractTests` (2 testes) cobre o cálculo e os dois pontos de uso. Reprodução real: `scenes=ok:scenes=2:switch_ms=2,6:preset=ok:bank=1:crossfade=px=0,0,102:t=0,40`; suíte Release **304/304**; regressões `--smoke-shader`, `--smoke-webcam` e `--smoke-generative` ok. ADR em `DECISIONS.md`, fontes em `REFERENCES.md`.

- **Reatividade da guitarra no Studio 24c (`[IA-opencode]`, 2026-12-20):** `Settings.Gain` passou a alimentar a análise (antes só o overlay) e o AGC saiu do teto de `6×` para `4096×` com piso anti-ruído, guarda de pico e suavização original de `0,03`. O piso de ruído é agora mínimo monotônico — cai com entradas silenciosas e nunca sobe em notas sustentadas (antes subia ~0,0005/bloco e matava a sensibilidade em segundos). Sonda isolada com 5157 blocos/30 s mostrou LOW saturando (`raw p50=0,78`, `p90=1,78`, uniforme 1,0 em 99% do tempo); aplicados trims calibrados `LOW 0,12× / MID 0,48× / HIGH 0,45×` antes do auto-range. Nova sonda (25 s, 4298 blocos): LOW 100%, MID 99% e HIGH 96% dentro das janelas de `audio-trio-reactive.fs`. Contrato dos `u_audio_*` e curvas de boost preservados; nenhum shader, DMX, render ou projeto aprovado alterado. Build Release 0/0, suíte **312/312**, `--smoke-audio`/`--smoke-shader` e áudio real com `program-out` ok. ADR em `DECISIONS.md`, fontes em `REFERENCES.md`.

### Verified

- Splitter 2×2 validado pelo operador com duas telas e projetor usando cartão numerado.

### Verified

- Ping-pong com MP4 local validado no decoder e renderizador desta máquina, incluindo persistência da região.

### Verified

- Nuvens de pontos Kinect por profundidade e cor verificadas ao vivo no aplicativo.

### Verified

- Kinect Player Index exibiu silhueta ao vivo na saída do aplicativo com sensor físico.

### Verified

- O operador confirmou a validação visual de gestos e zonas com Kinect rawdepth.

### Fixed

- **Kinect depth (`[IA-codex]`):** projetos agora preservam `kinect_depth` ao carregar. A ponte foi compilada localmente e o fluxo real chegou à GPU. A suíte passou 268/268.

### Added

- **Biblioteca de prévias de FX (`[IA-codex]`):** botão Prévia na linha da camada abre uma janela com modos, descrições e prévia generativa ao vivo. Aplicar altera apenas a camada selecionada. Feedback permanece global. Smoke OpenGL com geometry e acid passou, assim como 264/264 testes.

### Added

- **Profundidade e piano (`[IA-codex]`):** textura `u_depth` para rawdepth, shader `depth-fog.fs` e preset de seis zonas 3×2. Mudanças de grade ou escala liberam notas mantidas. Suíte Release 264/264 e smoke de tracking simulado aprovados. Kinect físico ainda precisa de validação.

### Changed

- **Legibilidade e organização da interface (`[IA-codex]`):** ampliados textos e títulos, revisados rótulos em português, contrastes dos seletores e distribuição dos painéis. Efeitos e linha do tempo agora ocupam abas independentes. Os efeitos exibem nomes e descrições em português. Verificação visual em Windows e 261 testes Release aprovados.

### Changed

- **Seletor de FX por layer (`[IA-codex]`):** organiza os modos generativos por categoria e mostra descrições. Feedback continua disponível apenas no FX global. Dois testes verificam a cobertura e a organização do catálogo. Suíte Release 261/261.

### Added
- **Modo generativo GEOMETRY v4 — redesign com hierarquia (2026-12-18, `[IA-devin]`):** feedback do usuário na v3 ("confuso, embutido feio, sem coerência") → v4 aplica a lição de design VJ: **hierarquia clara > quantidade de elementos**. Composição em 3 planos: **CAMPO** = Flower of Life/Metatron como trama dourada de fundo (deslocada p/ baixo, fade radial no centro); **PALCO** = grade retrô em perspectiva bem mais dim; **HERÓI** = tesseract 4D→3D→2D (único elemento grande/brilhante, halo suave, `kaleido`/`u_symmetry` honrado); FX = anel de batida + pulso kinect. **Subtraído da v3:** composto de platônicos, Sierpinski, mandala e nebula forte (nebula agora subliminar ~6%). **Paleta unificada:** uma rampa `ramp(hue)` compartilhada por todos os elementos — um matiz que evolui com LOW (ouro→carmesim→turquesa), larguras de linha e glow consistentes. Contrato LOW=cor/MID=fragmentação+rotação/HI=wobble mantido. Validado: `compile ok`, probe `lit=352/2304`, `fps_avg=31`; suíte **259/259**, build 0/0. Fontes em REFERENCES.md.
- **Modo generativo GEOMETRY v3 — tesseract 4D + Metatron + Flower of Life (2026-12-18, `[IA-devin]`):** reformulação completa do `GeometrySource` (`GenerativeModule.cs`) a pedido do usuário ("mais psicodélico andino, fractais geométricos tipo Metatron e hipercubos"). Novos elementos: **tesseract 4D→3D→2D** (16 vértices por bits, 32 arestas XOR de bit, rotação em 3 planos 4D `rot4` xy/zw/xw, perspectiva real pela coordenada w com arestas "perto" mais brilhantes); **composto de platônicos** (cubo/ouro + octaedro/magenta contra-rotacionado + icosaedro/turquesa com razão áurea — a firma do Cubo de Metatron); **Flower of Life / trama Metatron** (reticulado hexagonal axial i²+ij+j²≤2 = 19 círculos + arestas nos 3 sentidos forward); **triângulos de Sierpinski** encaixados (3 níveis, rotação alternada); sol synthwave virou **mandala andina** (anéis + 12 pétalas que abrem com o grave, matiz ouro→carmesim→turquesa pelo LOW); nebula `gfbm` de fundo. Contrato de bandas mantido: LOW=cor/respiração, MID=fragmentação (`edgeOn` por hash) + velocidade, HI=wobble. **Armadilha:** marshal OpenGL rejeita não-ASCII no GLSL ("unmappable character") — bloco sanitizado p/ ASCII puro. Validado: `compile ok mode=geometry`, probe `nonblack=39% lit=894/2304`, `fps_avg=31,43`; suíte **259/259**, build Debug+Release 0/0. Fontes em REFERENCES.md.
- **Playlist de pasta por layer — Auto Pilot Resolume-style, schema v29 (2026-12-18, `[IA-devin]`):** `LayerData.PlaylistDir` (`playlist_dir`) + botões **▶ playlist de pasta** / **×** na seção VIDEO LOCAL (layer selecionada em `// LAYERS`). Os vídeos da pasta (recursivo, ordenado por path, só extensões de vídeo) tocam em sequência: cada clipe toca 1× na sua região IN/OUT/SPD e o próximo entra no fim — wrap no fim da pasta; playlist com 1 arquivo reinicia o mesmo clipe. `IVideoTransport.EndReached` novo (ambas as sources expõem `_finished`) + `SceneModule.AdvancePlaylists` no `Update` cobre layers ativas, audição e wall cells. **Armadilhas corrigidas em smoke real:** (1) `media.Resolve` cacheia por URI — voltar a um clipe já finalizado entregava a source com `EndReached` ainda true → strobe a cada frame; agora o advance faz `SeekTo(inPoint)` no transport re-resolvido. (2) URIs com `/` vs `\` não casavam na ordenação — `NormMediaPath` normaliza via `GetFullPath`. Com playlist ativa o transporte força `Once` por clipe (a playlist é o loop). Tag **PL** na linha da layer + status `PL ▶ pasta` ao lado dos botões. Fase 22 fechada no software. Build Debug 0/0; suíte **259/259** (+5 testes); smoke real: advance a→b→a a cada `out_point`.
- **Remover clipe do MEDIA BANK (2026-12-18, `[IA-devin]`):** cada célula do banco ganhou **×** no rodapé (ao lado de "→ cena") — remove só a entrada da paleta via `SceneModule.RemoveMediaBankEntry`; layers já enviadas à cena **não são afetadas** (guardam o próprio `MediaUri`, mesmo modelo Resolume: tirar do bin não ejecta o clip). Sem confirmação modal — re-adicionar é trivial e nada em reprodução é interrompido; status confirma "removido do banco (layers na cena intactas)".
- **Chip FIT na linha da layer (2026-12-18, `[IA-devin]`):** ciclo clicável AUTO→FIT→COVER→STRETCH ao lado do nome em `// LAYERS` — antes o controle de aspecto só existia no inspector de mapping (`LayerFitCombo`), invisível para o fluxo normal. FIT=letterbox sem distorcer (recomendado p/ vídeo vertical), COVER=preenche cortando, STRETCH=deforma, AUTO=herda `MediaMode` global. `_layerSig` inclui o fit mode.
- **Toggle "só vídeo" com tecla `V` (2026-12-18, `[IA-devin]`):** `ToggleVideoOnly()` desliga shader+generativo globais e **religa exatamente o que estava ativo** (shader volta ao `_active`/arquivo persistido, generativo ao `Settings.Mode`) — antes o botão SO VIDEO só desligava. Botão virou toggle também; tooltips atualizados. Motivação: usuário via "vídeo distorcido" que era na verdade o shader `video-datamosh` + generativo ativos sobre a camada — decode NV12 verificado pixel-perfect (`slack=0` no buffer packed).
- **Diagnóstico NV12 layout (2026-12-18):** `CopyNv12` loga `[Media] NV12 layout w/h/stride/len/uvOff/uvEnd/slack` (Debug, 3× por source) — evidência de que buffers estão packed e pitch == width; slack>0 consistente seria sinal de pitch errado.

### Fixed
- **Vídeo NV12 distorcido (skew diagonal) em screen recordings (2026-12-18, `[IA-devin]`):** causa raiz real — `MF_MT_DEFAULT_STRIDE` reporta a **largura visível** (550), mas o decoder alinha o buffer a **pitch 560** (múltiplo de 16). Copiar com stride=550 deslocava cada linha → skew. `CopyNv12Auto` agora roda para **todo** NV12 e resolve pitch por frame: (1) `IMF2DBuffer::Lock2D` quando existe; (2) **pitch derivado de `pcbCurrentLength`** — `len == pitch×(h+h/2)` é exato para packed E alinhado (medido: 564.480/1008=560; `GetCurrentLength` retorna o tamanho alocado 580.608 → não usar); (3) stride declarado; (4) packed; (5) exceção→WPF. Validado: trcking-001 pitch=560, 5 mp4 do artista pitch=width, zero crash, suíte 254/254.
- **P1-3 — vídeo local ~15 FPS: NV12 sem stride declarado agora negocia pitch real (2026-12-18, `[IA-devin]`):** causa raiz — o decoder MF aceita NV12 mas omite `MF_MT_DEFAULT_STRIDE`, e o código jogava o clipe inteiro no fallback WPF (`RenderTargetBitmap` readback por frame ≈15 FPS). Correção em 3 camadas: **(1)** retry de `SetCurrentMediaType` NV12 com `MF_MT_DEFAULT_STRIDE=width` — os 5 mp4 do artista (blobtrack×2 + rotroscop×3) negociaram `stride=width` e voltaram ao path NV12→textura GPU; **(2)** `CopyNv12Auto` como rede de segurança para decoders que ignoram o hint: `IMF2DBuffer::Lock2D` (nova interface COM no interop) → buffer packed (`length == w*h*1.5`) → exceção → fallback WPF; **(3)** RGB32 como alternativa de stride foi testado e **rejeitado** — `ReadSample` crashava com `0xC0000005` dentro do MF nos arquivos hostis (rotroscop-180754/181104), crashando o app no startup. Decisão documentada: nunca converter tipo de mídia como fallback de stride. `TrySetType` ganhou `strideHint` (só NV12 o usa); caminho com stride declarado intacto. Verificado: 5/5 arquivos `MF video ready ... nv12` + `videoart ok` (pingpong/reverse/persist), zero WPF fallback, zero crash; suíte **254/254** (contrato `Nv12WithoutDeclaredPitch*` atualizado p/ o novo comportamento).
- **P2 — probe do smoke generativo: amostragem da composição em vez de 1 pixel (2026-12-18, `[IA-opencode]`):** `ProbeGenerative` lia só o pixel central e reportava `px=0,0,0` em `pointcloud` enquanto a composição tinha 8–100% de área não-preta. Agora lê uma grade 3×3 de blocos 16×16 da composição (religa/restaura `_compositionFbo[0]`) e grava `avg=...:nonblack=...:lit=N/M`; o probe sai de dentro de `DrawGenerative` e passa a rodar depois do frame inteiro — dentro do passe generativo, `feedback`/`pointcloud` são escuros no primeiro frame após trocar de modo e o gate ainda falhava em 2/9 modos. `ProbeNonBlack` aceita `lit=N/M` (contagem inteira, sem arredondar frações pequenas para "0%") sem quebrar o `px=` legado dos probes de cor; `GenerativeProbeContractTests` (3 testes) congela amostragem, formato e parser. Build Debug 0/0; suíte **250/250**; smoke generativo real 2/2 com 9/9 modos e `pointcloud` em `lit=283/2304` (12% não-preto), `generative=ok`, sem `WARN`/`ERROR` novos; regressões `--smoke-shader` e `--smoke-webcam` ok. ADR em `DECISIONS.md`, fontes em `REFERENCES.md`. Nenhum shader/uniform, DMX/Lighting, caminho de áudio/render de produção, exemplo aprovado ou projeto do usuário alterado (o probe só roda sob `--probe`).
- **Fatia 2 — crash da webcam no shutdown (2026-12-18, `[IA-opencode]`):** o `--smoke-webcam` travava o app 2/2 vezes ~8 s depois de restaurar a cena, com `Fatal error. Internal CLR error (0x80131506)` em `WebcamMediaSource.TryConvertBufferToBgra` → `WindowsRuntimeBufferExtensions.CopyTo`, dentro do callback `FrameArrived`. Corrigido em `Vj_S0le_0/Media/WebcamMediaSource.cs`: early-return `if (_stopped) return;` no callback, teardown na ordem da Microsoft (`StopAsync().AsTask().Wait(2000)` → desinscrever → `Dispose`) e leitura do buffer com `DataReader.FromBuffer(...).ReadBytes(...)`. Novos `WebcamShutdownContractTests` (3 testes); suíte **247/247**, build Debug 0/0; webcam smoke real 2/2 com `webcam=ok:...:gate=pass:faults=0`, `shutdown clean` e sem Fatal error (câmera I420, caminho alterado exercitado). Build Release e smokes rodados em árvore isolada porque PIDs zumbis bloqueavam o `bin/Release` original — recompilar quando liberarem. ADR em `DECISIONS.md`, fontes em `REFERENCES.md`, efeito no `ROADMAP.md`. Nenhum shader, DMX/Lighting, render/áudio ou projeto do usuário alterado.

### Added
- **P1-8 — backend WASAPI shared p/ captura de áudio, opt-in `audio.input_driver`, schema v28 (2026-12-18, `[IA-devin]`):** novo backend de captura via NAudio `WasapiRecorder` (shared mode, `WithEventSync`) que entrega o **formato nativo do endpoint** — no Studio 24c abriu em 44100 Hz estéreo float32 sem o resample forçado do MME. `AudioSettings.InputDriver` (`"mme"` default = caminho validado, zero regressão; `"wasapi"` = novo); combo **AUDIO INPUT** no painel de dispositivos troca o backend na hora (`SetInputDriver` reabre o device); `InputDeviceNames` lista endpoints WASAPI quando o driver é wasapi. PCM interleaved nativo → mono float no mesmo funil `_pending` — análise/FFT/LTC intocados. Novo arg `--audio-driver mme|wasapi` aplicado após `InitializeAll` (o ProjectModule só carrega o arquivo ali). Migração v27→v28 sem backfill. Verificado em hardware: `Input open (wasapi) 'Linha (Studio 24c)' rate=44100 ch=2 fmt=Extensible/32bit` + first buffer + shutdown limpo em 8 s; `--smoke-audio` segue `ok` no caminho sintético. Build Debug 0/0; suíte **254/254** (+1 teste roundtrip `input_driver`). ASIO segue fora de escopo (requer driver nativo — nota já existia no painel).
- **P1-6 — OSC signals piano/mapping/wall + timetag OSC 1.1, schema v27 (2026-12-18, `[IA-devin]`):** `OscModule.ExtraFloatSignals` — providers somente-leitura registrados pelo shell, avaliados por tick no throttle `osc.out_hz` (exceção no provider não derruba o tick). Novos endereços: `/vj/piano/enabled|active|notes`, `/vj/mapping/surfaces|visible|editing`, `/vj/wall/active|cells`. **Timetag real**: `OscSettings.Timetag` (`osc.timetag`, default false) — quando on, cada tick sai num `#bundle` com timetag NTP ~1 s no futuro (`OscBundle.EncodeTimetag`); checkbox **TT** no painel OSC. `SendSignals` agora bufferiza o tick num outbox (mensagens soltas por default — OSC 1.0 intacto). Migração v26→v27 sem backfill. Testes: +2 loopback (extra signals + bundle timetag). Suíte **253/253**; validação com TouchDesigner/Ableton reais segue pendente (P1 externo).
- **P1-10 (parcial) — `sync_offset` A/V manual por layer, schema v26 (2026-12-18, `[IA-devin]`):** `LayerData.SyncOffset` (`sync_offset`, ±2 s) persistido por layer; `VideoAudioBus.FeedItem.SyncOffsetSec` desloca a posição de leitura do PCM (`pos + offset` — positivo adianta o áudio) sem afetar o estimador de rate; slider **SYNC** na transport bar ao lado de SPD com texto `±0.00s`; migração v25→v26 sem backfill (default 0). Toggle `audio_enabled` por layer e playlist já existiam (verificado: `VtAudioBtn`, `:A` na lista, `LocalAudioPlayer`). Restam da Fase 22: deck/playlist de pasta Resolume-style. Build Debug 0/0; suíte **251/251** (+1 teste roundtrip).

### Improved
- **README — pendências unificadas para todas as IAs (2026-12-18, `[IA-devin]`):** nova seção "Pendências em aberto" com checklist completo P0→P2 + decisões do usuário (fonte: `DIAGNOSTICO_2026-12-18.md`); tabela "Estado por fase" atualizada com fases 16–23 e status reais. Qualquer IA pode pegar um item, implementar e commitar `[IA-nome]`.
- **Fatia 1 — validação S/G + câmera no build atual (2026-12-18, `[IA-devin]`):** smokes no exe Debug com a biblioteca nova: `--smoke-shader` compile ok + px não-branco; `--smoke-generative` compile ok nos modos + probe `lit=2304/2304`; `--smoke-webcam --probe` com **EOS Webcam Utility** 1280x720, p50=11 ms, gate=pass, probe não-branco (pendente da Fase 21 parcialmente fechado); `--smoke-videoart` pingpong ok. Suíte Debug **250/250**. P1-1 (tela branca) validado em software — falta só a validação visual do artista no Release. `bin/Release` segue travado por 2 processos `dotnet.exe` elevados (sem app Vj_S0le rodando) — rebuild pendente quando liberarem. Detalhes no `AI_HANDOFF.md`.
- **Fatia 0 — saneamento de estado/docs (2026-12-18, `[IA-opencode]`):** contagem de testes unificada para **244/244** em `AGENTS.md`, `README.md`, `DECISIONS.md` e `AI_HANDOFF.md`; `ROADMAP.md` passa a declarar estado canônico em 2026-12-18; duplicidade de "Fase 16" resolvida com ADR (FX/Shaders como camadas → **Fase 23**; Iluminação permanece 16) e reflexo em `README.md`; seção de WIP antigo do handoff rotulada como histórica. Nenhum código, shader, DMX/Lighting ou projeto do usuário alterado. Ver `DIAGNOSTICO_2026-12-18.md`.
- **tunnel.fs — a câmera viaja pelo túnel (2026-12-16, `[IA-devin]`):** fusão específica do túnel: o frame da HD User Facing é **pinçado em coordenadas polares em direção ao ponto de fuga** (`pinch` respira com `sin(t)` + `bass` + `camM`) — a imagem do palco é "sugadas" para dentro junto com o mergulho; `tunnelPres = smoothstep(r) * (camL + camM)` revela a câmera no fundo do túnel; os **anéis passam por cima** dela (`ringCol * grid * tunnelPres`) — leitura de "atravessando o túnel"; silhueta/outline/tint mantidos. `compile ok` no hardware; probe webcam+tunnel estável.
- **Presença base de câmera em todos os shaders + máscara reforçada (2026-12-16, `[IA-devin]`):** usuário reportou que alguns shaders ainda não misturavam — pesos de máscara baixos (0.32–0.48) + `camMask`≈0 em cena estática/escura. Agora cada shader tem **duas camadas**: `col = mix(col, cam*grade, 0.12)` — a imagem da câmera aparece suavemente no frame inteiro (garante que TODO shader mostre a câmera) — e a máscara reforçada (`camE*2.0 + camM*2.0`, luma `smoothstep(0.12,0.50)`, peso 0.42–0.55) para a silhueta/movimento. `compile ok` ×9 no hardware.
- **Fusão real câmera↔shader: máscara de silhueta/movimento/luz (2026-12-16, `[IA-devin]`):** o usuário reportou que os efeitos por-pixel ainda eram sutis demais — "só um parece glitch de VHS". Referência: VJ-Link documenta o padrão profissional **Mask positive/negative** ("visuals só visíveis dentro da pessoa") e Resolume usa track matte/layer router para o mesmo efeito. Implementado: dentro do bloco `u_cam_on` de cada shader, `camMask = clamp(camE*1.8 + camM*1.8 + smoothstep(0.16,0.55,camL)*0.9)` — bordas da silhueta + movimento + luminância revelam os **pixels reais da câmera** dentro do visual (`col = mix(col, cam*grade, camMask*w)`, w=0.32–0.48 por identidade) + **outline glow** frio nas bordas (o "Outline" do VJ-Link). Resultado: o performer aparece dentro de cada shader — anéis, túnel, plasma — não mais só um tinte difuso. `compile ok` ×9 alterados no hardware; probe plasma+webcam estável.
- **Câmera dirige os shaders de verdade — features visuais por pixel (2026-12-16, `[IA-devin]`):** além do tint, a HD User Facing agora **controla** cada shader via três features extraídas dos pixels do `u_video`: **`camL`** (luminância local — acende o visual onde o palco está claro), **`camE`** (bordas da silhueta via gradiente de luminância — o contorno da pessoa **recorta/fragmenta** o padrão: anéis escavados, blobs e traços nazca apagados na silhueta, lamelas do trio cedem), **`camM`** (movimento real por **frame-diff** `u_video − u_video_prev` — novo snapshot do frame anterior no `RenderModule`, estilo TouchDesigner `cache -1`; movimento acelera o túnel, ondula os anéis, warp extra no plasma/fractal/isf, e **puxa a transição rana→chakana**). Bloco de features GLSL no topo do `main()` dos 8 `.fs` + `isf-gradient.isf`; fiação por identidade em cada shader. `video-pointcloud`/`video-datamosh` mantêm consumo direto de `u_video` (são shaders de vídeo). Otimização: `EnsureGenVideoFrame` cacheia por frame+fonte — passes múltiplos no mesmo frame não re-blitam a mídia. Verificado: `compile ok` ×11 no hardware, probe webcam+shader estável, suíte 244/244.
- **Todos os shaders reativos fundem com a câmera HD User Facing (2026-12-16, `[IA-devin]`):** pedido do usuário — quando a câmera está ativa como layer de mídia, **todos** os `.fs`/`.isf` da biblioteca declaram `u_video` + `u_cam_on` e misturam os pixels do frame com a identidade de cada shader (tint multiplicativo que preserva o fundo dark: anéis tingidos no audio-rings, lamelas que absorvem a cor do palco no trio, blobs/plasma/fractal/nasca/tunnel/chakana/isf-gradient cada um com peso próprio 0.20–0.34). Antes só `video-pointcloud` e `video-datamosh` amostravam `u_video` — os demais escondiam a câmera atrás do shader opaco. A ativação é automática e restrita a **fontes de câmera** (ver Fixed abaixo). Verificado: `compile ok` nos **11/11** shaders no hardware (Intel UHD GL4.6). Somente `ShaderLibrary/` + um uniform novo no `RenderModule` — lighting/DMX intactos.
- **chakana.fs v3 — a rana finalmente legível + muito mais reativa (2026-12-16, `[IA-devin]`):** o usuário reportou que não via a rana. **Causa raiz:** o fold de simetria radial (`u_audio_symmetry` até 8×) era aplicado às coordenadas ANTES do SDF da rana — olhos/boca/spots viravam mandala. Agora a rana é desenhada em coordenadas próprias sem fold (ela já é bilateral por construção); o fold ficou só para a chakana, onde faz sentido. Escala 1.14× + fill 55%→72% + outline mais forte para leitura em parede. **Reatividade nova da rana:** saco vocal que **infla com o grave** (o "coaxar" — partId 6, cor creme), boca que **abre com médios**, pupilas que **olham para os lados com agudos**, spots que **dançam na pele com médios**, respiração + hop no kick. Verificado: `compile ok chakana.fs` no hardware; suíte 244/244.

### Added
- **tunnel.fs — mergulho psicodélico dark/sóbrio (2026-12-16, `[IA-devin]`):** novo shader na biblioteca (agora 11 entradas, entra no ciclo do S). Coordenadas polares com `r` = profundidade: anéis correndo em direção à câmera dão a **sensação real de ir para dentro do túnel** — o **grave é o motor** (`speed ∝ low+low_n`, kick dá tranco extra e abre o FOV), LOW também gira o matiz das paredes, MID fragmenta os anéis em gomos + twist, HI faz wobble radial/angulado, `beat_phase` gira um setor de varredura por compasso, `u_audio_burst` "engasga" os anéis no onset. Paleta sóbria (fundo quase-preto azulado, anéis dessaturados magenta→ciano, vinheta fechada) — psychedelic contido, não neon. Referências: Vortexia Bass Tunnel (velocidade∝bass), Deus Acid Tunnel, Zeltor Vortex. Verificado: `compile ok tunnel.fs` no hardware (Intel UHD GL4.6); suíte **244/244** Debug. Copiado p/ `bin/Debug` e `bin/Release/shaders/`.
- **Papéis de banda LOW=cor / MID=fragmentação / HI=distorção em toda a ShaderLibrary (2026-12-16, `[IA-devin]`):** contrato visual pedido pelo usuário e documentado no cabeçalho de cada `.fs` — a plateia aprende de ouvido: **o grave pinta** (matiz/paleta roda com `u_audio_low*`), **o médio quebra** (fragmentação: arcos nos rings, células estilhaçadas no plasma/blob/fractal, tracejados no nasca, blocos 4x4 no datamosh, gomos nas lamelas do trio, células mortas no pointcloud, chaos do morph no chakana), **o agudo distorce** (wobble de coordenadas/SDF/radius/parallax/shear). Tudo modulKi com `u_audio_*_n` + cru (`midFrag`/`hiDist`/`low` blends), coerente com `driveN`/`beatEnv` do v2. Verificado: compile ok ×10 no hardware (2 bugs pegos e corrigidos: `low_n`→`u_audio_low_n`, `fragBlock` float→vec2), suíte **244/244** Debug. Somente ShaderLibrary — zero C#/lighting/DMX.
- **chakana.fs v2 — morph psicodélico rana→chakana (2026-12-16, `[IA-devin]`):** o shader pré-colombiano agora tem duas fases. **RANA** (gramática Moche/Nazca: corpo elíptico plump, olhos salientes com pupilas, arco de boca larga, coxas/pés palmados, dorso ocre salpicado — paleta slip vermelho-ocre/creme) respira com o LOW, pisca a cada ~14 s e ganha glint nos olhos com o HIGH. **CHAKANA** (cruz escalonada 3 níveis) responde aos agudos: `u_audio_high_n`/`beatEnv`/`u_audio_burst` puxam o morph, LOW assenta a rana. O morph é deriva triangular ~26 s (escala com `u_audio_speed`) + driver de áudio; no pico (`sin(pi*m)`) um fator de caos faz domain-warp de coordenadas, smear rotacional, mandala arco-íris de fundo e spin de matiz — a "transição psicodélica". Chakana ganha ticks orbitais por `u_beat_phase` + glow central. SDFs misturados (`mix(dFrog,dChakana,m)`) derretem as silhuetas. Compile ok no hardware; probe avg=54,6 nonblack=100%.
- **Sync LOW/MID/HI em toda a biblioteca .fs (2026-12-16, `[IA-devin]`):** todos os shaders custom (`audio-rings`, `plasma`, `blob-field`, `fractal-warp`, `nasca-zigzag`, `video-pointcloud`, `video-datamosh`, `audio-trio-reactive`) declaram e usam `u_audio_low_n/mid_n/high_n` (auto-range, robusto a ganho da mesa) + `u_beat_phase`/`u_bpm`. Padrão aplicado: `driveN = max(low_n, mid_n*0.8, high_n*0.6)` (anti-padrão Hypercolor: um drive único), `beatEnv = 1-phase` com fallback `u_beat` — **frente de batida expansiva** (`beatRing`/`beatBand`/`arm`) que só existe com lock de BPM e vira pulso suave no foco sem lock. Vinhetas adicionadas para legibilidade em parede clara. Contrato `ShaderUniformContractTests` segue verde; **compile ok ×10** no hardware real.
- **audio-trio-reactive.fs v2 — sinais normalizados + compasso (2026-12-16, `[IA-devin]`):** o shader calibrado pelo artista ganha (a) camada `u_audio_*_n` (auto-range) como **drive secundario** (`max` unico, peso 0.15 na energia — robusto a ganho da mesa sem abandonar a calibracao absoluta por instrumento, que continua primaria); (b) **braco de varredura do compasso** — angulo = `u_beat_phase`*2pi, gira 1x por batida com lock de BPM, parado sem lock (regra vgalizer/Ghost Arcade: beat so' com lock, acento nao flash); (c) `beatEnv` = envelope 1->0 na fase com fallback para `u_beat` quando sem lock. `u_bpm` declarado p/ contexto. Validado: compile ok no hardware real (Studio 24c 48kHz), suite **241/241** (Debug). Somente ShaderLibrary — zero C#/lighting/DMX.
- **Sinais reativos novos para shader (2026-12-16, `[IA-opencode]`) — todos OPCIONAIS** (o renderer ignora uniform nao declarado; nenhum shader antigo quebra, nenhum uniform antigo mudou de significado):
  - `u_audio_low_n` / `u_audio_mid_n` / `u_audio_high_n`: as mesmas bandas **normalizadas no auto-range** (piso = ruido medido, teto = pico medido, trackers lentos). O shader deixa de depender do nivel absoluto da mesa — trocar o ganho da interface ou a DAW nao quebra a calibracao.
  - `u_beat_phase` (0..1 no compasso) + `u_bpm`: **batida com fase**. `u_beat` continua sendo o transiente (onset); a fase so trava com BPM estavel (>= 4 onsets e dispersao baixa) e vale 0 sem lock (o shader nao pulsa fora do compasso). Publicados no passe custom **e** no generativo (`RenderModule`).
  - Faixa de transporte: a linha AUDIO mostra canais (`ch1`/`ch2`) e `lock<0..1>` quando o compasso travou.
- **Auto-range por banda no `AudioModule`** (`NormLow`/`NormMid`/`NormHigh`): teto com ataque instantaneo e decaimento de ~0,5 %/bloco; piso com queda instantanea e subida lenta. As bandas **brutas** (`u_audio_low/mid/high`) continuam intactas — shaders ja calibrados nao mudam de comportamento.

### Fixed
- **"Todos os shaders brancos" com câmera/mídia ativa — causa raiz: program GL trocado no meio do DrawShader (2026-12-16, `[IA-devin]`):** reproduzido com `--smoke-webcam --shader --probe`: composition media `avg=255` com qualquer shader + webcam. **Causa:** `DrawShader` faz `gl.UseProgram(_shaderProgram)` no início, mas `EnsureGenVideoFrame` (chamada no meio do setup de uniforms para ligar `u_video`) renderiza o frame de mídia via `DrawLayer`, que troca o program bound — o quad fullscreen do shader desenhava com o programa errado → tela branca. Bug pré-existente do caminho `u_video` (afetava video-pointcloud/datamosh também, não só a fusão nova). **Fix:** `gl.UseProgram(_shaderProgram)` re-emitido logo após o bind de `u_video`. Verificado no hardware: `tunnel.fs`+webcam probe estável `avg≈27` (era 255); `audio-rings`+webcam `avg≈5-8`. Bônus da mesma rodada: a fusão foi restrita a câmeras reais via `u_cam_on` (Webcam/Kinect/NDI) e a fórmula virou tint multiplicativo que nunca adiciona luz — imagem clara não lava mais o visual. `compile ok` ×11; suíte 244/244.
- **Tecla S (shader) presa num único arquivo — ciclo completo restaurado (2026-12-16, `[IA-devin]`):** `ShaderModule.Cycle()` reativava `Settings.File` ao sair do estado off; como o arquivo persistido era `video-pointcloud.fs` (último da lista alfabética), o gesto oscilava `on/off` nele para sempre — os outros 9 shaders nunca eram alcançados. Agora o ciclo é rodada completa `shader1..N → off → shader1` recomeçando do **primeiro válido** (não do Settings.File — o arquivo do projeto já é selecionado no Initialize), e entradas com `ParseError` são **puladas** em vez de derrubar o ciclo para off. Verificado no hardware: **todos os 10 shaders da biblioteca compilam** (`compile ok` ×10, incluindo `isf-gradient.isf`). Testes novos `ShaderModuleCycleTests` (rodada completa + skip de parse error + continuação do meio). Suíte **244/244** (Debug; Release apphost estava travado pelo app em teste).
- **"Tela branca" ao desligar shaders — cena vazia mostrava o sample.png (2026-12-16, `[IA-devin]`):** o boot sempre carrega `media/sample.png` como `PrimarySource` (fallback pré-cenas) e `DrawMediaFor` o desenhava em tela cheia quando a cena não tinha layers — com o shader ligado ficava coberto; desligado, o sample claro aparecia como "tela branca" (probe media avg=102 congelado). Agora todo call site com contexto de cena passa `allowPrimaryFallback:false` — cena vazia = **preto** (semântica Arena/Resolume): programa, preview de audição, wall por célula, thumbnail de cena e feed do remap UV. O fallback só sobrevive no caminho legado sem `SceneModule`. Verificado com `--probe`: avg=0/nonblack=0% com tudo desligado. Contrato novo `EmptyScene_RendersBlack_NotPrimaryFallback`. Suíte **242/242** (Release).
- **Capability bits do MME estavam erradas — a taxa de captura nunca era negociada (2026-12-16, `[IA-opencode]`):** o projeto usava `Format48M16 = 0x02000000` e `Format44M16 = 0x00200000`, mas esses bits sao, no header oficial do Windows SDK (mmsystem.h), `WAVE_FORMAT_16S16` (ESTEREO 44,1 kHz) e `WAVE_FORMAT_1S16` (ESTEREO 11,025 kHz). Nenhum device de capture anuncia esses bits, entao a checagem de capacidade **nunca casava** e a taxa caia sempre no fallback fixo de 48000 Hz — o app pedia 48 kHz para qualquer interface, inclusive uma que so trabalha a 44,1 kHz (o driver do Windows resampleava: atraso extra e onsets borrados) ou falhava na abertura. Valores corretos (mmsystem.h / Microsoft Learn): `WAVE_FORMAT_4M16 = 0x00000400`, `WAVE_FORMAT_4S16 = 0x00000800`, `WAVE_FORMAT_48M16 = 0x00004000`, `WAVE_FORMAT_48S16 = 0x00008000`. Agora a taxa vem do que o device anuncia (48 kHz primeiro, 44,1 kHz depois), com fallback que preserva o comportamento historico. Constantes movidas para `Audio/AudioCaptureFormat.cs` (publico e testado).
- **Latencia de captura reduzida em ~16 ms:** buffers de waveIn de 3x1024 (21,3 ms de granularidade) para **4x256 amostras** (5,3 ms) — o sinal mais recente chega antes na analise. A janela do FFT (2048) **nao mudou**, entao a calibracao de bandas do artista (sonda Studio 24c) continua valendo. Medido no hardware: 1447 blocos em 8 s (era ~375 no mesmo intervalo).
- **Abertura do device mais robustez:** se o driver recusar mono, o app abre stereo e faz downmix (L+R)/2 (o sinal do artista entra pelo canal 1 — confirmado por ele); se recusar a taxa negociada, tenta a seguinte. Antes, uma recusa deixava o audio sem captura nenhuma. `--list-audio` agora mostra canais e taxas anunciadas por device.

### Improved
- **Modos generativos GEOMETRY / FEEDBACK / ROTOSCOPIA reformulados (2026-12-16, `[IA-devin]`):** os três modos embutidos (`GenerativeModule.cs`) recebem o mesmo contrato visual da ShaderLibrary — **LOW=cor / MID=fragmentação / HI=distorção** — usando os sinais v2 (`u_audio_low_n/mid_n/high_n`, `u_beat_phase`, `u_bpm`), agora declarados em `CommonUniforms` (o renderer já os publicava; uniform não usado é otimizado fora).
  - **GEOMETRY v2 — perspectivas:** substitui o mosaico SDF plano por uma cena synthwave em perspectiva real: grade de mundo cujas linhas convergem no horizonte e viajam em direção à câmera (scroll acelerado pelo grave), sol com faixas (slats) que abrem/fecham com o pulso do LOW, e **wireframes 3D** (cubo + octaedro) projetados com divisão em z — MID acelera a rotação e **fragmenta as arestas** (cada uma morre em gomos via hash conforme médios sobem), HI faz wobble na projeção, beat/`beat_phase` dão pulso de escala e anel de varredura do compasso. Simetria (`u_symmetry`) passa a multiplicar os wireframes.
  - **FEEDBACK v2 — trilhas com deriva:** mantida a amostragem ping-pong, ganha **shear senoidal por linha** (MID rasga as trilhas), split cromático mais agressivo (HI), grade quente no buffer anterior (LOW esquenta as trilhas), **braço de varredura do compasso** por `u_beat_phase` e **dithering** final contra banding nas trilhas longas.
  - **ROTOSCOPIA v2 — rotoscópio de verdade:** Sobel 5-tap → **Sobel 8-tap** (9 amostras) para contorno limpo do sujeito; **tinta tingida pela cor local do frame** (média das 9 amostras) em vez de preto fixo; fill posterizado **local** (a vizinhança dita a cor, não o frame inteiro); jitter de amostragem (HI), tracejado dos traços (MID), calor do pigmento (LOW), wobble extra na aquarela com agudos. Referências: Bousseau watercolor (edge-darkening + granulation) e pipeline Visualz edgeDetect+watercolor.
  - Verificado no hardware real (Intel UHD, GL 4.6): `compile ok` nos **9/9 modos** num smoke de 45 s (`--smoke-generative` cicla todos); suíte **244/244** (Debug; Release apphost travado pelo app em teste). Somente `GenerativeModule.cs` — zero C#/lighting/DMX fora do shader.
- **Clareza de shaders por layer:** cada linha da lista agora tem um seletor `FX DA LAYER` de largura completa, mostrando `Mídia (sem shader)` ou o modo generativo atribuído àquela fonte. A escolha não depende de selecionar primeiro e procurar um combo separado; o FX GLOBAL continua identificado como operação sobre o frame. A lista explicita FRENTE no topo, e a tag da linha identifica a mídia.
- **Composição VJ por layer:** escolha explícita de shader, escala e mistura independentes junto à lista de layers; shader compõe sobre a mídia da própria layer (vídeo local, câmera/HD User Facing, imagem ou NDI). Ordem lista FRENTE→FUNDO e comandos legíveis `↑ Frente` / `↓ Fundo`; escala e opacidade persistidas, draft-aware e independentes do FX global. Render de vídeo/shader apenas; nenhuma alteração no caminho DMX.
- **Vídeo local distorcido no backend Media Foundation:** em um clipe 732×854, o SourceReader negociava NV12 sem `MF_MT_DEFAULT_STRIDE` e tanto NV12 quanto RGB32 no mesmo reader mostravam faixas. O app agora delega esse caso ao decoder WPF independente; o frame ficou visualmente íntegro. NV12 GPU segue ativo quando o decoder declara pitch.
- **LIVE Clip Grid (ADR-013):** alternância `CENAS/GRID` no deck esquerdo; grade legível com cenas em colunas e layers em linhas. Células mostram mídia/shader, clique audiciona a cena e escolhe layer, cabeçalho dispara o look completo. PERFORMANCE inicia no grid; workspaces lembram a preferência. Reusa o matrix scene×layer existente.
- **LIVE Clip Grid — ajuste após validação visual (ADR-015):** sem workspace salvo, o app abre em PERFORMANCE/CLIP GRID; deck lateral ampliado, pads maiores e contornados por tipo de fonte, cabeçalho da coluna identificado como `TAKE`. A alternância ficou nomeada `LISTA/CLIP GRID`.
- **Aspecto de vídeo local (ADR-014):** import de arquivo agora define `fit` só na layer criada e não altera o `MediaMode` global. Corrige vazamento de enquadramento entre layers; Adds regressão de contrato. Sem amostra do arquivo original para conferir SAR/PAR anamórfico.
- **Interop DMX/QLC+ e janela de iluminacao:** descoberta Art-Net roda em background sem congelar o Dispatcher; usar node preenche o destino sem gravar falsamente o DMX IN; .qxw agora mapeia somente outputs de rede ativos por `SourceUniverse`, destino `Address`, protocolo Art-Net/E1.31 e multicast sACN (239.255.hi.lo), usando `Plugin="ArtNet"`; janela reduzida e rolavel em resolucoes menores. Regressao cobre destinos, universos, protocolos e outputs desativados.
- **SL3000:** tag `sl3000` direta agora seleciona raw DMX 250000 8N2 + break/MAB, em coerência com ADR e com a migração já existente; `enttec_pro` continua usando o frame Enttec Pro. Regressão cobre seleção de framing e payload raw de 513 bytes.
- **Acessibilidade do inspector:** foco de teclado agora tem contorno ciano visível no estilo compartilhado dos botões; as cinco abas expõem o estado “Aba selecionada”/“Aba não selecionada” pela UI Automation. Nenhum controle foi movido e os fluxos de performance permanecem iguais.

### Added
- **Polish final do deck/flutuantes:** hint do // CLIPS · DECK menciona "botao direito = cor"; `RestoreFloatingPanels` faz **clamp dos bounds ao desktop virtual** (`SystemParameters.VirtualScreen*`) — projeto salvo noutro setup de monitores nao abre janela fora da tela. Contrato novo `ClipAccent_AndFloatingPanels_AreWired` (schema v25, paleta, SetLayerAccent, sync/restore/clamp). Suite **215/215**.
- **Schema v25 — cores de clipe + paineis flutuantes persistidos (ADR-010):**
  - `layer.accent_color` ("#RRGGBB"|null): botao direito num pad do // CLIPS · DECK abre paleta Arena (ciano/magenta/ambar/verde/vermelho/violeta/laranja/branco/padrao) — tingi o thumb e o rotulo L##. `SceneModule.SetLayerAccent` (commit direto, indice raw). Imagens com thumbnail real mantem a imagem.
  - `ui.floating_panels[]` {tab,x,y,w,h}: paineis flutuantes do inspector agora persistem no projeto — flutuar/mover/redimensionar/re-dock sincroniza via MarkDirty; `RestoreFloatingPanels` reabre as janelas nas posicoes salvas ao carregar o projeto. `_restoringFloats` evita dirty durante load; NormalizeCollections filtra tabs invalidas.
  - Migracao v24->v25 sem backfill. Suíte **214/214**.
- **Thumbnails reais de imagem no // CLIPS · DECK:** slots de layer com `MediaUri` de imagem (png/jpg/jpeg/bmp/gif/tif/tiff/ico — novo `SceneModule.IsImageFile`) mostram a propria imagem no thumb do pad (`ImageBrush` `UniformToFill`, `DecodePixelWidth=220`, cache por path+mtime com teto de 64 entradas, falha = fallback colorido). Celulas cresceram 68→84 px de altura e a faixa de thumb 18→30 px — mais proximo do clip cell do Arena. Video segue com badge de extensao (frame preview = backlog, exige decoder).
- **I4 concluído — tooltips na LightingConfigWindow:** os controles interativos da janela DMX ganharam tooltips em português; o WIP de interop e essa rodada de acessibilidade foram integrados no commit `cb28ce2`.
- **// CLIPS · DECK — reorganizacao do inspector (modelo Arena/Sonomika):** na aba MAPA o deck de clipes virou a secao primaria — `// PADS` renomeado para `// CLIPS · DECK`, movido para o TOPO da aba (antes de `// LAYERS · LISTA`, que virou detalhe secundario). Hint atualizado: "clique dispara+seleciona · shift+clique seleciona · arraste midia p/ ca". Rotulos `// LAYERS / INSPECTOR` -> `// LAYERS · LISTA` eliminam a ambiguidade deck x lista. Pesquisa de referentes (TouchDesigner VJ systems, PATCHDECK, Crescent Sun "four content decks") confirmou: performance UI = deck de clipes primeiro, lista/detalhe depois — decisao registrada em REFERENCES.md. README ganhou secao "Interface de performance (deck de clipes)" documentando deck, media bank, paineis flutuantes, preset APC e workspaces.
- **MIDI pads — Fases C+D (preset APC + LED feedback):** `MidiSettings.ApcPreset` (schema aditivo) marca o preset já semeado por projeto; `MaybeSeedApcPreset()` roda ao abrir input APC40/APC Key 25/APC Mini e semeia convenções — pads→`layer.visible`, faders→`layer.opacity`, cenas→`scene.switch`, laterais APC25→`layer.select` — **sem sobrescrever learns** (dedupe por control/number/channel). `MaybeRefreshApcFeedback()` (throttle 250 ms) espelha estado nos LEDs: layer.visible→pad aceso/apagado, scene.switch→botão da cena ativa, via note-on/off no canal de comportamento (canal 6 = sólido, convenção APC mini mk2/APC25; APC40 usa canal do track). **Best-effort sem hardware** — documentado no código; UI segue fonte de verdade. +4 testes `MidiModuleTests`. Suíte **211/211** em cópia isolada.
- **MIDI pads — Fase B (pad grid na UI):** nova seção `// PADS` na aba MAPA do inspector — grade de pads das layers da cena em edição endereçadas pelo índice **raw** (mesmo target dos mappings MIDI). Clique = liga/desliga (`ToggleLayerVisible`, gesto de clip launch); **Shift+clique** = seleciona (`SelectLayerByRawIndex`, helper compartilhado com `OnMidiSelectLayer`). Estados visuais: selecionada (borda Acc), oculta (pad apagada 38% — pode ser religada), badge `SH`+âmbar para gen_mode, `✎` rascunho de audition, `M` magenta quando há mapping MIDI. Contrato `LayerPads_UseRawIndex_AndToggleVisibility`. Suíte **207/207** em cópia isolada.
- **MIDI pads — Fase A (ADR-006):** três ações novas no `MidiModule.Apply`, edge-triggered como `scene.switch` — `layer.visible` (toggle de `LayerData.Visible` via `SceneModule.ToggleLayerVisible`, índice raw para alcançar layers ocultas), `layer.genmode.cycle` (próximo shader generativo via `SceneModule.CycleLayerGenMode`, draft-aware) e `layer.select` (evento `SelectLayerRequested` → `OnMidiSelectLayer` converte raw→resolvido). MIDI MAP (Ctrl+M) ganha 3 linhas por layer. 2 testes novos em `SceneModuleTests`. Suíte **206/206** em cópia isolada.
- **I7 fatias 13–14 — split do code-behind:** MATRIX + inspector de mapping (~449 linhas) → **`MainWindow.Mapping.cs`**; paineis vivos do inspector — XY pad, rota surface/slice/screen, RefreshLayers/Matrix/Chips, transport, generativo, cinema+timeline, audio, readouts (~1161 linhas) → **`MainWindow.Panels.cs`**. Usings extras: `System.IO`, `Vj_S0le_0.Generative`. Suíte **204/204** em cópia isolada.
- **I7 fatias 10–12 — split do code-behind:** manipulação direta de bounds no PREVIEW + lista de cenas (~417 linhas) → **`MainWindow.SceneUi.cs`**; CRUD de cenas/layers (~151) → **`MainWindow.Scenes.cs`**; DECK completo — transição, crossfader A/B, faders de opacidade, thumbnails (~260) → **`MainWindow.Deck.cs`** + campos `_deckUiSuspend`/`_xfaderUiSuspend`/`_deckFaderSig`/`_deckThumbs`/`_sceneThumbs`/`_deckFaders`/`_deckFaderVals`. Usings extras necessários: `System.Windows.Media`(+`Color`/`Orientation` aliases), `Vj_S0le_0.Output`, `Vj_S0le_0.Media.Imaging`. Suíte **204/204** em cópia isolada.
- **I7 fatia 9 — split do code-behind:** Console UI (~547 linhas — chrome, painel // WALL, dual monitors, frames prontos, overlay de layers) migrou para **`MainWindow.ConsoleUi.cs`** + campos `_wallPanelSig`/`_monitorFrameW/H`. Suíte **204/204** em cópia isolada.
- **I7 fatia 8 — split do code-behind:** abas contextuais do inspector (I1), menu Configurações, `ApplyProjectToRuntime` e chip de fingerprint (~176 linhas) migraram para **`MainWindow.Inspector.cs`**. `_inspectorTabLive/Mapping` compartilhados com Workspaces via partial. Suíte **204/204** em cópia isolada.
- **I7 fatia 7 — split do code-behind:** chrome de menus (~178 linhas — menu bar, devices overlay, ajuda guiada, Opções, Configurações, `ToggleTestCard`) migrou para **`MainWindow.Menus.cs`** junto com `_devicesPopulating`. `UiLabelContractTests` ganhou helper `ReadMainWindowCode()` que concatena todos os partials `MainWindow*.cs` — contratos futuros não quebram mais a cada extração. Suíte **204/204** em cópia isolada.
- **I7 fatia 6 — split do code-behind:** bloco Recording H.264 (~227 linhas — `ToggleRecording`, `StartRecording`, `TickCliRecord`, `UpdateRecordUi`, smoke de gravação, `DecodeCheck`) migrou para **`MainWindow.Recording.cs`**. `_recorder`/`_recordArg` ficaram no principal (draw loop, menu, cleanup). Suíte **204/204** em cópia isolada.
- **I7 fatia 5 — split do code-behind:** painel TRACKING (Fase 14, ~97 linhas — fonte, MIDI, smoothing, `SyncTrackingUi`/`RefreshTrackingPanel`) migrou para **`MainWindow.Tracking.cs`** junto com `_syncingTrackingUi`. `_tracking` permaneceu no principal (compartilhado por vários domínios). Suíte **204/204** em cópia isolada.
- **I7 fatia 4 — split do code-behind:** painel `// OSC` (~198 linhas — `HandleOscCommand`, handlers de portas/Hz/editor, `RefreshOscPanel`) migrou para **`MainWindow.Osc.cs`** junto com o campo `_syncingOscUi` (uso exclusivo). O campo `_osc` permaneceu no arquivo principal (instanciado no boot). Suíte **204/204** em cópia isolada.
- **I7 fatia 3 — split do code-behind:** painel `// LIGHT` inteiro (~543 linhas — outputs DMX, patches, editor, master/smooth/sens, campos privados de seleção) migrou para **`MainWindow.Lighting.cs`**. Campos privados do painel migraram junto (verificado: zero uso externo). Usings necessários além do template: `System.Globalization`, `Vj_S0le_0.Core` (`ModuleHealth`). Suíte **204/204** em cópia isolada.
- **I7 fatia 2 — split do code-behind:** painel `// SCHEDULE` inteiro (editor, dias da semana, lista, sync — ~276 linhas) migrou para **`MainWindow.Scheduler.cs`**, mesmo método da fatia 1. Aprendizado: novos partials precisam dos **aliases do arquivo principal** (`Button`/`Brush`/`Brushes` — `ImplicitUsings` traz WinForms) e dos usings de tipos usados (`CultureInfo` etc.). Suíte **204/204** em cópia isolada.
- **I7 fatia 1 — split do code-behind (partial classes por domínio):** primeira extração mecânica e **verificada** do `MainWindow.xaml.cs` — o cluster workspace (`WorkspaceModeBtn_Click`, `SetWorkspaceMode`, todo o bloco I5 de workspaces de layout e `RefreshWorkspaceMode`, ~237 linhas) migrou para **`MainWindow.Workspaces.cs`** sem nenhuma mudança de lógica (a classe já era `partial`; campos/handlers compartilhados). Aprendizado da fatia anterior (parser caseiro falhou): aqui a extração foi por **região contígua conhecida**, não por parser — build+suíte a cada fatia. Contrato `UiWorkspaces_AreWired` passou a ler `MainWindow.xaml.cs` + `MainWindow.Workspaces.cs` juntos. Suíte **204/204** em cópia isolada.
- **I4 continuação 2 — tooltips nos controles criados por código:** varredura de `new Button/Slider/ComboBox/...` no code-behind achou 6 sem tooltip — dias da semana do scheduler, × de remover agendamento, × de remover saída DMX, × de remover patch DMX, botões de cena do video wall e slider de opacidade do deck de layers. Com isso **todo** controle interativo do `MainWindow` (XAML + code-behind) tem tooltip. Suíte **204/204** em cópia isolada (app Debug aberto trava o apphost local).
- **I5 — Workspaces de layout salvos (schema v24, `ui.workspaces`):**
  - Nova seção `ui` no projeto: `active_workspace` + `workspaces[]` (`{name, mode, tab_live, tab_mapping, expanders{}}`). Migração v23→v24 sem backfill (defaults do desserializador); `NormalizeCollections` blinda `ui`/`ui.workspaces`/`expanders` contra null explícito.
  - **4 presets embutidos** na linha `LAYOUT` do inspector (não persistem, não removíveis): **PERFORMANCE** (live/mapa limpo), **SETUP** (fontes + NDI/Kinect abertos), **MIX** (saída + monitor de áudio aberto), **MINIMAL** (modo MAP puro). Selecionar aplica na hora.
  - **SALVAR** captura o arranjo atual — modo console (AO VIVO/MAP), aba do inspector por modo e `IsExpanded` dos 11 Expanders nomeados — como `WS1..n` no projeto; sobrescreve o salvo selecionado. **×** remove só salvos. `ui.active_workspace` faz o layout voltar ao reabrir o projeto (`RestoreUiWorkspace` em `ApplyProjectToRuntime`).
  - `WorkspaceModeBtn_Click` refatorado: corpo extraído para `SetWorkspaceMode` (reuso pelo apply de workspace). 3 Expanders anônimos ganharam `x:Name` (`ColorCorrectExp`/`AudioMonitorExp`/`OutTransformExp`) para entrar no capture.
  - **Fora do escopo (declarado):** tamanho dos painéis (não há splitters), painéis flutuantes (I6), presets de conteúdo. ADR-005 em `DECISIONS.md`.
  - **Testes:** contrato `UiWorkspaces_AreWired` + schema assert atualizado p/ v24. Suíte **204/204** (Debug).
- **I3 — cor = escopo nos faders (opacidade/master/sens):** tick colorido de 3×9 px antes de cada rótulo — **LAYER OPACITY** ciano (`Acc`), **SURFACE OPACITY** magenta (`Mag`, escopo clip/superfície do advanced output), **SLICE OPACITY** âmbar (`Amber`), **MASTER** (deck dimmer + // LIGHT) e **SENS** (// LIGHT) claros (`Text`, escopo global/reatividade). Elimina a ambiguidade dos "100 %" idênticos sem mudar nenhum slider/lógica — só XAML. **Teste de contrato** `OpacityFaders_HaveScopeColorTicks` (o tick mais próximo de cada rótulo precisa ser o brush do escopo). Suíte **203/203** (Debug).
- **I2 — MATRIX: coluna = trigger do "look" (1 clique = cena inteira na saída):** o cabeçalho de coluna da `// MATRIX` deixou de só colocar a cena em audição e agora chama `MatrixColumnHeader_Click` → `_scenes.SwitchTo(idx)` — o **mesmo caminho do TAKE** (teclas 1–9, prev/next, OSC `/vj/scene`): commita drafts da cena auditada, dispara crossfade e leva a audição junto. Células da matrix, lista de cenas e deck **continuam em audição** (`SetEditingScene`) — a preparação segue possível; o gesto de disparo ficou na coluna, como no Resolume ("trigger the column"). Bônus: a legenda inline e a ajuda já prometiam "clique no topo **ativa** a cena" — o comportamento agora corresponde ao texto (antes auditava, divergência real). Tooltip do cabeçalho e legenda/ajuda atualizados. **Teste de contrato** `MatrixColumnHeader_IsTheLookTrigger`. Build Debug limpo, suíte **202/202** (Debug — Release bloqueado pelo app aberto PID 21088).
- **I4 continuação — tooltips restantes do `MainWindow.xaml` (100 % dos interativos do arquivo):** cobertos os 17 controles que faltavam — 4 `MenuItem` (Opções, Video Wall, Shader, Generativo), 11 `Expander` de seção (NDI/Kinect/Schedule/Light/OSC/Wall/ProgramOut/Correção de cor/Monitor Out/Saída-Projetor/Piano) e 2 botões de fechar overlay (drivers ✕, ajuda X). Único sem tooltip é o `ToggleButton` **dentro do `ControlTemplate` do ComboBox** — parte de template, não controle real. `LightingConfigWindow.xaml` tem 46 pendentes mas está em WIP ativo de outra IA — **não tocado** para não conflitar. Build Debug limpo, suíte **201/201**.
- **Overlay de bounds segue o QUAD visível (fix "handles fora do vídeo"):** em modo `fit` a mídia é letterboxed **dentro** do rect — os contornos/handles eram desenhados no rect cru e ficavam fora da imagem (queixa real do usuário com a webcam HD User Facing). `GetOverlayQuadPx` espelha `RenderModule.GetLayerQuad` em pixels de overlay (letterbox por aspect da fonte); outlines de todas as layers, grupo selecionado e tracking durante o drag agora usam o quad. **Resize de layer letterboxed é uniforme** (aspecto travado na fonte — resize livre por eixo não faria sentido); **Shift+drag** libera o resize livre do rect. Layers `cover`/`stretch`/generativas: quad = rect, comportamento inalterado.
- **Monitores lado a lado (PREVIEW | PROGRAM) + layer deck Resolume-style:**
  - Centro dividido em **colunas** (preview esquerda, programa GL direita) em vez de empilhado — como no Resolume Arena. Preview ganhou fileira de **LAYER CHIPS** (`LayerChipsPanel`): uma chip `L01 nome` por layer da cena em edição — clique seleciona, **×** remove (com confirmação), **+ LAYER** adiciona vazia. `✎` marca rascunho.
  - **`// GENERATIVE MODE · FX GLOBAL`** no inspector (aba MAPA): os mesmos chips de modo do `GenModePanel` da strip, sempre visíveis na coluna direita — highlight de modo ativo compartilhado via `_genModeButtons`. Dica inline aponta LAYER SHADER para shader por layer e SO VIDEO para desligar o FX global.
  - **`// LAYERS`:** cada linha ganhou **×** de remoção direta (mesma confirmação) e o toggle de áudio **"A" por layer foi corrigido** — `audioPanel` era criado com `Grid.SetColumn` mas nunca adicionado ao `row.Children` (bug pré-existente: o controle existia mas era invisível).
  - Contratos novos: `OverlayBoundsTrackVisibleQuad_NotRawRect`, `LayerChips_AndInspectorGenModes_AreWired`. Suíte **201/201**.
- **Layout estilo "Live Deck" (mockup `mockups/vj-live-deck/index.html`) — monitores no centro em tamanho máximo:**
  - **Coluna esquerda** passa a ser o deck de cenas em altura total (`// CENAS` ocupam a coluna; `DualMonitorPanel`/`SceneBankText` removidos).
  - **Centro** = PREVIEW (card de imagem, topo) sobre o **PROGRAM** (canvas GL real embaixo) — padrão Resolume Arena: bancada de trabalho em cima, saída ao vivo embaixo. O card PREVIEW ganhou header `PREVIEW / AUDIÇÃO` + tag `CENA EM AUDIÇÃO`/`ESPELHO` e botões TAKE/DESCARTAR.
  - **Card COMPOSITION removido:** o programa real já é o próprio canvas GL (`LiveOutputArea`) — o monitor-imagem duplicado era redundante e roubava área útil. Badges FX/status do programa (`ProgramFxBadge`, `ProgramStatusText`) e o HUD de corners (`ChromeVf`) ficaram no header da área GL.
  - **Overlay de layers só existe no PREVIEW** — WPF não pode sobrepor o `HwndHost` GL, então bounds interativos/drag/select/FX badge do programa vivem no preview; a composition continua visível e correta via GL.
  - Controles de tamanho de monitor (`MON`/S/M/L/XL) removidos — monitores agora sempre maximizados; `RefreshDualMonitors`/`OnMonitorFramesReady`/`RefreshLayerOverlays` simplificados (preview-only).
  - Contratos atualizados: `UiLabelContractTests` (labels `PREVIEW / AUDIÇÃO`, `ProgramFxBadge`, sem `CompositionLayerOverlay`/`CompositionFxBadge`). Suíte **199/199**.
- **EJECT — "sair do vídeo" por layer:** botão **EJECT** na transport strip (ao lado de ONCE/LOOP/PING-PONG/AUDIO) descarrega o clipe da layer de vídeo — `SceneModule.EjectLayerMedia` limpa `MediaUri`+`AudioEnabled`, dropa qualquer draft staged da layer (o clone carregaria a URI e ressuscitaria o clipe no preview) e libera fonte de dispositivo (`webcam:`/`ndi:`/`kinect:`) quando nenhuma scene a usa mais — mesma regra do `RemoveLayer`. A layer **sobrevive** como EMPTY/GEN com rect, nome, shader e visibilidade preservados (padrão "unload clip" do Resolume): pode receber nova mídia depois sem reconfigurar posição/tamanho. Op estrutural — commita direto mesmo em audição. **Testes:** 2 novos (eject limpa clipe/áudio/draft e layer resolve `EmptyMediaSource`; sem mídia retorna false). Suíte **199/199**.
- **Composição direta no PREVIEW (estilo Resolume/MadMapper/OBS):** os contornos de layer nos monitores agora são **interativos** — clicar no contorno de outra layer seleciona ela; na layer selecionada, **arrastar dentro move o rect** e **8 handles** (cantos + meios de aresta) **redimensionam**. Escreve via `SetLayerRect` → durante a audição vira draft (TAKE confirma / DESCARTAR cancela), na cena ativa commita direto. O grupo overlay acompanha o vídeo em tempo real; rebuild suprimido durante o drag. `DualMonitorPanel` deixou de ser click-through para habilitar a interação.
- **`fit_mode` por layer (schema v23):** `LayerData.FitMode` — `fit` (letterbox, aspecto preservado), `cover` (preenche cortando overflow), `stretch` (estica ignorando aspecto); `null` = herda o `MediaMode` global (projetos antigos intactos). Substitui o Fill/Fit **global** do RenderModule por controle por clip como no Resolume — resolve o "vídeo sai distorcido" quando o modo global não serve àquela layer. `SceneModule.SetLayerFitMode` é draftável; combo **LAYER FIT** (auto/fit/cover/stretch) no inspector; `GetLayerQuad`/`GetSourceFraming` honram o modo por layer. Normalização no load (`COVER`→`cover`, inválido→null). Bug pego pelo teste: `continue` do gen_mode pulava a normalização — fit_mode validado antes.
- **Separação visual por layer nos monitores (padrão OBS bounding box):** overlays Canvas no PREVIEW e no COMPOSITION desenham o contorno de **todas** as layers visíveis da cena exibida — o operador vê exatamente onde cada fonte (webcam, vídeo, layer shader) vive no quadro. Layer selecionada ganha contorno brilhante + etiqueta `L01 nome`; no PREVIEW, layers com draft aparecem tracejadas. Camada extra: **badge FX âmbar** no cabeçalho dos dois cards quando o generative (`G`) ou shader (`S`) global está ligado — deixa explícito que um pós-FX cobre o frame inteiro (causa típica de "o vídeo não aparece como vídeo"). Overlay é WPF puro sobre o Image do monitor (matemática `UniformToFill` com crop) — nunca toca FBO/GL, impossível vazar para program-out/gravação/NDI. Contrato `MonitorLayerBounds_AndFxBadge_AreWired`. Suíte **193/193**.
- **Draft descartável por layer (modelo OBS Studio Mode) na audição:**
  - Enquanto a cena está em audição (`PreviewDiverges`), edições visuais de layer — **opacidade, rect (posição/tamanho) e LAYER SHADER** — viram um **clone privado `LayerData`** por layer (`SceneModule._layerDrafts`, keyed por `LayerData.Id`, bound ao `SceneData.Id` da cena auditada). `EditingLayers` aplica os drafts **depois** do cache `LayersForScene` → preview/inspector veem o rascunho, mas video wall e programa nunca veem.
  - **TAKE confirma / DESCARTAR cancela:** `SwitchTo` commita os drafts nos `LayerData` reais antes do rebuild (`CommitLayerDrafts` — só quando a cena tirada É o alvo da audição; take em outra cena descarta, nunca commita no lugar errado). Botão **↺ DESCARTAR** no card PREVIEW aparece quando há rascunhos pendentes; sair da audição (clicar outra cena) também descarta. TAKE mostra `+N✎` e o monitor conta layers em rascunho; linhas de layer com draft ganham marcador `✎`.
  - **Estrutural continua direto:** add/remove/reorder de layer, transporte (loop/in-out/speed), `MediaUri` e `Visible` escrevem no dado real mesmo em audição — o draft cobre só o visual por layer.
  - **Testes:** 3 novos (draft→preview→TAKE commita; rect+gen_mode→DESCARTAR restaura; trocar cena auditada descarta) + teste de audição atualizado para a semântica draft. Suíte **192/192**.
- **Fatia C — modelo Arena: PREVIEW editável (audição) + TAKE para a COMPOSITION:**
  - **Cena em audição (`SceneModule.SetEditingScene`/`EditingSceneIndex`/`EditingLayers`/`PreviewDiverges`):** clique numa cena (lista, deck ou matrix) passa a **pré-visualizar e editar essa cena** sem ativá-la — o PREVIEW renderiza a cena preparada enquanto a COMPOSITION continua no programa. Estado de sessão (não persiste); segue a cena ativa por padrão (`-1`).
  - **TAKE explícito:** botão **TAKE → Cnn** aparece no card PREVIEW só durante a divergência; `SwitchTo` (clique TAKE, teclas 1–9, prev/next, OSC `/vj/scene`) ativa a cena e move o foco de audição junto — preview volta a espelhar a composição. Gestos de programa existentes continuam TAKE direto.
  - **Render (`RenderModule.MirrorOrRenderPreview`/`RenderAuditionPreview`):** com `PreviewDiverges`, o `_masterFbo` recebe `EditingLayers` (mídia + LAYER SHADER por layer) + generative global (com `GenModeForScene` da cena auditada, seed offset próprio) + shader — mesmo "scene program" do feed de remap, em ambos os caminhos de frame. Sem divergência, `MirrorCompositionToMaster` inalterado.
  - **Edição redirecionada:** inspector (layers, opacity/rect sliders, LAYER SHADER, XY pad, mapping route), deck faders, transport strip e `FindVideoLayer` operam sobre `EditingLayers`; setters do `SceneModule` miram `EditingSceneIndex` com `RefreshAfterEdit` (só reconstrói `_layers` quando a cena editada é a ativa). Cena auditada marcada `▸`/`· PV` na lista e no deck; tag do monitor vira "CENA EM AUDIÇÃO".
  - **ADR-002 adendo:** exceção simétrica ao contrato "preview = projeção da composition" — preview segue não-comitado (nada vaza para saída), mas pode renderizar a cena em preparação. Pesquisa Arena: preview monitor = "on deck" da cena na fila; TAKE é a ativação.
  - **Testes:** 3 novos em `SceneModuleTests` (audição resolve outra cena + setters miram nela + TAKE ressincroniza; `AddLayer` default na cena auditada; `RemoveScene` mantém índice válido). Suíte **189/189**.
- **LAYER SHADER — shader generativo por layer (schema v22):**
  - **`LayerData.GenMode`** (`gen_mode` no JSON): nome de modo do `GenerativeModule` (`noise`, `geometry`, `particles`, `precolombian`, `rotoscope`, `signals`, `acid`, `pointcloud`) renderiza o GLSL **dentro do rect da layer**, substituindo o frame de mídia visualmente — a `MediaUri` é preservada, então voltar para "— mídia —" restaura o clipe. Layer vazia + shader = layer 100% generativa (fecha o ciclo "+ → shader" das fatias anteriores).
  - **Render (`RenderModule.DrawSceneLayer`/`DrawGenLayerClip`):** o modo compila pelo cache compartilhado `_wallGenPrograms` (programa por modo, não por layer) e renderiza num **FBO privado por layer** dimensionado pelo aspecto do rect (512 px no lado maior, clamp 32–1024) — mesmo padrão clip/layer/composition do Resolume e TOP-por-TOP do TouchDesigner. `u_resolution` recebe o tamanho do FBO (aspecto correto, sem distorção), `u_seed` ganha offset estável por layer (FNV-1a do id → patterns distintos), e os uniformes reativos (áudio/Kinect/tracking/beat) são os mesmos do caminho global — **independe do generativo global estar ligado**.
  - **Fallback seguro:** modo inválido, `feedback` (precisa do ping-pong FBO compartilhado) ou falha de FBO → desenha a mídia normalmente. Cobre todos os caminhos de scene layer: composition, crossfade A/B, fallback do blend e video wall (que já chama `DrawMediaFor`).
  - **UI:** combo **LAYER SHADER** no inspector (`// CAMADA E MAPEAMENTO`), lista "— mídia —" + `gen: <modo>`; layers com shader mostram tag **GEN** na lista (vazia sem shader mostra **EMPTY** — antes `UriPrefix("")` retornava GEN por acidente). `SceneModule.SetLayerGenMode` valida/normaliza (aliases resolvem: `FBM`→`noise`).
  - **Schema v21→v22:** `gen_mode` default null via desserializador — nada a backfill; `ProjectStore` valida nome de modo por layer (inválido → null, alias → canônico).
  - **Testes:** 4 novos — `SetLayerGenMode` (set/normaliza/limpa/no-op/inválido), roundtrip JSON do campo, load sanitiza inválido+normaliza alias, contrato `LayerGenMode_WiredFromPickerToPerLayerFbo`. Suíte **186/186**.
- **// LAYERS — add/remove de layers (cenas/colunas já tinham):**
  - Botões **+**/**−** no cabeçalho `// LAYERS / INSPECTOR`: `+` cria layer vazia na cena ativa, `−` remove a layer selecionada (com confirmação). Colunas (cenas) já tinham `+`/menu de contexto — agora os dois eixos da matriz têm gestão simétrica.
  - **`EmptyMediaSource`** (`Media/`): placeholder transparente 2×2 para layer sem `MediaUri` — antes layers vazias eram filtradas da lista resolvida e uma layer "+" seria invisível/inutilizável. Agora resolve e aparece em `// LAYERS`, `// MATRIX` e no inspector até receber conteúdo (a atribuição de shader/mídia vem na fatia seguinte).
  - **`SceneModule.AddLayer`/`RemoveLayer`**: endereçados por `LayerData`/`SceneLayer` (imunes a drift de índice); `RemoveLayer` libera fonte de dispositivo (`webcam:`/`ndi:`/`kinect:`) só quando nenhuma scene usa a URI — fontes de arquivo ficam em cache como na troca de cena. `RebuildLayers`/`LayersForScene` incluem layers vazias via `ResolveLayerSource`.
  - **Testes:** 3 novos em `SceneModuleTests` (layer vazia resolve `EmptyMediaSource`/Ready, remoção reconstrói a lista, remoção de desconhecida retorna false). Suíte **182/182**.
- **I1 fatia 1 — Inspector em abas contextuais (por visibilidade, sem mover `x:Name`):**
  - `// INSPECTOR` (ChromeRight) ganha barra de abas **FONTES / MAPA / LUZ / SISTEMA** no topo do scroll. Os grupos do painel foram envolvidos em 6 `TabPanel*` (`Fontes`, `Mapa`, `Luz`, `Schedule`, `SistemaA`, `SistemaB`); `ShowInspectorTab` alterna `Visibility` e o estilo `SegBtnOn/SegBtn` — **zero `x:Name` movido, zero binding quebrado** (decisão em DECISIONS.md; alternativas: reescrever scroll em 6 painéis = risco alto).
  - **FONTES** = CAMERA/SENSORES/NDI/Kinect/TRACKING · **MAPA** = LAYERS + MATRIX + MAPPING CONTEXT (default, é o trabalho principal) · **LUZ** = seção `// LIGHT` (DMX/fixtures/faders) · **SISTEMA** = SCHEDULE + OSC + WALL + PROGRAM OUT + AUDIO REATIVO + SAIDA/PROJETOR.
  - Menus Configurações agora **ativam a aba certa** antes de abrir o expander (`CfgOsc`/`CfgProgramOut`→sistema, `CfgLight`→luz, `CfgCamera`/`CfgKinect`→fontes); `OpenInspectorExpander` ganhou parâmetro `tab` opcional.
  - **Teste de contrato** `InspectorTabsCoverEveryScrollSection` (UiLabelContractTests): garante os 6 painéis e as 4 abas no code-behind. Suíte **178/178**.
- **I1 fatia 2 — SISTEMA subdividido + aba contextual por workspace:**
  - **5ª aba SAÍDA:** `TabPanelSistemaB` (AUDIO REATIVO + MONITOR OUT/DRIVER + SAIDA/PROJETOR) virou `TabPanelSaida` própria — SISTEMA fica só com schedule + OSC + wall + program out (tarefa "configuração de show"), SAÍDA fica com o que o operador toca durante a performance (níveis de áudio, driver de monitor, posição/corte do projetor). Cabeçalho das abas reorganizado em 2 linhas para caber na coluna de 252 px.
  - **Aba lembrada por workspace:** `_inspectorTabLive`/`_inspectorTabMapping` — trocar LIVE↔MAP restaura a aba usada naquele contexto (`WorkspaceModeBtn_Click` → `ApplyWorkspaceInspectorTab`); default "mapa" nos dois (MAP é a tarefa do estágio de mapping e o trabalho principal do LIVE).
  - `CfgAudio_Click` agora ativa a aba SAÍDA (o combo de driver mora lá); contrato de testes atualizado para os 6 painéis/5 abas. Suíte **179/179**.
- **README - secao 4 "Arquitetura de interface" (proposta documentada, sem aplicar layout):**
  - **Inventario medido** (parser do `MainWindow.xaml` + `MainWindow.xaml.cs`): 748 controles de UI, 383 nomeados, 194 handlers (177 no XAML, 16 por `AddHandler`, **1 codigo morto** = `CfgWall_Click`), 48 sliders, 11 `Expander` no inspector, **144 tooltips de 748 (19 %)**, e `ChromeRight` concentrando **127 controles (33 % da UI)** num unico scroll.
  - **Mapa A-H** (grid / layers / columns / inspector / transporte / efeitos / media browser / top bar) com o diagnostico de onde cada modulo vive hoje.
  - **Especificacao visual medida**: contraste WCAG 2.1 calculado por token - texto 16,6:1 (AAA), muted 8,4:1 (AAA), ciano 10,7:1 (AAA), magenta 5,7:1 (AA) e **`AccDim` #1E6F8F em 3,34:1 (reprova AA como texto)**; grid base 4 px; estados `[normal][hover][active][disabled][focus]` com cor/borda/glow; z-index de overlays.
  - **9 propostas (I1-I9)** no formato `ELEMENTO | MUDANCA | MOTIVO | REFERENCIA | IMPACTO | RISCO`, cada uma com wireframe **ANTES -> DEPOIS**: abas contextuais no inspector (I1), coluna = trigger (I2), escopo LAYER/CLIP/MASTER/SENS (I3), tooltips 100 % (I4), workspaces salvos (I5), paineis flutuantes (I6), separacao de linguagens em partial classes (I7), remocao do codigo morto (I8), media browser (I9).
  - **3 alternativas visuais comparadas** (abas x 3 colunas fixas x inspector flutuante) com wires, pros/contras e **recomendacao argumentada** (abas, conforme o padrao de mercado "um painel = uma tarefa" de MadMapper/TouchDesigner).
  - **Referencias reais**: Resolume (Decks, Clips, manual Arena/Avenue), Ableton Live Session View, MadMapper (intro UI), After Effects (workspaces), TouchDesigner (Layout/Pane), MCast Studio (workspaces flutuantes), WCAG 2.1 - todas com o que validam (ver `REFERENCES.md` 2026-12-15).
  - **Validacao final** com S/N honesto: o unico "N" e o codigo morto (decisao proposta em I8) e a ressalva do `AccDim` abaixo de AA.
- **Interoperabilidade de iluminacao - link de controle + dialogo com QLC+/grandMA (schema v21):**
  - **`DmxInput`** (`Lighting/`): receptor de DMX externo por **Art-Net (UDP 6454)** e/ou **sACN/E1.31 (UDP 5568)** em threads dedicadas, sockets com `ReuseAddress` e parsers puros testaveis (`TryParseArtNet`/`TryParseSacn`). Desligado = neutro (todos os canais em 0) - coerente com a soberania do projeto. Nova fonte de patch **`dmx.in`** (com variante `dmx.in.<universio>.<canal>`): uma mesa externa (QLC+, GrandMA, Lumikit SHOW) passa a poder **comandar a luz do Vj**, que continua misturando reatividade por patch.
  - **`QlcInterop`**: exporta **`.qxf`** (FixtureDefinition: canais/grupos/capacidades/modo, respeitando o mapa custom do operador) e **`.qxw`** (Workspace: universos com Art-Net + E1.31 e os aparelhos patchados nos mesmos enderecos - o QLC+ abre com os ParLEDs ja no lugar); importa o `.qxw` de volta para o catalogo de fixtures (dialogo nos dois sentidos). Endereco em base 0 no arquivo, como o QLC+ grava.
  - **`GrandMaInterop`**: exporta/importa a **fixture sheet em CSV** (ID, Nome, Tipo, Universo, Endereco, Canais) no formato grandMA (base 1) - o operador ajusta o endereco real na mesa e traz de volta.
  - **`ArtNetDiscovery`**: **ArtPoll/ArtPollReply** para descobrir as interfaces Art-Net da rede (inclui a Lumikit PRO 2 RDM) sem digitar o IP.
  - **Schema v21**: `lighting.dmx_input` (`enabled`, `protocol`, `artnet_port`, `sacn_port`, `universe`, `target`); migracao v20->v21 sem backfill (projeto antigo continua sem entrada de mesa).
  - **Testes**: 12 novos em `LightingInteropTests` (roundtrip Art-Net/sACN, `.qxf`/`.qxw`, CSV grandMA, workspace sujo) - **suite 165/165**.
  - **PENDENTE (proximo corte):** os modulos estao prontos e testados, mas **ainda nao estao expostos na subjanela DMX** (`LightingConfigWindow`) nem no menu - faltam os botoes de export/import, o painel de "DMX IN" e o de "nodes Art-Net na rede". A fonte `dmx.in` ja funciona por JSON (`lighting.patches[].source`).
- **Diagnostico de UI**: inventario automatizado da interface (secoes, densidade por painel, handlers orfaos, bindings duplicados, tooltips) - ferramenta de trabalho para a secao 4 do README.

### Fixed
- **VIDEO LOCAL — vídeo de pasta não aparecia / glitch (duas incoerências reais):**
  - **Extensões:** o seletor aceitava `.mkv .m4v .wmv .ts .mpg .mpeg`, mas `MediaModule.VideoExts` só decodificava `.mp4 .webm .mov .avi` — qualquer outro formato virava `MissingMediaSource` (placeholder) na hora. Lista do `MediaModule` agora cobre todas as extensões do picker; MF decodifica MKV/ASF/MPEG-4/AVI nativamente no Win10+ e o que ele rejeitar ainda cai no fallback WPF `MediaPlayer` (referência: Microsoft Learn, "Supported Media Formats in Media Foundation" + "MKV support").
  - **Aspecto:** `VideoPick_Click` não setava `MediaMode=Fit` — webcam/Kinect já forçavam Fit ao adicionar camada; vídeo de arquivo ficava no `Fill` default e **esticava** quando o aspecto diferia da saída. Agora segue a mesma regra dos demais caminhos de mídia.
  - **Teste de contrato** `VideoPickDecodesEveryExtensionItOffersAndKeepsAspect` (UiLabelContractTests). Suíte **179/179**.
- **Parser Art-Net do receptor de entrada (`DmxInput.TryParseArtNet`)**: lia Net/SubUni nos bytes errados (byte 13 = *Physical*, nao Net) e produzia o universo 48 em vez de 3 num pacote de universo 3. Corrigido para o layout do spec (byte 14 = Sub-Net<<4 | Universe, byte 15 = Net) - **bug pego pelo teste de roundtrip** contra o `DmxProtocol.BuildArtNetPacket` ja existente.

### Added (2026-12-14 — gestão de telas/slices + correção de cor na UI do mapping)
- **TELAS no // MAPPING CONTEXT:** nova linha lista as telas do Advanced Output (nome, resolução e nº de slices no tooltip) com botões `+`/`−` para adicionar/remover telas — antes só existia criação automática ao abrir o overlay ou edição de JSON.
- **SLICES com `+`/`−`:** criar/remover slices na tela selecionada direto na UI (o overlay dizia "use o modelo JSON" — hint atualizado).
- **`AdvancedOutputModule`:** novos `SelectScreen`, `RemoveSlice`, `RemoveScreen` (seleção sempre com clamp) e `SetSliceColorCorrection` (brightness/contrast/RGB, clamp 0–4, `BakeRevision++` — o bake UV só refaz quando a geometria muda, mas cor entra no passe de remap por frame).
- **CORREÇÃO DE COR (slice):** expander no inspector com 5 sliders (BRIGHT/CONTRAST/RED/GREEN/BLUE, 0–200%) — os uniforms `u_map_*` já eram consumidos pelo shader de remap, faltava o controle.
- **Testes:** `AdvancedOutputModuleTests` (5) — seleção/remoção de telas e slices com clamp, color correction set/clamp/reject. Suíte **153/153**.

### Fixed (2026-12-14 — menu Ajuda não mostrava nada)
- **"Atalhos de teclado" e "Sobre" não davam feedback visível** — só escreviam uma linha no StatusText (o usuário não via nada). Agora os dois abrem conteúdo real: atalhos abrem o guia completo e Sobre abre `MessageBox` com versão/info da build.
- **Novo item "Iluminação DMX (guia)"** no menu Ajuda — abre o overlay na seção 7 dedicada a luz.
- **Guia "Como funciona" ganhou a seção 7 — ILUMINAÇÃO DMX:** explicação didática separando vídeo × luz (interface, fixture/endereço, patch/fonte, zonas LOW/MID/HI, faders // LIGHT, sonda, regra "sem som = sem luz").
- **README:** nova seção "Iluminação DMX — separada do vídeo (guia didático)" com o fluxo completo de configuração e o isolamento vídeo × luz.

### Changed (2026-12-14 — mais luz + ParLED 4 só MID+HI)
- **Brilho geral ampliado:** `out_max` do dimmer/cores subiu ~15–20% nos ParLEDs 1/2 (slow→240), 3/5 (dim→215, vermelho→250) — mais luz com o som presente.
- **ParLED 4:** removido `audio.slow` dos canais 49–64 — agora reage **só a `audio.mid` + `audio.high`** (mais forte: mid→130, high→150 por canal). Permanece branco/pastel uniforme até o mapa de canais ser descoberto (sonda Art-Net em andamento para identificar o canal azul/dimmer).
- **Sonda via Art-Net:** probes de canal agora podem ser feitos por UDP Art-Net (192.168.0.30:6454) sem conflitar com a serial — novo fluxo de diagnóstico para o Lumikit.

### Changed (2026-12-14 — ritmo: `audio.slow` desacoplado do Envelope dos shaders)
- **Causa raiz do "fica ligado":** `audio.slow` usava `AudioModule.Envelope`, cujo release ~2 s existe para os shaders e é intocável (isolamento vídeo × luz) — o dimmer herdava o rabo inteiro.
- **`audio.slow` agora = nível próprio da iluminação:** soma ponderada das bandas LOW/MID/HI já suavizadas (grave pesa 50%), attack 0,06 s / release 0,20 s — dimmer e cores pulsam **no mesmo clock das bandas**, marcando o ritmo do grave.
- **Bandas mais rápidas:** attack 0,12→0,07 s, release 0,35→0,20 s — as cores "mordem" o transiente e soltam com o decay da nota.
- **Fade de saída DMX:** attackTau 0,008→0,006, releaseTau 0,030→0,012 (×stretch) — ~0,17 s de release no SMOOTH=0,7; o último elo da cadeia também ficou rítmico. 148/148 testes.

### Changed (2026-12-14 — fade in/out sincronizado com a nota)
- **`audio.slow` (dimmer) retunado:** attack 0,30→0,10 s e release 1,2→0,45 s — o dimmer agora "abre" quando o som entra e "solta" junto com o decay da nota, em vez de ficar aceso ~2 s depois do silêncio.
- **Fade de saída DMX:** `releaseTau` 0,060→0,030×stretch (~0,43 s no SMOOTH=0,7) — metade do rabo anterior, sem reintroduzir tremulação (attack inalterado).
- **Bandas LOW/MID/HI:** release 0,45→0,35 s — as cores também soltam a nota junto com o grave. 148/148 testes.

### Changed (2026-12-14 — sem som = sem luz)
- **Removido o piso fixo (const) do dimmer dos 5 ParLEDs** — o dimmer agora é 100% reativo: `audio.slow` nos ParLEDs 1/2/4 e `audio.low` nos 3/5. Sem áudio → todos os canais em 0 → LEDs completamente apagados; o brilho só existe proporcional ao ganho do som. `audio.slow` dos ParLEDs 1/2 subiu para out_max 210 (sem piso, precisa de alcance total). 80 patches.

### Changed (2026-12-14 — ParLEDs 3 e 5: só LOW → só vermelho)
- **ParLEDs 3 e 5 (end. 33/65) simplificados:** removido o MID — agora **só acendem com grave** e **só em vermelho**. Dimmer segue o ganho do LOW (piso mínimo 20 + `audio.low`→180), R = `audio.low`→235, G/B forçados a 0 (sem violeta). Sem bumbo = praticamente apagados. 100 patches.
- **Divisão final de zonas:** ParLEDs 1, 2 e 4 = MID+HI · ParLEDs 3 e 5 = só LOW→vermelho.

### Changed (2026-12-14 — saída Lumikit PRO 2 RDM via Art-Net)
- **Projeto:** output serial COM3 (SL3000) preservado mas `enabled=false`; novo output `artnet → 192.168.0.30` (unicast UDP 6454, OpDmx v14, universo 0, 40 fps) ativado. Estado SL3000 completo salvo em `projects/sl3000-5parleds.vjs0le.json` para restauração.
- **Lumikit PRO 2 RDM:** interface Art-Net v14 com 2 universos DMX configuráveis via navegador (`http://192.168.0.30`) — saída XLR 0 deve escutar o universo Art-Net 0. Os mesmos 102 patches/5 fixtures são reutilizados (a lógica DMX é independente do transporte).

### Fixed (2026-12-14 — ParLED 4 RGBW não respondia ao app)
- **Causa:** o ParLED 4 (end. 49) é RGBW com mapa de canais diferente — o dimmer real fica fora do footprint assumido (49–55), então patches e sonda do app nunca o acendiam; só valores uniformes altos em **49–64** o ativavam (confirmado por sonda serial externa).
- **Correção:** patches reativos **uniformes nos canais 49–64** — todos recebem o mesmo valor (piso const 60 + `audio.slow`→140 + `audio.mid`→50 + `audio.high`→50, combine=add), fazendo o LED "respirar" com a música sem depender da ordem dos canais. Fixture marcado como 16ch com nota explicativa. 102 patches.
- **Divisão final de zonas:** ParLEDs 1, 2 e 4 = MID+HI (médio→violeta, agudo→branco/amarelo); ParLEDs 3 e 5 = LOW+MID (grave→vermelho, médio→violeta).
- **README:** documentado o padrão "reatividade uniforme" para fixtures RGBW de mapa desconhecido.

### Fixed (2026-12-14 — flicker residual)
- **Bandas/`audio.slow` agora suavizam por `deltaTime`** (attack/release exponencial em segundos) — antes era coeficiente por frame, então a suavidade variava com o FPS (~32 fps instável no render). Bandas: attack 0,12 s / release 0,45 s; nível lento: 0,30 s / 1,2 s.
- **ParLEDs 1–2 (LOW):** `in_max` 0,5→0,7 e `out_max` 255→210 — o grave não satura mais em todo bumbo (menos estrobo).
- Verificado: log da sessão sem erros seriais/reconexões; FPS ~32 estável; sem conflito vídeo↔DMX remanescente (sender thread dedicada + frame imutável + sinais read-only).

### Changed (2026-12-14 — zonas de frequência invertidas)
- **ParLEDs 1–2 (end. 1/17) = MID+HI:** médio→violeta, agudo→branco/amarelo; LOW removido. **ParLEDs 3–5 (end. 33/49/65) = LOW+MID:** grave→vermelho (R até 200), médio→violeta (R+B), agudo fora (G=0). 47 patches.
- *(supersede a divisão anterior: 1–2 só LOW / 3–5 MID+HI)*

### Changed (2026-12-14 — zonas de frequência por fixture)
- **ParLEDs 1–2 (end. 1/17) = só LOW:** R reage a `audio.low` (0–255), G/B forçados a 0 — vermelho no grave. **ParLEDs 3–5 (end. 33/49/65) = MID+HI:** médio→violeta (R+B), agudo→branco/amarelo (RGB); contribuição LOW removida. Dimmer idêntico nos 5 (piso 100 + `audio.slow`). 46 patches.

### Added (2026-12-14 — anti pisca-pisca)
- **Fonte `audio.slow`:** nível geral com attack ~10 frames / release ~50 próprio — feita para dimmer "respirar" sem bombear a cada transient (o `audio.level`/Envelope tem attack instantâneo). Disponível nos editores de patch (inline + subjanela DMX).
- **Bandas mais suaves:** attack das bandas LOW/MID/HI relaxado (k 0.55→0.35, release 0.12→0.08) — cores respondem à música sem estrobo por nota.
- **Projeto SL3000:** dimmer dos 5 ParLEDs migrado de `audio.level` para `audio.slow`.

### Added (2026-12-14 — bandas DMX dedicadas + fader SENS)
- **`LightingBandAnalyzer`:** LOW/MID/HI da iluminação agora usam análise própria a partir do `Spectrum` do `AudioModule` — `max(RMS da banda, pico²)` com faixas 20–250/250–2000/2000–8000 Hz. A banda antiga somava energia bruta e MID (7× mais larga que LOW) dominava; tons puros em bandas largas agora respondem forte. **Isolamento total:** `AudioModule`/shaders intocados.
- **`lighting.sensitivity` (0–4, slider `SENS` em `// LIGHT`):** escala só as fontes reativas (`audio.*`, `tracking.*`) dos patches DMX — 0% apaga a reação, 400% amplifica; `const`/`manual`/`scene` não são afetados.
- **Suavização por banda** no `UpdateMusicBands` (attack ~2 frames / release ~8) antes do fade de saída.
- **Testes:** +5 `LightingBandAnalyzerTests` (pico isolado por banda, ruído não domina, entradas inválidas) + 1 clamp de `sensitivity`/`smoothing` no `ProjectStoreTests`. Suíte **148/148**.

### Added (2026-12-14 — fade DMX + endereços reais dos ParLEDs)
- **`lighting.smoothing` (0–0,95, slider `SMOOTH` em `// LIGHT`):** fade attack/release por canal só na saída DMX — attack ~86 ms / release ~645 ms no default 0,5. Referências Aputure/Creamsource/ETC. Isolamento preservado: `audio.smoothing` e shaders intocados. `GetOutputChannel` expõe o valor suavizado p/ testes/UI.
- **Endereços reais dos 5 ParLEDs corrigidos no projeto:** dip-switch 1/17/33/49/65 (passo 16) — o projeto estava um slot à frente (17/33/49/65/81) e o endereço 81 não existe. Dimmer agora é reativo: piso 100 + `audio.level` até +155.
- **Bug — resíduo da sonda de endereço:** canais do bloco da sonda não patchados ficavam travados no último valor após expirar; `_probeFootprint` zera o bloco no Update seguinte.
- **Testes:** +3 `LightingSmoothingTests` (rampa sem salto, smoothing=0 instantâneo, sonda sem resíduo). Suíte **142/142**.

### Added (2026-12-14 — autonomia para adicionar aparelhos e parametros)
- **Editor de mapa de canais no proprio app:** modo `Custom` + tabela editavel por fixture (funcao, fonte e valor DMX de cada canal). Segue o modelo QLC+/GrandMA: Type/Mode (footprint) separado de Patch (universo+endereco), com mapa definido pelo operador. `Teste FIXO` e patches audio-reativos passam a respeitar o mapa — `Dim/R/G/B/A/W` ligam, `Strobe/Macro/Speed/Mode/Unused` ficam em 0. Schema ganha o campo opcional `channel_map` (compativel com projetos antigos).
- **Sonda de endereco na subjanela DMX:** `StartProbe/StopProbe` no `LightingModule` sobrescreve so o bloco escolhido (Dim/RGB=255, efeitos=0) por 0,2-10 s, com botoes `Testar endereco`, `Proximo (+ch)` e `Parar sonda`. Serve para descobrir qual aparelho fisico responde a 17/33/49/65/81 sem editar arquivos. Novos testes: 4 (`130/130`).

### Fixed (2026-12-14 — SL3000 / 5 ParLeds)
- **SL3000 não fazia os ParLeds reagirem:** o perfil usava Enttec Pro (`0x7E/6/.../0xE7`, 115200 8N1). Sourlight SL3000 é **Enttec Open DMX** — serial cru `250000 8N2` com break/MAB. `BuildRawDmxFrame` + `RTS/DTR` limpos após abrir a porta; log agora mostra `COM3 @250000 mode=raw-open`. Projetos antigos com `sl3000` + `enttec_pro` migram sozinhos na carga (`ProjectStore`). Testes de regressão (+3) e fontes em `REFERENCES.md`.
- **"Teste FIXO (todos ON)" apagava/sequestrava ParLeds de 7 canais:** o botão punha **todos** os canais em 255, incluindo strobe/macro/mode. Agora Dim/RGB vão a 255 e canais de efeito ficam em 0. Perfis explícitos `RGB7` (Dim,R,G,B,Strobe,Macro,Speed) e `RGB7B` (R,G,B,Macro,Strobe,Mode,Dim — mapa OFL/Stairville); legado `RGB`+7ch é normalizado para `RGB7`. 5 novos testes (`DmxFixtureProfileTests`), suíte 126/126.

### Fixed (2026-12-14 — vídeo × iluminação)
- **DMX bloqueava a thread de render e "estragava" os shaders:** com SL3000/Open DMX raw (`250000 8N2`), cada frame de 513 bytes custava ~20 ms dentro de `UpdateAll` — a mesma thread do OpenGL/shaders. O `LightingModule` agora só calcula patches/probe e **publica um frame imutável**; o I/O (Art-Net/sACN/serial, break/MAB, reopen de porta) roda na thread dedicada `Lighting-DMX`, no padrão QLC+/Open Lighting. Trocar protocolo/alvo continua derrubando e reabrindo a conexão; trocar universo/endereço/fps não. SL3000 segue exatamente no raw validado hoje.
- **`u_audio_bands[12]` não chegava aos shaders custom:** o pipeline calculava as 12 log-bands, mas o passe de shader não cacheava/localizava os elementos do array — ficavam em 0. `CacheShaderUniforms` agora registra `u_audio_bands[0..11]`; `ShaderUniformContractTests` passa a exigir `u_audio_bands[12]` em toda a `ShaderLibrary/` (mesma invariante dos outros 6 símbolos reativos).
- **`audio-rings.fs` não compilava no driver GL:** a função `hueRot` foi declarada **dentro** de `main()` — GLSL não tem funções aninhadas, então o driver rejeitava com `'{' : syntax error` e o shader ficava inerte. Helper movido para o escopo global. Novo teste `No_Shader_Defines_Functions_Inside_Main` varre a `ShaderLibrary/` atrás de definições indentadas (regressão da classe de bug, sem precisar de contexto GL na CI).
- **Testes:** +2 em `LightingSenderTests` (Update publica frame sem abrir serial na thread chamadora; disabled não publica), contract de bands e o guard de função aninhada. Suíte **133/133**.

### Added (2026-12-14 — iluminação: mistura aditiva por canal + retune ParLEDs)
- **`LightingPatch.Combine` (`"replace"` default / `"add"`):** patches aditivos somam contribuições no mesmo canal DMX sobre a base do frame (replace ou 0), clamp 0..255 — permite mistura RGB reativa (ex.: low+mid+high alimentando R/G/B ao mesmo tempo: vermelho no grave, violeta no médio, branco/amarelo no agudo). A soma é **recomputada do zero a cada Update** — nunca acumula entre frames. Ordem determinística: todos os `replace` antes de todos os `add`. Campo opcional `combine` no JSON — projetos antigos seguem válidos sem bump de schema (sanitize normaliza para `add`/`replace`). Referência da regra de ouro: QLC+/consoles usam precedência HTP/LTP por canal — a mistura acontece no software antes do byte DMX.
- **ParLEDs 2–5 retunados** (endereços 33/49/65/81, perfil RGB7): CH1 Dim = `audio.low` + piso `audio.level`; CH2 R = low+mid+high aditivos; CH3 G = mid+high; CH4 B = mid+high — grave→vermelho, médio→violeta, agudo→branco/amarelo. 48 patches no projeto de teste do SL3000.
- **Testes:** +5 `LightingPatchMixTests` (soma, não-acúmulo entre frames, base replace, last-wins, case-insensitive/inválido) + 1 normalize em `ProjectStoreTests`. O teste de não-acúmulo pegou um bug real na 1ª versão (HashSet de canais não era limpo). Suíte **139/139**.

### Changed
- **UI — rodada 1 de coerência (diagnóstico→proposta→implementação):**
  - **Inspector direito:** seções secundárias viraram `Expander` colapsáveis por padrão — `// SCHEDULE`, `// LIGHT`, `// OSC`, `// WALL`, `// PROGRAM OUT`. O header do Expander mantém label + status ("on/off"), então o estado do módulo segue visível recolhido; **auto-expansão quando o módulo liga** (scheduler/lighting/osc/program-out/wall habilitados abrem sozinhos no refresh). Fontes (CAMERA/NDI/VIDEO/KINECT), `// TRACKING`, `// LAYERS`, `// MATRIX` e `// MAPPING CONTEXT` seguem sempre abertos — trabalho diário no primeiro plano.
  - **Dedup de menus:** removidos "Tamanho dos monitores" (duplicava botões S/M/L/XL do header `// SCENES` — agora 1 clique em vez de 2) e "Painel de dispositivos…" (duplicava o menu top-level Dispositivos). Handler `OptMonitorSize_Click` removido (botões usam `MonitorSizeBtn_Click`).
  - **Decisão registrada:** PANIC duplicado (topbar + deck) mantido — redundância intencional de segurança em show.
  - **UI — rodada 2 de coerência:**
    - **`// AUDIO` avançado colapsável:** `MONITOR OUT` e `SAIDA / PROJETOR` viraram `Expander` fechados por padrão — EQ/level e setup de saída só ocupam espaço quando abertos (frequente = mixer principal; raro = routing de monitor/projetor).
    - **Parâmetros do generativo ocultos quando desligado:** `GenParamsBox` (8 sliders) some com o modo off — visível só com `G`/botão ligado; volta sozinho no refresh.
    - **Transport strip condicional:** `ChromeVt` só aparece quando há layer de vídeo na cena (resolve "barra de transporte vazia poluindo" em shows sem clipes).
    - **`PIANO POR CAMERA` colapsável:** box virou `Expander` fechado; auto-expande quando o piano liga (tecla P / toggle). Threshold/sustain/force/root/grid/escala dentro dele.
    - **`// LAYERS` — toggle de áudio por layer:** layers de vídeo ganham botão "A" na linha (acende = trilha na mix via VideoAudioBus, alimenta shaders reativos + WASAPI). Resolve a limitação do transport AUDIO (que só controla o 1º clip de vídeo). Tooltip do botão AUDIO aponta para o controle por layer.
    - **Menu Opções:** separadores visuais entre os grupos Qualidade / Mídia / Saída.
    - **`// LAYERS` subiu no inspector:** a lista de layers (`LayerListPanel`) agora fica logo após o header `// LAYERS / INSPECTOR`, antes de `// MATRIX`/`// MAPPING CONTEXT` — fluxo "escolher layer → configurar" em vez de lista soterrada após ~200 linhas de inspector.
    - **Fontes secundárias colapsáveis:** `NDI FONTES` virou `Expander` fechado (auto-expande quando a busca encontra fontes); painel `KINECT` abre fechado e **auto-expande quando `kinect.enabled`** no projeto.
    - **Nota de arquitetura:** `// MATRIX` é layer×cena (visão de cenas), não mapping de surface — permanece junto a LAYERS por afinidade correta.
    - **Pendente (rodada 5+):** medir scroll do inspector em 768p, estados vazios do MAPPING CONTEXT já existem ("sem surfaces"/"--"), considerar colapsar `// CAMERA` (lista+NDI+vídeo) quando a cena já tem fontes suficientes.

### Added
- **Subjanela `Configurações > DMX / Iluminacao...` + catálogo editável de fixtures:** perfis de interface (`SL3000`, `Lumikit Pro2 RDM`, DMX genérico, Art-Net/sACN), output, lista de equipamentos com DMX range/mapa/patches e botões **Editar/Remover selecionado**. Botão `Preset 5 ParLeds (5x 7ch)` gera fixtures e patches audio-reativos coerentes com o perfil. Permite corrigir o endereço de um ParLed sem recriar o projeto (necessário porque só 4 dos 5 endereços foram informados — `65` foi assumido).
- **Reatividade áudio→shader simbólica (`u_audio_symmetry`/`scale`/`speed`):**
  - **Mapeamento banda→símbolo em todos os shaders da biblioteca (v2, 2026-12-14):** Low (20–250 Hz) → `u_audio_symmetry` (calha/fold, **com boost perceptual**); **High (2–8 kHz) → `u_audio_scale`** (densidade/frequência espacial, **com boost perceptual**); **Mid (250 Hz–2 kHz) → `u_audio_speed`** (taxa/tempo, linear). O boost Low/High usa curva `pow(x, 0.6) * 1.5` clamped em 1, para que um pluck grave de guitarra já acenda `u_audio_scale` e o body grave já acenda `u_audio_symmetry` mesmo em volume baixo. Mid→speed fica linear para que vocais/instrumentos não estourem a rotação.
  - **Helper testável `Vj_S0le_0.Audio.AudioReactiveUniforms.Compute`** (`AudioReactiveUniforms.cs`): mesma fórmula usada nas duas pass de render (shader principal + generativo). Chão de 0.15 quando o áudio está ausente (shader não congela), clamp em 0..1, escala pela `ReactivityScale` global. Métodos `BoostLow(x)`/`BoostHigh(x)` expostos como helpers puros para visualização da curva sem precisar do pipeline completo.
  - **Aplicação sem exceção nos 6 shaders da `ShaderLibrary/`** (plasma/audio-rings/blob-field/video-datamosh/video-pointcloud/isf-gradient): cada um consome os 3 uniforms de forma idiomática. Decisões de aplicação em `DECISIONS.md` (ADR "Reatividade profunda"). As shaders usam `u_audio_symmetry` para fold/mirror, `u_audio_scale` para densidade, `u_audio_speed` para rotação — abstração semanticamente correta independente do mapeamento banda→uniform.
  - **Testes de regressão** (`AudioReactiveUniformTests.cs` — 13 casos + `ShaderUniformContractTests.cs` — 2 casos): pino do novo mapeamento (Low→sym, High→scale, Mid→speed), pino da curva boost (`BoostLow(x)`/`BoostHigh(x)` idênticos), chão, reatividade, e a regra "todo shader da `ShaderLibrary/` deve declarar os 3 uniforms" para que um shader novo sem a contract falhe o build em vez de ficar visualmente inerte.
- **Reatividade profunda — domain warping + onset burst + Andino/fractal (`[IA-minimax]` 2026-12-14):**
  - **Pipeline estendido** — 4 novos uniforms reativos em todos os caminhos: `u_audio_burst` (pico de onset × amp; explosões transitórias), `u_audio_amp` (envelope RMS pós-AGC; drive global), `u_audio_hue` (centroid espectral → rotação de hue), `u_audio_bands[12]` (log-bands 30 Hz..20 kHz; detalhe per-oitava). `AudioReactiveUniforms.ComputeAll(...)` retorna tudo numa chamada só (formula única nas duas pass). **Build/teste contract atualizado**: shaders precisam declarar `u_audio_symmetry/scale/speed/burst/amp/hue` (6 símbolos) ou o build falha.
  - **Shaders existentes rewired** (deep update, não substituição): plasma virou **domain warp 2 níveis** (warp1 por low/mid + warp2 por high/centroid, seed espectral per-oitava, burst como "punch" multiplicativo na deformação); audio-rings virou **3 camadas concêntricas** (outer/mid/inner) com per-octave tint dos 12 log bands; blob-field virou **IFS-style 2 iterações** (atractor por spectral seed); video-datamosh ganhou **block displacement** (quebra a imagem em 4×4 blocos e remapeia por bloco no onset); video-pointcloud ganhou **Z-depth** (parallax escala com amp + **burst swirl** centrado no corpo); isf-gradient virou **domain warp + hue shift por centroid**.
  - **3 novos shaders andinos/fractais**: **`chakana.fs`** (cruz andina escalonada como SDF, 3 níveis coloridos por log bands, rotaciona com bass, escala com mid, sparkle por high); **`nasca-zigzag.fs`** (zigue-zague polar + braços espirais, micro-phase per-oitava dos 12 bands, hue por centroid); **`fractal-warp.fs`** (3 níveis de domain warp empilhados, seed espectral, burst como flash radial — Mandelbrot-flavored sem custo de raymarch).
  - **Testes**: 6 novos em `AudioReactiveUniformTests` (burst formula, amp scaling, hue passthrough, logBands clamp, null handling). `ShaderUniformContractTests` agora exige os 6 uniforms em todos os shaders (invariante do build). **117/117 verde (à época)** (96 anteriores + 7 sym/scale/speed originais + 6 deep + 6 boost/novo mapping + 2 contract).
  - **Documentação**: REFERENCES.md (ISF Lacquer como referência canônica de domain warp + Andean iconografia), DECISIONS.md (ADRs "Reatividade simbólica" + "Reatividade profunda"), AI_HANDOFF.md (seção atualizada).
- **Saída de áudio com driver selecionável (schema v20; validação ASIO pendente):**
  - **`AudioOutputDevice` multi-backend:** `wasapi` (default, endpoints MMDevice — qualquer interface Windows), `mme` (waveOut legado p/ devices que o WASAPI não expõe bem) e `asio` (**NAudio.Asio 3.3.0** — `AsioOut`/`AsioDevice`, baixa latência em interfaces com driver ASIO: Focusrite, Behringer, ASIO4ALL). Todos implementam `IWavePlayer` → mesmo pipeline PCM→EQ→volume→BufferedWaveProvider.
  - **UI `MONITOR OUT`:** combo `DRIVER` (WASAPI/MME/ASIO) + combo de dispositivo re-enumerado por backend (ASIO lista nomes de driver; MME lista waveOut; ids `mme:{i}`). Troca de driver reseta o device para o default do backend novo. **Device abre na hora da seleção** (`EnsureStarted` no handler) — feedback imediato: `[AudioOut] asio playing` ou `open failed` visível no log sem precisar de mídia tocando.
  - **Validado ao vivo (log):** `asio playing 'ASIO4ALL v2'` roteando p/ Studio 24c, `wasapi 'Alto-falantes (Studio 24c)'`, `mme id='mme:0'` — os 3 backends abrem; `Ableton Push` sem o controlador conectado → erro correto "No device is connected".
  - **Schema v20:** `audio.output_driver` (default `"wasapi"` — projetos antigos migram sem backfill).
  - **Validação MIDI ao vivo:** piano por câmera → `MIDI OUTPUT` → porta virtual `Live TD` → listener python-rtmidi capturou **1.588 note on/off** (pentatônica, velocity∝movimento). **Descoberta:** `LoopBe Internal MIDI` está morta — driver existe mas o app LoopBe1 não está rodando (`loopBEMon.exe` sim); `Live TD` e `loopMIDI.exe` funcionam como loopback. CCs do tracking exigem `tracking.midi_channel >= 0` (opt-in, default -1).
- **Fase 22 — Video local com áudio / clip A/V (schema v19; validação ao vivo pendente):**
  - **`VideoAudioBus`** (`Media/`): áudio das trilhas de vídeo locais segue o playhead do clipe — decode PCM único por arquivo (async) e janela cortada por frame em `PositionSeconds` do transporte; seek/loop/in-out/ping-pong/speed sincronizam de graça. `fileRate` estimado por layer (posição/Δt suavizado); clip "once" parado → silêncio. Mix único → WASAPI out + `InjectExternalPcm` (shaders reativos leem o mesmo sinal).
  - **`VideoAudioCore.MixInto`** (puro): PCM indexado por posição absoluta com interpolação; fileRate negativo = ping-pong ao contrário.
  - **`AudioFileDecoder`**: stream de áudio escolhido por major-type (mp4 antes falhava — stream 0 é vídeo); vídeo sem trilha → "sem faixa de audio".
  - **UI**: seção `VIDEO LOCAL` no inspector (file picker multiselect, dedup, slot cascade, `audio_enabled` ON por padrão) + botão **AUDIO** no transport bar. Schema v19 `LayerData.AudioEnabled`.
  - **Testes:** 7 novos (`VideoAudioCoreTests`); suíte **96/96**.
  - **Pendente:** validação ao vivo, toggle por layer na lista, syncoffset manual, deck/playlist de pastas.

- **Fase 21 — Instrumento Audiovisual (silhueta → sinais; hardware/validação ao vivo pendente):**
  - **`SignalBusCore`** (`Tracking/`): barramento de sinais portado 1:1 do `CvSignals`/`CvEnvelope` do Circle-000 (Ctrl-v-0) — energia, densidade, velocidade do centróide, coerência entre zonas 3×2, ambiente + envelopes exponenciais (ataque 0,06s/decay 0,45s; zonas 0,9s). Duas entradas: itens centróide+área (webcam/skeleton) e níveis de zona prontos (kinect_depth).
  - **Fontes:** `webcam_motion` alimenta via blobs do BlobTrackerCore; `kinect_depth` ganhou `ZoneLevel` (fração de retorno por zona 3×2); `kinect_skeleton` usa item único de área 0,15 no torso.
  - **Motor de envelope único → 3 consumidores simultâneos:** uniforms `u_sig_*` + `u_sig_zone[0..5]` (generative `CommonUniforms` — `u_sig_energy` entra em `t_drive()` — e shaders custom), MIDI **CC24-34** (zonas + escalares envelopados), OSC `/vj/signal/*`. UI `// TRACKING` mostra o barramento.
  - **Smoke:** `SmokeWebcamMotion` com frames B/C alternados verifica energia+zonas (`webcam=ok`, `sig e=0,25 z=[…,0,75,…]`).
  - **Testes:** 7 novos (`SignalBusCoreTests`); bug pego: `readonly` em campo struct descartava mutação do envelope. Suíte **89/89**; generative 9/9 modos compilam.
  - **Pendente:** validação ao vivo, motor de síntese ASIO (backlog P2), zona→nota no PianoModule.

- **Fase 19 — Interoperabilidade (schema v18):**
  - **Ponte OSC bidirecional** (`OscModule` + codec puro `OscPacket`): UDP OSC 1.0 com suporte a bundles. Envia sinais vivos `/vj/audio/*`, `/vj/tracking/*`, `/vj/scene/*`, `/vj/gen/*`, `/vj/cinema/*` em `osc.out_hz` (default 30Hz) p/ TouchDesigner/Ableton/Resolume/etc.; recebe comandos `/vj/scene/switch`, `/vj/gen/mode`, `/vj/gen/enabled`, `/vj/cinema/{play,pause,stop,toggle}` que roteiam p/ os módulos reais. Config: host/portas/hz + ON/OFF na UI `// OSC`; schema `OscSettings` (migração sem backfill).
  - **Cobertura confirmada:** NDI (`NdiMediaSource`/`NdiSender`), MIDI e Art-Net/sACN já existiam — OSC é o protocolo que faltava p/ TD/Ableton/Blender.
  - **Testes:** 9 novos (`OscPacketTests` 6 + `OscModuleTests` 3 com loopback UDP real). Bug pego pelos testes: `WritePadded` não emitia o `\0` terminador — endereços com comprimento múltiplo de 4 corrompiam o datagrama. Suíte **82/82**.
  - **Pendente:** validação com TD/Ableton/Resolume, signals de piano/mapping/wall na saída, bundles com timetag real, Spout/Syphon (bridges nativas).

- **Fase 18 — Point Cloud (software; RGBD/hardware pendente):**
  - **Modo generativo `pointcloud`** (9º modo): nuvem de pontos 3D real em fragment shader — partículas por célula com posição 3D via hash+deriva+sinais, câmera em órbita (pan segue tracking/kinect), projeção em perspectiva (perto=maior/quente, longe na névoa), enxame converge para o centro do corpo, névoa volumétrica fbm de fundo. Auto-registra na UI `// GENERATIVE` e no `--smoke-generative` (compile ok + probe, 9/9 modos ~31fps). Aliases: `pc`, `point-cloud`, `swarm`, `starfield` etc.
  - **Docs:** ADR em DECISIONS.md + fontes em REFERENCES.md (grid-based particles, point tunnel ISF, raymarch volumétrico adiado por custo).
  - **Pendente:** `kinect:rgbd` no bridge (cor↔depth alinhada), textura `u_depth` p/ shaders, point cloud a partir de frames depth reais, raymarch volumétrico se necessário.

- **Fase 17 — Profundidade (software; hardware pendente):**
  - **Fonte `kinect_depth` no `// TRACKING`:** terceira fonte de sinais — presença/movimento/centroide/mãos derivados do stream `kinect:*` já resolvido na cena (prefere `kinect:rawdepth`, que codifica 400–4000mm em luma). Sinais **absolutos** via novo `DepthSignalCore` puro (grade 80×60): pessoa parada continua gerando presença, ao contrário do diff do `webcam_motion`. Nunca abre hardware novo (single-owner SDK v1 / arbitragem USB); sem fonte kinect em cena → `no-source` + neutro.
  - **Estudo de viabilidade RealSense/etc.:** wrapper C# oficial existe mas a Intel não distribui collaterals desde SDK 2.54.1; caminho coerente = bridge nativa KFB1 (mesmo padrão do KinectBridge). Decisão registrada em DECISIONS.md — RealSense/Azure Kinect/Orbbec só com device físico.
  - **Testes:** 7 novos em `DepthSignalCoreTests` (presença absoluta, centroide, reset, frame inválido); smoke `--smoke-tracking` estendido com caso `kinect_depth` sem hardware (`kinectdepth=ok`). Suíte **73/73**.

- **Fase 16 — Iluminação (schema v17):**
  - **LightingModule**: consolidador de iluminação com até 4 universos DMX de 512 canais em runtime; patches persistidos fonte→canal (const/audio.low|mid|high|level|onset, tracking.presence|motion|cx|cy, scene, manual) com remap in/out; master dimmer + blackout.
  - **Outputs**: Art-Net OpDmx (UDP 6454), sACN E1.31 (UDP 5568 uni/multicast), serial DMX best-effort — ~40 Hz.
  - **Pixel maps → ESP32/WLED**: `ProgramFramesReady` → downsample → packing "Multi RGB" (3ch/px, 170px/uni).
  - **UI `// LIGHT`** no inspector: ON/OFF, master dimmer, BLACKOUT, lista de outputs e patches com editor inline; persistência no projeto.
  - **Pendente:** fixture editor (perfis moving head), MIDI learn p/ canais, DDP, validação com hardware real (node Art-Net→DMX, WLED).
  - **Build**: adicionada dependência `System.IO.Ports` 9.0.0 para serial DMX.

- **Fase 15 — Instalações Interativas (schema v16):**
  - **Heartbeat** (`Install/Heartbeat.cs`): o app grava `heartbeat.json` ~1 Hz no DataDir com pid/frames/fps/health/scene — detecta processo morto E vivo-mas-congelado (frame counter parado).
  - **Watchdog** (`Install/WatchdogRunner.cs`): `Vj_S0le_0.exe --watchdog --target-exe <exe> --target-args "<args>"` — segunda instância headless que lança o target, vigia o heartbeat e reinicia com backoff exponencial 30s→5min. Parada via `watchdog.stop` no DataDir (mata target e sai). Log em `logs/watchdog.log`.
  - **Modo instalação**: `--install` = program-out fullscreen limpo + sem dialogs (console fica no monitor principal); `--install-register`/`--install-unregister` gravam/removem a entrada em `HKCU\...\Run` (boot automático sem admin).
  - **Scheduler** (`Scheduler/SchedulerModule.cs`): `scheduler.items[]` no projeto disparam por relógio de parede — `time "HH:mm"`, bitmask de dias (seg=1..dom=64), ações `scene`/`next`/`prev`/`play`/`pause`/`stop` (transporte do cinema) com crossfade normal. `IsDue`/`NextFire` públicos e testados.
  - **UI `// SCHEDULE`** no inspector: ON/OFF, lista de itens (clique seleciona, `×` remove, `+ ADD`), editor inline de horário/ação/cena/rótulo e toggles de dia; mostra próximo disparo e contador de fires. Rows reconstruídas só quando a assinatura muda (preserva foco do editor).
  - **`--freeze-at=N`** (teste): congela a UI thread após N segundos — usado no stress-test do watchdog.
  - **Docs:** README/ROADMAP atualizados — stress-test do watchdog e UI `// SCHEDULE` entregues; pendente só o gate físico de boot (`--install-register` + reboot). Registro HKCU `Run` validado em 2026-12-10 apontando para `bin\Release` (build fresco).
  - **Gate físico de boot validado (2026-12-10):** reboot real → app subiu sozinho via HKCU Run com `--install --no-dialog` (`Install=True`), projeto migrado p/ schema 16, program-out em `\\.\DISPLAY5` 1920x1080 com Wall ligado, heartbeat ~30 fps `Healthy`. **Fase 15 concluída.** Ressalva: registro aponta para `bin\Release` — em instalação real re-registrar a partir do portable estável.
- **Saída de áudio monitorada (schema v15):** o app agora **toca** o áudio — antes o PCM do arquivo local só alimentava a análise. Nova dependência **NAudio 3.3.0**: `AudioOutputDevice` (WASAPI shared mode via `WasapiPlayer`+`BufferedWaveProvider`, resample automático para a taxa nativa do endpoint, buffer 3s com `DiscardOnBufferOverflow`). Seção **MONITOR OUT** no painel // AUDIO: combo de dispositivos de render (Studio 24c, HDMI, speakers — qualquer interface com driver nativo, `(padrão do Windows)` = default), **VOL** 0–125% e EQ de 3 bandas **LOW/MID/HI** (±15 dB — biquads RBJ: low-shelf 200 Hz, peaking 1 kHz, high-shelf 4 kHz). Persistido em `audio.output_device`/`output_volume`/`eq_low_db`/`eq_mid_db`/`eq_hi_db`; device troca a quente (player reinicia no novo endpoint). Volume/EQ da saída são independentes do `_volume` do player (que afeta só a análise). Migração v14→v15 sem backfill.
- **Interruptor mestre do Kinect (schema v14, `kinect.enabled`):** botão **ON/OFF** no painel KINECT + persistido no projeto. OFF para o bridge do skeleton (sem retries, zero USB) e bloqueia fontes `kinect:*` — `MediaModule.KinectAllowed` faz `Resolve` devolver placeholder em vez de abrir o sensor, e `ReleaseKinectSources` libera streams vivos na hora. O app devolve o dispositivo ao Windows (USB livre para a webcam). `KinectModule.SetEnabled`/`Enabled`; `AddKinectLayer` recusa com hint quando OFF. Migração v13→v14 sem backfill (default `enabled=true`).

### Fixed
- **Watchdog: falso stall no boot após restart** — o `heartbeat.json` do target anterior continuava no disco e parecia "velho" até a nova instância escrever o primeiro beat (~5-10s de boot), então o watchdog matava a instância recém-lançada. Agora só conta heartbeat cujo `pid` bate com o processo monitorado. Validado em stress-test real: `--freeze-at=20` congela a UI → stall detectado em ~11s → kill → relaunch com backoff 30s→60s.
- **Pads do piano fora do rect da layer:** `TryDrawPianoPadsOnOutput` usava `GetQuad` (full-frame) + aspect da viewport, ignorando `rect_x/y/w/h` da layer — com a câmera num sub-retângulo os pads cobriam a tela inteira, "desencaixados" da imagem. Agora usa `GetLayerQuad`+`GetSourceFraming` com o aspect do rect, o mesmo transform do `DrawLayer`.
- **Faixa única não repetia:** `LocalAudioPlayer` exigia ≥2 faixas para dar loop — arquivo único parava no fim mesmo com loop ligado. Agora `_loop` controla sozinho (track única reinicia via `Next()`).
- **Freeze total ao abrir arquivo de áudio (achado no soak de 1h):** `AudioFileDecoder.TryDecodeMf` lia cada amostra via `Marshal.ReadInt16` (P/Invoke por sample) **na thread da UI** — um MP3 inteiro congelava o dispatcher por minutos (app `Responding=False`, ~114% CPU em memmove). Corrigido em 2 camadas: cópia em bulk `Marshal.Copy`→`short[]`+`AddRange` (~100× mais rápido) e decode movido para thread de trabalho — `LocalAudioPlayer.AddFileAsync` + `AudioFile_Click` async com status "decodificando..."; `--pcm-file` também assíncrono. `_channels`/`_bits` estáticos viraram locais (thread-safe). Validado com MP3 real de 6,4MB: decode ~1,4s, FPS estável durante, áudio reativo fluindo (bpm/onsets), shutdown limpo. **O soak de 1h foi invalidado por este bug (ação do usuário) — precisa ser re-executado.**

### Added
- **`u_video`/`u_video_on` nos shaders custom (.fs/.isf):** declarar `uniform sampler2D u_video;` alimenta o shader com o frame real da última layer de mídia (webcam HD User Facing/EOS Webcam Utility, NDI, Kinect, vídeo — letterboxed, mesmo `_genVideoFbo` dos modos generativos). `u_video_on` indica feed vivo para fallback generativo. Custo zero para shaders que não declaram.
- **`video-pointcloud.fs` + `video-datamosh.fs`:** nuvem de pontos real sobre o feed (grade de células, raio/cor por luminância do próprio frame — depth-through-brightness, parallax por centroide, swell por onset/beat/motion) e datamosh (shear de fatias + deslocamento vertical + RGB split por drive de áudio/corpo). Ambos com fallback generativo sem vídeo.

### Changed
- **Biblioteca de shaders reescrita sobre o contrato reativo completo:** `plasma.fs`, `audio-rings.fs` e `isf-gradient.isf` agora usam todo o conjunto de uniforms (`u_audio_level/onset/beat/centroid/rms`, `u_kinect_*`, `u_tracking_*`) em vez de so `u_audio_low/mid/high` — reagem a webcam/NDI (via audio bus + tracking), Kinect visual e skeleton de forma coerente com o proposito de arte reativa. Todos com idle fallback (movem mesmo sem sinal — convencao das comunidades ISF/TD). Novo `blob-field.fs` (assinatura Fase 14): grade de celulas que pulsa com `u_tracking_blobs`/mao/presenca e segue o centroide do corpo. Contrato documentado no README. Validado: 4 shaders compilam na GPU e smoke limpo (~28fps, health=Healthy).

### Fixed
- **KinectMediaSource — backoff adaptativo:** E_NUI_NOTCONNECTED (0x83010014) e E_NUI_NOTPOWERED (0x8301027F) sobem o retry de 4s para 20s (hardware ausente/sem energia nao volta em 4s — ~900 spawns/hora de churn num soak); volta a 4s quando frames voltam a fluir. Erros transitorios (DEVICE_IN_USE etc.) mantem 4s.
- **KinectSensorAccess — heartbeat/ready:false:** `{"ready":true,"heartbeat":true}` a cada 3s nao e' mais logado como "sensor online" (vai p/ DEBUG com frames/seen); e `ready:false` nao marcava mais Ready=true (bug latente — linhas de erro sem campo `error` ligavam o sensor fantasma).

### Added
- **Arbitragem USB webcam×kinect (MediaModule):** `webcam:*` e `kinect:*` sao mutuamente exclusivos — resolver uma classe ejeta as fontes da outra ("ultimo pedido vence"). Elimina o E_NUI_NOTPOWERED por contencao de banda/energia USB (validado no host de referencia). Sources de layers ja' resolvidas congelam ate' o proximo rebuild de cena.
- **Skeleton cede USB automaticamente (KinectModule):** `UsbCompetitorActive` (poll de `MediaModule.HasCameraDeviceSources`) suspende o bridge do skeleton enquanto qualquer fonte de camera existir no cache e retoma sozinho ao liberar; `MediaModule.DeviceClaimed` suspende o skeleton ANTES do Open do webcam (zero janela de contencao).
- **Recuperacao de drivers Kinect:** `tools/kinect-recover.ps1` (auto-elevado UAC — reinicia VID_045E via pnputil, scan-devices, opcional `-NoSelectiveSuspend`) + botao **REC** no painel KINECT que o executa elevado. Cobre "Kinect plugado mas nao reconhecido / drivers locais travados".
- **KinectBridge — diagnóstico de HRESULT:** erros de `NuiInitialize` agora incluem `"hr":"0x..."` no JSON e `hrText` mapeia `E_NUI_NOTPOWERED` ("sensor sem energia suficiente"). Usado para provar que `0x8301027F` = contenção USB webcam×kinect (ver ROADMAP Fase 17 — conflito validado).
- **Gate A — hot-unplug do program-out corrigido:** `program_out.screen_device` (DeviceName estavel) persistido no schema; `MainWindow` agora escuta `SystemEvents.DisplaySettingsChanged` e re-resolve o alvo por nome (indices do Windows sao volateis — problema documentado no forum do Resolume). Display alvo removido => feed **suspenso** (nunca cobre o console); reconexao reabre automaticamente; mudanca de resolucao/arranjo reposiciona a janela. `ApplyProgramOutConfig` passa a resolver por DeviceName no boot/load. Build 0 avisos; reteste fisico pendente.
- **Gate A — harness de medição `tools/gate-a-latency.ps1`:** roda `--program-out --out-screen N` + `--smoke-latency` por N segundos, extrai `SMOKE-SUMMARY`/latência GPU do log de sessão mais recente, flags `-PresentMon` (ETW → CSV com `MsBetweenPresents`/`InputToPhotonLatency` se presente no PATH) e `-FullscreenPrimary`. Validado na TV DISPLAY5 (10s): p50=7,21ms p95=18,50ms, 289 amostras, shutdown limpo. Objetivo: fechar Gate A primeiro na TV e reutilizar o mesmo script no projetor.
- **Fase 14.2b — `webcam_motion` vira blob tracker (ideia BlobTrack adaptada):** novo `BlobTrackerCore` puro — fundo aprendido EMA por pixel (aprende rápido onde não há diff + deriva global lenta; pixels mudados não viram fundo, com deriva mínima anti-dif-crônico), componentes conexos por BFS 4-vizinhança, filtros de área (mín. 6 px / máx. 0.72 do quadro — mesmos pisos do BlobTrack), ordenação por energia e **associação gulosa de IDs** por centróide (máx. 0.15 normalizado). Tudo em buffers reutilizados, sem alocação por frame. Sinais mantêm o contrato (`u_tracking_*`) + novo `u_tracking_blobs`; UI mostra `b=`. 7 testes unitários novos (`TrackingBlobCoreTests`). **Validação física:** smoke live 30s com `webcam:HD` — 321 frames, blobs 2–6 detectados em movimento real, fps_avg=31,3.
- **Fase 14.2 — videodança: `webcam_motion` + sinais consumidos + MIDI out:** fonte `webcam_motion` implementada — frame-differencing em grade 80x60 a ~15 Hz sobre a câmera do palco (mesma `IMediaSource` do `MediaModule.Resolve`, sem device extra nem OpenCV); emite presença/movimento/centroide X/Y e "mãos" (energia nos quadrantes superiores E/D — aproximação sem esqueleto). Sinais agora fluem como uniforms `u_tracking_presence/motion/cx/cy/hand_l/hand_r` para shaders custom (.fs/.isf), generativo (`t_drive()`/`t_presence()` no preamble; `particles` ganha drive, `signals` segue o corpo, `acid` ganha stir) e wall por célula. Saída MIDI opcional `tracking.midi_channel` (-1=off): CC20=presença, CC21=movimento, CC22=mãoE, CC23=mãoD a ~10 Hz. UI `// TRACKING` no inspector (ON/OFF, fonte, canal MIDI, SMOOTH, status ao vivo) e `RetargetCamera` sincronizado com a câmera do palco. `TrackingModule` agora recebe `MediaModule`+`MidiModule`; sanitize de `tracking.source/smoothing/midi_channel` no load + teste de regressão. `--smoke-tracking` cobre também o caminho webcam com frames BGRA sintéticos (`webcam=ok`).
- **Fase 14.1 — base de videodança (schema v13):** `TrackingSettings` (`enabled`, `source=kinect_skeleton|webcam_motion`, `webcam`, `smoothing`) com default neutro/off; `TrackingModule` opcional que reaproveita o `KinectBridge`/skeleton v1 e expõe sinais normalizados (presença, movimento, centro X/Y, mão esquerda/direita acima da cabeça) — desligado ou fonte indisponível = pass-through neutro, sem pipeline novo. `KinectSensorAccess` ganhou `GetJointsSnapshot()` thread-safe. Smoke `--smoke-tracking` injeta esqueleto sintético e verifica os sinais sem hardware. Sinais ainda não modulam render/MIDI/UI (incremento seguinte). AppVersion → `0.15.0-phase14-tracking`.
- **Teste de regressão de encoding (`SourceEncodingTests`, 4 testes):** falha o build se qualquer fonte do repositório virar UTF-8 inválido, ganhar BOM (em código/markdown), ou trouxer a sequência de mojibake — e se um script com non-ASCII perder o BOM de que o PS 5.1 precisa.
- **Reatividade de áudio estendida:** `AudioModule` agora expõe envelope attack/release (`u_audio_level`), `u_audio_peak`, `u_audio_rms`, `u_audio_centroid` (centroide espectral), `u_onset` (pulso de onset), `u_pitch_hz`/`u_pitch_conf` (autocorrelação 60 Hz–1.2 kHz) — disponíveis para shaders custom (.fs/.isf) e todos os modos generativos.
- **Auto-gain + noise gate + calibração:** `audio.auto_gain` normaliza RMS para ~0.18 (ganho 0.25x–6x); `audio.gate_threshold` atenua bandas abaixo do piso com histerese; botão **CAL** no strip // AUDIO mede 1.5 s de silêncio e fixa o piso (persistido no projeto).
- **Mídia local mp3/wav:** `AudioFileDecoder` (WAV via RIFF próprio; mp3/wma/m4a via Media Foundation SourceReader → PCM s16) + `LocalAudioPlayer` (playlist, play/pause, loop, volume) alimentam o mesmo funil de análise do microfone. UI: botões **FILE**/**PLAY** no strip // AUDIO.
- **Presets de reatividade:** combo no // AUDIO — limpa, distorcida, ambiente, percussivo, suave (ajustam smoothing/auto-gain, `audio.preset` persistido).
- **FPS cap real:** `settings.target_fps` agora pula frames excedentes no loop de render.
- **Modo generativo `precolombian` reescrito como principal:** funções de motivo procedurais baseadas em referência de museu — `chakana()` (cruz andina com 3 degraus/lado + círculo central, simetria quadripartita), `nascaZigzag()` (traços finos contínuos), `squareSpiral()` (espiral quadrada por célula), `wariChecker()` (campo axadrezado), `entoptic()` (4 classes de Klüver/Lewis-Williams: favos, teias, túneis, espirais), `serpent()` (serpente estilizada Moche revelada por presença). Paleta `andean()`: umber + ocre/terracota/vermelho/turquesa/azul-maia. Medallion de 8 células em anel; domain warp por áudio+movimento; tunel entóptico centrado no corpo via novos uniforms `u_kinect_cx/cy` (centroide corporal do Kinect).
- **Toques coerentes nos demais modos:** `signals` usa o centro do corpo (`u_kinect_cx/cy`), `geometry` usa pitch na rotação, `noise` usa centroide espectral no matiz. Aliases de nome: precol/andean/inca/tiwanaku/moche/chakana/nasca/wari/maya/ritual → `precolombian`.
- **PROGRAM OUT — saída limpa dedicada (Resolume-style):** `ProgramOutWindow` borderless fullscreen/topmost/sem cursor/taskbar no display escolhido, alimentada por readback PBO do framebuffer de composição a cada frame. A composition/master FBO agora renderiza em **resolução de programa fixa** (`program_out.width/height` — native do display, HD 1080p, QHD 1440p, UHD 4K) independente do tamanho da janela de UI; o preview faz aspect-fit (letterbox) em vez de stretch. Seção `// PROGRAM OUT` no inspector (tela + resolução + status), args `--program-out --out-screen=N --out-res=1080p|1440p|4k`, persistido em `program_out` no projeto. Panic blackout também cobre a saída dedicada. UI da tela 1 nunca é sobreposta.
- `KinectMediaSource.FrameStats` ganhou `CenterX/CenterY` (centroide do grid 80×60 de pixels acesos) → `u_kinect_cx/cy` em `DrawShader` e `SetGenerativeUniforms`; `CommonUniforms` GLSL atualizado.
- **Output transform estendido (composition-level, estilo Resolume Transform):** `OutputTransformSettings` ganha `rotation` (±180°), `mirror_x`/`mirror_y` e `crop_left/top/right/bottom` (0–0.45/lado) — persistidos no projeto e sanitizados no load. Novo `DrawOutputTransformed` aplica scale/offset/rotação/espelho/crop em vertex space (NDC calculado em C#) em **todos** os alvos — backbuffer, master preview FBO e program-present FBO — mantendo preview, saída local, program-out e gravação coerentes. Painel `// OUTPUT TRANSFORM` ganha sliders ROT, checkboxes MIRROR X/Y e CROP L/R + T/B; RESET zera tudo.
- **Program-out passa a mostrar o frame transformado:** novo `_programPresentFbo` — a composição é blitada através do output transform para um FBO dedicado na resolução do program-out, e `CaptureProgramFrame` lê esse FBO (antes lia a composição crua, sem transform).
- **Máscaras poligonais reais no Advanced Output:** o bake UV e o path direto (`maskMode=3`/`2`) agora avaliam o polígono do slice por even-odd + feather por distância à aresta em GLSL 120 (`maskPoly[32]`) — antes só o bounding rect era usado. Máscara passou a ser avaliada no espaço paramétrico do quad (correto com `input_rect` parcial). Overlay ganha wireframe magenta + vértices arrastáveis; inspector ganha `+`/`−` de pontos (aresta mais longa / vértice selecionado, mín. 3) e slider MASK FEATHER. Limite de 32 vértices por máscara.
- **Modo generativo `particles` reescrito como video-to-particles:** cada célula de uma grade é o "lar" de uma partícula que amostra cor/luma do frame de vídeo (`u_video`) — transforma qualquer vídeo/webcam em nuvem de partículas. Partículas orbitam o lar individualmente e disparam radialmente no beat/onset/Kinect (drive combinado), com gate por luminância (áreas escuras do vídeo não geram partícula) e fallback abstrato sem vídeo. Novo snapshot FBO `_genVideoFbo`: a última mídia desenhada é re-blitada por `DrawLayer` (BGRA/NV12 + letterbox) antes do passe generativo — cobre qualquer source, incluindo webcam. Densidade via SCALE, reatividade via SPEED/SEED/ALPHA existentes. Custo: 1 blit extra/frame só para modos com `u_video`.
- **Fontes visuais independentes por slice:** `source_mode` (`program`/`surface`) + `source_surface_id` em cada slice — modo `surface` desenha a mídia da mapping surface escolhida por cima do resultado do UV remap (video-wall style: cada célula com conteúdo próprio), e o bake UV pula essas slices para não sobrescrever. Path não-remap respeita o mesmo modo. Inspector ganha combo **SLICE SOURCE** listando as surfaces de mapping. Limitação: mesh warp não se aplica ao draw independente (quad homográfico).

### Fixed
- **`webcam_motion` resolvia a câmera real durante injeção de smoke:** em ticks sem frame injetado o `TrackingModule` caía no branch de resolução normal e abria/lia a câmera do palco — o smoke media o feed real em vez dos frames sintéticos. `_injectedMode` agora bloqueia `Resolve` enquanto houver sessão de injeção e auto-reseta após ~2 s sem frames.
- **Encoding corrompido no `KinectBridge/main.cpp`:** a versão do working tree tinha 5 travessões convertidas em mojibake (bytes `C3 A2 E2 82 AC E2 80 9D`) e um BOM UTF-8 acrescentado no início — resultado de uma ferramenta que leu o arquivo como Windows-1252 e gravou como UTF-8. O compilador aceitou o arquivo corrompido sem reclamar, então o defeito só aparecia no diff. Restaurado do HEAD (sem BOM, sem mojibake) com a mudança funcional preservada.
- **KinectBridge não trackeia pessoa sentada ou muito perto:** `NuiSkeletonTrackingEnable` era chamado com flag `0`, que no sensor v1 só reporta esqueleto de pessoa **em pé** — um performer sentado ou curvado era descartado silenciosamente e o app reportava `waiting-body` com ninguém no palco. Agora usa `NUI_SKELETON_TRACKING_FLAG_ENABLE_SEATED_SUPPORT | NUI_SKELETON_TRACKING_FLAG_ENABLE_IN_NEAR_RANGE` (confirmado no header do SDK v1.8, `NuiSkeleton.h:195-196`). Validação física ainda pendente (pessoa a 1,5–2 m).
- **`LEIA-ME.txt` do pacote portable saía corrompido:** `package-portable.ps1` tinha 24 caracteres acentuados mas **sem BOM**, e o Windows PowerShell 5.1 lê script sem BOM pela codepage ANSI do sistema (1252 aqui) — os acentos já entravam estragados antes do script rodar, e o arquivo gerado saía com mojibake dentro de `dist/`. O script ganhou BOM UTF-8; o mesmo vale para `vj-test.bat` (3 caracteres). Scripts com non-ASCII **exigem** BOM no PS 5.1.
- **`System.Drawing.Common` transitivo com CVE-2021-24112:** `SharpGL.SceneGraph` exige exatamente a 4.7.0, que o scanner marca como Critical. Pinado em 9.0.23. Ver a nota de severidade no ADR em `DECISIONS.md` — o DLL embarcado vinha do runtime pack WindowsDesktop (já corrigido), então o pin é higiene de dependência, não um risco em produção.
- **Índice do Git com fim de linha inconsistente:** 83 arquivos LF, 18 CRLF e 1 misto, o que fazia o git avisar "LF will be replaced by CRLF" a cada edição. Normalizado com `.gitattributes` (`* text=auto`, `eol=crlf` explícito para `.bat`/`.ps1`/`.cmd`) + `git add --renormalize .`.
- **MSVC lia a fonte pela codepage do sistema:** `build.bat` do KinectBridge não passava `/utf-8`, então o `main.cpp` (6 travessões U+2014) era interpretado como CP1252. Adicionado `/utf-8`.
- **Program-out preto com UV Remap ativo:** `RenderProgramPresent` só era chamado no branch `compBound`; no caminho `remapPath` (Advanced Output + UV lookup) o FBO de present nunca era renderizado e a janela dedicada ficava preta. Agora o present do program-out roda também no branch remap.
- **Slices do Advanced Output invisíveis (homografia invertida):** `TryComputeInverseHomography` resolvia a DLT no sentido UV→NDC, mas o shader precisa de NDC→UV — todo fragment caía no `discard` de UV fora de [0,1]. Corrigido trocando as correspondências na DLT; teste de regressão `AdvancedOutputMathTests` adicionado.
- **COMPOSITION monitor incoerente com a saída:** o card lia o `_compositionFbo` cru (sem output transform) enquanto o program-out e o present local mostram o frame transformado. O monitor agora lê o `_programPresentFbo` — o mesmo FBO do program-out, pixel-idêntico por construção; o present é renderizado todo frame para alimentar o monitor (fallback para o FBO cru se o present falhar; blackout limpa o target).
- **Painéis sobrepostos ao LIVE OUTPUT:** o `GlControl` cobria a janela inteira (`RowSpan=3`) e os paineis renderizavam por cima do vídeo. O controle GL + viewfinder (`ChromeVf`) agora vivem dentro de `LiveOutputArea`, na coluna central do workspace — o viewport OpenGL fica confinado à área de vídeo e os overlays de mapping clipam corretamente (SharpGL dimensiona o viewport pelo RenderSize do próprio controle).

### Changed
- **Regra de ouro Multi-IA em `AGENTS.md`:** antes de editar, ler README+ROADMAP+CHANGELOG e checar git; nunca contradizer roteiro/trabalho de outra IA sem justificativa registrada; toda mudança atualiza CHANGELOG e commita com prefixo `[IA-nome]`; propostas de melhoria vão para `## 💡 Sugestões` e conflitos para `## ⚔️ Conflitos` no `AI_HANDOFF.md` (seções criadas) — dúvidas perguntam, conflitos aguardam o humano.

### Added — clareza da interface (fatia 2026-12-15, `[IA-opencode]`)
- **Vocabulário PREVIEW × COMPOSITION corrigido na UI:** cards passam a dizer `PREVIEW / CONSOLE — ESPELHO DA COMPOSITION` e `COMPOSITION / PROGRAMA — O QUE VAI À SAÍDA`; placeholders `PRIVATE/EDIT`, `SOURCE + FX` e `MAPPING OUTPUT` removidos por contradizerem `RenderModule.MirrorCompositionToMaster` e `PreviewCompositionTests`. `RefreshDualMonitors` agora escreve `programa · ...` e `espelho da composition · cópia sincronizada/desatualizada`.
- **GO LIVE é ação, não modo:** o botão diz `VOLTAR` quando a saída já está em fullscreen e ganha tooltip dinâmico explicando que envia a COMPOSITION ao projetor sem trocar de cena. Texto antigo `GO LIVE alterna preview->program` removido da ajuda.
- **MATRIX autoexplicativa:** título `// MATRIX · LINHA=LAYER / COLUNA=CENA`, legenda inline (`Clique no número do topo para ativar a cena; clique na célula para selecionar a layer`), cabeçalho `LAYER ↓` e tooltips por célula com cena/layer; `sem colunas ou layers` → `sem cenas ou layers`. Banco lateral passa a `// CENAS / MONITORES`.
- **Ajuda didática reestruturada em 8 seções** com ordem de operação do show e um mapa "como ler a tela"; `Ajuda`, `Atalhos` e `DMX` agora saltam para seções diferentes do mesmo `HelpOverlay` (`ShowHelp` + `BringIntoView`) em vez de abrirem sempre o topo. Seção DMX reforça que a ponte entre luz e vídeo são apenas os sinais de entrada.
- **Teste de regressão `UiLabelContractTests` (3 testes):** congela os rótulos do contrato de render, a explicação da matriz e os saltos do menu de ajuda.

### Fixed — clareza da interface (fatia 2026-12-15, `[IA-opencode]`)
- **Diagnóstico geral dos controles:** varredura automatizada confirmou **160 handlers referenciados no XAML, 0 ausentes no code-behind e 0 botões sem ação** (os 4 sinalizados eram falso positivo do parser). Não havia handler morto remanescente após a remoção de `CfgWall_Click`; a confusão era de vocabulário, não de wiring.

### Verification — clareza da interface (fatia 2026-12-15, `[IA-opencode]`)
- `dotnet build Vj_S0le_0/Vj_S0le_0.csproj -c Release -o %LOCALAPPDATA%\Temp\opencode\vj-ui-clarity -p:UseSharedCompilation=false` → **0 avisos / 0 erros**.
- `dotnet test ... -c Release` no repositório original: bloqueado por `MSB3027/MSB3021` — `Vj_S0le_0.exe` PID 21948 (instância elevada) mantém o apphost; `Stop-Process`/`taskkill /F` retornaram "acesso negado" (usuário autorizou o encerramento, mas o SO não permitiu). Validação real feita em cópia isolada (`%LOCALAPPDATA%\Temp\opencode\vj-full-check`): **177/177 aprovados**. Aviso pré-existente `xUnit1013` em `QlcExportTool.cs` (WIP de outra IA) permanece.

## [0.14.1-phase1-gate] - 2026-12-07

### Added
- **Monitoramento de recursos no motor (Fase 1):** a cada amostra de FPS o `MainWindow` lê `Process.HandleCount` e `Process.Threads.Count`; o `[SMOKE-SUMMARY]` agora traz `handles=last:first:delta` e `threads=last:first`, e o log `[SMOKE] resources` mostra min/max.
- `tools/smoke-phase1.ps1`: campo `handles_delta` por ciclo, média no fim e falha quando o crescimento passa de `-HandleGrowthLimit` (padrão 120).
- `tools/smoke-phase1.ps1 -IsolateData`: cada ciclo usa um `--data-dir` próprio (não herda projeto/wall salvos de sessões anteriores).
- `REFERENCES.md`: seção "Onde pedir ajuda" com comunidades VJ/dev e template objetivo de post (stack + números + log).

### Fixed
- **Deadlock do harness de smoke (Fase 1):** o script redirecionava stdout/stderr para pipes e nunca os lia; quando o buffer enchia (~4 KB, após o init dos módulos) o app bloqueava no write e o smoke "travava" sem escrever `[SMOKE-SUMMARY]`. Agora os streams são drenados de forma assíncrona e gravados em arquivo.

### Verified
- Smoke Fase 1 (10 ciclos, 5 s, `-IsolateData`): **10/10 `clean=True`, `handles_delta=0` em todos**, threads 25–26 estáveis, `ALL OK`.
- Smoke 70 s fullscreen 1080p (GTX 1650 forçada): `fps_avg=59,77`, `handles=813:797:16`, `shutdown clean`.
- Smoke 70 s fullscreen 1080p na saída 2x2 (60 Hz): `fps_avg=56,07`, `handles=798:804:-6`, `shutdown clean`.
- Canvas 4K (3840x2160@30): `fps_avg=59,28`, os 4 quadrantes com imagem (100% de pixels não-pretos).
- Latência de GPU: `p50_ms=0,38`, `p95_ms=0,84` — a GPU não é o gargalo; o teto de ~60 FPS vem do DWM/vsync da saída de 60 Hz.
- Comparativo Intel UHD x GTX 1650: janela 1440x810 `66,68` → `96,27` FPS; fullscreen na saída 2x2 `41,74` → `58,66`.

## [0.14.0-phase20-wall] - 2026-12-04

### Added
- **Video Wall / Multi-screen** (Fase 20): `WallSettings` no schema **v11** (`enabled`, `screens[]`, `scenes[]`, `quadrants`).
- `OutputModule.SetWall`: janela estica sobre a união das telas selecionadas e expõe `WallCells` (retângulo por tela); re-aplica em display-change; `Apply`/`SetFullscreen` ignorados enquanto wall ativo.
- `RenderModule.SetWallCells`/`RenderWall`: um viewport+scissor por célula, cada uma compondo uma cena via `SceneModule.LayersForScene` (cache por índice, transporte de vídeo aplicado).
- Modo `quadrants`: 4 células no viewport atual sem telas extras (preview/teste ou saída 4K única).
- Tecla `W` liga/desliga; args `--wall`, `--wall-screens=`, `--wall-scenes=`, `--wall-quads`; config persistida e re-aplicada no startup.
- Smoke `--smoke-wall` + campo `wall=` no summary.

### Verified
- Build Debug: 0 avisos, 0 erros.
- `--smoke-wall --smoke-seconds 10` -> `wall=ok:cells=4:health=Healthy`, `fps_avg=65,07`, `shutdown clean`. Wall persistido também validado: `screens=[1]` aplicado automaticamente no boot.

## [0.13.1-generative-precolombian] - 2026-12-04

### Added
- **Modo generativo `precolombian`** (5º modo): mandala andina psicodélica com simetria chakana (fold angular em 8–14 setores por `u_seed`), fret escalonado Wari/Tiwanaku em registros radiais, volutas em espiral e estrelas de 8 pontas Moche, paleta terrosa (terracota/ocre/ouro/turquesa/creme) animada por registro.
- Aliases: `precol`, `andean`, `inca`, `tiwanaku`, `moche`, `chakana`. Sem codigo novo no renderer — reusa o contrato de uniforms da Fase 11.
- `REFERENCES.md`: secao da varredura com chakana, stepped fret Wari, iconografia Moche e paleta andina.

### Verified
- `--smoke-generative --smoke-seconds 20` -> `generative=ok:modes=noise,geometry,particles,feedback,precolombian:probes=px=62,190,34|px=64,17,17|px=80,102,127|px=12,0,18|px=107,141,126:persist=ok`, `fps_avg=99,39`, `shutdown clean`.

## [0.13.0-phase13-videoart] - 2026-12-04

### Added
- **Videoarte** (Fase 13): `Media/IVideoTransport.cs` — transporte por layer com modos `once`/`loop`/`pingpong`, regiao in/out (A-B loop), velocidade 0.25–4x, `SeekTo` e `PositionSeconds`.
- `MediaFoundationVideoSource`: seek via `IMFSourceReader.SetCurrentPosition`, ping-pong por passo reverso por frame, pacing por velocidade, restart no EOF conforme modo. Fallback WPF `VideoMediaSource` implementa o mesmo contrato (position/seek/loop/speed).
- `LayerData` ganhou `loop`/`in_point`/`out_point`/`speed`; schema JSON **v10** com migracao v9->v10.
- `SceneModule.ApplyTransport` aplica o transporte por frame nas layers de video (no-op quando nada muda).
- Smoke `--smoke-videoart` + campo `videoart=` no `[SMOKE-SUMMARY]`: adiciona layer de video com ping-pong 0–2s, mede posicao/reversao e faz round-trip save/reload.

### Fixed
- **Crash NV12 em layer de cena** (`0xC0000005` em `UploadNv12`): causa raiz era `GL_UNPACK_ALIGNMENT=4` (default) com plano UV byte-packed de largura impar — o driver lia alem do buffer. Correcao: `PixelStore(UNPACK_ALIGNMENT,1)` antes dos uploads NV12 e `TryConsumeNv12` devolvendo clones dos planos (a thread de decode mantem ownership de `_yPlane`/`_uvPlane`).

### Verified
- Build Debug: 0 erros (Release bloqueado por exe em uso).
- `--smoke-videoart --smoke-seconds 14` -> `videoart=ok:pos=0,8..2,0s:reverse=True:persist=ok`, `fps_avg=88,92`, `shutdown clean`, NV12 1114x598.

## [0.12.0-phase12-cinema] - 2026-12

### Added
- **Live Cinema** (Fase 12): `Cinema/CinemaModule.cs` — playhead persistido que dispara cues no cruzamento do tempo (`time - lead`, lookahead estilo LTCue).
- Acoes de cue: `scene.switch` (indice), `layer.opacity` (indice + `value` 0..1), `generative.mode` (modo ou `off`). `AddCue`/`AddCueAtBeat` (BPM), `RemoveCue`, `NextCue`, `FireNextCue` (GO manual), `Play/Pause/Stop/TogglePlay/Seek`.
- Transporte: `C` play/pause, `N` = GO do proximo cue; `loop` reinicia; fim pausa e marca dirty; estado `playing`/`position` persistido (retoma a sessao como 404 TimeCode).
- Schema JSON **v9**: bloco `cinema` (`enabled`, `playing`, `position`, `loop`, `bpm`, `cues[]` com `id/time/action/target/value/lead`); migracao v8->v9 (`AppVersion=0.12.0-phase12`).
- HUD ganha linha Cinema (estado, pos/duracao, cues, disparados, proximo cue); arg `--cinema`; smoke `--smoke-cinema`.
- `REFERENCES.md`: secao "Fase 12" com 404TimeCode, LTCue, OSC See, TAS Timeline, VJ-Link, Visualz, CueSync, Millumin, Cuely e TouchDesigner Timeline.

### Verified
- Build Release: 0 avisos, 0 erros.
- `--smoke-cinema --smoke-seconds 14` -> `cinema=ok:pos=0,0s:fired=4:last=generative.mode:off@3,5s=ok:scene=0:gen=False:persist=ok`, `fps_avg=106,81`, `shutdown clean`. Log mostra os 4 cues disparando nos tempos certos (`[Cinema] cue ...=ok`) e `end of timeline`.

## [0.11.0-phase11-generative] - 2026-12

### Added
- **Arte Generativa** (Fase 11): `Generative/GenerativeModule.cs` com quatro modos GLSL embutidos — `noise` (fbm + domain warp + paleta coseno), `geometry` (SDF procedural: caixas rotativas, triangulo, aneis, grade), `particles` (campo de particulas por hash em grade, 3 camadas) e `feedback` (buffer anterior via FBO ping-pong RGBA8, decay `u_trail` 0.80-0.985 + injecao de ruido/audio).
- Contrato de uniforms compartilhado com a Fase 10 (`u_time`, `u_delta`, `u_resolution`, `u_alpha`, `u_audio_low/mid/high`) mais `u_seed`, `u_scale`, `u_speed`, `u_trail` e `u_prev` (feedback). Bandas do `AudioModule` modulam cor/intensidade nos quatro modos.
- `RenderModule`: compilacao sob demanda por `Revision`, desenho fullscreen com blend sobre a cena e sob os shaders, FBOs ping-pong dedicadas para feedback (separadas dos FBOs de crossfade), probe `ReadPixels` para smoke e limpeza no shutdown. Nenhuma alocacao por frame.
- Tecla `G` cicla `off -> noise -> geometry -> particles -> feedback -> off` e persiste; HUD ganha linha Generative (modo, estado, alpha, speed).
- Schema JSON **v8**: bloco `generative` (`enabled`, `mode`, `speed`, `scale`, `seed`, `trail`, `alpha`); migracao automatica v7->v8 (`AppVersion=0.11.0-phase11`).
- Args: `--generative` (liga) e `--smoke-generative` (4 modos + sonda de pixel + round-trip do schema).
- `REFERENCES.md`: secao "Fase 11" com Rotroscop-Art e Circle-000 (repos do artista) + ShaderToy/glslViewer/ISF/Fosfora/recur_web/TouchDesigner.
- `COMUNIDADE.md`: texto de compartilhamento para forums/comunidades VJ e Patreon.

### Verified
- Build Release: 0 avisos, 0 erros.
- `--smoke-generative --smoke-seconds 16` -> `generative=ok:modes=noise,geometry,particles,feedback:probes=px=62,190,33|px=64,17,17|px=80,102,127|px=12,0,18:persist=ok`, `fps_avg=88,00`, `shutdown clean`, GL 4.6.0 Intel UHD. O smoke pegou e corrigiu um erro de GLSL no modo geometry (`abs(vec2)` usado como float na grade) antes do commit.

## [0.10.0-phase10-shaders] - 2026-12-04

### Added
- **Shaders GLSL/ISF** (Fase 10): `Shaders/ShaderModule.cs` com biblioteca em `BaseDirectory/shaders` (`.fs`, `.frag`, `.glsl`, `.isf`), recarregavel em runtime.
- Contrato de fragment shader proprio: `u_time` (s), `u_resolution` (px), `u_alpha` (blend 0..1), `u_audio_low/mid/high` (bandas da Fase 9).
- **ISF Generator**: header `/* { ... } */` parseado (DESCRIPTION, CATEGORY, INPUTS); `TIME`, `RENDERSIZE`, `DATE`, `PASSINDEX` e inputs `float`/`bool`/`long` viram uniforms; filtros com imagem/audio sao rejeitados com mensagem clara.
- Compilacao/link sob demanda dentro de `RenderModule.Render()` (contexto GL atual), log do compilador exposto no `ShaderText` do HUD e no log; programa antigo e liberado ao trocar de shader.
- Desenho fullscreen com blend sobre a cena (antes dos overlays de piano/audio), tecla `S` cicla a biblioteca (`off -> 1..N -> off`) e persiste o arquivo ativo.
- **Biblioteca recursiva**: a varredura entra em subpastas (packs no estilo `ISF-Files`/colecoes), e o arquivo ativo e religado por caminho relativo apos a recarga.
- **Hot reload** (~1 s): `ShaderModule.Update` compara carimbos de todos os arquivos e do diretorio; ao editar/salvar um shader a biblioteca recarrega, o ativo e recompilado e a cena segue rodando.
- **Aliases de compatibilidade** no `RenderModule`: `u_delta`, `u_frame`, `u_date` (glslViewer) e `iTime`, `iResolution`, `iFrame`, `iDate` (Shadertoy), alem dos nomes do contrato proprio e do ISF; o tipo declarado (float vs int) e consultado com `GetActiveUniform` para enviar a chamada correta ao frame.
- Schema JSON **v7**: bloco `shader` (`enabled`, `file`, `alpha`); migracao automatica v6->v7 (`AppVersion=0.10.0-phase10`).
- Biblioteca de exemplo no repo (`ShaderLibrary/`) copiada para `shaders/` no output: `plasma.fs`, `audio-rings.fs`, `isf-gradient.isf`. O CSProj passou a usar `Content` explicito com `CopyToPublishDirectory`, limitado as extensoes de shader e preservando subpastas via `%(RecursiveDir)`.
- Args: `--shader <arquivo|nome>` (importa do caminho ou seleciona da biblioteca e liga), `--shader-dir <pasta>`, `--smoke-shader`.
- Smoke `--smoke-shader` com shaders sinteticos em pasta temporaria: pass (cor solida), ISF (cor solida via RENDERSIZE/TIME), **alias** em subpasta `pack/` (branco so se `iResolution`/`iTime`/`u_delta`/`iFrame` chegam), **hot reload** (arquivo reescrito em disco e sonda do novo pixel) e fail (erro de sintaxe), com sonda `ReadPixels` e checagem de persistencia.

### Verified
- Build isolada `%TEMP%\vjdiag14`: 0 avisos, 0 erros.
- `--smoke-shader` (v1, `--smoke-seconds 13`) -> `shader=ok:lib=3:pass=ok:probe=px=51,204,102:isf=ok:isf_probe=px=25,51,229:fail=ok:persist=ok`, `fps_avg=83,95`, `shutdown clean`.
- Build isolada `%TEMP%\vjdiag15` com recursao/hot reload/aliases: 0 avisos, 0 erros.
- `--smoke-shader --smoke-seconds 20` -> `shader=ok:lib=4:pass=ok:probe=px=51,204,102:isf=ok:isf_probe=px=25,51,229:alias=ok:alias_probe=px=255,255,255:hot=ok:hot_probe=px=229,51,25:fail=ok:persist=ok`, `fps_avg=84,50`, `shutdown clean`; log mostra `hot reload active=smoke-pass.fs` + `library reloaded entries=4`.
- `--shader isf-gradient.isf` -> `compile ok`, `shutdown clean`; abertura seguinte sem args reativou o ISF persistido (`active=isf-gradient.isf`) e recompilou limpo; `--shader plasma.fs` na biblioteca real (3 exemplos) idem.
- Regressoes em schema v7: `--smoke-audio` -> `audio=ok:...:onsets=8:bpm=120,0`; `--smoke-midi` -> `midi=ok:...:lat_ms=3,637`; `--smoke-piano` -> `piano=ok:...:decay_ticks=6`.
- Empacotamento revalidado apos tornar os shaders `Content` explicito: build isolada `%TEMP%\vjdiag-agent-fix` e `dotnet publish` para `%TEMP%\vjdiag-agent-publish` copiaram `shaders/plasma.fs`, `audio-rings.fs` e `isf-gradient.isf`; `--shader plasma.fs` -> `library entries=3`, `compile ok`, `shutdown clean`.
- Ajuste de tipo: `iFrame`/`u_frame`/`PASSINDEX` declarados `float` recebem `glUniform1f`, declarados `int` recebem `glUniform1i` (antes um comando inteiro em uniform float deixava o valor em 0 e a sonda alias caia para `255,255,0`).
- Gate fisico: validar shaders com projetor/saida real e criar shaders de autoria (a biblioteca atual e demonstrativa).

## [0.9.0-phase9-audio] - 2026-12-04

### Added
- **Audio Reativo** (Fase 9): `Audio/AudioInterop.cs` (winmm waveIn: caps, open com CALLBACK_FUNCTION, prepare/add/start/stop/reset/close, WAVEHDR/WAVEFORMATEX) e `Audio/AudioModule.cs`.
- Captura PCM 16-bit mono a **48 kHz** (fallback 44,1 kHz pelo `dwFormats`), 3 buffers de 1024 amostras; callback apenas converte/copia para um ring protegido e re-adiciona o buffer; analise na thread de UI.
- FFT **radix-2 propria** (sem dependencia nova) com janela Hann 2048; espectro de 1024 bins; bandas low 20-250 Hz, mid 250-2000 Hz, high 2000-8000 Hz; RMS do buffer de analise.
- **Onsets** por spectral flux com limiar adaptativo e cooldown de 150 ms; **BPM** pela mediana dos ultimos 8 intervalos de onset.
- Overlay GL de 64 barras log-espacadas (escala por `gain`), desenhado pelo `RenderModule` quando o modulo esta ativo e `show_overlay` ligado.
- Schema JSON **v6**: bloco `audio` (`enabled`, `input_device`, `gain`, `smoothing`, `fft_size`, `show_overlay`); migracao automatica v5->v6 (`AppVersion=0.9.0-phase9`).
- Teclado: `A` alterna a entrada de audio (persistido). HUD: linha Audio (taxa, fft, rms, bandas, onsets, BPM, dispositivo).
- Args: `--audio`, `--audio-in <indice|trecho>`, `--list-audio` e `--smoke-audio` (sinal sintetico sem hardware).
- Fechamento seguro do dispositivo: flag `_closing` + espera limitada do callback em voo antes de `waveInStop/Reset` (re-adicionar buffer dentro do callback durante o reset travava a winmm).

### Verified
- Build isolada `%TEMP%\vjdiag13`: 0 avisos, 0 erros.
- `--smoke-audio --smoke-seconds 12` -> `audio=ok:rate=48000:fft=2048:onsets=8:bpm=120,0:low=0,610:mid=0,003:high=0,000:rms=0,329:persist=ok:dev=synthetic`, `fps_avg=94,90`, `shutdown clean`.
- `--audio` com `Linha (Studio 24c)`: `Input open ... rate=48000 buffers=3x1024`, primeiro buffer em ~14 ms, `blocks=269` em ~5,7 s, `Input closed`, `shutdown clean`.
- Regressao `--smoke-midi` -> `midi=ok:...:lat_ms=2,430`; `--smoke-piano` -> `piano=ok:...`.
- Gate fisico pendente: musica real (bandas/onsets/BPM ao vivo) e uso de `--audio-in` com a interface.

## [0.8.0-phase8-piano] - 2026-12-04

### Added
- **Modo Piano** (Fase 8): `Piano/PianoModule.cs`, port do Webcam Piano v1.5 (Memo Akten, GPL-3.0) para os modulos de webcam/MIDI do projeto. Frame differencing em 160x120 a **15 Hz**, grade de pads 8x6, normalizacao por area da celula, decay por tick, nota = root + oitava*12 + intervalo da escala (7 escalas: chromatic, diminished, pentatonic, pentatonic_chromatic, major, minor, hicaz).
- Schema JSON **v5**: bloco `piano` (`enabled`, `webcam`, `grid_x`, `grid_y`, `root_note`, `scale`, `threshold`, `decay`, `velocity_mult`, `channel`, `flip_horizontal`); migracao automatica v4->v5 (`AppVersion=0.8.0-phase8`).
- MIDI de notas: `SendNoteOn`/`SendNoteOff` por pad com velocity derivada do movimento; estado muda apenas em transicao (sem retrigger por frame); `all notes off` em disable/shutdown; contadores `NoteOn/NoteOff/SendAttempts/SendFailures`.
- Overlay GL dos pads (amarelo, alpha proporcional ao valor) desenhado pelo `RenderModule` quando o Piano esta ativo.
- Teclado: `P` alterna o Piano; com ele ativo `[`/`]` ciclam a escala e `-`/`+` deslocam a raiz em uma oitava (sem auto-repeat).
- Args: `--smoke-piano`, `--piano` (liga na abertura) e `--piano-webcam <spec>` (camera propria do Piano; default = camera do app).
- `--smoke-piano` com frames sinteticos (sem camera): valida note on, note off por decay, retrigger, all-notes-off, persistencia no schema v5 e envio pela saida MIDI.
- HUD: linha `Piano` (estado, grade, escala, raiz, canal, fonte, notas on/off, ativas, ultimo evento).

### Verified
- Build isolada `%TEMP%\vjdiag11`: 0 avisos, 0 erros.
- `--smoke-piano --smoke-seconds 10` -> `piano=ok:grid=8x6:scale=pentatonic:note=36:on=ok:off=ok:retrigger=ok:alloff=ok:persist=ok:send=ok:on_count=4:off_count=4:decay_ticks=6`, `fps_avg=93,43`, `shutdown clean`.
- Regressao `--smoke-midi --smoke-seconds 12` em schema v5 -> `midi=ok:in=3:out=4:maps=2:persist=ok:scene=ok:fader=ok:learn=ok:map=ok:name=ok:send=ok:lat_ms=1,921`, `piano=na`, `shutdown clean`.
- Gate fisico pendente: camera real + sintetizador/DAW (`--piano` ou `P`), confirmar notas/velocity e all-notes-off.

## [0.7.2-phase7-midi-ids] - 2026-12-04

### Added
- Nomes de notas/pads pelo protocolo oficial por familia de controlador (`MidiModule.NoteNameForDevice`): APC40 (clip 1-5 x track, scene 1-5, arm/solo/activator/select/stop clip, master select, stop all) e APC Key 25 (grade 5x8 `pad rNcM`, laterais 1-8, cenas 1-5). Learn, log e linhas do MIDI MAP passam a mostrar o nome fisico (`learned note:53 ... (clip 1 track 1)`), sem mudar o schema v4.
- Abertura automatica prefere controlador fisico (`APC40` > `APC Key 25` > `APC MINI`) quando nenhum `--midi-in` foi pedido; `--midi-in` explicito continua mandando. Log `[MIDI] auto-selected input: <dispositivo>`.
- `--smoke-midi` ganhou o check puro `name=ok` (APC40 note 53/82 e APC Key 25 note 0/39 contra a tabela do protocolo).

### Verified
- Build isolada `%TEMP%\vjdiag10`: 0 avisos, 0 erros.
- `--smoke-midi --smoke-seconds 12` -> `midi=ok:in=4:out=5:maps=2:persist=ok:scene=ok:fader=ok:learn=ok:map=ok:name=ok:send=ok:lat_ms=3,494`, `shutdown clean`, `fps_avg=87,55`.
- Log da mesma corrida: `auto-selected input: Akai APC40` e `input opened: Akai APC40` — o app deixou de abrir o `LoopBe Internal MIDI` por padrao.

## [0.7.1-phase7-midi-map] - 2026-12-04

### Added
- MIDI MAP (`Ctrl+M`): overlay lista cenas e opacidades da cena ativa; clicar num parametro arma o learn e a proxima mensagem MIDI vira o mapeamento daquele alvo; `×` remove os mapeamentos do parametro. Mesmo schema v4.
- `MidiModule.ArmLearnParameter`/`MidiLearnTarget.Parameter`: learn generico por acao+alvo; `MappingsFor`, `RemoveMappingsFor`, `DescribeControl` e evento `MappingsChanged` para a UI.
- Teclado: `Ctrl+M` alterna o mapa; com o mapa aberto `Esc` sai e as demais teclas ficam bloqueadas (evita trocar cena por engano durante o learn).

### Verified
- `--smoke-midi --smoke-seconds 12`: `midi=ok:in=4:out=5:maps=2:persist=ok:scene=ok:fader=ok:learn=ok:map=ok:send=ok:lat_ms=2,657`, `shutdown clean` (build isolada `%TEMP%\vjdiag8`).
- `map=ok` exercita `ArmLearnParameter("scene.switch",0)` + captura de CC75 + `RemoveMappingsFor` (1 removido) no mesmo smoke.
- Teste fisico APC40: fader 1 (CC7 ch1) aplica opacidade (`Dirty: midi-fader` continuo no log, FPS 95-128); MAP operado por teclado e mouse; sessao encerrada limpa (`received=1586 applied=308`, 5 mapeamentos salvos em schema v4). Gate 7 fica parcial por decisao do autor: pads/`apply scene.switch`, hot-plug e reabrir pendentes.

## [0.7.0-phase7-midi] - 2026-12-04

### Added
- Schema de projeto v4: `midi.input_device`, `midi.output_device` e `midi.mappings` (id, controle `cc`/`note`/`pc`, numero, canal, acao `scene.switch`/`layer.opacity`, alvo); migracao v3->v4 automatica.
- `MidiInterop`: P/Invoke winmm (enumeracao, `midiInOpen` com callback, `midiInStart/Stop/Reset/Close`, `midiOutOpen`, `midiOutShortMsg`, reset/close).
- `MidiModule`: callback apenas enfileira (`MIM_DATA`), fila drenada no `Update` da UI thread; aplica mapeamentos (troca de cena por note/PC/CC>=64, opacidade por CC com dirty throttled de 500ms); MIDI Learn captura a proxima mensagem e persiste; hot-plug por poll de 2s reabrindo entrada/saida quando a contagem muda ou o handle cai; envio de CC/note/PC pela saida; contadores e latencia fila->dispatch.
- `SceneModule.SetLayerOpacity` para fader ao vivo.
- UI: tecla `L` arma learn de opacidade, `Ctrl+1..8` arma learn de troca de cena, `Esc` cancela; HUD mostra dispositivos, mapeamentos e estado LEARN.
- `--smoke-midi`: grava dois mapeamentos, valida persistencia, injeta note-on/CC na mesma fila do callback, confere troca de cena e opacidade, captura um learn, envia pela saida (se existir) e limpa tudo ao final.

### Verified
- `--smoke-midi --smoke-seconds 12`: `midi=ok:in=3:out=4:maps=2:persist=ok:scene=ok:fader=ok:learn=ok:send=ok:lat_ms=1,476`, `shutdown clean`.
- Dispositivos reais detectados: `LoopBe Internal MIDI` (entrada), `Microsoft GS Wavetable Synth` (saida); `SendControlChange` retornou sucesso.
- Cleanup: projeto final com `mappings: []`, `active_scene=0`, opacidades restauradas, `schema_version=4`.
- Migracao v3->v4: projeto schema 3 escrito a mao abriu (`Migrated ... to schema 4`) e persistiu `midi` com defaults.
- Regressao: `--smoke-scenes` -> `scenes=ok:switch_ms=1,6:preset=ok:bank=1:crossfade=px=143,0,112:t=0,44`; `--smoke-mapping` -> `fps8=86,7:nv12=px=6,44,228`; roundtrip ok.

## [0.6.0-phase6-mapping] - 2026-12-04

### Added
- Schema de projeto v3: lista `surfaces` com midia, opacidade, visibilidade, quatro cantos normalizados (TL/TR/BR/BL) e mascara (`none`/`rect`/`ellipse` + retangulo + feather); migracao v2->v3 automatica.
- `MappingModule`: superfícies resolvidas pelo cache do `MediaModule`, add/remove, edicao de cantos, troca de mascara e rebuild depois de reload; visibilidade decide se o mapping assume a saida.
- Renderer de mapping: quad por superficie com homografia inversa no fragment shader (`hInv` NDC->UV), mascara retangular/elipse com feather no shader e suporte a textura BGRA e video NV12 (matriz/offset BT.601/709).
- Editor WPF sobre o render: `M` alterna, handles arrastaveis nos quatro cantos, `1`-`8` seleciona, `A` adiciona com a midia da cena ativa, `Del` remove, `K` alterna mascara, `Esc` sai; overlay nao bloqueia o loop de render.
- `--smoke-mapping`: sonda de pixel com superficie full-frame, 8 superfcies (grade 4x2) com medicao de FPS, roundtrip save/reload dos cantos e etapa NV12 com um MP4 real.

### Verified
- `--smoke-mapping --smoke-seconds 18`: `mapping=ok:surfaces=8:persist=ok:probe=px=255,0,0:fps8=86,6:nv12=px=6,44,228`, `fps_avg=84,33`, `fps_min=60,56`, `shutdown clean`, zero warnings/erros.
- Sonda full-frame lê exatamente `px=255,0,0` (asset vermelho), provando o caminho homografia + amostragem BGRA.
- Persistencia: cantos identicos apos `SaveNow`+`Reload` (tolerancia 1e-9) e projeto gravado em `schema_version=3`.
- Migracao v2->v3: projeto antigo abre (`Migrated ... to schema 3`), roundtrip ok e schema 3 persistido.
- Regressao: `--smoke-scenes` continua ok (`crossfade=px=0,0,107:t=0,42`, `switch_ms=1,9`, preset/bank ok) e `--smoke-video` segue NV12 `1114x598` com `MF color: matrix=1 range=2`.

## [0.5.1-phase5-crossfade] - 2026-12-04

### Changed
- Troca de cena agora e um **crossfade real**: a cena de saida e a de entrada sao renderizadas em duas FBOs (RGBA8, recriadas no resize) e misturadas por um shader de composicao (`incoming*t + outgoing*(1-t)`); fallback para overlay simples se o FBO/shader nao estiver disponivel.
- `SceneModule` commita e resolve a cena de entrada no inicio da troca, mantendo a cena anterior viva durante a mistura; `TransitionProgress` substitui `CurrentAlpha`; default 0,20s.
- `--soak-switch-seconds N`: alterna cenas automaticamente a cada N segundos durante um smoke/soak.
- Sonda de crossfade: le 1 pixel no centro da tela em `0.4<t<0.6` e registra `[SMOKE] crossfade px=R,G,B:t=...` (usada pelo smoke de cenas).

### Verified
- `--smoke-scenes`: `scenes=ok:scenes=2:switch_ms=1,8:preset=ok:bank=1:crossfade=px=141,0,114:t=0,45`, `fps_avg=113,88`, `shutdown clean`; sonda bate com a conta (R=255*(1-t), B=255*t, G=0).
- Troca alternada (0->1->0) no soak curto: sonda `px=104,0,150:t=0,41` e `px=141,0,114:t=0,45`; FPS 116-120 nos segundos com transicao.
- Regressao NV12 1080p apos o refactor de FBO: `1920x1080 nv12 bt709=True`, `fps_avg=105,46`, `shutdown clean`.
- Banco com 120 assets em copia isolada: `bank=121`, `switch_ms=2,7`, `shutdown clean`.
- Soak de 1h com troca de cena a cada 30s: `elapsed_s=3600,8`, 396439 frames, `fps_avg=110,10`, `fps_min=55,79` (um unico segundo isolado, dt=15,28ms), zero segundos <55, 121 trocas, 0 warnings, `shutdown clean`.

## [0.5.0-phase5-scenes] - 2026-12-04

### Added
- Schema de projeto v2: cenas com camadas (fonte, opacidade, visivel), presets e banco de midia; migracao v1->v2 automatica.
- `SceneModule`: troca de cena com transicao fade-to-black (fade-out 60ms -> commit -> fade-in 140ms), presets (capture/apply) e scan do banco de midia.
- Renderizador multi-camada: textura por fonte, opacidade por camada, blending, alpha no shader NV12; fallback para a midia primaria quando a cena nao tem camadas.
- Teclas `1`-`9` trocam de cena; `--smoke-scenes` valida troca/preset/banco.

### Verified
- `--smoke-scenes`: `scenes=ok:scenes=2:switch_ms=43,7:preset=ok:bank=1`, `fps_avg=111,65`, `shutdown clean`.
- Cena com camada de video NV12: textura `1114x598 nv12 bt709=True`, `fps_avg=107,58`, `shutdown clean`.
- Migracao v1->v2: `Migrated ... to schema 2`, projeto salvo como schema 2.
- Regressao: `--smoke-latency` com video `p50=0,90ms p95=2,27ms`; roundtrip de projeto `ok`.

## [0.4.1-phase4-latency] - 2026-12-04

### Added
- `--smoke-latency`: mede a latencia do pipeline GPU por frame (`glFinish`, submit->GPU) e reporta `p50/p95/samples` no `SMOKE-SUMMARY`.
- Contador de latencia limitado a 60k amostras; medicao so ativa no smoke dedicado (glFinish segura o pipeline).

### Verified
- Motor puro: `p50=0,81ms p95=2,17ms` (1030 amostras), `shutdown clean`.
- Video NV12 (1114x598): `p50=0,89ms p95=2,24ms` (1659 amostras), `mf_ms ~0,9/0,8`, `shutdown clean`.

### Note
- A medicao cobre submit->GPU, nao composicao/present/scanout; o criterio fisico de < 50ms de exibicao continua pendente.

## [0.4.0-phase4-outputs] - 2026-12-04

### Added
- `OutputModule`: preview no monitor primario, saida fullscreen em segunda tela/projetor, `F11` alterna, HUD/botoes escondidos na saida.
- Hot-plug/resolucao: `SystemEvents.DisplaySettingsChanged` reaplica o destino e volta para a primaria se a tela pedida sumir.
- `--fullscreen`, `--smoke-output` (preview -> segunda tela -> tela inexistente -> preview).
- Selecao de camera: `--webcam <indice|nome|default>` e `--list-cameras` (EOS Webcam Utility, NDI Webcam, camera integrada).

### Changed
- Janela e HUD agora dizem "Phase 4 - Saidas".

### Verified
- 2 monitores: `second=\\.\DISPLAY5:{-1920,0,1920x1080}`, fallback para `\\.\DISPLAY1`, `shutdown clean`.
- Cameras enumeradas: 6 (EOS Webcam Utility, 4x NDI Webcam, HD User Facing); `--webcam 5` abre a camera integrada 1280x720.

## [0.3.2-phase3-gpu-color] - 2026-12-04

### Added
- `INv12Source` + caminho NV12 no `MediaFoundationVideoSource`: duas texturas (`Y` luminance, `UV` luminance/alpha) entregues ao renderer.
- Shader GLSL (`#version 120`) no `RenderModule` para converter YUV->RGB na GPU, com matriz/offset para BT.601/BT.709 e range limitado/full.
- Deteccao de cor lida do media type nativo e do negociado; sem tag -> BT.601 + limited (corrige cores de MPEG-4).
- Log `[Media] MF color: matrix=... range=...` e `[Render] NV12 GPU color conversion ready`.

### Changed
- `MediaFoundationVideoSource` prefere NV12 quando o shader esta pronto e mantem RGB32 como fallback.
- Gate 1080p: 1920x1080 H.264 passa de ~33 FPS (RGB32) para **~91 FPS**, queda de ~8% contra o motor vazio (~100).
- Cores validadas no framebuffer: `#FE0000 / #00FF00 / #0000FF / #FFFF00`.

### Fixed
- Video de quadrantes em MPEG-4 sem tag de cor saia esverdeado/escuro; agora o padrao e BT.601 limited.
- Smoke de video/midia usa `HasFrame` (funciona com NV12, que nao tem `PixelsBgra`).

## [0.3.1-phase3-mf] - 2026-12-04

### Added
- Backend de video `MediaFoundationVideoSource` (MF SourceReader, RGB32, hardware transforms) com fallback automatico para `VideoMediaSource` (WPF).
- Interop COM minimo em `Media/MediaFoundationInterop.cs` (interfaces achatadas em ordem de vtable).
- `--media-file <caminho>` / `--media=<caminho>` para abrir um video especifico nos smokes/testes.
- Diagnostico `mf_ms leitura/copia` e `up_ms upload` na linha de FPS.

### Fixed
- Smoke de video/midia/webcam nao bloqueia mais a UI (`DispatcherTimer` em prioridade Normal + polling no tick); antes a medicao de FPS ficava contaminada e o smoke levava ~50s.
- SMOKE-SUMMARY volta a fechar no tempo pedido.

### Changed
- Gate 60 FPS 1080p: RGB32 fica em ~33 FPS (conversao YUV->RGB ~20 ms); sonda NV12 roda ~80 FPS. Proximo passo: conversao no shader.

## [0.3.0-phase3-wip] - 2026-12-03

### Added
- `--screen <indice>` para abrir janela em monitor especifico (suporte a teste visual em segunda tela).

### Added
- Fase 3 scaffold: MediaModule, IMediaSource, MissingMediaSource (placeholder/fallback base).
- Smoke --smoke-media para validar fallback de midia ausente.

### Changed
- MainWindow integra MediaModule; status de smoke inclui media=....
- ROADMAP/AI_HANDOFF atualizados: Fase 2 smoke local concluida, Fase 3 em andamento.

## [0.2.0-phase2] - 2026-12-03

### Added
- Fase 2 (Projetos) base: `ProjectDocument` (schema_version 1), `ProjectStore`, `ProjectModule`.
- Persistencia JSON com escrita atomica, validacao, backup rotativo (5) e recovery por corrupcao.
- Autosave por dirty + debounce (30s) e save no shutdown.
- UI basica de projeto: botoes Marcar/Salvar projeto; status dirty/saved.
- Smoke de projeto: `--smoke-project-roundtrip`; script `tools/phase2-project-tests.ps1`.
- README: referentes de comunidades/projetos VJ similares.

### Changed
- MainWindow integra ProjectModule no ModuleManager.
- ROADMAP/AI_HANDOFF/README atualizados para Fase 2 em andamento.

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
- `[IA-devin]` I7 fatia 15: cluster "handlers" extraido para `MainWindow.Cinema.cs` (~215 linhas) — transporte cinema (play/stop/speed, TAP, cues add/delete/apply, setlist). `_tapTimes` migrou junto; zero mudanca de logica.
- `[IA-devin]` I7 fatia 16: bloco PROGRAM OUT extraido para `MainWindow.ProgramOut.cs` (~625 linhas) — feed dedicado, resolucao/screen, OpenProgramOut. Campos `_programOutWindow`/`_syncingProgramOut`/`_programOutScreenSig` migraram junto; zero mudanca de logica.
- `[IA-devin]` I7 fatia 17: bloco Output transform extraido para `MainWindow.Output.cs` (~147 linhas) — sliders Out* de escala/posicao/crop/rotacao/espelho. Zero mudanca de logica.
- `[IA-devin]` I7 fatia 18: tail do arquivo extraido para `MainWindow.Lifecycle.cs` (~88 linhas) — snapshot de projeto p/ smokes, settle de display settings, Window_Closed. Cluster final do fim de MainWindow.xaml.cs concluido.
- `[IA-devin]` I7 fatias 19-24: extracao em massa do tail de MainWindow.xaml.cs — `MainWindow.Ndi.cs`, `MainWindow.VideoLocal.cs`, `MainWindow.Kinect.cs` (fontes/dispositivos), `MainWindow.Smokes.cs` (~2060 linhas, toda infra --smoke-*), `MainWindow.Loop.cs` (boot/render loop/meters/audio-in), `MainWindow.AudioOut.cs` (WASAPI/EQ), `MainWindow.GlDraw.cs` (OpenGLDraw principal) e `MainWindow.ProjectUi.cs` (botoes de projeto). MainWindow.xaml.cs: ~11.400 -> ~2.934 linhas (fields, ctor, boot, project load/save e handlers de dominio restantes). Zero mudanca de logica; suite 211/211.
- `[IA-devin]` I9 media browser: secao MEDIA BANK na aba FONTES — banco persistido do projeto (schema media_bank existente), "+ adicionar" (dialog multiselect), "⟳" reindexa media/bank, grade de clipes clique-envia-a-cena via AddVideoFilesToScene (refactor do VideoPick). SceneModule.AddMediaBankEntries (dedup/ext/abs path). +2 testes (SceneModule bank + contrato wiring). Suite 213/213.
- `[IA-devin]` I6 fatia 1: paineis flutuantes — botao ⧉ destaca a aba ativa do inspector em Window filha (reparenting WPF, placeholders clicaveis, re-dock ao fechar). `_floatElements` isenta flutuantes do Visibility das tabs. `MainWindow.Float.cs` (~170 linhas) + `_activeInspectorTab` + contrato `FloatingPanel_IsWired`. ADR-008. Suite 214/214.
- `[IA-devin]` I6 fatia 2: janelas flutuantes lembram posicao/tamanho por aba na sessao (`_floatBounds`, Manual+Rect salvo no Closing). Persistencia em projeto segue fora de escopo (ADR-008).
- `[IA-devin]` Deck/orientacao/APC: (1) // PADS virou clip-cell — thumb por tipo (ambar=shader, ciano=mídia), glifo ext/modo, barra de opacidade real; (2) picker/banco aceitam todos os containers MF + imagens WPF; (3) ApplyOrientationSlots da slot vertical/quadrado centrado a videos nao-paisagem; (4) preset APC corrigido p/ protocolos oficiais (APC40 mkII notes 0-39, APCmini cenas 112-119). ADR-009. Suite 214/214.
- `[IA-devin]` Fix distorcao video + resize de layer: ApplyOrientationSlots agora forca FitMode="fit" (letterbox — slot assumia palco 16:9 e cover cortava em outros aspectos); XY pad ganha Shift+drag = resize a partir do centro (funciona p/ shader generativo e midia). Suite 214/214.
- `[IA-devin]` // PADS estilo Resolume Arena: WrapPanel -> UniformGrid 4 colunas; estados por cor (visivel=borda ciano, oculto=dim, rascunho=ambar, selecionado=acento); clique dispara E seleciona a layer (1 gesto); slot "+" final abre picker de midia p/ nova layer.
- `[IA-devin]` Drag&drop estilo Sonomika/Arena: arquivos do Explorer caem na grade // PADS (viram layers, dedup incluso) e no MEDIA BANK (viram entradas do banco). SceneModule.IsMediaFile expoe o filtro de extensoes. Suite 214/214.

## [IA-opencode] 2026-12-16 - Shader reativo isolado (bass/guitar/piano)
- Adicionado `Vj_S0le_0/ShaderLibrary/audio-trio-reactive.fs`: contrato audio completo, limiares calibrados pela sonda real (LOW 0.11->0.62 baixo; MID 0.10->0.62 guitarra; HI 0.025->0.26 ataque/piano), baixo = pulso/ondas/quente, guitarra = lamelas verdes, piano/onset = faiscas/azul, silencio = floor 0.02.
- Adicionado projeto exemplo `exemplo-shader-trio-reativo.vjs0le.json` com `shader.enabled=true`, generativo e lighting desligados para teste isolado; exemplo DMX aprovado intacto (nenhuma mudanca em DMX/Lumikit, render C#, audio C#).
- Documentado em README.md, AI_HANDOFF.md, DECISIONS.md, REFERENCES.md. Validacao (à época): dotnet test Release 228/228; --smoke-shader ok; compile real `compile ok audio-trio-reactive.fs`.

## [IA-opencode] 2026-12-18 - Diagnóstico cirúrgico e plano de fechamento
- Adicionado `DIAGNOSTICO_2026-12-18.md`: fases 0–22 mapeadas, pendências separadas por tipo/prioridade, estruturas incompletas e plano de fatias reversíveis.
- Referências de VJ consultadas e registradas em `REFERENCES.md` (Resolume Effects/Composition/Layers/Vocabulary e VJ Academy effect stacks).
- Proposta registrada em `AI_HANDOFF.md` (Sugestões): validar P1-1 (S/G e tela branca) antes de P1-2 (FX por camada); corrigir divergências de docs e duplicidade da Fase 16.
- Não houve alteração de código, shaders, DMX/Lighting ou projeto do usuário.

## 2026-12-18 — Shaders por tela

- Painel **Shaders por tela** no topo da interface com quatro seletores independentes para o mosaico 2×2.
- Os shaders são salvos no projeto e enviados à saída dedicada. Cada área pode herdar o shader global ou ficar sem shader.

## 2026-12-18 — Operação do Video Wall

- Painel único acessível pela barra, menu e tecla W para saída única, prévia e mosaico 2×2.
- Identificação numerada, solo e ligação por área. Cada área aceita câmera, vídeo, imagem ou cena do projeto, com shader independente.
- A saída externa pode ser direcionada ao display Windows escolhido. As áreas desativadas ficam pretas no splitter.

### 2026-12-18 — [IA-codex] Controles diretos de saída

- W alterna o Wall 2×2, F11 alterna a saída dedicada e a barra mostra os estados atuais.
- Ajustes mantém a escolha da tela e os controles de shader por área. A saída aceita W, F11 e Esc.
- Testes cobrem as transições de mosaico e tela cheia.

### 2026-12-18 — [IA-codex] Guia de saída e Video Wall

- Adicionado acesso direto em Ajuda → Tela cheia e Video Wall.
- README e guia explicam F11, W, seleção de saída, shaders, câmera, solo e splitter.

### 2026-12-18 — [IA-codex] Calibração, efeitos e horário OSC

- Video Wall ganhou ajuste de cantos, recorte da origem e transição das bordas por área.
- Camadas ganharam cadeia ordenável de até quatro efeitos generativos, com escala, opacidade e mistura normal ou aditiva. O efeito legado é convertido ao editar a cadeia.
- A recepção OSC respeita timetags de bundles, inclusive aninhados. Os sinais OSC do Wall refletem o mosaico atual.
- Build Release sem avisos, 299 testes aprovados. Smoke gráfico com dois efeitos compilados e Wall saudável em quatro áreas.

### 2026-12-18 — [IA-codex] Miniaturas de shaders

- Biblioteca pesquisável com miniaturas reais, aplicação explícita e cartão de teste.
- Acesso em Efeitos e nos cartões de cada tela do Video Wall.
- Prévia isolada e limitada a uma captura a cada 200 ms enquanto a biblioteca está aberta.

### Fixed

- **2ª mão detectada mas só 1 esfera aparecia — colisão de handedness (`[IA-devin]`, 2026-12-20):** sonda revelou `hands=2 ['Left','Left']` — com frames não-espelhados o MediaPipe rotula as duas mãos igual; o sidecar atribuía buffer só pelo label → a 2ª mão sobrescrevia a 1ª. Fix: atribuição em 2 passes — label único ocupa seu slot (Left→buf_l, Right→buf_r), duplicatas/"?" ocupam o slot livre. Thresholds default baixados para `min_detection=0.35`/`min_tracking=0.3` (a 2ª mão tem scores menores; falsos positivos curtos são absorvidos pelo decay de 750 ms do app). Verificado na sonda: `hands=2` observado com ambas as mãos.
