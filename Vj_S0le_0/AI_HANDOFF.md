# AI_HANDOFF.md

Continuidade entre sessoes de desenvolvimento. **Leia isto antes de continuar.**

---

## Sessao Atual

### Modo "G" `precolombian`: hero em porcelana com fissuras reativas (barro + kintsugi) (`[IA-devin]`, 2027-01-01)

- **Pedido:** o dono disse que o "G" precolombian "esta perfeito" e pediu para fragmentar o poporo principal elegantemente, como porcelana com sincronia reativa: pensar o hero como barro com fissuras que com o som fragmentam, se abrem e se juntam.
- **Pesquisa:** `REFERENCES.md` secao `2027-01-01 — Modo "G" precolombian: poporo principal em porcelana...` (Shader Learn glow cracks, Book of Shaders cap.12, Aperveil porcelain, Lakeside kintsugi, ORA/MDPI crazing) + secao do artefato NaN (forum NVIDIA 368687/343861, Khronos 57217, Reddit 1wxonmd).
- **Shader (`Generative/GenerativeModule.cs`, `PrecolombianSource`):** `fissureCell` (Voronoi 3x3, `(F2-F1, best, hash)`), `openDrive/open/crackW`, `h = hU - fdir*fmag*fdelay`, `heroD0`/`fillCore`/`gap`/`fill`, porcelana (`porc/celad/glSpec/glSheen/fres/veins/cobalt/crc`), `clayCol`, kintsugi (`seamLine/seamHalo/seamGold/bodyMask`); ecos/mandala/Droste/KIFS/ribs/sweep/zones preservados.
- **Armadilhas:** `pow(0.5+0.5*sin)` sem clamp = NaN (hardening); `atan(bf.y,bf.x)` em (0,0) e `normalize()` de vetor zeravel = UB eliminados; os "riscos pretos" de 1 px sao NaN do shader gerado pelo compilador da NVIDIA (nao da matematica) — pre-existentes no HEAD, status aberto com evidencia em `DECISIONS.md`.
- **Testes/verificacao:** `PoporoGenerativeTests` 31 (3 novos); fix de flaky em `KinectMediaSourceLifecycleTests.PointCloudTestMode_...` (race de `Assert.Same` contra produtor de 33 ms); suite **639/639**; Debug/Release 0 avisos; smoke Release 26 s com PCM: a quente `gdi_present avg=14,4-14,6ms frames=331-353/10s gap_max=307-334ms` (pico ~300 ms no arranque; ambiente ~19-25 fps), `gen-fx=6,3-6,4ms`; capturas DISPLAY5 em rajada (14 frames/33 s) com conteudo continuo.
- **Pendente:** artefato NaN intermitente do driver (proximos passos na ADR); validar na TV em show real; sonda fisica `gdiwatch`/`dupprobe` (gdiwatch em coordenada negativa travou nesta rodada); `frames/10s` em hardware 60 Hz real.
- **Cuidado para a proxima IA:** o hero agora usa `hU` (sem deslocamento) para ecos/Droste/celulas e `h` (deslocado) para a superficie — nao confundir ao mexer; o artefato de risco NaN e' pre-existente e nao foi causado por esta fatia.

### `audio-spectrum.fs` (Shader "S") vira floresta de petals de vidro sobre palco PCB dourado (`[IA-devin]`, 2027-01-01)

- **Pedido:** aprimorar/otimizar o shader "S" `audio-spectrum.fs` como a imagem anexa (PCB dourado radial + eixo branco-ciano + folhas de vidro azul), coerente com LOW/MID/HI, reatividade detalhada, aparencia futurista de palco VJ, seguindo as regras de ouro.
- **Pesquisa:** `REFERENCES.md` secao `2027-01-01 — audio-spectrum.fs (floresta de petals de vidro + PCB dourado)`: Resolume 7.29, UltimateVJ, ISF Primer cap.8, Shadertoy (Gold-Purple Audio Bars V2, Audio-Visualizer, GLOW), shaders.com PCB, GitHub MusicVisualizer/fft-visualizer/music_visualizer, TouchDesigner guide; nenhuma implementa a composicao exata — tecnicas adotadas, layout adaptado aos contratos.
- **Shader:** 32 bandas log espelhadas centro->bordas; LOW = nucleo/brilho quente dourado, MID = folhas de vidro azul/ciano, HI = lobulos gelo cintilantes. 3 cascas por banda (corpo `u_audio_spectrum`, pico e fantasma `u_audio_peaks`) com contorno externo+interno, AA analitico no loop, `visCurve(x)=pow(x,1.75)` para contraste entre bandas, perfil de gota `4tc(1-tc)(1-0.42tc)` com `tc=clamp(t,0,1)` e `tMask` pos-ponta. Palco: PCB radial dourado/cobre (trilhas H-V-H, pads, vias), spine segmentado, eixo branco-ciano com bloom central, poeira, dock de 12 pads (`u_audio_bands[12]`), tone-map e vinheta. Faders: `u_scale`=tamanho das petals (sem encolher o eixo de 32 bandas), `u_symmetry`=setores do PCB, `u_color`=matiz, `u_detail`=contraste. Camera canonica intacta (bloco e strings do contrato preservados).
- **Armadilhas vistas e resolvidas:** (a) perfil assimetrico ficava positivo de novo para t>2.38 -> pets-fantasma enormes (clamp `tc` resolveu); (b) sem `tMask` a coluna exata do centro virava um fio vertical de altura total; (c) um `continue` extra de early-out no loop de bandas causou artefatos de bloco/buraco no driver NVIDIA 621.47 (legacy GLSL 1.20) — removido; NAO reintroduzir `continue` extra no loop (contrato trava `maxH * 1.02`); (d) capturas iniciais pareciam "pets curtas" porque o screenshot saiu antes do PCM alimentar o audio — esperar ~20 s apos o feed antes de capturar.
- **Testes/verificacao:** `ShaderSCameraContractTests` atualizado (2 testes de redesign); suite **636/636**; Debug/Release 0 avisos. Smoke Release 26 s com audio PCM: quente `gdi_present avg=14,2ms max=84ms frames=311 in 10,0s vblank=on gap_max=41ms`, FPS 14-18 (teto do ambiente); a frio `avg=116,3ms gap_max=260ms` (compile na janela de 10 s). Captura visual 1920x1080 do Program Out (DISPLAY5) revisada: PCB dourado, eixo/bloom, petals de vidro azuis/ciano, glow central; comparacao visual com a referencia aprovada por inspecao propria.
- **Pendente:** validacao visual do artista na TV; sonda fisica `gdiwatch`/`dupprobe`; medir `frames/10s` em hardware de 60 Hz real (aqui teto ~15-17 fps).
- **Cuidado para a proxima IA:** `u_scale` agora = tamanho das petals (nao largura do RTA); o eixo de 32 bandas e sempre largura total. Strings do contrato de camera (`+ camM * 0.25 + camE * 0.12`, `if (u_cam_on > 0.5)`, `col = mix(col, cam * (0.55 + 0.80 * camL), camMask * 0.34);`) e `gl_FragColor = vec4(outCol, u_alpha);` nao podem mudar.

### Pendencias do diagnostico cirurgico #1-#15 resolvidas (`[IA-devin]`, 2027-01-01)

