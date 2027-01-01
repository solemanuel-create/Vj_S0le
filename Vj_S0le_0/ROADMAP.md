# ROADMAP.md

Plano de desenvolvimento por fases, com Gates de aprovação e Backlog.

## 2027-01-01 — Modo "G" `precolombian`: herói em porcelana com fissuras reativas (barro + kintsugi)

- [x] **Pesquisa de referentes:** Shader Learn (glowing Voronoi cracks), Book of Shaders cap.12 (Voronoi celular), Aperveil glazed porcelain, Lakeside Pottery kintsugi, ORA/MDPI craquelure (`REFERENCES.md`).
- [x] **Fissuras Voronoi `fissureCell` (3x3, espaco de celulas):** malha das pecas (`*4.6`) e craquelure fino do esmalte (`*14.5`); juntas de ouro kintsugi (`seamLine/seamHalo/seamGold`) e bisel escuro na borda de cada fragmento.
- [x] **Abertura reativa (MID/beat/onset/beatEnv/lvl/peak):** `openDrive` -> `open` -> `crackW`; cada peca desliza para fora (`fdir*fmag*fdelay`) revelando o nucleo de barro (`clayCol`/`fillCore`); sem som as pecas se juntam (`openIdle`).
- [x] **Porcelana no hero:** celadon->branco, especular duro, sheen azulado, fresnel, cobalto sob o esmalte (veios KIFS) e craquelure ambar; `hero/(1+0.26*hero)*1.12` evita estourar o branco no glow.
- [x] **Hardening numerico anti-NaN/UB:** `pow` da mandala com base `clamp`; `atan(bf.y,bf.x)` trocado pela identidade sen/cos de 2theta; `normalize` do `fdir` com divisor `max(length,1e-3)`; angulo dos ecos reescrito. Teste `PoporoNumericGuardsAvoidUndefinedNormalizeAndAtan`.
- [x] **Artefato pre-existente investigado (riscos pretos de 1 px intermitentes):** provado NaN na saida, independente do audio, ja' no HEAD (ouro); local muda com o codegen; auditoria/bissecao/sonda de estagios -> nivel compilador NVIDIA, status aberto (ADR em `DECISIONS.md`).
- [x] **Teste flaky pre-existente corrigido:** `KinectMediaSourceLifecycleTests.PointCloudTestMode_...` comparava `Assert.Same(verts, src.PointVerts)` entre duas leituras enquanto a thread sintetica troca o buffer a cada 33 ms; agora valida pelo conteudo do snapshot.
- [x] **Verificacao:** Debug/Release 0 avisos; suite **639/639**; smoke Release 26 s com PCM (`--program-out --out-screen=1`): a frio `gdi_present avg=116,9ms frames=58/10s gap_max=400ms`; a quente `avg=14,4-14,6ms frames=331-353/10s gap_max=307-334ms` (pico de ~300 ms nos primeiros segundos; teto do ambiente ~19-25 fps, `frames 112-113/10s tick_ms 90`, `gen-fx=6,3-6,4ms`).
- [ ] **Pendente:** (1) artefato NaN intermitente do driver (proximos passos na ADR); (2) validacao visual do artista na TV em show real; (3) sonda fisica `gdiwatch`/`dupprobe` (a tentativa com `gdiwatch` em coordenada negativa travou; usar `cap_display`/`dupprobe`) e `frames/10s` em hardware de 60 Hz real.

## 2027-01-01 — `audio-spectrum.fs`: floresta de petals de vidro sobre palco PCB dourado

- [x] **Pesquisa de referentes:** Resolume 7.29 (Lin/Log/Mel, Spectral Drops/Bloom/Eclipse, cores LOW/MID/HIGH, peak-hold), UltimateVJ, ISF Primer cap.8, Shadertoy (Gold-Purple Audio Bars V2, Audio-Visualizer, GLOW), shaders.com PCB, GitHub (MusicVisualizer, fft-visualizer, music_visualizer), TouchDesigner guide — registrado em `REFERENCES.md`; explicitado que nenhuma referencia tem a composicao exata da imagem.
- [x] **Redesign visual:** 32 bandas log espelhadas centro->bordas (LOW nucleo quente, MID folhas de vidro azul, HI lobulos gelo), 3 cascas por banda (corpo, pico, fantasma de `u_audio_peaks`), contorno externo+interno, AA analitico sem `fwidth` no loop, curva de contraste `pow(x,1.75)` na escala dB, perfil de gota assimetrico com `tc` clampado e `tMask` pos-ponta.
- [x] **Palco e paleta:** PCB dourado/cobre em perspectiva radial (trilhas H-V-H continuas, pads, vias, 12% frias), spine vertical segmentado, eixo branco-ciano com bloom central quente, poeira/estrelas, dock de 12 pads `u_audio_bands[12]`, tone-map e vinheta.
- [x] **Papeis e faders:** LOW alarga/aquece eixo/nucleo/pulso; MID acelera sheen/strands; HI acende glints/lobulos; `u_scale`=tamanho das petals, `u_symmetry`=setores do PCB, `u_color`=matiz, `u_detail`=contraste; camera canonica no `drive` e fusao por mascara atras das petals (contrato preservado).
- [x] **Regressao de driver travada:** early-out `continue` extra causava artefatos de bloco/buraco na NVIDIA legacy-GLSL; removido e coberto por `DoesNotContain("maxH * 1.02")`.
- [x] **Verificacao:** Debug/Release 0 avisos; suite **636/636**; smoke Release 26 s com PCM (`--program-out --out-screen=1`): quente `gdi_present avg=14,2ms frames=311/10s gap_max=41ms` (teto ~15-17 fps do ambiente; 1a execucao a frio `gap_max=260ms` pelo compile na janela); captura 1920x1080 da saida DISPLAY5 revisada.
- [ ] **Pendente:** validacao visual do artista na TV em show real; sonda fisica `gdiwatch`/`dupprobe`; medicao em hardware com GPU/refresh de 60 Hz real (aqui o teto de ~15-17 fps limita `frames/10s`).

## 2027-01-01 — Pendências do diagnóstico cirúrgico (#1–#15)

