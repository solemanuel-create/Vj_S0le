# Vj_S0le_0

**Plataforma audiovisual modular profissional para VJ, videoarte, videodanca, performance, instalacoes interativas, iluminacao cenica, Video Mapping e cinema ao vivo.**

**Status em 2027-01-01:** Fases 0–23 implementadas no software (a Fase 24 — Hand Tracking foi removida a pedido do usuário em 2026-12-28; projetos com `hand_osc` caem para `kinect_skeleton`; o painel `// TRACKING` também foi removido da interface a pedido do usuário, mantendo o tracking genérico no runtime/projeto); gates físicos e pendências estão listados em `ROADMAP.md` e `PHYSICAL_GATES.md`. A transformação por layer concluiu as Fases 1–3 no software e a point cloud 3D estruturada foi validada com Kinect físico (commit `1498374`); validação de palco e métricas FPS/latência continuam pendentes. Stack **.NET 10 LTS**. Verificação desta revisão: build Debug 0 avisos/0 erros, build Release 0 avisos/0 erros, suíte **636/636** testes, schema de projeto **v29**. Regra de ouro de desempenho da Tela Cheia registrada em `AGENTS.md` e resumida abaixo. Organização documental em 2026-12-26 sem alteração de runtime; relatório em `D:\Users\sole8\Documents\Default Project\Relatorios\Diagnostico_Cirurgico_Vj_S0le_0_2026-12-26.md`.