- **Pedido:** "quero que resolva cada pendencia em orde de prioridade" (lista #1-#15 do `DIAGNOSTICO_CIRURGICO_2027-01-01.md`).
- **Entrega por prioridade:** #1/#11/#12 MainWindow (smokes em parciais por categoria, `BootstrapModules` em `MainWindow.Bootstrap.cs`, teclado em `MainWindow.Keyboard.cs`, ~245 campos documentados — commits `62876b2`/`316a647`); #2 shaders do point cloud em `ShaderLibrary/PointCloud/*.vert|.fsh` (`8059783`); #3 `YuvToBgraConverter`/`WebcamBufferPool` (`3febdcf`); #4 `AudioFft`/`AudioBpmEstimator`/`AudioPitchEstimator` (`e9d3054`); #5 `PatchGenerator`/`LightingInteropController` (`de720f8`); #6 `RenderModule.Render` em metodos coesos (`684dce1`); #7 `CopyNv12Auto` verificado completo, 835 linhas (`95a1334`); #8 `KFB1_PROTOCOL.md` + guard `_stop` sob `_frameGate` (`c2934ad`); #9 testes Core/Audio/Project (`9909f5f`); #10/#11/#12 contratos (`316a647`); #13 auditoria da UI dinamica + shell `FloatWindow` em XAML; #14 `UiSyncState`/`UiSyncArea` com escopo `using` substituindo `_syncing*Ui`/`_refreshingConsoleUi`; #15 `GrandMaInterop.ParseFixtureCsvWithReport` estrito + relatorio na UI.
- **Pesquisa (`REFERENCES.md`):** #15 apoiado em MADRIX CSV Import ("Invalid Line Count (Skipped)"), CsvHelper issue #1831 e SO 46848741 (`BadDataFound` + relato linha/coluna), `gma2.lua.importCSVPatch` (validacao numerica) e forum garagecube (linha/coluna). #1-#14: nenhuma referencia externa nova necessaria — decisoes internas registradas na ADR consolidada em `DECISIONS.md`.
- **Testes novos:** `GrandMaCsvValidationTests` (+33), `UiSyncStateTests` (+6), `ArchitectureRefactorContractTests` (+2: `FloatWindow_Shell_MovedToXaml`, `UiSyncFlags_ReplacedByUiSyncState`); `UiCoherenceContractTests` atualizado para os novos guards.
- **Verificacao:** Release 0 avisos (app e testes); suite **635/635** (594 + 33 #15 + 6 #14 + 2 contratos #13/#14). Nenhum smoke fisico/hardware foi repetido nesta rodada; os refactors nao mudam o pipeline de render/saida (exceto #6, ja provado por smoke program-out no commit).
- **Pendente:** repetir `--program-out --out-screen=1 --smoke-seconds 26` + `gdiwatch`/`dupprobe` quando a saida fisica estiver disponivel; validar visualmente o `FloatWindow` (tema/scroll/bounds lembrados); smokes com webcam/Kinect/audio nao rodados aqui (hardware/ambiente).
- **Cuidado para a proxima IA:** o campo `_uiSyncGuards` (`UiSyncState`) e o guard por area da sincronizacao UI; o bool `_uiSync` existente (Cinema/Deck/GlDraw/LayerPads) e outro guard e NAO foi substituido — nao renomear/confundir. `GrandMaInterop.ParseFixtureCsv` continua como wrapper compat; a UI usa `ParseFixtureCsvWithReport` via `ImportMaCsv`.

### Modo "G" `precolombian` vira Poporo Quimbaya psicodélico fractal (`[IA-devin]`, 2026-12-29)

- **Pedido:** trocar o pré-colombiano do shader generativo "G" por um poporo pré-colombiano psicodélico e fractalizado, excelente com todos os parâmetros, com alta transformação e reatividade com som e vídeo.
- **Pesquisa (registrada em `REFERENCES.md`):** Enciclopédia Banco de la República (Poporo Quimbaya O00015, tumbaga, 23,5 cm, 777,7 g, 1939), Wikipedia (es) + foto Wikimedia Commons, iq Domain Warping e 2D distance functions (smin/rounded box/ellipse), Book of Shaders cap. 13, Shadertoy (Fractal Land, Fractal Noise, Perlin Domain Warping, Warping, KIFS), Beautiful Engine (entópticos), vibe-visualizer FEATURES.
- **Shader (`Generative/GenerativeModule.cs`, `PrecolombianSource`):** SDF `poporoDist` (base vazada, cabaça, gargalo, lábio, 4 esferas + nub, `smink`), ouro por difusa/especular do gradiente; KIFS de 3 dobras (veios), Droste até 5 níveis só contorno/estela (escala 0.56, ângulo áureo), mandala `kaleido` + poporos-eco em órbita, base em anéis vazados, 12 nervuras `u_bands[12]`, sweep de beat, 6 zonas `u_sig_zone[6]`, câmera viva "alma da cabaça" (`u_cam_on && u_video_on`), `applyInputReactivity`/`u_depth_on` no fim.
- **Nomes:** `LayerEffectCatalog` e `PlaybackPanels` → "Poporo Quimbaya"; descrição "Poporo quimbaya psicodélico fractal (pré-colombiano)"; aliases (`precol`, `andean`, `moche`, `chakana`, …) e chave `precolombian` preservados.
- **Armadilha vista no preview:** IFS de distância assinada sobre cópias internas escala negativa e pinta a tela toda — Droste só com contorno/estela; ecos em órbita em vez de mín-fia de distância.
- **Medição:** Debug 0/0, Release 0/0; suíte **506/506** (+28 `PoporoGenerativeTests`); `--smoke-generative --smoke-seconds 35`: `compile ok mode=precolombian`, probe `avg=23,0:nonblack=17%:lit=384/2304` (fail geral só pelo `pointcloud` sem câmera, pré-existente); Release `--program-out --out-screen=1` 55 s (cópia temporária do default, shader desligado): `gap_max=40–46 ms`, `frames 457–462/10s`, `gen-fx=1,0–1,1 ms` (pico `render_ms` 1208 ms + `gap_max=666 ms` na janela de startup/compile); 26 s baseline sem generativo: `fps_avg 14,99` vs `15,05` do poporo, `gap_max ~340 ms` nos dois.
- **Pendente:** validação visual do artista na TV; sonda física `gdiwatch`/`dupprobe`; primeiro compile a frio ~3,1–5,9 s (a quente ~96 ms) — hitch único ao selecionar o modo; teto de ~15 fps deste ambiente de smoke é dos passes comuns (`cap-prog` ~13 ms), não do poporo. ADR em `DECISIONS.md`; fontes em `REFERENCES.md`.

### `depth-fog.fs` → `audio-spectrum.fs`: analisador de espectro RTA de 32 bandas por cor (`[IA-devin]`, 2026-12-29)

- **Pedido:** trocar `depth-fog.fs` por um espectro de som que divida as frequências por cores como os espectrômetros dos equalizadores profissionais, com estética futurista, elegante e profissional.
- **Pesquisa (registrada em `REFERENCES.md`):** ISF Primer cap. 8 (`audioFFT` visualizer), RTW "Focus: The Realtime Analyzer" (31 bandas 1/3 oct, dB, peak-hold), SciChart audio spectrum analyzer, audioMotion-analyzer, Infinite Devices (buffers lock-free), Shadertoy sXtSDS (403 — só o trecho indexado), 33BSRy, lt23W1, XlS3DD.
- **Arquivo/alias:** `ShaderLibrary/depth-fog.fs` renomeado para `audio-spectrum.fs`; `ShaderModule.ResolveFileName`/`FindByFile` (case-insensitive) usado por `TrySelectByFile`, `FindWallShaderEntry` e `DrawLayerFsPass`; `ProjectStore.MigrateShaderFileAliases` migra `shader.file`, `wall.shaders` e layer effects `fs:depth-fog.fs` de cenas no load. Presets não têm effects — nada a migrar.
- **Espectro:** `AudioModule.SpectrumBands[32]` (log 30 Hz..20 kHz, razão ~1,225 ≈ 1/3 de oitava) + `SpectrumPeaks[32]` (hold 0,6 s, decaimento exp 3,5/s); `AudioReactiveUniforms.SpectrumBandCount=32` + `FillSpectrum` escala/clampa (zero alloc); `RenderModule` publica `u_audio_spectrum[0..31]`/`u_audio_peaks[0..31]` (além dos 12 `u_audio_bands`); `CacheShaderUniforms` registra as 64 locations; `SetThumbnailAudioUniforms` preenche valores sintéticos.
- **Shader:** `freqColor` terracota→ouro→turquesa→azul elétrico→violeta gelo; altura em dB `8.68589*log(max(v,0.001))`; LEDs segmentados (fwidth AA), reflexo, grade dB, marcas de oitava, caps de peak-hold, sparkle HI, flash de `u_beat_phase`, `u_onset`, `amp`, `hue`; faders `u_scale` (zoom do eixo), `u_symmetry` (terraços), `u_color` (matiz), `u_detail` (LEDs/contraste); bloco canônico de câmera intacto (fundo/caps). `u_depth` não é mais usado por nenhum shader.
- **Cuidado GLSL 1.20:** não existe `min(int,int)` (erro C1101) — `specAt`/`peakAt` usam ternário `(i0 < 31) ? (i0 + 1) : 31`. Índice dinâmico de array uniforme funciona no NVIDIA 4.6; a variante com loop constante de 32 bandas foi medida mais lenta (descartada).
- **Medição:** Debug 0/0, Release 0/0; suíte **478/478**; `compile ok audio-spectrum.fs`; smoke 55 s (`--webcam "HD User Facing" --shader audio-spectrum.fs --program-out --out-screen=1 --smoke-exit`): regime estável `shader-fx=2,9/13 ms`, `content=4,2/13`, `[PERF] frames 255 in 10s tick_ms 39`, `gdi_present avg=15,4ms frames=457–479/10s gap_max=48–88ms`. Baseline `plasma.fs` nas mesmas condições: `shader-fx=3,2/15`, `frames 168/10s tick_ms 57`, `gap_max=52–95ms` — `audio-spectrum.fs` em paridade/levemente mais rápido; o alvo absoluto `frames ~600/10s tick_ms ~17` não foi reatingido nesta sessão nem pelo baseline (passes comuns `cap-prog` ~12,5 ms dominam; o smoke de 26 s é dominado pelo warm-up init ~9 s + compile 2,5–4,5 s + webcam ~7 s).
- **Pendente:** validação visual do artista na TV; sonda física `gdiwatch`/`dupprobe`; investigar à parte o teto de ~25 fps do ambiente/passes comuns.

### Shaders "S": performance + identidade pré-colombiana futurista + câmera em toda a biblioteca (`[IA-devin]`, 2026-12-29)

- **Pedido:** otimizar e aprimorar profissionalmente `plasma.fs`, `video-pointcloud.fs`, `depth-fog.fs`, `isf-gradient.isf`, `layer-fx.frag`, `nasca-zigzag.fs` e `video-datamosh.fs` com estética pré-colombiana elegante/futurista, coerência com o áudio reativo, uso da imagem das entradas de vídeo (HD User Facing, EOS Webcam Utility, NDI, Kinect) e desempenho de Tela Cheia preservado.
- **Pesquisa (registrada em `REFERENCES.md`):** iq domain warping e cosine palettes, Hash without Sine (Hoskins, 4djSRW), AA por `fwidth` (Shadertoy XtK3W3), glitch por blocos (agatedragon), ISF Spec, superfície de Resolume (blend/masks/layers), motivos Nazca/Paracas/UNESCO/MDPI e referências de depth-fog/áudio-reativo. Descartado: FBM novo, LUT 1D, bloom/feedback, split em passes.
- **O que mudou por shader:**
  - `plasma.fs`: semente espectral em 12 literais (sem sin/hash), `pow(cos,32)` = 5 quadrados, warp reaproveitado na cor, terraços com filete de ouro, anel de batida, paleta andina, câmera canônica + fusão reusando `cam`.
  - `nasca-zigzag.fs`: micro-fase de 12 bandas por recorrência de rotação (2 sin + 2 cos + madds), AA por `fwidth` na linha e no núcleo, corte por borda da silhueta (`camE`), tinta ouro/turquesa/índigo por oitava, anel de batida.
  - `video-pointcloud.fs`: loop espectral só no fallback sem vídeo, hash polinomial Hoskins, grade radial + `fxKaleido`, contorno AA, tint e luz fria de silhueta, anel de batida em ouro.
  - `video-datamosh.fs`: **bug corrigido** — G no centro (`xb, vuv`), R/B em ±dir nos dois eixos, `ab` ~0,1%–3% da largura (antes `ab*30`), fringe gira com `u_audio_hue + LOW`; fallback andino; cor da câmera preservada com tint leve + contorno frio.
  - `depth-fog.fs`: bloco de câmera de volta (perdido na Fase 24), fusão escalada por `fog`, `u_scale`/`u_symmetry` usados nas ondas/pétalas, paleta índigo→turquesa→ouro, cristas douradas, `outCol = col * fog`.
  - `isf-gradient.isf`: bloco de câmera, `u_symmetry` = setores da dobra, paleta andina, bandTint não-destrutivo, contorno de terraço com `fwidth`.
  - `layer-fx.frag`: bloco de câmera, fallback `u_video` → gerador andino, hash polinomial, varredura de batida em ouro, fusão leve (pós-filtro).
- **Contrato:** os 13 shaders da biblioteca declaram `u_video`/`u_video_prev`/`u_video_on`/`u_cam_on`; `u_cam_on` continua gate por tipo de fonte (webcam/EOS/NDI/Kinect); nenhum uniform obrigatório removido; `CacheShaderUniforms` não precisou mudar.
- **Medição:** Debug 0/0, Release 0/0; suíte **471/471** (463 + `ShaderSCameraContractTests` 8); `compile ok` nos 7 no driver NVIDIA, 0 warn/erro; Tela Cheia Release com "HD User Facing" no Program Out (TV, `--out-screen=1 --smoke-seconds 26`): `plasma.fs` → `gdi_present avg=2,5ms max=4ms frames=600/10s gap_max=19ms`, `[PERF] frames 601/10s tick_ms 17`; `video-datamosh.fs` → `gdi_present avg=2,5ms max=4ms frames=601/10s gap_max=19ms`, `[PERF] frames 600/10s tick_ms 17 heap_mb 64`.
- **Pendente:** validação visual do artista na TV com as 7 opções em show real; NDI/Kinect físico; `layer-fx.frag` no caminho de layer FX só compilado (smoke `--shader` é o caminho global); sonda física `gdiwatch`/`dupprobe` não repetida nesta entrega. ADR em `DECISIONS.md`; fontes em `REFERENCES.md`.

### Tela cheia: travas de 10-15s em rajadas = pool do MediaFrameReader esgotado (`[IA-devin]`, 2026-12-29)

- **Pedido:** "tela cheia ainda com travas e com Bugi na imagem que registra da camera. otimizar Tela cheia para funcionar fluidadmentes e com otimo desempenho. fazerd diagnostico cirurgico e resolver efetiva e contundentemente, lembrar sempre regras de ouro o app deve funcionar com otimo desempenho" + "precisso soluciones contundentes e rapidas não tenho todo o dia. faz um diagnostico do funcionamento do Tela Cheia , procura referentes e resulve contundentemente , lembra regras de oro sempre".
- **Causa raiz (medida):** `WebcamMediaSource.Reader_FrameArrived` nunca descartava o `SoftwareBitmap` de `VideoMediaFrame` — ele tem referência forte própria e o `Dispose` do `MediaFrameReference` não o libera (MS Learn, "Process media frames with MediaFrameReader": "...if the number of allocated bitmaps or surfaces exceeds the maximum amount allowed by the system, the flow of new frames will stop"). O pool do `MediaFrameReader` (~9 buffers) esgotava até o próximo GC → callback para (arr=0) → TV congela 10-15s → volta em rajada (exatamente 9 frames por `GC.Collect` no `camprobe14`). Gatilho: heap gerenciado (16MB flui; 24MB+ com baseline ~32MB trava). Descartados: presenter, DWM/airspace, thread pool, GC concorrente, RAM.
- **Fix:** `Reader_FrameArrived` com `try/finally`: `softwareBitmap.Dispose()` sempre (cobre NV12 direto e BGRA), `converted.Dispose()` quando Convert, `surface.Dispose()` no branch de `Direct3DSurface`.
- **Presenter/captura (mantidos):** `ProgramOutWindow` Win32 puro sem WPF (`.xaml` removido), vblank-first → `StageFrame` → `PresentStaged`, ring de 4 slots, blackout descarta `_programPboPending`, log `[Output] program-out closed`; comentários/docstrings corrigidos (a atribuição "airspace WPF×DWM" era falsa).
- **Medição (Release, 2026-12-29):** smoke `--webcam "HD User Facing" --program-out --out-screen=1 --smoke-seconds 26`: `gdi_present avg=2,7-2,9ms max=5-22ms frames=590-600 in 10,0s vblank=on gap_max=31-36ms`; `[PERF] frames 587-601/10s tick_ms 17 heap_mb 64`; sonda `gdiwatch -1920 -50 16 8` na TV em regime ativo: `chg=470 span=16,01s rate=29,4/s p50=30,1ms p90=51,7ms max=81,4ms >100ms=0`. `camprobe14` (console mínimo): 32MB alocados → 9 frames/0,27s sem o fix; com `sb.Dispose()` → 350 frames/11,56s (30,10fps, máx 48,9ms). Debug/Release 0 avisos; suíte **463/463**.
- **Regra de ouro + README (mesmo dia, a pedido do usuário):** nova seção em `AGENTS.md` "🥇 Regra de ouro — desempenho da Tela Cheia (a saída para o público)" (orçamento 60 Hz, Dispose em `MediaFrameReader`, contrato do presenter, prova obrigatória por entrega, regressão na Tela Cheia = prioridade máxima) e resumo com a última medição no topo do `README.md` (status 2026-12-29, suíte 463/463, novidade `78aa485`). Sem mudança de código/runtime.
- **Pendente:** validação visual do artista na TV em show real; conferir se o "bug na imagem" relatado era só o congelamento/rajada (coberto pelo fix) ou se há artefato residual de outra natureza (se aparecer, capturar quadro da TV e comparar com o `frame` do presenter).

### Tela cheia ainda travando com a HD User Facing — NV12 direto, vblank no fullscreen/wall e present/log sem stalls (`[IA-devin]`, 2026-12-28)

- **Pedido:** "tela cheia ainda se traba com o video da HD User Facing. presiso soluçoes contundentes. a tela cheia tem que funcionar perfeitamente coerentemete com o projeto , aprimorar, otimizar, melhora desempenho da tela cheia".
- **Causas medidas:** (1) `SoftwareBitmap.Convert` NV12→Bgra8 no callback `FrameArrived` custava 53–56ms/frame a 1280×720 (mais que um frame a 30fps), segurando a thread do reader; (2) fullscreen da janela principal (`--fullscreen`/Shift+F11) e Video Wall apresentavam com timer livre, sem lockstep de vblank; (3) `DisplayVBlank.Ensure` ficava `false` para sempre quando o retângulo mudava; (4) `_frameReady.Set()` do presenter do ProgramOut fora do lock (lost-wakeup, gap_max 33–99ms); (5) `MarkDirty` logava+AutoFlush a cada chamada (~7.800 linhas em 27s ao arrastar canto); (6) `UploadNv12` com overload `byte[]` (~2ms); (7) HD User Facing em pouca luz roda ~15,5fps por auto-exposição (64ms) — limite físico da câmera, não do pipeline.
- **Fix:** webcam NV12 direto (`INv12Source`, `TryPublishNv12` com `LockBuffer`/`CopyToBuffer` ~3ms + pool Y/UV, BT.709 limited para HD, `TryNv12PlanesToBgra` preguiçoso para legados com croma full-range centrado em 128, fallback BGRA automático); `RenderModule.UploadNv12` pinned (`GCHandle`+`IntPtr`, ~1ms) + `Nv12FragmentShader`; `OutputModule.FullscreenVBlankTarget` → fallback no `RenderPacer.VBlankTarget` → `DisplayVBlank.WaitNext` também no fullscreen/wall, `interval=0` para `IsFullscreen||WallActive`, `DisplayVBlank.Ensure` re-resolve ao mudar retângulo; ProgramOut `Set`/`Reset` dentro de `_frameGate`; `MarkDirty` com throttle de log (motivo/500ms + suprimidos), revisão intacta.
- **Medição (Release, smokes com `--webcam "HD User Facing"`):** `--fullscreen --smoke-seconds 22`: `nv12 bt709=True full=False`, `fps_avg=70,98 fps_min=58,56 fps_max=72,09`, `pres=720/721 in 10s`, `tick_ms=14`; `--program-out --out-screen=1 --smoke-seconds 22`: `gdi_present avg=4,5ms max=7ms frames=601 in 10,0s vblank=on gap_max=20ms` (1ª janela de 10s inclui warm-up `gap_max=100ms`); `--smoke-webcam --smoke-seconds 12`: `p50_ms=7,5 p95_ms=14,8 n=22 gate=pass`, probe `avg=254,8` idêntico ao caminho BGRA. Sondas `camprobe11/12`: Convert 53–56ms → NV12 direto ~3ms; conversor gerenciado 5,2ms vs Convert do driver (diff médio 0,31/255). Debug 0/0, Release 0/0, suíte **457/457**.
- **Pendente:** validação visual do artista em show real; pouca luz limita a câmera a ~15,5fps — se quiser taxa maior, melhorar iluminação ou, no futuro, opção explícita de exposição/fps (sugestão abaixo); `ReadPixels`/`WritePixels` do fullscreen principal (~1,6+0,3ms a 1080p) só viram gargalo em 4K.

### Interface coerente/minimalista, refresh focado no visível e Video Wall no tema (`[IA-devin]`, 2026-12-28)

- **Pedido:** "otimize, aprimore, melhore, organize de forma coerente e pratica a interface ... estetica futurista minimalista ... evitar repetir buttons ... tudo tem que funcionar com otimo desempenho ... tela cheia e 2x2 Video wall controller funcionem com otimo desempenho e performance".
- **UI enxuta e coerente:** removido `DeckPanicBtn` (PANIC único `PanicBtn` no topo; `PanicAll` não mexe mais em estilo do deck); removidos os 5 botões de projeto do rodapé (vivem no menu Arquivo; handlers preservados para smokes); rodapé com dica `F11 tela cheia · W Wall 2×2 · Ctrl+R gravar`; `Painel de controles` → `Inspetor`; cabeçalhos do inspetor/guia padronizados em PT com `//` (CAMERA E SENSORES, NDI · FONTES DE REDE, VÍDEO LOCAL, BANCO DE MÍDIA, AGENDA, GERADOR · FX GLOBAL, CONTEXTO DE MAPEAMENTO, CAMADA E MAPEAMENTO · AJUSTES, MONITOR · SAÍDA DE ÁUDIO, SAÍDA · ENQUADRAMENTO, VIDEO WALL 2×2, SAÍDA DE PROGRAMA · PROGRAM OUT, PIANO POR CÂMERA, COMO FUNCIONA · GUIA RÁPIDO); ajuda/tooltips alinhados.
- **Refresh focado no visível:** `_uiTimer` → `OnUiTimerTick()`; em tela cheia do console (`_output.IsFullscreen`) não repinta UI; senão só aba ativa do inspetor + pane visível do strip (Efeitos/Linha do tempo), com `RefreshCinemaGlyph()` sempre; `OnOutputChromeChanged()` ressincroniza ao sair da tela cheia; `ShowInspectorTab`/`ControlPanelTab_Click` sincronizam na hora; guarda `_refreshingConsoleUi`; removida chamada duplicada de `RefreshDualMonitors()`. Fingerprint cacheado por `ProjectModule.Revision` (bump em Initialize/MarkDirty/OpenFrom/NewProject/Replace/Reload); `RefreshMappingContext` com assinatura para não recriar seletores a cada tick.
- **Video Wall no tema:** janela `Video Wall · Saída e telas` + `Calibrar projeção` reestilizados com paleta/botões/Combos do console (`ApplyWallWindowTheme`, cards 2×2, chips, ações primária/secundária/perigo, status de fonte com cor + texto); nenhuma mudança de lógica de saída/persistência.
- **Testes e verificação:** novo `UiCoherenceContractTests` (9); Debug 0/0, Release 0/0, suíte **449/449**; smokes Release `--smoke-wall --smoke-seconds 12` (`wall=ok:cells=4:mirror=on:health=Healthy`, `frames=673`, `fps_avg=56,82`) e `--program-out --out-screen=1 --smoke-seconds 15` (`first frame presented 1920x1080`, `frames=851`, `fps_avg=57,29`, `render_health=Healthy`); capturas Release do console e da janela Video Wall em `%TEMP%\vjtest\uiopt` (fora do repo). ADR em `DECISIONS.md`, referências Resolume/Mago/UX Pilot em `REFERENCES.md`, `ROADMAP.md`, `CHANGELOG.md` e `README.md` atualizados.
- **Pendente:** validação visual do artista na TV/saída física (tela cheia + 2×2); templates escuros globais para `Slider`/`CheckBox`/`Expander` nativos; refresh dirigido a evento (substituir 500 ms); medir cena pesada com a UI nova.

### Remoção do painel `// TRACKING` da interface a pedido do usuário (`[IA-devin]`, 2026-12-28)

- **Pedido:** após remover o Hand Tracking, o usuário pediu "tirar o handtrack da interface" e confirmou "quero remover também esse painel // TRACKING inteiro da interface, me confirme que eu retiro." Escopo: UI-only — o painel `// TRACKING` restante era o tracking genérico (Fase 14), que permanece no runtime.
- **Removido (UI):** bloco `<Border>` `// TRACKING` em `MainWindow.xaml` (após KINECT: `TrackingBtn`/ON-OFF, `TrackingSourceCombo`, `TrackingMidiCombo`, `TrackingSmoothSlider`/`TrackingSmoothText`, `TrackingInfoText`, `TrackingStatusText`); arquivo `MainWindow.Tracking.cs` inteiro (`TrackingBtn_Click`, `TrackingSource_SelectionChanged`, `TrackingMidi_SelectionChanged`, `TrackingSmooth_ValueChanged`, `SyncTrackingUi`, `RefreshTrackingPanel`, `_syncingTrackingUi`); chamadas `RefreshTrackingPanel()` em `MainWindow.ConsoleUi.cs` e `SyncTrackingUi()` em `MainWindow.Inspector.cs`; textos da UI que listavam tracking como painel (`FONTES=camera/NDI/video/kinect`, tooltip da aba FONTES, nota de módulos opcionais).
- **Preservado:** runtime do tracking genérico — `TrackingModule`, `TrackingSettings` no projeto/schema v29 (`enabled`, `source`, `webcam`, `midi_channel`, `smoothing`), normalização `kinect_skeleton|kinect_depth|webcam_motion|synthetic`, sinais/uniformes `u_tracking_*`, OSC `/vj/tracking/*`, MIDI CC 20–34, fontes `tracking.presence/motion/cx/cy` da iluminação DMX, `--smoke-tracking`, isolamento vídeo × iluminação/DMX e Fases 0–23. Sem mudança de schema.
- **Testes:** novo `TrackingPanelRemovedContractTests` (3: XAML sem `// TRACKING`/controles/handlers, code-behind ausente e sem métodos do painel em `.cs` do app, runtime `TrackingModule`/`TrackingSettings` preservados). Suíte **440/440**.
- **Verificação:** Debug 0/0, Release 0/0; smoke Release `--smoke-tracking --smoke-seconds 12` → `tracking=ok:presence=1,00:...:status=synthetic:webcam=ok:kinectdepth=ok`, `fps_avg=57,37`; captura visual Release com `--data-dir` temporário fora do repo (`%TEMP%\vjtest\ui-panel-check`): aba FONTES sem `// TRACKING` (CAMERA/SENSORES, NDI, VÍDEO LOCAL, PIANO POR CÂMERA e // STATUS DO SISTEMA intactos). ADR em `DECISIONS.md`, `REFERENCES.md` (sem nova referência externa — decisão de escopo do usuário), `ROADMAP.md`, `CHANGELOG.md` e `README.md` atualizados.
- **Pendente:** ajustes de tracking em projetos novos agora são via JSON/API (sem controle ao vivo na UI); se o artista quiser controles ao vivo depois, reavaliar com ADR.

### Remoção do Hand Tracking (Fase 24) a pedido do usuário (`[IA-devin]`, 2026-12-28)

- **Pedido:** "quero tirar o efeito de Handtrck do projeto" → escopo confirmado pelo usuário: "Remover Hand Tracking inteiro" (fonte `hand: osc`, sidecar `tools/handtrack`, `HandLandmarkCore`, OSC `/vj/hand/lm`, `finger_mode` na UI/projeto e emissores `u_finger_*` dos 11 `.fs`; testes e docs ajustados; projetos com `hand_osc` caem para a fonte padrão).
- **Removido:** `tools/handtrack/` inteiro (script Python, requirements, modelo `.task`), `Tracking/HandLandmarkCore.cs`, `Tracking/OneEuroFilter.cs`, `HandLandmarkCoreTests.cs`, `HandTrackingStatusContractTests.cs`, `FingerModeContractTests.cs`, `OneEuroFilterTests.cs`; em `TrackingModule` (fonte `hand_osc`, frame forwarding mmap/`HandFw*`, `SetHandFrame`, filtros One Euro, propriedades `FingerTip*`/`FingerPinch*`/`FingerOn*`); em `RenderModule.Shaders.cs` (upload e registro dos 9 `u_finger_*`); nos 11 `.fs` (declarações + bloco "Finger emitters"; `depth-fog.fs` perdeu também `u_video`/`u_video_on`); em `ProjectDocument.Inputs.cs` (`TrackingSettings.FingerMode`) e `ProjectStore.Normalize.cs` (bloco `finger_mode`; whitelist de `source` agora `kinect_skeleton|kinect_depth|webcam_motion|synthetic` → `hand_osc` cai para `kinect_skeleton` com fix registrado); em `MainWindow.xaml` (item `hand: osc`, combo DEDOS), `MainWindow.Tracking.cs` (auto-enable OSC, handler/sync do combo, status `hand_osc:*`) e `MainWindow.Osc.cs` (`/vj/hand/lm`); `projects/exemplo-shader-trio-reativo.vjs0le.json` migrado para `kinect_skeleton`.
- **Preservado:** tracking genérico (kinect_skeleton/kinect_depth/webcam_motion/synthetic), sinais e `u_tracking_*` (incl. `u_tracking_hand_l/r`), OSC `/vj/tracking/*`, MIDI CC 20–34, painel TRACKING (ON/OFF, fonte, canal MIDI, SMOOTH, status), isolamento vídeo × iluminação/DMX, Fases 0–22 e WIP de performance/tela cheia. `projects/kinect-check.vjs0le.json` (artista) não foi tocado — `finger_mode` legado é ignorado na carga e some ao salvar.
- **Testes:** novo `HandTrackingRemovedContractTests` (4: arquivos ausentes, zero resquícios em `.cs`/`.xaml` do app, `.fs` sem emissores de dedo, `TrackingSettings` sem `FingerMode` + default `kinect_skeleton`); `ProjectStoreTests.Load_SanitizesTrackingFingerMode` → `Load_LegacyHandOscTrackingFallsBackToDefaultSource`. Suíte **437/437**.
- **Verificação:** Debug 0/0, Release 0/0; smoke Release `--smoke-tracking` → `tracking=ok:presence=1,00:...:status=synthetic:webcam=ok:kinectdepth=ok`, 60fps; os 11 `.fs` editados compilados em GL (`[Shader] compile ok`) via projetos temporários em `%TEMP%\vjtest` (fora do repo). ADR em `DECISIONS.md`, `REFERENCES.md` (sem nova referência externa — decisão de escopo do usuário), `ROADMAP.md`, `CHANGELOG.md` e `README.md` atualizados.
- **Pendente:** validação visual do usuário no painel TRACKING com as fontes restantes; opcional limpar campos legados `finger_mode`/`finger_flip`/`show_skeleton` do `kinect-check.vjs0le.json`.

### Fix: Tela cheia ainda travando — present e render loop em lockstep com o vblank da saída (`[IA-devin]`, 2026-12-28)

- **Pedido:** "tela cheia ainda traba, resolver bugui e trabamento da imagem na opção tela cheia".
- **Diagnóstico (sondas fora do repo + referências):** o app já rodava ~60fps com `gdi_present avg=2,0ms` e 594/589 presents por 10s, mas (a) o BitBlt do presenter corria livre em fase aleatória contra o vblank da TV 60Hz (deadline do DWM) e (b) o render loop no timer QPC 60,000Hz podia bater de fase contra o refresh real do painel (59,94/60Hz) — repetição/atraso periódico; primário 144Hz + TV 60Hz em GPU híbrida é o cenário conhecido de dessincronia do DWM. Sondas: `DwmFlush` piorou (52/s, p50 ~19,6–19,9ms, p90 33–35ms); fullscreen exclusivo via Vortice falhou (`0x887A0022` NOT_CURRENTLY_AVAILABLE / `0x887A0001` INVALID_CALL); `IDXGIOutput::WaitForVBlank` na TV trancou em ~16,65ms, vblank-fail=0.
- **Fix:** `Core/DisplayVBlank.cs` (COM manual DXGI — `CreateDXGIFactory1`/`EnumAdapters1`/`EnumOutputs`/`GetDesc` + `WaitForVBlank` slot 10, zero NuGet; resolve pelo centro do rect; `IntervalMs` medido; retry 1s; fallback livre em RDP/headless). `ProgramOutWindow`: presenter `ProgramOut-Gdi` (`AboveNormal`) faz `_vblank.Ensure(...)`+`_vblank.WaitNext()` antes do `BitBlt`; `ShowFullscreenOn` publica `_targetX/Y/W/H` (`OutputVBlankTarget`); `Dispose` no `finally`; log ganha `vblank=on|off gap_max=Xms`. `Core/RenderPacer`: `VBlankTarget` opcional (ligado em `MainWindow.Loop` a `OutputVBlankTarget` enquanto a Tela cheia está aberta) → lockstep: 1 tick por vblank, pula vblanks arredondando ao mais próximo quando o refresh > alvo (60Hz→60fps; 144Hz/alvo 60→72fps em 2 refreshes exatos; 30@60Hz→30fps); falha volta ao timer com `due = agora`; `SyncedToVBlank` isenta o tick do cap de `target_fps` em `MainWindow.GlDraw`. Sem ProgramOut: caminho anterior intacto.
- **Medido (smoke Release `--program-out --out-screen=1 --smoke-seconds 30`):** `vblank=on`; janela estável `frames=601 in 10,0s` (1:1 com a TV), `gap_max=20ms`, `gdi_present avg=4,4ms max=10ms`, FPS 60,0, 0 falhas; primeira janela de 10s inclui startup (`frames=572`, `gap_max=133ms`). Debug 0/0, Release 0/0, suíte **446/446** (`RenderPacingContractTests` +2: `ProgramOut_Present_Is_VBlank_Locked_On_Output`, `Render_Loop_Locksteps_To_Output_VBlank_When_ProgramOut_Is_Open`).
- **Trade-offs:** latência render→tela +~8–16ms médios (espera do vblank antes do BitBlt); 144Hz/alvo 60 → 72fps efetivos (2 refreshes exatos); 2 instâncias COM do output (presenter/pacer).
- **Pendente:** validação visual do usuário na TV (`\\.\DISPLAY5`); medir cena pesada em lockstep (tick > 16,7ms vira repetição natural, sem rajada); opção futura sem readback GPU→CPU (D3DImage/DirectComposition/wglShareLists — ROADMAP).

### Perf: render loop 60fps — RenderPacer, tela cheia fluida, program-out BitBlt 1:1 (`[IA-devin]`, 2026-12-28)

- **Pedido:** otimizar desempenho/fluidez do projeto inteiro sem estragar nada; tela cheia com ótimo desempenho e coerente com o projeto.
- **Causa raiz (~21fps em todos os modos):** `DispatcherTimer` do WPF = `SetTimer`/`WM_TIMER`, que neste Windows só entrega em múltiplos de 15,625ms (pedido 33,3ms → 46,875ms reais). `timeBeginPeriod(1)` não resolve. `TickCount64` também é quantizado (~15,6ms) e o cap de `target_fps` descartava metade dos frames a 60fps.
- **Fix:** `Core/RenderPacer.cs` (waitable timer `CREATE_WAITABLE_TIMER_HIGH_RESOLUTION` → `Dispatcher.InvokeAsync` prioridade Render, próxima batida relativa ao início do tick, sem fila/rajada) + `Core/TimerResolution.cs` (fallback pareado). Loop honra `target_fps` com teto 60 (`max(1000/fps, 1000/60)`). Cap de frame e present em `Stopwatch.GetTimestamp()` (QPC). Tela cheia principal: `IsFullscreen` → `interval = 0` (todo frame apresentado). Program-out: captura no tamanho do cliente da janela (teto 1920, GPU escala; `SetProgramCaptureTarget`/`ClientPixelSize`), `ProgramCaptureIntervalMs 12`, presenter com `BitBlt` 1:1 (HALFTONE banido; COLORONCOLOR só como fallback), filho "STATIC" redimensiona em retarget.
- **Medido (Release):** console 58fps (`tick 17ms`, p50 0,99ms); tela cheia 57,0fps (`pres 575/590`, p50 0,79/p95 4,36ms); program-out 58,2fps (`gdi_present avg 2,0ms`, 589-599 frames/10s, p50 2,0/p95 5,33ms). Antes: 20,6-21,4fps. Debug 0/0, Release 0/0, suíte **444/444** (`RenderPacingContractTests`).
- **Pendente:** teto real 60fps sem readback GPU→CPU = interop GPU (D3DImage/wglShareLists/DirectComposition, ROADMAP); validar visualmente tela cheia/TV e cena pesada (vídeo+shader) a 60fps; saída 4K usa upscale COLORONCOLOR (validar se houver display 4K).
- **WIP preservado:** autosave off-thread (`Project-Autosave`), `_uiTimer` 500ms e docs anteriores desta sessão seguem no mesmo conjunto de mudanças.

### Fix: Tela cheia/program-out preto — WritePixels cross-thread (`[IA-devin]`, 2026-12-28)

- **Sintoma:** "Tela cheia não aparece imagem" — janela program-out abria no DISPLAY5 preta.
- **Causa raiz (sonda, não chute):** `ProgramOutWindow` chamava `WriteableBitmap.WritePixels` na thread "ProgramOut-Presenter" (introduzida em `6400339`). WritePixels faz `VerifyAccess` → `InvalidOperationException` TODO frame; `catch{}` engolia. Frames GL fluíam normal (`cap-prog ~1ms`) — falha era só no present WPF. A nota anterior "WritePixels é thread-safe por design" estava **errada** para .NET 10.
- **Fix:** `ProgramOut-Presenter` removida; `_uiPump` (DispatcherTimer ~33ms na UI thread) drena o slot pending latest-wins e faz WritePixels — única thread autorizada. SetFrame/render thread inalterado (só BlockCopy p/ pending). Diagnostics `[ProgramOut]` loga first SetFrame/first frame presented/WritePixels failed.
- **Verificado com sonda real:** `--program-out --out-screen=1 --smoke-latency --smoke-seconds=25` → `first frame presented 1920x1080`, 0 falhas, `fps_avg=29,9` (custo ~2-3fps, não ~8fps do flip antigo). Contract tests `ProgramOutWindowContractTests` (3).
- **Pendente:** confirmação visual do usuário na TV/DISPLAY5; se o custo de UI incomodar em cena pesada, opções: reduzir `ProgramCaptureIntervalMs` ou o caminho GPU definitivo (ROADMAP).
- **Kinect:** `E_NUI_NOTPOWERED` pós-reboot resolveu com replug; `pointcloud3d-ir:mic` persistido e fluindo (mic 16kHz + 76.800 pontos).

### Fumaça do point cloud dirigida pelo microfone do Kinect (`[IA-devin]`, 2026-12-27)

- **Pedido:** point cloud 3D com sensação de fumaça desprendendo do corpo, sincronizada com o microfone do Kinect — aprimorar/otimizar o Kinect para efeitos reativos.
- **Referência (regra de ouro):** uisato TD v2 — *disintegration of the body into ash* + Derivative gpuParticles (vida por partícula via `fract(time*speed+seed)` — equivalente exato no pipeline client-arrays sem estado persistente). Registrado em `REFERENCES.md`.
- **Canal de áudio dedicado:** `KinectMediaSource` ganhou `MicLevel`/`MicOnset`/`HasMic` + `UpdateMicStats` (RMS×7, ataque imediato/release ~300ms, onset por salto vs média móvel 65/35) — análise separada do envelope do programa para não poluir `u_audio_*`. PCM continua entrando no barramento principal via `PcmSink` (sem canal paralelo).
- **Shader (GLSL 120, client arrays):** vertex seleciona fração estável de pontos por hash de posição (`smokeSel` até ~42% com `u_smoke` cheio), loop de vida `life=fract(u_time*speed+seed)` → subida em Y + redemoinho lateral crescente + `gl_PointSize` cresce; `vSmoke` varia para o fragment que dessatura p/ cinza-frio e `u_smoke_onset` esquenta p/ brasa. **Fallback:** fontes sem `:mic` (webcam/NDI/test) usam envelope/onset do programa — fumaça reativa ao som em qualquer point cloud.
- **Armadilha resolvida:** aspas literais dentro de strings verbatim `@"..."` do shader GLSL quebraram o build (CS1002 em cascata) — comentários GLSL não podem conter `"`.
- **Verificação:** Release 0/0, suite **433/433** (1 flaky `OscModuleTests.Rx` passou isolado — timing, não relacionado), contract test estendido com asserts `u_smoke`/`vSmoke`/`kmic.MicLevel`/`HasMic`.
- **Pendente:** validação visual ao vivo — ligar `kinect:*:mic` e falar/cantar perto do array; ajustar `0.42` (fração máx), `0.20+seed*0.30` (velocidade base) e `rms*7` (ganho do mic ambiente) se a fumaça ficar fraca/forte.

### Diagnostico por passe + overlay WPF gated + upload BGRA (`[IA-devin]`, 2026-12-27)

- **Instrumentacao:** `TimePass` cobre `pc-layer`, `gen-*`, `shader-*` — `[PERF]` atribui `content` por subsistema. Cena pesada medida: `pc-layer ~9-11ms`, `gen-fx ~9-14ms`, `tick ~110-130ms`.
- **Maior achado — upload de textura:** `UploadBgra` usava `internalformat=GL_RGBA` com dados BGRA → swizzle de ~4MB/frame no driver (**`up_ms 35-63ms`** em webcam 720p). Trocado p/ `GL_BGRA` interno + `IntPtr` pinado → **`up_ms ~2.8ms`**. É a correcao de maior impacto da sessao.
- **UI thread:** `BuildLayerOverlay` reconstruía o canvas ~8x/s sem mudanca (stack: `DependencyObject.SetValue` storm + TextBlock layout). Gate por `BuildOverlaySignature` — rebuild só quando inputs visuais mudam.
- **Shaders/point cloud:** `gfbm(gfbm)`→`gfbm3`+warp 1-oct (névoa do modo `pointcloud`, ~60% do custo dela); wire stride 2→3; **bug:** índices `ushort` estouravam em 76799 (>65535) → `uint`/`GL_UNSIGNED_INT`; thumbs de cena com backoff adaptativo 120→600ms.
- **`ProgramOutWindow`:** WIP do `[IA-codex]` consolidado — `WritePixels` cross-thread mantido (thread-safe por design, validado em stacks) + fixes dele preservados (copia no lock, sem Join).
- **Teto residual honesto:** ~15-20fps cena pesada / ~15-17fps cena leve — gap ~40ms/tick e' escalacao do dispatcher WPF (renders de UI na mesma prioridade Render). 1080p60 real = decisao de arquitetura GPU (ROADMAP).
- Verificacao: Release 0/0, suite **433/433**. Referencias novas em `REFERENCES.md` (overdraw TD, WriteableBitmap thread-safety).

### Pacing do render loop + reducao de alocacoes por frame (`[IA-devin]`, 2026-12-27)

- **Causa do teto ~24fps (apos `6400339`):** `DispatcherTimer` pedido a 16,67ms (`target_fps=60`) disparava em rajadas; ~40% dos ticks chegavam <16,67ms do ultimo desenho e eram descartados pelo cap de `target_fps` em `GlControl_OpenGLDraw`. `[PERF]` mostrava 400 ticks/10s mas so ~240 frames desenhados/s.
- **Fix:** piso de `25ms` no intervalo do `_renderTimer` (`Math.Max(1000.0 / fps, 25.0)` em `MainWindow.Loop.cs`), preservando `target_fps` menores (30 → 33,3ms) e sem tocar em drivers/ASIO/DMX/shaders. Elimina rajadas e descartes: **23,8 → ~31,5 fps** medido em 25s/60s, CPU ~0,26–0,38 nucleos, WS ~250MB, latencia `p50=1,01ms / p95=4,64ms` (com `--smoke-latency`), 0 handle leak em 2 ciclos `smoke-phase1`.
- **Alocacoes removidas do caminho quente:** `Concat`/LINQ por frame em `FeedVideoAudio` (`AddVideoAudioLayers`), `new float[need]` em `FeedLtcDemo` (buffer + `AsSpan`), `new float[count]` em `AudioModule.Update` (`_block`/`_ltcBlock`), `VisualTreeHelper.GetDpi` por frame em `RenderModule.Render` (cache revalidado em resize ou 1s), LINQ/string key por celula em `RenderModule.Wall`.
- **Corrida de frame rasgado:** `ProgramOutWindow.SetFrame` agora faz `Buffer.BlockCopy` **dentro** de `_frameGate` antes de sinalizar o apresentador (antes o slot podia ser retirado durante a copia).
- **Verificacao:** build Release 0/0, Debug 0/0, suite **433/433**, `git diff --check` limpo. Mudancas deixadas no working tree (sem commit/push, conforme regra).

### Sweep smoothstep invertido + nomes de shaders (`[IA-devin]`, 2026-12-26)

- **Pedido:** cada shader com identidade coerente ao título, otimizar, a travamentos/conflitos.
- **Achado sistêmico:** `smoothstep(edge0>edge1)` undefined — NVIDIA tolera, Intel retorna 0 (causa raiz do point cloud invisível). 159 sites corrigidos p/ `(1.0 - smoothstep(lo,hi,x))` em 11 `.fs` + `GenerativeModule.cs`. Bloco finger-emitter era copy-paste em todos os shaders.
- **Nomes:** modo generativo `pointcloud` → "Nuvem procedural" (colidia com a nuvem de pontos real `:pointcloud` de câmera/Kinect).
- **Verificação:** suíte **433/433** (+1 contract test anti-regressão varrendo edges invertidos), build 0/0. Commit: este.

### Performance: ping-pong de câmeras + nuvem no Close (`[IA-devin]`, 2026-12-26)

- **Pedido:** app lento/travando com `kinect:pointcloud*` + `webcam:*:pointcloud` na mesma cena — diagnóstico e correção de conflitos com prioridade máxima.
- **Causa exata:** kinect e webcam dividem USB; `EvictConflictingCameraSources` resolvia por resolve, mas cada `RebuildLayers` chamava `Resolve` das duas classes e cada uma expulsava a outra → reabertura ~1 Hz (~34% CPU ocioso no log). Fix: `MediaModule.SetPreferredCameraBus` (vencedor = topmost layer visível de câmera, NDI isento) chamado uma vez por `RebuildLayers`; resolves da classe perdedora retornam `EmptyMediaSource cam-offline:` sem abrir device. `Close()` dos 3 sources agora limpa `_pointVerts`/`_pointCount` (nuvem fantasma pós-OFF).
- **Verificação:** suíte **432/432** Release (+4 contract tests), Debug 0/0. Commits: feature `:pointcloud` em `598fd05`; este fix de arbitragem no commit seguinte.
- **Pendente:** validar ao vivo que uma cena mista kinect+webcam agora mantém só a classe vencedora estável (sem churn no log `[Media]`).

### Auditoria paralela + fix point cloud IR/colorCoords (`[IA-devin]`, 2026-12-26)

- **Pedido:** verificar auditorias paralelas em render/OpenGL, áudio/Kinect/UI; localizar causas exatas antes de mudar; otimizações cirúrgicas.
- **Estado encontrado:** `[IA-codex]` migrou p/ .NET 10, corrigiu áudio Studio 24c (MME ch2 + WASAPI), Fases 1-3 de transformação/layers, GPU híbrida e point cloud estruturado (grade fixa + wire mesh). HEAD `fb1711a`; working tree tinha só docs/tools/testes não commitados do codex (net9→net10 paths, README/ROADMAP/CI). Baseline: Debug 0/0, suíte **423/423**.
- **Causa exata achada (Kinect point cloud):** em `KinectBridge/main.cpp` branch `mid==9||10||11`, `packedDepth` e `colorCoordinates` eram **lidos sem nunca serem escritos** (UB por ponto — ~45k leituras/frame) e `pointSensor` era instanciado sem nunca chamar o frame mapper. Modo 11 buscava frame IR mas caía no caminho monocromático de profundidade. Confirmado por leitura do código + suspeita prévia do HANDOFF.
- **Fix cirúrgico:** packed depth `(mm<<3)|player` + `NuiImageGetColorPixelCoordinateFrameFromDepthPixelFrameAtResolution` 1×/frame (guard 640×480); modo 11 consome luminância IR real com rampa iron-bow. Bridge `build.bat` OK, copiado p/ Debug+Release; novo contract test `Bridge_FillsPackedDepth_And_ColorCoords_Before_PointEmit`; suíte **424/424** Debug+Release.
- **Pendente:** validação física com Kinect — `pointcloud3d` deve mostrar RGB real (antes fallback cinza) e `pointcloud3d-ir` a rampa termal.
- **WIP do `[IA-codex]` consolidado (2026-12-26, autorizado):** os 15 arquivos docs/tools/tests não commitados foram revisados e commitados por `[IA-devin]` — paths `net9`→`net10` em scripts/testes, CI com runtime 10.0.x, README raiz, ROADMAP cronológico, ADR point cloud, projeto `kinect-check` com campos schema v29. Working tree de código limpo; pendentes restantes são só gates físicos.

### Consolidação do WIP `[IA-codex]` net10/docs + README/AGENTS (`[IA-devin]`, 2026-12-26)

- **Pedido:** "atualizar README fazer commit e push" → "autorizo terminar tudo o de os arquivos WIP … concluir e fazer verificação visual".
- **README:** status 423→**433** testes; 4 bullets novos em "Novidades recentes" (nuvem webcam/NDI `598fd05`+`27b9c27`, arbitragem `64c590c`, sweep smoothstep+renome `87edf29`, warn input_device `08f42d6`); Fase 18 → "Software + Kinect físico validados". AGENTS.md: contagem de testes → 433.
- **WIP `[IA-codex]` revisado e commitado:** `DECISIONS.md` (ADR point cloud estruturada), `ROADMAP.md` (reordenação cronológica + status Fases 1–3), `KinectBridge/README.md` (**corrigida linha obsoleta**: `pointcloud3d-ir` agora usa luminância IR real desde `1819512`), `MediaPathPortabilityTests.cs` + 5 scripts `.ps1`/`.bat` com paths `net9.0`→`net10.0-windows10.0.22621`, `ci.yml` runtime `9.0.x`→`10.0.x`, README raiz reescrito, `tools/phase2-project-tests.ps1`/`smoke-phase1.ps1`, `vj-test.bat`, `kinect-check.vjs0le.json` (campos novos schema v29 salvos pelo app: `transform_scale_x/y`, `transform_rotation`, `layer_fx_resolution_scale`).
- **Verificação:** suíte **433/433** Release já verde sobre este working tree (última execução pós-sweep); mudanças desde então só docs/teste-string. CHANGELOG com entrada de consolidação.
- **Pendente:** verificação visual ao vivo pelo usuário (app Release em execução).

### Diagnóstico cirúrgico e organização do roteiro (2026-12-26)

- **Estado verificado:** HEAD `fb1711a` (`main` = `origin/main`), working tree limpo; `KinectBridge/build.bat` compilado; build Debug 0 avisos/0 erros; build Release + suíte **423/423**; `git diff --check` limpo. Nenhum arquivo de runtime ou projeto do artista alterado (`Vj_S0le_0/projects/kinect-check.vjs0le.json` intacto).
- **Point cloud 3D estruturada (commit `1498374`):** grade fixa 320×240 + `pointBuf` reutilizado, wire/mesh `GL_LINES` por adjacência com corte em salto de profundidade `0,08 m`, sprites `GL_POINTS` por cima, auto-órbita y/p para parallax, RGB real com sombreamento leve (`mid=9`), modos 10/11 e joints como marcadores. Validado com Kinect 1473 real (Kinect Remold, HVCI ligado): `kinect:pointcloud3d` e `kinect:pointcloud3d-depth` streamaram dados; capturas estáticas em `D:\Kinect\capturas\pointcloud3d_0*.png`. Falta medição quantitativa de FPS/latência e parallax ao vivo.
- **Organização documental:** seções 2026-12-25 do fim do `ROADMAP.md` movidas para o topo em ordem cronológica; itens concluídos com sensor físico atualizados; `CHANGELOG.md` com cabeçalho restaurado e blocos 2026-12-25 consolidados em `[Unreleased]`; ADR e referentes de malha/órbita registrados em `DECISIONS.md` e `REFERENCES.md`. Relatório: `D:\Users\sole8\Documents\Default Project\Relatorios\Diagnostico_Cirurgico_Vj_S0le_0_2026-12-26.md`.
- **Fora do repositório (host, verificado em 2026-12-26 08:02):** o Erro 28 do DSP (`INTELAUDIO\DSP_CTLR_DEV_43C8...DEV_0222`) **foi resolvido pelo reboot das 08:01:20**, que ativou o pacote Acer já instalado em 21/12: `Intel High Definition DSP` OK (`10.29.0.5152`, `oem128.inf`, `IntcOED`), `Realtek(R) Audio` OK (`6.0.9292.1`, `oem113.inf`, `IntcAzAudAddService`), `IntcAudioBus` OK (`10.29.0.5152`, `oem136.inf`), endpoints `Alto-falantes`/`Grupo de microfones (Realtek(R) Audio)` OK, **0 dispositivos PnP em erro**. Studio 24c (`5.50.0.25248`, `oem103.inf`), NVIDIA HDMI e NDI Webcam Audio intactos; Kinect USB Audio apenas desconectado (`Present=False`, sem erro). Nenhuma ação de driver executada nesta sessão (somente leitura, sem elevação). **Atenção:** `HKLM\...\HypervisorEnforcedCodeIntegrity\Enabled = 0` neste boot (`VBS=2`, `SecurityServicesRunning={0}`), diferente do "HVCI ligado" das validações de 22–25/12 — não alterado; decidir reativação em momento controlado, nunca no dia de show.
- **Regra de ouro:** não encerrar processos do usuário sem pedido; não mexer em drivers, OneDrive nem programas em `C:`; sem commit/push sem solicitação explícita.

### Studio 24c / áudio reativo (2026-12-25)

- Enumeração real: 7 entradas MME; Studio físico `Mic/Inst/Line In 1/2 (3- Studio…` tinha `caps_channels=2`. MME antes abria mono; MME e WASAPI shared foram reproduzidos com entrada aberta. Correção: interfaces com 2+ canais tentam estéreo primeiro e downmix L+R; smoke real MME passou em `48 kHz ch=2` e recebeu 722 buffers.
- UI agora tem toggle `LIGAR/DESLIGAR (A)`, botão de entrada, estado explícito backend/device/rate/canais/erro, refresh de dispositivos no overlay e item de toggle em Dispositivos. Seleção equivalente é reaplicada após mudar backend (MME truncava o nome físico); entrada sem correspondência fica marcada indisponível.
- A volta a funcionar quando um ComboBox fechado conserva o foco; texto digitado e dropdown aberto continuam protegidos. Estado visual é sincronizado no boot e na ação de toggle/seleção, não depende de aguardar o timer de baixa prioridade.
- Release compile + suite: 423/423 e `git diff --check` sem erros. A captura anterior detectou a divergência “AUDIO on” no status global contra `LIGAR (A)` no painel; o sync de boot foi então acrescentado e coberto por teste.
- A tentativa de screenshot final após essa correção foi interrompida pelo Escape físico e não houve nova chamada de Computer Use. Gate restante: confirmar a label ON no monitor da interface e testar níveis com sinal controlado em Input 1 e Input 2; a captura observada teve RMS/onsets, mas a fonte individual por jack não foi isolada.

### Auditoria geral, runtime e interface (2026-12-25)

- Migrados app e testes para `net10.0-windows10.0.22621`; NAudio 3.4.0, System.IO.Ports 10.0.16 e tooling de teste atualizado. O inventário de pacote ficou alinhado com os csproj; System.Drawing.Common redundante removido após NU1510. `System.IO.Ports 11.0.1` aparece como mais recente no feed, mas foi mantido 10.0.16 para alinhar com runtime LTS net10.
- Corrigidos conflitos entre os tipos WPF e WinForms `MenuItem`/`ContextMenu` introduzidos pelo retarget, com aliases explícitos nos três partials que usam esses controles.
- Release e Debug compilam sem avisos/erros; Release 423/423 testes. Smoke agregado Release (projeto roundtrip, autosave, gravação, mídia/vídeo, output, cenas, mapping, shader/generativo/cinema/videoart, áudio/MIDI/tracking) encerrou com código 0, heartbeat saudável, projeto salvo e shutdown limpo. Scan NuGet sem vulnerabilidades reportadas.
- Validação visual no binário net10: janela abriu; preview/programa, menus, transições, efeitos, inspector em CAMADAS e status visíveis. Cena inicial vazia e saída sem destino aparecem como estados neutros; leitura de texto pequeno e alcance de sliders no rodapé precisam ser avaliados no monitor/DPI de palco. Nenhuma alteração visual foi inferida sem esse gate.
- O próximo passo técnico é validar instalação limpa/publicação portátil e drivers no computador de palco; depois medir legibilidade a distância e operar os botões com hardware real. Não declarar compatibilidade física de Kinect, ASIO, NDI ou DMX apenas com smoke sintético.

### Continuidade — Fase 3 (2026-12-25)

- Fases 1 e 2 do bloco “Grade Layers × Colunas” concluídas no software; o bloco antigo do ROADMAP foi consolidado para remover status conflitante.
- Fase 3 adiciona indicador de mídia ausente/falha ao abrir na lista e matriz da cena em audição, com refresh por mudança de estado (pulso UI 1 s). Testes de isolamento de mapping/layer/output adicionados.
- Verificação: testes Release 417/417; build Debug em saída separada 0 avisos/0 erros (a janela já aberta bloqueia o binário Debug padrão).
- Fechamento: implementação Fase 3 e regressões concluídas. Inspeção de janela foi tentada, mas a captura devolveu a janela Codex, não a do VJ; não considerar isso aprovação visual.
- Gate restante: validar contraste/DPI/distância no monitor de palco; depois decidir snap/atalhos e revisar extração de UI.
- Não fazer commit/push sem solicitação explícita. O app aberto pode bloquear o apphost Debug; não encerrar o processo sem pedido. Para compilar, tentar `dotnet build ... -p:UseAppHost=false` se houver lock.

### Continuidade — smoke de exceção do ModuleManager (2026-12-25)

- Fase 3 commitada e enviada em `12130d4` (`[IA-codex] Fecha implementação da Fase 3`).
- Fechado o próximo item de software já previsto no ROADMAP: smoke Release com falha simulada em `Render.Update`, uma linha `[FAIL]`, `render_health=Degraded`, exit 0 e `shutdown clean`; contrato cobre `FaultSummary` no status global.
- Suíte Release no fechamento da Fase 3: 418/418 (histórico; suíte atual 423/423, ver sessão Studio 24c acima). A captura disponível naquele momento apontou para o Codex.
- O ROADMAP não define uma Fase 4 para a iniciativa de transformação/UI. Próxima fase de produto precisa ser escolhida a partir do backlog existente, sem inferir escopo.

| Campo | Valor |
|-------|-------|
| **Data/Sessao** | Histórico de 2026-12-22 (Hand Tracking; a contagem de testes abaixo é histórica, consulte a seção Auditoria geral acima para o estado atual). |
| **Fase Atual** | Diagnóstico consolidado em `DIAGNOSTICO_2026-12-18.md`. Software com fases 0-22 mapeadas (FX/Shaders por camada = Fase 23 ✅ implementada); pendências P0 (gates físicos) e P1/P2 (código/estrutura). Fila estrutural P1 **completa** (RenderModule/MainWindow/Project*). P1-5/P1-6 parcial dependem de hardware; P1-4 WASAPI implementado — decisão de default aguarda checklist em show. |
| **Branch/Commits locais** | `main`; últimos `[IA-devin]`: `f64cc63` (Kinect replug), `874d7d7` (atalhos), `e5dfaf7` (heartbeat), `d408e1d`, `79a4656`, `38f423b`, `cdf3158`, `db514df`, `1c963de`, `1572584`, `8a160f7`. Confirme com `git log` antes de continuar. |
| **Status** | Build .NET 10 Release/Debug 0 avisos/0 erros; suíte Release **423/423**. Use `git status` para alterações vivas. Seções abaixo são histórico por data. |

### Sugestões

- **Compile do gerador em thread de compilação (2026-12-29, `[IA-devin]`, proposta não feita):** o `GenerativeModule` compila o shader sincronamente na render thread (`EnsureGenerativeProgram` em `DrawGenerative`), e o primeiro compile a frio do poporo custou ~3,1–5,9 s (a quente ~96 ms). Compilar num worker com `GL context` compartilhado (ou pré-compilar o modo persistido no startup antes de abrir o Program Out) elimina o hitch ao selecionar `G` em cena ao vivo; medir antes com sonda de `render_ms_max`.
- **Limite de passos do KIFS/Droste por `u_detail` (2026-12-29, `[IA-devin]`, proposta não feita):** hoje o custo é fixo (3 dobras, 5 níveis Droste mascarados por `u_detail`); em GPU fraca poderia pular as iterações com `if (fk > 0.55+u_detail*1.15) break;` dinâmico — só vale se a sonda mostrar `gen-fx` acima de ~3 ms em 1080p.
- **Espectro em textura 1D (2026-12-29, `[IA-devin]`, proposta não feita):** se algum dia 64 `glUniform1` por frame (`u_audio_spectrum`/`u_audio_peaks`) pesarem em GPU fraca, publicar o espectro numa textura 1D (upload de 32+32 floats) e amostrar com `texture2D`; hoje o `shader-fx` do `audio-spectrum.fs` (2,9 ms) está em paridade com o `plasma.fs` (3,2 ms), então não vale o estado/pipeline extra.
- **Teto de ~25 fps no smoke de Tela Cheia (2026-12-29, `[IA-devin]`, proposta não feita):** nesta sessão o smoke `--program-out --out-screen=1` com 55 s mostrou `tick_ms 39–57` e `[PERF] frames 168–255/10s` tanto no `audio-spectrum.fs` quanto no baseline `plasma.fs`, com `cap-prog` ~12,5 ms/frame e `content` ~4,5 ms — investigar separadamente se `cap-prog` (captura do ProgramOut para preview) e o display secundário DISPLAY5 estão segurando o loop a 1 frame/2 vblanks.
- **Webcam HD em pouca luz (2026-12-28, `[IA-devin]`):** a HD User Facing em auto-exposição cai para ~15,5fps no escuro (64ms) e não expõe `ExposureControl`/`IsoSpeedControl`; forçar manual (-5) dobra o fps mas deixa a imagem quase preta (meanY 10,9). Se o artista precisar de 30fps no escuro, avaliar uma opção explícita na UI/projeto ("priorizar fps × brilho") ou iluminação melhor; além disso, logar a taxa de captura da webcam (fps de `FrameArrived`) no `--smoke-webcam` ajuda a separar limite da fonte × fluidez de apresentação.
- Validar a Studio 24c com sinal real em Input 1 e Input 2 (ambos devem mexer RMS/LOW/MID/HIGH no modo `ch2 · mix L+R`); medir WASAPI shared e MME após troca USB/reboot. Se houver cancelamento por fase, adicionar seleção de canal L/R/mix ao projeto e à UI.
- Para hotkeys de palco, manter foco da janela principal claro e considerar opção para configurar uma tecla alternativa ao A; não registrar hook global sem avaliar conflito com DAW/atalhos do sistema.

- Medir FPS, latência e alinhamento RGB↔depth do point cloud 3D estruturado com Kinect 1473 físico (pessoa em movimento, ~20 s de aquecimento), comparar A/B com `pointcloud-color` (2.5D) e confirmar que a auto-órbita dá leitura de volume sem custo perceptível; só considerar VBO streaming com perfil OpenGL próprio.
- Repetir validação visual de `kinect:pointcloud3d-test`, `kinect:pointcloud3d` e `kinect:pointcloud3d-ir` na build atual; corrigir o modo 11 para usar de fato a textura IR (hoje `getInfraredFrame` é chamado, mas a cor cai no caminho monocromático por distância).
- **Performance residual (2026-12-26, `[IA-devin]`):** após o present próprio + program-out off-thread, o teto medido é ~20-30 ticks/s com program-out 1080p ativo e ~25-31fps sem ele — o gargalo restante é o pipeline WPF/CPU de imaging (WriteableBitmap→textura→DWM), não o GL. Próximos saltos exigem interop GPU real (DXGI share / D3DImage / segundo contexto GL com `wglShareLists`) — hoje SharpGL.WPF não expõe nada disso. Alternativas cirúrgicas pendentes: (a) capturar o buffer `composition` do `MonitorFramesReady` só quando um consumidor existir (hoje é lido por ninguém — ~metade do custo `cap-mon` é desperdiçada); (b) avaliar feed program-out a 24fps se o console ainda pesar em máquinas mais fracas; (c) `VJ_PRESENT_MS` env override já permite A/B do present do preview sem rebuild.

### 2026-12-23 (noite) — `[IA-devin]` Áudio mudo: default do Windows virou loopback virtual

- **Sintoma:** shaders pararam de reagir ao som; log `rms≈0.01 onsets=0` por horas.
- **Causa raiz:** `input_device=""` no projeto = "padrão do Windows"; o Windows re-resolveu o default de captura para `Virtual 1/2 (3- Studio 24c)` (loopback DAW, sem a guitarra). Não é bug de captura — é drift de device default.
- **Fix:** projeto `kinect-check` com `input_device="Mic/Inst/Line In 1/2"` (verificado ao vivo: `rms=0.208 onsets=2 bpm=142`); warn único em `AudioModule` quando spec vazio resolve para nome com "virtual".
- **Lição:** nunca deixar `input_device` vazio em projeto de performance — o default do Windows muda silenciosamente com drivers/re-enumeração.
- **Verificação:** build Debug+Release 0/0, suíte **411/411**.

### 2026-12-23 — `[IA-devin]` Modo `precolombian` → rã botânica Moche + chakana dissolvente

- **Pedido:** trocar o shader do modo `G` pré-colombiano por uma **rã** em estilo pré-colombiano (referência Instagram — login wall; pesquisa substituta em acervos: British Museum Am1920,0212.3, The Met 316720, McClelland AI 10:30-42), paleta melhorada, chakana "misturada com equilíbrio e elegância para se dissolver com a rã".
- **Implementação:** `PrecolombianSource` reescrito em `GenerativeModule.cs` — SDF `frogDist` (sapo botânico: corpo elíptico + olhos + coxas + pés via `smin`, `breath` por MID/beat/kinect), chakana atrás/maior com oclusão+erosão fbm (dissolve na silhueta), iconografia Moche (pintas, bandas, crista em degraus, boca estriada, glint no HI), paleta `andean()`+jade, serpent→fundo. Labels → "Rã Andina" (id `precolombian` e aliases intactos).
- **Verificação:** Debug+Release 0/0, suíte **411/411**, smoke `--smoke-generative` → `compile ok mode=precolombian`, probe `nonblack=100% lit=2294/2304`. ADR em DECISIONS.md; fontes em REFERENCES.md.
- **Pendente:** validação estética do artista ao vivo (densidade das pintas/bandas, tamanho da chakana, quanto o dissolve aparece).
- **Revisão do artista (mesmo dia):** "não gostei da cor — violeta, e o shader quase não reage ao som". Corpo agora é **degrade violeta `vec3(0.34,0.08,0.58)` → verde flúor `vec3(0.38,1.00,0.16)`** com eixo animado por LOW/HIGH/MID; reatividade amplificada (breath mais profundo, glow +onset, boca mais rápida, glint/dissolve mais responsivos). Smoke re-rodado: compile ok, 99% lit.

### 2026-12-23 — `[IA-devin]` Piano por câmera fora do bloco de status

- **Pedido:** continuar a organização coerente da interface (auditoria do chrome/inspector após menus e abas).
- **Achado:** `PianoSectionExp` — fonte de input câmera→notas — estava dentro do `// STATUS DO SISTEMA`, entre `MidiText` e `AudioText`; o bloco de "status" continha um painel de controle.
- **Mudança:** expander movido para `Border` próprio em `Grid.Row=2` do inspector (sempre visível, fora das abas — é ferramenta de performance); status ficou só com TextBlocks de módulo. XAML-only, zero mudança de comportamento.
- **Verificação:** build Debug+Release 0/0, suíte **411/411** (+1 `InspectorTabContractTests`).

### 2026-12-23 — `[IA-devin]` EQ de monitor → ganho visual de banda (LOW/MID/HI)

- **Pedido:** sliders LOW/MID/HI da aba SAÍDA coloriam o áudio já ecualizado na mesa/interface — deviam afetar só os visuais; shaders "não reagiam à guitarra".
- **Decisão (pesquisa em REFERENCES.md — Resolume separa FFT gain da saída; fórum registra a queixa idêntica):** `AudioOutputDevice` perdeu os biquads RBJ (saída = resample+volume, bit-transparent); settings `audio.eq_*_db` → `audio.band_*_db`; `AudioModule` aplica `DbToGain(dB)` sobre `_bands` após `CalibrationTrim`; sliders movidos p/ "AUDIO REATIVO" como GAIN LOW/MID/HI.
- **Guitarra:** fundamental ~80-400 Hz cai em LOW/MID, atenuadas pelo CalibrationTrim (0.12×/0.48×) — GAIN LOW/MID positivo compensa sem tocar o áudio.
- **Verificação:** build Debug+Release 0/0, suíte **390/390** Debug (+6 testes). Pendente: validação visual do usuário.
- **Coexistência (histórico):** nesta data `[IA-codex]` tinha WIP **não commitado** em `KinectBridge/main.cpp`, `RenderModule.PointCloud.cs`, `KinectPointCloudContractTests.cs` (rework grade fixa + mesh + modo 11); esse WIP foi commitado em `1498374` (2026-12-25) e o commit `[IA-devin]` incluiu só os arquivos de áudio/UI.

### 2026-12-22 — `[IA-codex]` Otimização point cloud Kinect

- **Mudanças:** coordenadas color por frame via Kinect SDK (fallback pixel), registros em buffer pré-alocado, sem cópia C# do pacote exato e leitura atômica buffer+contagem pelo renderer.
- **Verificação:** `KinectBridge/build.bat` compilou; suíte Release 382/382. Tentativa de abrir stream real retornou `NuiInitialize 0x83010014`. A janela do app abriu e renderizou a cena ativa (~30 FPS), mas não continha o point cloud e não vale como gate visual do Kinect.
- **WIP preservado:** `Vj_S0le_0/projects/kinect-check.vjs0le.json` continua sem alteração.

### 2026-12-22 — `[IA-codex]` Diagnóstico e modo de validação do point cloud

- **Achado:** o host não consegue iniciar o SDK Kinect (`NuiInitialize 0x83010014`); o painel declarava “ao vivo” antes do primeiro frame e a cena ficava preta sem diagnóstico.
- **Mudança:** status do painel agora acompanha a fonte e reporta falha/contagem. URI de teste `kinect:pointcloud3d-test` gera um busto 3D XYZ pelo mesmo renderer `GL_POINTS`; não é fallback do Kinect real.
- **Gate:** compilar, testar e abrir `--kinect pointcloud3d-test` no app para validar visualmente o pipeline GPU. A validação com profundidade/cor física continua pendente de sensor conectado.
- **Referentes:** TouchDesigner pointRender/depthProjection e OpenKinect DepthThreshold registrados em `REFERENCES.md`; ADR atualizado.

### 2026-12-20 — `[IA-devin]` Hand tracking 640×480 + esfera maior + sonda

- **Pedido:** "esfera maior + só reconhece uma mão + sonda enquanto eu mecho a mão".
- **Causa da 2ª mão perdida:** frames forwarding 320×240 — MediaPipe palm detection em ~192×192 não resolve mão menor/distante; `min_tracking=0.5` descartava a presença menor da 2ª mão.
- **Fix:** `HandFwW/H`→640×480 + mmap **versionado** `Local\VjSoleHandFrames_640x480` (app e sidecar — sem versionar, `CreateOrOpen` abriria objeto stale 320×240 → WinError 5, incidente já vivido); `min_tracking`→0.4; orbe raio 0.034→0.052 nos 11 `.fs`; sidecar ganhou log `hands=N [labels]` a cada ~2 s (sonda permanente, throttled).
- **Verificado:** detecção real confirmada na sonda (`hands=1 ['Left']`); frames 640×480 fluindo (std~52, delta~9); suíte 334/334 Release.
- **Pendente:** usuário confirmar `hands=2` com as duas mãos e validar visual do orbe maior.

### 2026-12-20 — `[IA-devin]` Fix sidecar: crash no 1º frame com mão

- **Sintoma:** "não acontece nada" nos finger modes — investigação mostrou **nenhum processo python rodando**; ao subir o sidecar ele crashava em `hand_lm.landmark`.
- **Causa:** mediapipe 0.10.35 retorna `hand_landmarks` como `List[List[NormalizedLandmark]]` — cada `hand_lm` já É a lista de 21 pontos (dataclass com `.x/.y/.z`), sem `.landmark`. O código foi escrito para a API protobuf antiga.
- **Fix:** iterar `hand_lm` direto + `handedness` por índice tolerando lista mais curta (mesma correção da 24.6, que o revert tinha desfeito).
- **Verificado:** sidecar estável, mmap seq avançando, OSC tx ok. Pendente: validação visual dos 3 finger modes com mão real.

### 2026-12-20 — `[IA-devin]` FASE 24.8: finger modes glow/orbe/portal

- **Pedido:** "implementar a opção de HandTracking com as esferas e não retângulos" — desta vez opt-in (o usuário escolheu "as duas como opções" e "só shaders .fs" após clarificação).
- **Estado base:** os `.fs` tinham só o glow radial da Fase 24 (bloco idêntico nos 11 — verificado por md5); generativo nunca teve `u_finger_*`.
- **Implementação:** `TrackingSettings.FingerMode` ("glow"/"orb"/"portal", default glow) + sanitize whitelist + combo DEDOS no painel TRACKING + `u_finger_mode` (0/1/2) em `DrawShader`. GLSL: mesmo bloco substituído nos 11 `.fs` via script — modo 0 pixel-idêntico ao anterior; modo 1 orbe (disco+ladrilho AA `fwidth`, raio `0.034-0.013*pinch`, ESQ ciano/DIR âmbar); modo 2 portal (`col = mix(col, texture2D(u_video,fc), 1-max(mL,mR))` — feed vivo fora das esferas, shader dentro; `u_video_on<=0.5` → cai para orbe). `depth-fog.fs` ganhou `u_video`/`u_video_on`/`u_finger_mode` — único sem feed; binding automático ao declarar.
- **Decisões:** portal usa `u_video` (mesmo feed da fusão `u_cam_on`, letterboxed p/ tela) em vez de snapshot dedicado `u_finger_video` — zero FBO novo, coerente com o pipeline existente; câmera HD User Facing aparece quando é a layer de mídia ativa. Pinch = "controle fechado" (raio menor) — convenção MediaPipe/TouchDesigner.
- **Verificado:** `compile ok` ×11 no hardware (loop `--shader <nome>`), suíte **334/334** Debug+Release, build 0/0.
- **Testes:** `FingerModeContractTests` (3: uniforms+3 ramos em todo .fs, registro/escrita no RenderModule, default glow) + `Load_SanitizesTrackingFingerMode`.
- **Pendente:** validação visual — glow/orbe/portal com `hand: osc` + câmera; se o portal mostrar layer errada (não-câmera), avaliar snapshot dedicado.

### 2026-12-20 — `[IA-devin]` GEOMETRY: anti-aliasing por footprint de pixel

- **Queixa:** "não deveria pixelar aos shaders quando mexo com a escala — verificar o SHAIDER GEOMETRY e aprimorar coerentemente para não se pixelar; aprimorar escala, detalhe e simetria".
- **Causa:** larguras de traço fixas em unidades de mundo (`ringW`, `edgeW`, anel de batida, pulso kinect, grade) + `step`/`gfbm` cru — com `u_scale` alto cada traço cai abaixo de ~1px de tela → ruído sub-pixel (aliasing de SDF/line rendering).
- **Fix (só `GeometrySource`):** `gfbmBand` (FBM limitado por banda — técnica iq: octavas com feature < ~1px são atenuadas via `smoothstep` sobre `fwidth`, soma normalizada); `fpx = fwidth(p0.x)+fwidth(p0.y)` = pegada de pixel/unidade — pisos `max(largura, fpx*1.5)` em anéis Metatron (`fpxF=fpx/fs` no espaço do padrão), tesseract (`ew`), anel de batida e pulso kinect (`fwidth(dist)*0.75`); horizonte `step`→`smoothstep` ~1px; grade usa `fwidth(gridD)*0.75` (frequência explode com z→0). Larguras que já compensavam `u_scale`/`u_detail` preservadas — pisos só atuam abaixo do pixel.
- **Refs:** iq band-limiting (`iquilezles.org/.../bandlimiting`), pkh.me SDF AA (`blog.pkh.me/p/44`), redblobgames msdf fwidth — em REFERENCES.md. ADR em DECISIONS.md.
- **Pegadinha:** comentário GLSL dentro de const `@"..."` C# **não pode ter aspas literais** (`"pixelado"` quebrou o build com CS1022 em cadeia — corrigido removendo as aspas).
- **Verificado:** smoke generativo 9/9 `compile ok` + probe geometry `nonblack=100% lit=2304/2304`; `GeometryAntiAliasingContractTests` (3); suíte **330/330** Debug+Release, build 0/0.
- **Pendente:** validação visual — subir SCALE no geometry e confirmar traços suaves (sem serrilhar) em vez de pixelados.

### 2026-12-20 — `[IA-devin]` Câmera OFF → imagem congelada (fix 3 camadas)

- **Queixa:** "função de ligar/desligar câmera — quando desligo fica a imagem da HD User Facing congelada". `CameraOff_Click` já removia layers + `Release`→`Close()`, mas o frame sobrevivia em 3 pontos.
- **Causa:** (1) `WebcamMediaSource.Close()`/`KinectMediaSource.Close()` não zeravam `_latest`/`_newFrame`/`_w`/`_h` (NDI já fazia certo); (2) `DrawLayer` compunha textura cacheada por `src.Id` sem checar `State`; (3) `_genVideoSrc` nunca invalidado → snapshot `u_video` + `u_cam_on` congelados.
- **Fix:** `Close()` das 2 sources zera buffer/dims; `DrawLayer` e `EnsureGenVideoFrame` ignoram `MediaSourceState.Unloaded` (snapshot limpa `_genVideoSrc` → uniforms neutros). `Faulted`/`Ended` preservados (retry e hold-last-frame intencionais).
- **Refs:** OBS #6692/#11881, DistroAV #1330, vMix — fonte OFF = preto/nada, nunca frame velho (REFERENCES.md).
- **Verificado:** `MediaSourceCloseContractTests` (4), suíte **327/327** Debug+Release, build 0/0.
- **Pendente:** validação visual — OFF deve sumir com a imagem (shader/generativo voltam a `u_video_on=0`).

### 2026-12-20 — `[IA-devin]` "GENERATIVE não funciona" = layering, não render

- **Queixa:** "os shaiders de GENERATIVE não funcionam". Prova empírica (não chute): smoke generativo 9/9 modos `nonblack≈100%` + **screenshot da janela** (`tools/cap_screen.ps1` novo — captura rect via user32 + grade de pixels via PIL) mostrou o mode noise renderizando verde com shader off, e **zero generativo** com `chakana.fs` ligado.
- **Causa raiz:** `DrawProgramEffects` desenha generativo → shader `.fs`; o shader escreve quad **opaco sem GL_BLEND** → generativo nunca visível com ambos `enabled`. Estado do projeto do usuário era exatamente esse (`shader.enabled=true`). Os toggles eram independentes — ligar G "funcionava" mas não mudava nada na tela.
- **Fix:** exclusividade explícita — `Action? DisableExclusivePeer` em `GenerativeModule`/`ShaderModule`, wired em `MainWindow` (~linha 2205): qualquer enable (SetEnabled/SelectMode/Activate/forceEnable) desliga o peer. `DrawProgramEffects` agora pula o passe generativo quando shader ativo (mesmos pixels, menos GPU) + `_genLastTime=-1` evita `u_delta` gigante na retomada. `ToggleVideoOnly` restaura só o shader se ambos estavam ligados (era o único visível — restauração pixel-exata).
- **Cobertura:** menu Efeitos, teclas G/S (Cycle→SelectMode/Activate), botões de modo, cues `generative.mode`, `--generative`/`--shader`, forceEnable dos smokes — todos passam pelos métodos instrumentados.
- **Pegadinhas:** (1) `SelectMode` tem early-return com mesmo modo — peer-kill fica ANTES dele p/ re-seleção explícita também resolver; (2) `ShaderModule.SetEnabled` não tem early-return — peer-kill só dispara em `enabled==true`, sem recursão; (3) faders FX leem `GenerativeSettings` sem depender de `Enabled` — seguem dirigindo o shader ativo.
- **Verificado:** `FxExclusivityTests` (4 novos), suíte **323/323** Debug+Release, build 0/0.
- **Pendente:** validação visual do usuário (ligar G com shader ativo deve mostrar generativo E desligar o shader automaticamente — status bar reflete).

### 2026-12-20 — `[IA-devin]` FASE 24: HAND TRACKING via OSC + MediaPipe

- **Pedido:** "implementar handtracking para ligar/desligar aproveitando shaders e HD User Facing, depois Kinect; avisar quando ligar Kinect; reativo com som; sem estragar o validado". Referente: vídeo nicholaspjm "Finger Tracking TouchDesigner VFX" (MediaPipe 21 landmarks → VFX).
- **Arquitetura (ADR em DECISIONS.md):** sidecar Python `tools/handtrack/hand_track_osc.py` (MediaPipe Hands + OpenCV + python-osc) abre a câmera e envia `/vj/hand/lm` → listener OSC `:9001` do app. **Zero dependência nativa no app** — nada de MediaPipe.NET/ONNX; isolamento total do render (regra vídeo×luz preservada: OSC já é canal de sinais).
- **Contrato OSC:** 87 floats — `nHands, hasL, hasR` + bloco ESQ 21×(x,y) + bloco DIR. Parse/matemática em `Tracking/HandLandmarkCore.cs` (puro, testado). y sai invertido p/ espaço GL.
- **Sinais:** `TrackingModule.UpdateFromHandOsc` deriva presence/motion/cx/cy/handL(open=1-pinch)/handR/blobs(dedos estendidos 0–8) → **mesmos `u_tracking_*`** → reatividade imediata em TODOS os shaders e modos generativos sem edição de GLSL. Stale >750 ms → decai p/ neutro.
- **Dedos:** uniforms novos `u_finger_l_on/r_on/lx/ly/rx/ry/pinch_l/pinch_r` no `DrawShader`; bloco glow injetado nos 11 `.fs` (ESQ ciano, DIR âmbar, `smoothstep` radial com correção de aspect, pinch intensifica). `isf-gradient.isf` fora (pipeline ISF separada).
- **UI:** combo TRACKING ganhou `hand: osc`; selecionar a fonte **liga o módulo OSC automaticamente** (listener só sobe com `Osc.Enabled`). Toggle ON/OFF existente controla tudo.
- **Sidecar:** `--source app` (DEFAULT — lê frames do mmap, app segue dono da câmera) ou `--source camera --camera N` (standalone, conflita se app usar a mesma cam); `--mirror`; envia pacote zero ao sair. **Deps:** `pip install -r tools/handtrack/requirements.txt` (mediapipe 0.10.35 Tasks API — `mp.solutions` NÃO existe mais, usar `mediapipe.tasks.python.vision.HandLandmarker`; modelo `.task` em `%LOCALAPPDATA%\VjSole0\` porque TFLite não abre path com acento).
- **v1.1 — frame forwarding (conflito de câmera resolvido):** a webcam é exclusiva UVC — sidecar abrindo-a impedia o app de usar a mesma para layer/tracking. Agora o **app publica frames** no `MemoryMappedFile Local\VjSoleHandFrames` (header 16B `HSF1`+w+h+seq, payload BGR 320×240 a 30 Hz via `UpdateHandFrameForward` em `TrackingModule`, reutilizando `ResolveWebcamUri`/`_media.Resolve` — mesma fonte das layers, zero abertura dupla). Python `--source app` lê o mmap. **Bug de regex meu:** `re.sub(r'...(")...(")', r'\1hand_osc\2')` com 3 grupos corrompeu JSONs de projeto (`"hand_oscwebcam_motion` sem aspas) — sempre validar com `json.load` após patch em lote.
- **Pegadinha resolvida:** `List<object>.AddRange(float[])` não covaria — args chegavam com layout errado nos testes; `foreach Add` explícito. E `ProjectStore.Sanitize` tem whitelist de `tracking.source` — fonte nova precisa ser adicionada lá (foi: `hand_osc`).
- **Verificado:** build Debug+Release 0/0, suíte **318/318** (6 novos `HandLandmarkCoreTests`), `compile ok` ×11 `.fs` no hardware.
- **Pendente:** validação visual real (HD User Facing primeiro — dizer ao usuário qual `--camera N` usar; a câmera do sidecar é exclusiva, não pode ser a mesma layer de vídeo se o app também a abrir); gestos dedicados; isf-gradient; botão UI p/ lançar sidecar.

### 2026-12-20 — `[IA-devin]` FADERS GLOBAIS: ajustes do efeito valem p/ shaders tb

- **Auditoria pedida:** "verificar si os faders funcionam coerentemente com todos os shaders" → **não funcionavam**: sliders escrevem `GenerativeSettings` e só viravam uniforms no passe generativo; `.fs` nunca recebia `u_scale`/`u_detail`/etc.
- **Fix em 2 camadas:** (1) `DrawShader` agora aplica SPEED/SEED/REACT via `u_time`/`u_delta`/`react` (universal, zero GLSL) e passa `u_scale`/`u_symmetry`/`u_color`/`u_detail`; (2) bloco GLSL injetado nos 12 shaders: `fxKaleido`+`fxHue`, SCALE=zoom nas coords centradas, SYMMETRY=fold, COLOR=matiz, DETAIL=contraste. `depth-fog` só COLOR/DETAIL (uv=depth texture).
- **Generativo:** particles/pointcloud ganharam `kaleido` (SYMMETRY era morto neles). Fader Rastro `IsEnabled=false` fora de `feedback`.
- **UI:** `GenParamsBox` visível com generativo OU shader ativo.
- **Pegadinha:** `u_scale` do fader ≠ `u_audio_scale` (banda MID) — namespaces distintos, sem conflito. ISF recebe `u_*` custom normalmente (body vai verbatim p/ GLSL); `TIME` já recebe o `u_time` escalado.
- **Verificado:** compile ok ×12 + ×9 no hardware, suíte 312/312.

### 2026-12-20 — `[IA-devin]` CHAKANA v3.1: rana reconhecível

- **Feedback:** "a rana não parece rana". Causa: olhos (y=0.30, r=0.135) ficavam DENTRO da silhueta do corpo (topo ~0.44) — sem domos salientes a figura lia como blob.
- **Redesenho `frogSDF`:** torso largo (0.44×0.40), olhos-domos em (±0.185, 0.405) r=0.15 saltando acima da cabeça, focinho, braços rotacionados, coxas/pés mais abertos, boca 0.34. Referências: frog SDFs Jake Lem / ESSLab / shadertoy.
- **Verificado:** `compile ok chakana.fs`; atenção: fps ~21 no app aberto (antes ~29) — se incomodar, otimizar SDF (smin/culling por mS).

### 2026-12-20 — `[IA-devin]` CHAKANA v3: degraus reais + Pachas sonoras + olho Tiwanaku

- **Pedido:** "aprimorar só o shader CHAKANA". Pesquisa (regra de ouro): paper RIMCI 2025 (construção: 5 quadrados em cruz + quadrado dos pontos médios + círculo circunscrito, 20 ângulos retos), seiyaku.com (3 degraus = Hanan/Kay/Ukhu Pacha, 12 pontos, furo central = olho de deus), Wikipedia (qirus Tiwanaku com olho central), fotw (contorno zigzag de 12 segmentos).
- **Implementado em `ShaderLibrary/chakana.fs` (só .fs, sem rebuild de código):**
  - `chakanaSDF`: cada nível perde **2 degraus por canto** (8 `sdBox` subtraídos — notch externo `arm*1.15` + interno `arm*0.55`) → silhueta escalonada real em vez de quadrados concêntricos lisos.
  - **Pachas sonoras:** o tint de cada nível agora é modulada pela banda normalizada correspondente — exterior=Ukhu/LOW, médio=Kay/MID, interior=Hanan/HI (`levelTint *= 0.45 + pacha*1.1`). Nível quieto esmaece, não some.
  - **Olho central** (motivo dos qirus): anel dourado + pupila escura que "olha" na direção do `u_audio_centroid`, com `inCh` mask (só dentro do corpo da cruz) e `mS` fade com o morph. Brilha com amp/beat.
- **Custo:** ~24 sdBox extras por pixel só no ramo chakana — `fps_avg≈29` mantido (medido no smoke real com `--shader=chakana.fs --audio`).
- **Verificado:** `compile ok chakana.fs` no hardware (GL 4.6 Intel UHD), suíte **312/312**, build Debug+Release 0/0. Frog↔chakana morph, chaos MID, hiWob e camera fusion intactos.

### 2026-12-20 — `[IA-devin]` GEOMETRY v5: Cubo de Metatron protagonista

- **Pedido:** "metatron geométrico, LOW=cor, MID=escala, HI=quantidade de círculos, psicodélico". Referências: eskdale.net ("glowing points where the circles cross") + ISF "Fruit of Life to Metatron".
- **Insight-chave:** norma Eisenstein `i²+ij+j²` → patamares **1=7 círculos (Seed), 3=13 (METATRON), 4=19 (Flower)** — HI quantiza entre eles. Círculos respiram por hash; glow nos pontos de cruzamento (ponto médio da aresta = interseção real).
- **Hierarquia v5:** Metatron=herói · tesseract=acento 4D dim · grade+nebula=campo. `u_symmetry` não se aplica (trama já é 6-fold).
- **Armadilha repetida:** `"` e não-ASCII dentro da string GLSL quebram o build/marshal — sanitizar SEMPRE antes de compilar (`Circulos "respiram"` quebrou o C# uma vez).

### 2026-12-20 — `[IA-devin]` GEOMETRY v4.1 + depth-fog sync + commit do WIP opencode

- **Commit `2c4ee3e` `[IA-opencode]`:** a sessão opencode deixou WIP completo e não-commitado (ganho de análise `AudioInputGain` + `CalibrationTrim` LOW 0.12/MID 0.48/HI 0.45 medido com a guitarra no Studio 24c + testes + ADR). Verificado build 0/0 e suíte **312/312** e commitado com o prefixo original — a sondagem/equalização de bandas pedida já estava feita e documentada.
- **GEOMETRY v4.1:** fix de borrão — larguras de linha × `lw=clamp(u_scale,0.5,6)` (linhas afinavam em p0-space com zoom out); Flower of Life virou fundo permanente do tesseract em **matiz complementar** (`hue+0.5`); `tsize` responde a `u_scale`.
- **depth-fog.fs:** único shader sem bandas `_n` — adicionado contrato completo (LOW fog, MID ripples, HI chroma-shift, beat flash, onset flicker). Auditoria: demais 10 shaders e 9 modos generativos já usam `u_beat`/kinect; `_n`/`beat_phase` são opt-in por declaração de uniform.
- **Lição:** em shaders com `p0=(uv-0.5)*aspect*u_scale*2`, largura de linha em unidades p0 precisa escalar com `u_scale` para manter espessura em pixels — senão zoom out = moiré/borrão.

### 2026-12-18 — `[IA-devin]` GEOMETRY v4: redesign com hierarquia (v3 rejeitada)

- **Feedback do usuário na v3:** "muito confuso, embutido feio, sem coerência". Diagnóstico de design: 7 elementos competindo no mesmo plano visual = sopa. v4 = **subtração + hierarquia**: CAMPO (Flower of Life ouro, fundo, fade radial) → PALCO (grade retrô dim) → HERÓI (tesseract 4D único protagonista) → FX (anel/pulso). Removidos: platônicos, Sierpinski, mandala, nebula forte.
- **Unificação:** `ramp(hue)` única p/ todos os elementos; hue evolui com LOW; `u_symmetry`/kaleido mantido no herói.
- **Lição p/ futuras IAs:** shader generativo com muitos elementos precisa de hierarquia de intensidade (um herói ~1.0, campo ~0.3-0.5, fundo <0.1) e paleta única — "quanto mais símbolos, menos sagrado".
- **Bug pego no smoke:** `vec2 cs = cos(frot)` — GLSL não converte float→vec2; `float` correto. Sempre compilar via `--smoke-generative` antes de commit.

### 2026-12-18 — `[IA-devin]` GEOMETRY v3: tesseract 4D + Metatron + Flower of Life

- **Pedido do usuário:** "aprimorar o shader de geometria — mais psicodélico andino, fractais geométricos tipo Metatron e hipercubos tridimensionais". Pesquisa em shader.gallery (tesseract), bostelk/hypercube.glsl, Wolfram Metatron, ISF Metatron, eskdale Flower of Life — tudo em REFERENCES.md.
- **`GeometrySource` reescrito** (só GLSL embutido em `GenerativeModule.cs`, zero C#): **tesseract** 16 vértices por bits + 32 arestas `i±2^k` + `rot4` (xy/zw/xw) + `proj4` (4D→3D divide por w → 2D fraca, brilho por `TW`); **platônicos** cubo/ouro + octaedro/magenta + icosaedro/φ; **flower of life** axial i²+ij+j²≤2 (19 círculos + arestas forward); **sierpinski** 3 níveis; **mandala-sol andina** no lugar do sol; nebula `gfbm`.
- **Contrato de bandas intacto:** LOW=cor/hue+respiração, MID=fragmentação+rotação, HI=wobble, `beat_phase`=anel.
- **Armadilhas para futuras IAs:** (1) **marshal OpenGL falha com não-ASCII dentro da string GLSL** — "Cannot marshal: Encountered unmappable character"; comentários dentro do `@"..."` precisam ser ASCII puro (o bloco C# acima pode ter acento, a string não). (2) `smoke-generative` marca `fail` por `pointcloud` `px=0,0,0` **pré-existente** (sem kinect) — não é regressão; avaliar `geometry` pelo probe individual (`compile ok` + `nonblack`).
- **Validado:** `compile ok mode=geometry`, probe `avg=28,1 nonblack=39% lit=894/2304`, `fps_avg=31,43`; suíte **259/259**; build Debug+Release 0/0.

### 2026-12-18 — `[IA-devin]` PLAYLIST DE PASTA (schema v29) — Fase 22 fechada

- **`LayerData.PlaylistDir` (`playlist_dir`)**: pasta de vídeos que toca em sequência na layer (Auto Pilot Resolume — refs em REFERENCES.md). UI: **▶ playlist de pasta** escolhe a pasta p/ layer selecionada (Layer sem mídia começa no 1º clipe), **×** limpa; tag **PL** na linha + status `PL ▶ nome` na seção VIDEO LOCAL.
- **`IVideoTransport.EndReached`**: novo membro — as duas sources (`MediaFoundationVideoSource`, `VideoMediaSource`) expõem `_finished` (só liga em modo Once).
- **`SceneModule`**: `PlaylistVideoFiles`/`NextPlaylistFile` (ordenado, wrap, vídeo-only, recursivo), `SetLayerPlaylist` (valida pasta+vídeos, commit direto), `AdvancePlaylists` no `Update` (varre `_layers` + `_wallLayers`, dedup por LayerData). Com playlist ativa o transporte força **Once** por clipe — a playlist é o loop.
- **Armadilhas reais achadas no smoke (documentar p/ futuras IAs):**
  1. `media.Resolve` **cacheia sources por URI** — avançar p/ clipe já finalizado devolvia a source com `EndReached` ainda true → **strobe a cada frame**; fix: `SeekTo(inPoint)` no transport re-resolvido após o rebuild.
  2. URIs com `/` vs `\` não casavam na ordenação → `NormMediaPath` (`GetFullPath`) antes de comparar.
- **Smoke real:** projeto c/ `out_point=1.5` + pasta de 2 mp4 → advance a→b→a a cada ~1,5 s, zero strobe. Suíte **259/259** (+5 testes), build Debug+Release 0/0.
- **Extensões possíveis (registrar como sugestão):** ordem random/backward, playlist via Media Bank em vez de pasta, crossfade entre clipes da playlist.

### 2026-12-18 — `[IA-devin]` FIX REAL: skew diagonal NV12 = stride visível vs pitch alinhado

- **Sintoma final do usuário:** "o vídeo que eu subo sai distorcido" — `Particles trcking-001.mp4` (screen recording Xbox, 550×672).
- **Causa raiz (prova numérica):** `MF_MT_DEFAULT_STRIDE`=550 (largura visível) mas buffer `pcbCurrentLength`=564.480 = **560×1008** → pitch real **560** (alinhado a 16). Ler com stride 550 desloca cada linha → skew diagonal. `GetCurrentLength` retorna 580.608 (alocado) — **nunca usar para layout**; só `pcbCurrentLength` do `Lock`.
- **Fix (`CopyNv12Auto` agora roda p/ todo NV12):** ordem Lock2D → **len-derived pitch** (`len % (h+h/2) == 0` → `pitch = len/(h+h/2)`, cobre packed e alinhado) → declared → packed → exceção→WPF. Pitch derivado exige `width ≤ pitch ≤ width+8192`.
- **Validado:** trcking-001 `len-derived=560` (antes lia 550 → skew); 5 mp4 artista `pitch=720=width`; `IMF2DBuffer` não é implementado por esses samples MF (cai sempre no len-derived); zero crash; suíte 254/254; app reaberto c/ Release.
- **Regra p/ futuras IAs:** NUNCA assumir `stride == width` nem confiar em `MF_MT_DEFAULT_STRIDE`/`GetCurrentLength` para layout NV12 — pitch real se deriva de `pcbCurrentLength ÷ (h + h/2)` quando divisível.

### 2026-12-18 — `[IA-devin]` MEDIA BANK: remoção de clipes

- **`SceneModule.RemoveMediaBankEntry(index)`**: remove entrada do `MediaBank` do projeto (`MarkDirty("media-bank-remove")`). Banco = paleta; layers na cena guardam `MediaUri` próprio → **não são afetadas** (modelo Resolume).
- **UI** (`RefreshMediaBank`): × no rodapé de cada célula (esquerda, ao lado de "→ cena" à direita), tooltip explica; clique no corpo continua enviando à cena. Sem modal de confirmação — remoção é reversível e não interrompe nada; `VideoHint` confirma.
- App reaberto p/ validação (PID na sessão).

### 2026-12-18 — `[IA-devin]` UX coerência: chip FIT na layer + vídeo como layer real

- **Diagnóstico da confusão do usuário:** "vídeo distorcido / shaders sobre o vídeo / como desligar áudio" — três causas de UX, não de decode: (1) `--media-file` só seta `PrimarySource`, que **não é desenhada** quando a cena tem layers (o mp4 do usuário só aparecia através do shader `video-datamosh` = "distorcido" por design); (2) o controle de aspecto (`fit_mode`) só existia no inspector de mapping; (3) FX globais não tinham toggle óbvio.
- **Correção aplicada:** mp4 injetado como **layer real** na Scene 2 do projeto de runtime (`fit_mode="fit"`, rect retrato centrado, `audio_enabled`) — agora passa pelo caminho normal: transport bar (I/O/in-out/spd/sync), botão **A** de áudio na linha, chip FIT. Decode NV12 `slack=0` confirmado.
- **Chip FIT** (`MainWindow.Panels.cs` RefreshLayers): `TextBlock` clicável na linha da layer cicla `AUTO→FIT→COVER→STRETCH` via `_scenes.SetLayerFitMode` — visível sem abrir inspector. `_layerSig` agora inclui fit mode.
- **Toggle V / SO VIDEO** (commit anterior) cobre o "desligar shaders".
- **Regra prática p/ próximas IAs:** vídeo de show entra como **layer** (Media Bank / AddVideoFilesToScene), nunca depender de `PrimarySource` para visual — primary é fallback legado sem transport/áudio/fit.
- **Áudio do clipe:** `audio_enabled` por layer (botão "A" na linha + `VtAudioBtn` na transport); `VideoAudioBus` segue `PositionSeconds`+`SyncOffset`. Este mp4 específico não tem trilha de áudio (`[VideoAudio] sem audio`).

### 2026-12-18 — `[IA-devin]` Toggle "só vídeo" (tecla V) + diagnóstico NV12

- **Sintoma do usuário:** "vídeo não nítido, shaders sobre o vídeo, vídeo distorcido" com `rotroscop-180754.mp4`. Investigação: log `[Media] NV12 layout ... len=1382400 slack=0` prova buffer **packed exato** (720×1280×1.5) — decode pixel-perfect, sem skew. A distorção visível era o **shader `video-datamosh.fs` + generativo `geometry` ativos** no projeto `exemplo-shader-trio-reativo` (datamosh distorce por design).
- **`ToggleVideoOnly()`** (`MainWindow.ProgramOut.cs`): tecla **`V`** (livre) + botão SO VIDEO viraram toggle — desliga shader+generativo e religa exatamente o que estava ativo (`_videoOnlyShaderWasOn`/`_videoOnlyGenWasOn`; generativo restaura `Settings.Mode`, shader restaura `_active`). Status mostra `vídeo+FX (shader:arq gen:modo)`. Build Release 0/0, suíte 254/254.
- **`CopyNv12` diagnóstico permanente:** log Debug `[Media] NV12 layout w= h= stride= len= uvOff= uvEnd= slack=` 3× por source — `slack=0` = packed; slack>0 consistente = investigar pitch. `Particles trcking-000.mp4` mostrou `slack=11472` (padding extra no fim do buffer, inócuo — UV termina antes).
- **Lição:** antes de caçar bug de decode, verificar quais FX globais estão ativos no projeto (`[Shader] active=` / `[Generative] ready mode=` no log de sessão) — "distorcido" pode ser o efeito, não o frame.

### 2026-12-18 — `[IA-devin]` P1-4 PAR/DAR + P1-3 vídeo ~15 FPS (NV12 sem stride)

- **P1-4 fechado (investigação read-only):** parsei o atom `pasp` dos 5 mp4 do artista — PAR = 1:1 em todos (pixels quadrados). `MediaFoundationVideoSource` já usa dims nativas do media type; a "distorção" era aspect do rect da layer. Sugestão registrada: ler `MF_MT_PIXEL_ASPECT_RATIO` se surgir clipe anamórfico real. Nenhum código alterado.
- **P1-3 causa raiz encontrada:** o decoder MF **omite `MF_MT_DEFAULT_STRIDE`** no NV12 (blobtrack e rotroscop) → o código caía no fallback WPF (`RenderTargetBitmap` por frame ≈15 FPS). Antes de mexer, segfault `0xC0000005` dentro de `IMFSourceReader.ReadSample` foi diagnosticado ao testar RGB32 como alternativa — crashava em rotroscop-180754/181104, abortando o app no startup. **Decisão: nunca usar conversão de tipo de mídia (RGB32/YUY2/etc.) como fallback de stride — o MF crasha.**
- **Fix em 3 camadas (`MediaFoundationVideoSource.cs`):** (1) `TrySetType` ganhou `strideHint` — retry de `SetCurrentMediaType` NV12 com `MF_MT_DEFAULT_STRIDE=width`; os 5 mp4 do artista negociaram `stride=width` → voltaram ao path NV12→textura GPU; (2) `CopyNv12Auto` rede de segurança: `IMF2DBuffer::Lock2D` (nova interface COM no `MediaFoundationInterop`) → pitch real → ou buffer packed (`len == w*h*1.5`) → senão exceção → WPF; (3) caminho com stride declarado intacto. Log `MF NV12 stride negotiated via hint` / `MF video ready ... nv12`.
- **Verificado:** 5/5 mp4 `--media-file` → `MF video ready ... nv12` (zero WPF fallback, zero crash); `--smoke-videoart` pingpong/reverse/persist ok; suíte **254/254** (contrato `Nv12WithoutDeclaredPitch*` atualizado p/ novo comportamento).
- **Pendência:** validação visual do artista — confirmar imagem limpa (sem skew) com os mp4 NV12 sem stride; se algum clipe ainda mostrar faixas diagonais, reportar o arquivo específico.
- **Fila P1 restante:** P1-9 DMX UI (⚠️ WIP alheio — checar `git log` antes), Fases 15/17/18/20/21 (maioria depende hardware), refactors P1-11..14, playlist de pasta (Fase 22), P1-2 (aguarda decisão do usuário).

### 2026-12-18 — `[IA-devin]` P1-8 WASAPI capture (schema v28) + P0-1 diagnóstico

- **P1-8 entregue:** backend WASAPI shared opt-in via `audio.input_driver` (`"mme"` default = caminho validado; `"wasapi"` = NAudio `WasapiRecorder` shared mode, formato nativo do endpoint). `AudioModule.OpenWasapi/CloseDeviceWasapi/OnWasapiData` converte PCM interleaved nativo (float32/int) → mono float no mesmo funil `_pending` — FFT/LTC/análise intactos. Combo **AUDIO INPUT** no painel de dispositivos + `SetInputDriver` reabre na hora; `InputDeviceNames` lista endpoints WASAPI no modo wasapi. Arg `--audio-driver mme|wasapi` aplicado **depois** de `InitializeAll` (ProjectModule só carrega o arquivo do projeto lá — setar antes é sobrescrito pelo `LoadOrCreate`).
- **Armadilha NAudio 3.3:** `WasapiCapture` está obsoleto (CS0618) — usar `WasapiRecorderBuilder().WithEventSync().WithDevice(dev).Build()`; o evento `DataAvailable` é `CaptureDataAvailableHandler(ReadOnlySpan<byte>, AudioClientBufferFlags, long devicePosition, long qpcPosition)` — **sem** sender/`WaveInEventArgs`.
- **Validado em hardware:** `--audio --audio-driver wasapi` → `Input open (wasapi) 'Linha (Studio 24c)' rate=44100 ch=2 fmt=Extensible/32bit` + first buffer + shutdown limpo; `--smoke-audio` segue ok (sintético). Análise é rate-agnostic (`_sampleRate` do endpoint; `Update(deltaTime)` não assume 48k). Suíte 254/254.
- **P0-1 Audiosrv:** serviço RUNNING; event log mostra 386 crashes `svchost_Audiosrv (audiosrv.dll 0xc0000005)` **entre 2026-11-05 e 10-12 — antigos, sem recorrência**; `--smoke-audio` passa (Studio 24c 48kHz). Mantido como observação no README — não é crash-loop ativo.
- **Fila P1 restante:** P1-9 DMX UI (⚠️ WIP alheio — checar `git log` antes), Fases 15/17/18/20/21, refactors P1-11..14, playlist de pasta (Fase 22), P1-2 (aguarda decisão do usuário).

### 2026-12-18 — `[IA-opencode]` Fatias 1 e 2 (S/G e crash da webcam)

- **Fatia 1 (Release atual, sem mudança de código):** `S` cicla os 11 shaders (`compile ok` em sequência na instância do artista, sem `ERROR`/`WARN`); `G` é sistema separado (generativo desenhado **abaixo** do shader global, por design). Tela branca não reproduziu: `S` ligado com cena vazia deu `avg=1,5–8,1` / `nonblack=5–39%`; `S` desligado ficou preto (`avg=0`). `pointcloud` com `px=0,0,0` no probe central era falso negativo de 1 pixel — a composição deu `nonblack=8–100%`.
- **Fatia 2 (bug novo, reproduzido 2/2):** `--smoke-webcam` travava ~8 s depois de `[SMOKE] webcam scene restored` com `Fatal error. Internal CLR error (0x80131506)` em `TryConvertBufferToBgra` → `WindowsRuntimeBufferExtensions.CopyTo`, no callback `FrameArrived`. Corrigido em `WebcamMediaSource.cs` (early-return em `_stopped`; `StopAsync().Wait(2000)` → unsubscribe → dispose; `DataReader.FromBuffer().ReadBytes()` para I420/NV12/YUY2/UYVY). 3 testes de contrato novos; suíte 247/247.
- **Validação:** build Debug 0/0; build Release e smoke real **2/2** em árvore isolada (`%TEMP%\opencode\vj-fat2-src`) porque PIDs 26436/17068 (zumbis dos smokes que crasharam) bloqueavam o `bin/Release` original com "acesso negado". Resultado: `webcam=ok:1280x720:...:gate=pass:faults=0`, `SMOKE-SUMMARY` `render_health=Healthy`, `shutdown clean`, sem Fatal error. Câmera EOS Webcam Utility em I420 — caminho alterado exercitado.
- **ADR/referências:** `DECISIONS.md` (ADR 2026-12-18), `REFERENCES.md` (Microsoft Learn `MediaFrameReader`, "Process media frames" e `DataReader`; busca GitHub sem referente idêntico — registrado como "não havia nada melhor").
- **Pendência operacional:** recompilar o `bin/Release` do repositório original quando os PIDs zumbis liberarem (ou após reinício); o Release validado ficou na árvore isolada. Nada foi escrito no projeto do usuário; WIP preservado.

### 2026-12-18 — `[IA-opencode]` P2: probe generativo por amostragem da composição

- **Sintoma:** `--smoke-generative` reportava `pointcloud` com `px=0,0,0` enquanto `ProbeFrame` media `nonblack=8–100%` na mesma cena — falso negativo do probe de 1 pixel, não tela preta.
- **Causa dupla (medida):** (1) amostra única no centro; (2) o probe rodava dentro de `DrawGenerative`, antes do shader global compor o frame e antes de `feedback`/`pointcloud` acenderem — com a grade nova ainda falhavam 2/9 modos (`lit=0/2304`), passando a 9/9 após mover o probe para depois do frame inteiro.
- **Entregue:** `ProbeGenerative` lê grade 3×3 de blocos 16×16 de `_compositionFbo[0]` (bind/restore em `finally`) e grava `avg=...:nonblack=...:lit=N/M`; `ProbeNonBlack` aceita `lit=N/M` mantendo `px=` dos shaders; `GenerativeProbeContractTests` (3 testes) congela formato, amostragem e parser. ADR em `DECISIONS.md`; fontes em `REFERENCES.md`.
- **Validação:** build Debug 0/0; suíte Release **250/250**; smoke generativo 2/2 (`pointcloud` `lit=283/2304`, `generative=ok`, 9/9 modos); `--smoke-shader` e `--smoke-webcam` sem regressão. Árvore isolada `%TEMP%\opencode\vj-fat2-src` pelo bloqueio dos PIDs zumbis no `bin/Release` original.
- **Isolamento:** nenhum shader/uniform, DMX/Lighting, áudio de produção, exemplo aprovado ou projeto do usuário tocado; WIP preservado fora do commit.

### WIP histórico — 2026-12-15 (Codex)

> **Aviso (2026-12-18):** esta seção registra o estado daquela data. O `git status` verificado na Fatia 0 mostra apenas o projeto de teste do shader e `projects/backups/` como WIP do usuário; não assuma que os itens abaixo ainda estão pendentes sem conferir.

- **Interface LIVE DECK (feedback do artista / ADR-015):** descoberta inicial ficou fraca porque o app abriu `CENAS` e o botão `GRID` era discreto. Agora o fallback sem workspace válido inicia em `PERFORMANCE/CLIP GRID`; controle evidente `LISTA/CLIP GRID`, deck lateral de 340px, pads 120×56 com bordas por tipo e `TAKE` explícito por coluna. A grade continua reaproveitando `LayerMatrixSection`: linhas=layers, colunas=scenes/looks; célula audiciona/seleciona, cabeçalho dispara o look. Não duplicar nem remodelar `SceneData`/`LayerData` sem novo ADR.
- **Vídeo local:** corrigido vazamento de `MediaMode` global. Arquivo adicionado recebe `FitMode="fit"` na layer e o import não toca nas layers existentes. WPF `NaturalVideoWidth` é pixel width; PAR/DAR não quadrado permanece hipótese até receber o arquivo que distorce. Preservar fronteiras: vídeo/shaders não fazem I/O DMX; `Lighting-DMX` continua com snapshot imutável e thread própria.
- **Validação UI:** conferir primeiro-uso em `PERFORMANCE/CLIP GRID`, textos longos, muitas colunas, navegação LISTA↔GRID e sizing em 768p/125% DPI; validar visualmente o vídeo local com o arquivo original do usuário (PAR/DAR ainda pendente). Fontes e decisões em ADR-013/014/015 e `REFERENCES.md`.

### 2026-12-16 — `[IA-devin]` tunnel.fs: camera viaja pelo tunel

- Pedido: fusao especifica tunnel — "sensacao que a imagem da camera se fusiona com o shader indo pelo tunel".
- Implementado no bloco `u_cam_on` do tunnel.fs: `pinUv = 0.5 + (cuv-0.5)*(1 - pinch*smoothstep(1.35,0.10,r))` — pinch radial p/ ponto de fuga (respira c/ tempo+bass+camM); `tunnelPres` revela camera no fundo; `ringCol*grid*tunnelPres` = aneis por cima da camera; mask/outline/tint mantidos.
- Verificado: compile ok hardware; probe webcam+tunnel avg~26-45 estavel.

### 2026-12-16 — `[IA-devin]` camera presence base + mask reforcada

- **Feedback:** "alguns nao misturam" — pesos 0.32-0.48 + camMask~0 em cena estatica/escura.
- **Fix:** duas camadas por shader — `mix(col, cam*grade, 0.12)` base (camera visivel no frame todo) + mascara reforcada (camE/camM *2.0, luma smoothstep(0.12,0.50), peso 0.42-0.55). Todo shader agora mostra a camera.
- **Pegadinha:** tunnel.fs e isf-gradient.isf tem line-endings diferentes — regex python com \n nao casa; usar edit tool direto.
- Verificado: compile ok x9; copiado p/ Debug+Release shaders/.

### 2026-12-16 — `[IA-devin]` camera mask: fusao real (silhueta dentro do visual)

- **Feedback:** features por-pixel ainda sutis — "so' um parece glitch de VHS". Causa: tint/warp nao mostra a IMAGEM da camera.
- **Referencia (regra de ouro):** VJ-Link camera looks — "Mask positive: visuals below only visible inside the person" + "Outline: glowing line around the person"; Resolume track matte (layer router). O padrao profissional e' mascara de silhueta, nao blend difuso.
- **Implementado:** `camMask = clamp(camE*1.8 + camM*1.8 + smoothstep(0.16,0.55,camL)*0.9)` dentro do bloco `u_cam_on` dos 9 shaders c/ camera — `col = mix(col, cam*(0.55+0.8*camL), camMask*w)` (w=0.32 chakana .. 0.48 plasma) + outline glow `camE*0.18` frio. O performer aparece DENTRO de cada shader.
- **Verificado:** compile ok x9; probe plasma+webcam avg~88 estavel; shaders copiados p/ Release (sem rebuild — so' .fs).

### 2026-12-16 — `[IA-devin]` camera drives shaders: camL/camE/camM por pixel

- **Pedido:** "aproveitar toda a informação visual do HD User Facing" — não só tint, a câmera deve DIRIGIR os shaders.
- **Pipeline novo (RenderModule):** `_genVideoPrevTex` + `_genVideoTick`/`_renderTick` — `EnsureGenVideoFrame` copia o frame atual p/ prev via `CopyTexSubImage2D` **antes** do clear+redraw (frame-diff estilo TouchDesigner `cache -1`), cacheia por (tick, src) para não re-blitar em passes múltiplos, e liga `u_video_prev` na textura 2 quando o shader declara. `u_cam_on` continua gateando tudo (só câmera).
- **Features GLSL (bloco padrão no topo do main dos 8 .fs + isf):** `cam` = cor, `camL` = luminância, `camE` = bordas da silhueta (gradiente 4 taps), `camM` = movimento (`length(cam - u_video_prev) * 2.5`). Tudo zero quando `u_cam_on=0` — sem custo/câmera = sem efeito.
- **Fiação por identidade:** rings→fase dos anéis+escavação por borda; plasma/fractal/isf→warp extra por movimento + shimmer nas bordas; tunnel→speed ∝ camM (corpo "puxa" o mergulho) + dash por borda; blob-field→jitter de célula por movimento + dots apagados na silhueta; nasca→fase dos traços encurvada + apagamento na silhueta; trio→fase das lamelas + apagamento; chakana→camM puxa o morph rana→chakana + chaos por borda/movimento.
- **Pegadinha SharpGL:** `CopyTexSubImage2D` tem 8 args (target, level, xoff, yoff, x, y, w, h) — a textura vai por `BindTexture` antes, não por arg. E a cópia tem que ser ANTES do `gl.Clear` do FBO.
- **Verificado:** compile ok ×11 hardware; probe webcam+tunnel avg~27 estável; suite 244/244.

### 2026-12-16 — `[IA-devin]` camera fusion: todos os shaders reagem aos pixels do video

- **Pedido:** misturar TODOS os shaders com a imagem da HD User Facing quando a camera esta ativa; cada shader usa os pixels do seu jeito; so' shaders reativos; teste so' com HD User Facing por ora.
- **Arquitetura:** `DrawLayer` grava `_genVideoSrc` = ultima midia desenhada; `EnsureGenVideoFrame` renderiza esse frame num FBO viewport-sized; `DrawShader` liga `u_video` (textura 1) + `u_video_on` (qualquer midia) + **`u_cam_on`** (so' camera: `WebcamMediaSource`/`KinectMediaSource`/`NdiMediaSource`) — somente se o shader declarar.
- **Bug corrigido (tela branca em todos os shaders):** DUAS causas. **(1) Raiz real:** `DrawShader` faz `UseProgram` no inicio, mas `EnsureGenVideoFrame` (meio do setup, para `u_video`) chama `DrawLayer` que **troca o program bound** — o quad do shader desenhava com programa errado → branco com qualquer midia+câmera. Fix: `gl.UseProgram(_shaderProgram)` re-emitido apos o bind de `u_video`. Bug pre-existente (afetava pointcloud/datamosh tb). Verificado: probe `--smoke-webcam --shader` avg 255 -> ~5-30. **(2) Fusao mal gateada/forte:** gate migrou p/ `u_cam_on` (so' Webcam/Kinect/NDI — HD User Facing) e formula virou tint multiplicativo puro `col *= mix(1.0, 0.72+vc*0.75, w)` + `col += vc*0.03` — nunca adiciona luz (coerente c/ blend multiply/screen controlado do Resolume). `u_video_on` segue p/ video-pointcloud/datamosh.
- **Implementado:** bloco `if (u_cam_on > 0.5) { vec3 vc = texture2D(u_video, gl_FragCoord.xy / u_resolution).rgb; ... }` antes do `gl_FragColor` em 9 arquivos + isf-gradient.isf (este usa `RENDERSIZE`, nao `u_resolution` — pegadinha). Pesos 0.20-0.34 por identidade.
- **Como testar:** layer com HD User Facing na cena + shader ativo via S — o video aparece tingido através do shader. Camera desligada/sem camera → `u_cam_on=0` e nada muda (sem regressao com imagem/video comum).
- **Verificado:** compile ok x11 no hardware; copiado p/ bin/Debug e bin/Release shaders/ (hot-reload pega sem rebuild do exe).
- **Kinect:** o mesmo u_video cobre KinectMediaSource quando ele e' a layer desenhada — fusion funciona igual; teste pendente com sensor real.
- **Proposta (nao feita):** uniforme `u_video_mix` por shader p/ o artista controlar a forca da fusao sem editar GLSL — registrar em Sugestões.

### 2026-12-16 — `[IA-devin]` chakana.fs v3: rana legível + reativa

- **Bug visual reportado:** "ainda não dá para ver a rana". Causa: `pSym` (fold radial de simetria até 8×) alimentava o SDF da rana junto com o da chakana — a silhueta bilateral virava mandala. Fix: rana em coords próprias (`pf` sem fold), fold só na chakana.
- **Legibilidade:** escala 1.14×, `fill*0.72` (era 0.55), outline ×1.15.
- **Reatividade nova:** `frogSDF` ganhou params `croak/throat/dart/spotJit/spotOff` — garganta infla com LOW+MID (partId 6, creme), boca abre com MID, pupilas olham com HI, spots dançam com MID, hop no beat. Assinatura da função mudou — se outra IA tocar frogSDF, atualizar a chamada no main.
- Verificado: compile ok no hardware; copiado p/ bin/Debug e bin/Release shaders/.

### 2026-12-16 — `[IA-devin]` tunnel.fs: mergulho dark/sóbrio reativo ao grave

- **Pedido do usuário:** shader extra no ciclo do S — túnel psicodélico em loop, dark e sóbrio, reação FORTE aos baixos, sensação de ir para dentro.
- **Implementação:** `ShaderLibrary/tunnel.fs` (11ª entrada). Polar coords: `z = r*5.5/fovOpen`, `phase = fract(z*0.16 - t*speed)` → anéis viajam p/ câmera; `speed ∝ bass+low_n` + kick; LOW→matiz+FOV, MID→gomos+twist, HI→wobble, `beat_phase`→setor de varredura, `u_audio_burst`→engasgo. Paleta dessaturada/escura + vinheta.
- **Pegadinha real:** marshal GLSL→driver é ANSI — `→` (U+2192) e `∝` (U+221D) em comentários .fs causam `Cannot marshal: unmappable character` no compile (o erro parece de shader mas é de encoding). cp1252-ok; manter .fs livre de chars fora do cp1252.
- **Verificado:** `compile ok tunnel.fs` hardware; suíte 244/244; copiado p/ bin/Debug e bin/Release shaders/.
- **Pendente:** Release exe rebuild continua aguardando o usuário fechar o app (PID 28032) — mas o .fs já está na pasta do Release, então basta o app recarregar a biblioteca (reiniciar app basta, sem rebuild do exe, pois shaders são arquivos externos).

### 2026-12-16 — `[IA-devin]` modos generativos GEOMETRY/FEEDBACK/ROTOSCOPIA v2

- **Escopo:** só `Generative/GenerativeModule.cs` — strings GLSL embutidas; zero C#/RenderModule/lighting/DMX. `CommonUniforms` ganhou `u_audio_low_n/mid_n/high_n`, `u_beat_phase`, `u_bpm` (o renderer já publicava via `SetGenerativeUniforms`; uniform inativo é otimizado fora — seguro p/ os outros 6 modos).
- **GEOMETRY v2:** cena synthwave — grade de mundo com perspectiva real (`z = horizon - p.y`, linhas convergem, scroll viaja p/ câmera, LOW acelera), sol com slats reagindo ao pulso do grave, wireframes 3D (cubo+octaedro) com projeção `xy/z`, arestas fragmentando por MID (hash por aresta), wobble HI, `u_symmetry` multiplica os wireframes (não a grade).
- **FEEDBACK v2:** shear senoidal por linha na amostra `u_prev` (MID), chromatic split ampliado (HI), grade quente no buffer (LOW), braço de varredura `beat_phase`, dithering anti-banding.
- **ROTOSCOPIA v2:** Sobel 8-tap (9 taps, tinta = média local das amostras → contorno tingido pela cor do sujeito), fill posterizado local, jitter HI na amostragem, tracejado MID, pigmento mais quente com LOW.
- **Pegadinha C#:** `"` dentro de comentário GLSL fecha a verbatim string `@"..."` — 5 aspas em comentários derrubaram o build (CS1010). Comentários dentro de shaders embedded não podem ter aspas.
- **Verificado:** smoke `--smoke-generative` 45 s ciclou os 9 modos → `compile ok` ×9 no hardware (Intel UHD GL4.6); suíte **244/244** Debug; Release apphost travado pelo app aberto (PID 28032) — rebuild Release pendente de o usuário fechar o app.
- **Referências novas em REFERENCES.md:** FreeVJ Retro Grid, Visualz effects (feedback/edgeDetect/watercolor), Shadertoy/Bousseau.
- **Teste manual sugerido:** ciclar modos com G (ou OSC) com música — LOW deve pintar, MID quebrar arestas/traços/trilhas, HI tremer/distorcer; `beat_phase` precisa de BPM estável.

### 2026-12-16 — `[IA-devin]` ShaderLibrary: papéis LOW=cor/MID=fragmentação/HI=distorção

- **Contrato visual do usuário aplicado nos 9 .fs:** LOW→matiz (grave gira paleta), MID→fragmentação (arcos/células/blocos/tracejados/chaos do morph), HI→distorção (wobble coordenadas/SDF/radius/parallax/shear/RGB split). Blend `*_n + cru` em `midFrag`/`hiDist`/low-hue por shader; cabeçalho de cada arquivo documenta o papel.
- Chakana: LOW→matiz dos ícones + settle da rana; MID→`chaosAmt` ×(1+mid·0.9+mid_n·1.4); HI→wobble SDF `p += sin/cos(p*9±t)*hiWob`.
- Trio: `rD = r + wobble(hi_n)` alimenta waves/bars/spark/arm/halo; lamelas ganham dash gate por `midFrag`; grade quente `low_n` por último (identidade por instrumento preservada).
- Verificado: compile ok ×10 hardware (corrigidos `low_n`→`u_audio_low_n` e `fragBlock` float→vec2); suíte 244/244 Debug.
- **Pendente:** shaders copiados manualmente p/ `bin/*/shaders/`; Release exe rebuild aguarda usuário fechar app.

### 2026-12-16 — `[IA-devin]` ShaderLibrary v2: sync LOW/MID/HI + morph rana→chakana

- **chakana.fs reescrito** — morph psicodélico entre dois ícones andinos: **rana** (Moche/Nazca: corpo elíptico, olhos salientes+pupilas, boca em arco, coxas/pés, spots ocre; respira com LOW, pisca ~14 s, glint HIGH nos olhos) e **cruz chakana** (3 níveis; HIGH/beat/burst puxam o morph, LOW assenta a rana). Driver: deriva triangular ~26 s escalada por `u_audio_speed` + pull de `u_audio_high_n`/`beatEnv`/`burst`; no pico do morph `sin(pi*m)` dispara chaos (domain warp, smear, mandala arco-íris, spin de matiz). SDFs `mix(dFrog,dChakana,m)` derretem silhuetas. Ticks orbitais por `u_beat_phase` + glow no estado cruz.
- **Todos os .fs** ganharam `u_audio_*_n` + `u_beat_phase`/`u_bpm`: `driveN=max(...)` único + `beatEnv=1-phase` (fallback `u_beat`) + frente de batida expansiva (só com lock) + vinheta. `isf-gradient.isf` intocado (contrato ISF externo).
- **Verificado:** suíte **244/244** Debug; **compile ok ×10** no hardware real (loop `--shader` por arquivo); probe chakana avg=54,6 nonblack=100%, ~29,5 fps.
- **Pendente:** rebuild Release do exe quando o usuário fechar o app (PID em teste trava apphost); shaders novos estão no Debug e serão copiados no próximo build Release.
- **Fontes:** Moche frog vessel (precolumbian.com, Met 1992.60.8), Nazca frog vessel, Ghost Arcade/Deus/Pururut/Glowtrope/IKANDY (seção REFERENCES 2026-12-16 "Upgrade da ShaderLibrary").

### 2026-12-16 — `[IA-devin]` tecla S: ciclo de shaders completo

- **Sintoma:** S oscilava `video-pointcloud.fs on/off` — os outros 9 shaders inalcançáveis.
- **Causa:** `Cycle()` reativava `Settings.File` saindo do off; o arquivo persistido era o último alfabético → loop. Agravante: `ParseError` no próximo entry desligava o shader em vez de pular.
- **Fix:** rodada `1..N → off → 1`, recomeço no primeiro válido; ParseError pulado. Varredura real: **10/10 `compile ok`** (inclui `isf-gradient.isf`). Testes `ShaderModuleCycleTests` (+2). Suíte **244/244** Debug.
- **Pendente:** rebuild Release quando o usuário fechar o app de teste (apphost travado por PID durante a sessão).

### 2026-12-16 — `[IA-devin]` bug "tela branca" (cena vazia → sample.png)

- **Sintoma:** usuário desligava os shaders e via "tela toda branca" (congelada) em todas as saídas — esperado preto.
- **Diagnóstico:** `--probe` + `--project` + `--data-dir` permitiram medir a composition FBO sem tocar a sessão do usuário: com generativo **e** shader OFF, `avg=102 nonblack=100%` — conteúdo claro congelado, não render novo.
- **Causa raiz:** `TryLoadDefaultMedia` (boot) carrega `media/sample.png` como `PrimarySource`; `DrawMediaFor` caía nesse fallback sempre que a cena não tinha layers — o sample (imagem clara) aparecia em tela cheia. Com shader ON ficava coberto (alpha=1), por isso o bug só aparecia "ao desligar".
- **Fix:** todo call site com contexto de cena passa `allowPrimaryFallback:false` — programa, preview de audição, wall por célula, thumbnail de cena e feed do remap UV. Fallback só no caminho legado sem `SceneModule`. Semântica Arena: deck vazio = preto.
- **Verificação:** probe pós-fix `avg=0 nonblack=0%`; contrato `EmptyScene_RendersBlack_NotPrimaryFallback`; suíte **242/242** Release. Build Release publicado no exe que o usuário testa (`bin\Release\...\Vj_S0le_0.exe`).
- **Nota p/ próximas IAs:** `--probe` loga `[PROBE] avg=X:nonblack=Y%` a cada 2 s — ferramenta ideal p/ bugs visuais "o que a composition contém". `sample.png` continua sendo carregado como Primary (alimenta `u_video`/mapping legado), só não é mais desenhado como fallback de cena vazia.

### 2026-12-15 — `[IA-devin]` modelo Arena completo + layout Live Deck

- **Ciclo Arena (3 fatias):** cena em audição (`SetEditingScene`/`EditingLayers`/`PreviewDiverges` — clique = preview/edição, TAKE = ativação), LAYER SHADER por layer (schema v22, FBO privado por layer), `fit_mode` por layer (schema v23) e draft descartável por layer (clone privado, TAKE confirma / DESCARTAR cancela — modelo OBS Studio Mode).
- **Composição direta no preview:** contornos de layer interativos (select/drag/resize 8 handles) → `SetLayerRect` draft-aware; EJECT descarrega clipe preservando a layer.
- **Layout Live Deck** (`mockups/vj-live-deck/index.html`): esquerda = deck de cenas; centro = PREVIEW (imagem) sobre PROGRAM (canvas GL); card COMPOSITION-imagem removido (o GL já é o programa real — overlay WPF não pode cobrir `HwndHost`); badges FX/status no header GL; monitores sempre maximizados (controles S/M/L/XL removidos).
- **Feedback do usuário (mesma noite):** handles "fora do vídeo" → overlay agora desenha o **quad visível** (`GetOverlayQuadPx`, letterbox do `fit`); resize sob fit é uniforme (Shift=livre). Monitores **lado a lado** (preview|program); **LAYER CHIPS** sobre o preview (select/×/+); card `// GENERATIVE MODE` no inspector; `// LAYERS` com × por linha + bug corrigido (`audioPanel` nunca era adicionado ao Grid — toggle "A" invisível). Suíte **201/201**, commit `7757cf5`.
- **Vídeo distorcido — achado atualizado em 2026-12-15:** `AddVideoFilesToScene` alterava o `MediaMode` global ao importar; no renderer `MediaMode=Fit` vira `cover` para layers sem `FitMode`, espalhando o crop para layers pré-existentes. Corrigido em ADR-014: cada arquivo recebe `FitMode=fit`. Ainda falta o arquivo/print original para validar a aparência; se o erro persistir, conferir PAR/SAR não quadrado conforme `REFERENCES.md`, rotação e cor (BT.709/BT.601) separadamente.
- Suíte **199/199**. Commits `[IA-devin]` até `5eda824`+ (EJECT `a6d12aa`, layout nesta sessão).

### 2026-12-14 — `[IA-devin]` vídeo × iluminação

- **Sintoma:** SL3000 passou a funcionar, mas "estragou os shaders/parameters".
- **Causa raiz (dupla):**
  1. `LightingModule.SendOutputs()` rodava dentro de `UpdateAll` na mesma thread do OpenGL; SL3000/Open DMX raw a `250000 8N2` custa ~20 ms/frame de 513 bytes → frame rate/render dos shaders cai e uniforms param de responder.
  2. `u_audio_bands[12]` era calculado em `AudioReactiveUniforms.ComputeAll`, mas `CacheShaderUniforms` nunca localizava `u_audio_bands[0..11]` no passe custom → array sempre 0.
- **Fix:** render thread só publica `SenderFrame` imutável (outputs snapshot + universos já com master/blackout); thread dedicada `Lighting-DMX` faz Art-Net/sACN/serial, break/MAB, rate-limit por output e reopen só quando protocolo/alvo muda. `u_audio_bands[0..11]` entrou no cache de uniforms; contract dos shaders agora exige `u_audio_bands[12]`.
- **Separação vídeo/iluminação:** Lighting continua consumindo os mesmos sinais vivos (audio/tracking/render), mas **não toca mais nos buffers vivos do vídeo** — a thread DMX só lê a cópia publicada. Nenhuma mudança de protocolo SL3000 nem de schema.
- **Bug correlato 2 (achado no teste físico):** `audio-rings.fs` declarava `hueRot` **dentro** de `main()` — GLSL não tem função aninhada → `'{' : syntax error` no driver, shader inerte. Movida p/ escopo global + teste `No_Shader_Defines_Functions_Inside_Main` na contract. **Atenção:** o app precisa ser aberto com o projeto certo — o SL3000 vive em `projects/default.vjs0le.json` do bin Release (copiado de `%TEMP%\vj_light_test\sl3000_guitarra_test`); abrir sem projeto carrega um default vazio (outputs=0) e "some" a config.
- **Verificação:** build Debug/Release limpo; suíte **133/133**; smoke shader/generative ok. **Pendente do usuário:** confirmar audio-rings compilando (`compile ok` no log ao selecionar) e ParLeds reagindo com shaders ativos.
- **2026-12-14 (tarde) — mistura aditiva + retune ParLEDs:** `LightingPatch.Combine="add"` implementado (duas fases replace→add, canais aditivos zerados por frame — sem acúmulo; bug de HashSet pego pelo teste). ParLEDs 2–5 retunados p/ LOW→Dim+vermelho, MID→violeta, HIGH→branco/amarelo (48 patches no `default.vjs0le.json` do Release). **ParLED 1 não responde no endereço 17** — usuário vai usar a sonda (`Testar endereço`/`Próximo (+ch)` na subjanela DMX) para achar o endereço real; depois regenerar o bloco de patches dele com o mesmo esquema. `combine` ainda não tem controle na UI (só JSON). Suíte **139/139**.
- **2026-12-14 (noite) — endereços reais + fade DMX:** sonda física revelou que os ParLEDs estão em **1/17/33/49/65** (dip-switch, passo 16) — o projeto estava um slot à frente e o endereço 81 não existe. ParLEDs 1–2 são RGBW, 3–5 RGB (mapa RGB7 assumido nos 5 — se a cor do 1/2 estiver errada, ajustar `channel_map`). "Distorcer" = bandas de áudio cruas (`audio.smoothing=0.2`) tremendo os LEDs — resolvido com **`lighting.smoothing`** (fade attack/release só na saída DMX, slider `SMOOTH` em `// LIGHT`; `audio.smoothing`/shaders intocados — isolamento). Dimmer virou reativo: piso 100 + `audio.level`→+155. Bug bônus: sonda deixava canais não patchados travados — `_probeFootprint` zera ao expirar. Suíte **142/142**. **Pendente:** validação física do fade e das cores RGBW; `combine`/`channel_map` ainda sem controle completo na UI inline.
- **2026-12-14 (noite 2) — bandas dedicadas + SENS:** "distorcer" tinha mais uma causa: `BandLevel` somava energia bruta → MID dominava (7× mais larga que LOW). Novo `LightingBandAnalyzer` calcula LOW/MID/HI **só na iluminação** a partir do `Spectrum` público (`max(RMS, pico²)`, 20–250/250–2000/2000–8000 Hz) — shaders/`AudioModule` intocados. Novo `lighting.sensitivity` (slider `SENS` 0–400%) escala só fontes `audio.*`/`tracking.*`. `audio.low/mid/high` dos patches agora usam a análise local (melhora automática, sem migração). Atenção: Studio 24c recebe mix de 3 instrumentos da mesa — banda é a granularidade certa. Suíte **148/148**.
- **2026-12-14 (noite 3) — anti pisca-pisca:** usuário ainda via flicker → causa: dimmer usava `audio.level` (Envelope attack instantâneo → bombear a cada transient) e bandas com attack ~2 frames. Criada fonte **`audio.slow`** (nível geral attack ~10/release ~50 frames) — dimmer dos ParLEDs migrado; bandas relaxadas (attack k=0.35, release k=0.08). Se ainda falcar, próximo passo é subir `SMOOTH` ou reduzir `out_max` das cores.
- **2026-12-14 (noite 4) — zonas por fixture:** usuário pediu ParLEDs 1–2 só LOW e 3–5 só MID+HI. Reescritos os patches: LOW→vermelho puro nos 2 primeiros; MID→violeta + HI→branco/amarelo nos 3 últimos (46 patches). Se quiser LOW também nos 3–5 ou outra cor no grupo LOW, é ajuste de `out_max`/fontes no JSON.
- **2026-12-14 (noite 5) — flicker residual:** verificado que NÃO há conflito vídeo↔DMX (log limpo, sender thread ok, FPS ~32 estável). Causa real: smoothing de bandas/`audio.slow` era **por frame** → variava com FPS; migrado p/ `deltaTime` exponencial (bandas 0,12s/0,45s, slow 0,30s/1,2s). LOW dos ParLEDs 1–2 suavizado (in_max 0,7 / out_max 210).
- **2026-12-14 (noite 6) — zonas invertidas:** ParLEDs 1–2 agora MID+HI (violeta/branco), 3–5 LOW+MID (vermelho/violeta, sem agudo — G=0). 47 patches. Histórico de divisões anteriores no CHANGELOG.
- **Docs:** CHANGELOG (Fixed vídeo×iluminação + Added fade DMX + Added bandas/SENS + anti pisca-pisca + zonas + flicker residual + zonas invertidas), DECISIONS (ADR thread DMX + ADR combine + ADR smoothing + ADR bandas), REFERENCES (QLC+/OLA/Enttec + Aputure/Creamsource/ETC + bandas), ROADMAP Fase 16.
- **2026-12-14 (noite 7) — Ajuda + UI de mapping:** menu Ajuda tinha itens que só escreviam no StatusText (invisível) — agora todos abrem conteúdo (guia com seção DMX, atalhos, Sobre=MessageBox); README ganhou guia DMX. **Mapping:** // MAPPING CONTEXT ganhou linha TELAS (seleção + add/remove de screens) e SLICES com +/− (antes só via JSON/auto-criação); expander CORREÇÃO DE COR com 5 sliders (brightness/contrast/RGB — uniforms `u_map_*` já existiam no shader). `AdvancedOutputModule`: `SelectScreen`/`RemoveSlice`/`RemoveScreen`/`SetSliceColorCorrection`. Suíte **153/153**.
- **Lumikit PRO 2 RDM aprovado pelo usuário (2026-12-14):** Art-Net → 192.168.0.30 funcionando com os 5 ParLEDs; SL3000 preservado (backup `projects/sl3000-5parleds.vjs0le.json`, serial COM3 `enabled=false`). ParLEDs: 1/2/4=RGBW MID+HI (4 uniforme 49–64), 3/5=RGB só LOW→vermelho; sem som=tudo apagado. **Pendente:** ParLED 4 azul real (mapa de canais desconhecido — sonda Art-Net aguardando observação do usuário), RDM real, MIDI learn p/ luz, sACN, ESP32/WLED.

### 2026-12-15 - `[IA-minimax]` Interop de iluminacao + README secao 4 (arquitetura de UI)

- **Motivo:** o usuario pediu (a) subjanela de iluminacao com add/remove de ParLeds, perfis SL3000/Lumikit PRO 2 RDM/DMX generico e **dialogo/link com QLC+ e GrandMA**, e (b) depois, **reorganizar a interface** com o pacote completo (antes/depois, referencia real, impacto, risco).
- **Inventario (medido, nao opinado):** 748 controles de UI, 383 nomeados, 194 handlers (177 no XAML, 16 por `AddHandler`, **1 codigo morto** = `CfgWall_Click`), 48 sliders, 11 `Expander` no inspector, 144 tooltips de 748 (19 %), e **`ChromeRight` com 127 controles (33 % da UI)** num scroll unico. `MainWindow.xaml` = 198 KB / `MainWindow.xaml.cs` = 487 KB (11.197 linhas, a classe **ja e' `partial`**).
- **Entregue (codigo, schema v21, suite 165/165):** `DmxInput` (receptor Art-Net/sACN + fonte de patch `dmx.in`), `QlcInterop` (export/import `.qxf` e `.qxw`), `GrandMaInterop` (CSV de fixture sheet), `ArtNetDiscovery` (ArtPoll p/ achar a Lumikit PRO 2 na rede) - **12 testes novos**. Bug pego pelos testes: o parser Art-Net lia Net/SubUni nos bytes errados (byte 13 = Physical, nao Net).
- **Pendente (proximo corte):** expor os botoes de export/import + o painel `DMX IN` + a lista de nodes Art-Net **na `LightingConfigWindow`**; a UI de interop ainda nao existe (os modulos estao prontos e testados).
- **README secao 4 ("Arquitetura de interface") = proposta documentada, NADA aplicado no layout:** mapa A-H, especificacao visual com **contraste WCAG medido por token** (o unico reprovavel hoje e `AccDim` #1E6F8F em 3,34:1 como texto), 9 propostas I1-I9 no formato ELEMENTO|MUDANCA|MOTIVO|REFERENCIA|IMPACTO|RISCO com wireframe ANTES->DEPOIS, 3 alternativas comparadas e validacao S/N honesta. Referencias: Resolume, Ableton Session View, MadMapper, After Effects, TouchDesigner, MCast, WCAG.
- **Tentativa revertida (honestidade):** o split de `MainWindow.xaml.cs` em 10 partial classes por dominio foi tentado com parser home-made - **nao compilou (2 erros) e foi revertido**; o repo ficou verde. Refazer so com parser de C# real + build/suite a cada fatia.
- **Docs:** CHANGELOG (Added/Fixed), DECISIONS (ADR de arquitetura de UI), REFERENCES (secao 2026-12-15-ui-arquitetura).

### 2026-12-16 - `[IA-opencode]` captura de audio fiel (Studio 24c) + sinais reativos normalizados

- **Pedido do usuário:** aprimorar os shaders para o efeito reativo e a sincronia com o som que entra do **Studio 24c**, preservando as últimas melhorias e sem misturar iluminação e video.
- **Bug real encontrado e corrigido:** as capability bits do MME estavam erradas (`0x02000000`/`0x00200000` = `WAVE_FORMAT_16S16`/`WAVE_FORMAT_1S16`, flags **estéreo**) → a taxa de captura **nunca era negociada** (fallback fixo de 48 kHz). Ver ADR de 2026-12-16 em `DECISIONS.md` e `Audio/AudioCaptureFormat.cs`.
- **Confirmado com o artista:** todo o sinal entra pelo **canal 1** → a captura segue mono (o device anuncia 2 canais). Stereo só como fallback (downmix (L+R)/2).
- **Entregue:** (a) taxa negociada com o device + fallback de taxa/canais na abertura; (b) buffers 4×256 (latência −16 ms, FFT 2048 intacto → calibração preservada); (c) uniforms **novos e opcionais** `u_audio_low_n/mid_n/high_n` (auto-range por banda) e `u_beat_phase`/`u_bpm` (batida com fase, com lock só quando o BPM é estável); (d) HUD da faixa AUDIO com canais e `lock`; (e) `--list-audio` com canais/taxas por device.
- **Guardrails respeitados:** nenhum arquivo de Lighting/DMX tocado; `AudioReactiveUniforms` intacto; schema do projeto sem campos novos; `audio-trio-reactive.fs` (do artista) intacto; o WIP de DMX da outra IA já havia sido commitado (`66f3bc2`) e não foi tocado.
- **Validação:** build Debug 0 avisos/0 erros; suíte **240/240**; `--smoke-audio` e `--smoke-shader` ok **no hardware real** (`Linha (Studio 24c)`, `rate=48000 ch=1 buffers=4x256 device_rates=48k/44.1k`, `persist=ok`, shutdown clean).
- **Pendente do artista:** confirmar a taxa da DAW (se ≠ 48 kHz, o driver resamplea — MME não expõe a taxa nativa) e decidir a migração para WASAPI. Detalhes em `💡 Sugestões`.

### 2026-12-16 - `[IA-opencode]` reatividade DMX 5 ParLEDs (Lumikit Pro2 RDM) - APROVADO pelo usuario

- **Aprovado (nao estragar):** Art-Net ON `192.168.0.30` (universo 0), COM3 OFF, 5 fixtures @1/@17/@33/@49(16ch)/@65; audio `Linha (Studio 24c)` (3 instrumentos: guitarra/baixo/piano). Zonas: P3/P5 = LOW vermelho (baixo); P1/P2 = MID+HI (guitarra/ataque, dissolve por ganho); P4 (@49-64 RGBW mapa desconhecido) = DIFERENCIADO fullrange LOW+MID+HI.
- **Sonda real (log, base de calibracao):** silencio `LO 0.11 MID 0.04 HI 0.02`; baixo `LO 0.31-0.43 MID 0.10-0.15 HI 0.008-0.014`; guitarra `LO 0.17-0.40 MID 0.74-0.89 HI 0.13-0.29`. Mapeamento blackout->100% sobre range real (nao chutar).
- **Evolucao (reversivel, so JSON/projeto, sem codigo DMX/shader/render):** v2 baixo+ / P4 so HI; v3 MID suave+dissolve (dim P1/P2 segue MID+HI, NAO `audio.slow` que carrega baixo); v4 sonda fullrange; v5 P4 LOW+MID+HI sensivel (`combine=max`); v6 guitarra/baixo mais sensivel (MID in_min 0.17 acima do bleed do baixo 0.15; HI 0.03-0.24; LOW 0.12-0.38); **v7 ATUAL** P4 diferenciado com dissolucao por energia/frequencia (HI 0.02-0.20, MID 0.05-0.48, LOW 0.11-0.35, out 0-255, `combine=max`). Globais: `sensitivity 3.0`, `smoothing 0.82`.
- **Projetos (fonte de verdade, nao quebrar):** **EXEMPLO/ATUAL APROVADO (abrir este)** = `Vj_S0le_0/projects/exemplo-guitarra-reativo-p4-baixo-dissolve.vjs0le.json` (v16 segura: P4 dissolve no final do ganho + sync baixo, TODOS 49-64 reativos, nada zerado). Base: `guitarra-reativo-v7-p4-diferenciado-dissolve.vjs0le.json` / `v13-restaurado`. Baseline: `default.vjs0le.json` / `exemplo-guitarra-5parleds-lumikit.vjs0le.json`. `recent.txt` aponta para o v16.
- **Regra de ouro / guardrails para proxima IA:** NUNCA alterar pipeline de render/shader/DMX nem o WIP de outra IA em `LightingConfigWindow.*`, `DmxInput.cs`, `QlcInterop.cs`, `LightingInteropTests.cs`, `QlcExportTool.cs`. DMX e video separados (so audio/sensores compartilhados). PANIC nao apaga luz (BLACKOUT apaga). P4 mapa RGBW desconhecido: manter workaround 49-64 **REATIVO MAS NUNCA ZERAR canais** (zerar canais desconhecidos disparou macro/programa interno verde/azul e parou o P4). Fade azul->verde real so apos sondar mapa Dim/G/B nos 49-64. Conflito latente (nao editar sem decisao): `sl3000` em `LightingModule.cs:766` (Enttec Pro frame vs Open DMX raw). Otimizar so por valores/projeto ou mudanca isolada com build+teste.
- **Pendente:** validar fade azul->verde do P4 apos sonda de mapa Dim/G/B (49-64); decidir conflito `sl3000`; WIP DMX da outra IA nao commitado.
- **Fatia isolada de shaders (2026-12-16, `[IA-opencode]`):** novo `Vj_S0le_0/ShaderLibrary/audio-trio-reactive.fs` (contrato completo, sem funcoes aninhadas) + `Vj_S0le_0/projects/exemplo-shader-trio-reativo.vjs0le.json` (shader ligado; generativo e lighting DESLIGADOS so neste projeto de teste; exemplo DMX aprovado intacto). Calibrado pela sonda real (bass/mid/high). **Nao mexer** em `RenderModule.cs`/`AudioReactiveUniforms.cs`/`AudioModule.cs`/Lighting/DMX nesta fatia; apenas arquivo `.fs` + projeto exemplo. Validacao (à época): tests 228/228, `--smoke-shader` ok, compile real `compile ok audio-trio-reactive.fs` (log 12:31:04). Se houver duvida: rollback = voltar ao exemplo DMX com `shader.enabled=false`; o shader novo nao altera o pipeline.

### 2026-12-15 — `[IA-opencode]` diagnóstico geral + clareza da interface

- **Pedido do usuário:** verificar buttons/menus/parâmetros, Layers/Colunas, PREVIEW vs COMPOSITION e ajuda didática. **Diagnóstico:** 160 handlers no XAML, **0 ausentes** no code-behind, **0 botões sem ação**, 39 `MenuItem` com handler — não havia wiring morto; o problema era **vocabulário ambíguo**. Aplicado: PREVIEW = `ESPELHO DA COMPOSITION`, COMPOSITION = `O QUE VAI À SAÍDA`, GO LIVE = ação (`VOLTAR` quando já em fullscreen), MATRIX = `linha=layer / coluna=cena` com legenda inline, ajuda em 8 seções com saltos contextuais (`Ajuda`/`Atalhos`/`DMX`). Contrato em `UiLabelContractTests` (3 testes). ADR em `DECISIONS.md`; fontes (Resolume + Microsoft Learn) em `REFERENCES.md`.
- **Validação:** build Release 0/0; suíte **176/176** em cópia isolada (`%LOCALAPPDATA%\Temp\opencode\vj-full-check`) porque o PID 21948 (instância elevada do app de teste SL3000/guitarra) travou o apphost em `bin/Release`; `Stop-Process` e `taskkill /F` negados pelo SO mesmo após autorização do usuário. **Nada commitado ainda.**
- **Diagnóstico vídeo × iluminação × 4 HDMI (somente-leitura):** isolamento confirmado — `Lighting-DMX` publica `SenderFrame` imutável e nunca lê universos vivos; render thread não faz I/O DMX; `LightingBandAnalyzer` é independente do analisador dos shaders. **Atenção operacional:** `PANIC` corta vídeo/FX/cinema, **não** corta a luz — use `LIGHTING BLACKOUT` na subjanela para escuridão total. `ProgramOut` e `Wall` são caminhos alternativos no mesmo FBO; escolha um por show. Porta `COM3` e UDP 6454/5568 não têm arbitragem.
- **Próximos cortes:** integrar o diagnóstico dos shaders/parâmetros que sumiram (agente dedicado), fechar I4 (68 tooltips) e I1 (inspector em 6 abas), sempre com build+teste por fatia.

### 2026-12-15 — `[IA-devin]` I1 fatia 1: inspector em abas contextuais

- **Pedido do usuário:** continuar a otimização da interface (README seção 4, item I1).
- **Entregue:** barra de abas **FONTES / MAPA / LUZ / SISTEMA** no topo do `// INSPECTOR`; grupos do scroll envolvidos em 6 `TabPanel*` (`Fontes`, `Mapa`, `Luz`, `Schedule`, `SistemaA`, `SistemaB`) com `Visibility` alternada por `ShowInspectorTab` — **nenhum `x:Name` movido** (ADR em `DECISIONS.md`). MAPA é a aba default (layers+matrix+mapping context). Menus `CfgOsc`/`CfgProgramOut`→sistema, `CfgLight`→luz, `CfgCamera`/`CfgKinect`→fontes via parâmetro `tab` de `OpenInspectorExpander`.
- **Validação:** build Debug limpo; suíte **178/178** em cópia isolada (`%TEMP%\vjs0le_tests`) — PID 21948 continua travando o apphost Release original. Contrato novo `InspectorTabsCoverEveryScrollSection` em `UiLabelContractTests`.
- **Próximas fatias I1:** subdividir SISTEMA (schedule/osc/wall/audio/saida) ou default contextual por workspace; a visão final (6 painéis reais com controles dentro) continua dependente de parser XAML/C# real — a tentativa caseira já falhou uma vez.
- **2026-12-15 (fatia 2, mesmo dia) — `[IA-devin]`:** SISTEMA subdividida → 5ª aba **SAÍDA** (audio reativo + monitor out/driver + saida/projetor); cabeçalho de abas em 2 linhas (coluna tem 252 px). **Aba contextual por workspace:** `_inspectorTabLive`/`_inspectorTabMapping` lembram a última aba por workspace LIVE/MAP, default MAPA; `WorkspaceModeBtn_Click` → `ApplyWorkspaceInspectorTab`. `CfgAudio_Click` → aba SAÍDA. Build limpo, suíte **179/179** (cópia isolada). Também nesta sessão: fix vídeo de pasta (exts do picker decodificadas no `MediaModule` + `MediaMode=Fit` no `VideoPick_Click` — commit `8337a8d`).
- **Working tree:** WIP de outras IAs intacto e **não commitado** (`LightingConfigWindow.*`, `DmxInput.cs`, `QlcInterop.cs`, `LightingInteropTests.cs`, `QlcExportTool.cs` — interop DMX schema v21). Este commit staged apenas `MainWindow.xaml`, `MainWindow.xaml.cs`, `UiLabelContractTests.cs` e docs.

### 2026-12-15 — `[IA-devin]` MIDI pads Fases C+D: preset APC + LED feedback

- **Entregue:** `MidiSettings.ApcPreset` + `MaybeSeedApcPreset`/`SeedApcMappings` (apc40/apc25/apcmini — pads, faders, cenas, selects; dedupe respeita learns) + `MaybeRefreshApcFeedback` (LEDs via note-on/off, throttle 250ms, diff-cache `_apcLedSent`). +4 testes `MidiModuleTests` (**211/211**).
- **⚠️ Não verificado em hardware:** endereçamento de LED é best-effort por protocolo público (APC mini mk2: canal=comportamento, 6=sólido; APC40: nota+canal do track). Se LEDs não acenderem ou acenderem errado, ajustar `MaybeRefreshApcFeedback` — não afeta nada além do feedback.
- **Fila:** I7 restante (`// handlers`, PROGRAM OUT, output transform, smokes, GL draw); validação física com APC real pendente do usuário.

### 2026-12-15 — `[IA-devin]` MIDI pads Fase B: grade // PADS no inspector

- **Entregue:** `LayerPadsPanel` (WrapPanel) na aba MAPA abaixo de // LAYERS; `RefreshLayerPads()` chamada no fim de `RefreshLayers()` e em `OnMidiMappingsChanged` (badge M). Pads por índice RAW; clique=toggle visibilidade, Shift+clique=selecionar via `SelectLayerByRawIndex` (dedup do OnMidiSelectLayer). Contrato novo em UiLabelContractTests (**207/207**).
- **Decisões de UX:** pad oculta continua visível/apagada (pode religar); seleção de layer oculta é impossível por natureza (não resolve em EditingLayers) — shift+clique em pad oculta é no-op.
- **Fila:** Fase C (auto-preset por device APC), Fase D (LED SysEx), I7 restante.

### 2026-12-15 — `[IA-devin]` MIDI pads Fase A (ADR-006)

- **Entregue:** ações `layer.visible`/`layer.select`/`layer.genmode.cycle` no `Apply()` do MidiModule + `SceneModule.ToggleLayerVisible`/`CycleLayerGenMode` (índice RAW — `EditingLayers` filtra ocultas) + `SelectLayerRequested`→`OnMidiSelectLayer` (raw→resolvido por Id) + 3 linhas por layer no MIDI MAP. Testes: +2 em SceneModuleTests (**206/206**).
- **Pesquisa registrada:** REFERENCES.md seção `2026-12-15-midi-pads` (openVJ, protocolo APC40 mkII, Phosphor, Verso).
- **Fases seguintes (fila do usuário — pads APC40/APC25):** B) pad grid na UI com thumbs/estado; C) auto-preset por device detectado; D) LED feedback SysEx. Pendente I7: `// handlers`, PROGRAM OUT, output transform, smokes, GL draw.

### 2026-12-15 — `[IA-devin]` I7 fatias 13–14: MainWindow.Mapping.cs + MainWindow.Panels.cs

- **Entregue:** MATRIX + mapping inspector → `MainWindow.Mapping.cs`; paineis vivos (XY pad, layers, transport, generativo, cinema, audio, readouts) → `MainWindow.Panels.cs` (~1610 linhas no total).
- **Validação:** suíte **204/204** em `%TEMP%\vjs0le_i4check`.
- **Restante:** `// handlers` (~7420→), PROGRAM OUT, output transform; fora do cluster: smokes (~2400–5560), GL draw, NDI/vídeo/kinect/midi/piano/wall, project open/save.

### 2026-12-15 — `[IA-devin]` I7 fatias 10–12: SceneUi + Scenes + Deck

- **Entregue:** `MainWindow.SceneUi.cs` (drag/resize preview + scene list + Take/Discard), `MainWindow.Scenes.cs` (CRUD cenas/layers), `MainWindow.Deck.cs` (transição, crossfader, faders, thumbs).
- **Validação:** suíte **204/204** em `%TEMP%\vjs0le_i4check`.
- **Aprendizado:** usings que os partials novos precisam além do template — `System.Windows.Media` (SolidColorBrush/Stretch/PixelFormats), aliases `Color`/`Orientation`/`FontFamily` (WinForms via ImplicitUsings gera ambiguidade), `Vj_S0le_0.Output` (OutputModule/WallCellRect), `Vj_S0le_0.Media.Imaging` (BitmapSource), `System.Globalization` quando `CultureInfo` é usado sem qualificar.
- **Restante no cluster:** MATRIX + mapping inspector (~6259→6710), LAYER XY pad (~6711→8280), handlers (~8280→), PROGRAM OUT, output transform. Fora: smokes, GL draw, NDI/vídeo/kinect/midi/piano/wall, project open/save.

### 2026-12-15 — `[IA-devin]` I7 fatia 9: MainWindow.ConsoleUi.cs

- **Entregue:** Console UI (~547 linhas) → `MainWindow.ConsoleUi.cs`.
- **Validação:** suíte **204/204** em `%TEMP%\vjs0le_i4check`.
- **Restante no cluster:** direct manipulation (~6259→6675), scene mgmt + LAYERS, DECK (strip/crossfader/opacity), LAYER XY pad, handlers, PROGRAM OUT, output transform — marcadores `----` seguem válidos (shift -547 a partir de 6806 antigo).

### 2026-12-15 — `[IA-devin]` I7 fatia 8: MainWindow.Inspector.cs

- **Entregue:** inspector tabs I1 + menu Configurações + `ApplyProjectToRuntime` + fingerprint (~176 linhas) → `MainWindow.Inspector.cs`.
- **Validação:** suíte **204/204** em `%TEMP%\vjs0le_i4check`.
- **Próximas fatias I7:** Console UI/deck/layers (~6259→fim, ~4000 linhas — subdividir por marcadores `----`), smokes (~2400–5560), GL draw + project open/save, NDI/vídeo local/kinect/midi/piano/wall smokes.

### 2026-12-15 — `[IA-devin]` I7 fatia 7: MainWindow.Menus.cs + ReadMainWindowCode

- **Entregue:** menus/devices/ajuda/opções (~178 linhas) → `MainWindow.Menus.cs` + `_devicesPopulating`. Testes de contrato agora leem todos os partials via `ReadMainWindowCode()` (glob `MainWindow*.cs`) — não precisam mais de update manual a cada fatia.
- **Validação:** suíte **204/204** em `%TEMP%\vjs0le_i4check`.
- **Próximas fatias I7:** inspector tabs + ApplyProjectToRuntime + fingerprint (~6436→6612 pré-extração), Console UI/deck/layers (cluster grande), smokes (~2500–5560), GL draw.

### 2026-12-15 — `[IA-devin]` I7 fatia 6: MainWindow.Recording.cs

- **Entregue:** bloco Recording (~227 linhas) → `MainWindow.Recording.cs`. `_recorder`/`_recordArg` ficaram no principal.
- **Validação:** suíte **204/204** em `%TEMP%\vjs0le_i4check`.
- **Próximas fatias I7:** menus/devices/opções (~6258→6612 pré-extração), Console UI/deck/layers (~6840→fim, cluster grande — subdividir), smokes (~2500–5560), GL draw + project open/save.

### 2026-12-15 — `[IA-devin]` I7 fatia 5: MainWindow.Tracking.cs

- **Entregue:** bloco TRACKING (~97 linhas) → `MainWindow.Tracking.cs` + `_syncingTrackingUi`. `_tracking` ficou no principal.
- **Validação:** suíte **204/204** em `%TEMP%\vjs0le_i4check`.
- **Próximas fatias I7:** Recording H.264 (~6710→, agora ~6610), Console UI/deck/layers (cluster grande), menu/devices/opções, áudio output.

### 2026-12-15 — `[IA-devin]` I7 fatia 4: MainWindow.Osc.cs

- **Entregue:** bloco `// OSC (Fase 19)` (~198 linhas) → `MainWindow.Osc.cs`, incluindo `_syncingOscUi` (uso exclusivo no painel). `_osc` ficou no principal — criado no boot e referenciado por outros domínios.
- **Validação:** suíte **204/204** em `%TEMP%\vjs0le_i4check`.
- **Próximas fatias I7:** Deck/transport (linhas ~7700+), Mapping/advanced output, mídia, GL draw/project open-save (bloco 6234+ no arquivo pré-extração).

### 2026-12-15 — `[IA-devin]` I7 fatia 3: MainWindow.Lighting.cs

- **Entregue:** bloco `// LIGHT` inteiro (~543 linhas, o maior restante) → `MainWindow.Lighting.cs`, incluindo os campos privados `_lightingSelected*`/`_*Signature`/`_syncingLightingUi`/`_lightingEditorKind` (verificado zero uso fora do bloco). Usings extras vs. template: `System.Globalization`, `Vj_S0le_0.Core`.
- **Validação:** suíte **204/204** em `%TEMP%\vjs0le_i4check`.
- **Próximas fatias I7:** OSC (~6579+, inclui `HandleOscCommand`), Deck/transport, Mapping/advanced output, mídia. Regra: checar usos externos dos campos privados antes de mover (grep fora do range).

### 2026-12-15 — `[IA-devin]` I7 fatia 2: MainWindow.Scheduler.cs

- **Entregue:** bloco `// SCHEDULE` inteiro (~276 linhas: handlers, editor, dias, lista, `SyncSchedulerUi`) → `MainWindow.Scheduler.cs`. Mesmo método da fatia 1.
- **Template dos novos partials (copiar daqui):** usings `System`, `System.Globalization` (se usar), `System.Linq`, `System.Windows`, `System.Windows.Controls` + aliases `Button`/`Brush`/`Brushes` (= `System.Windows.Media.*` — SEM eles `ImplicitUsings` resolve `Button`/`Brush` para WinForms e quebra) + `Vj_S0le_0.Project` se tocar settings.
- **Validação:** suíte **204/204** em `%TEMP%\vjs0le_i4check`.
- **Próximas fatias I7:** Lighting (~6311–6845, o maior bloco restante ~530 linhas), OSC, Deck/transport, Mapping.

### 2026-12-15 — `[IA-devin]` I7 fatia 1: split do code-behind (partial)

- **Pedido do usuário:** "continuar" → primeira fatia do **I7** (separação `MainWindow.xaml.cs` → partials por domínio).
- **Método que funcionou (diferente da tentativa anterior que falhou):** extração por **região contígua conhecida**, não parser caseiro — o cluster workspace inteiro (`WorkspaceModeBtn_Click`/`SetWorkspaceMode`/bloco I5/`RefreshWorkspaceMode`, 237 linhas) foi para **`MainWindow.Workspaces.cs`** com usings próprios + alias `Button` (obrigatório: `ImplicitUsings` traz `System.Windows.Forms` → `Button` ambíguo sem o alias, mesmo motivo do arquivo principal).
- **Contrato ajustado:** `UiWorkspaces_AreWired` agora lê `MainWindow.xaml.cs` + `MainWindow.Workspaces.cs` concatenados — futuros contratos de domínio devem fazer o mesmo.
- **Validação:** suíte **204/204** em cópia isolada `%TEMP%\vjs0le_i4check` (app Debug aberto trava apphost local).
- **Próximas fatias I7 sugeridas (mesmo método):** Lighting (~Sync*/Refresh*Lighting*), Scheduler, OSC, Deck/transport — sempre região contígua + build+suíte por fatia. Cuidado: métodos chamados de XAML (`Click=`) podem ficar em qualquer partial; não mover campos.
- **Fila restante:** I6 (alto risco), I9 (media browser), I4 LightingConfigWindow (WIP alheio).

### 2026-12-15 — `[IA-devin]` I4 continuação: tooltips em controles de code-behind

- **Pedido do usuário:** "continuar" → varredura dos controles criados em código (`new Button` etc. no `MainWindow.xaml.cs`) — os 5 botões + 1 slider sem tooltip ganharam texto (dias do scheduler, × de agendamento/saída DMX/patch DMX, cenas do video wall, slider do deck).
- **Estado do I4:** `MainWindow` 100 % (XAML + code-behind); `LightingConfigWindow` ~46 pendentes ainda bloqueados pelo WIP de interop não commitado.
- **Nota operacional:** o app Debug aberto pelo usuário (PID 8084) trava o apphost Debug — build local falha na cópia do .exe; validei em cópia isolada `%TEMP%\vjs0le_i4check` (204/204). O código compila limpo (dll em obj/).
- **Próximos cortes:** I6 (painéis flutuantes — alto risco), I7 (split code-behind — precisa parser C# real), I9 (media browser), I4 LightingConfigWindow quando o WIP assentar.

### 2026-12-15 — `[IA-devin]` I5: workspaces de layout (schema v24)

- **Pedido do usuário:** "continuar" → executado **I5** (maior fatia até aqui: schema + UI + persistência).
- **Entregue:** seção `ui` no projeto (**schema v24**): `active_workspace` + `workspaces[]` com modo console, abas do inspector por modo LIVE/MAP e `IsExpanded` dos 11 Expanders nomeados (3 anônimos ganharam `x:Name`). Linha `LAYOUT` no inspector: ComboBox com **4 presets embutidos** (PERFORMANCE/SETUP/MIX/MINIMAL) + **SALVAR** (captura arranjo atual → `WS1..n`) + **×** (remove só salvos). `SetWorkspaceMode` extraído do `WorkspaceModeBtn_Click` para reuso. `RestoreUiWorkspace` em `ApplyProjectToRuntime` reaplica o último layout ao abrir o projeto. ADR-005.
- **Decisões de escopo:** "tamanho dos painéis" ficou fora (sem splitters hoje); presets embutidos não persistem nem removem; chaves ausentes no dict de expanders = fechado (preset define arranjo inteiro).
- **Validação:** build Debug limpo; suíte **204/204** em Debug (Release segue travado pelo app aberto). Contrato `UiWorkspaces_AreWired`; `ProjectDocumentTests` schema 23→24.
- **Cuidados p/ próxima IA:** `RefreshWorkspaceCombo`/`ApplyWorkspaceLayout` usam `_workspaceUiSyncing` para não reentrar no `SelectionChanged`; `Ui` pode ser null em docs antigos → sempre `??= new UiSettings()` antes de tocar.
- **Próximos cortes:** I4 restante na LightingConfigWindow (após WIP), I6 painéis flutuantes (alto risco — fase 2 do I5), I7 split do code-behind (precisa parser C# real), I9 media browser.

### 2026-12-15 — `[IA-devin]` I3: cor = escopo nos faders

- **Pedido do usuário:** "proximo" (após I2) → executado o próximo item de menor risco da fila: **I3**.
- **Entregue (só XAML, zero lógica):** tick `Rectangle` 3×9 antes dos rótulos — LAYER OPACITY=`Acc` (ciano), SURFACE OPACITY=`Mag`, SLICE OPACITY=`Amber`, MASTER (deck + // LIGHT) e SENS (// LIGHT)=`Text`. Piano SENSIBILIDADE ficou de fora de propósito (mostra "0.020", não "100%" — fora da ambiguidade original).
- **Teste:** `OpacityFaders_HaveScopeColorTicks` — pega o `Fill="{StaticResource …}"` mais próximo antes de cada rótulo e exige o brush do escopo (pega regressão de cor trocada). Bug do próprio teste corrigido na 1ª rodada (`}` vs `"` no parse do brush).
- **Validação:** suíte **203/203** em Debug (Release ainda travado pelo app aberto).
- **Próximos cortes:** I4 restante na LightingConfigWindow (após WIP), I5 workspaces salvos (schema novo — decidir versão), I6/I7/I9 backlog.

### 2026-12-15 — `[IA-devin]` I2: MATRIX coluna = trigger (TAKE)

- **Pedido do usuário:** "siga com o I2".
- **Decisão:** cabeçalho de coluna da `// MATRIX` virou o **trigger do look** — `MatrixColumnHeader_Click` → `_scenes.SwitchTo(idx)` (mesmo caminho do TAKE: commita drafts, crossfade, audição ressincroniza). Células/lista/deck **permanecem em audição** — preparar cena não sumiu, o disparo de 1 clique é que passou a existir na coluna (spec I2 / Resolume column trigger).
- **Inconsistência corrigida de graça:** a legenda inline e a ajuda já diziam "clique no topo **ativa** a cena", mas o handler auditava — texto agora bate com o comportamento.
- **Validação:** build Debug limpo; suíte **202/202** em **Debug** (Release bloqueado de novo — app aberto PID 21088 trava o apphost; não matei, é instância do usuário). Contrato novo `MatrixColumnHeader_IsTheLookTrigger`.
- **Próximos cortes:** I4 restante na LightingConfigWindow (após WIP), I3 (escopo layer≠clip — cores nos faders), I5 workspaces.

### 2026-12-15 — `[IA-devin]` I4: tooltips 100 % no MainWindow.xaml

- **Pedido do usuário:** "continuar com otimização da interface sem estragar nada".
- **Entregue:** varredura automatizada dos controles interativos sem `ToolTip` — `MainWindow.xaml` tinha 17 pendentes reais (o `ToggleButton` dentro do `ControlTemplate` do ComboBox é parte de template, não controle — ficou de fora). Adicionados tooltips em: 4 `MenuItem` (Opções, Video Wall, Shader, Generativo), 11 `Expander` de seção (NDI/Kinect/Schedule/Light/OSC/Wall/ProgramOut/Correção de cor/Monitor Out/Saída-Projetor/Piano) e 2 botões de fechar overlay (drivers ✕, ajuda X). Textos descritivos no mesmo estilo do arquivo.
- **Não tocado (conflito evitado):** `LightingConfigWindow.xaml` tem ~46 controles sem tooltip, mas está em **WIP ativo de outra IA** (interop DMX/QLC não commitado) — mexer lá arriscaria conflito. I4 fecha de vez quando esse WIP assentar.
- **Validação:** build Debug limpo (0 avisos/0 erros); suíte **201/201** em Release (agora compilou — o apphost destravou). Aviso `xUnit1013` em `QlcExportTool.cs` é do WIP alheio, não meu.
- **Próximos cortes:** I4 na LightingConfigWindow (após WIP), I2 (Grid Columns × Layers — coluna = trigger), subdivisões restantes de I1.

### 2026-12-15 — `[IA-devin]` layers add/remove + LAYER SHADER (schema v22)

- **Pedido do usuário:** "separar os shaders por layers e columnas com possibilidade de adicionar e restar layers" — modelo Arena (preview editável → TAKE p/ composition ficou para a **Fatia C**, ainda não iniciada).
- **Fatia A (commit `9954707`):** botões +/− em `// LAYERS`, `SceneModule.AddLayer`/`RemoveLayer`, `EmptyMediaSource` (placeholder transparente 2×2 — layer vazia resolve e aparece na lista/matrix/inspector). Suíte 182/182.
- **Fatia B (este commit, schema v22):** `LayerData.GenMode` + combo **LAYER SHADER** no inspector + `SceneModule.SetLayerGenMode` + render `DrawSceneLayer`/`DrawGenLayerClip` — shader generativo por layer via **FBO privado** (aspecto do rect, 512px max, programa compartilhado no `_wallGenPrograms`, seed estável por layer). Cobre composition/crossfade/wall; feedback rejeitado por layer (precisa do ping-pong global) → fallback p/ mídia. ADR em `DECISIONS.md`; pesquisa Resolume FFGL/TouchDesigner em `REFERENCES.md`.
- **Validação:** build Debug limpo; suíte **186/186** em cópia isolada (`%TEMP%\vjs0le_tests`). 4 testes novos (setter, roundtrip, sanitização no load, contrato UI↔render).
- **Pendente — Fatia C (próxima):** modelo Arena — preview editável (draft) separado da composition com TAKE explícito. Hoje PREVIEW é espelho não-commitado da COMPOSITION (contrato testado) — a fatia vai precisar de decisão de arquitetura (draft scene vs overlay de edição) e ADR antes de codar.
- **Working tree:** WIP de outras IAs continua intacto e não commitado (`LightingConfigWindow.*`, `DmxInput.cs`, `QlcInterop.cs`, `LightingInteropTests.cs`, `QlcExportTool.cs`).

### 2026-12-15 — `[IA-devin]` Fatia C: modelo Arena — audição de cena + TAKE

- **Decisões do usuário (ask):** "Cena em audição (Arena real)" — PREVIEW mostra cena não-ativa sendo preparada; COMPOSITION segue na ativa. "Seleção separada de ativação" — clique = preview+edição; TAKE = gesto separado.
- **Entregue:**
  - `SceneModule`: `_editingSceneIndex` + `EditingSceneIndex`/`EditingLayers`/`PreviewDiverges`/`SetEditingScene`; `FindLayerData(sceneIndex,…)` generalizado; **todos os setters de layer** (`SetLayerOpacity`/`SetLayerRect`/`SetLayerGenMode`/`MoveLayer`/`AddLayer`/`RemoveLayer`/`SetLayerTransport`, overloads SceneLayer e índice) miram `EditingSceneIndex`; `RefreshAfterEdit` só reconstrói `_layers` quando a editada é a ativa; `SwitchTo` move o foco de audição (TAKE ressincroniza); `AddScene`/`RemoveScene`/`Reapply` mantêm o índice válido.
  - `RenderModule`: `MirrorOrRenderPreview` nos 2 call sites do mirror — com `PreviewDiverges` roda `RenderAuditionPreview` (`EditingLayers` + generative c/ `GenModeForScene` + shader no `_masterFbo`); sem divergência, mirror inalterado. Comentário do gate `CaptureMonitorFrames` atualizado (preview pode ser audição, não só espelho).
  - `MainWindow`: `SceneBtn_Click`/`MatrixCell_Click` → `SetEditingScene` (era `SwitchTo`); botão **TAKE → Cnn** no card PREVIEW (visível só divergindo); tag "CENA EM AUDIÇÃO"/"ESPELHO DA COMPOSITION" dinâmica; cena auditada `▸`/`· PV` na lista+deck; inspector/faders/transport/matrix/`FindVideoLayer`/mapping route operam sobre `EditingLayers`.
- **Validação:** build Debug limpo; suíte **189/189** em cópia isolada (`%TEMP%\vjs0le_tests`) — 3 testes novos em `SceneModuleTests` (audição+setters+TAKE, AddLayer default, RemoveScene clamp). ADR-002 adendo em `DECISIONS.md`; referência Arena on-deck em `REFERENCES.md`.
- **Notas:** gestos de programa (teclas 1–9, prev/next, OSC `/vj/scene`, `AddSceneBtn`→SwitchTo) continuam TAKE direto e a audição acompanha. WIP das outras IAs segue não commitado.
- **Próximas fatias possíveis:** validação física do fluxo audição→TAKE; "draft de layer" (cópia isolada da cena, modelo OBS Studio Mode) se o usuário quiser edições descartáveis; I4 (68 tooltips).

### 2026-12-15 — `[IA-devin]` draft descartável por layer (OBS Studio Mode)

- **Decisões do usuário (ask):** draft **por layer individual** (opacidade/rect/gen_mode em overlay descartável — transporte/mídia/visibilidade seguem diretos); **TAKE confirma, DESCARTAR cancela**.
- **Entregue:**
  - `LayerData.Clone()` (POCO em `ProjectDocument.cs`) + `SceneModule._layerDrafts` (`Dictionary<LayerData.Id, LayerData>`) bound ao `SceneData.Id` da cena auditada; `EditingLayers` aplica drafts **depois** de `LayersForScene` → wall/programa nunca veem rascunho.
  - Setters visuais (`SetLayerOpacity`/`SetLayerRect`/`SetLayerGenMode`, overloads SceneLayer e índice) roteiam via `ResolveVisualEditTarget` → draft quando `PreviewDiverges`; `PendingDraftCount`/`HasLayerDraft`/`DiscardLayerDrafts`/`CommitLayerDrafts`.
  - `SwitchTo`: `CommitLayerDrafts(index)` roda **antes** de `Commit(index)` (bug pego pelo teste — rebuild lia LayerData pré-draft); take em cena ≠ auditada descarta; `SetEditingScene`/`Reapply`/`RemoveScene` descartam drafts órfãos.
  - UI: botão **↺ DESCARTAR** no card PREVIEW (só com rascunhos pendentes); TAKE mostra `+N✎`; linhas de layer com draft ganham `✎`; tag do monitor conta drafts.
- **Validação:** build limpo; suíte **192/192** (3 testes novos + teste de audição reescrito p/ semântica draft). ADR-002 adendo 2 em `DECISIONS.md`; fontes OBS Studio Mode já estavam em `REFERENCES.md`.
- **Próximo passo combinado:** **validação física** do fluxo audição→draft→TAKE/DESCARTAR no app (PID elevado segue travando o apphost Release — usuário precisa fechar/reabrir).
- **Validação física (mesma sessão, pós-restart):** usuário reportou "vídeo da pasta não aparece como vídeo; webcam HD User Facing + shaders sobrepõem sem coerência; não dá para separar por layer". Diagnóstico via log+projeto: generative global `acid` (alpha 0,79) ligado cobrindo o frame inteiro — layers normais (webcam fullscreen embaixo, vídeo ½ dir. em cima). Entregue **overlays de layer bounds** nos monitores PREVIEW/COMPOSITION (padrão OBS bounding box: todas as layers com contorno fino, selecionada brilhante+etiqueta, draft tracejado) + **badge FX âmbar** quando GEN/SHADER global está on. WPF puro, não toca GL. Suíte **193/193**.
- **Segunda rodada (mesmo dia):** usuário reforçou — "não tem como compor/misturar por layers/colunas como Resolume/MadMapper; vídeo sai distorcido; não entende como compor desde o preview". Entregue: (a) **`fit_mode` por layer — schema v23** (`fit`/`cover`/`stretch`, null=herda MediaMode global; `MediaMode` era GLOBAL — causa raiz da distorção quando o modo não serve à layer); combo LAYER FIT no inspector, `SetLayerFitMode` draftável, `GetLayerQuad`/`GetSourceFraming` por layer. (b) **Bounds arrastáveis no PREVIEW** — layer selecionada move/redimensiona por drag (8 handles), clique no contorno de outra seleciona; escreve via `SetLayerRect` → draft-aware. Bug pego por teste: `continue` do gen_mode em ProjectStore pulava normalização de fit_mode. Suíte **197/197**. **Pendente:** validação física do drag + fit no app; se "distorcido" persistir com fit=fit, investigar cor NV12 (log mostrou `bt709=False`).
- **Terceira rodada (mesmo dia):** usuário pediu "opção para sair do vídeo" + reportou distorção persistente. Entregue **EJECT**: botão na transport strip → `SceneModule.EjectLayerMedia` limpa `MediaUri`+`AudioEnabled`, **dropa o draft da layer** (clone `LayerData` carrega `MediaUri` — sem o drop o preview ressuscitaria o clipe), libera device source se ninguém mais usa; layer vira EMPTY/GEN com rect/shader/nome preservados ("unload clip" do Resolume). Op estrutural — commita direto em audição. Testes: 2 novos. Suíte **199/199**. **Distinção pendente:** geometria de fit/cover/stretch auditada e correta; resta saber O QUE é "distorcido" no vídeo do usuário — sem rotação no tkhd (matrix identidade, verificado no MP4), suspeitas restantes: SAR/pixel-aspect não lido (`MF_MT_PIXEL_ASPECT_RATIO` definido mas nunca consultado), cor BT.601 vs 709 (`bt709=False` no log — se o arquivo for 709 as cores saem erradas), ou FX global ainda ligado. **Próximo:** pedir print/descrição do distorcido + considerar ler PAR no `MediaFoundationVideoSource` se confirmado.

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
- **Em implementação (software base):** Fase 16 — Iluminação (LightingModule, Art-Net/sACN/serial, pixel maps → ESP32/WLED, UI // LIGHT, schema v17). Pendentes: fixture editor, MIDI learn p/ canais, DDP, validação com hardware real.
- **Em implementação (software; hardware pendente):** Fase 17 — Profundidade (`kinect_depth` no tracking + estudo RealSense documentado). Pendentes: `kinect:player`/`rawdepth` com pessoa real, device RealSense físico se adquirido.
- **Em implementação (software; hardware pendente):** Fase 18 — Point Cloud (modo generativo `pointcloud`). Pendentes: `kinect:rgbd` no bridge, textura `u_depth` p/ shaders, point cloud de frames depth reais.
- **Em implementação (software; validação externa pendente):** Fase 19 — Interoperabilidade (ponte OSC `/vj/*` bidirecional, schema v18, UI // OSC). Pendentes: validação com TouchDesigner/Ableton/Resolume, signals de piano/mapping/wall, Spout/Syphon.
- **Em implementação (software; validação ao vivo pendente):** Fase 21 — Instrumento Audiovisual (`SignalBusCore` port do Ctrl-v-0 → uniforms/MIDI/OSC). **HD User Facing validada ao vivo (2026-12-10)**: 53.848 datagramas OSC/90s, `/vj/signal/*` reativos (energy 0,74, zones diferenciadas, speed 1,0). Pendentes: validação Kinect (`kinect_depth`/`skeleton`) e EOS Webcam Utility, ASIO/síntese interna (P2), zona→nota no PianoModule.
- **Em implementação (software; validação ao vivo pendente):** Fase 22 — Video local com áudio (`VideoAudioBus` + file picker + `audio_enabled` schema v19). Pendentes: validar com vídeo real, toggle por layer, syncoffset, deck/playlist.
- **Planejadas:** — (19 e 21 iniciadas); **usuário autorizou iniciar ANTES dos gates do MVP** (2026-12-10 — "fase 16,17,18,19" + "pode iniciar" + "continuar fase 17 deixar pendente validações de hardware" + "continuar").
- **Gates físicos prioritários:** Gate A (medição PresentMon/fotodiodo/quads), Gate E (wall 2x2 com 4 telas), Kinect físico (seated/near-range + mic), câmera + sintetizador, áudio real, LTC de equipamento real.
- **Extensões generativas:** `rotoscope` (aquarela/linhas/gotas, referência Rotroscop-Art) e `signals` (silhueta abstrata/zones 3x2, referência Circle-000).

---

## ⚠️ Bloqueio conhecido — Kinect v1 não conversa diretamente com .NET moderno

O sensor está **fisicamente OK** (`Kinect for Windows Camera`, `Audio Array
Control`, `Security Control`; `Connected`/`IsRunning` via SDK). O
`Microsoft.Kinect.dll` (SDK v1.8) carrega em .NET moderno, mas **falha ao ler o
esqueleto**:

```
TypeLoadException: Could not load type
'System.Diagnostics.Eventing.EventDescriptor' from assembly 'System.Core, v4.0.0.0'
```

Causa: o SDK é compilado contra .NET Framework (usa `EventDescriptor`), que não
existe no .NET moderno. O código novo (`Kinect` folder + `KinectModule`)
**degrada honestamente** para `unavailable:…` em vez de derrubar o app, e a
referência ao assembly é condicional (`Exists(...)` no `.csproj`): CI e
máquinas sem SDK continuam compilando.

Saídas possíveis, em ordem de custo:
1. **Bridge out-of-process** — processo nativo que usa `NuiApi` e publica
   esqueleto em JSON/OSC (padrão da comunidade; `REFERENCES.md`). FEITO.
2. **Cliente OSC nativo** — falar com Kinect v2/libfreenect/OSCEleton.
3. **Reescrever o sensor em .NET** — inviável; o driver não é público.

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

### Reatividade simbólica — sym/scale/speed (extensão `[IA-minimax]` 2026-12-14)
- **Motivação:** o pipeline reativo (`u_audio_low/mid/high` etc.) já estava em produção, mas faltava um par simbólico (symmetry/scale/speed) que dá leitura imediata — "grave → espelha, vocal → engrossa, agudo → acelera". Convenção padrão em Resolume, VDMX, ISF, Hydra, mapeada banda→efeito perceptual (não posição espectral).
- **Helper testável `Vj_S0le_0.Audio.AudioReactiveUniforms.Compute`** (`Audio/AudioReactiveUniforms.cs`): formula única `lowBand*react` → `symmetry`, `midBand*react` → `scale`, `highBand*react` → `speed`, com chão de 0.15 quando áudio ausente (shader não congela), clamp em 0..1, escala pela `ReactivityScale` global. Mesmo helper nas duas pass de render (`DrawShader` + `SetGenerativeUniforms`) — fórmula única, side-effect-free, 100% coberta por testes.
- **Aplicação sem exceção nos 6 shaders da `ShaderLibrary/`** (plasma/audio-rings/blob-field/video-datamosh/video-pointcloud/isf-gradient): cada um consome os 3 uniforms de forma idiomática — plasma vira caleidoscópio angular nos graves, anéis dobram em gomos, blob-field espelha o grid, datamosh acelera o tear, pointcloud vira flor radial, isf-gradient ganha fold de phaseVec. Lista exaustiva em `DECISIONS.md` (ADR da escolha).
- **Testes de regressão:** `AudioReactiveUniformTests` (7 casos — pino do mapping, chão, reatividade, clamp, idle estável) e `ShaderUniformContractTests` (2 casos — regra "todo shader da `ShaderLibrary/` declara os 3 uniforms" para que um shader novo sem a contract falhe o build em vez de ficar visualmente inerte).
- **Decisões registradas:** `REFERENCES.md` ganhou seção sobre o padrão Low/Mid/High → sym/scale/speed em projetos VJ de referência. `DECISIONS.md` (ADR-XXX) com a justificativa da escolha.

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

---

- **UI — rodada deck/floats FECHADA (2026-12-15, `[IA-devin]`):** // CLIPS · DECK (deck primario, drag&drop, thumbnails de imagem, cores por botao direito, Shift+drag resize), MEDIA BANK, paineis flutuantes persistidos (schema v25 + clamp ao desktop virtual). Backlog restante de UI: thumbnails de VIDEO por layer (exige decoder — custo/beneficio ruim hoje), subdivisao semantica do nucleo ~2.9k linhas do MainWindow.xaml.cs (opcional, risco medio), I4 LightingConfigWindow aguardando commit do WIP alheio.

## 💡 Sugestões

- **`precolombian` 2027-01-01 — proximos passos:** (1) artefato NaN intermitente do compilador NVIDIA: testar em outros drivers e, se necessario, bisseccao por build removendo um bloco por vez do tail (droste/braid/base/coroa/ribs/sweep/zone) com rajada em silencio; (2) guarda de NaN na saida so' faz sentido se o compilador nao dobrar o teste (o truque com `+-u_alpha` foi dobrado); (3) explorar abertura das fissuras por `u_bands[12]` (cada banda abrindo uma faixa de pecas) e `u_sig_zone[6]` por zona; (4) validacao visual na TV e sonda fisica.

- **`audio-spectrum.fs` 2027-01-01 — proximos passos:** (1) validar na TV em show real com musica de verdade (baixo/medio/agudo) e camera (HD/EOS/NDI/Kinect) ligada; (2) rodar `gdiwatch`/`dupprobe` para provar conteudo continuo na saida fisica; (3) medir `frames/10s` em ambiente de 60 Hz real; (4) opcional: variantes de palco por preset (ex.: PCB mais denso, sem dock de 12 pads) sem quebrar o contrato de `u_audio_bands[12]`; (5) opcional: suavizar a densidade quando todas as bandas estao altas (AGC visual) para manter clusters legiveis em musicas muito densas; (6) se o custo do loop de 3 slots x 3 cascas pesar em GPU fraca, avaliar 2 slots vizinhos com early-out via `if` (nao `continue`) e medir `passes shader-fx`.

- **Pos-pendencias #1-#15 (2027-01-01):** (1) repetir smoke fisico `--program-out --out-screen=1 --smoke-seconds 26` + sonda `gdiwatch`/`dupprobe` para reconfirmar a regra de ouro da Tela Cheia apos os refactors; (2) validar visualmente o painel flutuante (`FloatWindow` em XAML: tema, ScrollViewer e bounds lembrados); (3) extrair helpers de parse de CLI/smokes restantes em `MainWindow.Smokes*.cs` se o arquivo voltar a crescer; (4) import CSV do grandMA: mapear tipos do CSV para a biblioteca (`QlcInterop` hoje usa `ModeFor("RGB", channels)`) e mostrar linhas rejeitadas numa grade antes de importar; (5) quando houver motivo, migrar o bool geral `_uiSync` (Cinema/Deck/GlDraw/LayerPads) para uma area de `UiSyncState` — hoje separado de proposito; (6) transformar o status de import em dialogo com lista rolavel quando houver >3 linhas invalidas.

- **Shaders "S" 2026-12-29 — próximos passos:** (1) validar visualmente na TV as 7 opções em show real (e com NDI/Kinect físico) — a prova de Tela Cheia foi com plasma e datamosh; (2) criar um smoke que exercite `layer-fx.frag` no caminho de layer FX (`DrawLayerFsPass`, com `u_input`), hoje só o caminho global foi compilado/rodado; (3) sonda A/B de custo GPU por shader (ex.: `--shader <x>` 10s + `[PERF] frames`) para detectar regressões de performance na biblioteca; (4) levar o AA por `fwidth` e os motivos de terraço/contorno aos demais shaders da biblioteca (`audio-rings`, `audio-trio-reactive`, `blob-field`, `chakana`, `fractal-warp`, `tunnel`) e considerar paleta andina compartilhada; (5) explorar cor da câmera guiando a paleta (amostra de cor média → deslocamento de matiz) de forma opcional e barata; (6) repetir a sonda física `gdiwatch`/`dupprobe` na entrega seguinte que tocar na saída.

- **Pós-fix das travas da Tela Cheia 2026-12-29:** (1) qualquer novo `TryAcquireLatestFrame()`/`VideoMediaFrame` no código deve seguir a mesma regra: `Dispose` explícito de `SoftwareBitmap`/`Direct3DSurface` (o `MediaFrameReference` não libera) — vale revisar `TrackingModule`/smokes se algum dia usarem `MediaFrameReader` próprio; (2) adicionar telemetria opcional no log `[Media]` de frames entregues por segundo da webcam (ajuda a detectar pool-stall no futuro; hoje o sintoma já é evidente no `[PERF]`/na tela); (3) conferir o "bug na imagem" relatado pelo artista (se não era o congelamento/rajada): capturar o quadro da TV e comparar com o `frame` do presenter; (4) automatizar a regra de ouro de desempenho da Tela Cheia com um job de perf (manual/noturno): smoke `--program-out --out-screen=1 --smoke-seconds 26` + sonda na TV, falhando se `gdi_present gap_max > 50ms` ou se houver gap > 1s.

- **Interface 2026-12-28 — próximos passos:** (1) validar no palco tela cheia + Video Wall 2×2 (ref. Resolume layouts: ocultar painéis não usados e salvar layouts por workspace — o projeto já guarda workspaces em `ui`; próximo nível seria salvar largura de colunas/painéis + aba por workspace); (2) criar templates escuros implícitos para `Slider`, `CheckBox` e `Expander` (hoje o Wall usa `ThinSlider` mas `Expander` e sliders nativos em outras janelas ainda podem puxar o template Aero do sistema); (3) migrar o `_uiTimer` de 500 ms para refresh dirigido a evento (propriedades/invalidate por painel) para resposta imediata sem custo periódico; (4) medir perfil da thread de UI em cena pesada (vídeo 1080p + shader + Kinect) com o refresh seletivo novo e comparar com `[PERF] update_ms`; (5) revisar contraste/labels de todas as abas do inspetor (Lei de Fitts/Hick e 4,5:1) após o padronizado `//` — conferir se nenhum título antigo sobrou em logs/ajuda; (6) o fingerprint cacheado depende de `MarkDirty`/`Replace` — ao criar novas mutações diretas em `ProjectDocument`, chamar `MarkDirty` (ou expor `ProjectModule.Touch`).

- **Pós-remoção do painel `// TRACKING` 2026-12-28:** (1) o tracking genérico segue configurável só por JSON/API (`tracking.enabled`, `tracking.source`, `tracking.midi_channel`, `tracking.smoothing`, `tracking.webcam`); se o artista precisar de controle ao vivo, considerar um painel dedicado mínimo ou atalhos (ex.: tecla para ligar/desligar e trocar fonte) — exige ADR e cuidado para não reintroduzir poluição visual; (2) validar em show real que projetos existentes continuam alimentando `u_tracking_*`/OSC/MIDI/iluminação sem o painel (smoke `--smoke-tracking` já cobre `synthetic`/`webcam_motion`/`kinect_depth`); (3) os textos históricos em `CHANGELOG.md`/`DECISIONS.md`/`ROADMAP.md`/`AI_HANDOFF.md` que citam o painel `// TRACKING` foram mantidos como registro cronológico — não são UI ativa.

- **Pós-remoção do Hand Tracking 2026-12-28 (próximos passos):** (1) validar visualmente no painel TRACKING que as fontes restantes (`kinect: body`, `kinect: depth`, `webcam: motion`) e o status ao vivo continuam como esperado, e que projetos antigos abrem com o aviso `tracking.source 'hand_osc' -> kinect_skeleton`; (2) opcional: rodar um normalizador de projeto para limpar campos legados inertes (`finger_mode`, `finger_flip`, `show_skeleton`) do `projects/kinect-check.vjs0le.json` (preservado intocado por ser projeto do artista) — hoje são ignorados/descartados ao salvar e não afetam runtime; (3) se no futuro quiserem tracking de mãos sem Python, reavaliar com ADR próprio (a decisão atual foi remover por completo, não trocar a implementação); (4) ganho de render já obtido: 9 uniforms `u_finger_*` a menos por frame e 9 locations a menos registradas no `CacheShaderUniforms`; os 11 `.fs` compilam em GL nos 4.6 da NVIDIA (teste manual via projeto temporário fora do repo — um smoke de biblioteca completa seria útil se quiserem automatizar).

- **Tela cheia / vblank 2026-12-28 — próximos passos:** (1) validar visualmente na TV (`\\.\DISPLAY5`) com vídeo em movimento — o log já mostra 1:1 (`frames=601/10s`, `gap_max=20ms`, `vblank=on`); (2) se quiser eliminar a latência de ~1 frame adicionada pelo wait do vblank no presenter, avaliar um swapchain flip com `Present(1)` no HWND filho (a sonda `var` mostrou Present(1) válido em janela com 2 buffers sem cópia ~16,37ms) — exige `Vortice.Direct3D11`/`Vortice.DXGI` como NuGet novo, então só com ADR; (3) para displays com refresh não múltiplo do alvo o lockstep arredonda para o vblank mais próximo (72fps em 144Hz/alvo 60) — se o artista preferir teto rígido, trocar o arredondamento por piso no `WaitSyncedToVBlank`; (4) medir cena pesada em lockstep e confirmar que tick > 16,7ms só repete o frame (não acumula atraso) — o pacer reancora `due` no agora.

- **Performance 2026-12-28 — próximos ganhos:** (1) saída 60fps+ sem readback GPU→CPU: interop `D3DImage`/`wglShareLists` ou DirectComposition com swapchain própria (ROADMAP; eliminaria `ReadPixels`/`BitBlt` do program-out e do preview); (2) medir cena pesada (vídeo 1080p + shader + Kinect) a 60fps para calibrar o `ProgramCaptureTargetMaxDim` (hoje 1920; 4K cai em upscale COLORONCOLOR); (3) `_uiTimer` a 500ms foi mantido do WIP — se a UI parecer lenta no operador, criar refresh dirigido a evento para os painéis em vez de baixar o timer; (4) o loop `OnRenderTimerTick` ainda mede `tick_ms` com `Environment.TickCount64` (quantizado — só diagnóstico), migrar para QPC se for usado em decisões.

- **Distribuição (2026-12-22):** validar o ZIP self-contained em laptop Windows limpo; depois avaliar assinatura Authenticode, verificação SHA-256 e publicação CI. ARM64 só deve ser anunciado após build e teste nativos. O instalador atual é por utilizador e não requer admin.

- Splitter 2×2 validado em três superfícies. O gate de quatro saídas independentes permanece aberto.

- Gate de vídeo local concluído nesta máquina com MP4 real. Conferir projeção e saídas físicas quando disponíveis.

- Depth e Color Point Cloud foram observados com Kinect físico. A ponte reprojeta os pontos em uma imagem 2D. RGBD alinhado como dados independentes permanece pendente.

- Gates rawdepth e Player Index concluídos. A silhueta do Player Index foi observada na saída do aplicativo.


- Validar visualmente a janela de prévias e a aplicação à camada em uma sessão de performance. O smoke `--smoke-effect-preview` verifica a renderização de dois modos sem mudar o modo global.


- Validar `depth-fog.fs` com Kinect rawdepth real e registrar latência, orientação e disponibilidade da textura. Conferir o preset 3×2 com uma saída MIDI real.
- Avaliar prévias de FX e o comportamento de cadeias por layer antes de alterar o schema de projetos existentes.


- **Interface:** validar a leitura em 768p e 125% de escala. Avaliar uma opção de tamanho de texto ajustável após a validação do artista.

- **Playlist de pasta — extensões possíveis (2026-12-18):** (1) ordem `random`/`backward` além da sequencial; (2) playlist montada do MEDIA BANK em vez de pasta no disco; (3) crossfade entre clipes consecutivos da playlist (hoje é corte seco no fim da região); (4) indicador na transport bar de "clip X de N da playlist".
- **P2 fechado (2026-12-18):** o probe de 1 pixel foi trocado por grade 3×3 na composição, depois do frame inteiro; `pointcloud` agora dá `lit>0`. Sugestões derivadas: (1) revisar o limiar `luma > 8` se algum look religiousmente escuro ainda for classificado como preto — medir antes de mexer, porque o limiar é compartilhado com `ProbeFrame`; (2) considerar incluir o modo generativo ao lado de cada probe no log `SMOKE-SUMMARY` (hoje os probes vêm agregados, sem rótulo); (3) repetir o smoke generativo no `bin/Release` canônico quando os PIDs zumbis liberarem.
- **Fatia 2 — Release canônico:** recompilar o `bin/Release` original após os PIDs zumbis 26436/17068 liberarem (ou após reinício) e repetir o smoke de webcam uma vez no executável do repositório; a validação 2/2 rodou na árvore isolada com o mesmo código-fonte.
- **Vídeo local — PAR/DAR:** se um clip do usuário ainda ficar deformado depois do fix por layer, reproduzir com esse arquivo e comparar resolução de pixels com DAR/PAR do stream; WPF `NaturalVideoWidth` fornece pixel width e a doc MF exige PAR ao apresentar pixel não quadrado. Não adicionar um segundo decoder sem medições do arquivo.
- **Clip Grid / pads:** revisar em 768p e 125% DPI, teclado e shows com mais de 8 cenas; avaliar preview de frame de vídeo nos pads só depois de medir custo de decode/thumbnail para não competir com o render em tempo real.
- **Interop DMX/QLC+ (2026-12-15):** revisar no QLC+ 4.10.5b o .qxw exportado para sACN, especialmente multicast de universos >255; opcionalmente enriquecer o import com outputs. A janela DMX pode receber revisão visual em 768p/125%.
- **UI — acessibilidade do inspector (2026-12-15):** foco de teclado visível no estilo compartilhado e `AutomationProperties.ItemStatus` nas cinco abas (ADR-011; refs WPF/UIA em `REFERENCES.md`). Próximo ganho de baixo risco: revisão visual em 100%/125% de escala e teclado real, verificando legibilidade sem tocar no pipeline de render.

- **Fase 19 — próximos passos OSC:** (1) validar endereços `/vj/*` com TouchDesigner real (OSC In CHOP → DAT) e mapear convenções AbletonOSC se o usuário preferir `/live/*`; (2) emitir signals de piano/mapping/wall na saída; (3) bundles com timetag real quando o consumidor exigir ordenação temporal.
- **Fase 19 — Spout/Syphon:** só se um parceiro de estúdio exigir frame-shared texture de baixa latência — NDI já cobre o caso comum; bridge Spout Windows é viável via `spout2` C API se necessário.
- **Geral:** smoke `--smoke-osc` headless (UDP loopback já coberto nos testes; smoke só faria sentido com flag de enable automático do projeto).
- **Fase 22 — pendentes naturais:** (1) toggle de `audio_enabled` por layer na lista de layers (transport bar só controla o 1º clip de vídeo); (2) parâmetro `syncoffset` manual se surgir latência (TD tem o mesmo); (3) deck/playlist de pasta (Resolume-style) em vez de file picker; (4) vídeo com áudio → análise **por clip** (Resolume clip-FFT) se o mix global não bastar.
- **UI — rodada 2 feita (2026-12-10):** `MONITOR OUT` + `SAIDA / PROJETOR` colapsáveis no `// AUDIO`; parâmetros do generativo ocultos com o modo off; transport strip some sem vídeo na cena; `PIANO POR CAMERA` virou Expander com auto-expansão ao ligar.
- **UI — rodada 4 feita (2026-12-10):** `LayerListPanel` subiu para logo após `// LAYERS / INSPECTOR` (selecionar→configurar); `NDI FONTES` e painel `KINECT` colapsáveis (Kinect auto-expande com `kinect.enabled`, NDI auto-expande ao achar fontes). **Correção de premissa:** `// MATRIX` é layer×cena, não surface-mapping — ficou onde está. **Rodada 5+:** medir scroll em 768p, colapsar `// CAMERA` quando saturado, avaliar unificar header `// LAYERS / INSPECTOR` (agora abriga lista + matrix + context + inspector — pode virar sub-grupos).
- **Áudio — drivers (schema v20, 2026-12-10):** MONITOR OUT agora tem DRIVER (WASAPI/MME/ASIO via NAudio.Asio) + device por backend. **Próximos:** (1) validar ASIO real com interface que tenha driver (Studio 24c/Behringer tem ASIO? verificar no painel); (2) `AsioDevice.InitDuplex` p/ monitor de baixa latência real (<10ms) se o uso for performance-critical; (3) MIDI OUT multi-destino (hoje destino único — notas pro Ableton + CCs pro TD simultâneos exigem split no cabo virtual ou feature nova); (4) device "follow default" (WasapiPlayerBuilder já persegue o default se não fixarmos device — avaliar expor opção "seguir padrão do Windows" que já é o Tag="").
- **MIDI — achado de ambiente:** `LoopBe Internal MIDI` enumera mas não roteia sem o app LoopBe1 rodando; `Live TD` e `loopMIDI.exe` funcionam. Se o usuário usa LoopBe p/ Vital/Ableton, precisa abrir o LoopBe1 (ou migrar p/ loopMIDI).
- **Iluminação — 2026-12-14 (`[IA-pickle]`):** SL3000: troca Enttec Pro → Open DMX raw confirmada (LED com sinal ≠ protocolo certo); artista confirmou que trocar para `RGB7B` **não** fez os 2 primeiros acenderem, então o problema é endereço/cabo, não mapa. Implementado: **mapa de canal editável por slot** (modo `Custom`, tabela função/fonte/valor) e **sonda de endereço** na subjanela DMX — item (4) da sugestão anterior agora está pronto. Sugestões restantes: (1) biblioteca de mapas salvos pelo usuário (reutilizar entre fixtures); (2) RDM real para a Lumikit Pro2 (validar hardware antes); (3) pré-computar `DmxChannelMap` por tick como no stageLX, hoje o mapa é lido só ao gerar patches; (4) perfis de moving head com gobo/pan/tilt; (5) MIDI learn de canais para faders físicos.

## ⚔️ Conflitos

- **Pendente de informação física (2026-12-14):** o artista confirmou que **3 dos 5 ParLeds acenderam** após a troca para raw DMX, mas os **2 primeiros não**, mesmo após trocar para `RGB7B`; LED da SL3000 pisca (dados ativos). O app agora tem sonda de endereço — falta o humano usar `Testar endereco` em 17/33 e arredores e dizer qual aparelho acende. Não há como determinar daqui se os endereços reais diferem de 17/33, se há air-gap no cabo ou se estão em modo sound/auto. Endereços do projeto temporal continuam 17/33/49/65/81 (`65` assumido); não alterados sem confirmação.
- **SL3000 framing — resolvido em 2026-12-15:** por escolha do usuário, `sl3000` seleciona protocolo raw 250k 8N2 + break/MAB (ADR-2026-12-14); `enttec_pro` e Lumikit Pro2 usam enquadramento Pro. Testes validam classificador e payload de 513 bytes.

- **Interop DMX/QLC+ e SL3000 (2026-12-15):** pendências resolvidas em ADR-012 e ADR SL3000; outputs de rede mapeados corretamente, ArtPoll não bloqueia a UI, janela rolável, e tag direta `sl3000` usa raw DMX. Build Release limpo e suíte 222/222; abertura do .qxw no QLC+ e validação física final permanecem gates externos.

- **Conflito documental — Fase 13 / ping-pong (2026-12-20, `[IA-opencode]`):** no resumo do `ROADMAP.md` (alterado em `f98d24b`) a Fase 13 ficou como "pendente só hardware: validar ping-pong com vídeo real", mas a seção detalhada da Fase 13 e o commit `6f5ca40` registram essa validação em 2026-12-09 com mp4 real (NV12 512×910, região 1–6 s, speed 2×, ~75 s ao vivo + 40 s de smoke, zero faults). `KNOWN_ISSUES.md` também registra o smoke verde. Não alterei nenhum dos dois trechos sem decisão humana: ou o resumo passa a dizer "concluído", ou a validação antiga é reaberta como insuficiente para o equipamento atual. **RESOLVIDO em 2026-12-20:** o artista escolheu manter a validação de 2026-12-09 como suficiente e encerrar a Fase 13; o resumo do `ROADMAP.md` foi alinhado à seção detalhada (ADR em `DECISIONS.md`). A mesma decisão abriu o Gate A para a próxima validação física; nenhum código de transporte/render foi alterado.

### I7 — split MainWindow.xaml.cs (continuacao, fatia 15)
- `// handlers` era na verdade o bloco CINE: transporte, TAP, cues, setlist → `MainWindow.Cinema.cs`. Restam: PROGRAM OUT (~619), Output transform (~234) e o corpo principal (~6260: boot, smokes, GL draw, NDI/video/kinect/midi/piano/wall, project open/save).

### I7 fatia 16 — PROGRAM OUT
- `MainWindow.ProgramOut.cs` (~625 linhas): OnProgramFramesReady, resolucao efetiva, screen index, OpenProgramOut. Usings: Media/Output/Project + aliases Button/Brush/Brushes + System.IO. Resta: Output transform (~234) e o corpo principal (~6510 linhas).

### I7 fatia 17 — Output transform
- `MainWindow.Output.cs` (~147 linhas): ApplyOutputTransform, SyncOutputTransformUi, handlers Out* sliders. Tail restante: smoke snapshot + display settings + Window_Closed (~88 linhas).

### I7 fatias 15-18 — cluster final extraido
- `MainWindow.Cinema.cs` (transporte/cues/setlist), `MainWindow.ProgramOut.cs` (~625), `MainWindow.Output.cs` (transform), `MainWindow.Lifecycle.cs` (smoke snapshot/display/close). MainWindow.xaml.cs agora ~6266 linhas: restam boot/campos, smokes, GL draw, project open/save e handlers de dominio (NDI/video/kinect/midi/piano/wall) intercalados — proxima fase exige mapa de metodos, nao so regioes contiguas.

### I7 fatias 19-24 — tail extraido em massa (MAINREDUCAO)
- 8 novos partials: Ndi, VideoLocal, Kinect, Smokes (~2060!), Loop, AudioOut, GlDraw, ProjectUi. MainWindow.xaml.cs agora ~2934 linhas = fields/ctor/boot/project-core. Split mecanico I7 essencialmente completo; o que resta e o nucleo interconectado (avaliar se vale subdividir semanticamente ou parar).

### I9 — media browser (entregue)
- MEDIA BANK na aba FONTES: clipes do MediaBank do projeto; clique envia à cena; + adicionar / ⟳ scan. ADR-007. Suite 213/213.
- Melhorias futuras registradas: thumbnails de video no banco, drag&drop real, favoritos/pastas raiz (padrao Resolume Files panel).

### I6 fatia 1 — paineis flutuantes (entregue)
- ⧉ na linha LAYOUT: aba ativa do inspector vira Window flutuante (reparent, nao clone). Fechar janela ou clicar placeholder re-doca. Nao persiste em workspace (ver ADR-008). Suite 214/214.
- Backlog I6: destacar sub-secoes, lembrar posicao, drag-out.

### I6 fatia 2 — bounds das janelas flutuantes
- `_floatBounds` por aba: reabrir o painel flutuante restaura Left/Top/W/H da sessao. Suite 214/214.

### Deck pads + video + APC (entregue)
- // PADS clip-cell (thumb+opacidade real); formatos MF completos; slot por orientacao; preset APC mkII/apcmini corrigido. ADR-009. Suite 214/214. App Debug precisa rebuild p/ validar.

### Fix video distorcido + resize XY
- FitMode="fit" nas layers de orientacao (letterbox); Shift+drag no LAYER XY pad redimensiona (antes so movia). Suite 214/214.

### // PADS Resolume-style
- UniformGrid 4 col; cores de estado; clique=toggle+select; slot + adiciona midia. Suite 214/214.

### Drag&drop pads/bank
- // PADS e MEDIA BANK aceitam drop de arquivos (FileDrop -> IsMediaFile -> AddVideoFilesToScene/AddMediaBankEntries). Patreon Sonomika 403 — padrao Arena aplicado. Suite 214/214.

- **⚔️ Interop DMX/QLC+ — resolvido em ADR-012 (2026-12-15):** revisão WIP concluída; a limitação externa restante é validar a abertura de .qxw e multicast sACN acima de 255 no QLC+ real.

### Diagnóstico — vídeo local com faixas diagonais (2026-12-15)
- Reproduzido no projeto temporário com `generative=false`, `shader=false`, layer `fit`, fonte 732×854. O defeito permanece com efeitos desligados, portanto está no pipeline da mídia.
- Log Release: `[Media] MF video ready ... 732x854 stride=732 nv12 ...`; NV12 veio sem `MF_MT_DEFAULT_STRIDE`. RGB32 no mesmo SourceReader também ficou com faixas, então pitch não está comprovado como causa única; o backend MF é o domínio isolado do defeito neste clipe.
- Correção em ADR-016: se o decoder não declara pitch, falhar o backend MF e usar o decoder WPF independente; o teste visual mostrou que RGB32 no mesmo SourceReader ainda reproduz artefatos.
- Validação Release: WPF elimina as faixas e mostra frame limpo; build 0 warnings, suíte 225/225. O output marcou ~15 FPS — aquém do uso VJ ideal — portanto otimização do fallback continua P1. Investigar `IMF2DBuffer::Lock2D` ou decode MF por software. A janela do app foi deixada aberta no projeto temporário para validação humana.

## 💡 Sugestões
- Considerar suporte nativo a `IMF2DBuffer::Lock2D` para obter pitch de superfícies NV12 sem fallback WPF, após validação do offset UV nos decoders suportados.
- Adicionar uma amostra visual de teste com linhas horizontais/verticais para detectar pitch incorreto na saída do render em CI/smoke.
- Considerar arraste vertical direto na lista para reordenar quando a lista de layers crescer; manter botões FRENTE/FUNDO como alternativa acessível.
- Adicionar presets de escala por shader após o artista calibrar valores em projeção real.
- Fazer o runner de smokes calcular `--smoke-seconds` mínimo a partir de `transition_ms × 2` quando o reset de cena for necessário, para uma transição muito longa não terminar em `pending` por orçamento de tempo curto.
- Atualizar `tools/gate-a-latency.ps1` para aceitar `-DataDir`/`-Project`/`-PresentMonPath` (evita migrar o projeto aprovado) e trocar `--terminate_after_ten_seconds` por `--timed N --terminate_after_timed`; o binário de PresentMon deste host não aceita as flags v2 do serviço Intel e termina com `exit=1` sem CSV.

### Áudio → shader: captura fiel, latência e sinais normalizados — 2026-12-16
- **Pedido:** aprimorar os shaders para o efeito reativo e a sincronia com o som que entra do **Studio 24c**, sem estragar as últimas melhorias e sem misturar iluminação e video.
- **Diagnóstico (medido, com fonte):** as capability bits do MME no projeto estavam erradas — `0x02000000`/`0x00200000` são, no header do Windows SDK, `WAVE_FORMAT_16S16` e `WAVE_FORMAT_1S16` (flags **estéreo**). A checagem de capacidade **nunca casava** e a taxa vivia num fallback fixo de 48 kHz: o app pedia 48 kHz para qualquer interface. Constantes corretas em `Audio/AudioCaptureFormat.cs`; agora a taxa vem do que o device anuncia.
- **Confirmado pelo artista:** "todo entra por um só canal o canal 1" → a captura segue **mono** (o device anuncia 2 canais: `caps_channels=2`, mas o sinal chega no 1). Stereo ficou apenas como rede de segurança (se o driver recusar mono, abre stereo e faz downmix (L+R)/2).
- **Latência:** buffers de waveIn 3×1024 → **4×256** (21,3 ms → 5,3 ms). O FFT (2048) **não** mudou, então a calibração de bandas do artista continua valendo. Medido no hardware: 1447 blocos em 8 s (antes ~375).
- **Sinais novos (aditivos, opcionais):** `u_audio_low_n/mid_n/high_n` (bandas no auto-range: piso=ruído, teto=pico — o shader deixa de depender do nível absoluto da mesa) e `u_beat_phase`/`u_bpm` (batida com fase; `u_beat` continua sendo o transiente). `SetShaderUniform` ignora uniform não declarado → nenhum shader antigo quebra; contrato congelado por teste.
- **Isolamento mantido:** nenhum arquivo de Lighting/DMX tocado; `AudioReactiveUniforms` (contrato v2) intacto; schema do projeto sem campos novos; `audio-trio-reactive.fs` (calibrado pelo artista) intacto.
- **Validação:** build Debug 0/0; suíte **240/240**; `--smoke-audio` ok no hardware real (`Input open 'Linha (Studio 24c)' rate=48000 ch=1 buffers=4x256 device_rates=48k/44.1k`, `persist=ok`, shutdown clean); `--smoke-shader` ok (`compile ok` nos dois shaders). ADR em `DECISIONS.md`; fontes em `REFERENCES.md`.
- **Pendente do artista:** (1) confirmar a **taxa da DAW** — se estiver em 44,1 kHz, o driver ainda resampleia (MME não expõe a taxa nativa; ver `KNOWN_ISSUES.md`); (2) decidir se quer migrar a captura para **WASAPI** (dá para ler a taxa nativa do endpoint e cortar o resample); (3) calibrar os limiares do shader usando `u_audio_*_n` (auto-range) em vez de valores absolutos, para o shader não quebrar quando o ganho da mesa mudar.
- **Achado colateral (pré-existente; resolvido em 2026-12-20 por `[IA-opencode]`):** o smoke `--smoke-scenes` terminava em `scenes timeout:active=1:phase=Crossfade` mesmo com 15 s. Confirmado por `git stash` que o timeout ocorria sem as mudanças daquela fatia (HEAD `bb8b179`). Causa raiz: `MainWindow.Smokes.cs` usava prazo fixo de 2 s enquanto o projeto persiste `transition_ms=5000` e o probe só amostra em `t≈0,4–0,6`. Corrigido no harness com `SceneSmokeTimeoutMs` (mínimo 2 s + margem 1 s), sem tocar em cenas/crossfade/render/DMX/shaders/projeto. Ver `DECISIONS.md`, `REFERENCES.md`, `ROADMAP.md` e o registro no `CHANGELOG.md`.

### Composição por layer — 2026-12-15
- Novo pedido: escala de shader individual, descobrir seleção de shader, compor sobre vídeo local/HD User Facing e escolher frente/fundo como em Photoshop/Resolume.
- Entregue em ADR-017: `LayerData.GenScale` (`gen_scale`, 0.1–4, default 1) + `GenOpacity` (`gen_opacity`, 0–1, default 0.7); setters são draft-aware e TAKE commita. O renderer desenha mídia como base e compõe o shader com mistura independente por layer.
- UX: controles de shader e escala movidos para junto da lista; a lista inicia pela frente e mostra `↑ Frente` / `↓ Fundo`; `Mídia (sem shader)` limpa o override.
- Isolamento mantido: alteração somente no renderer de vídeo/shader. Nenhum código de lighting/DMX tocado. Fontes e trade-off de custo registrados em `REFERENCES.md`/`DECISIONS.md`.
- Testes/regressões: draft/commit/clamp de escala e mistura por layer; default/clamp no load; contrato de UI para seleção, escala, mistura e ordem. Release: 227/227 testes e build com 0 avisos. Preview visual validado no app com FX global e controles da aba MAPA; falta o artista validar suas fontes reais local video + HD User Facing.

### Clareza de FX por layer — 2026-12-15
- Relato do artista: a distinção dos layers de shader ainda não estava clara.
- WIP aplicado: combo `FX DA LAYER` visível em cada linha de fonte; opção sem shader explícita; tag da linha identifica mídia; combo sincroniza a seleção para ajustes do inspector sem reconstruir a linha durante a interação; cabeçalho diz `FRENTE NO TOPO`; texto separa FX local do FX GLOBAL.
- Regra UX confirmada em Resolume: efeito pode ser atribuído diretamente à layer e efeito de composição opera após a mixagem; fonte em `REFERENCES.md`, decisão em ADR-018.
- Verificado nesta rodada: build Release sem avisos; suíte Release 228/228 (à época; atual 250/250); app aberto na aba MAPA e seletor `FX DA LAYER` visível junto à linha da mídia em inspeção visual. Atribuição por camada pode ser validada pelo artista escolhendo um modo no combo da linha. Não tocou vídeo/DMX ou renderer.

### 2026-12-18 — `[IA-opencode]` diagnóstico cirúrgico (somente leitura + documento)
- Entregável: `DIAGNOSTICO_2026-12-18.md` com mapa das fases 0–22, inventário por tipo/prioridade (P0/P1/P2), causa de S vs G e plano de fatias reversíveis. **Nenhum código/dado de jogo alterado**; WIP do usuário em `exemplo-shader-trio-reativo.vjs0le.json` + `projects/backups/` preservado.
- Verificação: `HEAD=origin/main=99e1595`; build Debug 0/0; testes Release **244/244**.
- **Sugestão prioritária:** fechar P1-1 validando no Release atual o bug da tela branca (já corrigido em `cfe4f5f` e `07dce4b`) antes de abrir P1-2 (FX/Shaders como camadas).
- **Conflito documental RESOLVIDO na Fatia 0 (2026-12-18):** FX/Shaders como camadas renumerado para Fase 23 (Iluminação permanece Fase 16); contagem unificada em 244 testes na Fatia 0 (247 após os 3 testes da Fatia 2); `ROADMAP.md` com data 2026-12-18; WIP antigo rotulado como histórico. Ver ADR em `DECISIONS.md` e entrada em `CHANGELOG.md`.

### 2026-12-18 — `[IA-devin]` Fatia 1 executada: validação S/G + câmera no build atual
- **Suíte:** Debug build 0 erros; testes **250/250** (Debug — o bin Release ficou travado por 2 processos `dotnet.exe` elevados que não pude encerrar; sem app Vj_S0le rodando).
- **Smokes no exe Debug (bin atual, shaders novos):**
  - `--smoke-shader`: `compile ok smoke-pass.fs`, px=51,204,102 (não-branco), 27,8 fps.
  - `--smoke-generative`: `compile ok acid` + `compile ok noise`, probe `avg=96,4 nonblack=100% lit=2304/2304` (probe P2 do opencode funcionando).
  - `--smoke-webcam --probe`: **EOS Webcam Utility validada** — 1280x720 BGRA, p50=11 ms, gate=pass, probe `avg=32,9 nonblack=100%`. Fecha o pendente "EOS Webcam Utility" da Fase 21 (parcialmente — falta teste com pessoa/projeto real). 1 WARN `frame no bitmap/surface` isolado, recoveries=0, downtime=0.
  - `--smoke-videoart`: pingpong ok (MF falhou → fallback WPF, consistente com P1-3 ~15 FPS).
- **P1-1 (tela branca S/G):** validado em software — shader compila, generativo compila, webcam+shader não-branco. Resta só a validação visual do artista no Release.
- **Bloqueios que NÃO são de código (precisam do artista/hardware):** P0-1 Audiosrv crash-loop, P0-2 Kinect×HD UserFacing, P0-3 wall 2x2, P0-4 mapa P4 RGBW, P0-5 projetor BenQ; P1-2 FX por camada (aguarda decisão do usuário — item 1 do diagnóstico); P1-3/P1-8 (ASIO/WASAPI/decoder) decisão de produto.
- WIP do usuário preservado: `M exemplo-shader-trio-reativo.vjs0le.json`, `?? projects/backups/` (smokes restauram snapshot automaticamente).

### 2026-12-18 — `[IA-devin]` P1 sweep: videoart já completo + `sync_offset` v26
- **P1-5 (videoart in/out + atalhos):** verificado — já estava completo (`I`/`O`/`←`/`→`/`Home`/`End` em `HandleVideoTransportKey`, botões SET IN/OUT + textos na transport bar, speed slider). Nada a codar; item pode ser baixado do checklist.
- **P1-10 (`audio_enabled` por layer + syncoffset):** toggle por layer já existia (`VtAudioBtn` + tag `:A` na lista + `MainWindow.Loop.cs`). Implementado o que faltava — **`sync_offset`** (schema **v26**): `LayerData.SyncOffset` ±2 s, `FeedItem.SyncOffsetSec` → PCM lido em `pos+offset`, slider SYNC na transport bar. Playlist de pasta (deck Resolume-style) segue pendente.
- **Suíte 251/251** Debug; build 0/0. Contrato `UiLabelContractTests` atualizado para schema 26.
- **Pendente de contexto:** P1-4 (PAR/DAR), P1-3 (Lock2D ~15fps) e refactors P1-11..14 não executados nesta sessão — ver checklist no README.

### 2026-12-18 — `[IA-devin]` P1-6: OSC signals piano/mapping/wall + timetag v27
- `OscModule.ExtraFloatSignals` (providers read-only por tick) + 8 endereços novos `/vj/piano/*` `/vj/mapping/*` `/vj/wall/*` wired no shell.
- `osc.timetag` (schema **v27**): tick inteiro sai em `#bundle` OSC 1.1 com timetag NTP ~1 s futuro; checkbox TT no painel OSC; default off = OSC 1.0 intacto.
- `SendSignals` refatorado p/ outbox bufferizado; `HandleTxError` extraído.
- Testes +2 (loopback real): extra signals decodificam + bundle timetag tem tag NTP válida. Suíte **253/253**, build 0/0.
- Pendente externo: validar com TouchDesigner/Ableton de verdade (não há como testar aqui).

### 2026-12-18 — `[IA-devin]` P1-4 fechado: PAR/DAR do clipe 732×854
- **Investigação read-only concluída:** parse direto do `pasp` atom nos 5 mp4 do artista (`blobtrack-invert-*`, `rotroscop-*` em Downloads) — **todos PAR = 1:1** (pixels quadrados). Sem anamorphic PAR para honrar; `MediaFoundationVideoSource` já usa dims nativas do media type.
- **Conclusão:** a "distorção" percebida é aspect do **rect da layer** vs aspect do clipe (732×854 é retrato) — coberto por `fit_mode` por layer (fit/cover/stretch, schema v23) ou ajustando o rect. Nenhum código a mudar; PAR=1:1 torna o caminho atual correto por construção.
- Se surgir clipe anamórfico real (PAR≠1), aí sim vale ler `MF_MT_PIXEL_ASPECT_RATIO` (GUID já existe em `MediaFoundationInterop.cs:33`, hoje não lido) — registrar como sugestão, não implementar preventivamente.

## 💡 Sugestões — Mosaico

- Adicionar miniaturas dos shaders aos seletores se a biblioteca crescer.

## 💡 Sugestões — Operação do Video Wall

- Exibir miniaturas das fontes e dos shaders nos cartões quando houver orçamento de GPU para prévias adicionais.

## 💡 Sugestões — Controles de saída

- Exibir o nome da tela física junto ao indicador de saída ativa quando houver muitos monitores.

## 💡 Sugestões — Ajuda de saída

- Incluir uma imagem dos cartões de ajustes no guia quando houver uma captura validada da interface.

## 💡 Sugestões — Validação da projeção e dos efeitos

- Testar a sobreposição com cartão de grade e ajustar recortes, cantos e transições no equipamento real.
- Medir o FPS da cadeia de efeitos com a mídia do show antes de ampliar o limite de passes.
- Registrar equivalências de shaders globais caso seja necessária uma migração específica.

## 💡 Sugestões — Biblioteca de shaders

- Avaliar uma prévia ao vivo opcional do shader selecionado com a fonte da tela, depois de medir o custo na máquina do show.

### 2026-12-20 — `[IA-devin]` Fix: 2 mãos detectadas → só 1 esfera (colisão de label)

- **Sonda mostrou:** `hands=2 ['Left','Left']` — MediaPipe rotula as duas mãos igual em frames não-espelhados; buffer por label fazia a 2ª sobrescrever a 1ª.
- **Fix:** sidecar atribui slots em 2 passes (label único → seu slot; duplicata → slot livre). Defaults `--min-detection 0.35 --min-tracking 0.3`.
- **Estado:** app+sidecar rodando; esferas maiores (raio 0.052) já ativas nos `.fs`. Pendente: confirmação visual de 2 esferas simultâneas.

### 2026-12-22 — `[IA-devin]` Diagnóstico de drivers/hardware + IP estático Ethernet

- **Verificação de drivers (máquina do show):** EOS Webcam/HD User Facing ok (smoke 1280x720 gate=pass); Realtek/NVIDIA/teVirtualMIDI ok; **SL3000** = FTDI FT232R (`VID_0403 PID_6001`) com VCP oficial 2.12.36.20 — aparece como **COM3**, abre a 250k 8N2; funciona em qualquer app serial (QLC+, etc.). Ausentes na hora: Studio 24c, APC40, Kinect.
- **Lumikit PRO 2 RDM (`192.168.0.30`):** a rede de iluminação **não tem DHCP** — Ethernet estava em APIPA. Configurado **IP estático `192.168.0.50/24`** no adaptador Ethernet (via UAC). Reverter: `netsh interface ip set address "Ethernet" dhcp` (admin). Lumikit responde: web UI `http://192.168.0.30` (fw v10, modo 2 = saída uni0/conector0 + entrada uni99/conector1), Art-Net UDP 6454. **Confirmado pelo usuário: funciona bem no QLC e no Vj_S0le — config mantida como está** (sem mudança de universos/modo).
- **Saneamento:** `app.manifest.xml` renomeado de volta p/ `app.manifest` (build estava quebrado); `_artifacts_test/` no .gitignore e removido; docs em 334 testes; Git for Windows instalado via winget. Commit `3bed763`.
- **Pendente:** validar visual hand tracking (2 esferas, finger modes), Studio 24c/APC40/Kinect quando espetados.
### 2026-12-22 — `[IA-devin]` Fase 23: `fs:` shader como efeito de layer (FF_EFFECT)

- **Entregue:** `LayerEffect.Mode = "fs:<arquivo>"` — shaders da biblioteca filtram a imagem acumulada da layer via `u_input`/`u_input_on`; cadeia em FBOs ping-pong; picker lista "fx:"; `layer-fx.frag` de referência; ADR em DECISIONS.md; 337/337 testes; smoke estável.
- **Pendente do artista:** validar visualmente um `fs:` sobre mídia real (o smoke rodou com `sample.png` inexistente → fonte vazia); medir FPS com `fs:` em layer fullscreen com vídeo/câmera.
- **Sugestões:**
  - Mais shaders `u_input` na biblioteca (ex.: datamosh/blend/resolution próprios para layer) — hoje só `layer-fx.frag` consome o input.
  - Preview do efeito `fs:` na janela "Efeitos da camada" (hoje só generativos têm thumbnail).
  - `u_input_prev` (frame anterior da cadeia) se surgir efeito de feedback-por-layer — hoje feedback segue global-only por depender de FBO compartilhado.
  - Avaliar cap do FBO da cadeia (hoje 2048) se layer fullscreen 4K pesar no hardware de referência.

### 2026-12-22 — `[IA-devin]` Split estrutural de MainWindow/Panels/Smokes (P1-12)

- **Entregue:** `MainWindow.xaml.cs` 2996→~820 linhas (núcleo: campos, ctor, PreviewKeyDown, Window_Loaded) + 5 partials (`MappingEditor`, `AdvOutputOverlay`, `Args`, `Wall`, `Camera`); `Panels.cs` 1884→~925 + `LayerPads` + `PlaybackPanels` (absorveu 2º bloco `partial` que existava no fim do arquivo); orquestração de smokes (`SmokeTimer_Tick`/`RunProjectSmokeRoundtrip`/`RunVideoSmoke`/`PollVideoSmoke`) → `Smokes.cs`, que agora concentra toda a infra `--smoke-*`.
- **Método:** movimentação verbatim por blocos contíguos + diff de assinaturas de membros antes/depois (integridade exata); build Debug/Release 0/0, suíte 337/337, smoke Release `render_health=Healthy`.
- **Pendência estrutural restante:** `ProjectDocument.cs`/`ProjectStore.cs` (~97 KB somados) → migradores por faixa de versão; `Smokes.cs` (~100 KB) split opcional por domínio.
- **Cuidado p/ próximas IAs:** arquivos do repo são CRLF no working copy (autocrlf) — `sed`/`cat` aqui stripa `\r`; depois de mexer com scripts, re-normalizar (`sed -i -e 's/\r$//' -e 's/$/\r/'`).

### 2026-12-22 — `[IA-devin]` Split estrutural de ProjectDocument/ProjectStore (P1-13)

- **Entregue:** `ProjectDocument.cs` 1560→246 linhas (núcleo) + 8 arquivos por domínio (`AdvancedOutput`, `Scene`, `Mapping`, `Inputs`, `Fx`, `Output`, `Scheduler`, `Lighting` — 45 DTOs independentes, reordenação livre); `ProjectStore` partial: núcleo 286 + `Normalize` 516 + `MediaPaths` 108.
- **Fila estrutural P1 encerrada** (RenderModule, MainWindow/Panels/Smokes, Project*). Restante opcional: split de `Smokes.cs` por domínio.
- **Nota:** `ProjectStore.Migrate` é loop de comentários — defaults via desserializador em todas as versões ≤29. Migração real futura → `ProjectStore.Migrate.cs` por faixa de schema.
- **Verificado:** build Debug/Release 0/0, suíte 337/337, diff de conteúdo não-branco idêntico.

### 2026-12-22 — `[IA-devin]` P1-8 WASAPI captura: decode testável + docs

- **Estado real:** WASAPI shared para captura **já estava entregue** (schema v28, opt-in `audio.input_driver`, NAudio `WasapiRecorder` formato nativo — validado no Studio 24c a 44100 Hz). O item de roadmap estava subestimado.
- **Entregue agora:** decode interleaved→mono extraído p/ `AudioWasapiDecode.ToMono` (público, testável) + `AudioWasapiDecodeTests` (9 testes: float32/PCM16/24/32, downmix, cauda incompleta, cap, encoding desconhecido). `KNOWN_ISSUES` resample-MME: ABERTO → MITIGADO via opt-in.
- **Decisão pendente do artista:** virar `input_driver` default de `"mme"` para `"wasapi"` — só após avaliação em show real (risco de regressão no caminho validado).
- **Verificado:** suíte 346/346 Release, build 0/0.

### 2026-12-22 — `[IA-devin]` P1-6 Kinect `player`: smoke de hardware executado

- **Kinect conectado:** VID_045E PID_02AE (Kinect for Windows) + array USB 02BB — sem o conflito 1473 desta vez.
- **Smoke real (`--kinect player --smoke-kinect`, projeto mínimo kinect.enabled):** bridge SDK v1.8 sobe, `kinect:player` streama e **textura 640×480 BGRA uploadada** — pipeline íntegro. Skeleton suspenso por design (stream visual é single-owner).
- **Arbitragem observada:** com layer `webcam:HD User Facing` na cena houve ping-pong de claim/release (webcam↔kinect) até convergir — sem crash, mas vale nota: alternância de layers webcam+kinect na mesma cena gera reinits visíveis do bridge.
- **Incidente do 1º smoke:** `E_NUI_NOTPOWERED` (0x8301027F) após o churn de arbitragem — no 2º smoke (sem webcam) o sensor subiu normal. Se NOTPOWERED voltar com sensor frio, rodar `tools/kinect-recover.ps1`.
- **Pendente 100% físico (usuário):** pessoa real a **1,5–2 m** testando o fix seated/near-range (`NUI_SKELETON_TRACKING_FLAG_ENABLE_SEATED_SUPPORT|IN_NEAR_RANGE`, CHANGELOG ~L517): (a) **em pé** → skeleton tracked; (b) **sentado** → tracked (antes era descartado); (c) **perto ~1,5 m** → tracked; (d) `kinect:player` → blob de player-index acompanha o corpo. Sinais visíveis: `TrackingModule`/`u_tracking_*` e uniforms `u_kinect_*` reagindo; no smoke, `joints>0` quando há corpo.

## 💡 Sugestões — Hand Tracking — ⚠️ REMOVIDO em 2026-12-28

> Hand Tracking (Fase 24) removido a pedido do usuário; sugestões abaixo são registro histórico.

- Fazer sonda com webcam real em três estados (mão parada, movimento rápido, mãos a distâncias diferentes) antes de alterar `MinCutoff`/`Beta` ou thresholds MediaPipe. Medir FPS e latência visual em `glow`, `orb` e `portal`; os parâmetros finais dependem da câmera e da distância do artista.
- Só adicionar trail temporal se o perfil do FBO comprovar margem de GPU; halo/orbita atuais são analíticos e mantêm custo sem estado.
- Medir o passe de reação comum dos 9 modos G em 1080p/4K e testar as combinações com Kinect depth + NDI; se o custo de dois samples/pixel pesar, reduzir resolução do snapshot da fonte e comparar qualidade visual.
- Concluir a auditoria S para consumo explícito da textura depth e pixels/movimento de câmera nos 13 shaders; manter o contrato de reatividade a cada shader novo da biblioteca.

### 2026-12-22 — `[IA-codex]` PointCloud 3D inspirado em POPs

- Máscara de fundo via player-index (fornecido com skeleton ativo), nuvem branca, sprites menores e deslocamento procedural de baixa amplitude ligado a low/mid/high/onset.
- Depth segue como geometria; RGB e IR são modos alternativos conforme limitação do Kinect v1. Fonte sonora é o AudioModule selecionado pelo app; a captura do microfone Kinect continua sendo um caminho de entrada separado.
- Compilar bridge/app e rodar testes. Validar com Kinect e pessoa enquadrada; observar silhouette/frames e ajustar se o player-index perder partes do corpo. Avaliar pontos 4,8/2,5 px em 1080p e 4K.

### Sonda física complementar — `[IA-codex]` (2026-12-22)

- Com o usuário sentado diante do Kinect, RGB e depth mostram a pessoa. `depth`, `rawdepth`, `infrared`, `pointcloud3d-depth`, `pointcloud3d` e `pointcloud3d-ir` emitiram pacotes.
- Skeleton ficou em `seen=0` nos primeiros ~6 s, mas rastreou 143 frames em 20 s. `pointcloud3d` por 25 s entregou 614 pacotes; contagem 19.111 no início e 9.680 no último (player-mask após aquecimento). Projeção XYZ do pacote final mostra a pessoa isolada. Resultado é validação física do bridge/XYZ, não smoke do renderer WPF.
- **Próximo:** smoke visual no app deixando a camada ativa por ~20 s antes de avaliar skeleton/player.

## 💡 Sugestões — PointCloud 3D

- Depois de validar a máscara, avaliar trail temporal de baixa persistência para aumentar os filamentos sem criar partículas persistentes no CPU; medir FPS antes.
- Oferecer controles de densidade, tamanho e intensidade sonora no painel Kinect só após medir a resposta default em hardware real.
- Medir no renderer WPF o ponto final após ~20 s de aquecimento e comparar 4,8/2,5 px em 720p, 1080p e 4K; a projeção offline já confirmou a máscara sentada.

### 2026-12-23 — `[IA-devin]` Diagnóstico pós-reboot: áudio sem retry + NDI sem reconnect

- **Sintoma reportado:** "ainda sem reação" após reboot inesperado do laptop — validação visual sem resposta.
- **Causa raiz 1 (áudio):** app abriu antes do Studio 24c terminar de enumerar no waveIn → `No input device (count=5)` uma única vez e `AudioModule` ficava `unavailable` para sempre. Log da sessão: `rms=0,000 blocks=0`. **Fix:** retry de `OpenDevice()` a cada 5 s em `Update` enquanto enabled sem device; warn throttled 1×/30 s. `AudioReopenContractTests` (3 testes).
- **Causa raiz 2 (Kinect):** sensor **desconectado** (PnP `Present=False`) — `NuiInitialize 0x83010014` esperado; bridge já tem backoff 20 s e respawn automático desde `f64cc63`. Usuário precisa replugadar.
- **Bug bônus:** `NdiMediaSource` era a única fonte realtime sem self-heal — thread morta → Faulted eterno e `Open()` no-op (`_thread != null`). **Fix:** `Update` limpa `_thread` e reabre a cada 10 s em Faulted/Missing. `CaptureSourceReconnectContractTests` (4 testes) congela o contrato das 3 fontes (webcam/kinect/ndi).
- **Auditoria de coerência:** todos os 107 `Click=` do XAML têm handler; atalhos com guard de edição; painéis flutuantes fazem forward de teclas; MIDI já re-tenta por contagem de devices; DMX/OSC são sockets resilientes. Webcams já tinham retry 5 s.
- **Verificado:** suíte **397/397** Release, build Release 0 avisos/0 erros.
- **Pendente do usuário:** replugadar o Kinect e tocar a guitarra — com os fixes, áudio deve abrir sozinho em ~5 s após o Studio enumerar e `rms`/`onsets`/`bpm` voltam a subir.

### 2026-12-23 — `[IA-devin]` Seções colapsáveis reabriam sozinhas + GenParamsBox tremia

- **Sintoma:** "o menu plegable dos efeitos globais ficam desplegando y plegando se control".
- **Causa 1:** `if (enabled && !IsExpanded) IsExpanded = true` dentro de refreshes periódicos (`RefreshConsoleUi` ~1 s, tick GL por frame) em 7 seções — WALL/PIANO/KINECT/LIGHT/OSC/program-out/SCHEDULE. Com o módulo ligado era impossível recolher. **Fix:** `AutoExpandSectionOnce` — expande só na transição off→on; estado do usuário persiste.
- **Causa 2:** `GenParamsBox.Visibility` escrita por `GlDraw` (só `g.Enabled`) e `RefreshGenerativePanel` (`g.Enabled || shaderOn`) — condições divergentes → abre/fecha sozinho com shader on/gen off. **Fix:** mesma condição nos dois lados.
- **Verificado:** suíte **401/401** Debug+Release, build Release 0/0. `ExpanderAutoExpandContractTests` (4).

### 2026-12-23 — `[IA-devin]` Reorganização da barra de menus (UI)

- **Pedido:** "aprimorar a interface sem estragar nada — menus confusos e bagunçados".
- **Pesquisa:** REFERENCES.md — convenção VJ separa conteúdo/efeitos/saída (Resolume vocabulary/layouts, sistema TouchDesigner do monoton).
- **Antes:** Opções (gaveta: REC+fullscreen+testcard+wall+qualidade+mídia) e Configurações (status drivers + painéis de entrada + saídas Program Out/NDI out).
- **Depois:** Arquivo · **Saída** (REC, tela cheia, test card, wall, program out, NDI out, qualidade▸, mídia▸) · **Dispositivos** (drivers, áudio, câmera, kinect, protocolos▸) · **Efeitos** (+ "Só vídeo (V)") · **Ajuda**.
- **Cuidados:** handlers intactos (só XAML reparented); `SyncOptionsMenu` varre `MainMenuBar` (checkmarks não podem depender de um único menu-pai); ajuda/tooltips/doc-comments atualizados.
- **Verificado:** suíte **406/406** Debug+Release, build Release 0/0. `MenuStructureContractTests` (5).

### 2026-12-23 — `[IA-devin]` Abas do inspector reorganizadas (SISTEMA gaveta → SAÍDA completa)

- **Antes:** SISTEMA = schedule+OSC+WALL+PROGRAM OUT; SAÍDA = áudio reativo+monitor+transform.
- **Depois:** SISTEMA = schedule+OSC (automação/protocolos); SAÍDA = áudio+monitor+transform+WALL+PROGRAM OUT (tudo de saída).
- **Movidos:** `WallSectionExp`/`ProgramOutSectionExp` de `TabPanelSistemaA`→`TabPanelSaida`; `CfgProgramOut_Click` "sistema"→"saida" (bug pego na auditoria — abriria aba errada).
- **Verificado:** suíte **410/410** Debug+Release, build Release 0/0. `InspectorTabContractTests` (4).

### GPU híbrida / RAM (2026-12-25)
- Preferência Windows por executável configurada para `Vj_S0le_0.exe` Release net10; script `tools/configure-gpu-preference.ps1` reaplica em qualquer caminho e `-Reset` remove.
- Host: NVIDIA GeForce GTX 1650 (4 GB); registros do projeto têm Intel UHD. Reiniciar o app e confirmar vendor/renderer OpenGL/FPS; comparar com Windows Power Saving para a Intel.
- Nenhum limite/reserva RAM foi adicionado. O inventário CIM está bloqueado nesta sessão, então não há RAM física total medida.