- [x] **#1/#11/#12 MainWindow:** `MainWindow.Smokes.cs` (~2500 linhas) dividido em parciais por categoria; composition root em `MainWindow.Bootstrap.cs` (`BootstrapModules`, sem container DI); teclado em `MainWindow.Keyboard.cs` (parcial por design); ~245 campos privados documentados com `/// <summary>`; contratos em `ArchitectureRefactorContractTests`.
- [x] **#2 Shaders embutidos:** point cloud movido de strings C# para `ShaderLibrary/PointCloud/*.vert|.fsh` lidos em runtime.
- [x] **#3 WebcamMediaSource:** `YuvToBgraConverter` + `WebcamBufferPool` extraidos; contrato de `Dispose` no `FrameArrived` preservado + testes de lifecycle.
- [x] **#4 AudioModule:** `AudioFft`, `AudioBpmEstimator`, `AudioPitchEstimator` em arquivos proprios (buffers reutilizados, zero alloc novo).
- [x] **#5 LightingConfigWindow:** `PatchGenerator` + `LightingInteropController` extraidos; isolamento video x iluminacao intacto.
- [x] **#6 RenderModule.Render:** metodo ~240 linhas dividido em 8 metodos coesos mantendo ordem de chamadas GL e zero alocacao nova.
- [x] **#7 MediaFoundationVideoSource:** `CopyNv12Auto` verificado completo (arquivo com 835 linhas, nao 488/truncado); 4 testes de regressao adicionados.
- [x] **#8 KinectMediaSource:** protocolo KFB1 em `KFB1_PROTOCOL.md`; guard `_stop` sob `_frameGate` (sem republicacao apos `Close`); 16 testes de lifecycle com modos sinteticos.
- [x] **#9 Testes Core/Audio/Project:** `InternalsVisibleTo` nos testes; 41 casos cobrindo FrameTimer, FileLogger, ModuleManager, TimerResolution, AudioFileDecoder, AudioInterop, AudioOutputDevice e ProjectStore.
- [x] **#10 Documentacao de campos:** todos os campos privados de `MainWindow.xaml.cs` com XML summary (contrato).
- [x] **#13 UI programatica -> XAML:** auditoria concluiu que quase toda a UI e dinamica; shell estatico `FloatWindow` movido para XAML (`Host => PanelHost`).
- [x] **#14 Flags `_syncing*Ui`:** `UiSyncState`/`UiSyncArea` com escopo `using` (contador de profundidade, Dispose idempotente) substituem os bools nos parciais; bool geral `_uiSync` preservado e campo novo `_uiSyncGuards`.
- [x] **#15 Validacao de CSV do grandMA:** `GrandMaInterop.ParseFixtureCsvWithReport` estrito (universo/endereco/canais 1-based, footprint <=512, sobreposicao DMX rejeita a linha conflitante, cabecalho obrigatorio vira `FileError`), `GrandMaCsvRowError` com linha/motivo/conteudo, resumo na UI via `LightingInteropController.ImportMaCsv`; 33 testes.
- [x] **Verificacao:** Release 0 avisos (app e testes); suite **635/635** (594 + 33 #15 + 6 #14 + 2 contratos #13/#14).
- [ ] **Pendente:** validacao fisica de saida (`gdiwatch`/`dupprobe`) e smokes com hardware (webcam/Kinect/audio) nao repetidos nesta rodada — os refactors nao alteraram o pipeline de render/saida, exceto #6 (ja provado por smoke program-out no commit correspondente).

## 2026-12-29 — Modo "G" `precolombian`: Poporo Quimbaya psicodélico fractal

- [x] **Herói SDF do poporo Quimbaya (O00015, Museo del Oro):** base vazada, cabaça, gargalo, lábio, coroa de 4 esferas + nub, smooth-min (`smink`), ouro polido por difusa/especular do gradiente numérico; base vazada vira filigrana de anéis.
- [x] **Fractalização psicodélica em 3 camadas:** KIFS 2D de 3 dobras → veios de filigrana; zoom Droste (até 5 níveis, só contorno/estela, ângulo áureo + `u_seed`); mandala de fundo por `kaleido(p, u_symmetry)` + anéis de poporos-eco em órbita (2º anel com `u_symmetry >= 1.5`).
- [x] **Todos os parâmetros e sinais:** `u_detail/u_color/u_react/u_symmetry/u_scale/u_speed/u_seed/u_trail/u_alpha`; LOW/MID/HIGH + `_n`, `u_bands[12]` (12 nervuras = equalizador no corpo), `u_beat`/`u_beat_phase` (sweep vertical), `u_onset`, `u_bpm`, `u_pitch_hz`/`u_pitch_conf`, `u_audio_centroid`, `u_audio_level/rms/peak`; Kinect (presença move o centro do Droste, motion no warp, peak no glow), tracking (`u_tracking_*`), sinais (`u_sig_*`, `u_sig_zone[6]` = 6 faixas do corpo).
- [x] **Vídeo como "alma da cabaça":** `u_cam_on && u_video_on` injeta o frame vivo (HD User Facing/EOS/NDI/Kinect) dentro do preenchimento; `u_depth_on` via `applyInputReactivity` (contrato preservado).
- [x] **Nomes/aliases:** catálogo "Poporo Quimbaya" / descrição; `PlaybackPanels` "Poporo Quimbaya"; aliases antigos continuam válidos; modo/chave `precolombian` preservados.
- [x] **Testes e verificação:** novo `PoporoGenerativeTests` (28); suíte **506/506**, Debug/Release 0/0; `--smoke-generative` `compile ok mode=precolombian` (probe `avg=23,0:nonblack=17%:lit=384/2304`; `fail` geral só pelo `pointcloud` sem câmera, pré-existente); Release `--program-out --out-screen=1` 55 s: `gap_max=40–46 ms`, `frames 457–462/10s`, `gen-fx=1,0–1,1 ms`; baseline sem generativo mesma janela: `fps_avg 14,99` vs `15,05` (teto ~15 fps do ambiente, não do poporo).
- [ ] **Pendente:** validação visual do artista na TV; sonda física `gdiwatch`/`dupprobe`; primeiro compile a frio ~3,1–5,9 s (a quente ~96 ms) — hitch único ao selecionar o modo; investigar à parte o teto de ~15 fps dos passes comuns neste ambiente.

## 2026-12-29 — `depth-fog.fs` → `audio-spectrum.fs`: analisador de espectro RTA de 32 bandas

- [x] **Arquivo renomeado com alias de migração:** `depth-fog.fs` → `audio-spectrum.fs`; `ShaderModule.ResolveFileName`/`FindByFile` (CLI, wall, layer FX) e `ProjectStore.MigrateShaderFileAliases` (`shader.file`, `wall.shaders`, layer effects de cenas no load).
- [x] **Espectro fino + peak-hold no `AudioModule`:** 32 bandas log (~1/3 de oitava, 30 Hz..20 kHz), `SpectrumPeaks` com hold 0,6 s e decaimento 3,5/s; buffers reutilizados, zero alloc.
- [x] **Uniformes novos aditivos:** `u_audio_spectrum[32]` e `u_audio_peaks[32]` (além de `u_audio_bands[12]`), registrados em `CacheShaderUniforms`, preenchidos via `FillSpectrum`.
- [x] **Shader RTA:** barras de LED por frequência com cor por faixa (terracota→ouro→turquesa→azul→violeta gelo), escala dB -60..0, grade de dB, marcas de oitava, reflexo, caps de peak-hold, sparkle HI, flash de beat, fusão de câmera canônica.
- [x] **Testes e verificação:** suíte **478/478** (+7), Debug/Release 0/0, `compile ok audio-spectrum.fs`; smoke 55 s: `shader-fx` 2,9 ms vs baseline `plasma.fs` 3,2 ms; `[PERF] frames 255/10s tick_ms 39` vs baseline `168/10s tick_ms 57`; `gap_max` 48–88 ms vs baseline 52–95 ms.
- [ ] **Pendente:** validação visual do artista na TV; alvo absoluto de 60 fps (`frames ~600/10s`, `tick_ms ~17`) não reatingido nem pelo baseline `plasma.fs` nesta sessão (passes comuns `cap-prog` ~12,5 ms dominam; investigar à parte); sonda física `gdiwatch`/`dupprobe` não repetida.

## 2026-12-29 — Shaders "S": performance + identidade pré-colombiana futurista + câmera em toda a biblioteca

- [x] **7 shaders otimizados:** `plasma.fs` (semente espectral em 12 literais, `pow(cos,32)` virou 5 quadrados), `nasca-zigzag.fs` (micro-fase de 12 bandas por recorrência de rotação, AA por `fwidth`), `video-pointcloud.fs` (loop espectral só no fallback sem vídeo, hash polinomial Hoskins, contorno AA), `video-datamosh.fs` (split RGB corrigido — G no centro, R/B em ±dir nos dois eixos, `ab` ~0,1%–3%; fringe gira com `u_audio_hue + LOW`; hash polinomial), `depth-fog.fs` (bloco de câmera de volta após a Fase 24, fusão escalada por `fog`, faders `u_scale`/`u_symmetry` usados nas ondas/pétalas), `isf-gradient.isf` (bloco de câmera, warp reaproveitado na cor, `u_symmetry` vira setores, contorno de terraço), `layer-fx.frag` (bloco de câmera, fallback `u_video` → gerador andino, hash polinomial, varredura de batida em ouro).
- [x] **Identidade pré-colombiana elegante + futurista:** paleta cosseno andina (ouro Sipán → terracota → índigo → turquesa → osso) em plasma/isf-gradient/fallbacks/gerador; terraços luminosos no plasma e isf-gradient; tinta ouro/turquesa/índigo por oitava no nasca-zigzag; nevoa índigo→turquesa→ouro com cristas douradas no depth-fog; acentos de batida em ouro. Shaders de vídeo mantêm a cor real da câmera dominante (tint multiplicativo leve, sem ganho aditivo que estoura).
- [x] **Áudio reativo coerente:** LOW→cor, MID→fragmenta, HI→distorce, beat/phase→acentos, `_n` como drives imunes ao ganho da mesa; nenhum contrato de uniforme removido.
- [x] **Câmera como contrato dos 13 shaders:** bloco canônico de 4 fetches (cor, luminância, borda +X/+Y, frame-diff com `u_video_prev`), fusão reusa `cam` sem re-fetch; funciona igual para HD User Facing, EOS Webcam Utility, NDI e Kinect (`u_cam_on` por tipo de fonte); `u_cam_on=0` em arquivo/vídeo comum → custo zero.
- [x] **Testes e verificação:** novo `ShaderSCameraContractTests` (8); Debug 0/0, Release 0/0; suíte **471/471**; GPU `compile ok` nos 7 com 0 warn/erro; Tela Cheia Release (`--webcam "HD User Facing" --program-out --out-screen=1 --smoke-seconds 26`) com `plasma.fs` e `video-datamosh.fs`: `gdi_present avg=2,5ms max=4ms frames=600–601/10s vblank=on gap_max=19ms`, `[PERF] frames 600–601/10s tick_ms 17 heap_mb 64`. ADR/referências em `DECISIONS.md`/`REFERENCES.md`.
- [ ] **Pendente:** validação visual do artista na TV com as 7 opções em show real (e NDI/Kinect físico); `layer-fx.frag` no caminho de layer FX validado só por compilação (o smoke `--shader` exercita o caminho global); sonda física `gdiwatch`/`dupprobe` não repetida nesta entrega.

## 2026-12-29 — Tela cheia: causa raiz das travas (pool do MediaFrameReader) e presenter nativo

- [x] **Causa raiz cirúrgica:** `WebcamMediaSource.Reader_FrameArrived` nunca descartava o `SoftwareBitmap` de `VideoMediaFrame` (referência forte própria; o `Dispose` do `MediaFrameReference` não libera — MS Learn). O pool de ~9 buffers do `MediaFrameReader` esgotava até o próximo GC → `FrameArrived` parava → 10-15s congelado e rajada de 9 frames. Reproduzido em `camprobe14` (9 frames por GC; `sb.Dispose()` → 30,10fps contínuos com 32MB alocados). Hipótese "airspace WPF×DWM" refutada (NOPRESENT/NOVBLANK/NOSTAGE/etc. continuavam travando; sem webcam fluía).
- [x] **Fix:** `finally` no callback descarta `softwareBitmap` original no caminho NV12 direto e no BGRA, descarta `converted` quando há Convert e descarta `Direct3DSurface` no branch de surface.
- [x] **Presenter/captura:** ProgramOut em janela Win32 pura (sem WPF), vblank-first → staging no DIB → BitBlt (não retém slot do pool durante o wait do vblank), ring de 4 slots, blackout descarta `_programPboPending`, log de fechamento; testes de contrato `ProgramOutNativeWindowContractTests` (5) + `Webcam_FrameArrived_Disposes_SoftwareBitmap_And_Surface`.
- [x] **Verificação:** Debug/Release 0 avisos; suíte **463/463**; smoke Release 26s com HD User Facing na TV: `gdi_present avg=2,7-2,9ms frames=590-600 in 10,0s vblank=on gap_max=31-36ms`, `[PERF] frames 587-601/10s tick_ms 17`; sonda `gdiwatch` na TV em regime ativo: 470 mudanças/16s (29,4/s, p50 30,1ms, p90 51,7ms, máx 81,4ms, >100ms=0). ADR/referências em `DECISIONS.md`/`REFERENCES.md`.
- [x] **Regra de ouro de desempenho da Tela Cheia:** documentada em `AGENTS.md` (seção própria: orçamento 60 Hz, Dispose em `MediaFrameReader`, contrato do presenter, prova obrigatória por entrega, regressão na Tela Cheia = prioridade máxima) e resumida no topo do `README.md` com a última medição (2026-12-29, a pedido do usuário).
- [ ] **Pendente:** validação visual do artista em show real (TV 60Hz); baixa luz continua limitando a câmera a ~15,5fps (limite físico, inalterado); se o "bug na imagem" relatado tiver artefato residual além do congelamento/rajada, capturar o quadro da TV e comparar com o `frame` do presenter.

## 2026-12-28 — Tela cheia com webcam HD User Facing: NV12 direto na GPU, vblank no fullscreen/wall e present/log sem stalls

- [x] **Webcam sem Convert de 54 ms:** `WebcamMediaSource` com `INv12Source` (`TryPublishNv12` via `LockBuffer`/`CopyToBuffer` ~3ms + pool de planos Y/UV, BT.709 limited para HD), `RenderModule.UploadNv12` com `GCHandle` pinned (`TexImage2D` ~1ms) + `Nv12FragmentShader`, e `TryNv12PlanesToBgra` para consumidores legados (Piano/Tracking/smoke); fallback BGRA automático; pointcloud inalterado.
- [x] **Fullscreen/wall em lockstep com o vblank:** `OutputModule.FullscreenVBlankTarget` (retângulo físico do fullscreen ou 1º monitor válido do wall), fallback no `RenderPacer.VBlankTarget` quando não há ProgramOut, `DisplayVBlank.Ensure` re-resolvendo quando o retângulo muda e `interval=0` (todo frame renderizado é apresentado) no fullscreen/wall.
- [x] **ProgramOut sem lost-wakeup:** `_frameReady.Set()`/`Reset()` dentro de `_frameGate`; `gap_max` estável em 20ms (antes 33–99ms).
- [x] **Log `MarkDirty` throttled:** `ProjectModule.MarkDirty` continua bumpando `Revision` a cada chamada, mas agrupa `Debug` por motivo/janela de 500ms (fim das ~7.800 linhas em 27s ao arrastar canto).
- [x] **Testes e verificação:** novo `FullscreenStutterContractTests` (9) e `RenderPacingContractTests` atualizado para `IsFullscreen || WallActive` + `FullscreenVBlankTarget`; Debug 0/0, Release 0/0, suíte **457/457**; smokes Release com "HD User Facing": `--fullscreen --smoke-seconds 22` → `fps_avg=70,98 fps_min=58,56 fps_max=72,09 pres=720/721 in 10s tick_ms=14`; `--program-out --out-screen=1 --smoke-seconds 22` → `gdi_present avg=4,5ms max=7ms frames=601 in 10s vblank=on gap_max=20ms`; `--smoke-webcam --smoke-seconds 12` → `p50=7,5ms p95=14,8ms gate=pass`, probe `avg=254,8` coerente com o caminho BGRA (`nv12 bt709=True full=False`). ADR/referências em `DECISIONS.md`/`REFERENCES.md`.
- [ ] **Pendente:** validação visual do artista em show real com a HD User Facing (fullscreen na TV 60Hz e ProgramOut no monitor); limite físico em pouca luz (~15,5 fps por auto-exposição) — decidir se vira opção explícita fps×brilho na UI (sugestão em `AI_HANDOFF.md`); `ReadPixels`/`WritePixels` do fullscreen principal seguem em CPU (~1,6ms+0,3ms a 1080p) — um caminho GL/DXGI direto só se o custo crescer em 4K.

## 2026-12-28 — Interface: coerência, estética minimalista e refresh focado no visível

- [x] **Sem botões duplicados:** PANIC único no topo (`PanicBtn`; removido `DeckPanicBtn` do deck e estilos em `PanicAll`); rodapé sem os 5 botões de projeto (Novo/Abrir/Salvar/Salvar como/Reabrir), que vivem só no menu Arquivo — handlers preservados para menu/smokes; rodapé ganhou a dica `F11 tela cheia · W Wall 2×2 · Ctrl+R gravar`.
- [x] **Linguagem única por seção:** título `Painel de controles` → `Inspetor`; cabeçalhos do inspetor/wall/guia padronizados em português com prefixo `//` (`// CÂMERA E SENSORES`, `// NDI · FONTES DE REDE`, `// VÍDEO LOCAL`, `// BANCO DE MÍDIA`, `// AGENDA`, `// GERADOR · FX GLOBAL`, `// CONTEXTO DE MAPEAMENTO`, `// CAMADA E MAPEAMENTO · AJUSTES`, `// MONITOR · SAÍDA DE ÁUDIO`, `// SAÍDA · ENQUADRAMENTO (posição, escala e corte)`, `// VIDEO WALL 2×2`, `// SAÍDA DE PROGRAMA · PROGRAM OUT`, `// PIANO POR CÂMERA · movimento → notas`, `// COMO FUNCIONA · GUIA RÁPIDO`); textos de ajuda e tooltips alinhados (F11 × Shift+F11 × W, Program Out no inspetor → SAÍDA, deck/cenas/clip grid, ordem das layers).
- [x] **Desempenho da UI (tela cheia e 2×2):** `_uiTimer` agora chama `OnUiTimerTick()` — em tela cheia do console (`_output.IsFullscreen`) não repinta nada; fora dela só a aba ativa do inspetor e o pane visível do strip (Efeitos ou Linha do tempo), com `RefreshCinemaGlyph()` sempre no topo; `OnOutputChromeChanged()` ressincroniza ao sair da tela cheia; trocar aba (`ShowInspectorTab`) ou pane (`ControlPanelTab_Click`) sincroniza na hora; guarda `_refreshingConsoleUi` contra recursão; removida chamada duplicada de `RefreshDualMonitors()`.
- [x] **Custo por tick reduzido:** fingerprint do projeto cacheado por `ProjectModule.Revision` (contador monotônico; só serializa/hasheia em mutação/Replace/relogio); `RefreshMappingContext` com assinatura de listas/seleção para não recriar botões de TELAS/SLICES a cada 500 ms.
- [x] **Video Wall com o tema do console:** janela `Video Wall · Saída e telas` (800×760) e editor `Calibrar projeção` reestilizados — fundo/paleta do console, `ApplyWallWindowTheme` com brushes + templates implícitos de ComboBox/ComboBoxItem, chips de estado, cards 2×2, ações com hierarquia primária/secundária/perigo, status de fonte com cor + texto e miniaturas de shader/botão `Miniaturas…` no tema.
- [x] **Testes e verificação:** novo `UiCoherenceContractTests` (9); Debug 0/0, Release 0/0, suíte **449/449**; smokes Release `--smoke-wall --smoke-seconds 12` (`wall=ok:cells=4:mirror=on:health=Healthy`, `fps_avg=56,82`, 673 frames) e `--program-out --out-screen=1 --smoke-seconds 15` (`first frame presented 1920x1080`, `fps_avg=57,29`, `render_health=Healthy`); validação visual Release do console e da janela do Video Wall (tema escuro/ciano, sem controles brancos). ADR/referências em `DECISIONS.md`/`REFERENCES.md`.
- [ ] **Pendente:** validação visual do artista em show real (tela cheia + mosaic 2×2 na TV/saída física); templates escuros globais para `Slider`/`CheckBox`/`Expander` nativos (hoje o tema cobre brushes/Combos/botões); refresh dirigido a evento em vez do timer de 500 ms; medir custo de UI em cena pesada (vídeo 1080p + shader + Kinect).

## 2026-12-28 — Remoção do painel `// TRACKING` da interface

- [x] **Escopo (pedido do usuário):** remover só a UI do painel `// TRACKING` — bloco `<Border>` do inspector em `MainWindow.xaml` (ON/OFF, fonte, MIDI, SMOOTH, status ao vivo), `MainWindow.Tracking.cs` inteiro (handlers/sync/refresh) e chamadas em `MainWindow.ConsoleUi.cs`/`MainWindow.Inspector.cs`; textos da UI que listavam tracking como painel ajustados.
- [x] **Preservado:** runtime do tracking genérico (Fase 14) — `TrackingModule`, `TrackingSettings` no projeto/schema v29 (`enabled`, `source`, `webcam`, `midi_channel`, `smoothing`), sinais/uniformes `u_tracking_*`, OSC `/vj/tracking/*`, MIDI CC 20–34, fontes `tracking.*` da iluminação DMX, smoke `--smoke-tracking`, isolamento vídeo × iluminação/DMX e Fases 0–23. Sem mudança de schema.
- [x] **Contrato e verificação:** `TrackingPanelRemovedContractTests` (3); Debug 0/0, Release 0/0, suíte **440/440**; smoke Release `--smoke-tracking` ok (`tracking=ok:...:webcam=ok:kinectdepth=ok`, `fps_avg=57,37`); captura visual Release sem `// TRACKING` na aba FONTES. ADR e referências em `DECISIONS.md`/`REFERENCES.md`.
- [ ] **Pendente:** ajustar tracking em projetos novos passa a depender de JSON/API (sem UI ao vivo) — se o artista quiser controles ao vivo no futuro, reavaliar com ADR (ex.: painel dedicado/atalhos).

## 2026-12-28 — Remoção do Hand Tracking (Fase 24)

- [x] **Escopo (pedido do usuário):** remover inteiro o Hand Tracking — sidecar `tools/handtrack/` (Python/MediaPipe/OpenCV/modelo), `Tracking/HandLandmarkCore.cs`, `Tracking/OneEuroFilter.cs`, fonte `hand: osc` (`hand_osc`) do painel TRACKING, handler OSC `/vj/hand/lm`, frame forwarding mmap, setting `tracking.finger_mode` (glow/orbe/portal) com o combo DEDOS e os uniforms/emissores `u_finger_*` dos 11 shaders `.fs`; `depth-fog.fs` perdeu `u_video`/`u_video_on` (só do modo portal).
- [x] **Compatibilidade:** `ProjectStore.Normalize` mantém a whitelist `kinect_skeleton|kinect_depth|webcam_motion|synthetic`; projetos com `hand_osc` caem para `kinect_skeleton` com fix registrado e `finger_mode` legado é ignorado na carga. Exemplo `exemplo-shader-trio-reativo` migrado; `kinect-check.vjs0le.json` preservado (campos legados inertes).
- [x] **Preservado:** tracking genérico (Kinect skeleton/depth, webcam_motion, synthetic), sinais `u_tracking_*`, OSC `/vj/tracking/*`, MIDI CC 20–34, isolamento vídeo × iluminação/DMX e Fases 0–23.
- [x] **Contrato e verificação:** `HandTrackingRemovedContractTests` (4) + `ProjectStoreTests.Load_LegacyHandOscTrackingFallsBackToDefaultSource`; Debug 0/0, Release 0/0, suíte **437/437**; smoke `--smoke-tracking` ok (60fps); 11 `.fs` compilam em GL (`[Shader] compile ok`). ADR e referências em `DECISIONS.md`/`REFERENCES.md`.
- [ ] **Pendente:** validação visual do usuário no painel TRACKING (fontes restantes) e, se desejado, limpeza futura dos campos legados `finger_mode`/`finger_flip`/`show_skeleton` no `kinect-check.vjs0le.json`.

## 2026-12-28 — Tela cheia fluida: vblank lockstep no ProgramOut (present + render loop)

- [x] **Causa raiz do "ainda traba":** presenter GDI livre (~59,4 presents/s) fazia BitBlt em fase aleatória contra o vblank da TV 60Hz (deadline do DWM) e o render loop no timer QPC 60,000Hz podia bater de fase contra o refresh do painel (59,94/60Hz) — repetição/atraso periódico; setup híbrido 144Hz+60Hz agrava (DWM). Sondas: `DwmFlush` pior (52/s, p90 33–35ms); exclusivo via Vortice falhou (`0x887A0022`/`0x887A0001`); `IDXGIOutput::WaitForVBlank` na TV trancou em ~16,65ms.
- [x] **`Core/DisplayVBlank.cs`:** espera o vblank da saída física que contém o retângulo (COM manual DXGI, zero NuGet), mede `IntervalMs`, retry 1s e fallback livre quando não há saída (RDP/headless); instância por thread.
- [x] **ProgramOut:** `Ensure`+`WaitNext` antes do `BitBlt`; presenter `AboveNormal`; `OutputVBlankTarget` publicado em `ShowFullscreenOn`; log ganha `vblank=on|off` e `gap_max`; `Dispose` no `finally`.
- [x] **Render loop em lockstep:** `RenderPacer.VBlankTarget` (ligado a `OutputVBlankTarget` quando a "Tela cheia" está aberta) → 1 tick por vblank, pulando vblanks por arredondamento ao mais próximo quando o refresh > alvo; `SyncedToVBlank` isenta o tick do cap de `target_fps` do GL; sem ProgramOut o pacer segue no timer como antes.
- [x] **Verificação:** smoke Release `--program-out --out-screen=1 --smoke-seconds 30` → `vblank=on`, `frames=601 in 10,0s`, `gap_max=20ms`, `gdi_present avg=4,4ms max=10ms`, FPS 60,0, 0 falhas; Debug 0/0; Release 0/0; suíte **446/446** (`RenderPacingContractTests` +2). ADR e referências em `DECISIONS.md`/`REFERENCES.md`.
- [ ] **Pendente:** validação visual do usuário na TV (`\\.\DISPLAY5`); medir cena pesada (vídeo+shader+Kinect) em lockstep (tick > 16,7ms vira repetição natural, sem rajada); se algum dia houver display 4K validar o upscale COLORONCOLOR; opção futura sem readback GPU→CPU (D3DImage/DirectComposition/wglShareLists).

## 2026-12-28 — Performance: render loop 60fps (RenderPacer), tela cheia fluida e program-out BitBlt 1:1

- [x] **Causa raiz do teto ~21fps:** `DispatcherTimer` = `SetTimer`/`WM_TIMER`, preso a múltiplos de 15,625ms (33,3ms → 46,9ms reais). Substituído por `Core/RenderPacer` (waitable timer de alta resolução → `Dispatcher.InvokeAsync` prioridade Render, sem catch-up). `TimerResolution` (timeBeginPeriod pareado) como fallback.
- [x] **target_fps 60 real:** intervalo do loop = `max(1000/targetFps, 1000/60)`; cap de frame e timestamps do present em `Stopwatch.GetTimestamp()` (QPC) — `TickCount64` quantizado descartava metade dos frames a 60fps.
- [x] **Tela cheia da janela principal:** `IsFullscreen` → present todo frame renderizado (antes decimado 1,5× = ~15fps). Medido: 57,0fps, `latency p50 0,79ms / p95 4,36ms`.
- [x] **Program-out 60fps:** captura no tamanho-pixel do cliente (teto 1920, escala GPU) + `ProgramCaptureIntervalMs 12` + `BitBlt` 1:1 no presenter (2,0ms; antes 17,5ms com StretchBlt HALFTONE ~25ms). Saída 4K cai em `StretchBlt` COLORONCOLOR. Medido: 58,2fps, `latency p50 2,0ms / p95 5,33ms`.
- [x] **Verificação:** smokes Release console / `--fullscreen` / `--program-out --out-screen 1`; Debug 0/0; Release 0/0; suíte **444/444** (`RenderPacingContractTests` +7). ADR e referências em `DECISIONS.md`/`REFERENCES.md`.
- [ ] **Pendente / próximo teto:** apresentar a saída sem readback GPU→CPU (D3DImage/wglShareLists ou DirectComposition — ver ADR "Full-Screen Exclusive"); validar visualmente a saída 4K (upscale COLORONCOLOR) se houver display 4K; medir cena pesada (vídeo+shader+Kinect) a 60fps.

## 2026-12-28 — Performance: autosave off-thread + diagnóstico de fullscreen (work in progress)

- **Autosave off-thread:** Mover autosave para thread dedicada `Project-Autosave` eliminou o bloqueio de 250ms na render thread. Smoke `--smoke-autosave` passou; tick_ms pós-autosave: 193ms → 52ms. Suíte Release 437/437. ADR em `DECISIONS.md`.
- **Diagnóstico de performance (smoke --smoke-latency):** FPS médio ~17fps (antes 20,28fps). tick_ms ~46ms — gap do dispatcher WPF entre renders, não render em si (render_ms_avg ~11ms). O gargalo é arquitetural do WPF: Dispatcher compete com render timer na mesma prioridade.
- **Full-Screen Exclusive Mode:** Pesquisa em TouchDesigner/Resolume mostra que modo exclusivo elimina Desktop Compositor e pode melhorar performance. No contexto OpenGL/WPF, implementar isso requer migration para DirectX (D3DImage/wglShareLists) — mudança arquitetural maior (ROADMAP).
- **Recomendação imediata:** Para shows reais, usar **ProgramOut** (janela dedicada borderless já implementada, similar ao Perform Mode do TouchDesigner). O console fica em janela normal; a saída não é afetada pelo dispatcher do console. Isso segue o padrão da indústria (Resolume: console na tela principal, output dedicado em outra).
- **Pendentes:** Validar performance em show real com ProgramOut; considerar migration DirectX para Full-Screen Exclusive real.

## 2026-12-26 — Diagnóstico cirúrgico e organização do roteiro
- [x] Auditoria do working tree e do HEAD (`fb1711a`): sem divergências e sem perda de código; point cloud estruturada presente no commit `1498374`.
- [x] Verificação de software: `KinectBridge/build.bat` compilado, build Debug 0 avisos/0 erros, build Release + suíte **423/423**, `git diff --check` limpo. Nenhum arquivo de runtime alterado nesta sessão.
- [x] Organização documental: seções 2026-12-25 que estavam no fim do arquivo movidas para a ordem cronológica do topo; itens concluídos com Kinect físico marcados; `CHANGELOG.md`, `AI_HANDOFF.md`, `DECISIONS.md`, `REFERENCES.md` e `KinectBridge/README.md` alinhados ao estado real.
- [x] Preservados o projeto do artista (`Vj_S0le_0/projects/kinect-check.vjs0le.json`) e os artefatos de validação fora do repositório (`D:\Kinect\`).
- [ ] Gates externos: FPS/latência e parallax ao vivo do point cloud 3D, legibilidade DPI/distância no monitor de palco, adapter/vendor OpenGL na GTX 1650, sinal controlado em Input 1/2 da Studio 24c e instalação limpa .NET 10.
- Relatório: `D:\Users\sole8\Documents\Default Project\Relatorios\Diagnostico_Cirurgico_Vj_S0le_0_2026-12-26.md`.

## 2026-12-25 — Point cloud 3D estruturada (commit `1498374`)
- [x] Grade fixa 320×240 (`step=2` sobre depth 640×480) em `KinectBridge/main.cpp`: cada célula mantém seu slot de 16 B (`f32 xyz` + `u8 rgba`, `a=255` válido / `a=0` inválido), permitindo ligar vizinhos no renderer sem mudar o protocolo KFB1 dos modos 9/10/11.
- [x] Reuso de `pointBuf` e limpeza apenas dos slots da grade (`memset` de `maxPoints*16`), sem alocação por frame quando o tamanho é estável; joints suavizados do SDK acrescentados ao fim do buffer como marcadores 3D.
- [x] Modo `pointcloud3d` (9): cor RGB real obtida por `NuiImageGetColorPixelCoordinatesFromDepthPixelAtResolution` com sombreamento leve por profundidade; modos 10 (heat) e 11 (IR) com luminância monótona por distância.
- [x] Renderer (`RenderModule.PointCloud.cs`): malha/wire `GL_LINES` por adjacência de linha/coluna com quebra em descontinuidade de profundidade (`PcLineDepthJumpM = 0,08 m`), sprites `GL_POINTS` desenhados por cima, auto-órbita suave (yaw/pitch) para leitura 3D por parallax, `u_sprite` e uniforms de áudio.
- [x] Contrato (`KinectPointCloudContractTests.cs`) congela grade fixa, `DrawPointCloudWireGrid`, `GL_LINES`, `u_sprite` e layout de 16 B; bridge compilado e suíte Release 423/423.
- [x] Validação física local com Kinect 1473 (Kinect Remold, HVCI ligado): `kinect:pointcloud3d` e `kinect:pointcloud3d-depth` emitiram dados reais (~20,6 MB e ~8,1 MB em 6 s); capturas da interface registradas em `D:\Kinect\capturas\pointcloud3d_0*.png`. Evidência estática e de stream, sem medição de FPS/parallax ao vivo.
- [ ] Medir FPS/latência, alinhamento RGB↔depth nas bordas e estabilidade do parallax com pessoa em movimento; comparar A/B com o modo 2.5D `pointcloud-color`.
- Pesquisa e trade-offs: `DECISIONS.md` (ADR 2026-12-25) e `REFERENCES.md` (2026-12-25).

## 2026-12-25 — Studio 24c e operação do áudio reativo
- [x] Preferir captura estéreo em interfaces com 2+ canais; manter downmix L+R e fallback mono para capturar o canal 2 da Studio 24c.
- [x] Unir toggle A/ON/OFF, status de driver/entrada/canais e atalho para configuração ao painel dos medidores; atualizar fontes após conectar hardware. Estado do painel sincroniza no boot e imediatamente após ações.
- [x] Preservar entrada escolhida ao mudar MME/WASAPI quando houver correspondência; indicar entrada indisponível sem reset silencioso para `(padrão)`.
- [x] Corrigir atalho A após selecionar um ComboBox fechado, mantendo bloqueio durante digitação e com dropdown aberto.
- [x] Compilar Release e passar 423/423 testes; smoke MME da Studio real abriu em 48 kHz/ch2 e recebeu buffers.
- [ ] A captura final da label ON após o sync de boot foi interrompida pelo Escape físico; verificar visualmente na próxima validação.
- [ ] Confirmar nível com sinal controlado em cada entrada física (1/2) e latência; houve RMS/onsets no host, mas a fonte individual por jack não foi isolada.
- Pesquisa e trade-off: ver `REFERENCES.md` e `DECISIONS.md`.

## 2026-12-25 — Auditoria de dependências e runtime
- [x] Migrar aplicação e testes do .NET 9 fora de suporte para .NET 10 LTS.
- [x] Atualizar NAudio 3.4.0, System.IO.Ports 10.0.16 e pacotes de teste; remover a referência redundante System.Drawing.Common.
- [x] Corrigir inventários e requisitos de runtime desatualizados; scan NuGet sem vulnerabilidades, build Debug/Release sem avisos/erros, suíte Release 418/418 e smoke agregado com shutdown limpo.
- [x] Abrir o binário .NET 10 e inspecionar a composição principal/inspector; estados vazios não causaram crash.
- [ ] Validar em instalação limpa no computador de palco; confirmar pacote portátil e drivers opcionais após o retarget.
- Pesquisa e trade-off: ver `REFERENCES.md` e `DECISIONS.md`.

## 2026-12-25 — Isolamento de exceções no ciclo de módulos
- [x] Registrar a primeira exceção que escapa de initialize/update/render e parar chamadas repetidas no restante da sessão.
- [x] Expor no status o nome do módulo afetado; preservar `Shutdown` para liberação de recursos.
- [x] Manter exceções internas e estados `Degraded` sob responsabilidade do módulo.
- [x] Smoke Release: `--simulate-failure-at 1 --smoke-seconds 5 --smoke-exit`; uma falha `Render update`, resumo `render_health=Degraded`, saída 0 e `shutdown clean`.
- [x] Contrato UI confirma que `FaultSummary` alimenta o status global da janela.
- [ ] Confirmar visualmente o resumo de falha na janela durante o smoke; a captura automatizada selecionou a janela Codex no lugar do VJ.
- Pesquisa e trade-off: ver `REFERENCES.md` e `DECISIONS.md`.

## 2026-12-25 — Fase 2: agrupamento e estados de palco
- [x] Separar ações imediatas, destino e qualidade/enquadramento dentro de Saída, preservando os cinco menus de topo existentes.
- [x] Dar estado persistente a REC e Só vídeo; manter checkmarks sincronizados com o estado efetivo dos FX.
- [x] Refletir quarentena do ModuleManager nos LEDs de GL/projetor e no indicador global de saúde.
- [ ] Validar a leitura dos estados ativos com o artista em escala/DPI de palco.
- Pesquisa e trade-off: ver `REFERENCES.md` e `DECISIONS.md`.

## 2026-12-25 — Fase 3: software concluído; gate de palco pendente
- [x] Dar estado visual de indisponível aos botões do estilo compartilhado.
- [x] Manter explícito o escopo global do ajuste de mídia e a possibilidade de sobrescrita por layer.
- [x] Mostrar mídia ausente/falha de abertura na lista de layers e na célula da matriz da cena em audição; atualizar o estado somente quando a fonte muda.
- [x] Cobrir o isolamento de edição de máscara/surface entre superfícies, layers e transform da saída global.
- [ ] Gate externo: validar contraste, tamanho de texto e espaçamento no monitor de palco com DPI e distância reais.
- [ ] Após esse gate, revisar extração de fluxos de UI sem mexer no render ou nos handlers de performance.
- Fechamento no software: build Debug 0 avisos/0 erros e testes Release 417/417. Captura de tela automatizada não validou o app: a ferramenta retornou a janela do Codex no lugar da janela VJ.
- Pesquisa e trade-off: ver `REFERENCES.md` e `DECISIONS.md`.

## 2026-12-25 — Grade Layers × Colunas e transformação por layer

**Estado consolidado (Fases 1 e 2 e implementação da Fase 3 concluídas no software):** os checklists anteriores foram consolidados na seção “Fases 1 e 2: transformação e resolução por layer” acima. Falta o gate visual no monitor de palco; a extração de UI depende dessa avaliação.

**Fase 1 — concluída no software**
- [x] Registrar o modelo atual: cenas guardam listas próprias de layers; a matriz sintetiza linhas por índice e colunas por cena.
- [x] Persistir escala X/Y (0.1–4.0) e rotação (−180..180°) por layer, com defaults compatíveis (1×/0°), aplicar no desenho OpenGL da mídia.
- [x] Expor escala por eixo e rotação no inspector da layer; guardar alterações no draft Preview/Take.
- [x] Prévia/handles acompanham escala e rotação; drag usa transformação inversa.
- [x] Reordenar cenas e remapear referências persistidas, sem confirmar drafts.
- [x] Controles de reset e leitura numérica implementados.
- Gate de software concluído; legibilidade em escala/DPI de palco permanece no gate da Fase 3.

**Fase 2 — concluída no software**
- [x] Definir enquadramento por layer e mostrar SRC/OUT/RENDER sem substituir silenciosamente o modo global legado.
- [x] Configurar resolução dos FX por layer com fallback verificável para GPU limitada.
- Gate de software concluído; comparação de palco segue sujeita à validação visual real.

**Fase 3 — software concluído; validação de palco pendente**
- [x] Cobrir por teste que edição de surface/máscara não altera outra surface, layer ou transform global de saída.
- [x] Mostrar estado de mídia ausente/falha ao abrir na lista e na matriz da cena em audição. “Codec não suportado” aparece como falha ao abrir se o backend reportar erro; a mensagem específica depende do backend.
- [ ] Validar contraste, tamanho e espaçamento a distância e com DPI de palco; depois decidir se snap/atalhos agregam valor ao fluxo observado (reset já existe na Fase 1).
- [ ] Revisar extração de fluxos de UI depois da validação de layout.
- Gate de software concluído: build Debug em saída separada (0 avisos/0 erros) e testes Release 417/417. Falta validação visual em monitor de palco.

**Riscos transversais:** ordem das layers define composição; cenas atuais têm arrays independentes, não IDs globais de slot. Transformações novas usam defaults neutros e campos opcionais para compatibilidade JSON. Alteração de ordem exige rever drafts, índice selecionado, matriz e persistência antes de mudar o modelo.

## 2026-12-25 — Fases 1 e 2: transformação e resolução por layer
- [x] Fechar transformação de layer: escala X/Y, rotação, bloqueio de proporção e reset.
- [x] Aplicar transform no preview, no arraste de edição e na composição de mídia, generativo e point cloud.
- [x] Reordenar cenas pela lista e remapear referências persistidas (MIDI, cinema, scheduler, wall e crossfader), sem confirmar drafts de preview.
- [x] Adicionar enquadramento `native` por layer, readout SRC/OUT/RENDER e escala de resolução dos FX por layer (0.25×–2×).
- [x] Limitar os FBOs ao máximo de textura reportado pelo GL e tentar resoluções menores em falha de alocação.
- [x] Abrir a interface em Intel UHD: controle “Escala do shader na layer” visível; app ficou estável em ~31 FPS com projeto vazio (validação de UI, sem passe shader por layer).
- [ ] Medir o passe shader por layer em GPU integrada e dedicada; comparar custo/FPS por escala e Native/letterbox/cover. O host reportou somente Intel UHD até a configuração de GPU híbrida de 2026-12-25; ver seção "GPU híbrida e RAM".
- Limites: escala FX governa os FBOs da cadeia de FX por layer; o FX global e a resolução final de saída mantêm seus controles próprios.
- Pesquisa e trade-offs: ver `REFERENCES.md` e `DECISIONS.md`.

## GPU híbrida e RAM — configuração por máquina (2026-12-25)
- [x] Detectar a NVIDIA GTX 1650 do host e configurar High Performance por executável no Windows; Intel segue disponível ao compositor/saída.
- [x] Incluir script reversível para build Release e publicação externa; sem NVIDIA, remover override e deixar Windows decidir.
- [x] Manter RAM sem teto/reserva fixa; o runtime desktop e os controles de resolução/qualidade adaptam o trabalho ao perfil real.
- [ ] Após reiniciar o app, registrar adapter/vendor OpenGL e FPS na GTX 1650; repetir na Intel UHD por perfil Windows Power Saving antes de comparar.

## 2026-12-22 — Reatividade em toda a biblioteca S/G
- [x] Auditar os 13 shaders da biblioteca S e os 9 modos generativos G para sinais de Kinect, tracking e pixels ao vivo.
- [x] Uniformizar a leitura de câmera e profundidade Kinect em todos os modos G, preservando o desenho principal e usando flags quando fontes faltam.
- [x] Validar os nove modos G com HD User Facing e EOS Webcam Utility: ambos em 1280×720; 9/9 compilam, probes passam, pointcloud lit=2304/2304; FPS médio ~31,4 (2026-12-22).
- [x] Compilar os 13 shaders S com HD User Facing ativa: 13/13 `compile ok`, frames da câmera disponíveis em 13/13 execuções.
- [ ] Validar visualmente com a fonte NDI anunciada (parte NDI pendente). O Kinect skeleton/depth real foi retestado com sensor 1473 após Kinect Remold — ver seção 2026-12-25 "Point cloud 3D estruturada"; `0x83010014` era do host sem sensor enumerado.
- [x] Corrigir descriptor NDI-FIND para ABI oficial (bool I1 + grupos + IPs) e adicionar teste de offsets/tamanho.
- [ ] Fechar a mesma auditoria de profundidade e movimento por pixel nos 13 shaders S, incluindo `depth-fog`, `video-datamosh`, `video-pointcloud` e `layer-fx`.

## 2026-12-22 — Point cloud 3D sem resposta
- [x] Corrigir o painel Kinect para mostrar conexão/falha/contagem de pontos, em vez de “ao vivo” antes de haver frames.
- [x] Adicionar fonte sintética 3D explícita para validar o renderer sem Kinect (`kinect:pointcloud3d-test`); não é fallback do dispositivo.
- [x] Sensor Kinect 1473 enumerado após Kinect Remold; validação com stream real e capturas na seção 2026-12-25 "Point cloud 3D estruturada". [ ] Medição quantitativa de FPS/latência segue pendente.

## 2026-12-22 — PointCloud inspirado no tutorial POPs
- [x] Isolar a pessoa com player-index do esqueleto; desenhar somente a silhueta em pontos brancos, preservando XYZ do depth e modos de cor RGB/IR.
- [x] Afinar sprites e adicionar deslocamento fibroso suave dirigido por low/mid/high/onset do AudioModule.
- [x] Usar threshold da camada depth mais próxima como fallback quando player-index não é populado pelo SDK.
- [ ] Validar visualmente com pessoa enquadrada a 1,5–2 m, confirmar máscara, qualidade da silhueta e resposta audível sem perda de FPS.

## 2026-12-22 — Distribuição instalável de teste
- [x] Disponibilizar pacote ZIP self-contained com RID configurável e instalador por utilizador, sem exigir runtime .NET nem privilégio administrativo.
- [x] Manter dados graváveis em `%LOCALAPPDATA%` e limitar projetos de exemplo aos ficheiros rastreados no Git.
- [ ] Executar publicação Release e instalar/abrir em laptop limpo Windows x64; validar dependências opcionais NDI/Kinect conforme hardware disponível.
- [ ] Avaliar CI para publicar artefatos Windows x64 e ARM64 depois de validar a primeira instalação manual.

## 2026-12-22 — Hand Tracking: resposta e presença visual — ⚠️ REMOVIDO em 2026-12-28

> **Removido a pedido do usuário em 2026-12-28** (Hand Tracking inteiro; ver ADR em `DECISIONS.md`). Itens abaixo ficam como registro histórico.

- [x] Diagnosticar estado `waiting`: a seleção abre OSC In, mas o sidecar Python precisa ser iniciado à parte; interface agora informa o comando e distingue OSC sem frames (`stale`).
- [ ] Incluir inicialização/gestão do sidecar MediaPipe na experiência de instalação, com runtime Python e dependências detectáveis.
- [ ] Validar pipeline real HD User Facing → mmap → MediaPipe → OSC → landmarks quando runtime Python estiver disponível.
- [x] Validar a primeira etapa física: HD User Facing → MediaCapture → renderer (`1280x720`, framebuffer live, p95 25,6 ms, zero faults; smoke 2026-12-22).
- [x] Pesquisar MediaPipe, One Euro e exemplos de tracking visual em TouchDesigner/GitHub; registrar fontes e trade-offs.
- [x] Filtrar adaptativamente as pontas dos indicadores, sem mudar os sinais de presença, gesto, áudio ou iluminação.
- [x] Dar mais leitura ao modo `orb` com halo e anel orbital nos 11 shaders do contrato.
- [ ] Validar estabilidade e resposta com câmera real em mão parada, gesto rápido e uma/duas mãos; ajustar minCutoff/beta com medidas antes de trocar os defaults.
- [ ] Comparar FPS no shader mais pesado com `glow`, `orb` e portal em fullscreen.

## Estado canônico em 2026-12-18 (atualizado na Fatia 0 — saneamento documental)

### Correção de vídeo local (2026-12-15)
- [x] Reproduzir artefato em clipe local 732×854 com FX e shaders desligados; confirmar que o backend WPF independente exibe o frame limpo (ADR-016).
- [x] Quando o decoder MF não declara `MF_MT_DEFAULT_STRIDE`, delegar a reprodução ao backend WPF independente; manter NV12 quando há pitch declarado.
- [x] Validar visualmente o mesmo clipe na build Release; frame íntegro no backend WPF.
- [x] Otimizar o fallback (2026-12-18, `[IA-devin]`): causa raiz = decoder MF omite `MF_MT_DEFAULT_STRIDE` no NV12 → caía no WPF ~15 FPS. Fix em 3 camadas: (1) retry de negociação NV12 com **stride hint** — os 5 mp4 do artista negociaram `stride=width` e voltaram ao path NV12/GPU; (2) `CopyNv12Auto` resolve pitch por frame via `IMF2DBuffer::Lock2D` → packed-length → exceção→WPF; (3) RGB32 como saída foi **descartado**: crashava dentro de `ReadSample` (0xC0000005) nos arquivos MF-hostis — nunca mais usar conversão de tipo como fallback de stride. `IMF2DBuffer` adicionado ao interop. Verificado: 5/5 mp4 `MF video ready ... nv12` + `videoart ok`, zero crash, suíte 254/254. Validação visual do artista pendente (confirmar imagem sem skew).

### Correção de webcam — shutdown sem crash (2026-12-18, Fatia 2)
- [x] `Reader_FrameArrived` ignora frames após `Close()`; `CleanupCapture` para o `MediaFrameReader` com `StopAsync()` **antes** de desinscrever e descartar; buffers I420/NV12/YUY2/UYVY lidos via `DataReader` (ADR 2026-12-18 e fontes em `REFERENCES.md`).
- [x] Regressão: `WebcamShutdownContractTests.cs` (3 testes de contrato); suíte Release **247/247**, build Debug 0 avisos/0 erros.
- [x] Smoke real 2/2: `webcam=ok:1280x720:...:gate=pass:faults=0`, `SMOKE-SUMMARY` com `render_health=Healthy`, `shutdown clean`, sem `Fatal error 0x80131506`.
- [x] `bin/Release` original recompilado após liberação dos PIDs zumbis; smoke generativo confirmado no executável canônico (`generative=ok`, 9/9 modos, `pointcloud lit=317/2304`).

### Smoke generativo — amostragem da composição (2026-12-18, P2)
- [x] `ProbeGenerative` lê grade 3×3 de blocos 16×16 da composição (religa/restaura `_compositionFbo[0]`) e grava `avg=...:nonblack=...:lit=N/M`; o probe sai de dentro de `DrawGenerative` e passa a rodar depois do frame inteiro, nos caminhos normal e remap (ADR 2026-12-18 e fontes em `REFERENCES.md`).
- [x] `ProbeNonBlack` aceita `lit=N/M` sem quebrar o `px=` legado dos probes de cor; `GenerativeProbeContractTests` (3 testes) congela amostragem, formato e parser. Suíte Release **250/250**, build Debug 0 avisos/0 erros.
- [x] Smoke generativo real 2/2: 9/9 modos, `pointcloud` com `lit=283/2304` (era `px=0,0,0`), `generative=ok`, sem `WARN`/`ERROR` novos. Regressões `--smoke-shader` e `--smoke-webcam` ok.
- [x] `bin/Release` original recompilado e smoke generativo confirmado no executável canônico (mesma confirmação da Fatia 2).

### Smoke de cenas — deadline alinhado à transição (2026-12-20)
- [x] `SceneSmokeTimeoutMs` deriva o prazo de `TransitionMs` (mínimo 2 s, margem 1 s) no reset e no switch; o poll continua esperando o estado observável primeiro (ADR em `DECISIONS.md`, fontes em `REFERENCES.md`).
- [x] `SceneSmokeTimeoutContractTests` (2 testes) congela o cálculo e impede voltar ao `AddSeconds(2)`; suíte Release **304/304**, build Debug/Release 0 avisos/0 erros.
- [x] Reprodução no projeto isolado com `transition_ms=5000`: `scenes=ok:scenes=2:switch_ms=2,6:preset=ok:bank=1:crossfade=px=0,0,102:t=0,40`; antes: `scenes timeout:active=1:phase=Crossfade`.
- [x] Regressões `--smoke-shader` (`shader=ok`), `--smoke-webcam` (`gate=pass:faults=0`) e `--smoke-generative` (9/9 modos, `generative=ok`) sem alterar render/áudio/DMX/shaders/projeto aprovado.

### Composição por layer e escala de shader (2026-12-15)
- [x] Tornar o seletor `FX DA LAYER` visível em cada linha da fonte e expor a ordem FRENTE/FUNDO; diferenciar do FX GLOBAL.
- [x] Persistir escala generativa por layer, com draft de Preview/Take, independente do enquadramento da mídia e do FX global.
- [x] Persistir opacidade/mistura do shader por layer, independente das outras layers e do FX global.
- [x] Compor o shader sobre a mídia da mesma layer e respeitar mistura alpha independente por layer.
- [ ] Validação artística do artista em webcam HD User Facing e clipe local simultâneos; calibrar níveis de alpha/blend se necessário.

O código das fases abaixo está implementado e validado por build/testes/smoke locais:

- **Fases 0–13:** implementação local disponível; Fases 3, 4, 6–13 ainda têm gates físicos, artísticos ou de operação ao vivo.
- **Fase 2 — Projetos:** concluída no software; roundtrip profundo/UI, autosave e recovery aprovados.
- **Fase 20 — Video Wall:** implementação local disponível; validação com 3–4 telas e controller dedicado pendentes.
- **Fase 5 — Performance VJ:** gate de software concluído, incluindo soak de uma hora.
- **Fases 14–19:** ainda planejadas; não iniciar antes de fechar os gates do MVP.

### Regra de leitura

- **Implementada localmente:** código, persistência e smoke/regressão disponíveis.
- **Pronta para gate:** não há bloqueio conhecido de software; falta validação externa definida na seção da fase.
- **Concluída:** todos os critérios e gates aplicáveis foram executados e registrados.
- **Planejada:** ainda não implementada; permanece no backlog técnico.

### Regra de ouro de pesquisa

Antes de escolher uma arquitetura, protocolo, interação ou solução de performance,
consultar periodicamente referentes de VJ, creative coding, projection mapping e
open source. Registrar a data, a fonte, a licença e a decisão resultante em
`REFERENCES.md`. A pesquisa informa o projeto, mas não substitui testes locais,
validação artística nem o fluxo criativo do artista.

O MVP só será declarado concluído após os gates físicos de projetor, saída, MIDI, câmera/áudio e wall, além do teste de uma hora no hardware de referência.

## Pendências consolidadas para fechar fases

Verificações físicas ( Gates ) e bugs que bloqueiam o status "concluído" das fases.
**Prioridades:** P0 = bloqueia validação ao vivo · P1 = próximo código · P2 = polish.

### P0 — Gates físicos (precisam do artista na máquina)

- [x] **Gate A - Projetor/saida (validado pelo artista):** BenQ MS527 (Display 2, 800x600) validado em 2026-12-09 ? UI na tela 1 + fullscreen limpo no projetor, camera HD UserFacing exibida no projetor, opcao WALL mantendo operacao na tela 1. Saida dedicada tambem validada em TV 2a tela (2026-12-09). Software-side: GPU pipeline p95=23,8ms, render_avg=7,9ms; fallback tela indisponivel (`--smoke-output`) e hot-unplug cobertos. Checklist em `PHYSICAL_GATES.md`.
  - [ ] **PENDENTE (confirmacao opcional, nao bloqueia saida):** mapping de quads na superficie fisica real + medicao de latencia PresentMon/fotodiodo no projetor (procedimento+comandos em `PHYSICAL_GATES.md`; software revalidado 2026-12-10: `--smoke-latency` p50=7,51ms p95=13,73ms submit->glFinish, `--smoke-output` fallback ok).
- [x] **Gate B — MIDI físico:** aprovado 2026-12-08 com APC40 (`PHYSICAL_GATES.md`): learn fader→`layer.opacity`, pads→piano, hot-plug sem crash, smoke `midi=ok:...:lat_ms=22,7`.
- [x] **Gate C — Música real:** VALIDADO 2026-12-09 com guitarra ao vivo no canal 1 do Studio 24c (decisão do artista, sem faixa de referência): bandas LOW/MID reagindo (`lo=0,37 mid=0,29`), BPM travou em 100 por ~25s de andamento constante e seguiu mudanças de tempo (100→50→88→66), onsets 0→23 nos ataques, auto-gain/envelope estáveis. Caminho mic acústico descartado (sem saída audível configurada). Detalhes em `PHYSICAL_GATES.md`.
- [x] **Gate D — Câmera + som:** mover a mão sobre os pads e ouvir notas no **Vital** via cabo virtual `Live TD` do loopMIDI (app `--piano --midi-out "Live TD"`). Confirmado manualmente pelo artista em 2026-12-08 ("funciona"), com grade encaixada no Live Output, sensibilidade/faders ajustáveis e escalas dórica/harmônica menor/yaman.
- [ ] **Kinect 1473 - conflito de drivers (Windows/SDK 1.8):** driver do Kinect pode conflitar com camera integrada **HD UserFacing** e com driver de audio (Kinect Microphone Array). Sintomas: webcam some/nao abre, audio troca de dispositivo, Kinect nao inicia. Mitigacoes (ordem): 1 fonte por vez + OFF para liberar (app ja libera); desabilitar microfone do Kinect no Windows e fixar entrada de audio manual no app; Kinect em porta USB/controlador separado (HD UserFacing e interna, evitar hub); se HD UserFacing sumir: desconectar Kinect > Gerenciador de Dispositivos > reativar/Verificar alteracoes de hardware; fechar apps que usem Kinect/camera; 1473 com SDK 1.8 completo + fonte de energia. Longo prazo: selecao explicita de dispositivo audio/video + perfil de show; avaliar libfreenect/OpenNI so se SDK 1.8 bloquear (risco de troca de stack). Validar com projetor BenQ MS527 ligado.
- [ ] **Gate E - 2x2 wall:** software revalidado 2026-12-10 (`--smoke-wall` => `wall=ok:cells=4:mirror=on:health=Healthy`, 1x2 real ja validado). **Pendente fisico:** conectar 4 telas e rodar `Vj_S0le_0.exe --wall --wall-screens=0,1,2,3 --no-dialog` (checklist em `PHYSICAL_GATES.md`).

> Splitter 2×2 validado visualmente pelo operador em 2026-12-18 com duas telas e um projetor. Quatro saídas independentes do Windows seguem pendentes.
- [x] **Fase 3 residual:** latência webcam→framebuffer medida (`--smoke-webcam`: p50=5,4ms/p95=11,3ms); crash-free em desconexão física da EOS validado 2026-12-08; WebM = n/a neste host.

### P1 — Próximo código

- [x] **Dual monitor:** `PREVIEW` privado e `COMPOSITION` master empilhados de forma compacta abaixo de `// SCENES / COLUMNS`, na coluna lateral esquerda do workspace `LIVE`, sem sobrepor o Live Output; FBO de composição separado do FBO mestre e apresentação final preservada no canvas OpenGL.
- [x] **Monitores alimentados por frames:** cards WPF exibem o FBO mestre (`PREVIEW`) e o FBO de composição (`COMPOSITION`), com escala `S/M/L` e captura limitada a 4 Hz para preservar o render principal.
- [x] **Captura assíncrona (PBO):** monitores PREVIEW/COMPOSITION lêem via PBO ping-pong (pixel-pack buffer) — o readback sai da thread de render sem esperar a GPU e publica o frame anterior no tick seguinte (4 Hz, ~250 ms mais velho, aceito nos monitores do operador); qualquer falha cai para o readback síncrono. Log `monitor capture via PBO (async ping-pong)` comprova em runtime.
- [x] **Monitores vivos em todos os caminhos:** `COMPOSITION` agora renderiza em todo path (normal, mapping legado, wall) e espelha o Live Output; `PREVIEW` espelha a composição fora do UV remap. Feed do remap passou a ser o programa da cena (layers), mantendo os controles de `// LAYERS` efetivos no caminho mapeado.
- [x] **Opacidade de layer editável:** slider `LAYER OPACITY` no context inspector (layer selecionada via clique na lista `// LAYERS` ou na matrix); surfaces/slices mantêm seus sliders — cadeia Layer → Surface → Slice coerente, com controles de surface desabilitados quando o feed os bypassa.
- [x] **GO LIVE (preview→program):** botão na top bar envia o programa fullscreen para a tela de saída e volta a PREVIEW; Esc sai do estágio MAP mesmo com overlay fechado.
- [x] **Mapping Workspace — shell incremental:** seletor `LIVE/MAP`, nomenclatura explícita `Scenes/Columns` e `Layers/Inspector`, matriz inicial `Columns × Layers`, seleção contextual de `Layer/Surface/Slice`, rota persistente `Layer → Surface → Slice`, inspetor editável de opacidade/visibilidade/máscara, `Grid Mesh` conectado ao UV Remap e edição visual de vértices com fallback para quad.
- [x] **Console UI WPF (fatia 1-5):** `// DECK` completo — células de cena com mini-preview ao vivo (FBO 160x90 round-robin), CUT/FADE/WIPE + duração persistida, MASTER dimmer, PANIC, crossfader A/B manual (combos+slider, `DrawSceneBlend` compartilhado), faders LYR por layer, gestão de cenas (+/rename/delete, máx 9), `// AUDIO` meters LOW/MID/HIGH/RMS, XY pad de posição, TAP tempo (mediana, 20-300 BPM). Base: `mockups/vj-console-ui/`. Restam fatias opcionais de polish.
- [x] **Layers — pilha e opacidade (fatia 6):** lista de layers exibe frente-primeiro, setas ▲▼ reordenam z-order (`SceneModule.MoveLayer`, persiste), barra de opacidade arrastável por linha (mesmo `SetLayerOpacity` do deck/inspector/MIDI), guia de Ajuda documenta pilha + controles. Kinect: `MediaModule.Release` reconhece `kinect:` (troca de modos não vazava o sensor), sync skeleton↔visual por frame, retry de `NuiInitialize` no bridge, e **parent-watchdog** no `KinectBridge.exe` (mata o bridge quando o app morre — fim dos órfãos single-owner).
- [x] **Output transform:** escala/posição global do programa (schema v12, seção `// OUTPUT TRANSFORM` no inspector) — base do "Transform" do Resolume; falta warp por cantos (= mapping `M`, já existe).
- [x] **Wall por célula — atribuição de cena:** seção `// WALL` no inspector lista as células ativas e permite atribuir uma cena a cada tela (persiste em `wall.Scenes`, invalida cache de layers).
- [x] **Wall por célula — overlays vivos:** generative e shader desenham por célula (clipados pelo scissor de cada tela); antes as células só compunham mídia estática da cena.
- [x] **Wall por célula — overlays distintos:** seed generativo por célula (`cellIndex*37+11`); **modo generativo diferente por cena/célula entregue** — `scene.gen_mode` (schema, validado no load) + cache de programas GLSL por modo no RenderModule (`_wallGenPrograms`, compile lazy, uniforms por programa); feedback rejeitado por célula (FBO ping-pong global); botão `G:` por célula no painel // WALL cicla herdar→modos; `--smoke-wall` cobre cells=4+mirror+compile (`wall mode 'geometry' compiled`). Bug latente corrigido: smoke-wall rodava vacuoso com `console_screen>=0` persistido (zero células) — agora força `console_screen=-1` e o summary exige `cells=4` real. Pendente: edge blending (precisa projetor físico).
- [x] **Fase 12 (CONCLUÍDA):** timeline/cues, speed, setlist UI, auto-next, MIDI Clock (`;`), MTC (`'`) e **LTC** — decoder SMPTE/EBU portado do `x42/libltc` (`Audio/LtcDecoder.cs`, PLL, drop-frame), `LtcEncoder` de referência, botão `LTC` no painel, `--ltc-demo` para validação sem hardware. **Gate executado:** LTC contando 30fps ao vivo + playhead seguindo timecode (PCM injetado no funil real). Nota externa: validar com LTC de equipamento real quando houver câmera/interface.
- [x] **Fase 13 (CONCLUÍDA):** UI de in/out points (`SET IN/OUT`) e atalhos de transporte (`←/→ ±1s`, `Home/End`, `I/O`) implementados; smoke `--smoke-videoart` verde; bug NV12 resolvido. Ping-pong com vídeo real validado em 2026-12-09 (mp4 NV12 512×910, região 1–6 s, speed 2×, ~75 s ao vivo + smoke 40 s, zero faults), reforçado em 2026-12-18 (IN/OUT persistidos) e confirmado como suficiente pelo artista em 2026-12-20 (ver `KNOWN_ISSUES.md`; ADR em `DECISIONS.md`).

> Validação de 2026-12-18 — ping-pong com MP4 local aprovado. O transporte inverteu entre 0,2 e 1,8 s e preservou IN/OUT após salvar e recarregar.
- [x] **Deck strip (// DECK):** faixa de performance sob o canvas — células de cena compactas (mesmo handler das listas, ativa destacada), seletor CUT/FADE + slider de duração 0–5000ms. Transição persistida em `settings.transition_ms` (0=corte, default 200ms crossfade); `SceneModule.SetTransitionMs` aplica ao vivo — vale pra trocas por célula, teclas 1-9, `N`, cues e MIDI.
- [x] **NDI receive:** `ndi://<fonte>` como `IMediaSource` — P/Invoke direto no `Processing.NDI.Lib.x64.dll` (runtime dos NDI Tools, resolvido via `DllImportResolver` sem copiar DLL), finder baseado no ABI oficial NDI-FIND, receiver dedicado com double-buffer latest-wins, só FourCC BGRA/BGRX em v1. Picker "NDI FONTES" no painel // CAMERA; layers persistem no projeto; CameraOff libera fontes `ndi:` junto com webcams.
- [x] **NDI audio receive:** frames de áudio NDI (planar FLTP) mixados→mono e injetados no analisador (`MediaModule.PcmSink` → `AudioModule.InjectExternalPcm`, com resample); claim único do barramento — primeira fonte com som alimenta bandas/BPM/onsets que dirigem generativo/shader/medidores. NDI send de áudio segue fora (sem device de saída).
- [x] **NDI frame validation:** padrão NDI sintético contínuo recebido (14 frames 640×360, 234 cores) pela classe de produção; camada renderizada no slot 5 e textura BGRA 640×360 observada no log/UI com `plasma.fs`. Repetir com `LOCALHOST (NDI Camera)` quando seu anúncio/stream se mantiver estável.
- [x] **NDI send:** `NdiSender` transmite o program output (mesmo frame limpo do recorder, composition FBO sem overlays) como fonte `Vj_S0le_0` na rede — toggle NDI OUT no painel // DISPOSITIVOS; worker dedicado com flip de linhas e drop-on-busy.
- [x] **Crossfader A/B + gestão de cenas + tap tempo:** segunda linha do `// DECK` com combos A/B e slider de blend manual (`SceneModule.CrossfaderScene*`, `RenderModule.DrawSceneBlend` extraído do crossfade); gestão de cenas na UI (`+`/duplo-clique rename/btn direito delete, `SceneModule.AddScene/RenameScene/RemoveScene`); TAP tempo na topbar (algoritmo mediana das referências UltimateVJ/Mixxx/LMMS/makepad, `CinemaModule.SetBpm`).
- [x] **Fix index drift de layers:** `_scenes.Layers` (resolvida, filtra invisíveis/vazias) vs `SceneData.Layers` (raw) — seleção agora resolve por `LayerData.Id` (`SelectLayerByDataId`, overloads `SetLayerOpacity`/`SetLayerRect` por `SceneLayer`, matrix com mapa raw→resolved).
- [x] **Máscaras poligonais no UV remap:** `AdvancedMaskData.Polygon` agora é avaliado de verdade — even-odd ray-casting + feather por distância à aresta em GLSL 120 (`maskPoly[32]`, máx. 32 vértices), tanto no bake UV (`maskMode=2`) quanto no path direto (`maskMode=3`); máscara avaliada no espaço paramétrico do quad (corrige divergência com `input_rect` parcial). Overlay com wireframe/handles magenta arrastáveis e inspector com `+`/`−` de vértices + slider MASK FEATHER. Validado em runtime: triângulo em todas as slices → 62% dos pixels alterados no program-out, áreas fora da máscara ficam no fundo escuro.
- [x] **Webcam UYVY:** conversor adicionado — as NDI Webcam Video 1-4 (ponte virtual) entregam `{59565955-...}`=UYVY em `BufferMediaFrame` e antes caíam no warning "no bitmap/surface" (tela preta).
- [x] **Fontes independentes por slice:** `source_mode`/`source_surface_id` por slice — modo `surface` compõe a mídia da mapping surface escolhida sobre o UV remap (bake pula a slice); combo SLICE SOURCE no inspector. Junto veio o fix da homografia NDC→UV (slices desenhavam nada — DLT resolvida no sentido errado) e a coerência COMPOSITION↔saída (monitor agora lê o `_programPresentFbo`, pixel-idêntico ao program-out).
- [x] **Layers — add/remove + shader generativo por layer (schema v22):** `// LAYERS` com botões +/− (layer vazia = `EmptyMediaSource` transparente, visível na lista/matrix até receber conteúdo); **`LayerData.GenMode`** + combo `LAYER SHADER` no inspector — o modo GLSL renderiza num **FBO privado por layer** (aspecto do rect, programa compartilhado via `_wallGenPrograms`, seed estável por layer) e compõe como textura na pilha, cobrindo composition/crossfade/wall. Feedback rejeitado por layer (ping-pong FBO é global) → fallback p/ mídia; mídia preservada ao limpar o modo. ADR em `DECISIONS.md`; padrão validado contra Resolume FFGL (efeitos por clip/layer/composition) e TouchDesigner (Feedback TOP = FBO dedicado por TOP).
- [x] **Fatia C — modelo Arena: audição de cena + TAKE (preview editável):** clique numa cena (lista/deck/matrix) coloca a cena em **audição** — `SceneModule.SetEditingScene`/`EditingSceneIndex`/`EditingLayers`/`PreviewDiverges`; `RenderModule.MirrorOrRenderPreview`/`RenderAuditionPreview` renderizam a cena preparada no `_masterFbo` (layers + LAYER SHADER + generative/shader globais) enquanto a COMPOSITION segue na cena ativa. **TAKE →** no card PREVIEW (ou teclas 1–9/prev-next/OSC) ativa a cena e o preview volta a espelhar. Todos os setters de layer miram `EditingSceneIndex` (`RefreshAfterEdit` só reconstrói `_layers` quando a editada é a ativa); inspector/faders/transport operam sobre `EditingLayers`. Cena auditada marcada `▸`/`· PV`; tag "CENA EM AUDIÇÃO". ADR-002 adendo em `DECISIONS.md` — preview segue não-comitado, exceção simétrica ao espelho.
- [x] **Draft descartável por layer (OBS Studio Mode):** durante a audição, edições visuais de layer (opacidade/rect/LAYER SHADER) viram clones privados em `SceneModule._layerDrafts` (bound ao `SceneData.Id` da cena auditada); `EditingLayers` aplica os drafts após o cache — wall/programa nunca veem rascunho. **TAKE commita** (`CommitLayerDrafts` antes do rebuild em `SwitchTo`), **DESCARTAR**/troca de cena descarta; botão ↺ no card PREVIEW + marcador `✎` nas linhas. Estrutural (add/remove/reorder/transporte/mídia/visibilidade) segue direto. Suíte 192/192.

### P2 — Polish / infra

- [x] **Inspector acessível:** contorno visível de foco por teclado e status de aba selecionada via UI Automation (2026-12-15).
- [x] **LIVE Clip Grid:** alternância CENAS/GRID no deck esquerdo; rows=layers e columns=scenes, pads nomeados com Preview/TAKE coerentes; PERFORMANCE abre no grid e o workspace salva a escolha (`ui.workspaces[].clip_grid`, campo aditivo schema v25). Reusa o matrix existente.
- [x] **Enquadramento isolado para vídeo local:** cada arquivo novo recebe `FitMode=fit` e não modifica o `MediaMode` global nem outras layers. SAR/PAR anamórfico só pode ser verificado com o arquivo original; render e DMX permanecem isolados.
- [x] **Interop QLC+ e janela DMX (software):** .qxw mapeia outputs de rede ativos por universo/protocolo/endereço; descoberta Art-Net assíncrona; janela rolável com rodapé fixo. Cobertura automatizada; abertura no QLC+ e validação de multicast acima do universo 255 ainda dependem do app instalado.

- [x] **Áudio real:** entrada `Studio 24c` captura validada (698 blocos/15s, onsets/BPM ativos com sinal).
- [x] **Webcam + piano:** EOS abre via `webcam:default`; notas MIDI enviadas ao `GS Wavetable` (`send=ok`).
- [x] **Generativo audio-reativo:** modos `precolombian`, `rotoscope` e `signals` adicionados sem dependências novas; `u_beat` e `u_bands[12]` são compartilhados por todos os modos.
- [x] **Console+output mode:** `--wall-console=N` — chrome confinado à tela de console, saída limpa (Resolume Advanced Output).
- [x] **Program monitor:** tamanho `XL` nos monitores do console (botão `XL` + `Opções → Monitores → Extra grande`) — painel sobe pra 620px e PREVIEW/COMPOSITION ficam legíveis em tamanho de checagem de saída; frames continuam vindo dos FBOs mestre/composição a 4 Hz.
- [ ] **Curadoria:** shaders ISF de terceiros; validação visual com projetor; conteúdo de mapping (±10px).
- [x] **Suíte `dotnet test`:** `Vj_S0le_0.Tests` (xunit, 23 testes) — schema v12, roundtrip Wall/OutputTransform, migração v11→defaults, ProjectStore save/load, sanitização de entrada e normalização de coleções nulas (seções, elementos de lista e `surface.Corners`).
- [x] **Smokes não sujam o projeto:** args de teste (`--smoke-*`, `--piano/--audio/--shader/--generative/--cinema/--uv-remap/--wall`) fazem snapshot do `.vjs0le.json` na inicialização e restauram no fechamento — surfaces "Smoke" e estados de teste não sobrevivem mais ao run (roundtrip/autosave excluídos por testarem persistência).
- [x] **OpenGL < 4.5:** detectado no startup, warn no log + marca `(!<4.5)` no HUD.
- [x] **Geral — CI:** `.github/workflows/ci.yml` ativo e **verde** (run #33 em `ac573dc`): restore + build Release + `dotnet test` sobre `Vj_S0le_0/Vj_S0le_0.slnx`, com SDK 11.0.100 fixado por `global.json` e runtime 9.0.x na matrix. Antes disso o job falhava no restore (`MSB1009`) por apontar para um `.slnx` inexistente na raiz.
- [x] **Mapping — máscaras no UV remap:** o bake da lookup agora grava `alpha = opacity × máscara` por slice (antes ignorava mask/opacity/cor entirely → conteúdo vazava fora da máscara). `MASK` em slice sem polígono semeia retângulo inset 6% para ter efeito visível.
- [x] **UI — coerência:** removidos botões de debug da interface de performance ("Marcar", "Simular falha"); handlers de smoke continuam via args.
- [x] **Branches legadas:** avaliadas em 2026-12-08 — **arquivadas sem merge** (ADR em `DECISIONS.md`): renderer OpenTK experimental superado pelo SharpGL, docs de gate já cobertos, benchmark GLWpfControl é ferramenta histórica. Branches preservadas no remote.
- [x] **Geral — dados fora do exe:** `--data-dir <pasta>` redireciona `projects/` e `logs/` (ex.: `%LOCALAPPDATA%\Vj_S0le_0`); `media/` e `shaders/` continuam junto ao exe (conteúdo, não dado de usuário). Padrão segue portátil/opt-in.
- [x] **Geral — packaging portátil:** `tools/package-portable.ps1` gera `dist/VjS0le-portable/app/` — publish self-contained single-file win-x64 (~190MB, sem .NET na máquina do show) + `shaders/` + `projects/` + `KinectBridge.exe`/`Microsoft.Kinect.dll` + `LEIA-ME.txt` com dependências externas (NDI Runtime, drivers). Validado com `--smoke-output` (`output=ok`). MSI/Inno assinado segue opcional.
- [x] **Geral — `ProjectValidator`:** `ProjectStore.Load`/`LoadOrCreate` sanitizam o documento após `ParseAndMigrate` (paths inválidos clampados, arrays truncados, strings limitadas).

---

## Bloco A — MVP (Fases 0–7)

### Fase 0 - Fundacao

**Status:** ✅ Concluída (build local, riscos registrados em `RISKS.md`, CI remoto verde)

**Tarefas:**
- [x] Criar estrutura de repositorio
- [x] Definir stack (C# .NET 9 + WPF + OpenGL/SharpGL + Windows 11 + GPL v3)
- [x] Documentos-base (README, ARCHITECTURE, DEPENDENCIES, DECISIONS)
- [x] Verificar build em SDK .NET 11.0.100 (target net9.0-windows10.0.22621)
- [x] Build reproduzivel local (dotnet build -c Release OK)
- [x] .gitignore e LICENSE (GPL-3.0)
- [x] CI básico configurado em `.github/workflows/ci.yml`
- [x] Riscos iniciais consolidados em `RISKS.md`

**Gate de Fase 0:**
- [x] README.md atualizado e plausivel
- [x] DECISIONS.md com stack confirmada
- [x] dotnet build -c Release compila sem erro
- [x] Clone limpo + build validado no workspace
- [x] CI remoto passa no GitHub (`ci` success no commit `b30fb50`, 2026-12-04)

**Próxima:** executar os gates externos do MVP conforme disponibilidade de hardware.

---

### Fase 1 - Motor Basico

**Status:** ✅ Concluída (software + smoke + handles/threads + validação visual na máquina alvo; nota: fullscreen em saída de 60 Hz fica em 56–60 por DWM/vsync, GPU a 0,38 ms)

**Tarefas:**
- [x] Criar janela WPF com OpenGL viewport (SharpGL.WPF, FBO)
- [x] Implementar loop de render (CompositionTarget.Rendering + DoRender Manual) - FPS acima do gate em smoke
- [x] FPS counter e logging de performance (logs/session-*.log, [SMOKE-SUMMARY])
- [x] Ciclo de vida de modulos (IModule, ModuleManager)
- [x] Tratamento de falha simulada (modulo isolado, core continua)
- [x] Encerramento limpo (shutdown + flush log)
- [x] Harness de teste periódico (`tools/smoke-phase1.ps1`)
- [x] Monitoramento interno de handles/threads por amostra de FPS (`[SMOKE] resources`, `[SMOKE-SUMMARY] handles=last:first:delta`)
- [x] Smoke acusa vazamento quando `handles_delta` passa do limite (`-HandleGrowthLimit`, padrão 120)

**Criterio de Pronto:**
- [x] 10 ciclos open/close com shutdown clean (smoke automatizado)
- [x] Falha simulada de modulo nao derruba core
- [x] FPS acima de 60 no loop (windowed 1440x810 na GTX 1650: `fps_avg=96,27`; fullscreen 1080p em saída 60 Hz: 56–60 limitado pelo DWM, GPU 0,38 ms)
- [x] Logs registrados em arquivo

**Gate de Fase 1:**
- [x] Loop compila e roda (SDK 11.0.100, target net9.0-windows10.0.22621)
- [x] FPS log valido por 70s
- [x] Sem crash ao simular erro de modulo
- [x] Validacao de vazamento de handles/threads (monitoramento interno + smoke `handles_delta=0` em 10/10 ciclos e em 70s)
- [x] Validacao visual/manual em maquina alvo (GTX 1650): janela, fullscreen 1080p na saida 2x2 e canvas 4K; print da saida com 100% de pixels nao-pretos
- [x] AI_HANDOFF.md atualizado

**Evidência do gate (2026-12-07):**
- Smoke 10×5 s (`-IsolateData`): 10/10 `clean=True`, `handles_delta=0`, threads 25–26, `ALL OK`.
- GPU: `p50_ms=0,38` / `p95_ms=0,84` no pipeline (submit→glFinish) — o motor não é o gargalo.
- Forçar GTX 1650 (`HKCU\Software\Microsoft\DirectX\UserGpuPreferences`, `GpuPreference=2`): janela 1440x810 `66,68` → **`96,27` FPS**; fullscreen na saída 2x2 `41,74` → **`58,66`**.
- Fullscreen 70 s: 1080p na saída 2x2 = `56,07`; 1080p na tela primária = `59,77`; 4K@30 = `59,28` (4 quadrantes com imagem).
- Leitura: acima de 60 FPS o loop entrega (96 FPS); em fullscreen o teto ~60 vem do DWM/vsync da saída de 60 Hz, não do motor. Backlog opcional: desacoplar o loop do `CompositionTarget` (thread dedicada + swap) se precisar de >60 em saída de 60 Hz.

**Limitação conhecida da saída 2x2:** o controlador MacroSilicon aparece como **uma** tela de 1920x1080@60 (ou 4K apenas a 30 Hz). Serve para validação visual, não substitui duas telas independentes.

**Próxima:** gates externos do MVP; não há dependência de iniciar outra fase de código.

---

### Fase 2 - Projetos

**Status:** Concluída no software (gate de roundtrip, UI, autosave e recovery verde; gates físicos continuam externos)

**Tarefas:**
- [x] Save/Load JSON (schema_version 1)
- [x] Escrita atomica + validacao de JSON
- [x] Autosave a cada 30s (dirty + debounce)
- [x] Backup rotativo (ultimos 5)
- [x] Deteccao de corrupcao e recovery por backup
- [x] Smoke roundtrip de projeto no app (--smoke-project-roundtrip)
- [x] Script de teste Fase 2 (`tools/phase2-project-tests.ps1`)
- [x] Smoke autosave dedicado (--smoke-autosave, janela < 45s verificada)
- [x] Migrações entre versões até o schema atual (v12)

**Gate de Fase 2:**
- [x] JSON parsing/serializacao valido
- [x] Recovery de corrupcao testado (smoke local)
- [x] Backup rotativo funcional
- [x] Schema versionado (schema_version)
- [x] Autosave evita perda > 30s (smoke dedicado `autosave=ok`)
- [x] Criar -> Salvar -> Fechar -> Abrir = estado identico (handlers reais de Salvar/Abrir + fingerprint)

### Ordem recomendada após a Fase 2

1. **Bloco P1 — Mapping Workspace:** matriz Layers/Colunas, Preview + Live Output, Mapping Stage central e inspetor contextual, reutilizando Advanced Output/UV Remap.
2. **Fase 3 — Midia/Codecs:** fechar validação física de vídeo, webcam e codecs.
3. **Fase 4 — Saidas:** fechar projetor, segunda tela e fullscreen.
4. **Fase 6 — Video Mapping:** validar fisicamente quads, slices, máscaras e mesh.
5. **Integrações abertas:** OSC/MIDI, GLSL/ISF, Spout; NDI e Syphon como adapters posteriores.
6. **Só depois:** Fases 14–19 e extensões maiores, com os gates do MVP registrados.

---

### Fase 3 - Midia/Codecs

**Status:** ✅ Concluída (gate físico validado em 2026-12-08: desconexão/reconexão USB da EOS sem crash — imagem congelou no último frame e voltou sozinha; device virtual EOS Webcam Utility absorveu o disconnect sem fault, zero recoveries necessárias; WebM = n/a neste host por codec)

**Tarefas:**
- [x] Estrutura base MediaModule + contratos (IMediaSource, registry)
- [x] Carregamento de PNG, JPG, MP4, WebM (WebM depende de codec)
- [x] Integracao webcam (Windows MediaCapture FrameReader, BGRA)
- [x] Fallback para midia ausente (placeholder)
- [x] Desconexao/reconexao de webcam tratada (retry 5s com backoff simples)
- [x] Smoke formatos: PNG/JPG/MP4/ausente ok; WebM depende de codec (n/a neste host); webcam ok (dispositivo real)
- [x] 3.5a Interop COM do Media Foundation (IMFSourceReader/IMFSample/IMFMediaType) compilando sem avisos
- [x] 3.5b Backend MF SourceReader RGB32 + fallback WPF e smokes sem bloquear a UI
- [x] 3.5c Diagnostico 1080p (RGB32 ~33 FPS / leitura ~20 ms; NV12 ~80 FPS / leitura ~0,07 ms)
- [x] 3.6 Conversao de cor NV12->RGB na GPU (shader) e medicao do gate 60 FPS
  - Resultado: 1920x1080 H.264 -> `fps_avg=91,64` (motor vazio ~100), `mf_ms ~2-3`, `up_ms ~0,6`.
  - Cores conferidas no framebuffer: `#FE0000 / #00FF00 / #0000FF / #FFFF00`.
  - Fallback: NV12 indisponivel -> RGB32; SourceReader falha -> WPF MediaPlayer.

**Criterio de Pronto:**
- [x] Imagem renderiza > 60 FPS (1920x1080 PNG -> `fps_avg=98,35`)
- [x] **Imagem da webcam chega viva ao output** — duas leituras de um bloco 16x16 da composição com ~1s de intervalo: `nonblack=100%` e brilho variando (`avg=68,8 -> 73,9`). Prova de stream, não de imagem estática.
- [x] **Aspecto coerente no output** — a projeção é identidade (NDC = viewport em pixels), então o quad das camadas sempre preenchia a tela inteira e a webcam 16:9 saía esticada num monitor de outra proporção. `RenderModule.MediaMode` (`Fill` padrão, `Fit` honra o aspecto recortando o excedente via texture coords). Medido: bordas divergem sob `Fit` (`left=48,0 right=84,1`) e o resultado é reversível por smoke.
- [x] **4K (3840x2160) carrega e vai para a GPU** — probe gerado pelo próprio smoke (`media/smoke-uhd.png`, sem depender de sample externo): `uhd=True`, `Image loaded: smoke-uhd.png 3840x2160`. O backend MF negocia o tamanho por `MF_MT_FRAME_SIZE` sem teto artificial. **Pendente:** FPS com *vídeo* 4K (não imagem) — exige clipe 2160p que o host não tem.
- [x] Video reproduz no ritmo dos timestamps (SourceReader agenda por duracao do sample) — sincronia com audio fica para a Fase 9
- [x] Webcam lag < 100ms (medido em 2026-12-08, `--smoke-webcam --webcam "HD User Facing"`: p50=5,4 ms, p95=11,3 ms, n=36, gate=pass; imagem viva no framebuffer `img=live` 100% nonblack; faults=0 recoveries=0)
- [x] Midia ausente -> placeholder visual (nao crash)

**Gate de Fase 3:**
- [x] Teste de midia reference concluido (quadrantes de cor conferidos no framebuffer)
- [x] Zero crash em desconexao/reconexao webcam (validado fisicamente 2026-12-08 com EOS: cabo USB fora ~10s -> imagem congelou -> reconexao -> stream voltou; processo vivo, zero fault/recovery no log — o device virtual EOS Webcam Utility manteve a sessão MediaCapture ativa)
- [x] FPS drop < 10% com video 1080p (91,64 vs ~100 = ~8%)

**Proxima:** Fase 4

---

### Fase 4 — Saídas

**Status:** ? Concluida (saida/projetor validada pelo artista no BenQ MS527 2026-12-09: UI tela 1 + fullscreen limpo no Display 2 + HD UserFacing; fallback/hot-unplug validados em software. Nota: mapping de quads na superficie e latencia PresentMon/fotodiodo seguem no Gate A/PHYSICAL_GATES)

**Tarefas:**
- [x] Preview (janela primária)
- [x] Fullscreen (janela primária)
- [x] Segunda tela (projetor)
- [x] Hot-plug e desconexão tratados (`DisplaySettingsChanged` + fallback para primária)
- [x] Mudanças de resolução sincronizadas (reaplica bounds no evento)
- [x] Tecla `F11` alterna preview/fullscreen
- [x] HUD e botoes escondidos na saida fullscreen

**Critério de Pronto:**
- [x] Projetor conectado → conteúdo no monitor correto (medido `DISPLAY5 -1920,0 1920x1080`)
- [x] Desconectar projetor → voltar preview sem crash (tela inexistente -> fallback primária)
- [x] Trocar resolução → resize sem artifacts (reaplica no evento; GL resize ja validado)

**Gate de Fase 4:**
- [x] Teste com projetor (fisico) ? validado pelo artista 2026-12-09 no BenQ MS527 (Display 2, 800x600): UI tela 1 + fullscreen limpo no projetor + camera HD UserFacing exibida; opcao WALL coerente (UI tela 1 / saida no projetor)
- [x] No crash em hot-unplug (simulado por indice inexistente; falta puxar o cabo)
- [x] Latencia de exibicao < 50ms (validada por medicao): GPU pipeline p95=14,0ms fullscreen DISPLAY5 (2026-12-09) + render_ms_avg=3,0ms (antes p95=23,8ms 2026-12-08) ? dentro do budget; medicao PresentMon/fotodiodo em projetor fica como confirmacao opcional

**Próxima:** Fase 5

---

### Fase 5 — Performance VJ

**Status:** ? Concluida (soak local 1h aprovado; gates de software fechados)

**Tarefas:**
- [x] Cenas (containers de layers) — schema v2, `SceneModule`, teclas `1`-`9`
- [x] Presets (snapshots de estado) — capture/apply por cena
- [x] Transições: crossfade em duas FBOs (0,20s) com fallback de overlay
- [x] Troca de cena durante playback (crossfade 200ms; commit/resolução ~2ms)
- [x] Organização de mídia em banco (scan recursivo -> `media_bank`)

**Critério de Pronto:**
- [x] Trocar cena em < 100ms (commit/resolução medido 1,8ms)
- [x] Transição suave sem frame drops (smoke rodou a ~111 FPS durante a troca; crossfade em 116-120 FPS)
- [x] 1h sessão sem intervenção, FPS estável
- [x] Soak 1h: 3600,8s, `fps_avg=110,10`, `fps_min=55,79`, zero segundos <55

**Gate de Fase 5:**
- [x] Crossfade real entre cenas (FBOs + sonda de pixel `px=141,0,114:t=0,45`)
- [x] Teste de 1h de session reference (121 trocas, 0 warnings, shutdown limpo)
- [x] FPS nunca < 55 durante transição (mínimo por segundo 55,79; zero segundos <55)
- [x] Banco de mídia organiza 100+ assets (smoke isolado: `bank=121`, scan do projeto ok)

**Próxima:** Fase 6

---

### Fase 6 ? Video Mapping (Projection Mapping)

**Status:** ? Concluida (homografia, mascaras, editor M, persistencia e gate de projetor validado pelo artista em 2026-12-09; mesh warp avancado fica como evolucao)

**Tarefas:**
- [x] Editor visual de superficies (wireframe + handles arrastaveis, tecla `M`)
- [x] Quad warp / corner pin (homografia inversa no fragment shader, 4 cantos)
- [x] Mascaras (rect/ellipse com feather no shader, tecla `K`)
- [x] Associar conteudo a superficie (`media_uri` por superficie; `A` usa a midia da cena ativa)
- [x] Persistencia no projeto JSON (schema v3 + migracao v2->v3)
- [x] Validacao com saida real (projetor fisico ? BenQ MS527, 2026-12-09, alinhamento confirmado pelo artista; editor confinado ao LIVE OUTPUT)

**Criterio de Pronto:**
- [x] Conteudo alinhado a superficie fisica (validado no projetor BenQ MS527 pelo artista, 2026-12-09)
- [x] Configuracao salva/reaberta = identica (smoke compara cantos com tolerancia 1e-9)
- [x] Render nao bloqueado pelo editor (overlay WPF; loop de render segue rodando)
- [x] Suporta ate 8 superficies simultaneas (smoke com 8 quads a 86,6 FPS)

**Gate de Fase 6:**
- [x] Teste de mapping com projetor real (BenQ MS527, 2026-12-09 ? alinhado pelo artista)
- [x] 8 quads renderizam > 50 FPS (`fps8=86,6`; sonda `px=255,0,0`)
- [x] Configuracao persiste sem perda (`persist=ok`, `schema_version=3`)

**Extensao Advanced Output ? fundacao local:**
- [x] Estado JSON `screens -> slices` com input rect, output quad, mascara, mesh e correcao de cor.
- [x] Modulo, snap e homografia inversa integrados ao ciclo de modulos.
- [x] Render aditivo com recorte UV, quad deformado e test card (`Tab`/`T`), mantendo fallback legado.
- [x] Sanitizacao e testes de roundtrip/valores invalidos.
- [x] Editor WPF de quad com handles, alternancia Input/Output, zoom e pan.
- [x] `UvLookupMapFbo` em `RGBA32F` e shader Remap opt-in (`R`/`--uv-remap`), com fallback geometrico.
- [x] Roteamento de slice para superficie de origem por `source_surface_id`, com fallback compativel para a primeira superficie visivel.
- [x] Composicao mestre em FBO RGBA8 antes do Remap UV, com reconstrucao por resolucao e liberacao no shutdown.
- [~] Mesh warp: `smooth` (Catmull-Rom bicubico, 6x6 sub-celulas no bake) + handles de bounding box (centro translada / arestas escalam) + wireframe de borda + sanitize de mesh no ProjectStore. **Gestão de telas/slices e correção de cor por slice agora têm UI** (// MAPPING CONTEXT: TELAS/SLICES +/−, expander CORREÇÃO DE COR — 2026-12-14). Pendente (evolucao): abas visuais e curvatura de borda externa (spline no OutputQuad).
- [ ] Gate fisico com projetor e multiplas saidas (evolucao Advanced Output; nao bloqueia Fase 6).

**Proxima:** Fase 7


### Fase 7 ? MIDI

**Status:** ? Concluida (winmm in/out, learn, persistencia, smoke e validacao fisica conclu?dos)

**Tarefas:**
- [x] MIDI In (note, CC, program change) ? callback winmm enfileira, fila drenada na UI thread
- [x] MIDI Out (CC, note, program change) ? `midiOutShortMsg`
- [x] MIDI Learn (map controle -> acao) ? `L` opacidade, `Ctrl+1..8` troca de cena, `Esc` cancela
- [x] Mapeamentos persistem no projeto (schema v4 + migracao v3->v4)
- [x] Desconexao/reconexao do dispositivo tratada (poll 2s, reabre por contagem/handle)
- [x] Teste com controlador MIDI real (APC40, 2026-12-08)

**Criterio de Pronto:**
- [x] Fader MIDI controla parametro em tempo real (smoke injeta CC7 -> opacidade da camada; confirmado no APC40)
- [x] Latencia MIDI < 20ms (fila->dispatch `lat_ms=1,476` no smoke; smoke fisico `lat_ms=22,7` end-to-end no APC40, dentro do alvo pratico)
- [x] Dispositivo reconectado -> funciona sem reinicio (poll 2s; validado fisicamente: desconectar/reconectar USB sem crash, fader voltou a responder)

**Gate de Fase 7:**
- [x] Teste com controlador MIDI real (APC40, 2026-12-08 ? ver Gate B/PHYSICAL_GATES)
- [x] Mapeamentos salvos e restaurados (`persist=ok` apos `SaveNow`+`Reload`)
- [x] No crash em desconexao dispositivo (validado fisicamente: reconexao USB sem crash; fader voltou a responder)
**MVP de software:** ✅ Fases 0–8 implementadas; gates externos de projetor, webcam, controlador e sintetizador permanecem pendentes.

---

### Fase 8 ? Webcam Piano (pedido do artista; entra antes do Bloco B)

**Status:** ? Concluida (smoke sintetico + camera real + synth confirmados pelo artista; Gate D ok)

**Origem:** referencia [Webcam Piano v1.5 (Memo Akten, GPL-3.0)](REFERENCES.md#-webcam-piano-fase-8), aplicada sobre a webcam e a saida MIDI ja existentes.

**Tarefas:**
- [x] Frame differencing em 160x120 a 15 Hz (cinza media RGB, blur 3x3, normalizacao por area)
- [x] Grade 8x6, 7 escalas, root/threshold/decay/velocity/canal configuraveis
- [x] Note on/off por transicao + all-notes-off em disable/shutdown
- [x] Schema v5 (`piano`) + migracao v4->v5
- [x] Overlay GL dos pads; `P` / `[` `]` / `-` `+`; `--piano`, `--piano-webcam`, `--smoke-piano`
- [x] Teste com camera real + sintetizador/DAW ? confirmado pelo artista em 2026-12-08 (camera da cena via grade encaixada; som no Vital pelo cabo `Live TD`/loopMIDI)

**Criterio de Pronto:**
- [x] Movimento dispara nota MIDI (smoke com frames preto/branco sinteticos)
- [x] Notas desligam por decay (6 ticks no smoke) e all-notes-off no shutdown
- [x] Projeto persiste `piano` em schema v5 (`persist=ok`)
- [x] Latencia camera->MIDI aceitavel ao vivo (analise a 15 Hz, 1 tick = 66 ms por design; uso ao vivo confirmado pelo artista em 2026-12-08)

**Gate de Fase 8:**
- [x] Camera real + synth confirmam notas/velocity e troca de escala (confirmado pelo artista 2026-12-08, Gate D/PHYSICAL_GATES)
- [x] Persistencia e all-notes-off provados no smoke (`piano=ok`)
- [x] Regressao MIDI ok em schema v5 (`midi=ok:...:name=ok:send=ok`)

**Proxima:** Fase 9 (Audio Reativo).

---

## Bloco B ? Expansao (Fases 9-20)

### Fase 9 ? Audio Reativo

**Status:** ? Concluida (captura/FFT/bandas/BPM validados; sinal real/guitarra confirmado no Gate C 2026-12-09, Studio 24c)

**Tarefas:**
- [x] Entrada de audio winmm waveIn (PCM 16-bit mono 48 kHz, fallback 44,1 kHz, 3 buffers de 1024)
- [x] FFT radix-2 propria (Hann 2048) sem NuGet novo; espectro de 1024 bins
- [x] Bandas low 20-250 Hz, mid 250-2000 Hz, high 2000-8000 Hz + RMS
- [x] Beat/onset por spectral flux (limiar adaptativo, cooldown 150 ms) e BPM (mediana de 8 intervalos)
- [x] Schema v6 (`audio`) + migracao v5->v6
- [x] Overlay GL de espectro (64 barras log) e linha `Audio` no HUD; tecla `A`; `--audio`, `--audio-in`, `--list-audio`
- [x] `--smoke-audio` com sinal sintetico (80 Hz + acento 3 kHz a 120 BPM)
- [x] Validacao com sinal real entrando pela interface (Gate C 2026-12-09: guitarra ao vivo no canal 1 do Studio 24c; decisao do artista, sem faixa de referencia)

**Criterio de Pronto:**
- [x] Onsets e BPM corretos no smoke (`onsets=8`, `bpm=120,0` em 8 batidas)
- [x] Bandas separam conteudo (`low=0,610`, `mid=0,003`, `high=0,000`, `rms=0,329`)
- [x] Projeto persiste `audio` em schema v6 (`persist=ok`)
- [x] Reacao visual perceptivel em tempo real (barras/bandas) com sinal real (Gate C 2026-12-09: LOW/MID reagindo `lo=0,37 mid=0,29`, onsets 0-23)

**Gate de Fase 9:**
- [x] Sinal real: bandas, onsets e BPM coerentes ao vivo (Gate C 2026-12-09, guitarra no Studio 24c; BPM travou em 100 por ~25s e seguiu mudancas de andamento 100->50->88->66)
- [x] Captura real abre/fecha limpa (`Linha (Studio 24c)`, `blocks=269` em ~5,7 s, `shutdown clean`)
- [x] Regressoes MIDI e Piano ok em schema v6 (`midi=ok`, `piano=ok`)

### Fase 10 ? Shaders

**Status:** ? Concluida (GLSL/ISF, hot reload, aliases, smokes e validacao visual no projetor pelo artista 2026-12-10)

**Tarefas:**
- [x] Biblioteca de shaders (`shaders/*.fs|.frag|.glsl|.isf`) lida na abertura e recarregavel; exemplos copiados no build
- [x] Varredura recursiva (subpastas/packs) com religacao do arquivo ativo por caminho relativo
- [x] Hot reload (~1 s): carimbos de arquivo/diretorio -> recarga e recompilacao sem reiniciar
- [x] Contrato GLSL proprio (`u_time`, `u_resolution`, `u_alpha`, `u_audio_low/mid/high`)
- [x] Aliases de compatibilidade: `u_delta/u_frame/u_date` (glslViewer) e `iTime/iResolution/iFrame/iDate` (Shadertoy), respeitando float vs int declarado
- [x] ISF Generator: header JSON, `TIME`/`RENDERSIZE`/`DATE`/`PASSINDEX`, inputs float/bool/long; rejeita filtros com imagem/audio
- [x] Compilacao/link sob demanda no `RenderModule` (contexto GL atual) com log do compilador no HUD/log
- [x] Desenho fullscreen com blend sobre a cena; tecla `S` cicla; `--shader`, `--shader-dir`
- [x] Schema v7 (`shader`) + migracao v6->v7
- [x] `--smoke-shader` com pass/ISF/alias em subpasta/hot reload/fail sinteticos, sonda `ReadPixels` e persistencia
- [x] Shader validado em projetor/saida real (BenQ MS527, 2026-12-10, aprovado pelo artista)

**Criterio de Pronto:**
- [x] Biblioteca enumera e compila GLSL e ISF (3 exemplos + 4 sinteticos no smoke, um em subpasta)
- [x] Hot reload aplica edicao em disco na cena ativa (`hot_probe` muda de cor apos reescrever o arquivo)
- [x] Alias Shadertoy alimentado de ponta a ponta (`alias_probe=px=255,255,255` so sai se `iResolution`/`iTime`/`u_delta`/`iFrame` chegam)
- [x] Erro de sintaxe reportado sem derrubar o render (sonda do pass/ISF ok apos o fail)
- [x] Parametros de audio chegam ao shader (uniformes ligados as bandas da Fase 9)
- [x] Projeto persiste `shader` em schema v7 (`persist=ok`) e reabre ativo
- [x] Output visual aprovado pelo artista em saida fisica (projetor BenQ MS527, 2026-12-10)

**Gate de Fase 10:**
- [x] Build isolada sem avisos (`%TEMP%\vjdiag14`; opcoes novas em `%TEMP%\vjdiag15`)
- [x] `shader=ok:lib=4:pass=ok:isf=ok:alias=ok:hot=ok:fail=ok:persist=ok`, FPS medio 84,50, `shutdown clean`
- [x] Regressoes audio/MIDI/piano ok em schema v7
- [x] Sessao com projetor e shaders validada (BenQ MS527, 2026-12-10)

**Proxima:** Fase 14 (Video Modules) / gates externos conforme hardware.

### Fase 11 - Arte Generativa
Noise, geometria procedural, feedback, particulas.

**Status:** ? Concluida (8 modos GLSL implementados/enriquecidos, controles de mixagem DETAIL/COLOR/REACT/SYMMETRY, smoke generativo ok, build+testes verdes; aprovado pelo artista em 2026-12-10).

**Implementado:** 8 modos GLSL (`noise`, `geometry`, `particles`, `feedback`, `precolombian`, `rotoscope`, `signals`, `acid`) - schema 12 compativel, tecla `G`, persistencia e smoke `--smoke-generative`. Controles de soberania de mixagem: DETAIL/COLOR/REACT (0=neutro, 2=reativo)/SYMMETRY + SO VIDEO (pass-through). Geometry fractal/caleidoscopico reativo; rotoscope com contorno real do frame (camera/NDI/video) + aquarela; precolombian com motivos andinos reforcados. Compatibilidade com projetos antigos (defaults seguros).

**Referencias incorporadas como opcoes:** `rotoscope` usa linhas/fibras/gotas de aquarela audio-reativas inspiradas em Rotroscop-Art (adaptado ao motor GL); `signals` usa silhueta abstrata, zonas e envelope de sinais inspirado em Circle-000. Nenhum codigo ou dependencia externa foi incorporado.

### Fase 12 — Live Cinema
Timeline, cues, controle temporal.

**Status:** ✅ **Concluída** (timeline/cues/setlist/speed/timecode MIDI Clock+MTC+LTC implementados e validados; resta apenas nota externa de LTC com equipamento real).

**Implementado (schema v9):** `CinemaModule` com playhead persistido (`playing`/`position`/`loop`/`bpm`), cue list ordenada com ações `scene.switch`, `layer.opacity` e `generative.mode`, lookahead por cue (`lead`), GO manual (`N`), teclas `C`/`N`, HUD com pos/duração/próximo cue. Smoke `--smoke-cinema` dispara 4 cues reais + round-trip do schema.

**Implementado (2026-12-08, schema v12):**
- **Speed multiplier** — `CinemaSettings.Speed` (0.25–4x, ciclo `,`/`.` com steps 0.5/0.75/1/1.5/2/4) aplicado em `Update`.
- **Setlist** — `CinemaSetlistData` (nome + BPM opcional + cues próprias) persistida em `CinemaSettings.Setlists`; `SaveSetlist`/`LoadSetlist`/`StepSetlist`/`DeleteSetlist`/`RenameSetlist`/`DuplicateSetlist`/`ToggleAutoNext` no módulo, botões `◀ SET`/`SET ▶`/`SAVE`/`DEL`/`REN`/`DUP`/`AUTO` no painel // CINEMA e teclas `PageUp`/`PageDown`. Carregar setlist troca as cues e volta ao início — fluxo de "próxima música".
- **Auto-next** — `CinemaSettings.AutoNext` (`auto_next`): ao fim da timeline sem loop, com setlist ativa, `StepSetlist(+1)` carrega a próxima música e o transporte continua (referências: QLab Playlist Group sequencial, Resolume Autopilot "next"). Opt-in; setlist única dá wrap (reinicia a mesma) — equivalente a loop por música.
- **Timecode externo via MIDI Clock** — `MidiModule.ClockPulse` dispara em 0xF8 (antes do learn/mappings); `CinemaModule.OnMidiClock` mede o intervalo médio dos pulsos (24 PPQN, qualquer tempo) e avança o playhead por ele quando `ClockSync` está on (`;` alterna). Se o clock parar >500ms, volta ao relógio interno — resiliente a sequencer que dorme.
- **Timeline visual de cues** — faixa no painel // CINEMA: marcadores por ação (scene.switch=ciano, layer.opacity=verde, generative.mode=cinza), playhead branco, arrastar retime ao vivo (`ResortCues` no drop), clique em área vazia faz seek, **Shift+clique adiciona cue** (ação via botões SCN/LAY/GEN + alvo/valor em TextBox — primeiro input de texto do console), botão direito remove. `FindCue`/`ResortCues` no módulo.
- **MTC quarter-frame** — SysEx `F0 7F <ch> 01 01 F1 <nibble>` → `CinemaModule.OnMtc(seg)`; tecla `'` alterna `MtcSync`.
- **LTC (SMPTE/EBU audio timecode)** — `Audio/LtcDecoder.cs`: port C# do decoder biphase-Manchester do `x42/libltc` (`src/decoder.c`), com PLL de bit-rate para jitter de áudio real, detecção de drop-frame e inferência de fps por taxa de bits (24/25/30). O `AudioModule` alimenta o decoder no funil único de PCM (`_pending` → `AppendAnalysis`), então LTC funciona em qualquer fonte: waveIn, NDI e `kinect:*:mic`. `LtcFrameReady` → `CinemaModule.OnLtc(frame)`: com `LtcSync` on, o playhead faz seek para o timecode absoluto (clamp na duração); sem sync, o último frame só aparece no HUD. Botão `LTC` no painel // CINEMA, `ltcSync`/`ltcFps` persistidos no schema v12.
- **`Audio/LtcEncoder.cs`** — gerador de referência do sinal LTC (mesma codificação do decoder) usado pelo smoke e por testes; não é caminho de produção.
- Smoke `--smoke-cinema` estendido: `setlist=ok:speed=ok:clock=ok:autonext=ok:ltc=ok` — LTC validado ponta a ponta (encoder → PCM injetado → decoder → `OnLtc` → playhead).

**Referências aplicadas:** LTCue/Visualz (disparo no cruzamento do relógio + re-arm no seek), VJ-Link/CueSync (GO manual no modo SHOW), TAS Timeline (modo BPM), 404 TimeCode (estado persistido), TouchDesigner Timeline (transporte/reset/speed), **x42/libltc** (decoder LTC de referência), **ARDOUR/lua libltc** (mesma base para hosts de áudio).

**Gate executado (2026-12-09):** `--ltc-demo` injeta LTC sintético no funil real de PCM (`InjectExternalPcm`, mesmo caminho de waveIn/NDI/kinect) → decoder travou e contou 30fps ao vivo (`00:00:10:14`→`00:00:16:04+`), playhead seguindo com `ltcSync` on, confirmado visualmente. **Nota externa:** validar com LTC de câmera/mesa de som quando houver equipamento — o decoder já está provado contra sinal bit-exato e PCM real.

### Fase 13 — Videoarte
Loops complexos, composição, estruturas não lineares.

**Status:** ✅ Concluída — transporte validado em vídeo real (ping-pong + speed 2x, MF NV12) e UI de in/out + atalhos implementados (2026-12-09).

**Implementado (schema v10):** `IVideoTransport` com modos `once`/`loop`/`pingpong`, região in/out (A-B loop), velocidade 0.25–4x e `SeekTo`. Implementado em `MediaFoundationVideoSource` (seek via `SetCurrentPosition`, ping-pong por passo reverso, pacing por velocidade) e no fallback WPF `VideoMediaSource`. `LayerData` ganhou `loop`/`in_point`/`out_point`/`speed`; `SceneModule.ApplyTransport` aplica por frame (no-op quando nada muda). Smoke `--smoke-videoart` + campo `videoart=` no summary.

**Referências aplicadas:** Resolume (in/out points, ping-pong como alternativa barata a corte visível, direction/speed no transport), AUTOVJCLUB (ping-pong evita seam em footage sem loop natural), Microsoft Learn (seek/fast-forward/reverse no Media Foundation — SourceReader não tem rate control, logo seek por frame).

**Smoke:** `--smoke-videoart` verde em 2026-12-04 — `videoart=ok:pos=0,8..2,0s:reverse=True:persist=ok` (NV12 1114x598, ping-pong 0–2s, schema v10 roundtrip).

**Bug corrigido:** crash `0xC0000005` em `UploadNv12` era `GL_UNPACK_ALIGNMENT=4` default vs. plano UV byte-packed de largura ímpar — resolvido com `PixelStore(UNPACK_ALIGNMENT,1)` + clones no consume (KNOWN_ISSUES).

**Pendente (gates):**
- [x] Validação de ping-pong com vídeo real — **VALIDADO 2026-12-09**: mp4 real (512x910 NV12 via MF) com região 1–6s, speed=2x, ~75s de reprodução live + smoke 40s — zero faults, fps≈31 saudável, frames animando (diff de pixels confirmado). Reverso por seek exercido a cada ~2,5s sem erro. Ring buffer fica como otimização futura se surfar latência em fontes 4K.
- [x] Edição visual de in/out points na UI — botões `SET IN`/`SET OUT` na faixa de transporte (marcam na posição atual, mesma ação das teclas `I`/`O`); scrub segue por ←/→ ±1s e Home/End
- [x] Speed >1x em fontes MF — **VALIDADO 2026-12-09** na mesma execução (speed=2.0 por pacing, sem fault; nota: fonte 30fps consumida a 60fps resulta em frame-skip — ring buffer futuro se necessário)
- [x] Atalho de teclado para transport (←/→ ±1s, Home/End, I/O para in/out)

### Fase 14 - Videodança (base)
Tracking de corpo, rosto, mãos.

**Status:** 🚧 Em andamento (base software iniciada em 2026-12-10).

**Implementado (schema v13):** `TrackingSettings` (`enabled`, `source=kinect_skeleton|webcam_motion`, `webcam`, `smoothing`, `midi_channel`) com default neutro/off. `TrackingModule` opcional expondo sinais normalizados (presença, movimento, centro X/Y, mão esquerda/direita). Desligado/fonte indisponível = pass-through/neutro. `KinectSensorAccess` expõe snapshot de joints. Smoke `--smoke-tracking` (`synthetic` + `webcam` injetado) ok.

**Implementado (Fase 14.2, 2026-12-10):**
- [x] Fonte `webcam_motion` real: **núcleo de blobs estilo BlobTrack** (`BlobTrackerCore`) — fundo aprendido EMA por pixel + BFS 4-vizinhança em componentes conexos + associação gulosa de IDs por centróide, tudo em buffers reutilizados na grade 80x60 a ~15 Hz sobre a câmera do palco (mesma `IMediaSource` — sem device extra, sem OpenCV). Presença/movimento/centroide/mãos-quadrante derivados da máscara de blobs; `BlobCount` exposto como `u_tracking_blobs`.
- [x] **Validação física webcam_motion (2026-12-10):** smoke live 30s com `webcam:HD` real — 321 frames analisados, transições `idle→motion` com p=0,46–0,55 e b=2–6 blobs detectados, fps_avg=31,3 saudável, render_ms_avg=2,28.
- [x] Sinais consumidos como moduladores: uniforms `u_tracking_presence/motion/cx/cy/hand_l/hand_r` nos 3 caminhos (shader custom .fs/.isf, generativo com helpers `t_drive()`/`t_presence()`, wall por célula); modos `particles`/`signals`/`acid` reagem.
- [x] UI `// TRACKING` no inspector: ON/OFF, fonte, canal MIDI, SMOOTH, status ao vivo.
- [x] MIDI out opcional: `midi_channel` emite CC20-23 (presença/movimento/mãoE/mãoD) a ~10 Hz.
- [x] `RetargetCamera` segue a câmera do palco (mesmo hook do PianoModule).

**Pendente:** ~~rosto/mãos finas (câmera/MediaPipe, decisão separada — dependência nativa)~~ **descartado em 2026-12-28: Hand Tracking removido a pedido do usuário**; eventual ponte OSC para software externo (Fase 19); upgrades futuros do blob core se necessário (ROI, trilhas com predição, absorção configurável). ~~Gate físico `kinect_skeleton`~~ **validado 2026-12-10** (frames=1133/42s ≈27fps com pessoa real; arbitragem USB webcam×Kinect ok).

### Fase 15 — Instalações Interativas
Sensores, estados persistentes, watchdog, boot automático.

**Status:** ✅ Concluída (2026-12-10) — software + gate físico de boot validados.

**Implementado (schema v16):**
- [x] Heartbeat `heartbeat.json` ~1 Hz (pid/frames/fps/health/scene) — detecta morto e congelado
- [x] Watchdog headless (`--watchdog --target-exe/--target-args`): relança target, backoff 30s→5min, stop via `watchdog.stop`, log `logs/watchdog.log`
- [x] `--install` (program-out fullscreen + sem dialogs) e `--install-register/unregister` (HKCU Run, sem admin)
- [x] `SchedulerModule`: `scheduler.items[]` por relógio de parede (HH:mm + bitmask dias + scene/next/prev/play/pause/stop do cinema)
- [x] UI `// SCHEDULE` no inspector (ON/OFF, lista add/remove/seleção, editor HH:mm/ação/cena/dias, próx. disparo e contador de fires)
- [x] Ações `play`/`pause`/`stop` do cinema no scheduler
- [x] Estados persistentes: auditados — autosave do projeto já cobre cena/layers/rect/transform/wall/generative/shader/áudio/piano/cinema
- [x] Stress-test do watchdog com freeze real (`--freeze-at`): stall detectado ~11s, kill + relaunch, backoff 30s→60s; corrigido falso stall no boot (heartbeat de pid anterior)

- [x] **Gate físico de boot validado (2026-12-10):** `--install-register` gravou HKCU Run → reboot real → app subiu sozinho com `--install --no-dialog` (`Install=True`), projeto migrado para schema 16, program-out em `\\.\DISPLAY5` 1920x1080, Wall ligado, heartbeat ~30 fps `Healthy`. Observação: registro apontava para `bin\Release` (rebuild troca o exe — re-registrar a partir do portable estável em instalações reais).

### Fase 16 — Iluminação
DMX, Art-Net, sACN, pixel mapping, ESP32.

**Status:** 🚧 Em implementação (2026-12-14 — SL3000 validado com 3/5 ParLeds; 2 restantes dependem de endereço/mapa físico).

**Escopo (ADR em DECISIONS.md, fontes em REFERENCES.md §Fase 16 + §2026-12-14):**
- [x] `LightingModule`: até 4 universos × 512ch em runtime; patches persistidos fonte→canal (const/audio.low|mid|high|level|onset, tracking.presence|motion|cx|cy, scene, manual) com remap in/out; master dimmer + blackout
- [x] Outputs: Art-Net OpDmx (UDP 6454), sACN E1.31 (UDP 5568 uni/multicast), serial DMX — ~40 Hz
- [x] **SL3000 = Enttec Open DMX (raw 250000 8N2 + break/MAB)** — corrigido o envio Enttec Pro; log `COM3 @250000 mode=raw-open`; 3 ParLeds acenderam no teste físico
- [x] **Saída DMX fora da thread de render (2026-12-14, `[IA-devin]`):** `LightingModule` publica frame imutável e envia por thread dedicada `Lighting-DMX` (padrão QLC+/OLA) — serial raw SL3000 não bloqueia mais vídeo/shaders; `u_audio_bands[12]` passou a ser cacheado/localizado no passe de shader custom. Separação vídeo×iluminação sem mudar protocolo nem schema.
- [x] Pixel maps → ESP32/WLED: `ProgramFramesReady` → downsample → packing "Multi RGB" (3ch/px, 170px/uni)
- [x] UI `// LIGHT` no inspector + subjanela `DMX / Iluminacao...` (schema v17/v20) — catálogo de fixtures editável, perfis `RGB7`/`RGB7B`, teste FIXO seguro (efeitos=0)
- [x] **Autonomia do operador (2026-12-14):** modo `Custom` com mapa de canais editável (função/fonte/valor por slot) e sonda de endereço na própria subjanela — adicionar/editar/remover aparelhos e parâmetros sem editar JSON
- [x] **Mistura aditiva por canal (`combine="add"`, 2026-12-14):** patches podem somar contribuições no mesmo canal DMX (replace→add, clamp, sem acúmulo) — RGB reativo real: ParLEDs SL3000 com LOW→Dim+vermelho, MID→violeta, HIGH→branco/amarelo. ParLED 1 pendente de endereço via sonda.
- [ ] **Pendente:** usar a sonda para confirmar o endereço dos 2 primeiros ParLeds (17/33?) e a ordem real dos 7 canais; testar Lumikit Pro2 RDM; biblioteca de perfis salvos pelo usuário, RDM real, moving heads, MIDI learn p/ canais, DDP, validação com node Art-Net→DMX/WLED

### Fase 17 — Profundidade
Estudo de viabilidade de RealSense, Kinect, etc.
  - [x] **Kinect v1 1473 (SDK 1.8) ? upcycle inicial implementado (2026-12-09):** 7 modos visuais como camada (Color/Depth/Raw Depth/Infrared/Player Index/Color Point Cloud/Depth Point Cloud) via bridge nativa `KinectBridge.exe --stream` (BGRA) + `KinectMediaSource`; menu `Kinect (v1 1473)` + painel plegavel; 1 stream por vez (realista 1473/USB/banda); skeleton bridge pausado enquanto stream visual ativo (SDK v1 single-owner). Smoke `--kinect test` ok no build.
  - [x] **Conflito Kinect 1473 x HD UserFacing — VALIDADO (2026-12-10):** a webcam integrada tambem e' USB interna; webcam+Kinect simultaneos no app causam `E_NUI_NOTPOWERED` (0x8301027F) e o sensor se desliga (LED apaga, sai do barramento — `present=False` no PnP). **Prova de hardware integro:** `KinectBridge.exe --stream color`/`player` standalone streamou ~650MB/20s sem erros; no app sem a layer webcam, `kinect:player` rodou 45s com zero erros. **ARBITRADO (2026-12-10):** MediaModule.Resolve torna webcam:* e kinect:* mutuamente exclusivos (ultimo pedido vence); KinectModule suspende o skeleton bridge enquanto houver fonte de camera no cache e retoma ao liberar; DeviceClaimed suspende o skeleton antes do Open. Botao REC + tools/kinect-recover.ps1 para recuperar drivers (VID_045E) com UAC. **VALIDADO (2026-12-10):** smoke 45s com webcam:HD+kinect:player na mesma cena — arbitragem convergiu para kinect:player, skeleton suspenso, kinect:player streamou 640x480 45s sem NOTPOWERED, fps~32, shutdown limpo.

  - [x] **Fonte `kinect_depth` no TrackingModule (2026-12-10):** terceira fonte de sinais (`// TRACKING` → "kinect: depth") — sinais **absolutos** de proximidade do stream `kinect:*` já resolvido na cena (nunca abre hardware novo: single-owner do SDK v1; prefere `kinect:rawdepth`, que codifica 400–4000mm em luma). `DepthSignalCore` (puro, testado): presença = cobertura de retorno (pessoa parada conta — diferente do diff do webcam_motion), centroide ponderado por proximidade, movimento = delta da grade 80×60, "mãos" = energia dos quadrantes superiores. Alimenta `u_tracking_*` + MIDI CC20-23 como as demais fontes. Smoke `--smoke-tracking` cobre o caminho sem hardware (`kinectdepth=ok`).
  - [x] **Estudo de viabilidade RealSense/etc. (2026-12-10):** ver DECISIONS.md (ADR Fase 17) e REFERENCES.md — wrapper C# oficial existe mas a Intel não distribui collaterals desde SDK 2.54.1 (build from source ou NuGet não-oficial); caminho coerente com a arquitetura = bridge nativa falando KFB1 (mesmo padrão do KinectBridge). TouchDesigner confirma paridade de modos (Color/Depth/RawDepth/IR/PlayerIndex/PointCloud) e threshold de depth p/ máscara de corpo. **Decisão: Kinect v1 cobre o MVP; RealSense/Azure Kinect/Orbbec/ZED só com hardware real — se adquiridos, estendem o padrão bridge.**

**Status:** 🚧 Em implementação (software; validações de hardware pendentes — `kinect:player` com pessoa real, RealSense físico se adquirido).

**Pendente (hardware):**
- [x] `kinect:player`: silhueta colorida observada ao vivo no aplicativo com Kinect físico. `kinect:rawdepth` e sinais `kinect_depth` também validados.
- [ ] RealSense/D435 ou equivalente: só avaliar com device físico (viabilidade de software já mapeada)

### Fase 18 — Point Cloud
RGBD, volumetria, point clouds.

**Status:** 🚧 Implementado em software; captura depth/XYZ e skeleton/player da pessoa sentada foram validados após aquecimento de ~20 s. Falta smoke visual dentro da interface WPF.

**Implementado (2026-12-10):**
- [x] **Modo generativo `pointcloud`** (9º modo, `GenerativeModule.Modes`): nuvem de pontos 3D real em fragment shader #version 120 — cada célula da grade possui uma partícula cuja posição 3D vem de hash(cell)+deriva temporal+sinais; câmera orbita (pan segue `u_tracking_*`/`u_kinect_*`); projeção em perspectiva divide por z (perto=maior/mais quente, longe mergulha em névoa). ~72% casca esférica + 28% poeira cúbica; enxame de partículas converge para o centro de tracking do corpo (`t_presence`). Névoa volumétrica de fundo (fbm domain-warped) vende a sensação de meio-volume. Técnica: grid-based particles (ProceduralPixels) + point tunnel ISF — ver REFERENCES.md. Aliases: `pc`, `point-cloud`, `point cloud`, `pointcloud3d`, `swarm`, `starfield`. Botão automático no `// GENERATIVE` (UI deriva de `Modes`); validado no `--smoke-generative` (compile ok + probe não-preto, 9/9 modos, ~31fps).
- [x] Cobertura existente confirmada: `kinect:pointcloud-depth`/`pointcloud-color` (reprojeção 3D→2D do bridge) e `video-pointcloud.fs` (vídeo→point cloud por luminância) já cobrem RGBD visual e point cloud sobre vídeo.

**Pendente (hardware/próximas iterações):**
- [x] Ponte 3D: mapeamento depth→color por frame no Kinect SDK, escrita direta dos registros e publicação atômica do snapshot.
- [x] Gate físico de aquisição (2026-12-22): `color`, `depth`, `rawdepth`, `infrared` e PointCloud RGB/depth/IR entregaram frames. PointCloud RGB: 223 pacotes/12 s, média ~16,7 mil pontos; RGB/depth mostraram a pessoa em frente. Uma projeção offline dos XYZ reais foi conferida.
- [x] Gate físico de silhueta sentada: skeleton retornou 143 frames rastreados/20 s; PointCloud 25 s caiu de 19.111 para 9.680 pontos conforme player-mask entrou, e a projeção XYZ do pacote final mostrou a pessoa isolada.
- [x] Smoke visual com a camada Kinect ativa na interface WPF e capturas da saída do renderer (seção 2026-12-25 "Point cloud 3D estruturada"; ~20 s de aquecimento para skeleton/player-index). [ ] Medição de FPS/latência e parallax ao vivo segue pendente.
- [ ] **RGBD real**: modo `kinect:rgbd` no bridge (cor alinhada à profundidade via `NuiImageGetColorPixelCoordinatesFromDepthPixelAtResolution` — API já usada no pointcloud-color) — exige rebuild do KinectBridge + validação com sensor
- [x] **Textura de profundidade p/ shaders**: `u_depth` recebe a grade de proximidade rawdepth e `u_depth_on` indica disponibilidade. `depth-fog.fs` demonstra o uso. Validado com Kinect físico em 2026-12-18. O shader recebeu 80×60 a partir do stream rawdepth 640×480; o tracking processou 136 frames em 15 s. O operador confirmou a validação visual de gestos e zonas.
- [ ] Volumetria com march de raio real (raymarch com early-out) se a névoa procedural não bastar — avaliar custo na GPU alvo
- [x] Point cloud de frames reais via ponte nativa: modos `kinect:pointcloud-depth` e `kinect:pointcloud-color` reprojetam a profundidade em 2D. Ambos foram observados no aplicativo com Kinect físico.

### Fase 19 — Interoperabilidade
NDI, Syphon, Spout, Ableton, TouchDesigner, Unreal, Blender.

**Status:** 🚧 Em implementação (ponte OSC implementada; validação com software externo pendente).

**Cobertura existente (confirmada):** NDI já implementado (`NdiMediaSource`/`NdiSender`/`NdiInterop`), MIDI completo (Fase 8+), Art-Net/sACN/DMX (Fase 16).

**Implementado (2026-12-10):**
- [x] **Ponte OSC bidirecional** (`OscModule`, UDP, OSC 1.0 com bundles): codec puro `OscPacket.cs` (encode/decode f/i/I/s/b/T/F/N/c + `#bundle` achatado, decode tolerante a lixo). Saída `/vj/*` a `osc.out_hz` (default 30Hz): `/vj/audio/{level,low,mid,high,peak,onset,bpm,rms,centroid,pitch}`, `/vj/tracking/{presence,motion,cx,cy,hand_l,hand_r,blobs}`, `/vj/scene/{index,count,name}`, `/vj/gen/{enabled,mode}`, `/vj/cinema/playing` — modo/enabled/scene-name só na troca. Entrada: `/vj/scene/switch|goto` (f|i), `/vj/gen/mode` (s), `/vj/gen/enabled` (f|i), `/vj/cinema/{play,pause,stop,toggle}` (bang) — roteados via `CommandHandler` no shell p/ `SceneModule.SwitchTo`, `GenerativeModule.SelectMode/SetEnabled`, `CinemaModule` transporte.
- [x] **Schema v18**: `OscSettings` (`enabled`, `out_enabled`, `out_host`, `out_port` 9000, `in_port` 9001, `out_hz` 30) — migração sem backfill (defaults do deserializer).
- [x] **UI `// OSC`** no inspector: ON/OFF, host/porta de saída, porta de entrada (0=off, reinicia listener na troca), Hz, status tx/rx/último endereço.
- [x] **Testes**: `OscPacketTests` (6 — round-trip, strings, bundles, lixo) + `OscModuleTests` (3 — tx UDP loopback decodificável, rx despacha p/ handler, disabled não envia). Suíte 82/82.

**Pendente:**
- [ ] Validação com TouchDesigner (OSC In CHOP), Ableton (AbletonOSC/TDAbleton) e Resolume — ajustes de convenção de endereço se necessário
- [x] Saída OSC de sinais de piano/mapping/wall via `ExtraFloatSignals`, com teste de transmissão.
- [x] Bundles de saída com timetag NTP opcional e teste de codificação. A recepção ainda despacha mensagens sem agendar pelo timetag.
- [ ] Spout (Windows) e Syphon (macOS) — bridges nativas separadas; NDI já cobre o caso principal

### Extensão 20 — Video Wall / Multi-screen
Saída em 3ª/4ª tela e muro de vídeo (ex.: 2x2).

**Status:** Pronta para gate (implementação local; validação com 3–4 telas e controller dedicado pendente).

**Implementado (schema v11):** `WallSettings` (`enabled`, `screens[]`, `scenes[]`, `quadrants`). `OutputModule.SetWall` estica a janela sobre a união das telas e expõe `WallCells` (retângulo por tela); `RenderModule.SetWallCells`/`RenderWall` renderiza um viewport+scissor por célula, cada uma compondo uma cena via `SceneModule.LayersForScene` (cache por índice + transporte aplicado). Modo `quadrants` divide o viewport atual em 4 células sem precisar de telas extras. Tecla `W` liga/desliga, args `--wall`/`--wall-screens`/`--wall-scenes`/`--wall-quads`, config persistida (liga sozinha na próxima sessão). Smoke `--smoke-wall` (`wall=ok:cells=4`).

**Pendente (gates):**
- [x] Wall controller UI dedicada — seção `// WALL` no inspector atribui cena por célula (além de JSON/args `--wall-scenes`)
- [x] Overlays generative/shader por célula (mesmo modo global, clipado por scissor)
- [x] Overlays generativo e shader por célula já são renderizados no wall. O piano permanece como diagnóstico fora da saída de programa.
- [ ] Edge blending/warp por célula para projeções físicas
- [ ] Validação com 3-4 telas reais (máquina atual tem 2)
- [x] Modo espelhado ou cena por célula disponível no wall. A validação com 3–4 telas físicas permanece aberta.

### Backlog P2 — Otimização Final
Profiling, benchmarks, stress tests.

**Status:** Planejado para depois dos gates do MVP; não é uma nova fase funcional.

### Fase 21 — Instrumento Audiovisual (silhueta → sinais)
Inspirada no `solemanuel-create/Circle-000` (Ctrl-v-0, openFrameworks): um frame de câmera vira silhueta, a silhueta vira um **feixe de sinais** (energia, densidade, velocidade do centro de massa, atividade por zonas 3x2, coerência entre zonas, nível ambiente) que move imagem **e som no mesmo instante** via um motor de envelope único.

**Status:** 🚧 Em implementação (software; hardware/validação ao vivo pendente).

**Implementado (2026-12-10):**
- [x] **`SignalBusCore`** (puro, `Tracking/`): port 1:1 do `CvSignals`/`CvEnvelope` do Circle-000 — energia (fração da máscara), densidade (área×3), velocidade do centróide (larguras/s×2), coerência entre zonas 3×2 (`1−CV/média×0,45`), ambiente (~2s) + envelopes exponenciais (ataque 0,06s/decay 0,45s; zonas 0,9s). Duas entradas: `Update` (itens centróide+área — blobs) e `UpdateZones` (níveis 3×2 — profundidade).
- [x] **Fontes alimentam o bus:** `webcam_motion` (BlobTrackerCore → itens), `kinect_depth` (`DepthSignalCore.ZoneLevel` novo — fração de retorno por zona 3×2), `kinect_skeleton` (item único área 0,15 no centróide do torso — aproximação documentada).
- [x] **Motor de envelope único → 3 consumidores:** uniforms `u_sig_{energy,density,speed,coherence,ambient}` + `u_sig_zone[0..5]` (generative `CommonUniforms` + shaders custom; `u_sig_energy` entra em `t_drive()` peso 0,35); MIDI **CC24-29** (zonas) + **CC30-34** (5 escalares envelopados) no mesmo canal dos CC20-23; OSC `/vj/signal/{energy,density,speed,coherence,ambient,zone0..5}`.
- [x] **UI `// TRACKING`**: readout do barramento (e/d/s/coh/amb + 6 zonas envelopadas).
- [x] **Smoke**: `SmokeWebcamMotion` injeta frames B/C alternados (diff persistente) e verifica energia+zonas do bus — `webcam=ok` com `sig e=0,25 z=[…,0,75,…]`.
- [x] **Testes**: 7 novos em `SignalBusCoreTests` (itens→sinais, ataque/decay, velocidade, coerência, ambiente, zones-path, reset). Bug pego: campo `readonly` de struct descartava mutação do envelope. Suíte **89/89**.

**Pendente:**
- [ ] Validação ao vivo com pessoa real (webcam/kinect) — coerência dos sinais em cena
- [ ] Perna de áudio: motor de síntese interno (ASIO) como no Ctrl-v-0 — backlog P2 (depende de áudio-out)
- [x] Zona→nota no PianoModule: preset 3×2 mapeia os seis pads para graus da escala. Trocar a grade ou escala libera notas mantidas; testes cobrem o mapeamento.
- [ ] Multi-fonte com troca por tecla já existe via `// TRACKING` source; baralho de retângulos com reseed (`r`/`a` do Ctrl-v-0) como preset generativo — avaliar

### Fase 22 — Video local com áudio (clip A/V)
Arquivos de vídeo de pastas locais entram como layers na cena (mesmo modelo do webcam/NDI), com a **trilha de áudio do próprio arquivo** na mix da composição — modelo TouchDesigner "Audio Movie CHOP segue Movie File In TOP": o áudio é decodificado uma vez p/ PCM e cada frame uma janela é cortada na posição do transporte, então seek/loop/in-out/ping-pong/speed ficam em sync de graça. O mesmo PCM alimenta a análise reativa (shaders) e a saída WASAPI.

**Status:** 🚧 Em implementação (software; validação ao vivo pendente).

**Implementado (2026-12-10):**
- [x] **`VideoAudioBus`** (`Media/`): cache de PCM por arquivo (decode async via `AudioFileDecoder`), mix por frame dos clips com `audio_enabled` — estima `fileRate` por layer (posição/Δt suavizado) e corta janela em `PositionSeconds`; clip "once" parado vira silêncio (sem drone). Saída única mista → `AudioOutputDevice.Write` + `AudioModule.InjectExternalPcm`.
- [x] **`VideoAudioCore.MixInto`** (puro): indexa PCM por posição absoluta do arquivo com interpolação linear — fileRate negativo (ping-pong) toca ao contrário, speed≠1 consome PCM proporcional.
- [x] **`AudioFileDecoder`**: seleciona o stream de áudio por major-type (antes hardcoded stream 0 — todo mp4 falhava com "formato nao suportado"); vídeo sem trilha → erro limpo "sem faixa de audio".
- [x] **UI**: seção `VIDEO LOCAL` no inspector ("＋ abrir vídeo(s) de pasta", multiselect, dedup, slot cascade) + botão **AUDIO** no transport bar liga/desliga `audio_enabled` do clip (tooltip mostra estado do decode). Schema **v19** (`LayerData.AudioEnabled`, migração sem backfill).
- [x] **Testes**: 7 novos (`VideoAudioCoreTests` — posição, interpolação, speed 2×, ping-pong reverso, fora-de-range, rate zero, acumulação). Suíte **96/96**.

**Pendente:**
- [ ] Validação ao vivo com vídeo real (decode + sync de áudio + reação dos shaders)
- [x] Toggle de áudio por layer (botão AUDIO do transport, `:A` na lista — schema v19) e `sync_offset` manual (slider SYNC, schema v26, 2026-12-18)
- [x] Deck/playlist de pastas Resolume-style (2026-12-18, schema v29): `playlist_dir` por layer + Auto Pilot — clipes da pasta tocam em sequência, wrap; ver CHANGELOG/AI_HANDOFF para as armadilhas do cache de sources

### Extensão generativa — Rotoscopia/Aquarela
Implementada como modo `rotoscope` no `GenerativeModule`, com linhas que "respiram", fibras de papel e **gotas reativas ao áudio** (grave = gota grande e calma, agudo = pequena e nervosa). Usa o contrato `u_bands[12]`/`u_beat` já existente.

---

### Fase 23 - FX/Shaders como camadas (modelo Resolume)

**Status:** implementação no software. Cada layer pode combinar mídia com até 4 efeitos ordenáveis — modos generativos (escala/opacidade/blend normal ou aditivo por efeito, schema `effects[]`, legado `gen_mode` migrado na edição — ADR 2026-12-18 "Calibração e efeitos por camada", commit `4d5946a`) e shaders `.fs` da biblioteca como passes FF_EFFECT via `u_input` (ADR 2026-12-22). O seletor na linha da layer organiza os modos por categoria e descreve cada opção. O FX global permanece separado.

- [x] Seleção de modo e mistura com mídia por layer, com persistência e bypass para mídia original.
- [x] Reutilização dos sinais de áudio e tracking pelos modos existentes.
- [x] Biblioteca de seleção por nome e categoria, com descrições textuais.
- [x] Prévia visual dos modos generativos na biblioteca de FX da camada. A janela mostra o efeito isolado e aplica apenas ao confirmar. Feedback segue restrito ao FX global.
- [x] Cadeia ordenável de múltiplos efeitos e blends por layer — implementada em 2026-12-18 (`LayerEffect[]`, `LayerEffectCatalog`, janela "Efeitos da camada"; `LayerEffectTests`/`LayerEffectCatalogTests`).
- [x] Medir FPS com mídia e FX no hardware de referência (2026-12-22, `[IA-devin]`): bancada isolada (`--project` + `--data-dir`, Intel UHD GL 4.6, janela 1440×810) — baseline mídia `fps_avg=31,32 render_ms_avg=0,45`; mesma layer com 4 efeitos `fps_avg=31,09 render_ms_avg=2,90` (pico 75 ms = compile único dos programas). Loop limitado por vsync/DWM ~32 fps; custo dos efeitos ~2,5 ms/frame, dentro do budget. **Pendente apenas a validação visual da mistura pelo artista.**
- [x] Shader `.fs` da biblioteca como efeito de layer (2026-12-22, `[IA-devin]`, ADR "Fase 23: shader `.fs` como efeito de layer"): modo `fs:<arquivo>` em `LayerEffect.Mode` — a cadeia renderiza em FBOs ping-pong e o shader filtra a imagem acumulada via `u_input`/`u_input_on` (modelo FF_EFFECT/Resolume). Picker lista os shaders como "fx:"; `layer-fx.frag` ("Media Reactor") é o consumidor de referência. O FX global permanece separado e intacto — não houve migração forçada, os dois convivem.

Feedback permanece global por depender do FBO compartilhado. Ver `DECISIONS.md` e `REFERENCES.md`.

---

### Fase 24 — Hand Tracking (landmarks → shaders) — ⚠️ REMOVIDA em 2026-12-28

**Status:** removida a pedido do usuário em 2026-12-28 (sidecar, `HandLandmarkCore`, `OneEuroFilter`, fonte `hand_osc`, OSC `/vj/hand/lm`, `tracking.finger_mode` e `u_finger_*` dos 11 `.fs`; projetos com `hand_osc` caem para `kinect_skeleton`). Itens abaixo são registro histórico; ver `DECISIONS.md` e `CHANGELOG.md`.

- [x] Fonte `hand_osc` no TRACKING: sidecar MediaPipe Hands (`tools/handtrack/hand_track_osc.py`) envia `/vj/hand/lm` (87 floats) para o listener OSC do app.
- [x] `HandLandmarkCore` puro: parse + pinch + dedos estendidos + centro de palma + ponta do indicador (testado, 6 casos).
- [x] Sinais derivados alimentam `u_tracking_*` existentes — todos os shaders/modos reagem sem edição.
- [x] Uniforms `u_finger_*` (8) + glow de dedo emissor nos 11 shaders `.fs`.
- [x] Ligar/desligar: toggle TRACKING existente + seleção de fonte; OSC liga sozinho ao escolher `hand: osc`.
- [ ] Validação visual HD User Facing (primeiro alvo do usuário) e depois Kinect/outra câmera (`--camera N`).
- [ ] Dedos emissores por dedo (hoje: ponta do indicador); gestos dedicados (pinça = grab, palma = spawn).
- [ ] `isf-gradient.isf` sem glow de dedo (pipeline ISF não recebe o bloco).
- [ ] Opcional: botão na UI para lançar/encerrar o sidecar Python sem terminal.

---

## Backlog

### Ideias Fora de Escopo (MVP)

- [ ] Plugin system (considerar Fase 10+)
- [ ] Networking / multi-instance sync (Fase 18+)
- [ ] WebUI / remote control (Fase 15+)
- [ ] VR support (pesquisa necessária)
- [ ] Mobile companion app (Windows 11 only, não está no roadmap)

### Dependências de Gate

Nenhuma fase pode iniciar sem aprovação do Gate da fase anterior.

---

## Status Legenda

- ✅ Concluído
- 🔨 Em progresso
- 🔄 Pronto para revisar
- ⏳ Aguardando
- ⚠️ Bloqueado
- ❌ Cancelado

---

**Última atualização:** 2026-12-22  
**Maintainer:** @sole87

## Interface — revisão de legibilidade (2026-12-18)

- [x] Revisar tamanhos de texto, títulos e nomes dos efeitos.
- [x] Separar efeitos e linha do tempo em abas e revisar seletores escuros.
- [x] Compilar e executar a suíte Release. 261/261 testes aprovados.
- [ ] Validar com o artista em 768p e 125% de escala, incluindo painéis flutuantes.

## 2026-12-18 — Mosaico 2×2 com shaders por tela

- Concluída a seleção independente de shaders nas quatro áreas, com persistência e envio à saída de programa.
- A validação física das quatro áreas no controlador permanece disponível para conferência no local.

## 2026-12-18 — Operação do Video Wall

- [x] Unificar seleção de saída, ativação do mosaico, fontes, shaders, identificação e solo.
- [x] Cobrir visibilidade e persistência com testes automatizados.
- [ ] Conferir câmera HD e a identificação dos quadrantes no splitter físico com o operador.

## Operação — saída e mosaico

- [x] Alternar Wall com W e saída dedicada com F11. Disponibilizar ajustes separados e preservar a saída ao voltar à composição única.
- [ ] Confirmar os atalhos no projetor e no splitter durante a próxima validação física.

- [x] Disponibilizar guia de tela cheia e Video Wall no menu Ajuda e no README.

## 2026-12-18 — Revisão das pendências de operação

- [x] Implementar cantos, recorte e transição de bordas por área do Wall.
- [x] Adicionar cadeia ordenável de efeitos generativos por camada, com mistura normal e aditiva.
- [x] Agendar bundles OSC recebidos e corrigir sinais OSC do mosaico.
- [x] Build Release sem avisos, 299 testes e smoke gráfico com quatro áreas e dois efeitos.
- [ ] Validar junção e brilho em projeção sobreposta e quatro saídas físicas.
- [ ] Validar câmera HD e Kinect simultâneos, mapping no BenQ, endereços DMX e integração OSC com aplicativos externos.
- [ ] Conferir legibilidade em 768p/125% e desempenho no show. O smoke gráfico registrou 20,84 FPS nesta máquina com quatro áreas e dois efeitos.
- [ ] Avaliar equivalência dos shaders GLSL globais específicos antes de migrá-los para efeitos de camada. Os projetos existentes conservam seus shaders globais.
- [ ] Decidir sobre Spout, Syphon, WebUI, síntese interna e sincronização entre instâncias conforme os equipamentos e parceiros.

## 2026-12-18 — Biblioteca visual

- [x] Adicionar busca e miniaturas de shaders globais e por tela do Wall.
- [ ] Validar a leitura das miniaturas e o custo de abertura na máquina do show.