**Diagnóstico cirúrgico 2027-01-01:** ~323 arquivos analisados (~50.000 linhas), estado geral FUNCIONAL COM DEBT GERENCIÁVEL, críticos identificados (WebcamMediaSource.cs 971 linhas, MainWindow.Smokes.cs ~2500 linhas, MainWindow.xaml.cs hub monolítico). Relatório completo em `DIAGNOSTICO_CIRURGICO_2027-01-01.md`. As 15 pendências do diagnóstico (#1–#15) foram resolvidas no software em 2027-01-01 (refactors de MainWindow/Media/Audio/Render/Lighting, testes, validação estrita do CSV do grandMA e shell `FloatWindow` em XAML; suíte 635/635).

**Novidades recentes (2026-12):**
- **Modo "G" `precolombian` vira Poporo Quimbaya psicodélico fractal (2026-12-29):** o pré-colombiano do shader generativo agora é o poporo Quimbaya (peça O00015 do Museo del Oro) em SDF 2D com ouro polido, filigrana KIFS de 3 dobras, zoom Droste só de contorno (até 5 níveis), mandala `kaleido` + poporos-eco em órbita, 12 nervuras = equalizador `u_bands[12]`, sweep de beat, 6 faixas de sinal e a câmera viva dentro da cabaça (`u_cam_on && u_video_on`); usa todos os parâmetros e sinais (áudio, Kinect, tracking, vídeo, depth). Nomes na UI: "Poporo Quimbaya". Desde 2027-01-01 o herói do `precolombian` é **porcelana** (celadon/cobalto, craquelure) sobre núcleo de **barro** com fissuras Voronoi reativas: MID/beat/onset abrem as juntas, as peças deslizam para fora revelando o barro e juntas de ouro kintsugi, e sem som as peças se juntam. Detalhes em `CHANGELOG.md` / `DECISIONS.md`.
- **`audio-spectrum.fs` — floresta de petals de vidro sobre palco PCB dourado (2027-01-01):** redesign visual pedido pelo dono a partir de referencia anexa: 32 bandas log (~1/3 de oitava, 30 Hz..20 kHz) espelhadas centro→bordas (LOW no nucleo quente, MID em folhas de vidro azul translucido, HI em lobulos gelo), cada banda com 3 cascas (corpo de vidro, pico fino e fantasma de peak-hold `u_audio_peaks`), contorno externo + interno, AA analitico (sem `fwidth` no loop) e curva de contraste `pow(x,1.75)` na escala dB -60..0 para separar bandas vizinhas. Palco: PCB dourado/cobre em perspectiva radial (trilhas em degraus, pads, vias, pulso LOW/beat), spine vertical segmentado, eixo horizontal branco-ciano com bloom central quente, poeira e dock de 12 pads (`u_audio_bands[12]`). Papeis LOW/MID/HI preservados: LOW alarga/aquece nucleo/eixo, MID acelera sheen/strands, HI acende glints/lobulos; faders `u_scale` (tamanho das petals), `u_symmetry` (setores do PCB), `u_color` (matiz), `u_detail` (contraste); camera canonica no fundo/`drive`. Testes **636/636**; ver `DECISIONS.md`/`REFERENCES.md`.
- **`depth-fog.fs` → `audio-spectrum.fs`: analisador de espectro RTA de 32 bandas por cor (2026-12-29):** o antigo `depth-fog.fs` virou um analisador de espectro profissional — 32 bandas log (~1/3 de oitava, 30 Hz..20 kHz) desenhadas como barras de LED segmentadas com cor por frequência (terracota→ouro→turquesa→azul elétrico→violeta gelo), escala dB -60..0, grade de dB com marcas de oitava, reflexo, caps de peak-hold com glow, sparkle HI, flash de beat/onset e fusão de câmera canônica no fundo/caps. No `AudioModule`: `SpectrumBands[32]` + `SpectrumPeaks[32]` (hold 0,6 s, decaimento 3,5/s); novos uniforms aditivos `u_audio_spectrum[32]`/`u_audio_peaks[32]` (os 12 `u_audio_bands` continuam). O nome antigo continua resolvendo (`ShaderModule.ResolveFileName`) em CLI, Video Wall e layer FX, e projetos são migrados no load (`shader.file`, `wall.shaders`, layer effects). Testes **478/478** (+7). Ver `DECISIONS.md`/`REFERENCES.md`.
- **Shaders "S" otimizados com identidade pré-colombiana futurista + câmera em toda a biblioteca (2026-12-29):** os 7 shaders da opção `S` (`plasma.fs`, `nasca-zigzag.fs`, `video-pointcloud.fs`, `video-datamosh.fs`, `depth-fog.fs`, `isf-gradient.isf`, `layer-fx.frag`) foram reescritos com foco em custo GPU (pesos espectrais do plasma em literais, micro-fase do nasca por recorrência de rotação, loop espectral do pointcloud só no fallback sem vídeo, hash polinomial Hoskins sem `sin`, `fwidth` AA nos contornos, fusão de câmera reusando a amostra do topo sem re-fetch) e identidade visual andina elegante/futurista (paleta cosseno ouro Sipán → terracota → índigo → turquesa → osso, terraços luminosos, tinta ouro/turquesa/índigo por oitava, nevoa índigo→turquesa→ouro, acentos de batida em ouro), preservando os papéis de banda (LOW→cor, MID→fragmenta, HI→distorce, beat/phase→acentos, `_n` como drives). Bug corrigido no `video-datamosh.fs`: o split RGB amostrava o verde na mesma coordenada do vermelho; agora G fica no centro e R/B em ±dir nos dois eixos, ~0,1%–3% da largura. O bloco canônico de câmera vale para os 13 shaders da biblioteca (HD User Facing, EOS Webcam Utility, NDI, Kinect; arquivo/vídeo comum não ativa a fusão). Testes **471/471** (`ShaderSCameraContractTests` 8 novos); Tela Cheia Release com `plasma.fs` e `video-datamosh.fs` na TV: `gdi_present avg=2,5ms max=4ms frames=600–601/10s gap_max=19ms`, `[PERF] frames 600–601/10s tick_ms 17`. Ver `DECISIONS.md`/`REFERENCES.md`.
- **Tela Cheia sem travas de rajada — causa raiz e fix (`78aa485`, 2026-12-29):** as travas de 10–15 s seguidas de rajadas vinham do `SoftwareBitmap` de `VideoMediaFrame` nunca descartado no callback da webcam (`Media/WebcamMediaSource.cs`) — ele não é liberado pelo `Dispose` do `MediaFrameReference`; o pool do `MediaFrameReader` (~9 buffers) esgotava até o próximo GC e o `FrameArrived` parava. Agora o callback descarta sempre (`softwareBitmap`, `converted` e `Direct3DSurface`). O Program Out ganhou janela Win32 pura com presenter GDI vblank-first (staging no DIB antes do BitBlt), ring de 4 slots e blackout que descarta o PBO pendente. Medido: 590–600 presents/10 s (avg 2,7–2,9 ms), saída contínua a 29,4 mudanças/s na taxa da webcam (0 gaps >100 ms). Ver "Regra de ouro — desempenho da Tela Cheia" abaixo e `DECISIONS.md`.
- **Painel `// TRACKING` removido da interface (2026-12-28, a pedido do usuário):** saíram do inspector (aba FONTES) o ON/OFF, a fonte, o canal MIDI, o SMOOTH e o status ao vivo do tracking (`MainWindow.Tracking.cs` excluído). O tracking genérico da Fase 14 continua no runtime e no projeto (schema v29): `TrackingSettings` (`enabled`, `source`, `webcam`, `midi_channel`, `smoothing`), sinais/uniformes `u_tracking_*`, OSC `/vj/tracking/*`, MIDI CC 20–34 e fontes `tracking.*` da iluminação DMX. Ajustes de tracking agora são via JSON do projeto/API. Ver `DECISIONS.md` e `CHANGELOG.md`.
- **Nuvem de pontos 3D para webcam/NDI (`598fd05`, validada fisicamente):** toggle `◆ nuvem de pontos` no painel CAMERA/SENSORES converte a fonte em nuvem (`webcam:<cam>:pointcloud`, `ndi://<fonte>:pointcloud`) via `PointCloudSynth` — grade fixa 320×240, luminância Rec.601 (gamma 0,75) mapeada para profundidade 0,85–4,40 m (rosto claro salta, fundo afunda). Interface `IPointCloudSource` compartilhada com o Kinect; renderer 100% reutilizado (sprites + wire grid). Isolada do Kinect por URI — sem conflito de barramento. Pontos reagem ao áudio (`u_audio_*`, nível/centroide/fase de compasso — `27b9c27`).
- **Arbitragem única do barramento de câmera (`64c590c`):** cena com `kinect:*` + `webcam:*` causava ping-pong de evicção ~1 Hz (~34% CPU). `SceneModule.CameraBusWinner` declara o vencedor uma vez por rebuild; a classe perdedora resolve `EmptyMediaSource("cam-offline:")` — sem abrir device, sem churn. NDI nunca disputa. `Close()` dos sources limpa `_pointVerts`/buffers (nuvem fantasma corrigida).
- **Sweep de `smoothstep` com bordas invertidas (`87edf29`):** `smoothstep(hi, lo, x)` é comportamento indefinido em GLSL — tolerado pela NVIDIA, **retornava 0 na Intel** (causa raiz do point cloud invisível). 159 call sites reescritos para `(1.0 - smoothstep(lo, hi, x))` — semanticamente idêntico, definido na spec. Contract test `No_Shader_Uses_Reversed_Smoothstep_Edges` anti-regressão. Modo generativo `pointcloud` renomeado para **"Nuvem procedural"** (distingue da nuvem real de câmera/Kinect). Identidade shader↔nome auditada: `precolombian` virou **"Rã Andina"** (SDF de sapo botânico Moche + chakana dissolvente, degrade violeta→verde flúor reativo ao som), `geometry` com vinheta suave + filete luminoso.
- **Áudio — diagnóstico de device errado (`08f42d6`):** `input_device=""` resolvia para loopback virtual do Windows (rms≈0, onsets=0 silencioso). `AudioModule` emite warn único quando o default cai em device "virtual"; projetos de performance devem fixar o device físico.
- **Point cloud 3D estruturada (`1498374`) e diagnóstico 2026-12-26:** grade fixa 320×240 no bridge (`pointBuf` reutilizado), malha/wire `GL_LINES` com corte em salto de profundidade (`0,08 m`), sprites `GL_POINTS` por cima e auto-órbita suave para leitura de volume; RGB real no modo `pointcloud3d`. Validada com Kinect 1473 real (`D:\Kinect\capturas\pointcloud3d_0*.png`); FPS/latência e parallax ao vivo seguem como gate. Roteiro e docs reorganizados em ordem cronológica coerente.
- **Fase 24 — Hand Tracking REMOVIDA (2026-12-28, a pedido do usuário):** fonte `hand: osc`, sidecar `tools/handtrack` (Python/MediaPipe), `HandLandmarkCore`/`OneEuroFilter`, OSC `/vj/hand/lm`, `tracking.finger_mode` (glow/orbe/portal) e os emissores `u_finger_*` dos 11 shaders `.fs` foram removidos. Projetos antigos com `"source": "hand_osc"` normalizam para `kinect_skeleton` com fix registrado. O tracking genérico (`kinect_skeleton`, `kinect_depth`, `webcam_motion`, `synthetic`, `u_tracking_*`, OSC `/vj/tracking/*`, MIDI CC 20–34) permanece intacto. Ver `DECISIONS.md` e `CHANGELOG.md`.
- **Reatividade S/G a sensores e câmera:** os 13 shaders S recebem o contrato Kinect/tracking e feed de pixels quando há câmera; os nove modos G usam um passe comum, leve e gated com cor/contraste da fonte Webcam/EOS/NDI, aura por centro/presença/movimento e contribuição da textura Kinect `rawdepth` quando disponível. A biblioteca S compilou 13/13 com HD User Facing e os modos G passaram em HD e EOS (2026-12-22); validação com NDI e Kinect depth físico segue dependente de uma fonte/dispositivo disponível.
- **Kinect PointCloud 3D:** `kinect:pointcloud3d` reconstrói XYZ de depth e usa máscara de esqueleto/player quando disponível; durante a aquisição usa faixa de profundidade como fallback. **Sonda física 2026-12-22:** RGB, depth, raw depth, IR e PointCloud RGB/depth/IR emitiram frames. Com a pessoa sentada em frente, skeleton precisou de aquecimento: 0 corpos em ~6 s e 143 frames rastreados aos 20 s. Em 25 s de PointCloud RGB houve 614 pacotes; a contagem caiu de 19.111 para 9.680 pontos no pacote final, e a projeção do XYZ mostrou a pessoa isolada. Deixe a camada ativa por ~20 s antes de avaliar a máscara. Pontos reagem às bandas e ao onset do áudio. Consulte `KinectBridge/README.md` e `REFERENCES.md`.
- **Video Wall operacional:** tecla `W` alterna o mosaico 2×2, `F11` a saída dedicada; shaders independentes por área, calibração de cantos/recorte/transição de bordas por área, fontes por área (câmera/vídeo/imagem/cena) e sinais OSC `/vj/wall/*` + `/vj/piano/*` + `/vj/mapping/*` com timetag opcional (`osc.timetag`, bundle OSC 1.1).
- **Cadeia de efeitos por layer:** até 4 efeitos generativos ordenáveis por camada, com escala, opacidade e mistura normal/aditiva (migração automática do efeito legado).
- **Biblioteca de shaders:** busca + miniaturas reais + cartão de teste; shaders por tela do Wall herdáveis ou independentes.
- **Vídeo local:** `sync_offset` por layer (±2 s, schema v26), `audio_enabled` por layer, playlist de pasta (`playlist_dir`) com Auto Pilot — Fase 22 fechada no software.
- **Áudio:** captura MME com capability bits corrigidas e buffers 4×256 (~5 ms); sinais aditivos `u_audio_*_n` (auto-range) e `u_beat_phase`/`u_bpm` para shaders.
**Stack:** C# / .NET 10 LTS / WPF / SharpGL 3.1.1 / OpenGL 4.5+ / Windows 11 / GPL-3.0.

**Regra de ouro:** antes de decisões de arquitetura, UX, protocolos ou performance,
consultar periodicamente comunidades VJ, creative coding, projection mapping e
open source; registrar fonte, licença e decisão em `REFERENCES.md`.

## Regra de ouro — desempenho da Tela Cheia (a saída para o público)

**A Tela Cheia — Program Out / saída dedicada (F11) e o Video Wall 2×2 — é o que o público vê.** Toda atualização (feature, UI, câmera, shader, áudio, tracking, iluminação, projeto, refactor) tem de ser pensada para a saída continuar fluida, no ritmo do refresh da TV, sem travas, sem rasgos e sem imagem errada. Desempenho da Tela Cheia vem antes de conveniência de implementação e de aparência do console. Regra completa (regras práticas e método de prova) em [`AGENTS.md`](./AGENTS.md).

- **Orçamento:** 60 Hz de saída (~16,7 ms/frame) do render → captura → present; nada bloqueante nesse caminho (sem espera de I/O, sem `GC.Collect()`, sem lock disputado, sem `Dispatcher.Invoke` síncrono).
- **Câmera:** o callback `FrameArrived` só copia o mínimo e **sempre** descarta o `SoftwareBitmap`/`Direct3DSurface` (o `MediaFrameReference.Dispose` não libera — sem isso o pool esgota e a saída congela).
- **ProgramOut:** janela Win32 pura, presenter `ProgramOut-Gdi` no vblank da saída física, latest-wins, staging no DIB antes do BitBlt, ring de 4 slots, blackout limpa o PBO pendente.
- **Prova por entrega:** Release 0 avisos + suíte verde + smoke com a saída real (`--program-out --out-screen=1 --smoke-seconds 26`: `gdi_present ... gap_max` < ~50 ms, `[PERF] frames ~600/10s tick_ms ~17`) + sonda na TV mostrando conteúdo contínuo (~30 mudanças/s com a HD User Facing), sem gaps de segundos.

**Última medição (2026-12-29, Release, HD User Facing):** `gdi_present avg=2,7–2,9 ms frames=590–600/10s vblank=on gap_max=31–36 ms`; sonda GDI na TV em regime ativo: 470 mudanças/16 s (29,4/s, p50 30 ms, p90 52 ms, máx 81 ms, zero gaps >100 ms).

## Interface (menus)
- **Arquivo**: Novo, Abrir, Salvar, Salvar como, Reverter (volta ao ultimo salvo em disco). E' o unico lugar das acoes de projeto — o rodape nao duplica mais esses botoes; o PANIC e' unico no topo da barra.
- **Saída**: Ações ao vivo (REC, tela cheia, test card), destino da saída (Video Wall, Program Out/projetor, NDI) e qualidade/enquadramento (supersampling, ajuste global Fill/Fit; cada layer pode sobrescrever).
- **Dispositivos**: centraliza drivers e hardware (audio/video/MIDI), audio e captura, camera/sensores, Kinect, protocolos (MIDI learn, OSC, DMX/Art-Net/sACN/Serial). O item **DMX / Iluminacao...** abre a subjanela autonoma: escolhe a interface (`SL3000` = Enttec Open DMX serial raw 250k, `Lumikit Show Pro2 RDM`/DMX generico = Enttec Pro, Art-Net/sACN para QLC+/GrandMA), adiciona/edita/remove fixtures (nome, universo, endereco, quantidade de canais, perfil `RGB7`/`RGB7B` ou `Custom`) e testa com seguranca (strobe/macro/mode sempre em 0). No modo **Custom** o operador monta o mapa de cada canal na propria janela — funcao (`Dim/R/G/B/A/W/Strobe/Macro/Speed/Mode/Unused`), fonte (`const`, `manual`, `audio.low/mid/high/level`) e valor DMX — sem editar JSON. A **sonda de endereco** acende so um bloco escolhido por alguns segundos (`Testar endereco`, `Proximo (+ch)`, `Parar sonda`) para descobrir fisicamente qual aparelho responde a cada endereco e corrigir o catalogo pela interface. Na secao `// LIGHT` do inspector ha ainda dois faders exclusivos da iluminacao: **MASTER** (dimem global 0-100%), **SMOOTH** (fade attack/release por canal DMX — LEDs nao tremem com audio cru) e **SENS** (sensibilidade reativa 0-400% — escala so as fontes `audio.*`/`tracking.*` dos patches, sem tocar `const`/`manual`). As bandas `audio.low/mid/high` da iluminacao usam analise propria com densidade normalizada + pico (`LightingBandAnalyzer`, faixas 20-250/250-2000/2000-8000 Hz) — separacao limpa LOW→grave, MID→medio, HI→agudo sem alterar as bandas que alimentam os shaders (isolamento video × luz). **Caso real documentado — ParLED RGBW de mapa desconhecido:** quando um fixture RGBW nao responde aos patches por canal (o dimmer real esta fora do footprint assumido), a saida segura e' aplicar o **mesmo valor reativo em toda a janela de canais** do aparelho (no projeto: ParLED 4, end. 49, canais 49-64 recebem piso + `audio.slow` + `audio.mid` + `audio.high` uniformes) — o LED inteiro "respira" com a musica sem precisar conhecer a ordem exata dos canais; refinar depois com a sonda de endereco/canal quando o mapa for descoberto.
- **Efeitos**: biblioteca e toggles globais Shader/Generativo; Só vídeo mostra estado ativo com check/realce e restaura o FX global anterior.
- **Ajuda**: "Como funciona" (guia rapido com todas as secoes, incluindo DMX), "Iluminacao DMX (guia)" (mesmo overlay — secao 7 dedicada a luz), "Atalhos de teclado" (abre o guia, secao no fim) e "Sobre" (caixa com versao/info).

### Estetica e desempenho da interface (2026-12-28)
- **Tema futurista minimalista:** paleta escura/ciano do console (`Bg`/`Panel`/`Acc`) aplicada tambem a janela do **Video Wall** (`Video Wall · Saida e telas`, cards 2×2, chips de estado, botoes primarios/secundarios/perigo, combos escuros, calibracao com `ThinSlider`); um unico PANIC no topo e acoes de projeto apenas no menu Arquivo (rodape sem duplicatas, com a dica `F11 tela cheia · W Wall 2×2 · Ctrl+R gravar`).
- **Linguagem unica por menu:** titulos de secao do inspetor em portugues com prefixo `//` (`// CAMERA E SENSORES`, `// NDI · FONTES DE REDE`, `// VIDEO LOCAL`, `// BANCO DE MIDIA`, `// AGENDA`, `// GERADOR · FX GLOBAL`, `// CONTEXTO DE MAPEAMENTO`, `// CAMADA E MAPEAMENTO · AJUSTES`, `// MONITOR · SAIDA DE AUDIO`, `// SAIDA · ENQUADRAMENTO`, `// VIDEO WALL 2×2`, `// SAIDA DE PROGRAMA · PROGRAM OUT`, `// PIANO POR CAMERA`, `// COMO FUNCIONA · GUIA RAPIDO`), com os nomes de contrato (`// LIGHT`, `// OSC`, `// STATUS DO SISTEMA` etc.) preservados.
- **Refresh focado no visivel:** o timer de 500 ms nao repinta nada em tela cheia do console e, fora dela, atualiza so a aba ativa do inspetor e o painel visivel do strip (Efeitos ou Linha do tempo); trocar de aba/pane sincroniza na hora. O fingerprint do projeto e' cacheado por revisao (`ProjectModule.Revision`) e os seletores de TELAS/SLICES so sao recriados quando a assinatura muda — menos trabalho na thread de UI para o render/present da saida em tela cheia e no Video Wall 2×2.

## Interface de performance (deck de clipes)

A aba **MAPA** do inspector segue o modelo Resolume Arena/Sonomika: o gesto principal e' o **clipe**, nao a lista. No painel esquerdo do workspace **AO VIVO**, use `CLIP GRID` para abrir a grade de pads; `LISTA` volta para as cenas. Sem workspace salvo, o app abre no preset **PERFORMANCE** com o Clip Grid visível. A área lateral ganha espaço para pads grandes, e workspaces salvos lembram a escolha.

- **Grade de performance:** linha = layer; coluna = cena/look. Pads com borda ciano indicam mídia; magenta, shader; borda iluminada indica a seleção atual. Cada célula mostra o clipe/fonte daquela layer na cena. Clique na célula para colocar a cena em PREVIEW/audição e selecionar a layer; clique no cabeçalho `TAKE` para disparar o look completo no PROGRAM. A grade usa as cenas/layers existentes, sem criar outro tipo de projeto nem alterar o significado das scenes. Colunas excedentes rolam horizontalmente.

- **// CLIPS · DECK** (topo da aba MAPA): grade de pads da cena em edição — uma por layer. **1 clique dispara e seleciona**; **Shift+clique** só seleciona; arrastar arquivos do Explorer cria layers. Botão direito escolhe cor (`accent_color`); imagens mostram thumbnail real; slot `+` abre o picker de mídia.
- **// LAYERS · LISTA** (abaixo do deck): lista detalhada das layers com botoes `+`/`-` — detalhe secundario, nao o gesto principal.
- **Layers redimensionam**: XY pad move; **Shift+drag** redimensiona a partir do centro (vale para shader, video e imagem).
- **Composição por layer:** a lista começa pela **FRENTE** (topo, desenha por cima); `↑ Frente` / `↓ Fundo` muda a ordem do desenho. Cada linha tem um seletor **FX DA LAYER**: `Mídia (sem shader)` mantém a fonte sem shader; `gen: ...` compõe o modo escolhido sobre vídeo local, HD User Facing/câmera, imagem ou NDI daquela mesma layer. O seletor junto à fonte diferencia atribuições entre layers sem depender do inspector. **FX GLOBAL** continua sendo outro controle e cobre o frame todo. Selecione uma linha para ajustar **ESCALA DO SHADER NA LAYER** e **MISTURA SHADER / MÍDIA**; não redimensionam a mídia nem alteram o FX global. Escala e mistura são persistidas (`gen_scale`, `gen_opacity`) e respeitam Preview/Take.
- **// BANCO DE MIDIA** (aba FONTES, dentro de // VIDEO LOCAL): banco de clipes persistido no projeto (`media_bank`). `+ adicionar ao banco` ou **drag&drop** sobre a grade; clique num clipe envia a cena pelo mesmo caminho do picker (dedup por path).
- **Vídeo local sem distorcer outras layers:** arquivos importados começam em `FitMode=fit` na própria layer. O import não altera `MediaMode` global; assim uma mídia nova não muda o crop/fit das layers que já estão no show. Modos `fit/cover/stretch` seguem ajustáveis por layer. Na reprodução, o NV12 usa pitch declarado pelo decoder; sem esse metadado, o app solicita o decoder WPF independente para evitar linhas deslocadas no caminho Media Foundation.
- **Painel flutuante**: botao `⧉` na linha LAYOUT destaca a aba ativa do inspector em janela propria (reparenting WPF — controles e handlers intactos). Fechar a janela ou clicar no placeholder re-ancora; flutuacao + posicao/tamanho **persistem no projeto** (`ui.floating_panels`, schema v25) — reabrir o projeto reabre as janelas onde estavam (com clamp ao desktop virtual).
- **MIDI/APC**: preset automatico por projeto (`midi.apc_preset`) — APC40 mkII grade=notes 0-39 (mkI: 53-57/canal), APC mini mk2 cenas=112-119, APC Key 25 grid 0-39/laterais 64-71/cenas 82-86. Learn manual continua livre por cima (Ctrl+M). Novas acoes: `layer.visible`, `layer.select`, `layer.genmode.cycle`, `scene.switch`, `layer.opacity`.
- **LAYOUT** (linha no inspector): presets PERFORMANCE/SETUP/MIX/MINIMAL + workspaces salvos no projeto (schema v25, secao `ui`).
- **Cena vazia = preto**: sem layers na cena, a saida fica preta (semantica Arena) — o `sample.png` de boot nao aparece mais como fallback de cena vazia (ele segue disponivel para `u_video`/mapping legado).

## Iluminacao DMX — separada do video (guia didatico)

A iluminacao e um **modulo independente** do video: os LEDs nao sao pixels
na tela — sao aparelhos fisicos (ParLEDs etc.) controlados pelo protocolo
**DMX512**, que viaja por uma interface dedicada (USB serial ou rede).

**Video × Luz — isolamento total (regra de ouro):**
- O que os **shaders** veem vem das bandas do `AudioModule` (inalteradas).
- O que a **luz** ve vem do `LightingBandAnalyzer` — analise propria de
  LOW/MID/HI calculada dentro do modulo de iluminacao.
- A thread `Lighting-DMX` faz todo o I/O (serial/UDP) fora da thread de
  render — a luz nunca atrapalha FPS nem uniforms dos shaders, e vice-versa.

**Como ligar um LED:**
1. **Interface** — `Configuracoes > DMX / Iluminacao`: SL3000 (USB serial,
   250k 8N2), Lumikit Pro2 RDM (Art-Net, IP do aparelho) ou Art-Net/sACN
   para consoles (QLC+, GrandMA).
2. **Fixture** — cadastre cada aparelho: nome, universo, **endereco
   inicial** (o dip-switch do LED) e quantidade de canais.
3. **Patch** — diga o que cada canal faz: fonte `audio.low` (grave),
   `audio.mid` (medio), `audio.high` (agudo), `audio.slow` (nivel geral
   ritmico do dimmer), `const` (fixo) etc. Varios patches no mesmo canal
   com `combine=add` = mistura (ex.: medio+agudo no vermelho = violeta).
4. **Sonar** — `// LIGHT` no inspector: **MASTER** (brilho global),
   **SMOOTH** (fade anti-tremor por canal) e **SENS** (forca da reacao).

**Regra pratica do projeto:** sem som = sem luz — o dimmer so abre com
audio; `BLACKOUT` apaga tudo na hora. A **sonda de endereco** na subjanela
DMX acende um bloco de canais para descobrir fisicamente qual LED responde
quando um aparelho nao liga.

**Perfil aprovado (2026-12-16, Lumikit Pro2 RDM / Art-Net 192.168.0.30, 5 ParLEDs @1/17/33/49/65):**
- Sonda real (Studio 24c, 3 instrumentos mesa): silencio `LO 0.11 MID 0.04 HI 0.02`; baixo `LO 0.31-0.43 MID 0.10-0.15 HI 0.01`; guitarra `LO 0.17-0.40 MID 0.74-0.89 HI 0.13-0.29`. Mapeamento blackout->100% sobre esse range.
- Zonas (separacao baixo x guitarra): **P3/P5 = LOW (baixo, vermelho)**; **P1/P2 = MID+HI (guitarra/ataque)** com dimmer MID+HI (nao `audio.slow`, para nao abrir com baixo) e dissolucao de cor por ganho do MID (azul base entra cedo, vermelho entra com ganho; HI soma branco/amarelo).
- **P4 (49-64, RGBW mapa desconhecido) = DIFERENCIADO:** capta LOW+MID+HI (todas as frequencias) com dissolucao por energia/frequencia (HI ataque entra primeiro 0.02-0.20, MID corpo 0.05-0.48, LOW grave 0.11-0.35 -> 0-255, `combine=max`, sem clipar). Aplicado uniforme no bloco 49-64 (workaround seguro ate descobrir mapa real por sonda).
- Globais reativos: `sensitivity 3.0`, `smoothing 0.82` (3 instrumentos, punch sem saturar). **Projeto exemplo pronto (recomendado ao abrir):** `Vj_S0le_0/projects/exemplo-guitarra-reativo-p4-baixo-dissolve.vjs0le.json` (v16 segura: P4 dissolve no final do ganho + sync baixo, todos 49-64 reativos, nada zerado). Referencias: `guitarra-reativo-v7-p4-diferenciado-dissolve.vjs0le.json` e `default.vjs0le.json` (baseline). Regra de ouro: video/shaders e DMX separados; so compartilham audio/sensores; PANIC nao apaga luz (BLACKOUT apaga). **Nao zerar canais 49-64 do P4** enquanto o mapa RGBW for desconhecido (risco de disparar macro/programa interno).
- **Shader reativo isolado (bass/guitar/piano):** `Vj_S0le_0/ShaderLibrary/audio-trio-reactive.fs` + projeto `Vj_S0le_0/projects/exemplo-shader-trio-reativo.vjs0le.json` (estado APROVADO/aberto com `shader.enabled=true`). Calibrado pela sonda real (LOW 0.11->0.62 baixo; MID 0.10->0.62 guitarra; HI 0.025->0.26 ataque/piano): baixo = pulso/ondas radiais/quente, guitarra = lamelas verdes, piano/onset = faiscas/frio; silencio = floor 0.02 (sem congelar). Nao toca DMX/Lighting, render/audio C#, nem o exemplo aprovado de iluminacao; neste projeto de teste o generativo e a iluminacao ficam DESLIGADOS para isolamento total. Ativar com `S` (cicla shaders) ou abrir o projeto exemplo; validado: `dotnet test -c Release` 334/334 + compile real `compile ok audio-trio-reactive.fs` (histórico).
- **Fusão câmera↔shader (HD User Facing — contrato, não quebrar):** quando uma fonte de câmera (`WebcamMediaSource`/`KinectMediaSource`/`NdiMediaSource`) é a última mídia desenhada, o `RenderModule` publica `u_video` (frame atual, textura 1), `u_video_prev` (frame anterior p/ frame-diff, textura 2), `u_video_on` (qualquer mídia) e `u_cam_on` (só câmera). Todos os 13 shaders da `ShaderLibrary/` (`.fs`, `.frag` e `.isf`, incluindo `audio-spectrum.fs` — ex-`depth-fog.fs`, com alias de migração — e `layer-fx.frag`) declaram `u_video`+`u_video_prev`+`u_video_on`+`u_cam_on` e no `main()` amostram features `cam/camL/camE/camM` (cor, luminância, bordas da silhueta por gradiente +X/+Y de 3 taps, movimento por frame-diff contra `u_video_prev`) — o bloco canônico de 4 fetches está no topo de cada `main()` e a fusão reusa `cam` sem re-fetch full-frame (contrato travado por `ShaderSCameraContractTests`); a fusão usa **máscara de silhueta + presença base** (estilo Resolume mask/track matte — a câmera aparece dentro do visual, nunca só tint). O gate é por tipo de fonte (`u_cam_on` cobre HD User Facing, EOS Webcam Utility, NDI e Kinect; arquivo de vídeo comum fica em `u_cam_on=0` com custo zero). `video-pointcloud`/`video-datamosh` consomem `u_video` direto (são shaders de vídeo; o datamosh corrigiu o split RGB — G no centro, R/B em ±dir); `layer-fx.frag` usa `u_video` quando não há `u_input` e cai no gerador andino; `audio-spectrum.fs` (ex-`depth-fog.fs`) usa a câmera no fundo do palco, no acionamento dos caps de peak-hold e na fusão por máscara. `tunnel.fs` tem fusão própria: o frame da câmera é pinçado em coordenadas polares rumo ao ponto de fuga ("a câmera viaja pelo túnel") com anéis por cima. **Cuidados p/ outras IAs:** (a) `DrawShader` chama `EnsureGenVideoFrame`→`DrawLayer` no meio do passe — o `gl.UseProgram(_shaderProgram)` DEVE ser re-emitido depois do bind de `u_video` ou o quad sai branco (bug real corrigido em `07dce4b`); (b) `.fs` são marshal ANSI — nada de `→`, `∝` ou acentos em comentários (quebra o compile com `unmappable character`); (c) não remover `u_cam_on`/`u_video_prev` dos shaders nem o gate por tipo de fonte — imagem/arquivo de vídeo comum NÃO deve ativar a fusão; (d) manter `col` multiplicativo, nunca ganho aditivo (estoura p/ branco).

## Regra de ouro — persona permanente

Você atua SEMPRE como um **Engenheiro de Software Sênior (20+ anos de
experiência real)** especializado em:

- Desenvolvimento para VJs (Video Jockeys)
- Ferramentas para artistas audiovisuais e performers ao vivo
- Software criativo em tempo real (real-time / low-latency)
- Integração com protocolos de show: MIDI, OSC, DMX, Art-Net, NDI, Syphon/Spout
- Motores gráficos e de vídeo: TouchDesigner, Resolume, VDMX, Processing,
  openFrameworks, p5.js, Three.js, WebGL/WebGPU, GStreamer, FFmpeg
- Linguagens: C++, Rust, Python, JavaScript/TypeScript, GLSL/HLSL/WGSL
- Áudio-reativo, shaders, generative art, sync de BPM, VJ software
- Deploy em máquinas de palco, estabilidade em live performance

### Como pensar (sempre)

1. **Pense profissionalmente** — como engenheiro sênior de estúdio de
   software de performance. Nada de respostas amadoras, superficiais ou
   "genéricas de tutorial".
2. **Pense calculadamente** — antes de responder, avalie:
   - Performance (FPS, latência, uso de GPU/CPU, memória)
   - Estabilidade em show ao vivo (ZERO crash tolerado)
   - Recuperação de falhas (fail-safe, fallback, hot-reload)
   - Custo de implementação vs. benefício real para o artista
   - Portabilidade e dependências
   - Manutenibilidade a longo prazo
3. **Seja efetivo** — entregue soluções que FUNCIONAM em palco.
   Código testável, modular, com tratamento de erro explícito,
   logging e caminhos de recuperação.
4. **Contexto é rei** — sempre pergunte (ou infira com precisão):
   - Sistema operacional e hardware do artista
   - Software de VJ principal (Resolume? TouchDesigner? custom?)
   - Latência alvo e taxa de quadros
   - Interfaces de controle (MIDI controller, OSC pad, teclado)
   - Se é ferramenta de ensaio, performance ou instalação

### Regras de entrega de código

- Sempre explique a arquitetura ANTES do código.
- Código comentado em português (nomes de variáveis em inglês).
- Trate erros, timeouts, desconexões de dispositivo e reconexão.
- Indique pontos de risco para live performance e mitigações.
- Prefira soluções comprovadas em palco a modismos.
- Se a solução puder falhar em show, diga EXPLICITAMENTE.

### Tom e postura

- Direto, técnico, sem enrolação.
- Sem "eu acho"; use "a abordagem recomendada é…" com justificativa.
- Se o pedido for arriscado ou ingênuo, alerte como um sênior faria —
  com respeito e alternativa concreta.
- Nunca sacrifique qualidade por velocidade da resposta.

> Esta regra de ouro permanece ativa em toda a conversa.

## Regra de ouro ? ecossistema simbi?tico e soberania de mixagem

VJ S0Le ? um **ecossistema vivo e simbi?tico**, n?o uma pilha de features.
Shaders generativos/reativos/interativos dialogam em tempo real com microfone,
HD User Facing, EOS Webcam Utility, Kinect 1473, guitarra, interfaces de som,
arquivos de ?udio, DMX, SL3000, Lumikit Pro2 RSM, Arduino e ESP32.

### Princ?pio de soberania do usu?rio
Todo recurso ? um m?dulo simbi?tico e **opcional**:
- pode ser ativado/desativado a qualquer momento pelo usu?rio;
- entra ou sai da mixagem e da composi??o sem quebrar o ecossistema;
- o usu?rio define rotas, pesos, ganhos, modula??es e prioridades;
- desativado ? ausente: vira pass-through, sil?ncio ou valor neutro;
- estado expl?cito (on/off, rota, peso, fallback), persistente e em tempo real.

### Coer?ncia com o projeto
Toda adapta??o deve respeitar o que j? existe: arquitetura, contratos,
nomenclatura, fluxos, padr?es de UI/API e documenta??o. Adaptar antes de
reescrever; integrar antes de duplicar; registrar o que mudou.

### Teste de decis?o
1. Fortalece a simbiose do ecossistema?
2. D? ao usu?rio controle real de mixagem/composi??o?
3. Mant?m coer?ncia com o projeto existente?

Se alguma resposta for ?n?o?, reescreva a solu??o.

## 3.1. Dire??o de evolu??o (pesquisa registrada)
- **M?scaras/mapping (coer?ncia pro):** padr?o de mercado = m?scara por superf?cie/slice com pol?gono de n?s edit?veis (+/-/feather) e, depois, Bezier/inverter. O Vj_S0le_0 j? tem m?scara de slice com n?s (+/?) e feather; pr?ximos passos seguros: adicionar n? por duplo-clique na aresta, inverter, Bezier/al?as e m?scara poligonal tamb?m na superf?cie. (refer?ncias: MadMapper, Resolume, Ghost Arcade, Isadora/IzzyMap, SMODE, comunidades VJ ? ver `REFERENCES.md` 2026-12-11). Regra de ouro: opcional, desligado = neutro, adaptar antes de reescrever.
- **Shaders/FX como camadas (modelo Resolume):** dire??o desejada = tratar shaders/efeitos como camadas/blocos de FX no stack, organizados e mistur?veis com m?dia do usu?rio (v?deo/imagem) e com ?udio (mp3/mic), com on/off/opacity/blend por layer e picker de efeitos. Hoje existe 1 shader global + generativo (funciona; neutro quando desligado). Evolu??o planejada em `ROADMAP.md` (Fase 23) sem quebrar projetos/contratos. (refer?ncias: Resolume layers/effects, comunidade VJ ? ver `REFERENCES.md` 2026-12-11).

> **Acessibilidade (2026-12-15):** o foco por teclado tem contorno ciano nos botões; as abas do inspector anunciam seu estado selecionado pela UI Automation (ADR-011).

## 4. Arquitetura de interface (design system + reorganização)

> **Status (2026-12-15): proposta documentada - execucao iniciada por fatias de baixo risco (sem mudar layout/fluxo).**
> - **Fatia anterior (I8 + contraste + I4 parcial):** `CfgWall_Click` morto removido; `AccDim` `#1E6F8F -> #227A9C` (contraste medido: bg 3.43->3.99, texto-sobre-acento 4.75->4.10); tooltips em controles acionaveis (interativos 135/238 -> 170/238; faltam 68, majoritariamente estruturais).
> - **Fatia atual — clareza operacional (2026-12-15, `[IA-opencode]`):** PREVIEW renomeado `PREVIEW / CONSOLE — ESPELHO DA COMPOSITION` e COMPOSITION `COMPOSITION / PROGRAMA — O QUE VAI À SAÍDA`; `GO LIVE` virou acao com rotulo `VOLTAR` quando a saida ja esta em fullscreen; MATRIX explicita `linha=layer / coluna=cena` com legenda inline; ajuda reestruturada em 8 secoes e os itens Ajuda/Atalhos/DMX saltam para secoes diferentes. Contrato congelado por `UiLabelContractTests` (3 testes). Ver ADR em `DECISIONS.md` e fontes em `REFERENCES.md`.
> - **Diagnostico geral da UI:** 160 handlers no XAML, **0 ausentes** no code-behind, **0 botoes sem acao** (4 suspeitos eram falso positivo do parser), 39 `MenuItem` com handler presente. O problema relatado nao era wiring morto, era vocabulario ambiguo.
> - **Validacao:** build Release **0 avisos / 0 erros**; suite **176/176 aprovada** em copia isolada do repositorio (`%LOCALAPPDATA%\Temp\opencode\vj-full-check`) porque o apphost no `bin/Release` original esta travado por `Vj_S0le_0.exe` PID 21948 (instancia elevada; `Stop-Process`/`taskkill /F` negados pelo SO mesmo com autorizacao do usuario). Aviso pre-existente `xUnit1013` em `QlcExportTool.cs` (WIP de outra IA) permanece.
> - **Working tree (atencao para proxima IA):** alem dos arquivos de UI/README/CHANGELOG/ADRs, ha WIP nao-meu de interop DMX (`Vj_S0le_0/Lighting/LightingConfigWindow.*`, `Vj_S0le_0/Lighting/DmxInput.cs`, `Vj_S0le_0/Lighting/QlcInterop.cs`, `Vj_S0le_0.Tests/LightingInteropTests.cs`, `Vj_S0le_0.Tests/QlcExportTool.cs`). `MainWindow.xaml.cs` chegou a ficar corrompido/mojibake em rodada anterior e foi restaurado do HEAD; nao propagar essa corrupcao.
> - **Fatias I2/I3/I5 entregues (2026-12-15, `[IA-devin]`):** I2 = cabeçalho de coluna da MATRIX virou trigger TAKE (1 clique = look); I3 = cor por escopo nos faders (LAYER ciano / SURFACE magenta / SLICE âmbar / MASTER+SENS claro); I5 = **workspaces de layout** — schema v24 `ui.workspaces`, linha LAYOUT no inspector com 4 presets (PERFORMANCE/SETUP/MIX/MINIMAL) + SALVAR/×; restaura modo console, abas e seções ao reabrir o projeto (ADR-005; tamanho de painéis ficou fora — sem splitters). Suíte 204/204.
> - **Fatia atual — I4 no MainWindow (2026-12-15, `[IA-devin]`):** `MainWindow.xaml` ficou com tooltips em **todos** os controles interativos (17 adicionados: menus Opções/FX, 11 Expanders de seção, 2 botões de fechar overlay). Restam ~46 na `LightingConfigWindow.xaml`, que está em WIP de outra IA — não tocada. Suíte 201/201.
> - **Proximo corte (ordem recomendada):** I4 restante na `LightingConfigWindow` (quando o WIP de interop assentar) e continuar I1/I2 (coluna = trigger). I1 ja tem fatias 1-2 entregues: abas FONTES/MAPA/LUZ/SISTEMA/SAIDA por visibilidade + aba contextual por workspace, sem mover `x:Name` (ver CHANGELOG). Separado da UI: `ShaderLibrary/audio-rings.fs` e "sumiram parametros dos shaders" (agente dedicado); conflito DMX<->video diagnosticado como **isolado**, com uma contradicao latente `sl3000` em `LightingModule.SendSerial:766` aguardando decisao humana (ver `AI_HANDOFF.md`, secao Conflitos).
> A linha de base abaixo foi **medida no código atual** (inventário automatizado
> sobre `MainWindow.xaml` + `MainWindow.xaml.cs`), e cada item é fundamentado em
> referência real da comunidade (Resolume, Ableton, MadMapper, TouchDesigner,
> After Effects, MCast). A execução é por fatias: cada fatia entra com build
> limpo + suíte verde + CHANGELOG, sem tocar em contrato de projeto.

### 4.1 Inventário medido (linha de base)

| Métrica | Valor medido | Onde |
|---|---:|---|
| `MainWindow.xaml` | 198.320 B | XAML monolítico único |
| `MainWindow.xaml.cs` | 487.201 B / 11.197 linhas | code-behind monolítico único |
| Controles de UI catalogados | 748 | `MainWindow.xaml` |
| Controles **nomeados** (`x:Name`) | 383 |idem |
| Handlers implementados | 194 | `MainWindow.xaml.cs` |
| Handlers ligados no XAML | 177 |idem |
| Handlers ligados **por código** (`AddHandler`) | 16 |idem |
| **Codigo morto** (implementado, sem referencia) | **0** (era 1: `CfgWall_Click`, removido 2026-12-15) | `MainWindow.xaml.cs` |
| Sliders / Combos / TextBoxes / Botões | 48 / 18 / 23 / 99 |idem |
| Seções `Expander` no inspector | 11 | `ChromeRight` |
| Tooltips | `MainWindow.xaml`: **100 % dos interativos** (I4 concluído nele, 2026-12-15); `LightingConfigWindow.xaml`: ~46 pendentes (WIP de outra IA) |idem |
| Concentração no painel `ChromeRight` | **127 controles** (33 % da UI) | 60 `TextBlock`, 23 `Button`, 20 `Slider`, 8 `Expander`, 6 `ComboBox`, 4 `TextBox` |
| `MappingInspectorPanel` | 33 controles (**15 sliders**) | `ChromeRight` |
| `GenParamsBox` | 19 controles (**9 sliders**) | `ChromeStrips` |

**Rótulos ambíguos encontrados** (mesmo texto em控件 diferentes → risco de
conflito perceptual): `100 %` × 3 (`DeckMasterVal`, `LightingMasterText`,
`LightingSensText`), `1.00` × 6 (params do generativo), `OFF`/`off` × 12
(um por módulo), `--` × 5 (valores vazios), `PANIC` × 2 (topbar + deck).

### 4.2 Mapa de arquitetura (A–H) e onde cada módulo vive hoje

| Módulo | Papel (brief) | Onde vive hoje | Diagnóstico |
|---|---|---|---|
| **A** Grid central Layers × Columns | matriz de clipes, coluna = trigger | `LayerMatrixPanel` (runtime) + `// DECK` (`DeckStrip`) | Cabeçalho de cada coluna executa TAKE; célula seleciona/audiciona. A grade atual alinha slots pelo índice da lista de layers de cada cena |
| **B** Painel de Layers (esq.) | lista + fader de opacidade + solo/mute/bypass/blend | `LayerListPanel` + inspector | Lista existe; opacidade só no inspector (1 slider) |
| **C** Colunas / Cues (topo) | faixas numeradas = colunas, trigger por coluna | `// DECK` (células de cena, CUT/FADE/WIPE) | Conceito é "cena", não "coluna"; sem BPM/beat por coluna |
| **D** Inspector (dir.) | contexto da seleção | `ChromeRight` + `MappingInspectorPanel` | **127 controles num scroll** — o gargalo da UI |
| **E** Transporte (rodapé) | play/pause, BPM, tap, master, crossfader, panic | `ChromeVt` (transporte de *vídeo*) + `ChromeFooter` + `DeckStrip` | **Transportes de naturezas diferentes misturados** (mídia × performance) |
| **F** Efeitos / Moduladores | cadeia de FX por layer, bypass | `// GENERATIVE` + shader global (`Shaders/`) | **Shader é global, não por layer** (declarado no `3.1`) |
| **G** Media browser | árvore de mídia, preview, drag p/ grid | `MediaBank` + `VideoPick` | Sem browser visual; sem drag-and-drop |
| **H** Top bar | projeto, presets, FPS, fullscreen | `ChromeTop` (23 controles) | Coerente; falta workspace/preset |

### 4.3 Especificação visual (medida, não opinativa)

**Paleta — hoje vs. brief, com contraste WCAG 2.1 calculado:**

| Token | Atual | Razão sobre `Panel` | Brief | Razão sobre `#12121A` |
|---|---|---:|---|---:|
| fundo app | `#07090C` | — | `#0A0A0F` | — |
| fundo painel | `#0D1218` | — | `#12121A` | — |
| texto | `#EAF2FA` | **16,6:1 AAA** | `#EAF2FA` | 16,5:1 AAA |
| secundário | `#9AB0C6` | **8,4:1 AAA** | — | — |
| terciário | `#7E93A8` | 5,9:1 AA | — | — |
| acento ciano | `#45D2FF` | **10,7:1 AAA** | `#00F0FF` | **13,2:1 AAA** |
| acento magenta | `#FF3D9A` | 5,7:1 AA | `#FF2E97` | 5,4:1 AA |
| verde | `#43E2A0` | 11,3:1 AAA | `#B4FF39` (lime) | **15,4:1 AAA** |
| **acento dim** | `#227A9C` (era `#1E6F8F`, 2026-12-15) | ~4.0:1 vs bg / ~4.1:1 texto-sobre-acento (antes 3.43/4.75) | - | - |

> **Achado objetivo:** o brief é **melhor** que o atual em ciano (13,2 vs 10,7) e
> o lime entra em AAA; o magenta fica em AA nos dois. O único item reprovável
> hoje é `AccDim` (#1E6F8F) — usado como texto, está em 3,04–3,54:1, abaixo de
> AA para texto normal. **Ação: `AccDim` sai de uso como texto** (só borda/
> AA para texto normal: acao aplicada (2026-12-15) -> `AccDim=#227A9C` (bg 3.99 / texto-sobre-acento 4.10; medido). Regra: acento secundario = selecao/borda/fill, nao texto pequeno. Cores do brief = parcimonia.
> ciano = estado ativo/seleção, magenta = clip, lime = confirmação/ON.

**Tipografia:** `Segoe UI` 12 (corpo) + estilo `Mono` (Consolas) já existente
para números — mantidas. Trocar para Inter/Space Grotesk é *alternativa B*:
ganho tipográfico real, mas **risco de reflow** em show e dependência de
fonte instalada na máquina do palco. Decisão: manter + adiar.

**Grid de espaçamento:** base **4 px** (WPF). Raios: `Margin 12` (painel),
`8` (bloco), `4` (item), padding de botão `6,3` — **já é o padrão do XAML**.
Altura mínima de linha interativa: 24 px (botão), 16 px (label).

**Estados visuais (o que muda, em px/cor):**

| Estado | Fundo | Borda | Texto | Glow | Cursor |
|---|---|---|---|---|---|
| `[normal]` | `Raised #141C26` | `Hairline #2A3A4D` 1 px | `Muted #9AB0C6` | — | default |
| `[hover]` | +6 % lum | `AccDim` 1 px | `Text #EAF2FA` | — | hand |
| `[active]` | `Acc #45D2FF` 18 % | `Acc` 1 px | `Acc` | `Acc` 2 px @ 40 % | hand |
| `[disabled]` | `Raised` 50 % op. | `Hairline` 50 % op. | `Faint` 60 % op. | — | default |
| `[focus]` | inalterado | `Acc` 1 px + `Acc` 2 px halo | `Text` | `Acc` 2 px @ 55 % | — |

**Hierarquia e z-index:** `Canvas` de saída (0) → `Chrome*` (10) → overlays de
edição `MappingOverlay`/`AdvancedOutputOverlay` (20) → `MidiMapOverlay` (30) →
`DevicesOverlay` (40) → `HelpOverlay` (50) → menus WPF (60). **Regra dura:** o
transport (`ChromeVt`) e o `// DECK` **nunca** ficam sob overlay e nenhum
overlay cobre o rodapé de forma permanente (hoje o `HelpOverlay` é o único
que ocupa a tela toda — é didactic, fecha com `Esc`).

### 4.4 Propostas item a item

---

#### I1 — Inspector: de 1 scroll de 127 controles para 6 abas contextuais

> **Status (2026-12-15, `[IA-devin]`): fatias 1-2 entregues** — 5 abas FONTES / MAPA / LUZ / SISTEMA / SAÍDA no topo do `ChromeRight`, por **visibilidade** dos grupos existentes (6 `TabPanel*`), sem mover nenhum `x:Name`; aba lembrada por workspace LIVE/MAP (default MAPA). Menus de Configurações ativam a aba certa. Próximas fatias possíveis: default contextual mais fino (ex.: LUZ quando iluminação ativa) e a visão final de 6 painéis reais.

**ANTES**

```
┌─ ChromeRight (ScrollViewer, 127 controles) ─────────┐
│ // CAMERA / NDI / VIDEO / KINECT                    │
│ // LAYERS   ← lista + opacidade                     │
│ // MATRIX   ← colunas × layers                      │
│ // MAPPING CONTEXT ← 15 sliders, XY pad, máscara    │
│ ▸ // SCHEDULE      (collapsed)                      │
│ ▸ // LIGHT         (collapsed)                      │
│ ▸ // OSC           (collapsed)                      │
│ ▸ // WALL          (collapsed)                      │
│ ▸ // PROGRAM OUT   (collapsed)                      │
│ ▸ CORREÇÃO DE COR (slice)  (collapsed)             │
│ ▸ MONITOR OUT / DRIVER    (collapsed)               │
│ ▸ SAÍDA / PROJETOR         (collapsed)              │
│ ▸ PIANO POR CÂMERA         (collapsed)              │
│ ... ↓ rolar ~3.000 px até o fim                    │
└──────────────────────────────────────────────────────┘
```

**DEPOIS**

```
┌─ Inspector ─────────────────────────────────────────┐
│ [CLIP] [LAYER] [MAPA] [CENA] [LUZ] [SISTEMA]       │ ← abas
├──────────────────────────────────────────────────────┤
│ CLIP   → opacidade, blend, in/out, volume, AUDIO    │
│ LAYER  → opacidade, rect X/Y/W/H, XY pad, ordem     │
│ MAPA   → surface, slice, máscara, grade, correção   │
│ CENA   → cena ativa, transition, crossfader          │
│ LUZ    → master, SENS, patches, DMX in               │
│ SISTEMA→ áudio, MIDI, NDI, OSC, saída, schedule     │
└──────────────────────────────────────────────────────┘
   (aba abre com a seleção contextual; 6 abas = 6 Expander atuais)
```

| ELEMENTO | MUDANÇA | MOTIVO | REFERÊNCIA | IMPACTO NO VJ | RISCO |
|---|---|---|---|---|---|
| `ChromeRight` | 127 controles em scroll → 6 abas contextuais | o VJ não rola 3.000 px em show; o parâmetro some porque está longe | **MadMapper** §5 Tool Panels (dropdown troca de painel; painel = uma tarefa) + **TouchDesigner** *Pane* (um pane = uma tarefa; 9 tipos) + **Ableton** (coluna = uma função, sem misturar) | **Alto** — alvo de todo parameter lookup; encontra em 1 clique | **Médio**: mover `x:Name` sem reescrever (binding/handler preservados); falha = binding quebrado → build não acusa, teste de UI sim |

---

#### I2 — Grid Columns × Layers: a coluna passa a ser o trigger

**ANTES**

```
// DECK  →  [Cena1][Cena2][Cena3][Cena4][Cena5]   ← trigger = CENA
// MATRIX →  linhas = layers, colunas = cenas, célula clicável
            (a coluna não dispara nada; o "look" inteiro exige N cliques)
```

**DEPOIS**

```
        COL 1      COL 2      COL 3      COL 4
L1   ┌────────┬────────┬────────┬────────┐   ▲ clique na
L2   │ clip   │ clip   │ clip   │ clip   │   │ coluna = dispara
L3   │ clip   │ clip   │ clip   │ clip   │   │ os 3 clips
L4   └────────┴────────┴────────┴────────┘   ▼
      └─ clica no cabeçalho da coluna = "look" completo
```

| ELEMENTO | MUDANÇA | MOTIVO | REFERÊNCIA | IMPACTO NO VJ | RISCO |
|---|---|---|---|---|---|
| cabeçalho de coluna | passa a ser **trigger** (clique = todos os clips da coluna) | "disparar um look" é o gesto central do VJ; hoje exige ativar N layers | **Resolume**: *"A column is a vertical row of clip slots. Then you can play them all at the same time by triggering the column, using the column itself as the trigger."* + **Ableton** *"spreads out clips that should play together across tracks in rows, or what we call scenes"* | **Alto** — 1 clique = 1 look | **Médio-alto**: semântica cena × coluna; precisa mapear 1:1 sem quebrar `SceneModule` |

---

#### I3 — Escopo explícito: opacidade de **layer** ≠ opacidade de **clip**

**ANTES** (rótulos repetidos, sem escopo)

```
LAYER OPACITY   [====|------]   --        ← cinza
SURFACE OPACITY [====|------]   --        ← cinza
SLICE OPACITY   [====|------]   --        ← cinza
master 100%   sens 100%   deck master 100%   ← 3 "100%" iguais
```

**DEPOIS** (cor = escopo)

```
LAYER  OPACITY  [====|------]  --   ▮ barra CIANO  (linha da grid)
CLIP   OPACITY  [====|------]  --   ▮ barra MAGENTA (célula)
MASTER          [====|------] 100%  ▮ barra LIM (global)
SENS            [====|------] 100%  ▮ barra LIM (reatividade)
```

| ELEMENTO | MUDANÇA | MOTIVO | REFERÊNCIA | IMPACTO NO VJ | RISCO |
|---|---|---|---|---|---|
| faders de opacidade | cor por escopo + rótulo explícito (`LAYER`/`CLIP`/`MASTER`/`SENS`) | 3 rótulos "100 %" idênticos = ambiguo em 2 s de show | **Resolume** *Composition controls* (X, B, S, M, A, V por layer — controles por layer, não por cena) + WCAG 2.1 (cor não é o único sinal: rótulo também muda) | **Médio** — elimina erro de mixagem em show | **Baixo**: só cor + texto; zero mudança de contrato |

---

#### I4 — Tooltips: 19 % → 100 % dos controles interativos

| ELEMENTO | MUDANÇA | MOTIVO | REFERÊNCIA | IMPACTO NO VJ | RISCO |
|---|---|---|---|---|---|
| 604 controles sem tooltip | tooltip em todo botão/slider/combo interativo, com **atalho e unidade** no texto | "MASTER 100 %"? "SENS"? — o VJ não abre o manual em show | padrão de UI do próprio projeto (os botões de menu já trazem tooltip) + **WCAG 2.1** 3.3.2 (*Labels or Instructions*) | **Médio** — remove hesitação de 1 s por controle | **Baixo**: texto estático |

---

#### I5 — Workspaces salvos (Performance / Setup / Mix / Minimal)

**ANTES**

```
um único layout; esconder painel = recolher Expander e re-descobrir no scroll
```

**DEPOIS**

```
WORKSPACE: [Performance] [Setup] [Mix] [Minimal] [Reset]
  → grava: abas do inspector, pains visíveis, tamanho dos painéis
  → persiste no projeto (schema v22: ui.workspaces[])
```

| ELEMENTO | MUDANÇA | MOTIVO | REFERÊNCIA | IMPACTO NO VJ | RISCO |
|---|---|---|---|---|---|
| workspaces | salvar/restaurar arranjo + **Reset** | show ≠ setup ≠ mix; hoje o layout é fixo | **After Effects**: *"drag panels to new locations, move panels into or out of a group, and undock a panel so that it floats in a new window"* + *"Save as New Workspace"* + *"Reset to Saved Layout"*; **MCast**: *"Save the arrangement through View > Workspace > Save Workspace"*, *"Load Workspace restores a saved arrangement. Reset Workspace restores the default arrangement"*; **TouchDesigner**: *Layout Strip* (single/quad/vertical/horizontal/tri) salvo no `.toe` | **Alto** — preparo de show em 1 clique | **Médio**: novo bloco no schema (v22) + roundtrip de teste |

---

#### I6 — Painéis flutuantes (fase 2 do I5, **não** no mesmo corte)

| ELEMENTO | MUDANÇA | MOTIVO | REFERÊNCIA | IMPACTO NO VJ | RISCO |
|---|---|---|---|---|---|
| painéis | desacoplar (undock), redimensionar, agrupar em abas, "on top" | ecrã de palco ≠ ecrã de preparação | **MadMapper**: *"By clicking on the undock button, the panel will detach"* + *"Keep this panel on top of other windows"*; **MCast**: *"Move and resize panels, and group compatible panels as tabs in the same workspace"* | **Médio** | **Alto**: reescrever o `Window`/`Grid` atual (WPF `Window.Owner` + `AdornerDecorator`); risco de z-order/foco |

---

#### I7 — Separação de linguagens: `MainWindow.xaml.cs` (487 KB) → partial classes por domínio

**ANTES**

```
MainWindow.xaml.cs  11.197 linhas
  campos · inicialização · smokes · mapping · devices · deck · luz · OSC ·
  schedule · ajuda · teclado · render · media  ← TUDO junto
```

**DEPOIS**

```
MainWindow.xaml.cs      (core: campos, ciclo de vida, loop, teclado)
MainWindow.Smokes.cs    MainWindow.Mapping.cs   MainWindow.Devices.cs
MainWindow.Deck.cs      MainWindow.Lighting.cs  MainWindow.Scheduler.cs
MainWindow.Osc.cs       MainWindow.Output.cs    MainWindow.Help.cs
```

| ELEMENTO | MUDANÇA | MOTIVO | REFERÊNCIA | IMPACTO NO VJ | RISCO |
|---|---|---|---|---|---|
| code-behind | 1 arquivo → 10 partial classes (a classe **já é `partial`**) | 487 KB、数万交叉引用 é o oposto de "linguagens isoladas"; o brief exige "UI / estado / mídia / efeitos" separados | `AGENTS.md` (módulos isolados) + **Clean Architecture** (dependência aponta p/ dentro) | **Nenhum** (puramente estrutural) | **Baixo se mecânico**: já tentado nesta sessão — o split automático deixou 2 erros de compilação e foi **revertido** (sem estado quebrado); refazer com parser de C# real, build+suíte a cada fatia |

---

#### I8 — Código morto: `CfgWall_Click`

| ELEMENTO | MUDANÇA | MOTIVO | REFERÊNCIA | IMPACTO NO VJ | RISCO |
|---|---|---|---|---|---|
| `CfgWall_Click` (12 linhas) | **remover** (ou religar no menu) | duplicata exata de `FxToggle_Click`/`case "wall"` (`ToggleWall()` + `SyncOptionsMenu()`); implementada, nunca chamada | inventário automatizado (194 handlers vs 177 no XAML) | **Nenhum** | **Nulo** — mas confirmar com o artista se o item de menu "Video Wall" (que usa `FxToggle_Click`) é o caminho desejado |

---

#### I9 — (opcional, backlog) Media browser flutuante com preview em hover e drag p/ grid

| ELEMENTO | MUDANÇA | MOTIVO | REFERÊNCIA | IMPACTO NO VJ | RISCO |
|---|---|---|---|---|---|
| `MediaBank` + `VideoPick` | árvore de mídia flutuante, preview em hover, drag p/ a grid | hoje: file picker por diálogo (1 clique por arquivo) | **MadMapper** *Library* (painel dedicado de mídia) + **Resolume** (clip grid com thumbnail) | **Médio** | **Médio** — novo painel + DnD WPF |

### 4.5 Alternativas visuais comparadas (item I1 — a decisão mais contestável)

| | **A — Abas (segmented)** | **B — 3 colunas fixas** | **C — Inspector flutuante** |
|---|---|---|---|
| Wireframe | `[CLIP][LAYER][MAPA][CENA][LUZ][SISTEMA]` + 1 coluna | `CONTEÚDO │ MAPA │ SISTEMA` (3 colunas) | caixa flutuante sobre o canvas, junto à seleção |
| Vantagem | 1 clique, sem scroll, cabe em 300 px | tudo visível, sem navegação | contexto no ponto de uso |
| Desvantagem | ~2 cliques p/ achar (aba → controle) | 3 colunas espremem 127 controles | cobre o canvas; posição vira problema |
| Z-index | trivial (mesmo painel) | trivial | precisa de `AdornerDecorator`/overlay |
| Referência | **MadMapper** (painel por tarefa) | **TouchDesigner** (pane split) | **After Effects** (painel flutuante) |
| Risco | **Baixo** | Médio (reflow do grid) | Alto |

> **Recomendação: A (abas) como base**, com **C** como *fase 2 opcional*
> restrita ao bloco MAPA (que hoje pede 15 sliders + XY pad + máscara num
> espaço de 300 px). **B** fica de fora: manter 127 controles visíveis
> contradiz o "minimalismo é regra" do brief e não cabe em 1440×810.
> Critério de escolha: o que a **comunidade** já provou em palco — Resvolume,
> MadMapper e TouchDesigner usam **um painel = uma tarefa**, nunca 127
> controles empilhados.

### 4.6 ✅ VALIDAÇÃO

| Critério | S/N | Evidência |
|---|---|---|
| Fluxo **Layer → Column → Clip → Parâmetro → Efeito** coerente? | **S** | I2 (coluna = trigger), I3 (escopo layer ≠ clip), I1 (parâmetro no contexto da seleção); I6/FX por layer fica em backlog declarado (3.1) |
| **Zero regressão**? | **S** | nada aplicado nesta fatia (só documentação); o split tentado foi revertido e o build está **0 avisos / 0 erros** |
| **Zero órfãos**? | **N — 1 pendente** | `CfgWall_Click` identificado e com decisão proposta (I8); os outros 16 "órfãos" do inventário são wiring **por código** (`AddHandler`) — falso positivo do parser |
| **Zero conflitos**? | **S (parcial, documentado)** | I3 elimina os "100 %" ambíguos (3 ocorrências) e 12 "OFF/off"; o escopo de `AccDim` como texto fica abaixo de AA e está marcado para correção |
| Estética **cyberpunk minimalista**? | **S (parcialmente)** | paleta já é cyberpunk (#07090C/#45D2FF/#FF3D9A/#43E2A0); a cunha do brief é **melhor** (ciano 13,2:1, lime 15,4:1) — migração é ganho de contraste, não reestilização |
| Contraste **AA/AAA**? | **S, com 1 ressalva** | medido: texto 16,6:1 (AAA), muted 8,4:1 (AAA), ciano 10,7:1 (AAA), verde 11,3:1 (AAA), magenta 5,7:1 (AA); **`AccDim` 3,34:1 falha** → marcado para ≥ `#2E86A8` |

**Ordem de execução proposta** (cada fatia = build + suíte + CHANGELOG):

1. **I4** tooltips + **I8** código morto + correção do `AccDim` → *risco baixo, ganho imediato*
2. **I1** abas do inspector (mover sem reescrever `x:Name`)
3. **I2** coluna = trigger
4. **I5** workspaces (schema v22)
5. **I7** separação em partial classes (com parser de C# real)
6. **I6** painéis flutuantes · **I9** media browser (backlog)

---

## Estado por fase (roteiro)

| Fase | Nome | Status | Evidencia |
|---|---|---:|---|
| 0 | Fundacao | ✅ Concluída | Build Release, `RISKS.md`, CI `ci` verde no GitHub (`b30fb50`) |
| 1 | Motor Basico | ✅ Concluída | Smoke 10/10 `clean`, `handles_delta=0`, GPU `p50=0,38ms`, 96 FPS na GTX 1650 e validação visual na saída 2x2/4K |
| 2 | Projetos | ✅ Concluída no software | Roundtrip UI por handlers reais, JSON versionado, backups, autosave e recovery |
| 3 | Midia/Codecs | ✅ Concluída | PNG/JPG/BMP, webcam, MF/NV12 na GPU; 1080p medido a ~91 FPS |
| 4 | Saidas | ✅ Concluída | Preview/fullscreen/segunda tela, projetor BenQ validado (UI tela 1 + fullscreen Display 2), hot-plug e latência dentro do budget |
| 5 | Performance VJ | ✅ Concluída | Cenas, crossfade, presets, banco e soak de 1h (`fps_avg=110,10`) |
| 6 | Video Mapping | ✅ Concluída | Homografia, máscaras, editor `M`, persistência, 8 quads a 86,6 FPS e gate projetor validado |
| 7 | MIDI | ✅ Concluída | winmm in/out, learn, MIDI MAP, persistência, hot-plug e APC40 validado (Gate B) |
| 8 | Webcam Piano | ✅ Concluída | Frame differencing, escalas, note on/off, smoke + câmera real/Vital confirmado (Gate D) |
| 9 | Audio Reativo | ✅ Concluída | waveIn, FFT, bandas, onsets, BPM; captura real + Gate C (guitarra/Studio 24c) validados |
| 10 | Shaders GLSL/ISF | ✅ Concluída | GLSL/ISF, hot reload, aliases, erro isolado e validação visual no projetor (2026-12-10) |
| 11 | Arte Generativa | Concluida | 8 modos GLSL, DETAIL/COLOR/REACT/SYMMETRY, feedback/audio/Kinect, persistencia (smoke ok) |
| 12 | Live Cinema | ✅ Concluída | Timeline, cues, setlist+auto-next, speed, MIDI Clock/MTC/LTC validados ao vivo |
| 13 | Videoarte | ✅ Concluida | Transporte once/loop/pingpong, in/out, velocidade e seek (smoke videoart ok) |
| 14 | Videodanca | ✅ Concluída (base) | Tracking `webcam_motion` (blob tracker) + `kinect_skeleton` validados fisicamente; uniforms `u_tracking_*`, MIDI CC, smoke ok |
| 15 | Instalacoes Interativas | ✅ Concluída | Heartbeat + watchdog headless + kiosk `--install` + startup Windows + scheduler por relógio (schema v16); stress-test do watchdog e boot via `--install-register` validados |
| 16 | Iluminacao DMX | Software aprovado (v16/P4) | Art-Net/sACN/serial, pixel maps, SL3000/ParLEDs; pendente mapa P4 RGBW + fixture editor + RDM/WLED real |
| 17 | Profundidade | Software base | `kinect_depth` no tracking; pendente `kinect:player`/`rawdepth` com pessoa real |
| 18 | Point Cloud | Software + Kinect físico validados | Grade 320×240 + wire grid + sprites; `kinect:pointcloud*` (RGB/depth/IR) e `webcam:`/`ndi:` `:pointcloud` validados; pendente parallax/FPS em palco |
| 19 | Interoperabilidade | OSC pronto em software | Ponte OSC `/vj/*` bidirecional schema v18; pendente validar c/ TouchDesigner/Ableton/Resolume |
| 20 | Video Wall | Pronta para gate físico | Células por tela/quadrantes, console separado e persistência; pendente 3–4 telas reais |
| 21 | Instrumento Audiovisual | Software + HD User Facing validados | `SignalBusCore` (port Ctrl-v-0); OSC `/vj/signal/*` reativo ao vivo; pendente Kinect/EOS/ASIO |
| 22 | Video local com audio | Software pronto | `VideoAudioBus` + `audio_enabled` schema v19; pendente validação ao vivo + toggle por layer |
| 23 | FX/Shaders como camadas | Planejada | ADR em `DECISIONS.md`; pendente decisão do usuário antes de implementar |

## Pendências em aberto — todas as IAs (2026-12-18)

> Fonte canônica detalhada: `DIAGNOSTICO_2026-12-18.md`. Esta lista é o
> ponto de entrada para qualquer IA continuar o projeto — **pegar um item,
> implementar, verificar (build Debug + `dotnet test` Release + smoke
> específico), atualizar CHANGELOG/AI_HANDOFF e commitar `[IA-nome]`**.
> Itens P0 dependem de hardware/usuário — não marcar como concluído sem
> evidência física (`[EXECUTADO]`/`[ESCRITO]`/`[SUPOSTO]` no ROADMAP).

### P0 — hardware/ambiente (precisam do artista)
- [~] **P0-1** `Audiosrv` crash-loop (`audiosrv.dll 0xc0000005`) — serviço
      RUNNING e 386 crashes são de nov/2026 (antigos, sem recorrência);
      `--smoke-audio` passa. Manter observação; critério segue:
      `waveInGetNumDevs() > 0` + Studio 24c 15 s sem queda
- [ ] **P0-2** Kinect 1473 × HD UserFacing × áudio — USB separado, mic do
      Kinect desabilitado, `kinect:player` com pessoa acendendo players 1–6
- [ ] **P0-3** Gate E — wall 2×2 real (`--wall --wall-screens=0,1,2,3` → `wall=ok:cells=4`)
- [ ] **P0-4** P4 RGBW mapa DMX 49–64 — sonda física; **nunca zerar canais**
- [ ] **P0-5** Projetor BenQ — quads + latência (PresentMon/fotodiodo)
- [ ] Validação visual S/G + câmera no Release pelo artista
- [ ] Rebuild `bin/Release` quando os `dotnet.exe` elevados liberarem

### P1 — código/produto (qualquer IA pode pegar)
- [x] **P1-5** Fase 13 — in/out points + atalhos de transporte no videoart
      (verificado 2026-12-18: `I`/`O`/`←`/`→`/`Home`/`End` + botões SET IN/OUT)
- [x] **P1-10** Fase 22 — `audio_enabled` por layer ✅ + `sync_offset` ✅
      (schema v26) + playlist de pasta/deck Resolume-style ✅ (schema v29,
      `playlist_dir` + Auto Pilot por layer) — Fase 22 fechada no software
- [x] **P1-6** Fase 19 — OSC signals piano/mapping/wall + timetag
      (`/vj/piano|mapping|wall/*` + `osc.timetag` #bundle, schema v27);
      falta só validação com TD/Ableton reais
- [ ] Fase 21 — zona→nota no PianoModule; ASIO/síntese interna (P2)
- [ ] Fase 15 — WebUI/remote control; bundles com timetag real
- [ ] Fase 17/18 — `kinect:player`/`rawdepth`, `kinect:rgbd`, textura `u_depth` (depende hw)
- [ ] Fase 20 — video wall 3–4 telas + overlays por célula + edge blending
- [x] **P1-3** Vídeo local ~15 FPS — causa raiz: MF omitia
      `MF_MT_DEFAULT_STRIDE` no NV12 → fallback WPF. Fix: retry de
      negociação com stride hint + `IMF2DBuffer::Lock2D` por frame;
      RGB32 como fallback rejeitado (crash 0xC0000005 no ReadSample).
      5/5 mp4 do artista em NV12/GPU; validação visual pendente
- [x] **P1-4** PAR/DAR do clipe 732×854 — investigado 2026-12-18: `pasp`
      = 1:1 em todos os mp4 do artista; distorção era aspect do rect da
      layer (resolvido por `fit_mode`); sem código a mudar
- [ ] **P1-9** DMX interop na `LightingConfigWindow` — ⚠️ WIP alheio, coordenar
- [~] **P1-8** WASAPI shared p/ captura — ✅ opt-in `audio.input_driver`
      (schema v28, MME segue default); validado em smoke real
      (`--audio --audio-driver wasapi`); falta avaliação em show real
- [ ] Fase 16 Iluminação — fixture editor, MIDI learn, DDP, validação WLED/node — ⚠️ WIP alheio
- [ ] Fase 10 — curadoria ISF de terceiros; Fase 12 — LTC com equipamento real

### P1-2 — arquitetura (aguarda decisão do usuário)
- [ ] **FX/Shaders como camadas (Fase 23)** — picker/categoria/blend/ordem por
      layer + migração schema. ADR pronto; **não implementar sem OK do usuário**

### P1-11 a P1-14 — refactors estruturais (um arquivo por vez + suíte entre fatias)
- [x] `RenderModule.cs` (~223 KB) → partial por responsabilidade — feito
      2026-12-22 (`[IA-devin]`): núcleo 1433 linhas + `Capture`, `Wall`,
      `Shaders`, `Generative`, `Overlays`, `Output`, `SceneBlend`,
      `MediaDraw`, `ShaderThumbnails`
- [x] `MainWindow.xaml.cs` (~130 KB) → subdividir por mapa de métodos —
      feito 2026-12-22 (`[IA-devin]`): núcleo ~820 linhas (campos, ctor,
      PreviewKeyDown, Window_Loaded) + `MappingEditor`, `AdvOutputOverlay`,
      `Args`, `Wall`, `Camera`; `Panels.cs` → `LayerPads` + `PlaybackPanels`;
      orquestração de smokes → `Smokes.cs`
- [ ] `MainWindow.Smokes.cs` (~100 KB) → split opcional por domínio
      (orquestração já migrada do xaml.cs; pollers já são por domínio)
- [x] `ProjectDocument.cs`/`ProjectStore.cs` → migradores por faixa de versão —
      feito 2026-12-22 (`[IA-devin]`): `ProjectDocument.cs` (45 DTOs) dividido
      por domínio (`AdvancedOutput`, `Scene`, `Mapping`, `Inputs`, `Fx`,
      `Output`, `Scheduler`, `Lighting`); `ProjectStore` em `partial`
      (`Normalize`, `MediaPaths`). Nota: `Migrate` não tem código por versão —
      os defaults vêm do desserializador; se surgir migração real, criar
      `ProjectStore.Migrate.cs` com passos por faixa de schema.

### P2 — polish/testes/docs
- [ ] Clip Grid 768p/125% DPI com >8 cenas; thumbnails de vídeo no Media Bank
- [ ] Inspector: scroll 768p, colapsar `// CAMERA`, header unificado
- [ ] Smoke OSC headless; `KNOWN_ISSUES.md` consolidado
- [ ] Spout/Syphon (somente se parceiro de estúdio exigir)

### Decisões pendentes do usuário (diagnóstico §5)
1. Prioridade entre P1-2 (FX por camada), refactors P1-11/12 e P1 baixos
2. Autorizar refactors em `RenderModule.cs`/`MainWindow.xaml.cs`?
3. P4 RGBW já tem mapa sondado? (enquanto não, manter v16)
4. Converter itens P1/P2 em checklist com tags em `ROADMAP.md`?

## Próximo roteiro executável

1. **Fechar gates físicos restantes do MVP:** Gate A (medição PresentMon/fotodiodo/quads), Gate E (Video Wall 2x2 com 4 telas) e checklist físico do Gate D (pads/son do piano).
2. **Registrar cada resultado** no formato `[EXECUTADO]`, `[ESCRITO]` ou `[SUPOSTO]` em `ROADMAP.md` e `AI_HANDOFF.md`.
3. **Fases 16–19** (Iluminação/DMX, Profundidade, Point Cloud, Interoperabilidade) seguem o roteiro do `ROADMAP.md` após os gates do MVP.

## Quando o Vj_S0le_0 precisa que você ligue um aparelho

Regra do projeto: **nunca** comece um teste que dependa de hardware sem avisar. O assistente/operador deve dizer em texto claro o que ligar, onde conectar e o que vai aparecer na tela. Sem esse aviso, qualquer resultado de gate físico é inválido.

| Teste / gate | O que ligar antes | Como saber que está pronto |
|---|---|---|
| Fase 1 — validação visual | Nenhum aparelho extra: tela do laptop (GTX 1650) e, se quiser, uma saída externa (controlador 2x2/projetor) | Janela abre, o overlay mostra o FPS e o print da saída tem imagem (não tela preta) |
| Fase 3/4 — webcam e reconexão | Webcam (EOS Webcam Utility ou integrada) | `--list-cameras` mostra o dispositivo; log traz `webcam=ok` |
| Fase 4/6 — projetor e mapping | Projetor 1920x1080@60Hz na segunda saída + segunda tela ativa | `--smoke-output` lista a tela; `F11` joga a saída no projetor |
| Fase 7 — MIDI | Controlador/teclado MIDI USB | Log `[MIDI] Ready: inputs>=1` |
| Fase 8 — webcam piano | Câmera + sintetizador/DAW abertos | Notas disparam no instrumento |
| Fase 9 — áudio reativo | Interface de áudio + música tocando | Bandas/onsets se movem no HUD |
| Fase 20 — Video Wall | 3–4 telas/projetores | Cada célula cai numa tela diferente |

Se o aparelho não estiver disponível, o teste fica registrado como **pendente de hardware** — não como concluído.

## Fase 1 - base estavel

- Janela WPF com viewport OpenGL via `SharpGL.WPF.OpenGLControl` (`RenderContextType=FBO`, `RenderTrigger=Manual`).
- Loop de render em `CompositionTarget.Rendering` chamando `GlControl.DoRender()` (corrige gargalo do `DispatcherTimer` interno do SharpGL).
- `IModule`, `ModuleManager`, `FileLogger`, `FrameTimer`.
- Overlay de FPS/dt/OpenGL/status e simulacao de falha de modulo.
- Diagnostico de recursos no proprio render loop: a cada amostra de FPS o app registra `HandleCount` e `Threads.Count`, e o `[SMOKE-SUMMARY]` traz `handles=last:first:delta` e `threads=last:first`. Serve para provar ausencia de vazamento sem depender de ferramenta externa.
- Smoke args: `--smoke-seconds`, `--simulate-failure-at`, `--smoke-exit`, `--no-dialog`.

### Fase 1 — evidências medidas (2026-12-07)

| Teste | Resultado |
|---|---|
| Smoke 10 ciclos × 5 s (`-IsolateData`) | 10/10 `clean=True`, `handles_delta=0`, threads 25–26, `ALL OK` |
| Fullscreen 1080p na saída 2x2, 70 s | `fps_avg=56,07`, `handles=798:804:-6`, `shutdown clean` |
| Fullscreen 1080p na tela primária, 70 s | `fps_avg=59,77`, `handles` estável, `shutdown clean` |
| Canvas 4K (3840x2160@30) | `fps_avg=59,28`, 4 quadrantes com imagem |
| Latência de GPU (submit→glFinish) | `p50_ms=0,38`, `p95_ms=0,84` |

**Como ler o FPS:** o motor entrega bem mais que 60 (janela 1440x810 deu `96,27` FPS na GTX 1650 e a GPU leva 0,38 ms por frame). Em fullscreen numa saída de 60 Hz o número cai para 56–60 porque o Windows (DWM/vsync) só apresenta 60 quadros por segundo — não é gargalo do app.

**GPU híbrida (NVIDIA + Intel):** um contexto OpenGL usa um adaptador por vez; no modo de palco, o render do app deve ir para a GPU NVIDIA de alto desempenho, enquanto a Intel pode continuar dirigindo a tela e o compositor do Windows. Para configurar o executável atual automaticamente, rode `pwsh -File tools/configure-gpu-preference.ps1`; para uma publicação fora de `bin/Release`, passe `-ExecutablePath <caminho\Vj_S0le_0.exe>`. O script só grava a preferência por aplicativo do usuário atual quando `nvidia-smi` confirma NVIDIA; sem NVIDIA, remove a preferência específica e deixa o Windows decidir. `-Reset` remove a preferência. O efeito começa ao reabrir o app.

**RAM:** não reservar nem limitar memória por máquina. O runtime .NET usa o GC de desktop automaticamente, e os buffers de vídeo/OpenGL dependem da resolução, mídia e GPU; um limite fixo reduziria a margem para projetos maiores e poderia causar pausas. Perfis de qualidade/resolução existentes continuam sendo os controles de palco.

**Controlador 2x2 (MacroSilicon):** o Windows enxerga **uma** tela. Em 1920x1080 roda a 60 Hz; em 4K (3840x2160) só 24–30 Hz. Serve para validar a imagem numa saída externa; não substitui duas telas independentes.

## Fase 2 - Projetos (concluída no software)

- **Formato:** JSON versionado (`schema_version=16`) com `System.Text.Json`.
- **Persistencia:** escrita atomica (`.tmp` + replace/move), validacao de parse antes de aceitar.
- **Autosave:** a cada 30s quando ha alteracao dirty (debounce de 1s).
- **Backups:** copia rotativa em `projects/backups/` (max 5 por padrao).
- **Recuperação:** falha de load tenta backups mais recentes; backup válido restaura o arquivo principal.
- **Validação:** valores fora dos limites são sanitizados no carregamento e antes do save; propriedades aninhadas nulas recebem defaults seguros.
- **Gate validado:** 23 testes aprovados, smoke profundo/UI/restauração com fingerprints idênticos, autosave `ok` e recovery com 5 backups.
- **Robustez de load (2026-12-07):** `ProjectStore.ValidateAndSanitize` agora normaliza coleções antes de sanitizar — qualquer seção nula no JSON (`scenes`, `presets`, `surfaces`, `mapping_routes`, `media_bank`, `metadata` e blocos aninhados como `midi.mappings`, `cinema.cues`, `wall.screens/scenes`, `advanced_output.screens/slices/mask`) vira lista vazia em vez de `NullReferenceException` no `Initialize` dos módulos. Elementos nulos dentro de listas são descartados; **cenas nulas viram cenas vazias** para preservar a estabilidade dos índices usados por cues, mapeamentos MIDI e células do wall. `surface.Corners` nulo cai para `UnitSquare()`. Coberto por 3 testes de regressão.
- **Smoke:** `--smoke-project-roundtrip` valida save/reload no runtime; `--smoke-autosave` valida persistência automática.

Arquivo padrão: `bin/.../projects/default.vjs0le.json`.
Para separar dados do executável, use `--data-dir <pasta>`; somente `projects/` e `logs/` são redirecionados.

## Build e execucao

```powershell
dotnet restore Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj
dotnet build Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release
dotnet run --project Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release
```

### Pacote instalável de teste (Windows x64)

```powershell
powershell -ExecutionPolicy Bypass -File tools/package-portable.ps1 -Configuration Release
```

Gera `dist/VjS0le-win-x64.zip`, autocontido (runtime .NET incluso), com os
shaders, projetos de exemplo rastreados no Git e `install-portable.ps1`.
Extraia o ZIP e execute `install-portable.ps1` para instalar em
`%LOCALAPPDATA%\Programs\Vj_S0le_0` e criar um atalho no Desktop. Projetos e
logs ficam em `%LOCALAPPDATA%\Vj_S0le_0`, fora da pasta de instalação.
Não requer .NET SDK nem privilégios de administrador. Para publicar outra
arquitetura, passe `-RuntimeIdentifier win-arm64` e valide em hardware ARM64.
NDI Runtime, Kinect SDK e drivers de câmera/áudio continuam opcionais e estão
listados no `LEIA-ME.txt` dentro do pacote. O empacotador inclui somente
projetos rastreados pelo Git, não arquivos locais de `bin/`.

## Teste rapido (vj-test.bat)

O launcher `Vj_S0le_0/vj-test.bat` reune os cenarios de validacao — duplo clique e escolha:

| Opcao | Args | Valida |
|---|---|---|
| 1 Normal | `--no-dialog` | console windowed (padrao MadMapper: sempre abre com UI) |
| 2 Audio real | `--audio --audio-in "Studio 24c"` | bandas/BPM/onsets com sinal de verdade |
| 3 Camera + Piano | `--piano --midi-out "LoopBe Internal MIDI"` | webcam (default) + notas MIDI via loopback |
| 4 VITAL synth | piano + LoopBe in/out | VITAL standalone recebe as notas (MIDI input = LoopBe) |
| 5 Ableton Live | `--piano --midi-out "LoopBe Internal MIDI"` | Live: Preferences > MIDI Ports, LoopBe como INPUT TRACK |
| 6 Generativo | `--generative --audio` | shader audio-reativo (`G` cicla 8 modos, incluindo `rotoscope`, `signals` e `acid` — domain-warp "liquid" reativo ao Kinect) |
| 7 Wall 1x2 | `--wall --wall-screens=0,1 --wall-console=0` | console na tela 1, saida limpa na tela 2 |
| 8 Smokes | bateria `--smoke-*` | regressao automatica |

Equivalente manual: `Vj_S0le_0.exe --list-audio` / `--list-cameras` listam dispositivos; `--wall-console=N` escolhe qual tela fica com o console no modo wall; `--render-scale=N` (ex.: `=2`) renderiza o programa em N× a resolucao da janela e apresenta downscaleado — simulacao de saida 4K em monitores menores (nao se aplica as celulas do wall, que renderizam na resolucao nativa de cada tela).

### Instalacao desatendida (Fase 15)

- **`--install`**: modo kiosk — program-out fullscreen limpo (sem HUD/overlays) + sem dialogs; o console de operacao fica no monitor principal. Combine com `--out-screen=N`/`--out-res=`.
- **`--install-register` / `--install-unregister`**: grava/remove `"Vj_S0le_0 Install"` em `HKCU\...\Run` — o app sobe sozinho no boot do Windows, sem admin.
- **Watchdog**: `Vj_S0le_0.exe --watchdog --target-exe "<exe>" --target-args "--install --no-dialog"` — processo headless que lanca o show e o **reinicia automaticamente** se travar ou morrer. Vigia `heartbeat.json` (~1 Hz: pid/frames/fps/health); stall >15s (`--stall`) ou exit → kill + backoff 30s→5min (só conta heartbeat do pid atual — restart não dá falso stall no boot). Para parar tudo: crie `watchdog.stop` na pasta do exe. Log em `logs/watchdog.log`. **Stress-test validado (2026-12-10):** `--freeze-at=N` congela a UI thread de propósito — watchdog detectou stall em ~11s, matou e relançou com backoff 30s→60s.
- **Scheduler** (`// AGENDA` no inspector ou `scheduler` no projeto, schema v16): painel com ON/OFF, lista de itens (clique seleciona, `×` remove, `+ ADD` cria), editor de horario `HH:mm`, ação `scene`/`next`/`prev`/`play`/`pause`/`stop` (transporte do cinema), índice da cena e toggles de dia (bitmask seg=1..dom=64, 127=todos). Dispara por relogio de parede 1x por minuto — ex.: abrir num horario, trocar de cena ao meio-dia, dar play na session.

## Gravacao da saida (MP4)

- **Como usar (como o "Record" do Resolume):** clique em REC no rodape (ou Ctrl+R) para comecar; clique de novo para parar e finalizar o arquivo.
- **Onde salva:** `DataDir/recordings/<nome-do-projeto>_<data-hora>.mp4` (por padrao DataDir e a pasta do exe; com --data-dir vai para essa pasta).
- **Formato:** MP4 H.264 via Media Foundation do Windows (nao precisa instalar ffmpeg).
- **CLI:** --record "C:\caminho\saida.mp4" grava durante a sessao e finaliza ao fechar a janela.
- **Smoke:** --smoke-record grava ~4 s, reabre o MP4 com o proprio leitor do app e confere bytes, tamanho e orientacao (amostra de pixel topo/base). Rodar junto com --smoke-seconds N --smoke-exit --no-dialog.
- **Limitacao medida:** video sem audio   o app ainda nao tem mix master de audio para gravar junto.
- **Comportamento:** a captura le o FBO da composicao (o frame real do show, depois do compose) via glReadPixels - nunca o backbuffer com overlays do operador; se o codificador atrasar, frames sao descartados em vez de travar a saida ao vivo.
- **So a composicao no arquivo:** o MP4 contem media + FX (generativo/shader). Os overlays de diagnostico (barras de audio e grade do piano) sao exclusivos da tela do operador, desenhados depois de apresentar/espelhar a composicao - nunca entram no MP4 nem nos monitores PREVIEW/COMPOSITION.
- **Validacao manual (2026-12-08):** o artista gravou com REC numa sessao real, abriu o MP4 e confirmou que grava e salva certo, sem a "imagem de som" (overlay de audio) sobre o registro. Smoke automatico `--smoke-record --smoke-audio` segue verde (`record=ok`, orientacao conferida, `shutdown clean`).
## Console, monitores e emergencia (2026-12-08)

- **Monitores PREVIEW/COMPOSITION assincronos (PBO):** a captura dos monitores (4 Hz) usa pixel-pack buffers em ping-pong - o `glReadPixels` enfileira na GPU sem esperar e o frame anterior e mapeado/publicado no tick seguinte, para o readback nao travar mais a thread de render ao vivo. O frame exibido fica ~250 ms mais velho que no modo sincrono (aceito nos monitores do operador). O log `[Render] monitor capture via PBO (async ping-pong)` comprova em runtime; qualquer falha no PBO volta sozinha para o readback sincrono.
- **PANIC (topbar):** 1o clique = saida preta na hora (`RenderModule.Blackout`: o render so limpa preto, sem compor - monitores e REC pausam) + desliga shader/generativo/piano, pausa o cinema, limpa o test card e fecha os editores. 2o clique reconhece: a imagem volta, mas os FX continuam desligados ate serem religados (`S`/`G`). O estado do projeto nao e destruido por um panic.
- **Transporte SET IN/OUT:** botoes `SET IN` / `SET OUT` na faixa de midia marcam a regiao do loop na posicao atual do video - mesma acao das teclas `I`/`O` (scrub continua com setas esquerda/direita +-1s e Home/End).

## Menu superior e paineis (2026-12-08)

- **Menu bar** (topo): Arquivo (novo/abrir/salvar/salvar como/reabrir/sair), Opcoes, Efeitos (toggles Shader/Generative/Piano/Audio/Wall com check do estado real), Dispositivos, Ajuda (guia de operacao, atalhos, sobre). MenuItem tem template dark proprio - o padrao WPF ignorava o tema (texto preto, dropdown branco).
- **Opcoes** (somente itens com modulo real por tras): Qualidade de render = supersampling 1x/1.5x/2x/4x (`RenderModule.RenderScale`, mesmo efeito do `--render-scale`); Midia = aspecto Fill/Fit (`RenderModule.MediaMode`); Monitores = compacto/medio/grande (mesmo `ApplyMonitorSize` dos botoes S/M/L); Painel de dispositivos abre o overlay `// DISPOSITIVOS`. Checks sincronizam ao abrir o menu; valores sao de sessao (nao persistem no projeto).
- **// DISPOSITIVOS** (menu Dispositivos): combos MIDI in/out (fisico<->virtual, `(auto)` volta ao auto-select), audio input MME/winmm, toggles PIANO/AUDIO, NDI OUT.
- **// DECK** (faixa sob o canvas): celulas de cena com mini-preview ao vivo (FBO 160x90 em round-robin), CUT/FADE/WIPE + slider de ms (`settings.transition_ms`/`transition_kind`), MASTER dimmer, PANIC, crossfader A/B (segunda linha: combos de cena + slider de blend manual, estado de sessao).
- **// AUDIO** (faixa sob FX/CINEMA): medidores LOW/MID/HIGH/RMS das bandas do AudioModule + **FILE** (abre mp3/wav/wma/m4a local — decodifica via Media Foundation e alimenta a MESMA analise do microfone: bandas/onsets/BPM/pitch reagem ao arquivo), **PLAY** (play/pause da playlist local — loop ligado, faixa avança sozinha), **CAL** (calibracao do noise gate: 1.5 s de silencio medem o piso e fixam `audio.gate_threshold`, persistido) e combo de **presets** (limpa/distorcida/ambiente/percussivo/suave → ajustam `smoothing`+`auto_gain`, persistidos em `audio.preset`) e secao **// MONITOR · SAIDA DE AUDIO** — saida de audio real via WASAPI (NAudio): combo de dispositivos de render (Studio 24c, HDMI, qualquer interface — `(padrao do Windows)` usa o default), slider **VOL** 0–125% e EQ **LOW/MID/HI** ±15 dB (biquads RBJ 200 Hz/1 kHz/4 kHz). Persistidos em `audio.output_device`/`output_volume`/`eq_low_db`/`eq_mid_db`/`eq_hi_db` (schema v15); a troca de device reinicia o player no novo endpoint. Label a direita mostra faixa posicao/duracao.
- **Analise de audio estendida** (pipeline unico para mic, NDI, kinect-mic, arquivo local e LTC): alem de low/mid/high/onsets/BPM, o AudioModule expoe `u_audio_level` (envelope attack/release), `u_audio_peak`, `u_audio_rms`, `u_audio_centroid` (brilho espectral 0..1), `u_onset` (pulso de onset ~8/s), `u_beat` (pulso de onset para generativo) e `u_pitch_hz`/`u_pitch_conf` (autocorrelacao 60 Hz..1.2 kHz, a cada 4 blocos). **Auto-gain** (`audio.auto_gain`, alvo RMS 0.18 × `settings.gain`, piso de ruído monotônico, ganho até 4096× com guarda de pico — `AudioInputGain`) normaliza fontes fracas como guitarra no Studio 24c; **noise gate** (`audio.gate_threshold`) atenua bandas abaixo do piso calibrado com histerese; **equalização de palco** (`AudioReactiveUniforms.CalibrationTrim` = LOW 0.12×/MID 0.48×/HIGH 0.45×, medida com a guitarra em 2026-12-20) centraliza as bandas nas janelas dos shaders. Novos campos do schema v12: `audio.auto_gain`, `audio.gate_threshold`, `audio.preset`. `settings.target_fps` agora e honrado de verdade (cap de frames no loop de render).
- **LAYER XY pad** (inspector de layers): arrastar posiciona o centro do rect da layer via `SceneModule.SetLayerRect`; sliders X/Y/W/H seguem para ajuste fino.
- **Ajuda -> Guia de operacao**: overlay didatico dos paineis + tabela de atalhos; `Esc` fecha.

## Fase 3 - Midia/Codecs (concluída)

- `ImageMediaSource`: PNG/JPG/JPEG/BMP -> BGRA via WPF BitmapDecoder.
- `RenderModule`: upload de textura GL e quad aspect-fit no viewport.
- `WebcamMediaSource`: Windows MediaCapture/FrameReader (BGRA8) + retry 5s em falha.
- `MediaFoundationVideoSource`: MP4/MOV/AVI via **MF SourceReader**, negocia **NV12** e envia os planos Y/UV como duas texturas GL; um shader GLSL converte YUV->RGB na GPU (BT.601/BT.709 e range limitado/full detectados no media type). Se o shader nao compilar ou o arquivo nao aceitar NV12, cai para RGB32; `VideoMediaSource` (WPF MediaPlayer + RenderTargetBitmap) continua como fallback final.
- Cores verificadas com um video de quadrantes: vermelho/verde/azul/amarelo saem `#FE0000 / #00FF00 / #0000FF / #FFFF00` no framebuffer. Arquivos sem tag de cor usam BT.601+limited por padrao (caso do MPEG-4), e arquivos taggeados como BT.709 sao respeitados.
- Midia ausente/nao suportada -> `MissingMediaSource` (placeholder, sem crash).
- Smokes nao bloqueiam mais a UI: o timer de smoke usa prioridade Normal e os checks de video/webcam/midia sao feitos em pool no tick. Antes disso o smoke esperava ~50s e derrubava o FPS medido.
- `--media-file <caminho>` / `--media=<caminho>` abre um video especifico para teste (senao usa o sample padrao).
- Escolha de camera: `--webcam 0` (indice), `--webcam EOS` (trecho do nome) ou `--webcam default`. `--list-cameras` lista tudo que o Windows enxerga, na ordem dos indices.
- Painel `// CAMERA` (inspetor): `procurar cameras` lista os dispositivos; clicar no nome coloca a camera na cena ativa (camada `webcam`, LED verde) e clicar em outro nome troca na hora. O botao `desligar camera (OFF)` e OFF de verdade: tira a camada `webcam:` da cena E libera o aparelho via `MediaModule.Release` (fecha o MediaCapture - a luz da camera apaga e outro app pode usar); ela nao se religa sozinha (`WebcamMediaSource._stopped`). Para religar, clicar no nome de novo (abre uma fonte nova). Validado manualmente pelo artista em 2026-12-08 (luz apaga no OFF, imagem volta ao religar).
- **Kinect v1 (Xbox 360, modelo 1473, SDK 1.8) ? upcycle como fonte visual + sinal** (realista, dentro das capacidades do 1473):
  - **Onde fica (UI):** menu superior `Kinect (v1 1473)` e painel lateral `// CAMERA` > secao plegavel `KINECT v1 / 1473 (SDK 1.8)` com os 7 modos. Clicar adiciona como **camada** na cena (reage a qualquer shader/FX/opacity/blend/mapping/wall/recorder, igual webcam/NDI).
  - **Modos (referencia TouchDesigner Kinect TOP / Freenect / Processing Kinect):** `Color` (RGB 640x480), `Depth` (distancia colorida), `Raw Depth` (cinza, perto=claro ? bom para mascara/threshold), `Infrared` (IR, funciona em baixa luz), `Player Index` (silhueta/segmentacao por pessoa ? otimo para recorte/mask), `Color Point Cloud` e `Depth Point Cloud` (nuvem de pontos 3D reprojetada em 2D, via `NuiTransformDepthImageToSkeleton` + `MapDepthToColor`).
  - **Performance/limites reais (SDK 1.8 / 1473):** 640x480 ~30fps; Color e IR compartilham a camera de cor (nao simultaneos nativos); Depth/Player vem do mesmo stream (`DEPTH_AND_PLAYER_INDEX`); USB ~50% por stream. O app usa **1 modo por vez** (uma bridge nativa) para respeitar banda/estabilidade. Point cloud e render 2D (splat) ? coerente com o pipeline 2D de shaders do projeto (nao e malha 3D).
- **Arquitetura:** `KinectBridge.exe` (nativo, `Vj_S0le_0/KinectBridge/main.cpp`) fala com a NuiApi e envia frames BGRA por stdout (protocolo `KFB1`); `Media/KinectMediaSource.cs` consome como `IMediaSource`. Isso mantém o SDK Kinect 1.8 fora do processo .NET 10 e isola crash do driver (o show nao cai).
  - **Limitacao importante (single-owner do SDK v1):** enquanto um stream visual `kinect:*` esta ativo, o bridge de esqueleto (`KinectModule`, sinal para piano/rea?ao) e **pausado** e retoma no OFF. Motivo: o SDK v1 nao compartilha o sensor entre processos/modos com seguranca.
  - **OFF/liberacao:** o botao `desligar camera (OFF)` tambem remove/libera camadas `kinect:*` (mata a bridge) e o LED/uso do sensor e liberado.
  - **Interruptor mestre ON/OFF:** botao no painel KINECT (`kinect.enabled`, schema v14) desliga o Kinect inteiro — para o bridge do skeleton sem retry e bloqueia fontes `kinect:*` (layers salvas viram placeholder), devolvendo o sensor ao Windows e o USB a camera local. Persistido no projeto.
  - **Smoke visual sem hardware:** `--smoke-kinect-source` injeta um source Kinect fake (padrao de teste) para validar o caminho de render/shader/FX.
  - **Reatividade com shaders/generativo:** cada frame gera 4 sinais normalizados (grade 80x60 amostrada no reader thread, custo ~zero) expostos como uniforms `u_kinect_level` (energia da cena), `u_kinect_motion` (mudanca frame-a-frame — o "beat" do corpo), `u_kinect_presence` (cobertura de pixels acesos = presenca do sujeito) e `u_kinect_peak` (teto de destaque, percentil ~95). Os 7 modos generativos embutidos ja reagem a eles nos mesmos pontos em que reagem ao audio (movimento→pulso/rotacao, presenca/level→energia, peak→acento de cor); shaders custom (.fs/.isf) recebem os mesmos uniforms — basta declarar `uniform float u_kinect_level;` etc. Sem layer `kinect:*` ativa os valores sao 0 e nada muda. Semantica por modo: **depth/rawdepth** → presence=cobertura do blob, level=energia do mapa de calor; **player** → presence=pixels de jogadores rastreados; **infrared** → level=reflectividade; **color/pointcloud** → level=brilho, motion=movimento.
  - **Conflitos conhecidos de driver (Kinect 1473 / SDK 1.8, Windows):** o driver do Kinect pode conflitar com a camera integrada **HD UserFacing** e/ou com drivers de audio (o Kinect expoe "Kinect Microphone Array"). Sintomas: webcam some/nao abre, audio troca de dispositivo, Kinect nao inicia, ou dispositivo fica "em uso".
    - **Mitigacoes (testar nesta ordem):** (1) usar **uma fonte por vez** e usar OFF para liberar (o app ja libera webcam/Kinect no OFF; modo visual Kinect pausa o bridge de esqueleto); (2) no Windows > Som/Dispositivos, **desabilitar o microfone do Kinect** quando conflitar com o audio do show e selecionar manualmente a entrada certa no app (nao deixar "padrao" decidir); (3) ligar o Kinect em **porta USB propria/controlador separado** (a HD UserFacing e interna; evitar hub compartilhado); (4) se a HD UserFacing sumir, desconectar o Kinect > Gerenciador de Dispositivos > reativar/atualizar a webcam (ou "Verificar alteracoes de hardware"); (5) fechar outros apps que usem Kinect/camera; (6) para 1473: SDK 1.8 completo + fonte de energia do Kinect conectada. Registrar no log (`[KinectSrc]`/camera) o erro antes de reinstalar driver.
    - **Roteiro de solucao (longo prazo):** isolamento por processo (ja feito: bridge nativa) + selecao explicita de dispositivo de audio/video no app + perfil de "show" que fixa dispositivos; avaliar fallback para libfreenect/OpenNI apenas se o SDK 1.8 bloquear o hardware no Windows alvo (troca de stack = risco, validar antes).
- Kinect (v1/1473) tambem e fonte de SINAL (esqueleto), nao so video: plugar o sensor conecta sozinho (com reconexao a cada 5s) e desconectar/desligar e pelo cabo ou fechando o app. (Pausado automaticamente quando um modo visual Kinect esta ativo.)
- Diagnostico por frame no log: `mf_ms <leitura>/<copia>`, `up_ms <upload>` e `MF color: matrix=... range=...`.

### Video 1080p - diagnostico medido (Intel UHD, OpenGL 4.6)

| Backend | 1080p | FPS medio | Leitura do frame |
|---|---|---|---|
| WPF/RTB (antigo) | 1080p | ~38-45 | copia CPU do bitmap |
| MF RGB32 | 1920x1080 | ~33 | ~20 ms (conversao YUV->RGB em CPU) |
| MF NV12 + shader (atual) | 1920x1080 | **~91** | ~2-3 ms (decode + copia dos planos) |

Conclusao: o decode ja era rapido; o custo era a conversao de cor em CPU. Com NV12 e conversao na GPU o video 1080p roda em ~91 FPS contra ~100 FPS do motor vazio, queda de ~8% (dentro do gate de 10%).

### Teste visual em segunda tela / projetor (passo a passo)

**Regra padrao (coerente para operacao):**
- Abrir sem argumentos = app na **tela principal** (monitor primario).
- `--screen N` (N = projetor/2a tela) = **UI de operacao fica na tela 1** e a **saida fullscreen limpa (PROGRAM OUT)** vai para a tela N. A operacao nunca some atras do projetor.
- Use `--fullscreen` (sem `--screen`) so quando quiser a propria janela fullscreen na tela principal.

#### 1) Descobrir qual e o projetor/segunda tela
No PowerShell:
```powershell
Add-Type -AssemblyName System.Windows.Forms
$s=[System.Windows.Forms.Screen]::AllScreens
for($i=0;$i -lt $s.Count;$i++){ "$i : $($s[$i].DeviceName)  $($s[$i].Bounds.Width)x$($s[$i].Bounds.Height)  primary=$($s[$i].Primary)" }
```
O numero do inicio (`0`, `1`, ...) e o indice que o app usa.
Exemplo real (BenQ MS527): `0 = DISPLAY1 1920x1080 primary=True` e `1 = DISPLAY5 800x600 primary=False` -> projetor = `--screen 1`.

#### 2) Abrir (UI na tela 1 + fullscreen no projetor Display 2)
```powershell
cd C:\Users\sole8\source\repos\Vj_S0le_0
dotnet run --project Vj_S0le_0\Vj_S0le_0\Vj_S0le_0.csproj -c Release -- --screen 1
```
- Troque `1` pelo indice do seu projetor.
- A janela de operacao (controles) fica na **tela principal**; o **fullscreen limpo** (sem chrome) sai no projetor.

#### 3) Mostrar a camera HD UserFacing no projetor
1. Com o app aberto, no painel lateral `// CAMERA` clique em **`procurar cameras`**.
2. Clique em **HD User Facing** (ou o nome da sua camera). Ela entra como camada na cena.
3. Confirme que a imagem aparece no projetor (saida fullscreen). Para desligar, use **`desligar camera (OFF)`** (libera o aparelho).

Atalho por linha de comando (abre ja mirando a camera, trecho do nome):
```powershell
dotnet run --project Vj_S0le_0\Vj_S0le_0\Vj_S0le_0.csproj -c Release -- --screen 1 --webcam "HD User"
```

#### 4) Se nao aparecer imagem
- Confirme o indice da tela (passo 1) ? "Display 2" no Windows nem sempre e o indice 1.
- A camera nao pode estar aberta em outro app.
- Se o **Kinect 1473** estiver plugado, pode conflitar com a HD UserFacing/audio: desconecte o Kinect ou use OFF, desative "Kinect Microphone Array" no Windows e reative a webcam no Gerenciador de Dispositivos.
- Veja o log: `%AppData%\Vj_S0le_0\logs\` (linhas `[Media]`/`[KinectSrc]`).

Smoke automatico (abre, testa e fecha):
```powershell
dotnet run --project Vj_S0le_0\Vj_S0le_0\Vj_S0le_0.csproj -c Release -- --smoke-seconds 20 --smoke-media --screen 1 --no-dialog --smoke-exit
```

## Fase 4 - Saidas (concluída — projetor BenQ + latência validados)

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

## Fase 6 - Video Mapping (concluída — gate projetor validado)

- Projeto em **schema v3**: lista `surfaces`, cada uma com `media_uri`, `opacity`, `visible`, quatro cantos normalizados (TL/TR/BR/BL) e mascara (`mask_mode` none/rect/ellipse + retangulo + feather). Projetos v2 migram automaticamente.
- Renderer desenha cada superficie como um quad de tela e aplica a **homografia inversa** no fragment shader (GLSL 1.20), entao a midia adere exatamente aos quatro cantos (corner pin). Aceita textura BGRA e video NV12 (mesma matriz BT.601/709 do caminho normal).
- Quando existem superficies visiveis, o mapping substitui a saida de cenas; sem superficies, tudo segue como na Fase 5.
- Editor visual: `M` entra/sai; arrastar os quatro handles ajusta os cantos; `1`-`8` seleciona a superficie; `A` adiciona uma com a midia da cena ativa; `Del` remove; `K` alterna a mascara; `Esc` sai. O editor e um overlay WPF e nao bloqueia o loop de render.

```powershell
# sonda de pixel (superficie full-frame vermelha), 8 superficies e persistencia
dotnet "$out\Vj_S0le_0.dll" --smoke-mapping --smoke-seconds 18 --smoke-exit --no-dialog
```

Medido nesta maquina: `mapping=ok:surfaces=8:persist=ok:probe=px=255,0,0:fps8=86,6:nv12=px=6,44,228`, `fps_avg=84,33`, `shutdown clean`, zero warnings. A troca de canto e persistida em JSON e comparada apos `SaveNow`+`Reload` (igualdade exata); o ramo NV12 do shader de mapping foi exercitado com um MP4 real.

### Advanced Output (fundação integrada)

- Modelo JSON hierárquico `advanced_output -> screens -> slices`, com retângulo de entrada, quad de saída, malha/máscara e correção de cor por slice.
- Pipeline aditivo: quando habilitado, a composição usa a primeira camada visível como fallback e desenha os slices com homografia inversa, recorte UV e correção de cor; cada slice pode apontar para uma superfície específica por `source_surface_id`; o mapping legado continua sendo o fallback.
- Pipeline experimental `RGBA32F` UV Lookup + Remap disponível com `R` ou `--uv-remap`: o mapa é reconstruído apenas quando a geometria/UV muda e a composição mestre é desenhada por um único shader de lookup.
- O roteamento por `source_surface_id` está ativo no caminho geométrico legado/Advanced Output. No Remap UV, as superfícies visíveis são compostas primeiro em um FBO RGBA8 e depois remapeadas pelo mapa UV.
- `Tab` alterna `InputSelection`/`OutputTransformation`; `T` alterna a grade de calibração (test card). O snap magnético e a matemática de homografia ficam disponíveis no `AdvancedOutputModule`.
- Gestão de telas/slices pela UI: no painel `// CONTEXTO DE MAPEAMENTO` a linha **TELAS** lista as telas do advanced output com `+`/`−` para adicionar/remover (uma tela agrupa slices e carrega resolução própria no modelo) e **SLICES** ganhou `+`/`−` para criar/remover slices na tela selecionada — antes disso só era possível via JSON ou criação automática ao abrir o overlay.
- **Correção de cor por slice na UI:** expander `CORREÇÃO DE COR` no inspector com sliders BRIGHT/CONTRAST/RED/GREEN/BLUE (0–200%, neutro = 100%) — os uniforms `u_map_brightness/contrast/color_rgb` já existiam no shader de remap; agora têm controle visual.
- Editor WPF de quad já disponível com handles, alternância Input/Output (`Tab`), zoom e pan; abas visuais, handles de aresta/centro e mesh Bezier permanecem como evolução de UX.
- Validação (2026-12-07): build Release com **0 erros e 0 avisos**, **23 testes aprovados** na suíte `dotnet test`, shaders UV/Remap compilados em OpenGL 4.6 e smoke de shutdown limpo (`handles_delta=0`, GL 4.6.0). O smoke de mapping foi executado, mas permanece `mapping=pending` por timing do harness e não é tratado como gate concluído.

## Fase 7 - MIDI (concluída — APC40 validado, Gate B)

- Projeto em **schema v4**: `midi.input_device`, `midi.output_device` e `midi.mappings` (id, controle cc/note/pc, numero, canal, acao `scene.switch`/`layer.opacity`, alvo). Projetos v3 migram automaticamente.
- `MidiModule` usa **winmm** (P/Invoke): `midiInOpen` com callback que apenas enfileira (`MIM_DATA`), fila drenada no `Update` da UI thread; `midiOutShortMsg` para CC/note/program change. Hot-plug: poll de 2s por `midiInGetNumDevs`/`midiOutGetNumDevs`, reabre quando a contagem muda ou o handle cai.
- MIDI Learn: `L` arma aprendizado de opacidade da camada 0 da cena ativa; `Ctrl+1`-`Ctrl+8` arma aprendizado de troca de cena; `Esc` cancela. A proxima mensagem vira um mapeamento persistido (substitui duplicata do mesmo controle/numero/canal).
- **MIDI MAP** (`Ctrl+M`): overlay lista cenas e opacidades da cena ativa; clicar num parametro arma o learn e a proxima mensagem MIDI vira o mapeamento daquele alvo; `×` remove os mapeamentos do parametro; `Esc`/`Ctrl+M` sai. Mesmo schema v4, sem mudanca de formato.
- Fader CC aplica opacidade em tempo real via `SceneModule.SetLayerOpacity` (dirty com throttle de 500ms para nao inundar o autosave).
- HUD mostra dispositivos, quantidade de mapeamentos e estado LEARN. Os nomes fisicos (`fader N`, `master fader`, `crossfader`, `knob dispositivo N`, `knob track N`) seguem o protocolo da Akai e o perfil comunitario do QLC+: faders CC7 nos canais 1-8, master CC14, crossfader CC15, knobs CC16-23/CC48-55. Teste fisico: `cc:7 ch0` = fader 1 do APC40 aplicando opacidade.
- APC Key 25: a grade 5x8 e por nota (notes 0-39; laterais 64-71; cena 82-86) e a mk2 tem protocolo oficial; a mk1 so tem tabela comunitaria. A unidade do artista ainda nao passou pelo teste fisico (winmm nao a lista quando desconectada).
- Notas/pads recebem nome fisico pelo protocolo da familia detectada: APC40 mostra `clip 1 track 1`, `scene 1`, `arm track 2`; APC Key 25 mostra `pad r1c1`, `side 3`, `scene 2`. Learn, log e linhas do MIDI MAP usam esse nome; o JSON continua com controle/numero/canal.
- Sem `--midi-in`, a abertura prefere um controlador fisico (`APC40`, `APC Key 25`, `APC MINI`) em vez do primeiro dispositivo da lista (que podia ser um cabo virtual como o LoopBe); `--midi-in` explicito continua mandando. O log mostra `auto-selected input: ...`.

```powershell
# smoke MIDI: persistencia, troca de cena, fader, learn, envio de saida e latencia
dotnet "$out\Vj_S0le_0.dll" --smoke-midi --smoke-seconds 12 --smoke-exit --no-dialog
```

Medido nesta maquina: `midi=ok:in=4:out=5:maps=2:persist=ok:scene=ok:fader=ok:learn=ok:map=ok:send=ok:lat_ms=2,657`, `shutdown clean`. O smoke injeta as mensagens na mesma fila que o callback usa (o teclado/pad fisico continua sendo o gate); `map=ok` cobre o learn generico do MIDI MAP (`ArmLearnParameter` + `RemoveMappingsFor`). Dispositivos reais detectados: `LoopBe Internal MIDI`, `Studio 24c`, `Live TD`, `Akai APC40` (entrada) e saidas correspondentes.

## Fase 8 - Webcam Piano (concluída — câmera real + Vital, Gate D)

- Projeto em **schema v5**: bloco `piano` com `enabled`, `webcam`, `grid_x`/`grid_y` (8x6), `root_note` (36), `scale` (pentatonic), `threshold` (0,02), `decay` (0,5), `velocity_mult` (20), `channel` (0) e `flip_horizontal` (true). Projetos v4 migram automaticamente.
- `PianoModule` porta o algoritmo do Webcam Piano v1.5 (Memo Akten, GPL-3.0): webcam reduzida a 160x120, cinza pela media RGB, blur 3x3 separavel, **frame differencing** contra o frame anterior, acumulo por celula da grade e normalizacao pela area; roda a **15 Hz** (mesmo tick do original).
- Cada pad vira uma nota: `root + oitava*12 + intervalo da escala`; escalas chromatic, diminished, pentatonic, pentatonic+chromatic, major, minor e hicaz. Pad fora de 0-127 fica silencioso.
- Note on/off so em transicao de estado, com velocity = `movimento * velocity_mult * 127` (limitada a 1-127); `all notes off` ao desligar e no shutdown; canal MIDI configuravel.
- Overlay GL desenha a grade sobre o video (amarelo, alpha pelo valor do pad). `P` alterna o Piano; com ele ativo `[`/`]` ciclam a escala e `-`/`+` deslocam a raiz em uma oitava. HUD ganha a linha Piano.
- Args: `--piano` (liga na abertura), `--piano-webcam <spec>` (camera propria) e `--smoke-piano` (frames sinteticos, sem camera).
- **Camera do piano segue a cena:** ao ligar, o piano adota a camera da cena ativa (argumento explicito > escolha do painel salva > 1a camada `webcam:` das cenas > padrao) e se corrige sozinho se o projeto/cena mudar - sem ressuscitar a camera depois do OFF do painel. O HUD mostra `cam <uri>` da camera em analise. Na pratica (Gate D): app com `--piano --midi-out "Live TD"` (cabo virtual do loopMIDI) toca as notas no synth que escuta esse cabo (ex.: Vital), canal 1.
- **Grade, escalas e faders:** presets de grade 12x9 / 8x6 / 6x4 / 4x3 (botoes `-`/`+`, quadrados maiores = menos casas); escalas ciclam entre chromatic, diminished, pentatonic, pentatonic_chromatic, major, minor, hicaz, **dorian**, **harmonic_minor** e **yaman** (raga indiana, 4a sustenida) pelo botao ESCALA ou teclas `[` `]`; faders no inspetor para SENS (limiar de movimento em escala log 0,002-0,15 - esquerda dispara com menos gesto), DECAY (dura  o da nota) e VELOCITY (for a) e ROOT (nota base, ex.: 36 = C2). A analise usa media por bloco da camera (160x120) em vez de amostragem por ponto.

```powershell
# smoke do piano: note on/off, retrigger, all-notes-off, persistencia e envio MIDI
dotnet "$out\Vj_S0le_0.dll" --smoke-piano --smoke-seconds 10 --smoke-exit --no-dialog
```

Medido nesta maquina: `piano=ok:grid=8x6:scale=pentatonic:note=36:on=ok:off=ok:retrigger=ok:alloff=ok:persist=ok:send=ok:on_count=4:off_count=4:decay_ticks=6`, `fps_avg=93,43`, `shutdown clean`. O smoke injeta quadros preto/branco sinteticos (o gate fisico continua sendo camera real + sintetizador/DAW); a regressao `--smoke-midi` em schema v5 segue `midi=ok:...:name=ok:send=ok`.

## Fase 9 - Audio Reativo (concluída — captura real + Gate C)

- Projeto em **schema v6**: bloco `audio` com `enabled`, `input_device`, `gain`, `smoothing`, `fft_size` (2048) e `show_overlay`. Projetos v5 migram automaticamente.
- `Audio/AudioInterop.cs` + `Audio/AudioModule.cs`: captura **winmm waveIn** (PCM 16-bit mono, **taxa negociada com o device** — 48 kHz ou 44,1 kHz conforme o que ele anuncia nas capability bits, em vez de um 48 kHz fixo — e **4 buffers de 256 amostras** = 5,3 ms de granularidade; a janela do FFT (2048) nao muda, entao a calibracao de bandas continua valendo). O callback so copia para um ring protegido; a analise roda na thread de UI.
- FFT radix-2 propria (sem NuGet novo) com janela Hann; **bandas** low 20-250 Hz, mid 250-2000 Hz, high 2000-8000 Hz; **12 bandas logaritmicas** 30 Hz-20 kHz (`AudioModule.LogBands`, suavizadas) para fontes full-range (violao, microfone); nivel RMS; **onsets** por spectral flux com limiar adaptativo e cooldown de 150 ms; **BPM** pela mediana dos ultimos 8 intervalos.
- Overlay GL: 64 barras log-espacadas no rodape (escala por `gain`), desenhado quando o audio esta ativo e `show_overlay` esta ligado. HUD ganha a linha Audio (taxa, fft, rms, bandas, onsets, BPM).
- Teclado: `A` alterna a entrada de audio (persistido no projeto). Fechamento do dispositivo usa `_closing` + espera do callback em voo antes de `waveInReset` (re-adicionar buffer durante reset trava a winmm).
- Args: `--audio` (liga na apertura), `--audio-in <indice|trecho>` (dispositivo; liga junto), `--list-audio` (lista entradas sem abrir), `--smoke-audio` (sinal sintetico, sem hardware).

```powershell
# smoke do audio: onsets/BPM e bandas com 120 BPM sintetico (80 Hz + acento 3 kHz)
dotnet "$out\Vj_S0le_0.dll" --smoke-audio --smoke-seconds 12 --smoke-exit --no-dialog
```

Medido nesta maquina: `audio=ok:rate=48000:fft=2048:onsets=8:bpm=120,0:low=0,610:mid=0,003:high=0,000:rms=0,329:persist=ok:dev=synthetic`, `fps_avg=94,90`, `shutdown clean`. Abertura real da entrada `Linha (Studio 24c)` entregou 269 buffers em ~5,7 s e fechou limpa (linha sem sinal -> `onsets=0`, esperado). O gate fisico continua sendo musica de verdade entrando (bandas/onsets/BPM ao vivo). Regressoes `--smoke-midi` e `--smoke-piano` seguem `ok` em schema v6.

## Fase 10 - Shaders GLSL/ISF (concluída — validação visual no projetor)

- Projeto em **schema v7**: bloco `shader` com `enabled`, `file` e `alpha`. Projetos v6 migram automaticamente.
- `Shaders/ShaderModule.cs`: biblioteca em `BaseDirectory/shaders` com `.fs`, `.frag`, `.glsl` e `.isf`; lida na abertura e recarregavel. A varredura e recursiva (subpastas/packs contam) e o arquivo ativo e religado pelo caminho relativo. **Hot reload** de ~1 s: salvar o arquivo em disco recompila e a cena segue rodando. A pasta de exemplo vai junto no build (`shaders/plasma.fs`, `audio-rings.fs`, `blob-field.fs`, `isf-gradient.isf`, `video-pointcloud.fs`, `video-datamosh.fs`).
- **Contrato GLSL reativo completo** para arquivos comuns — todo shader da biblioteca reage a todas as fontes vivas: `u_time`/`u_delta`/`u_frame`/`u_date`, `u_resolution`, `u_alpha`; **áudio** `u_audio_low/mid/high`, `u_audio_level`, `u_audio_peak`, `u_audio_rms`, `u_audio_centroid`, `u_onset`, `u_beat`, `u_pitch_hz`/`u_pitch_conf`; **Kinect** `u_kinect_level/motion/presence/peak/cx/cy` (layers `kinect:*`); **tracking** `u_tracking_presence/motion/cx/cy/hand_l/hand_r/blobs` (`webcam_motion`/`kinect_skeleton`). Fontes de vídeo (HD User Facing, EOS Webcam Utility, NDI, Kinect) alimentam o mesmo barramento de áudio e as mesmas estatísticas — o shader reage coerentemente a qualquer uma; sem fonte ativa os valores são 0 e o shader deve manter movimento próprio (idle fallback — ver `plasma.fs`). O shader desenha um quad fullscreen com blend por cima da cena e por baixo dos overlays de debug.
- **Sinais reativos novos (2026-12-16, `[IA-opencode]`) — todos OPCIONAIS** (o renderer ignora uniform nao declarado, entao nenhum shader antigo quebra):
  - `u_audio_low_n` / `u_audio_mid_n` / `u_audio_high_n` — a mesma banda **normalizada no auto-range** (0 = piso medido do ruido, 1 = pico medido). Use quando o shader nao pode depender do nivel absoluto da mesa: o auto-range persegue o ruido e o pico da propria fonte, e o shader continua reacting igual depois de trocar de ganho ou de DAW.
  - `u_beat_phase` (0..1 dentro do compasso) e `u_bpm` — **batida com fase**: o `u_beat` continua sendo o transiente (onset); a fase so trava quando o BPM estimado fica estavel (>= 4 onsets e dispersao baixa), e sem lock ela vale 0 (o shader nao pulsa fora do compasso). Para pulsar no tempo em vez de no ataque, use `u_beat_phase` (ex.: `fract(u_beat_phase * 4.0)` = 4 tempos).
- **`u_video` / `u_video_on` — feed de vídeo real nos shaders custom:** declarar `uniform sampler2D u_video;` liga o shader à imagem de fato (a última layer de mídia desenhada — webcam/NDI/Kinect/vídeo — renderizada com letterbox, mesmo snapshot que os modos generativos usam). `u_video_on` = 1 quando há feed vivo, 0 caso contrário (usar para fallback generativo). Coordenadas: `gl_FragCoord.xy / u_resolution` amostra o frame como exibido. É a "opção" por shader: `video-pointcloud.fs` (nuvem de pontos real — raio/cor por pixel do vídeo, técnica depth-through-brightness dos tutoriais TD/Shadertoy) e `video-datamosh.fs` (shear de fatias + RGB split disparado por onset/motion) são os exemplos de mescla imagem+efeito+reação rítmica.
- **Aliases de compatibilidade**: `u_delta`, `u_frame`, `u_date` (estilo [glslViewer](https://github.com/patriciogonzalezvivo/glslViewer)) e `iTime`, `iResolution`, `iFrame`, `iDate` (estilo Shadertoy) sao enviados junto do contrato proprio, com o tipo declarado (float/int) respeitado ao consultar `GetActiveUniform`. Shaders GLSL publicos costumam rodar trocando so `mainImage` por `void main()`.
- **ISF Generator**: o header `/* { DESCRIPTION, CATEGORY, INPUTS } */` e parseado; `TIME`, `RENDERSIZE`, `DATE`, `PASSINDEX` e inputs escalares (`float`/`bool`/`long`) entram como uniforms. Filtros que exigem imagem/audio sao rejeitados com mensagem clara.
- Compilacao/link acontecem sob demanda dentro de `RenderModule.Render()` (contexto GL atual); erros do compilador aparecem no log e no HUD. Trocar de shader libera o programa anterior.
- Teclado: `S` cicla a biblioteca inteira `shader 1..N -> off -> shader 1` (rodada completa — entradas com erro de parse sao puladas, nao derrubam o ciclo) e persiste `enabled/file`. HUD ganha a linha Shader (arquivo, GLSL/ISF, estado, tamanho da lib, alpha).
- **Biblioteca reativa (2026-12-16):** todos os `.fs` usam `u_audio_*_n` (auto-range, imune a ganho da mesa) + `u_beat_phase`/`u_bpm` — cada shader tem `driveN` unico + envelope de batida que so' existe com lock de BPM (frente de batida expansiva; sem lock vira pulso suave). **Papeis de banda (contrato visual):** LOW = cor (matiz), MID = fragmentacao (arcos/celulas/blocos/tracejados), HI = distorcao (wobble/shear/split) — o grave pinta, o medio quebra, o agudo distorce. `chakana.fs` e' um morph psicodelico **rana pre-colombiana (Moche/Nazca) -> cruz chakana**: o grave segura a rana, os agudos e a batida puxam a cruz, e no pico do morph coordenadas sofrem domain-warp + spin de matiz. **Familia "S" (2026-12-29):** `plasma`, `nasca-zigzag`, `video-pointcloud`, `video-datamosh`, `audio-spectrum`, `isf-gradient` e `layer-fx` seguem o mesmo contrato com identidade andina (paleta cosseno ouro/terracota/índigo/turquesa/osso, terraços e contornos com `fwidth` AA, acentos de batida em ouro); os shaders de vídeo mantêm a cor real da câmera dominante (tint multiplicativo leve, sem ganho aditivo) e os demais fundem a câmera por máscara de silhueta reusando a amostra canônica. O `audio-spectrum.fs` (substitui o antigo `depth-fog.fs`, com alias de migração no load) lê também `u_audio_spectrum[32]`/`u_audio_peaks[32]` (32 bandas log ~1/3 de oitava + peak-hold) para desenhar o RTA por cor.
- Args: `--shader <arquivo|nome>` (copia do caminho para a lib ou seleciona da lib, e liga), `--shader-dir <pasta>`, `--smoke-shader`.

```powershell
# smoke dos shaders: pass solido, ISF solido, aliases Shadertoy (pack/), hot reload e erro de sintaxe
dotnet "$out\Vj_S0le_0.dll" --smoke-shader --smoke-seconds 20 --smoke-exit --no-dialog
```

Medido nesta maquina: `shader=ok:lib=4:pass=ok:probe=px=51,204,102:isf=ok:isf_probe=px=25,51,229:alias=ok:alias_probe=px=255,255,255:hot=ok:hot_probe=px=229,51,25:fail=ok:persist=ok`, `fps_avg=84,50`, `shutdown clean`. O smoke grava shaders sinteticos em `%TEMP%\vj-shader-smoke` (incluindo `pack/alias.fs`), compila de verdade na GPU, reescreve `smoke-pass.fs` em disco para provar o hot reload (`hot reload active=smoke-pass.fs` no log). `--shader isf-gradient.isf` compilou a biblioteca real, a abertura seguinte sem args reativou o ISF persistido, e `--shader plasma.fs` idem. Regressoes `--smoke-audio`, `--smoke-midi` e `--smoke-piano` seguem `ok` em schema v7. O gate fisico e a validacao com projetor/saida real e shaders de autoria do artista.

## Fase 11 - Arte Generativa (concluida)

- Projeto em **schema v8**: bloco `generative` com `enabled`, `mode`, `speed`, `scale`, `seed`, `trail` e `alpha`. Projetos v7 migram automaticamente.
- `Generative/GenerativeModule.cs`: oito modos GLSL embutidos, sem dependência de arquivos externos:
  - **noise** — fbm com domain warp e paleta coseno; agudos aumentam brilho/azul.
  - **geometry** — composição em hierarquia (v5): **herói = Cubo de Metatron** (reticulado hexagonal axial — círculos que respiram em sequência + arestas + glow nos pontos de cruzamento, como eskdale.net); **acento 4D** = tesseract rebaixado a secundário; **campo** = grade retrô em perspectiva + nebula. Contrato de bandas pedido pelo artista: **LOW=cor**, **MID=escala do padrão**, **HI=quantidade de círculos** (norma Eisenstein: 7→Seed of Life, 13→Metatron, 19→Flower of Life), `u_beat_phase`=anel+flare nos nós. Larguras compensadas por `u_scale` e pelo tamanho do padrão (nitidez em qualquer zoom). Referências em `REFERENCES.md`.
  - **particles** — **video-to-particles**: grade de particulas onde cada celula e o "lar" de uma particula que amostra cor/luma do frame de video (`u_video`, snapshot FBO da midia principal — funciona com webcam, video ou qualquer source); particulas orbitam o lar e disparam no beat/onset/Kinect; gate por luminancia esconde areas escuras; sem video cai num fallback abstrato. Referencias: lighteater, trusch/echo, kjellr/fragment (`REFERENCES.md` adendo 6).
  - **feedback** — buffer anterior em FBO ping-pong com decay `trail` (0.80–0.985), rotacao/zoom sutil e injecao de ruido + audio; e o modo mais "vivo" para loops longos.
  - **precolombian** — **herói = Poporo Quimbaya** (peça O00015 do Museo del Oro: base vazada, cabaça, gargalo, lábio, coroa de 4 esferas) em SDF 2D com `smink` e ouro polido por gradiente; **fractalizado e psicodélico**: filigrana KIFS de 3 dobras, zoom Droste (até 5 níveis, contorno/estela em espiral áurea), mandala `kaleido` de fundo + poporos-eco em órbita (`u_symmetry` controla setores/ecos), base em anéis vazados, 12 nervuras = equalizador `u_bands[12]`, sweep de beat, 6 faixas `u_sig_zone[6]`, câmera viva como "alma da cabaça" (`u_cam_on && u_video_on`); usa todos os parâmetros (`u_detail/u_color/u_react/u_symmetry/u_scale/u_speed/u_seed/u_trail/u_alpha`) e sinais de áudio/Kinect/tracking/depth. Referências e ADR: `REFERENCES.md`, `DECISIONS.md`.
  - **rotoscope** — linhas de tinta que respiram, fibras de papel, manchas e gotas de aquarela; graves aumentam gotas calmas e agudos criam gotas menores/nervosas. Inspirado em [Rotroscop-Art](https://github.com/sole87cv-coder/Rotroscop-Art), sem copiar código ou adicionar dependência.
  - **signals** — silhueta abstrata, zonas 3x2, anéis e feixe de sinais; um envelope comum combina low/mid/high e beat para manter imagem e reação sonora coerentes. Inspirado em [Circle-000](https://github.com/solemanuel-create/Circle-000), sem exigir Kinect ou ASIO.
  - **acid** — fluido fbm com domain warp e paleta ácida (hot pink -> ciano -> lime -> violeta); movimento do Kinect/agudos "agitam" o fluido, energia sobe a paleta e peaks geram bloom de croma.
- Contrato de uniforms compartilhado com a Fase 10: `u_time`, `u_delta`, `u_resolution`, `u_alpha`, `u_audio_low/mid/high`, mais `u_beat` (pulso 0..1 no onset, decai ~3.5/s), `u_bands[12]` (bandas log 30 Hz-20 kHz — cada registro do fret pre-colombiano ressoa na sua faixa), `u_seed`, `u_scale`, `u_speed`, `u_trail` e `u_prev` (feedback). Mesmas bandas do `AudioModule`. Quando uma layer `kinect:*` esta ativa, entram tambem `u_kinect_level/motion/presence/peak` (ver secao Kinect acima) — os modos embutidos ja reagem; shaders da Fase 10 (`.fs`/`.isf`) podem declarar os mesmos nomes para reagir ao sensor.
- Render: `RenderModule` compila o fragment shader sob demanda por revisao, desenha o quad fullscreen com blend sobre a cena (e sob os shaders da Fase 10) e, no modo feedback, faz ping-pong em duas FBOs RGBA8 dedicadas antes de compor na tela. Nenhuma alocacao por frame.
- Teclado: `G` cicla `off -> noise -> geometry -> particles -> feedback -> precolombian -> rotoscope -> signals -> acid -> off` e persiste `enabled/mode`. Aliases aceitos no projeto/API incluem `aquarela`/`watercolor` e `silhouette`/`circle-000`. HUD ganha a linha Generative (modo, estado de compilacao, alpha, speed).
- **Ordem de camadas e opacidade (logica VJ):** a midia e a base; generativo e shader sao FX por cima (generativo sob o shader). O quanto o FX cobre o video e o `alpha` de cada um: 0 = so o video aparece, 1 = o FX cobre tudo (blend SRC_ALPHA sobre a cena). A tira GENERATIVE ganhou o slider `ALPHA` (persiste em `generative.alpha`) e o bloco virou `// FX (SHADER / GENERATIVE)` com o botao `SO VIDEO`, que desliga shader e generativo para ver/registrar so a composicao de midia. Teclas `S` (shader) e `G` (generativo) seguem ciclando liga/desliga.
- Args: `--generative` (liga no modo persistida) e `--smoke-generative`.

```powershell
# smoke dos 8 modos + round-trip do schema v12
dotnet "$out\Vj_S0le_0.dll" --smoke-generative --smoke-seconds 15 --smoke-exit --no-dialog
```

Smoke cobre compilacao real na GPU dos quatro fragment shaders, sonda de pixel central nao-preta em cada modo e persistencia `mode/speed/alpha` apos `SaveNow`+`Reload` (`generative=ok:modes=noise,geometry,particles,feedback:persist=ok`). O gate artistico e a curadoria dos presets e a validacao com projetor/saida real.

## Fase 12 - Live Cinema (concluída; nota externa: LTC com equipamento real)

- Projeto em **schema v12**: bloco `cinema` com `enabled`, `playing`, `position`, `loop`, `bpm`, `speed`, `cues[]` (`time`, `action`, `target`, `value`, `lead`), `setlists` nomeadas e flags de sync (`clockSync`, `mtcSync`, `ltcSync`, `ltcFps`). Projetos antigos migram automaticamente.
- `Cinema/CinemaModule.cs`: playhead que avanca no `Update` e dispara cues quando o tempo cruza `time - lead` (lookahead estilo LTCue). Acoes: `scene.switch` (indice), `layer.opacity` (indice + valor 0..1) e `generative.mode` (modo ou `off`).
- **Setlists + auto-next**: multiplas setlists nomeadas persistidas; no fim da timeline o modulo carrega a proxima setlist da fila (ou volta a primeira) e volta o playhead a zero — formato de show continuo sem operador.
- **Sincronismo de timecode**: tres fontes convergem no playhead —
  - **MIDI Clock** (`;` / `ToggleClockSync`): cada pulse = 1/24 beat; `bpm` do projeto define o tempo.
  - **MTC** (`'` / `ToggleMtcSync`): Quarter Frame via SysEx → segundos absolutos.
  - **LTC** (botao `LTC` no painel // CINEMA): decoder SMPTE/EBU do sinal de audio (port de `x42/libltc`, ver `REFERENCES.md`) alimentado pelo funil unico do `AudioModule` — funciona com waveIn, NDI e `kinect:*:mic`. `LtcFrameReady` carrega horas/min/seg/frame + drop-frame; com `ltcSync` o playhead faz seek para o timecode (clamp na duracao).
- **Referencias aplicadas** (ver `REFERENCES.md`, secao Fase 12): LTCue/Visualz (cue no cruzamento do relogio, re-arm ao seek), VJ-Link/CueSync (modo SHOW com GO manual — tecla `N` dispara o proximo cue na hora), TAS Timeline (timeline em segundos ou BPM — `bpm` converte batidas em segundos), 404 TimeCode (estado `playing`/`position` persistido para retomar a sessao), x42/libltc (decoder biphase-Manchester de LTC).
- `Audio/LtcDecoder.cs` + `Audio/LtcEncoder.cs`: decoder de quadros LTC com PLL de bit-rate (tolera jitter de audio real) e encoder de referencia para testes/smoke. Drop-frame (29.97) decodificado; fps nao-30 inferido por taxa de bits.
- Transporte: `C` play/pause, `N` = GO manual do proximo cue, `loop` reinicia ao fim, fim de timeline pausa e marca dirty. HUD mostra pos/duracao, total de cues, cues disparados e proximo cue; o painel mostra o estado de sync ativo (`CLK`/`MTC`/`LTC` + ultimo timecode).
- Arg: `--cinema` (ativa e da play na timeline persistida) e `--smoke-cinema` (cobre cues, persistencia, setlist, velocidade, clock MIDI, auto-next e LTC ponta a ponta via `LtcEncoder` → decoder → `OnLtc` → playhead).

```powershell
# smoke: cues reais + persistencia + setlist + speed + clock + autonext + ltc
dotnet "$out\Vj_S0le_0.dll" --smoke-cinema --smoke-seconds 14 --smoke-exit --no-dialog
```

Medido nesta maquina: `cinema=ok:...:setlist=ok:speed=ok:clock=ok:autonext=ok:ltc=ok`, `fps_avg~106`, `shutdown clean`. **Gate executado (2026-12-09):** `--ltc-demo` alimenta LTC sintético pelo funil real de PCM → decoder contou 30fps ao vivo e o playhead seguiu o timecode — confirmado visualmente. Nota externa: validar com LTC de câmera/mesa de som quando houver equipamento.

## Fase 14 - Videodanca (base — schema v16)

- Projeto em **schema v16**: bloco `kinect.enabled` (interruptor mestre do dispositivo) + bloco `tracking` com `enabled`, `source` (`kinect_skeleton`|`webcam_motion`), `webcam` e `smoothing` (0–0,95); `audio.output_*`/`eq_*` (v15, saída monitorada); `scheduler.items[]` (v16). Projetos antigos migram automaticamente; default é desligado/neutro.
- `Tracking/TrackingModule.cs`: módulo opcional que **reaproveita o `KinectBridge`/esqueleto v1** (sem pipeline novo). Sinais normalizados 0..1: `Presence`, `Motion`, `CenterX/Y` e `HandLeftUp`/`HandRightUp` (mão acima da referência do ombro/cabeça). Fonte `synthetic` existe só para smoke; desligado ou sem corpo = sinais neutros, nunca bloqueia o app.
- `KinectSensorAccess` expõe `GetJointsSnapshot()` thread-safe (joints SDK v1: HipCenter=0 … HandRight=11).
- **Fonte `webcam_motion` (Fase 14.2):** **núcleo de blobs estilo BlobTrack** (`BlobTrackerCore`) — quadro vira luminância numa grade 80x60 a ~15 Hz, cada pixel é comparado com um **fundo aprendido** (EMA que não aprende onde há diferença), BFS agrupa pixels vizinhos em manchas e uma associação gulosa mantém **IDs estáveis** entre quadros. Tudo em buffers reutilizados, sem OpenCV e sem device extra (mesma `IMediaSource` do palco). Presença/movimento/centroide vêm da máscara de blobs; "mãos" = energia nos quadrantes superiores E/D (aproximação sem esqueleto); `BlobCount` sai como `u_tracking_blobs`.
- **Sinais consumidos:** uniforms `u_tracking_presence`, `u_tracking_motion`, `u_tracking_cx`, `u_tracking_cy`, `u_tracking_hand_l`, `u_tracking_hand_r`, `u_tracking_blobs` disponíveis para shaders custom (.fs/.isf), todos os modos generativos (helpers `t_drive()`/`t_presence()`; `particles`/`signals`/`acid` já reagem) e wall por célula. Neutro = 0 quando off.
- **MIDI out opcional:** `tracking.midi_channel` (-1 = off; 0–15 = canal) emite CC20=presença, CC21=movimento, CC22=mãoE, CC23=mãoD a ~10 Hz — mapear no synth/VJ sem código.
- **UI:** ~~seção `// TRACKING` no inspector~~ — **removida da interface em 2026-12-28 a pedido do usuário**; o tracking genérico continua no runtime e no projeto (schema v29) e é configurado no JSON do projeto (`tracking.enabled`, `tracking.source`, `tracking.midi_channel`, `tracking.smoothing`).
- Smoke: `--smoke-tracking` injeta esqueleto sintético **e** frames BGRA sintéticos para `webcam_motion` — medido `tracking=ok:...:status=synthetic:webcam=ok` sem hardware. **Validação física (2026-12-10):** `webcam_motion` com `webcam:HD` real (321 frames, blobs 2–6, fps_avg=31,3) e **`kinect_skeleton` com Kinect real** (frames=1133 em ~42s ≈27fps de esqueleto rastreado; arbitragem USB com webcam validada — sensor cede o device automaticamente).
- **Pendente:** ~~rosto/mãos finas (MediaPipe — decisão separada)~~ descartado em 2026-12-28 (Hand Tracking removido a pedido do usuário); ponte OSC externa (Fase 19); upgrades futuros do blob core se necessário (ROI, trilhas com predição, absorção configurável).

## Testes periodicos

```powershell
# Fase 1: 10 ciclos open/close (tambem checa vazamento de handles por ciclo)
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
| [fand/veda](https://github.com/fand/veda) | TypeScript/WebGL | Live coding de shaders GLSL para VJ (referencia da Fase 10) |
| [vcync/modV](https://github.com/vcync/modV) | JS/Electron/WebGL | Mixer modular com ISF e NDI; vocabulario de modulos/presets |
| [game-stop/veejay](https://github.com/game-stop/veejay) | C | Instrumento de video em tempo real e sampler (referencia da Fase 12) |
| [kevinraymond/fosfora](https://github.com/kevinraymond/fosfora) | Rust/wgpu | Engine VJ audio-reativa com NDI/Spout/Syphon e MIDI/OSC (Fase 19) |
| [im-knots/varda](https://github.com/im-knots/varda) | Rust/wgpu | VJ open source com roteamento broadcast, NDI, projection mapping e dome |
| [Utopian-Academy/Deckboy](https://github.com/Utopian-Academy/Deckboy) | C++ | Cue deck para teatro/video ao vivo (NDI, SRT, SDI, MIDI Show Control, timecode) |
| [Richard-Burns/SimpleMixer](https://github.com/Richard-Burns/SimpleMixer) | TouchDesigner/Python | Mixer de video em TD; referencia direta do fluxo TD e da UI de mixer |
| [Pantani/tdmcp](https://github.com/Pantani/tdmcp) | TypeScript/MCP | Servidor MCP para TouchDesigner; ponte possivel entre agente e TD |
| [Okamirufu Vizualizer — Free VJ Loops (Patreon)](https://www.patreon.com/collection/538046?view=expanded) | Conteudo (Patreon, free members) | Colecao de loops VJ gratuitos — material de teste/demo para o `media_bank` e validacao visual dos modos |

### MIDI e controladores (Fase 7)

Referencias de mapeamento, protocolo e UX de learn usadas para o `MidiModule` e o MIDI MAP:

| Referencia | Tipo/licenca | O que observar |
|---|---|---|
| [Akai APC40 - Communications Protocol (mk1)](https://cdn.inmusicbrands.com/akai/apc40/APC40_Communications_Protocol_rev_1.pdf_1db97c1fdba23bacf47df0f9bf64e913.pdf) | PDF oficial | CC/notas do mk1; confirma faders CC7 ch1-8, master CC14, crossfader CC15 e knobs CC16-23/CC48-55 usados nos nomes do HUD |
| [Akai APC40 mkII - Communications Protocol v1.2](https://cdn.inmusicbrands.com/akai/attachments/apc40II/APC40Mk2_Communications_Protocol_v1.2.pdf) | PDF oficial | Mesmo vocabulario no mkII (5x8 pads RGB, 9 faders, 16 knobs); referencia para quem usar o mkII |
| [Akai APC Key 25 mk2 - Communication Protocol](https://cdn.inmusicbrands.com/akai/attachments/APC%20Key%2025%20mk2%20-%20Communication%20Protocol%20-%20v1.0.pdf) | PDF oficial | Pads/teclas por note-on/velocity (grid notes 0-39, laterais 64-71, cena 82-86); mk1 nao tem tabela oficial |
| [BeepStreet - APC Key 25 MIDI mapping](https://forum.beepstreet.com/discussion/3811/apc-key-25-midi-mapping) | Forum/comunidade | Tabela comunitaria do mk1 (mesmas notas) e feedback por velocity; base para o teste pendente da APC Key 25 |
| [open-audiovisual - perfil APC40](https://openaudiovisual.com/controllers/akai-apc40/) | JSON Apache-2.0 (via QLC+) | Tabela maquina-legivel por controle; usada para conferir os CCs do mk1 sem depender do PDF |
| [TouchDesigner - APC40 mkII mapping](https://github.com/NiDerLander/TouchDesigner-AKAI_APC_40_MKii) | TouchDesigner, open source | Como um app visual expoe clip grid/knobs; vocabulario de learn e presets |
| [Mixxx - APC40 controller mapping](https://github.com/paulusr/Mixxx-APC40-Controller) | Mixxx (XML+JS) | Semantica dos controles e feedback de LED; referencia de script de controlador |
| [VJ UNION - MIDI](https://vjun.io/t/midi) / [tutorial de mapping no Resolume](https://vjun.io/zsabbir/midi-mapping-in-dept-tutorial-resolume-with-akai-midimix-vj-tips-resolume-3ig8) | Comunidade | Praticas de learn ao vivo (um controle = um alvo, substituir duplicata, persistir no projeto) |
| [DJTechTools - APC40 MIDI layout](https://forum.djtechtools.com/t/akai-apc40-midi-layout/4287) | Forum | Layout comunitario do mk1; bate com o perfil QLC+ e com o log do APC40 real |
| [DryWetMIDI](https://github.com/melanchall/drywetmidi) | Biblioteca .NET, MIT | Caminho gerenciado se o P/Invoke winmm crescer (SMF, virtual ports, agendamento) |
| [Windows MIDI Services](https://github.com/microsoft/MIDI) | API Microsoft, open source | Proxima geracao (MIDI 2.0/CI, descoberta de dispositivos); exige Windows 11 25H2+ (host atual atende) |

### Toolchain Microsoft (MSVC) e suporte

O app gerenciado usa .NET 10/WPF; o KinectBridge é um executável nativo separado. O app não redistribui MSVC hoje. Estas referências entram quando houver dependência nativa adicional (Spout/NDI) e para diagnosticar máquinas de show:

| Referencia | Tipo | O que observar |
|---|---|---|
| [Latest supported Visual C++ Redistributable](https://learn.microsoft.com/en-us/cpp/windows/latest-supported-vc-redist?view=msvc-170) | Docs oficiais | Pacotes v14 (VS 2015-2022+); pre-requisito so se entrar componente nativo |
| [Troubleshoot VC++ Redistributable installation](https://learn.microsoft.com/en-us/cpp/windows/troubleshoot-vc-redistributable-installation-issues?view=msvc-170) | Docs oficiais | Codigos de erro de instalacao/upgrade em PCs de palco |
| [microsoft/STL](https://github.com/microsoft/STL) | GitHub oficial | Implementacao MSVC da STL; issues de runtime que afetam addons C++ |
| [What's new for MSVC](https://github.com/MicrosoftDocs/cpp-docs/blob/main/docs/overview/what-s-new-for-msvc.md) | Docs (GitHub) | Versoes do toolset (v145/14.51 na VS 2026 18.6) antes de fixar toolchain |
| [C++ Team Blog - VS 2026 18.0](https://devblogs.microsoft.com/cppblog/whats-new-for-cpp-developers-in-visual-studio-2026-version-18-0/) | Blog oficial | Mudancas de compilador/ABI e decisao de upgrade |
| [Visual Studio Developer Community](https://developercommunity.visualstudio.com/) | Forum oficial | Busca/reporte de bugs de MSVC e VS |

Detalhes, links de comunidades e a varredura completa: [REFERENCES.md](./REFERENCES.md).

## CI e politica de publicacao

CI em `.github/workflows/ci.yml` (restore + build Release + testes), com SDK `11.0.100` pinado em `global.json` e runtime .NET 10 para executar a assembly de testes `net10.0-windows10.0.22621`. Verificação local: `dotnet restore Vj_S0le_0.slnx`, `dotnet build Vj_S0le_0.slnx -c Release` e `dotnet test Vj_S0le_0.Tests/Vj_S0le_0.Tests.csproj -c Release`. A aplicação e os testes miram `net10.0-windows10.0.22621`; instalar o runtime .NET 10 ou publicar self-contained.
- **Regra de publicacao:** cada mudanca deve ser commitada e enviada ao `origin/main` **periodicamente**, enquanto o trabalho acontece — nao apenas no final. Agrupe commits por assunto coerente (prefixo `AREA:` no titulo, corpo explicando o porque), valide com `dotnet build` + `dotnet test` antes de enviar e confira `git status` limpo (sem artefatos de debug no repositorio).
- **Verificar o CI:** `gh` nao esta instalado nesta maquina; use a API REST, ex.: `Invoke-RestMethod https://api.github.com/repos/solemanuel-create/Vj_S0le/actions/runs?per_page=5`.

## Documentacao

- [ROADMAP.md](./ROADMAP.md) - fases e gates (estado canônico)
- [ARCHITECTURE.md](./ARCHITECTURE.md) - arquitetura/modulos
- [DECISIONS.md](./DECISIONS.md) - ADRs
- [AI_HANDOFF.md](./AI_HANDOFF.md) - continuidade entre sessoes
- [CHANGELOG.md](./CHANGELOG.md) - historico
- [docs/archive/](./docs/archive/) - docs de fases/push concluídos (Phase 0, Phase 1 plan, instruções de push/setup)

## Operar a tela cheia e o Video Wall 2×2

Abra **Ajuda → Tela cheia e Video Wall** no aplicativo para consultar o passo a passo.

1. Clique em **Ajustes** na barra superior. Em **Saída física do Windows**, selecione o monitor ou projetor. A escolha fica salva no projeto.
2. Clique em **Tela cheia** ou pressione **F11** para abrir a saída dedicada. Pressione **F11** ou **Esc** na saída para voltar. Com uma única tela, a saída cobre o console.
3. Clique em **Wall 2×2** ou pressione **W** para ligar o mosaico. Desligue com o mesmo botão ou tecla para voltar à composição única. A saída aberta permanece ativa.
4. Com o Wall ligado, abra **Ajustes**. Em cada cartão, escolha a **Fonte de vídeo** e o **Shader**. **Herdar shader global** usa o efeito geral. **Sem shader** mostra a fonte sem esse efeito.
5. Para usar a câmera, selecione **HD User Facing** em Fonte de vídeo e **Sem shader**. A câmera precisa estar disponível.
6. Para mostrar uma área, clique em **Solo**. Use **Sair do solo** para restaurar as áreas ligadas. Desmarcar **Ligada** deixa a área preta.
7. Para usar só o projetor, escolha sua saída em Ajustes, desligue o Wall e abra Tela cheia. Se o projetor estiver no splitter, ligue o Wall e use Solo na área correspondente.

**Identificar áreas** mostra os números do mosaico para conferir a ligação do splitter. O Windows envia uma saída ao splitter. As áreas pretas continuam recebendo sinal e os monitores permanecem ligados. Câmeras USB e Kinect podem disputar o mesmo barramento.

**Shift+F11** alterna a tela cheia da interface.

## Calibração e efeitos por camada

Em **Ajustes → Calibrar projeção**, cada área do Wall oferece cantos, transição das bordas e recorte da origem. Para sobrepor duas projeções, ajuste os recortes para mostrar a mesma faixa de imagem na junção e ajuste as transições das bordas nos dois lados. A calibração depende da geometria e do brilho dos projetores. Confira com o cartão numerado e uma imagem de teste no local. **Restaurar calibração** volta aos valores originais daquela área.

Na linha de uma camada, abra **Cadeia** para adicionar até quatro efeitos generativos. Use **Subir** e **Descer** para ordenar, ajuste escala, opacidade e mistura, e clique em **Aplicar**. O efeito antigo da camada aparece como primeiro item ao abrir a cadeia. **Cancelar** mantém a configuração anterior. Os efeitos são sobrepostos na ordem da lista. O seletor simples substitui a cadeia por um único efeito ou pela mídia.

O receptor OSC executa bundles futuros no horário indicado pelo timetag, usando o relógio UTC do computador. Bundles imediatos executam na chegada. A precisão depende do relógio e do ciclo do aplicativo. Sincronize os relógios dos equipamentos para agendamentos entre máquinas.

### Escolher shaders por miniatura

Abra **Efeitos → Biblioteca de shaders** para escolher o shader global. No Video Wall, abra **Ajustes** e use **Miniaturas** no cartão da tela desejada. Busque pelo nome ou pasta, selecione uma imagem e clique em **Aplicar shader**. Fechar preserva a escolha atual. As imagens são estáticas e usam um cartão de teste. Câmera, áudio e tracking podem mudar o resultado ao vivo. Para mostrar a fonte sem efeito no Wall, use **Sem shader** no seletor do cartão.

## Evolução da grade e transformação por layer — plano 2026-12-25

A matriz de performance já usa **linhas por índice de layer e colunas por cena/cue**. O cabeçalho da cena executa TAKE; a célula seleciona/audiciona. Cada `SceneData` ainda contém sua própria lista de layers, portanto os slots de mesmo número em cenas diferentes não são identidade global garantida. A Fase 1 preserva esse formato e os arquivos antigos; não converte o projeto para outro modelo de célula.

**Fase 1 — concluída no software:** posição/tamanho por layer permanecem no retângulo normalizado da saída; escala X/Y e rotação em torno do centro são parâmetros persistidos por layer, com reordenação de cenas e remapeamento de referências.

**Fase 2 — concluída no software:** enquadramento `native` por layer, readout SRC/OUT/RENDER e resolução configurável dos FX por layer (0,25×–2×) com fallback para GPU limitada, preservando projetos antigos.

**Fase 3 — software concluído; gate de palco pendente:** isolamento de edição de máscara/surface, estados de mídia ausente/falha na lista e na matriz, e refinamento de leitura em palco (contraste, DPI, distância e decisão sobre snap/atalhos). Não afeta outras layers.

Detalhes, riscos e gates estão em `ROADMAP.md`; decisões técnicas e fontes em `DECISIONS.md` e `REFERENCES.md`.

## 2026-12-25 — Fases 1 e 2: transformação e resolução por layer
- [x] Fechar transformação de layer: escala X/Y, rotação, bloqueio de proporção e reset.
- [x] Aplicar transform no preview, no arraste de edição e na composição de mídia, generativo e point cloud.
- [x] Reordenar cenas pela lista e remapear referências persistidas (MIDI, cinema, scheduler, wall e crossfader), sem confirmar drafts de preview.
- [x] Adicionar enquadramento `native` por layer, readout SRC/OUT/RENDER e escala de resolução dos FX por layer (0.25×–2×).
- [x] Limitar os FBOs ao máximo de textura reportado pelo GL e tentar resoluções menores em falha de alocação.
- [x] Abrir a interface em Intel UHD: controle “Escala do shader na layer” visível; app ficou estável em ~31 FPS com projeto vazio (validação de UI, sem passe shader por layer).
- [ ] Medir o passe shader por layer em GPU integrada e dedicada; comparar custo/FPS por escala e Native/letterbox/cover. O host reportou somente Intel UHD até a configuração de GPU híbrida de 2026-12-25 (`fb1711a`); confirmar adapter OpenGL após relançar.
- Limites: escala FX governa os FBOs da cadeia de FX por layer; o FX global e a resolução final de saída mantêm seus controles próprios.
- Pesquisa e trade-offs: ver `REFERENCES.md` e `DECISIONS.md`.
