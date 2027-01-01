# REFERENCES.md

## 2027-01-01 — Riscos NaN pretos intermitentes no shader `precolombian` (investigacao do artefato)

Pesquisa feita durante a investigacao do artefato (regra de ouro: bug comeca por referentes). O que foi observado:

- [NVIDIA Developer Forums — "NVIDIA GLSL compiler bug: -(-c*x)/c becomes -x"](https://forums.developer.nvidia.com/t/nvidia-glsl-compiler-bug-c-x-c-becomes-x/368687) (2026): o compilador GLSL da NVIDIA emite ADD onde deveria emitir SUB e simplifica errado `-(-c*x)/c` para `-x` (RTX 3060 driver 596.36, GTX 1070 581.80, Bug ID 6134133). Observado: o compilador da NVIDIA faz reescritas algebricas incorretas em shaders grandes — o artefato pode nascer de uma otimizacao do driver, nao da matematica do shader.
- [NVIDIA Developer Forums — "Nvidia OpenGL compiler bug (-k * log2(r)); bugged"](https://forums.developer.nvidia.com/t/nvidia-opengl-compiler-bug-k-log2-r-bugged/343861) (set/2025): confirmado em RTX 20XX-40XX; `(-k)*r` virou `-(k*r)` com resultado errado; a resposta sugere precisao maior ou contornar a otimizacao (topico irmao citado: "all shader that use fract (or mod) and floor broken on Nvidia Vulkan"). Observado: reforca a classe "miscompile de otimizacao do compilador GLSL da NVIDIA" e explica por que qualquer mudanca de codegen muda onde/como o defeito aparece.
- [Khronos Community — "Undefined pixels in float texture fragment shader"](https://community.khronos.org/t/undefined-pixels-in-float-texture-fragmentshader/57217): lista o que e' UB no GLSL — `pow(x,y)` com x<0 ou (x=0, y<=0), `smoothstep` com edge0>=edge1 — e observa que o truque de deteccao de NaN por comparacao (`x >= 0 || x < 0`) pode ser dobrado pelo compilador. Observado: base da auditoria (bases de `pow` presas com `clamp`, `smoothstep` literais ascendentes) e motivo de descartar a guarda de NaN por comparacao.
- [Reddit r/GraphicsProgramming — "Shader tip: pow with a negative base returns NaN"](https://www.reddit.com/r/GraphicsProgramming/comments/1wxonmd/shader_tip_pow_with_a_negative_base_returns_nan/): `pow` com base negativa devolve NaN em GPU (diferente do C); `0.5+0.5*sin(...)` precisa de `clamp` antes de `pow`. Observado: origem do hardening `pow(clamp(ringPulse,0,1),14)` / `pow(clamp(spokePulse,0,1),10)` — mantido como boa pratica mesmo depois de a bissecao mostrar que nao era a causa do arco intermitente.
- [GameDev StackExchange — "Random black pixels GLSL shader bug"](https://gamedev.stackexchange.com/questions/125568/random-black-pixels-glsl-shader-bug) (403 na coleta; citado so' pelo titulo) e busca no forum NVIDIA (topico 158267 e vizinhos): mesma classe de sintoma (pixels pretos esparsos por NaN) e recorrencia de bugs de otimizacao do compilador GLSL da NVIDIA. Meta-referencias; nenhum topico descreve o mesmo artefato exato.
- **Observado/nao aplicavel:** nenhuma referencia traz receita de mitigacao confiavel para NaN gerado pelo codegen do driver em GLSL 1.20 legado; a conclusao (status aberto, causa raiz no compilador) esta em `DECISIONS.md`.

## 2027-01-01 — Modo "G" `precolombian`: poporo principal em porcelana com fissuras reativas (barro + kintsugi)

Pesquisa feita ANTES de implementar (regra de ouro). O que foi observado e o que foi aplicado:

- [Shader Learn — GLSL Glowing Voronoi Cracks](https://www.shader-learn.com/examples/glowing-cracks): borda de celula aproximada por `sqrt(F2)-sqrt(F1)` num bairro 3x3; brilho `exp(-d*(12+40*p))` ao longo da borda; o custo fica em 9 vizinhos e a largura do glow muda so pelo fator. Aplicado: `fissureCell` (3x3 em espaco de celulas, 2 hashes por celula) devolve `F2-F1` em unidades de celula; `seamLine`/`seamHalo` derivam da borda e a largura da fissura cresce com o drive reativo sem mudar a malha.
- [The Book of Shaders — cap. 12: Cellular Noise](https://thebookofshaders.com/12/): Voronoi/Worley com um ponto por celula, busca 3x3, truque de espaco de celula (citando iq): `neighbor + random2(cell+neighbor) - fract` para precisao; guardar o ponto mais proximo como identidade da celula; bordas precisas (voronoilines de iq). Aplicado: `fissureCell` usa o truque de celula (`floor/fract`) e guarda a semente mais proxima para derivar a direcao radial e o hash da peca; a identidade controla deslocamento e atraso de abertura.
- [Aperveil — Glazed Porcelain (shader de porcelana)](https://www.aperveil.com/shaders/glazed-porcelain): material de porcelana = corpo ceramico difuso/rugoso sob um esmalte dielectrico liso separado (roughness do corpo != roughness do esmalte); "crazing" = rede fina de rachaduras no esmalte + leve ondulacao; paletas Warm Ivory/Celadon/Ink Glaze/Rose Clay; sem subsurface scattering real (aproximacao artistica). Aplicado: corpo celadon na sombra -> branco quente na luz, esmalte com especular duro (`pow 26..48`) + sheen amplo azulado + fresnel `1-|ny|`, craquelure fino em Voronoi de escala maior (tinta ambar) e pigmento cobalto sob o esmalte vindo dos veios KIFS.
- [Lakeside Pottery — How Kintsugi Is Done](https://lakesidepottery.com/Pages/Pottery-tips/japanese-kintsugi-kintsukuroi-step-by-step-how-to-lesson-tutorial.htm): kintsugi real = laca urushi aplicada na linha de reparo + po de ouro 23,5K por cima e brunir; o ouro fica concentrado nas rachaduras/juncoes; a peca e' quebrada em estagios para um padrao controlado ("controlled break"); exemplos em celadon e cobalto com ouro. Aplicado: fissuras = linhas de ouro que ficam finas em repouso (craquelure dourado) e abrem com MID/beat/onset mostrando o nucleo de barro escuro; pecas deslizam para fora em direcao radial (quebra controlada) e voltam quando o som cai.
- [Oxford ORA — Insights into the creation of variable-coloured crackle effect in porcelain](https://ora.ox.ac.uk/objects/uuid:4147a86e-094d-44e3-9d39-03c89b300e47/files/s2b88qd441) e [MDPI — Origin and Evolution of Cracks in the Glaze Surface](https://www.mdpi.com/1996-1944/16/16/5508): o craquelê de porcelana e' uma rede de fissuras na camada de esmalte, manchada por pigmentos com o tempo. Aplicado: rede fina de craquelure ambar dentro do esmalte (segunda malha Voronoi, independente das pecas) + halo de ouro; fisica de esmalte nao simulada.
- **Observado/descartado:** nenhuma referencia da comunidade implementa o Poporo Quimbaya em porcelana fragmentavel por audio; a pesquisa deu os blocos (Voronoi 3x3 F2-F1, crazing de esmalte, camadas corpo/esmalte, kintsugi laca+ouro nas juntas). Descartados: Voronoi maior que 3x3 (custo), fratura por triangulacao/poligonos reais (sem geometria 3D), SSS real, rotacao por peca (custaria mais amostras do SDF). A composicao final foi adaptada aos contratos GLSL 1.20 do `GenerativeModule`.

## 2027-01-01 — `audio-spectrum.fs` (floresta de petals de vidro + PCB dourado) — redesign visual

Pesquisa feita ANTES de implementar (regra de ouro). O que foi observado e o que foi aplicado:

- [Resolume 7.29 — release/blog](https://resolume.com/blog/34693): FFT com filtros Lin/Log/Mel; Spectrum vs Spectrum Bin; Spectral Flux/Centroid/Flatness, Frequency Range, Read Spectrum Bin, Mel Filters, Tilt; Spectral Drops (bass hits derrubam um anel largo perto do centro e mids/highs espalham aneis menores mais longe, cada banda julga contra o proprio pico recente, cores Low/Mid/High); Spectral Bloom (raios coloridos por banda a partir do centro, trails/persistencia, setores dobrados); Spectral Eclipse. Aplicado: 32 bandas log (~1/3 de oitava, 30 Hz..20 kHz) espelhadas do centro (LOW) para as bordas (HI), cada banda com 3 cascas de vidro (ghost de peak-hold mais alto vindo de `u_audio_peaks`, corpo translucido e espinho fino de `u_audio_spectrum`), cor por frequencia e normalizacao dB; setores do PCB guiados pelo fader de simetria.
- [Ultimate VJ — Audio-Reactive Visuals guide](https://ultimatevj.com/guides/audio-reactive-visuals/): ligar parametros visuais a Bass/Mids/Highs (ou 7-band FFT drivers no Windows), comecar com Amount pequeno, aumentar Smooth, override manual/estado segurado, distinguir silencio de entrada indisponivel. Aplicado: papeis LOW/MID/HI separados (core/axis quente, glass/sheen, glints/rims), `u_audio_amp` como ganho mestre e piso de idle quando `live` baixa (respiro sem audio).
- [ISF Primer, cap. 8 — Audio Visualizers](https://docs.isf.video/primer_chapter_8): passar waveform/FFT como dado; visualizador de waveform usa distancia normalizada ao sample via smoothstep; histograma FFT com ganho + faixa min/max + borda de traco; espectrograma com buffers persistentes; cor por frequencia. Aplicado: silhueta implicita de petala (largura `4*t*(1-t)`, rim por `abs(q-0.985)` com AA analitico), cor por posicao de frequencia e rims claro/gelo.
- [Shadertoy — Gold-Purple Audio Bars V2 (tccSz2)](https://www.shadertoy.com/view/tccSz2): 24 barras nitidas sobre 512 bins, gradiente vertical e edge glow dourado. Observado: brilho de borda + detalhe fino por banda vende o "premium"; aplicado como rims/nucleos das 3 cascas e glints de HI.
- [Shadertoy — Audio-Visualizer (wd3XzS)](https://www.shadertoy.com/view/wd3XzS): composicao de barras e reflexo com glow. Observado apenas como referencia de glow aditivo; aplicado o bloom racional da axis e do core.
- [Shadertoy — GLOW TUTORIAL (3s3GDN)](https://www.shadertoy.com/view/3s3GDn): glow com shoulder/tone-mapping para nao estourar em branco quando a entrada > 1. Aplicado: roll-off final `outCol / (1 + 0.22*outCol)` para manter rims nitidos sem clipar em branco chapado.
- [shaders.com — Glowing Circuit Board Traces](https://shaders.com/pro/glowing-circuit-board-traces): PCB escuro com luz rosa/ciano/ambar ao longo das trilhas; conceito procedural = celulas de grade, trilhas entre vizinhas, pads e luz emissiva. Aplicado: `pcbWall` em tunel polar perspectiva (profundidade `1/(r+0.16)`, angulo espelhado) com trilhas em escada (segmentos H-V-H), pads nos cantos, vias e glow; cor ouro/ambar com minoria prata-azulada.
- [GitHub — ProkopHapala/MusicVisualizer](https://github.com/ProkopHapala/MusicVisualizer), [harmonics-audio/fft-visualizer](https://github.com/harmonics-audio/fft-visualizer), [bradleybauer/music_visualizer](https://github.com/bradleybauer/music_visualizer): visualizadores com passes empilhados/person .frag, barras glow/gradiente e buffers multipass. Observado: multipass/oitavas custam caro; no GL 120 de passe unico a floresta foi resolvida com 3 slots vizinhos x 3 cascas por pixel e AA analitico (sem `fwidth` dentro de loop), sem FBOs extras.
- [Interactive Immersive — TouchDesigner Audio-Reactive Visuals beginner guide](https://interactiveimmersive.io/blog/touchdesigner-lessons/audio-reactive-visuals-a-beginner-guide/): canais Low/Mid/High suavizados com cauda vs pulsos binarios Kick/Snare/Rhythm. Aplicado: LOW/MID/HI normalizados + `u_beat_phase`/`u_onset` para pulsos separados do corpo continuo.
- **Observado/descartado:** nenhuma referencia da comunidade implementa exatamente a composicao da imagem anexa (floresta de petals de vidro azul sobre PCB dourada em perspectiva com bloom central quente e spine vertical). A pesquisa trouxe os blocos comprovados (bandas log/Mel, peak-hold relativo por banda, separacao Low/Mid/High, centro->fora, stroke/rim + cor por frequencia, PCB procedural, tone-mapping/glow); a composicao final foi adaptada aos contratos do projeto (GLSL 1.20 estrito, camera canonica, faders vivos, sem arquivos externos). Pesquisei e nao havia um visual equivalente pronto para copiar; a pesquisa orientou as tecnicas, nao o layout.

## 2027-01-01 — Pendencias de refatoracao (#1-#15) e validacao de CSV do grandMA (#15)

Pesquisa feita ANTES de implementar (regra de ouro). O que foi observado e o que foi aplicado:

- [MADRIX 5 Help — CSV Import](https://help.madrix.com/m5/html/madrix/hidd_csv_import.html): o importador reporta "Invalid Line Count (Skipped)", ignora linhas vazias/invalidas e aceita BOM UTF-8 e numeros decimais; confirma que avisar quantas linhas e por que foram descartadas e o padrao em controladores de iluminacao. Aplicado: `GrandMaCsvParseResult` devolve `RejectedRows` (linha, motivo, conteudo) e `DataRowCount`, e o status mostra "N linha(s) invalida(s)" com ate 3 detalhes.
- [CsvHelper — issue #1831: Validation with bad data](https://github.com/JoshClose/CsvHelper/issues/1831): uso de `BadDataFound` para registrar/tratar linhas ruins em vez de abortar ou seguir silenciosamente. Aplicado: cada linha invalida vira um `GrandMaCsvRowError` com numero de linha base 1, sem fallback silencioso.
- [Stack Overflow — Handling bad CSV records in CsvHelper](https://stackoverflow.com/questions/46848741/handling-bad-csv-records-in-csvhelper): delegates `BadDataFound`/`MissingFieldFound` reportam linha/coluna e permitem a politica rejeitar-e-continuar. Aplicado: motivo textual por linha (`colunas insuficientes`, `universo invalido`, etc.) e politica rejeitar linha a linha.
- [schw4rzlicht/gma2.lua.importCSVPatch](https://github.com/schw4rzlicht/gma2.lua.importCSVPatch): patch da comunidade para import CSV no grandMA2 que valida IDs numericos linha a linha. Aplicado: parse estrito de inteiros (`PositionStyles.Integer`) para universo/endereco/canais, sem TryParse tolerante.
- [forum.garagecube.com — importacao CSV com erros por linha](https://forum.garagecube.com/viewtopic.php?f=20&t=9953): relato de import com indicacao de linha/coluna para depuracao. Aplicado: `Line` base 1 contando linhas vazias e cabecalho no arquivo original, exibido na mensagem de status.

- **Refactors #1-#14 (arquitetura/UI):** nenhuma referencia externa nova foi necessaria alem das ja registradas nos ciclos recentes (Media Foundation/MediaFrameReader, WPF/XAML, Resolume, OBS, TouchDesigner). Pesquisei e nao havia padrao externo melhor para o contexto: sao decisoes internas de organizacao (`ShaderLibrary/PointCloud/*.vert|.fsh`, `UiSyncState`, shell `FloatWindow` em XAML, partial `MainWindow.Keyboard.cs`, composition root sem container DI) registradas em `DECISIONS.md`.

Referências de comunidades, software, workflows e recursos para VJ, videoarte, videodança, performance e cinema ao vivo.

### Modo "G" `precolombian` → Poporo Quimbaya psicodélico fractal — 2026-12-29

Pesquisa feita ANTES de implementar (regra de ouro). O que foi observado e o que foi aplicado:

- [Banco de la República — Enciclopedia: Poporo Quimbaya](https://enciclopedia.banrepcultural.org/Poporo_Quimbaya): história da peça O00015 do Museo del Oro (tumbaga, cera perdida com núcleo, 777,7 g, 23,5 cm, primeira peça adquirida pelo museu em 1939, cultura Quimbaya do Cauca Médio, 200 a.C.–1000 d.C.); descreve o corpo em forma de cabaça com gargalo e lábio, a base tubular vazada e o remate em esferas (conta de colar de vidro/remate). Aplicado: SDF fiel `poporoDist` (base de pé retangular arredondado, barriga elíptica, pescoço, lábio, 4 esferas em coroa + nub central) com `smin` suave; base vazada vira filigrana de anéis; ouro polido por difusa+especular do gradiente do SDF.
- [Wikipedia (es) — Poporo quimbaya](https://es.wikipedia.org/wiki/Poporo_quimbaya) e foto de referência [Wikimedia Commons: Poporo_quimbaya_museo_del_oro.jpg](https://commons.wikimedia.org/wiki/File:Poporo_quimbaya_museo_del_oro.jpg): proporções da silhueta (barriga larga ≈ 43% da altura, gargalo estreito, remate de esferas), cor do ouro tumbaga e a base com abertura em arcos. Usada como referência visual no preview numérico antes do port para GLSL.
- [Inigo Quilez — Domain Warping](https://iquilezles.org/articles/warp/): warp em níveis com fbm (`f(p) = fbm(p + fbm(...))`). Aplicado: `q = p + vec2(wx,wy)*warpAmt` com `gfbm3` (o mesmo warp alimenta a silhueta do herói e os ecos orbitais) e a intensidade do warp é dirigida por LOW/MID/Kinect/pitch.
- [Inigo Quilez — 2D distance functions](https://iquilezles.org/articles/distfunctions2d/): rounded box, ellipse e smooth-min (`smin`) para compor primitivas com bordas suaves; gradiente numérico do campo (`poporoDist` em 4 amostras) como normal para iluminação 2D. Aplicado em `pbox`, `pbox0`, `sellip`, `smink`, `poporoDist`.
- [The Book of Shaders — Cap. 13: Fractal Brownian Motion](https://thebookofshaders.com/13/): fbm e domain warping — observado o custo de octaves e a recomendação de limitar octaves em tempo real. Aplicado: `gfbm3` (3 octaves) em vez de 5 nos warps/nevoa; `gfbm` de 5 octaves só onde é barato (nenhum ponto quente).
- Shadertoy (KIFS / fractais / mandalas): [Fractal Land (XsBXWt)](https://www.shadertoy.com/view/XsBXWt), [Fractal Noise (Msf3Wr)](https://www.shadertoy.com/view/Msf3Wr), [Perlin Domain Warping (NXdXzl)](https://www.shadertoy.com/view/NXdXzl), [Warping (MdSXzz)](https://www.shadertoy.com/view/MdSXzz), [Kaleidoscopic IFS (tXlSDs)](https://www.shadertoy.com/view/tXlSDs), [KIFS/IFS mandala (XtlGRj)](https://www.shadertoy.com/view/XtlGRj). Observado: KIFS = `abs → rotação → escala` repetido (do 3D) e mandalas por dobra de simetria `kaleido`; Droste por escala/rotação repetida. Aplicado: KIFS 2D de 3 dobras sobre o corpo do poporo (`fz = abs(fz) - c; rot; *1.72 - c`) gerando veios de filigrana, zoom Droste em escala 0.56 por até 5 níveis (só contorno/estela, sem mín-fia de distância — ver ADR), simetria `kaleido(p, u_symmetry)` para mandala de fundo e anéis de poporos-eco.
- [Beautiful Engine — Phosphene engines](https://www.beautifulengine.com/phosphene/engines/): catálogo de padrões entópticos/psicodélicos (spirals, moiré, phosphenes, tunnels) que guiam "psicodélico" sem virar ruído. Aplicado: mandala de anéis/raios de fundo pulsando com o beat, anéis de poporos em órbita, estela Droste em espiral áurea (2.3999632 rad) e paleta que oscila ouro↔turquesa com `u_color`.
- [FionaPreroll/vibe-visualizer — FEATURES.md](https://github.com/FionaPreroll/vibe-visualizer/blob/main/FEATURES.md): mapeamento de bandas em elementos visuais distintos (LOW→movimento/cor, MID→estrutura, HI→detalhe/brilho) e reatividade sem engolir a identidade visual. Aplicado: contrato de bandas do modo (LOW=warp/cor, MID=respiração/rotação KIFS, HI=contorno/brilho, `u_bands[12]`=12 nervuras do corpo, beat=sweep vertical, `u_sig_zone[6]`=6 faixas verticais).
- **Observado/descartado:** (a) IFS de distância assinada sobre cópias escaladas internas — o `min` de distâncias negativas pintava a tela inteira (descartado no preview); trocado por ecos em órbita (`abs(mq.x)` + kaleido) e Droste só de contorno. (b) miniatura da foto do poporo como textura — exigiria arquivo externo e quebraria o contrato "sem dependência de arquivos externos" do `GenerativeModule`; o SDF foi modelado a partir da foto. (c) `ImageSearch` não estava utilizável nesta sessão; a foto de referência foi baixada do Wikimedia Commons para `%TEMP%\vjtest\poporo-ref` (fora do repositório).

### `depth-fog.fs` → `audio-spectrum.fs` (analisador de espectro RTA por cor) — 2026-12-29

Pesquisa feita ANTES de implementar (regra de ouro). O que foi observado e o que foi aplicado:

- [Audio Visualizers in ISF — ISF Primer, cap. 8](https://docs.isf.video/primer_chapter_8): visualizador de FFT em ISF lê o áudio em `vec2(freq, 0.5)` (`IMG_NORM_PIXEL`), compara `loc.y` com o valor da banda (cor "top" acima do nível, "bottom" abaixo) e desenha um traço/respiro perto do pico; a versão "spectrogram" varia a cor ao longo da frequência. Aplicado: coluna por banda + cobertura por altura (`cov = clamp(level*segs - floor(...))`) + cor pela posição de frequência (`freqColor(f)`); o "traço no pico" virou o cap de peak-hold.
- [RTW — Focus: The Realtime Analyzer](https://www.rtw.com/blog/rtw-knowledge-base-1/focus-the-realtime-analyzer-15): RTA de 1/3 de oitava tem 31 bandas (1/6 = 61, 1/12 = 120), eixo vertical em dB, peak-hold (1–30 s ou manual) e display de barras/LEDs por banda. Aplicado: 32 bandas log (30 Hz..20 kHz, razão ~1,225 ≈ 1/3 de oitava), escala vertical em dB (-60..0 dB: `8.68589*log(max(v,0.001))`), barras segmentadas (LEDs), caps de peak-hold (hold 0,6 s + decaimento exponencial 3,5/s no `AudioModule`), grade horizontal de dB e marcas de oitava.
- [SciChart — Audio Spectrum Analyzer: How It Works](https://www.scichart.com/documentation/js/current/learn/applications/signal-processing/audio-spectrum-analyzer/): pipeline FFT → dB → média/ataque → peak-hold, com o pico desenhado como marca separada da barra. Aplicado: conversão dB no shader e cap visual separado da barra.
- [audioMotion-analyzer (hvianna)](https://github.com/hvianna/audioMotion-analyzer): analisador em tempo real com bandas log, display em barras por frequência e cor por faixa. Aplicado: eixo log, cor por faixa (grave→agudo) e células de LED.
- [Infinite Devices — Lock-Free Audio Visualisers](https://infinitedevices.org/blog/lock-free-audio-visualisers-textures-ribbons-3d-displacement.html): publicar os dados de áudio em buffers sem lock e desenhar a partir desse retrato. Aplicado: `AudioModule` publica `SpectrumBands`/`SpectrumPeaks` (32 cada, buffers reutilizados, sem alocação) e o `RenderModule` só lê esse retrato para os uniforms.
- Shadertoy (formas de barra em GLSL): [music visual bar pro (sXtSDS)](https://www.shadertoy.com/view/sXtSDS) (página retornou 403; só o trecho indexado "no for loop on any amount of bars" foi usado: colunas por posição em vez de loop), [Audio Starter (33BSRy)](https://www.shadertoy.com/view/33BSRy), [mic analysis (lt23W1)](https://www.shadertoy.com/view/lt23W1), [spectrum analysor (XlS3DD)](https://www.shadertoy.com/view/XlS3DD). Aplicado: 32 colunas fixas derivadas de `floor(xn*32.0)` (sem loop por pixel para as barras), índices em array uniforme.
- **Observado no driver:** GLSL 1.20 não tem `min(int,int)` (erro C1101 no compile — trocado por ternário); índice dinâmico de array uniforme compila e roda no NVIDIA 4.6. A variante com loop constante de 32 bandas foi medida e ficou mais lenta que o índice dinâmico (descartada).
- **Descartado:** FFT no shader (o GL 120 não recebe amostras de áudio), textura 1D de espectro (mais um upload/estado por frame; 64 `glUniform1` por frame é mais barato e não muda o pipeline), barras por loop de 32 iterações por pixel (custo alto), arco-íris genérico (a paleta segue a identidade andina: terracota→ouro→turquesa→azul elétrico→violeta gelo).

### Shaders "S" (plasma, video-pointcloud, depth-fog, isf-gradient, layer-fx, nasca-zigzag, video-datamosh) — otimização + identidade pré-colombiana futurista — 2026-12-29

Pesquisa feita ANTES de editar (regra de ouro). O que foi aplicado e o que foi descartado:

- [Inigo Quilez — Domain Warping](https://iquilezles.org/articles/warp/): padrão `f(p) = fbm(p + fbm(p + fbm(p)))` com warp em níveis; o artigo observa que os valores intermediários do warp (`q`, `r`) podem ser reaproveitados para colorir/estruturar de graça em vez de rodar novo ruído. Aplicado: `warp2.x` entra na fase da paleta do plasma e no gradiente ISF (riqueza visual sem custo de ruído extra). O warp de 2 níveis existente do plasma foi mantido.
- [Inigo Quilez — Palettes (Shadertoy ll2GD3)](https://www.shadertoy.com/view/ll2GD3): paleta cosseno `a + b*cos(2*pi*(c*t + d))` é mais barata que ramificações/lerps por faixa e aceita rotação de matiz somando um offset à fase. Aplicado no plasma e no isf-gradient: `a=(0.52,0.47,0.40)`, `b=(0.46,0.42,0.36)`, `d=(0.06,0.26,0.56)` — ciclo avaliado numericamente em Python: dourado Sipán (0.95,0.44,0.07) → terracota/vermelho (0.70,0.15,0.26) → índigo (0.35,0.05,0.53) → turquesa (0.09,0.50,0.73)/(0.34,0.79,0.54) → ouro (0.94,0.75,0.07). A rotação por `u_audio_hue + u_audio_low` (LOW→cor) foi preservada.
- [Cosine palette generator (Shadertoy tlSBDw)](https://www.shadertoy.com/view/tlSBDw): usado como referência de parametrização `a/b/c/d` para desenhar o ciclo andino acima em vez de "arco-íris" genérico.
- [Hash without Sine — David Hoskins (Shadertoy 4djSRW)](https://www.shadertoy.com/view/4djSRW) (fetch direto retornou 403; fórmulas conferidas no espelho [compute.toys/view/15](https://compute.toys/view/15)): `hash11(n): n=fract(n*.1031); n*=n+33.33; n*=n+n; return fract(n)` e `hash12(p): p3=fract(vec3(p.xyx)*.1031); p3+=dot(p3,p3.yzx+33.33); return fract((p3.x+p3.y)*p3.z)` — sem `sin`, sem variação de precisão entre GPUs. Aplicado nos hashes por pixel/célula de plasma (`fxHash`), video-pointcloud (`fxHash`/`fxHash1`), video-datamosh (`fxHash`) e layer-fx (`fxHash2`).
- [Unity Manual — Shader performance](https://docs.unity3d.com/2021.2/Documentation/Manual/SL-ShaderPerformance.html) e [Unity 6 Manual — SL shader performance](https://docs.unity.com/en-us/engine/6000.3/manual/materials-and-shaders/shaders/sl-shader-performance): evitar `pow`/`sin`/`cos`/`log`/`exp` por pixel, `discard` e precisão alta quando não precisa; preferir ALA. Aplicado: loops de 12 `sin()` por pixel eliminados em plasma (pesos da semente espectral viraram literais pré-calculados: `h1(i*7.31+1.0)` = 0.546207, 0.992100, 0.182749, 0.098316, 0.820824, 0.235334, 0.276814, 0.384700, 0.046834, 0.177083, 0.954395, 0.810175) e em nasca-zigzag (recorrência de rotação `sin(phi+i*delta)` = 2 sin + 2 cos no lugar de 12 sin); `pow(cos,32)` virou 5 quadrados; hash trigonométrico virou hash polinomial; bloco de câmera com 3 amostras + 1 (`u_video_prev`) em vez de 5 + 1 (gradiente +X/+Y); o re-fetch full-frame de `u_video` dentro do bloco de fusão foi removido (reusa `cam` amostrado uma vez no topo).
- [Khronos Forums — Fragment shader optimization tips](https://community.khronos.org/t/fragment-shader-optimization-tips-needed/105288/4): minimizar fetches de textura e operações transcendentes no fragment shader; manter ramos baseados em uniform (coerentes) em vez de ramos por pixel. Aplicado: `if (u_cam_on > 0.5)` / `if (u_video_on > 0.5)` / `if (midFrag > 0.02)` continuam coerentes; o cálculo espectral de 12 bandas do video-pointcloud foi movido para dentro do fallback sem vídeo (no caminho de vídeo ele nem era usado).
- [ISF Specification (mrRay/ISF_Spec)](https://github.com/mrRay/ISF_Spec): `TIME`, `TIMEDELTA`, `DATE`, `RENDERSIZE`, `PASSINDEX`, `FRAMEINDEX` são variáveis automáticas e inputs escalares são declarados pelo host — não redeclarar no corpo; shader = GLSL + cabeçalho JSON. Aplicado: cabeçalho/inputs do `isf-gradient.isf` mantidos idênticos (speed/horizontal/react) e o corpo continua sem redeclarar `TIME`/`RENDERSIZE`.
- [Resolume — Blend Modes](https://resolume.com/support/en/blend-modes) e [Resolume 7 — Layers / Mask Layer](https://resolume.com/support/en/7.10/layers): fusão por máscara de silhueta/track matte com tinta multiplicativa em vez de ganho aditivo. Aplicado: fusão câmera↔shader mantida (pesos iguais em plasma/nasca/isf-gradient; depth-fog e layer-fx ganharam o mesmo bloco canônico) e o contrato `u_cam_on`/`u_video_prev` agora vale para TODOS os shaders da biblioteca.
- [Shadertoy — Video Glitch (XtK3W3)](https://www.shadertoy.com/view/XtK3W3) e [agatedragon — Glitch shader effect using blocks](https://agatedragon.blog/2023/12/21/glitch-shader-effect-using-blocks-part-2/): deslocamento por linhas/blocos, deslocamento RGB e faixas de varredura. Aplicado no video-datamosh: o split RGB foi corrigido (o verde estava sendo amostrado na MESMA coordenada do vermelho — `suv` repetia o offset +X; agora R em `+dir`, G no centro, B em `-dir`, com deslocamento também em Y) e a escala do fringe foi recalibrada (antes `ab*30` podia passar de 30% da largura; agora ~0,1%–3% com HI ampliando).
- [Nazca Lines (UNESCO)](https://whc.unesco.org/en/list/700/), [Wikipedia — Nazca Lines](https://en.wikipedia.org/wiki/Nazca_lines) e [Lines, dots and spirals on Peruvian land (arXiv 1109.3319)](https://arxiv.org/pdf/1109.3319): espirais, zigue-zagues, triângulos e linhas onduladas como vocabulário dos geoglifos. Aplicado no nasca-zigzag: linhas com largura anti-serrilhada por derivada (`fwidth`) para sumir com moiré nas linhas mais densas, núcleo luminoso ao longo do eixo do zigue-zague e espiral/anel de batida com o mesmo AA.
- [MDPI Heritage — dyes/color in pre-Columbian textiles](https://www.mdpi.com/2571-9408/4/3/91), [Nuevo Mundo — Paracas-Nasca color](https://journals.openedition.org/nuevomundo/69877) e [Smarthistory — Paracas textiles](https://smarthistory.org/paracas-textiles-introduction/): paleta primária vermelho/azul/amarelo e secundários roxo/laranja/verde; ouro e turquesa Sipán. Aplicada como paleta andina (ouro, terracota, índigo, turquesa, osso) nas paletas/acentos de nasca-zigzag, plasma, isf-gradient, depth-fog e layer-fx e nos fallbacks generativos de video-pointcloud/video-datamosh — sempre com a cor real do vídeo preservada nos shaders de vídeo (pointcloud/datamosh).
- [Catlike Coding — Rendering Part 14 (fog)](https://catlikecoding.com/unity/tutorials/rendering/part-14/), [Godot Shaders — Linear depth / depth fog](https://godotshaders.com/shader/linear-depth-depth-fog/) e [Shadertoy — Volumetric Light Fog (ssV3zh)](https://www.shadertoy.com/view/ssV3zh): curva de fog por profundidade + camadas de cor frio→quente. Aplicado no depth-fog: gradiente índigo→turquesa→ouro/terracota, cristas douradas nas ondas (terraços) e a fusão de câmera que tinha sido perdida na Fase 24.
- [Infinite Devices — Audio-reactive GLSL / Shadertoy](https://infinitedevices.org/blog/shadertoy-to-infinite-audio-reactive-glsl.html): bandas espectrais logarítmicas dirigindo parâmetros independentes e envelope de batida. Aplicado: papéis de banda do projeto mantidos (LOW=cor, MID=fragmenta, HI=distorce, beat/phase=acentos, `_n`=drives) em todos os 7 shaders.
- **Descartado:** novo ruído FBM/Simplex (o plasma já usa warp de 2 níveis; custo alto sem ganho sobre a paleta + terraços), texturas de lookup para paleta (1D LUT custa fetch; a paleta cosseno é 3 ops ALU), bloom/feedback em FBO (mudaria o pipeline de render e custaria passe extra na Tela Cheia), pós-processamento de câmera no shader (o apresentador já faz o blend). Nenhuma referência nova para "terrace contour lines" foi encontrada além dos motivos Nasca/hidrográficos já citados — a implementação (iso-linhas `abs(fract(v*0.5+0.5)-0.5)`) veio de técnica padrão de contorno de campo escalar.

### Tela cheia: travas de 10-15s em rajadas = pool do MediaFrameReader esgotado (SoftwareBitmap de VideoMediaFrame não descartado) — 2026-12-29

- [Microsoft Learn — Process media frames with MediaFrameReader](https://learn.microsoft.com/en-us/windows/apps/develop/camera/process-media-frames-with-mediaframereader): aviso textual exato: "If you access the SoftwareBitmap or Direct3DSurface objects provided by the VideoMediaFrame property of a MediaFrameReference, the system creates a strong reference to these objects, which means that they will not be disposed when you call Dispose on the containing MediaFrameReference. You must explicitly call the Dispose method of the SoftwareBitmap or Direct3DSurface directly for the objects to be immediately disposed. Otherwise, the garbage collector will eventually free the memory for these objects, but you can't know when this will occur, and if the number of allocated bitmaps or surfaces exceeds the maximum amount allowed by the system, the flow of new frames will stop. You can copy retrieved frames, using the SoftwareBitmap.Copy method for example, and then release the original frames to overcome this limitation." É a causa raiz das travas: o `Reader_FrameArrived` do app nunca chamava `Dispose` no `vmf.SoftwareBitmap` (só no `converted`, quando o Convert criava uma cópia). Os buffers só voltavam ao pool quando o finalizador do RCW rodava num GC; com heap gerenciado maior (buffers do program-out / ring) os GCs ficam raros → o pool do `MediaFrameReader` (~9 buffers) esgota → `FrameArrived` para até o próximo GC → a TV congela 10-15s e volta em rajada de 9 frames.
- **Evidência local decisiva (`camprobe14`, console mínimo sem WPF, `%TEMP%\vjtest` fora do repo):** baseline 349 frames/11,56s (30,10fps, intervalo máx 48,9ms); alocando 32MB gerenciados → 9 frames em 0,27s e silêncio; `GC.Collect(); WaitForPendingFinalizers(); GC.Collect()` desbloqueava EXATAMENTE 9 frames por coleta (9→19→28→…→82); `StopAsync/StartAsync` NÃO recuperava; com `sb.Dispose()` no callback → 350 frames/11,56s (30,10fps, máx 48,9ms) com os mesmos 32MB alocados. Matriz no app (smoke `--webcam "HD User Facing" --program-out --out-screen=1`, publishes por janela de 10s): ring de 8,3MB → 236/301; ring de 16MB → 179-186; 24MB → 20; 32MB → 12-14; 1×32MB → 14; 4×16MB → 9; SOH de 24MB → 16; `GC.Collect` forçado no boot derruba até o caso de 8,3MB (15 frames, gap ~9-10s); `DOTNET_gcConcurrent=0` continua travando; callback não entra durante o stall (arr=0; duração máx do callback 15-16ms; pausas de GC 40-82ms); thread pool e RAM foram descartados.
- **Hipótese descartada (registrada por honestidade):** o presenter e o DWM não eram a causa — NOPRESENT/NOVBLANK/NOSTAGE/NOMAP/NODRAW/NOREAD (e a janela Win32 nativa) continuavam exibindo as mesmas rajadas; sem webcam o pipeline fluía (233-236/301). A reescrita da janela do ProgramOut para Win32 puro (fora da composição WPF) foi mantida como simplificação do presenter, mas a atribuição anterior das rajadas a "conflito de airspace WPF×GDI/DWM" estava errada (ver [Dwayne Need — Mitigating airspace issues in WPF applications](https://dwayneneed.github.io/wpf/2013/02/26/mitigating-airspace-issues-in-wpf-applications.html): airspace é sobre overlays WPF sobre um HWND filho, não sobre atraso de composição do filho; a sonda anterior media mudanças de conteúdo na TV, que paravam porque a captura parava).
- **Referências adicionais consultadas:** [Microsoft Learn — IDXGIOutput::WaitForVBlank](https://learn.microsoft.com/en-us/windows/win32/api/dxgi/nf-dxgi-idxgioutput-waitforvblank) (base do `Core/DisplayVBlank.cs`, já registrado na seção 2026-12-28). Busca por issue de comunidade equivalente: StackOverflow 51273889 retornou 403 (não legível); nenhum issue público encontrado com a assinatura exata "9 frames por GC" — documentação oficial + sonda mínima fecharam o caso.
- **Validação após o fix (Release, 2026-12-29):** smoke `--webcam "HD User Facing" --program-out --out-screen=1 --smoke-seconds 26`: `gdi_present avg=2,7-2,9ms max=5-22ms frames=590-600 in 10,0s vblank=on gap_max=31-36ms`; `[PERF] frames 587-601 in 10s tick_ms 17 heap_mb 64`. Sonda GDI na TV (`gdiwatch -1920 -50 16 8` em regime ativo, depois do boot): `chg=470 span=16,01s rate=29,4/s p50=30,1ms p90=51,7ms max=81,4ms >100ms=0` — contínuo na taxa da webcam (30fps), sem nenhum gap de segundos (antes: congelamentos de 10-15s alternando com rajadas).

### Otimizações de performance: cache LRU em MediaModule e avaliação de DmxProtocol (2027-01-01)

- **MediaModule cache LRU (limite de 32 sources):** Pesquisa em padrões de cache de media — [MediaCache eviction policies](https://mediacache.dev/eviction-cleanup/eviction-expiry/) (LRU em Map com insertion order), [MoonLight memory strategy](https://moonmodules.org/MoonLight/explanation/architecture/moonlight.html) (buffers contíguos reutilizados, zero alocação no steady state), [Firefox MediaCache.cpp](https://raw.githubusercontent.com/mozilla-firefox/firefox/main/dom/media/MediaCache.cpp) (LRU por lastUseTime). Aplicado: `_sourceLastAccess` Dictionary com timestamp de acesso em cada `Resolve`, evicção do menos recentemente usado quando `_sources.Count >= MaxCachedSources` (32). Isso evita crescimento indefinido do cache em sessões longas de VJ com muitos clips (limite de ~1-2GB de buffers de vídeo/áudio em steady state). Evicted sources são closed/disposed fora do gate para não bloquear `Update` (webcam.StopAsync pode levar ~500ms).
- **DmxProtocol pool de buffers (avaliado e não implementado):** Pesquisa em DMXRouter (single-thread event-loop, token bucket 44 fps), LuxDMX (Art-Net socket drain, bounded 64 packets), MoonLight (buffer allocation único por configuração). Conclusão: pacotes Art-Net (530 bytes) e sACN (638 bytes) são pequenos demais para justificar overhead de pool. A alocação de ~20KB/seg a 40Hz (~800KB/s de GC gen0) é aceitável e o GC gerenciado moderno lida bem com alocações pequenas frequentes. O foco deve ser em alocações grandes (buffers de vídeo, ring buffers), não em pacotes DMX.
- **YUV→BGRA GPU-accelerada (já implementado):** O código atual já usa NV12 direto na GPU via shader GLSL (`Nv12FragmentShader`), que é o padrão otimizado (conforme referência [velitasali/viewfinder](https://github.com/velitasali/viewfinder) — captura em NV12, upload via UpdateSubresource, conversão via ID3D11VideoProcessor na GPU). A conversão YUV→BGRA em CPU via `SoftwareBitmap.Convert` (~54ms a 720p) só acontece como fallback para caminhos que não suportam NV12 (modo pointcloud, formatos não-NV12). Não há necessidade de D3D11 Video Processor adicional aqui.
- **RenderPacer tick_ms (medição atualizada):** O diagnóstico original reportava tick_ms ~94ms, mas medições recentes (2026-12-29) mostram tick_ms ~17ms (60fps) após implementação de `RenderPacer` com CREATE_WAITABLE_TIMER_HIGH_RESOLUTION e vblank lockstep. A limitação arquitetural do DispatcherTimer (quantização em 15,625ms) já foi resolvida pela thread dedicada de alta resolução. Referência: [Microsoft UI-XAML PR #12991](https://github.com/microsoft/microsoft-ui-xaml/pull/12991) (waitable timer high-resolution para evitar Sleep(16) quantização).

### Tela cheia travando com a webcam HD User Facing: NV12 direto na GPU, vblank no fullscreen/wall e low-light da câmera (2026-12-28)

- [Microsoft Learn — Process media frames with MediaFrameReader](https://learn.microsoft.com/en-us/windows/apps/develop/camera/process-media-frames-with-mediaframereader): o `FrameArrived` roda na thread do reader e o callback deve só adquirir o frame e enfileirar o mínimo. No app o callback ainda fazia `SoftwareBitmap.Convert` para Bgra8/Premultiplied (~54 ms/frame a 1280×720 medido no `camprobe11`), segurando a thread do reader por mais tempo que um frame a 30 fps.
- [Microsoft Learn — SoftwareBitmap.CopyToBuffer](https://learn.microsoft.com/en-us/uwp/api/windows.graphics.imaging.softwarebitmap.copyToBuffer) e [BitmapBuffer.LockBuffer](https://learn.microsoft.com/en-us/uwp/api/windows.graphics.imaging.bitmapbuffer.lockBuffer): `CopyToBuffer` copia o buffer nativo NV12 contíguo (~3 ms a 720p) e `LockBuffer`/`GetPlaneDescription` validam o layout (plano Y em 0..w*h com stride w; plano UV em ySize com stride w, w/2 × h/2). Layout diferente cai no Convert BGRA de compatibilidade.
- [Microsoft Learn — Recommended 8-Bit YUV Formats for Video Rendering](https://learn.microsoft.com/en-us/windows/win32/medfound/recommended-8-bit-yuv-formats-for-video-rendering): NV12 é o formato 4:2:0 preferido do DirectX VA; matriz BT.709 limited para HD. Sonda local `camprobe12`: conversor gerenciado Q8 709 limited vs `SoftwareBitmap.Convert` do driver = erro médio absoluto 0.31/255 (máx 27, 5,2 ms vs 54 ms); BT.601 dava erro de cor; full-range mantém o offset de croma em 128 (só o Y muda).
- [Khronos Registry — EXT_YUV_target](https://registry.khronos.org/OpenGL/extensions/EXT/EXT_YUV_target.txt) e o padrão de comunidade de duas texturas Y/UV (`GL_LUMINANCE` + `GL_LUMINANCE_ALPHA`) amostradas no fragment shader: usado no `Nv12FragmentShader` com `u_nv12Matrix`/`u_nv12Offset`. Como o renderer é GL de compatibilidade 1.2, `GL_LUMINANCE`/`GL_LUMINANCE_ALPHA` continuam válidos; `GL_UNPACK_ALIGNMENT=1` é obrigatório para larguras ímpares (ex.: UV 557 texels).
- [Khronos Forums — glTexImage2D at interactive rates](https://community.khronos.org/t/glteximage2d-at-interactive-rates/41453), [StackOverflow — glTexSubImage2D extremely slow on Intel video card](https://stackoverflow.com/questions/7808146/gltexsubimage2d-extremely-slow-on-intel-video-card) e [ANGLE issue 42260606](https://issues.angleproject.org/42260606): a prática sugere `TexSubImage2D` para updates do mesmo tamanho, mas o desempenho varia por driver (há casos em que `TexImage2D` é mais rápido por orfanar o storage). Medição local com ponteiro fixado (`GCHandle` + `IntPtr`): upload NV12 720p ~0,97 ms com `TexImage2D` (vs ~2 ms no overload `byte[]`); mantido `TexImage2D` (também cobre troca de tamanho sem realocar antes).
- **Low-light da HD User Facing (limite físico):** [web.camera — Why Your Webcam FPS Drops in Low Light](https://web.camera/guides/webcam-fps-low-light), [docam.io — Webcam low FPS fix](https://docam.io/knowledge/webcam-low-fps-fix), [Microsoft Q&A — Windows overriding camera FPS](https://learn.microsoft.com/en-us/answers/questions/5904971/windows-overriding-camera-fps), [Frame.work — Webcam capture low framerates in low light](https://community.frame.work/t/webcam-capture-low-framerates-in-low-light/4387) e [TechNexion — Frame Rate Drops in Low Light](https://developer.technexion.com/docs/embedded-vision/vizioncam-usb3/troubleshooting/streaming-performance/low-light-framerate): em pouca luz o auto-exposure alonga o tempo de exposição e derruba o fps. Sonda local (`camprobe10/11`): exposição automática 15.5 fps (p50 64 ms / p95 64,2 ms; meanY 84,9–92,7); manual -5 → 29.5 fps mas meanY 10,9 (quase preta), -6 → 5,9; `ExposureControl`/`IsoSpeedControl` não suportados no driver. Não forçar manual silenciosamente — decisão no ADR.
- **Sondas/smokes locais (2026-12-28, `%TEMP%\vjtest` fora do repo):**
  - `camprobe11`: Convert Bgra8 53–56 ms → NV12 direto ~3 ms; `camprobe12`: conversor gerenciado 5,2 ms, diff médio 0,31/255.
  - `--webcam "HD User Facing" --fullscreen --smoke-seconds 22`: `nv12 bt709=True full=False`, `fps_avg=70,98 fps_min=58,56 fps_max=72,09`, `pres=720/721 in 10s`, `tick_ms=14`, `read_px=1,4–1,6ms`, `write_px=0,2–0,3ms` (antes do lockstep no fullscreen: `fps_avg=57,38 fps_min=42,98`).
  - `--program-out --out-screen=1 --smoke-seconds 22`: janela estável `gdi_present avg=4,5ms max=7ms frames=601 in 10,0s vblank=on gap_max=20ms` (1ª janela de 10s inclui warm-up `gap_max=100ms`).
  - `--smoke-webcam --smoke-seconds 12`: `webcam ok:1280x720:p50_ms=7,5:p95_ms=14,8:n=22:gate=pass`, probe `avg=254,8` idêntico ao caminho BGRA (cena atual saturada no centro; conferido A/B forçando BGRA).

### Remoção do painel `// TRACKING` da interface — 2026-12-28

- **Nenhuma nova referência externa se aplica.** A remoção do painel `// TRACKING` da UI foi uma decisão de escopo/UX do usuário ("quero remover também esse painel // TRACKING inteiro da interface"), não uma escolha técnica que dependa de prática de comunidade/GitHub; o tracking genérico da Fase 14 permanece intacto no runtime. As referências da Fase 14 abaixo neste documento continuam válidas como histórico do runtime preservado. Decisão e trade-offs em `DECISIONS.md` (ADR "Remoção do painel `// TRACKING` da interface", 2026-12-28).

### Remoção do Hand Tracking (Fase 24) — 2026-12-28

- **Nenhuma nova referência externa se aplica.** A remoção foi uma decisão de escopo do usuário ("quero tirar o efeito de Handtrck do projeto" → opção "Remover Hand Tracking inteiro"), não uma escolha técnica que dependa de prática de comunidade/GitHub. As fontes consultadas na Fase 24 (MediaPipe Hands, `mediapipe-touchdesigner`, `handtracked-vfx`, One Euro Filter, etc.) permanecem neste documento apenas como registro histórico abaixo e não sustentam mais nenhum código do app. Decisão e trade-offs em `DECISIONS.md` (ADR "Remoção do Hand Tracking (Fase 24)", 2026-12-28).

### Tela cheia travando: vblank da saída (IDXGIOutput::WaitForVBlank), DWM em refresh misto e lockstep do render loop (2026-12-28)

- [Microsoft Learn — IDXGIOutput::WaitForVBlank (dxgi.h)](https://learn.microsoft.com/en-us/windows/win32/api/dxgi/nf-dxgi-idxgioutput-waitforvblank): "A vertical blank occurs when the raster moves from the lower right corner to the upper left corner to begin drawing the next frame." Espera o vblank da saída física escolhida (funciona por monitor, ao contrário de um vsync global). Base do `Core/DisplayVBlank.cs` (COM via vtable, sem NuGet).
- [Avalonia — discussion #20547 "Why Does LowLatencyDxgiSwapChain..."](https://github.com/AvaloniaUI/Avalonia/discussions/20547): "Inside DxgiConnection, frame pacing is implemented by calling either IDXGIOutput::WaitForVBlank or DwmFlush to wait for vertical sync." Referência de que é o padrão de mercado para pacing por saída.
- [Chromium issue 40409726 — "How to dramatically improve Chrome's..."](https://issues.chromium.org/40409726): "IDXGIOutput::WaitForVBlank — Best solution regarding multiple monitor vsync..." Confirma que, em multi-monitor com refresh diferente, WaitForVBlank por saída é melhor que um vsync global.
- [StackOverflow — "Correct way to wait for VBLANK on windows 10 in windowed mode"](https://stackoverflow.com/questions/49244480/correct-way-to-wait-for-vblank-on-windows-10-in-windowed-mode): em modo janela quem agenda o flip é o DWM; esperar o vblank certo da saída alinha a entrega ao deadline da composição daquele monitor.
- **Refresh misto (144Hz primário + 60Hz TV, GPU híbrida) — DWM dessincroniza:**
  - [Microsoft Q&A — "Mismatched refresh rates issue."](https://learn.microsoft.com/en-us/questions/5775476/mismatched-refresh-rates-issue): monitor de 165Hz preso a 60Hz quando o outro está em 60Hz — DWM compõe em ritmo comum.
  - [Microsoft Q&A — "Stutter, Full-Screen, And VSYNC Issues"](https://learn.microsoft.com/en-us/answers/questions/2745181/stutter-full-screen-and-vsync-issues): discussão sobre triple buffering/DWM e stutter em fullscreen.
  - [NVIDIA forum — "144hz + 60hz stuttering can we soon get a fix for this?"](https://www.nvidia.com/en-us/geforce/forums/game-ready-drivers/13/234596/144hz-60hz-stuttering-can-we-soon-get-a-fix-for-t/): relatos crônicos do mesmo setup.
  - [Blur Busters — "144hz Main Monitor stutter with 60hz secondary connected"](https://forums.blurbusters.com/viewtopic.php?t=5009): stutter no primário com secundário 60Hz; soluções de contorno (DWM vsync off) causam tearing.
  - [Reddit r/nvidia — "[Fix] Finally fixed the dual-monitor stutter bug"](https://www.reddit.com/r/nvidia/comments/1thi7ti/fix_finally_fixed_the_dualmonitor_stutter_bug/): "Windows DWM just struggles to sync mismatched refresh rates."
  - [Linus Tech Tips — "Switch to Windows 11 - second monitor refresh problem"](https://linustechtips.com/topic/1636628-switch-to-windows-11-second-monitor-refresh-problem/): vídeo no secundário 60Hz causando stutter no primário 144Hz.
- **Sondas locais (2026-12-28, fora do repo — `%TEMP%\vjtest`):**
  - `cadence` (janela topmost em DISPLAY5 + STATIC + DIB): present livre 60,0/s p50 16,60ms; `DwmFlush` depois do BitBlt **52,5/s p50 19,58 p90 33,4ms**; `DwmFlush` antes **52,0/s p50 19,93 p90 34,6ms** (piora — rejeitado); `WaitForVBlank` da saída + BitBlt **60,0/s p50 16,65 p90 17,5ms, vblank-fail=0**.
  - `flip`/`excl`/`var` (Vortice.Direct3D11 3.9): swapchain flip em janela apresenta OK (2 buffers sem cópia ~16,37ms); **fullscreen exclusivo (`SetFullscreenState(true, output)`) falhou no setup híbrido** — `0x887A0022` (DXGI_ERROR_NOT_CURRENTLY_AVAILABLE) com pump/Duplication na outra thread e `Present` `0x887A0001` (DXGI_ERROR_INVALID_CALL) mesmo single-thread; Desktop Duplication na saída bloqueia o exclusivo e trava `SetWindowPos`. Caminho exclusivo/Vortice descartado (sem dependência nova).
  - Log do app (Release, `--program-out --out-screen=1 --smoke-seconds 30`): `vblank=on`, janela estável `frames=601 in 10,0s`, `gap_max=20ms`, `gdi_present avg=4,4ms max=10ms`, FPS 60,0, 0 falhas.

### Render loop 60fps: waitable timer de alta resolução, timestamp QPC e present GDI 1:1 (2026-12-28)

- [Microsoft Learn — SetStretchBltMode](https://learn.microsoft.com/en-us/windows/win32/api/wingdi/nf-wingdi-setstretchbltmode): "The HALFTONE mode is slower and requires more processing of the source image than the other three modes; but produces higher quality images." Confirmado por benchmark local (2026-12-28, 1280×720→1920×1080): HALFTONE 25,2ms vs COLORONCOLOR 0,97ms vs BitBlt 1:1 1080p 1,78ms + memcpy 0,39ms. Decisão: o redimensionamento qualificado vai para a GPU (FBO de captura desenhado no tamanho do cliente, GL_LINEAR) e o GDI só faz BitBlt 1:1; HALFTONE banido do caminho quente.
- [chriskohlhoff/asio #1328 — Support high resolution waitable timers on Windows](https://github.com/chriskohlhoff/asio/issues/1328): `Sleep(1)`/timer de 1ms na resolução padrão expira em ~15,6ms; a correção da comunidade usa `CreateWaitableTimerEx` com `CREATE_WAITABLE_TIMER_HIGH_RESOLUTION` (Windows 10 1803+).
- [Microsoft Go blog — High-Resolution Timers on Windows](https://devblogs.microsoft.com/go/high-resolution-timers-windows/): o port Windows do Go (1.23) trocou o timer padrão pelo waitable timer de alta resolução, reduzindo a resolução de ~15,6ms para ~0,5ms.
- [The perfect Sleep() function — computerBear](https://blog.bearcats.nl/perfect-sleep-function/): `CREATE_WAITABLE_TIMER_HIGH_RESOLUTION` (0x2) foi adicionado em Windows 10 1803 ao `CreateWaitableTimerEx`; comparativo de precisão entre Sleep, timeBeginPeriod e waitable timer — base do `Core/RenderPacer.cs`.
- [Microsoft Learn — timeBeginPeriod](https://learn.microsoft.com/en-us/windows/win32/api/timeapi/nf-timeapi-timebeginperiod) e [randomascii — Windows Timer Resolution: The Great Rule Change](https://randomascii.wordpress.com/2020/10/04/windows-timer-resolution-the-great-rule-change/): desde Windows 10 2004 o `timeBeginPeriod` é por processo (não global); mantido pareado (`Begin`/`End` em volta do loop) apenas como fallback do waitable timer clássico.
- [dotnet/wpf — DispatcherTimer.cs / Dispatcher.cs](https://github.com/dotnet/wpf/blob/main/src/Microsoft.DotNet.Wpf/src/WindowsBase/System/Windows/Threading/DispatcherTimer.cs): o `DispatcherTimer` do WPF é implementado sobre `Dispatcher.SetWin32Timer` → `SetTimer`/`WM_TIMER`; medição local: pedido 33,3ms entregue a cada 46,875ms (3 × 15,625ms) mesmo com `timeBeginPeriod(1)`. `Environment.TickCount64` também é quantizado em ~15,625ms nesta máquina — por isso o cap de `target_fps` passou a usar `Stopwatch.GetTimestamp()` (QPC).
- **Achado local (sonda 2026-12-28):** `NtQueryTimerResolution` reporta 1ms nativo neste Windows; apenas o WM_TIMER/`SetTimer` continua preso ao tick de 15,625ms — o waitable timer de alta resolução mediu 33,0–33,9ms (pedido 33ms) e 17,1–17,6ms (pedido 17ms).

### Performance: Threads e Full-Screen Exclusive Mode (2026-12-28)

- **Resolume Forum — Output setup & performance**: Resolume capping FPS ao refresh rate da saída mais lenta; outputs ativados transferem GPU→memória→capture card; DXV3 (DMA textures) passa texturas direto para GPU com ganho significativo (veja [Resolume 6.0.11 Gotta go fast!](https://resolume.com/blog/17214)). Referência: https://resolume.com/forum/viewtopic.php?t=18527
- **Resolume Forum — GPU híbrida & fullscreen**: Em laptops com GPU integrada+dedicada, definir a display externa como primária e mover a janela Resolume para a integrada resolveu stutter em fullscreen (FPS 30→95 com VSync off). Isso sugere que o Windows Desktop Compositor pode alocar a janela na GPU errada se não for explicito. Referência: https://resolume.com/forum/viewtopic.php?t=19121
- **TouchDesigner — Perform Mode & Full-Screen Exclusive**: Perform Mode renderiza apenas uma Window COMP dedicada (video outputs + interface opcional), economizando memória da interface de edição. Em Windows, drivers NVIDIA suportam "full-screen exclusive mode" quando a janela Perform é borderless e cobre 100% do desktop — isso elimina o Desktop Compositor e garante playback sem stutter. Referência: https://derivative.ca/UserGuide/Perform_Mode
- **TouchDesigner — Threading guidelines**: A main thread TouchDesigner precisa rodar continuamente (UI + timeline + frame generation). Bloquear a main thread causa frame drops ou crash. Acessar objetos da main thread de outras threads deve ser evitado. Thread Manager simplifica task handling. Referência: https://docs.derivative.ca/Python_threading_in_TouchDesigner
- **OBS Studio — Backend Design**: libobs usa três threads principais: `obs_graphics_thread` (renderização), `video_thread` (encoding/output), `audio_thread` (áudio). Separação clara de threads evita que UI bloqueie renderização. Tasks de UI são enfileiradas separadamente. Referência: https://docs.obsproject.com/backend-design
- **OBS Studio — Screenshot hotkey fix**: Screenshot UI lag foi fixado deferindo o trabalho para a graphics thread e movendo encoding PNG para thread separada — zero lag em UI ou graphics thread. Isso reforça o padrão de nunca fazer blocking work na UI thread. Referência: https://github.com/obsproject/obs-studio/pull/3202

### Program-out via GDI BitBlt — decisão de present (2026-12-28)

- Prática clássica VJ (Resolume/MadMapper/VMix): a saída de programa é um HWND dedicado apresentando via BitBlt/DirectComposition — nunca por imaging gerenciado WPF. `SetDIBitsToDevice`/`BitBlt` de um memory DC com DIB bottom-up é o caminho CPU padrão para buffers bottom-up vindos de GL readback.
- [Microsoft Learn — CreateDIBSection](https://learn.microsoft.com/en-us/windows/win32/api/wingdi/nf-wingdi-createdibsection): DIB 32bpp BI_RGB ignora o byte alfa — casa com BGRA do readback GL sem swizzle; `biHeight` positivo = bottom-up = mesma orientação do `glReadPixels`, eliminando o flip que o WriteableBitmap exigia via `ScaleTransform`.
- [Microsoft Learn — WriteableBitmap.VerifyAccess](https://learn.microsoft.com/en-us/dotnet/api/system.windows.media.imaging.writeablebitmap): herda `DispatcherObject` — `WritePixels` fora da thread dona lança `InvalidOperationException` (confirmado por sonda); o TryLock interno não muda o VerifyAccess. Sondagem própria (2026-12-28) mediu ~10-15ms/chamada 1080p na UI thread — custo que derrubava o tick em cena pesada.
- [Win32 airspace](https://devblogs.microsoft.com/oldnewthing/20100817-00/?p=12613): HWND filho cobre o client area do Window e desenha por cima da composição DComp do WPF — é o mecanismo padrão para conteúdo não-WPF (vídeo, GL, GDI) dentro de uma janela WPF.

### Point cloud Kinect — otimização do stream (2026-12-22)

- [Microsoft Kinect SDK v1.8 — INuiSensor](https://learn.microsoft.com/en-us/previous-versions/windows/kinect/dn772147(v=ieb.10)): a interface oferece `NuiImageGetColorPixelCoordinateFrameFromDepthPixelFrameAtResolution`, que calcula coordenadas de cor para um frame de profundidade em uma chamada; adequado ao modo 3D colorido, com fallback por pixel se a chamada falhar.
- [TouchDesigner — Point Clouds](https://docs.derivative.ca/Point_Cloud): representa nuvens como dados XYZ em pixels e renderiza os pontos na GPU; confirma manter a projeção/sprites no renderizador e evitar splat CPU.
- [Khronos OpenGL Wiki — Buffer Object Streaming](https://wikis.khronos.org/opengl/Buffer_Object_Streaming): descreve streaming/orphaning para buffers GPU atualizados frequentemente. Mantido fora desta mudança: o renderer atual usa client arrays de compatibilidade; trocar por VBO precisa de perfil/contexto e medição próprios.
- [OpenKinect for Processing](https://github.com/shiffman/OpenKinect-for-Processing): exemplos da comunidade para extração e exibição de cloud Kinect. Não foi encontrado um referente que justificasse trocar a calibração do SDK v1.

### Diagnóstico/validação de point cloud 3D (2026-12-22)

- [Derivative — Palette: pointRender](https://docs.derivative.ca/Palette%3ApointRender): o componente renderiza as posições guardadas nas texturas e habilita cores dos vértices; alinhado à separação do projeto entre dados XYZ/cor e draw GPU.
- [Derivative — Point Sprite MAT](https://docs.derivative.ca/Point_Sprite_MAT): tamanho final em pixels vem do tamanho constante/escalado e a atenuação é controlada por distâncias near/far. Aplicado ao stream Kinect: sprites aumentados mantendo `gl_PointSize` dependente de profundidade, para fechar intervalos do grid 2×2 sem converter tudo em splat CPU.
- [Derivative — Kinect1](https://derivative.ca/UserGuide/Kinect1): lista color, depth e skeletal tracking como recursos do Kinect v1. A nuvem usa depth em XYZ, RGB para textura, índice de player e joints rastreados como marcadores. O modo IR é separado porque Kinect v1 não captura RGB e IR simultaneamente; depth pode operar com IR.
- [Kinect for Windows SDK Programming Guide — captura IR](https://schupen.net/lib/tu/Kinect%20for%20Windows%20SDK%20Programming%20Guide/Kinect.for.Windows.SDK.Programming.Guide.pdf#page=60): documenta IR 640×480/30 fps e a restrição de não ler color e IR ao mesmo tempo; depth + IR são simultâneos. `pointcloud3d-ir` é portanto variante explícita, mantendo depth e skeleton.
- [Microsoft Learn — ColorImageStream (SDK 1.8)](https://learn.microsoft.com/en-us/previous-versions/windows/kinect-1.8/hh855215%28v%3Dieb.10%29): descreve streams por frame retangular acessados pelo sensor, base da ponte nativa por stream.
- [Derivative — depthProjection](https://docs.derivative.ca/Palette%3AdepthProjection): projeta profundidade com intrínsecos da câmera para posições 3D em textura flutuante. Confirma que o teste precisa produzir XYZ camera-space e atravessar o mesmo renderer, não só mostrar um mapa de calor 2D.
- [OpenKinect — DepthThreshold example](https://github.com/shiffman/OpenKinect-for-Processing/blob/master/OpenKinect-Processing/examples/Kinect_v1/DepthThreshold/DepthThreshold.pde): usa faixa mínima/máxima de profundidade para selecionar amostras válidas. O bridge existente já filtra profundidade nula e 0,4–6 m; mantido.
- **Achado local:** o stream sem hardware falha com `NuiInitialize 0x83010014`; `DrawKinectPointCloud` retornava sem pixels, e `AddKinectLayer` escrevia “ao vivo” antes de receber o primeiro frame. Implementado estado de conexão real no painel e URI explícita `kinect:pointcloud3d-test` para exercitar o renderer sem substituir o stream físico.
- **Achado de render:** o fragment shader usava `smoothstep(1.0, 0.35, r)`. GLSL define o resultado como indefinido quando `edge0 >= edge1`; no Intel UHD do host, a máscara zerava e descartava os pontos embora o KFB1 chegasse com 43k+ vértices. Corrigido para `1.0 - smoothstep(0.35, 1.0, r)`; habilitados explicitamente `GL_PROGRAM_POINT_SIZE` e `GL_POINT_SPRITE` durante o draw.
- **Legibilidade visual:** tamanho passa a 13 px perto / 6 px longe (antes 6,5/2,5 px), atenuado ao longo de 0,8–5 m. A amostragem 2×2 segue preservada para manter custo do Kinect v1.

---

## 2026-12-22 — Hand tracking responsivo e visual

## 2026-12-22 — Resposta comum de shaders a câmeras e profundidade

- **TouchDesigner Optical Flow TOP**: https://docs.derivative.ca/Optical_Flow_TOP — representa movimento em canais separados e respeita timestamps/fps de entrada; adotamos a ideia de separar sinal de entrada do estilo visual, mantendo as reações dentro de um passe comum leve.
- **TouchDesigner MediaPipe plugin (GitHub)**: https://github.com/torinmb/mediapipe-touchdesigner — entrega a imagem da câmera e landmarks alinhados ao frame; reforça que a própria textura deve viajar com os dados de tracking sem abrir a câmera duas vezes.
- **NDI SDK — receive**: https://docs.ndi.video/all/developing-with-ndi/sdk/ndi-recv — fontes NDI podem entregar vídeo em ritmo variável e expõem contadores de frames/perdas; a resposta deve depender dos pixels realmente recebidos e não supor taxa fixa.
- **Aplicação:** o host já centraliza `u_video` e os sinais de tracking/Kinect. Os nove modos generativos agora passam por um acabamento comum que lê luminância/croma da fonte camera, posição/presença/movimento e, quando disponível, depth Kinect. Fonte ausente é gated por flags uniformes; o estilo-base de cada modo permanece intacto.

## 2026-12-22 — ABI de descoberta NDI

- **NDI SDK — NDI-FIND**: https://docs.ndi.video/all/developing-with-ndi/sdk/ndi-find — `NDIlib_find_create_t` tem `show_local_sources` (bool), `p_groups` e `p_extra_ips` (ponteiros); `find_create_v2` recebe ponteiro para essa estrutura e `NULL` também significa defaults.
- **NDI SDK — Receive**: https://github.com/keylase/ndi/blob/master/linux/include/Processing.NDI.Recv.h — `recv_capture_v2` preenche structs de frame do chamador; `recv_capture_v3` recebe áudio v3 (inclui FourCC), portanto o receiver que consome `NdiAudioFrameV2` deve chamar v2. Frames de vídeo/áudio/metadata precisam ser devolvidos usando a struct apropriada.
- **NDI SDK — Send**: https://docs.ndi.video/all/developing-with-ndi/advanced-sdk/ndi-sdk-review/sending — `clock_video` e `clock_audio` são bools nativos em `NDIlib_send_create_t`; marshaling usa bool de 1 byte, como no ABI do SDK.
- **Header público de referência, Processing.NDI.Find.h**: https://github.com/keylase/ndi/blob/master/linux/include/Processing.NDI.Find.h — confirma a ordem e os tipos ABI do descriptor de discovery.
- **Aplicação:** `NdiFindCreate` usava `p_groups` primeiro e dois `int` de flags que não existem no contrato. A chamada podia passar ponteiros inválidos ao NDI runtime e cair em acesso nativo inválido. Corrigido para bool I1 + dois ponteiros; teste valida offsets e tamanho x64.

- **MediaPipe Hands**: https://chuoling.github.io/mediapipe/solutions/hands — pipeline de detecção de palma e tracking temporal de landmarks; limites de confiança controlam reaquisição. Mantemos o sidecar `HandLandmarker` especializado em mãos e as duas mãos como limite de custo.
- **Casiez, Roussel, Vogel — 1€ Filter**: https://gery.casiez.net/publications/hdrcasiez.pdf — filtro passa-baixa com cutoff adaptativo à velocidade, menos tremor parado e menos atraso em movimento rápido. Aplicado somente às pontas usadas pelos shaders, sem alterar os sinais de tracking compartilhados.
- **TouchDesigner handtracked-vfx (GitHub)**: https://github.com/milanshaji1/handtracked-vfx — quadros presos às articulações, contorno e composição por máscara; nota que pontos ausentes precisam ser mascarados para evitar artefatos até o canto. Aplicamos isso como halo/anel analítico e conservamos `u_finger_*_on` como máscara de presença.
- **GestureLab (GitHub)**: https://github.com/PsReader/GestureLab — efeitos de ponta, trails e múltiplos estilos de shader como feedback visual. Adaptamos a camada de halo/orbita sem FBO/trails persistentes, preservando custo constante e evitando mudar o estado de render.
- **TouchDesigner MediaPipe plugin (GitHub)**: https://github.com/torinmb/mediapipe-touchdesigner — oferece filtragem opcional, saída de landmarks alinhada ao frame e desliga modelos não usados para reduzir custo; reforça especialização do sidecar e necessidade de validar alinhamento visual com a imagem real.

## 2026-12-22 — Publicação para testar noutro laptop

- **Microsoft Learn — publicação .NET**: https://learn.microsoft.com/en-us/dotnet/core/deploying/ — publicação self-contained inclui o runtime e é específica para o RID; requisitos externos nativos continuam a ser considerados separadamente.
- **Microsoft Learn — single-file**: https://learn.microsoft.com/en-us/dotnet/core/deploying/single-file/ — `PublishSingleFile` funciona com aplicação self-contained por RID, mas conteúdo e arquivos fora do bundle precisam acompanhar o EXE.
- **Aplicação ao projeto:** manter `win-x64` como padrão, expor RID no script e distribuir um ZIP autocontido com scripts de instalação; NDI, Kinect SDK e drivers de hardware continuam dependências opcionais externas. A origem de projetos de exemplo deve ser a lista rastreada no Git, não `bin/` que pode conter resíduos locais.

## 🎬 Comunidades & Referências

### VJ & Live Cinema

| Comunidade | Descrição | Link |
|-----------|-----------|------|
| **Vjforum** | Fórum ativo de VJs ao redor do mundo | https://www.vjforum.net |
| **WeLoveLivePerformance** | Comunidade de artistas de live visual | https://www.welpav.org |
| **Derivative TouchDesigner Forum** | Fórum oficial de TouchDesigner (referência) | https://forum.derivative.ca |
| **Resolume Community** | Comunidade Resolume (benchmark) | https://forum.resolume.com |
| **OpenFrameworks** | Framework open-source para arte generativa | https://openframeworks.cc |
| **Processing** | Linguagem para arte generativa | https://processing.org |
| **p5.js** | Versão JavaScript de Processing | https://p5js.org |
| **Vimeo Creative Coding** | Tutoriais e referências | https://vimeo.com/creativecoding |

### Videoarte & Videodança

| Comunidade | Descrição | Link |
|-----------|-----------|------|
| **Ars Electronica** | Festival internacional de arte e tecnologia | https://ars.electronica.art |
| **ISEA International** | Simpósio internacional de arte eletrônica | https://isea-international.org |
| **Rhizome** | Rede de preservação de arte digital | https://rhizome.org |
| **Variable Media Initiative** | Documentação de arte baseada em software | https://www.variablemedia.net |
| **LGRU (Live Generators Rewire Unlimited)** | Comunidade live visual generators | https://lgru.bandcamp.com |

### Hardware & Dispositivos

| Dispositivo | Uso | Referência |
|------------|-----|-----------|
| **Wacom Pen Displays** | Controle tátil em tempo real | https://www.wacom.com |
| **Behringer MIDI Controllers** | MIDI acessível | https://www.behringer.com |
| **RME Audio Interfaces** | Áudio profissional low-latency | https://www.rme-audio.de |
| **ETC Eos Lighting Console** | Iluminação profissional (referência) | https://www.etcconnect.com |
| **BeamNG VR Tracking** | Tracking corporal em tempo real | https://beamng.com |
| **Intel RealSense** | Câmeras RGBD profissionais | https://www.intelrealsense.com |

---

## 🛠️ Software Referência

### VJ & Live Visual

| Software | Licença | Plataforma | Notas |
|----------|---------|-----------|-------|
| **Resolume Avenue** | Comercial | Windows/Mac | Benchmark profissional, quad warping, MIDI |
| **TouchDesigner** | Freemium | Windows/Mac | Procedural, shader-first, complex workflows |
| **MadMapper** | Comercial | Windows/Mac | Especializado em projection mapping |
| **Notch** | Comercial | Windows | Real-time graphics, procedural, 3D |
| **vvvv** | Freeware | Windows | Programação visual, node-based |
| **ELo** | Freeware | Windows | Live visual mixing, open-source |
| **VDMX** | Comercial | Mac | Controle audiovisual, interativo |
| **Millumin** | Comercial | Mac | Projection mapping + timeline |

### Shader & Generativa

| Software | Linguagem | Uso |
|----------|-----------|-----|
| **Shader Toy** | GLSL | Referência shaders, prototipagem | https://www.shadertoy.com |
| **ISF (Interactive Shader Format)** | GLSL | Padrão aberto de shader | https://isf.video |
| **OpenFrameworks** | C++ | Arte generativa avançada | https://openframeworks.cc |
| **Processing** | Java/Python | Prototipagem rápida | https://processing.org |
| **Blender Shader Editor** | Python/GLSL | 3D + shaders | https://www.blender.org |

### Timeline & Automation

| Software | Propósito | Referência |
|----------|-----------|-----------|
| **Ableton Live** | Música + sincronização | https://www.ableton.com |
| **Nuke** | Composição profissional | https://www.foundry.com/products/nuke |
| **DaVinci Resolve** | Edição + grading | https://www.blackmagicdesign.com |
| **Reaper** | DAW profissional | https://www.reaper.fm |

---

## 🔧 Workflow VJ Profissional

### Preparação de Sessão

1. **Captura de Mídia**
   - Câmeras HD/4K de alta velocidade
   - Webcams para interação ao vivo
   - Loops pre-produzidos

2. **Processamento**
   - ColorCorrection (DaVinci)
   - Compressionamento (H.264, ProRes)
   - Sincronização BPM com Ableton

3. **Organização**
   - Banco de mídia (cenas, presets)
   - Nomeação clara (BPM, duração, tema)
   - Backups separados

### Execução em Tempo Real

1. **Hardware Setup**
   - Testbed: 2 monitores + projetor
   - MIDI controller à mão
   - Áudio sincronizado com Ableton

2. **Monitoragem**
   - FPS constant (60±)
   - Latência MIDI < 20ms
   - Hot-swap de cenas em < 100ms

3. **Performance**
   - Transições suaves (crossfade, fade-to-black)
   - Reação a áudio em tempo real
   - Interação com performer/músico

### Pós-Produção

1. **Captura**
   - NDI / Spout para gravação
   - Multi-cam sync

2. **Documentação**
   - Setlist com timings
   - Notes técnicas
   - Video referência

---

## 📚 Referências Técnicas

### OpenGL & Renderização

| Recurso | Descrição |
|---------|-----------|
| **OpenGL 4.5 Spec** | https://www.khronos.org/opengl/specs/gl/glspec45.core.pdf |
| **Learn OpenGL** | Tutorial completo com exemplos | https://learnopengl.com |
| **Shadertoy** | Referência de shaders | https://www.shadertoy.com |
| **ISF Spec** | Padrão aberto de shader | https://github.com/Vidvox/ISF-Spec |

### .NET & WPF

| Recurso | Descrição |
|---------|-----------|
| **.NET 9 Docs** | https://learn.microsoft.com/en-us/dotnet/core/whats-new/dotnet-9 |
| **WPF Documentation** | https://learn.microsoft.com/en-us/dotnet/desktop/wpf/ |
| **SharpGL** | https://github.com/dwmkerr/sharpgl |
| **.NET Performance** | https://learn.microsoft.com/en-us/dotnet/fundamentals/networking/performance |

### Áudio & FFT

| Recurso | Descrição |
|---------|-----------|
| **NAudio .NET** | https://github.com/naudio/NAudio |
| **NAudio WasapiPlayer / MMDeviceEnumerator** | Shared-mode WASAPI render: enumera endpoints por FriendlyName/ID e resample automático para a taxa nativa do device — escolhido para o MONITOR OUT (schema v15) no lugar de waveOut P/Invoke manual. https://github.com/naudio/NAudio/blob/master/Docs/Wasapi.md |
| **NAudio WaveOut (winmm)** | Backend MME legado estável para devices que o WASAPI não expõe bem; `WaveOut.DeviceCount`/`GetCapabilities` enumeram por índice (ids `mme:{i}`). https://naudio.github.io/NAudio/api/NAudio.Wave.WaveOut.html |
| **NAudio WasapiRecorder (NAudio.Wasapi 3.3)** | Backend de **captura** WASAPI shared-mode escolhido para `audio.input_driver=wasapi` (schema v28): `WasapiRecorderBuilder.WithDevice(mmDevice).WithEventSync().Build()` entrega o formato nativo do endpoint (sem resample MME); `DataAvailable` é `CaptureDataAvailableHandler(ReadOnlySpan<byte> buffer, AudioClientBufferFlags flags, long devicePosition, long qpcPosition)` — buffer em `ReadOnlySpan`, sem `WaveInEventArgs`. `WasapiCapture` legado está CS0618 no 3.3 — não usar. API confirmada por reflexão sobre `NAudio.Wasapi.dll` 3.3.0 + docs XML do pacote. |
| **NAudio.Asio 3.3.0** | Pacote oficial NAudio 3 p/ drivers ASIO (`AsioOut`/`AsioDevice`, `IWavePlayer`); `GetDriverNames()` lista drivers instalados. Usado no backend `asio` do MONITOR OUT (schema v20). https://www.nuget.org/packages/NAudio.Asio/ + https://naudio.github.io/NAudio/docs/AsioPlayback.html |
| **loopMIDI / LoopBe1 / loopBEMon** | Cabos MIDI virtuais Windows. Achado de validação: porta enumera ≠ porta roteia — LoopBe1 precisa do app rodando; `Live TD` e loopMIDI funcionam como loopback imediato. Útil p/ Vital/Ableton/TouchDesigner. |
| **RBJ Audio EQ Cookbook** | Biquads low-shelf/peaking/high-shelf com coeficientes fechados (gain em dB) — base do EQ LOW/MID/HI da saída monitorada. https://www.w3.org/TR/webaudio/#BiquadFilterNode |
| **ManagedBass** | https://github.com/ManagedBass/ManagedBass |
| **WebAudio API Spec** | https://www.w3.org/TR/webaudio/ |

### MIDI

| Recurso | Descrição |
|---------|-----------|
| **MIDI Association** | https://www.midi.org |
| **C# MIDI Libraries** | Managed.Midi, Sanford.Multimedia.Midi |
| **MIDI Monitor** | Ferramenta de debug | https://github.com/gbevin/SendMIDI |

---

## 🎓 Tutoriais & Cursos

| Plataforma | Curso | Link |
|-----------|--------|------|
| **Skillshare** | Live Visual Performance | https://www.skillshare.com |
| **Udemy** | TouchDesigner Fundamentals | https://www.udemy.com |
| **Coursera** | Creative Coding | https://www.coursera.org |
| **YouTube** | VJ Tutorials (Resolume, TouchDesigner) | https://www.youtube.com |

---

## 🎨 Inspiração & Showcases

| Artista/Coletivo | Descrição |
|------------------|-----------|
| **Daito Manabe** | Live cinema + interactive art | https://www.daito.ws |
| **Ryoji Ikeda** | Data + light performances | https://www.ryojiikeda.com |
| **Universal Everything** | Motion + generative design | https://universaleverything.com |
| **Memo Akten** | AI + visual art | https://memo.tv |
| **Algoriddim** | Real-time graphics + music | https://www.algoriddim.com |
| **Arca** | Performance audiovisual experimental | https://www.arca.bio |

---

## 🏢 Estúdios & Eventos

### Eventos Principais

| Evento | Período | Descrição |
|--------|---------|-----------|
| **ISEA** | Anual | Simpósio internacional arte eletrônica |
| **Ars Electronica** | Anual (setembro) | Festival interdisciplinar em Linz |
| **Big Bang | Anual (junho) | Festival audiovisual em Montreal |
| **CTM Festival** | Anual (janeiro) | Festival media arts em Berlim |
| **offf Festival** | Anual (maio) | Festival de comunicação digital em Barcelona |

### Estúdios de Referência

- **Kling & Bang** (Islândia) — Estúdio de arte imersiva
- **Fabrica** (Itália) — Centro de criatividade Benetton
- **MIT Media Lab** (USA) — Pesquisa media interativa
- **ZKM** (Alemanha) — Centro de arte e mídia
- **LABoral** (Espanha) — Centro de arte contemporâneo

---

## 📋 Workflow Recomendado para Vj_S0le_0

### Preparação

1. **Mídia**
   - Câmera: 1920x1080@60fps ou 4K@30fps
   - Formato: H.264 MP4 ou ProRes (render GPU)
   - Duração: loops de 30s–5m

2. **Áudio**
   - DAW: Ableton Live ou Reaper
   - Formato: WAV 44.1kHz or 48kHz, estéreo
   - Tempo: BPM fixo para sincronização

3. **Projeto**
   - Organizar em cenas (15–20 por sessão)
   - Presets por BPM/mood
   - Backup local + nuvem

### Execução

1. **Setup**
   - Teste de FPS: 60±2 por 1 minuto
   - Latência MIDI: < 20ms
   - Sincronização áudio: verificada

2. **Performance**
   - Manter FPS constante
   - Transições suaves (100ms max)
   - Responder a áudio/MIDI em tempo real

3. **Monitoramento**
   - Log de erros
   - FPS graph
   - Temperatura GPU

---

## 🔎 Varredura de referências — 2026-12-04

Levantamento em GitHub e comunidades para a Fase 5 (cenas/presets/transições).

### Projetos open-source (arquitetura de referência)

| Projeto | Stack | O que observar | Link |
|---------|-------|----------------|------|
| **awesome-vjing** | Lista curada | Catálogo de ferramentas/comunidades | https://github.com/LimeLimeW/awesome-vjing |
| **openvj** | Rust | Grid de clipes, camadas + blend modes, shaders em GPU | https://github.com/openwave-studio/openvj |
| **VJ-LINK** | — | Controle por mesa de luz: Art-Net, sACN, MIDI, OSC | https://github.com/skyplayser/VJ-LINK |
| **modV** | Electron/WebGL | App modular com plugins e camadas | https://github.com/vcync/modV |
| **hedron** | Three.js | Camadas e cenas 3D em tempo real + MIDI | https://github.com/nudibranchrecords/hedron |
| **astral-visuals** | Processing | Reatividade a áudio/MIDI | https://github.com/matejsemancik/astral-visuals |
| **virtual-vj** | Web | Slots de loop, strobe por BPM, MIDI Learn, keystone | https://github.com/manoelpiovesan/virtual-vj |
| **acid-app / vj-p5-live / P5LIVE / avio** | Web/JS | Live coding e bridges de entrada | ver VJ UNION |

### Comunidades

- **VJ UNION** — artigos, lista de softwares e fórum: https://vjun.io (lista: https://vjun.io/page/vj_software)
- Tópico GitHub `vj`: https://github.com/topics/vj

### Notas para o Vj_S0le_0 (Fase 5)

- Padrão comum: cena = container de camadas; camada = fonte + opacidade/blend; preset = snapshot de estado; banco = índice de mídia.
- openvj/VJ-LINK reforçam a separação entre mixagem visual e controle externo (MIDI/OSC/Art-Net).
- Transições: fade-to-black simples é o mínimo; crossfade exige compor duas cenas (FBOs) — implementado em 0.5.1.

### Segunda varredura — 2026-12-04 (preparação da Fase 6: projection mapping)

| Referência | Tipo | O que observar | Link |
|-----------|------|----------------|------|
| **ofxPiMapper** | openFrameworks addon | Superfícies (quads/mesh), corner pin, mapeamento para Raspberry Pi | https://github.com/kr15h/ofxPiMapper |
| **ProCamToolkit / Mapamok** | openFrameworks | Calibração projetor-câmera assistida por visão | https://github.com/YCAMInterlab/ProCamToolkit |
| **projection-mapping-workshop** | openFrameworks + visão | Material de workshop com camera vision aplicada a mapping | https://github.com/quilime/projection-mapping-workshop |
| **projection-mapper** | Projeto pequeno | Mapping de superfície única + modo festa (prompts → animações) | https://github.com/krolikjeff-hash/projection-mapper |
| **Ghost Arcade (Community)** | App free (2026) | Quad warp, mesh warp e slicing multi-saída na versão gratuita | https://openfutureworld.org/free-projection-mapping-software/ |
| **Doing Projection Mapping (FH Potsdam)** | Guia | Workflows de mapeamento (vídeo, imagem, efeitos) e comparativo de ferramentas | https://fh-potsdam.github.io/doing-projection-mapping/workflows/ |
| **VJ UNION — lista Top-30 (2025)** | Comunidade | Lista de softwares de video mapping para benchmarking | https://www.facebook.com/groups/vjunionglobal/posts/28574281472218721/ |

**Notas para o Vj_S0le_0 (Fase 6):**
- MVP: 4-point corner pin (homografia quad→retângulo) + máscaras + até 8 superfícies persistidas no JSON; mesh warp fica para depois.
- Homografia pode rodar em shader (GLSL 1.20, mesma base do NV12) por superfície; editor em overlay WPF com render não bloqueado.
- Calibração assistida por câmera (ProCamToolkit/Mapamok) é referência forte, mas fora do MVP.
- ofxPiMapper e Ghost Arcade dão o vocabulário de UX (superfícies numeradas, mapear teclas, slicing).

### Terceira varredura — 2026-12-04 (Fase 7: MIDI)

| Referência | Tipo | O que observar | Link |
|-----------|------|----------------|------|
| **Windows MIDI Services** | API oficial Microsoft | API de próxima geração (MIDI 1.0/CI/2.0) com compatibilidade WinMM; requer Windows 11 25H2+; caminho de migração futura | https://github.com/microsoft/MIDI |
| **PadForge MIDI Runtime** | C#/.NET | Runtime de MIDI para Windows 11 (chega no update 25H2); referência de empacotamento | https://github.com/hifihedgehog/PadForge-MIDI-Runtime |
| **openVJ (openwave-studio)** | Rust, open source | Ouve todos os MIDI inputs, detecta controlador plugado em runtime; UX de learn | https://github.com/openwave-studio/openvj |
| **Varda** | C++/Linux-Mac-Win | Roteamento broadcast-style; como MIDI entra no modelo de camadas/saídas | https://github.com/im-knots/varda |
| **Ghost Arcade (community)** | Svelte/Three.js/Electron, AGPL-3.0 | Mapping + shaders + MIDI control no mesmo app; vocabulário de UX | https://github.com/riskcapital/ghost-arcade-community |
| **VJ-LINK** | Open source (EPL-2.0) | MIDI + Art-Net/sACN/OSC juntos; ponte entre mesa de luz e visuals | https://github.com/skyplayser/VJ-LINK |

**Notas para o Vj_S0le_0 (Fase 7):**
- MVP com winmm direto (P/Invoke) foi suficiente para in/out short messages, learn e hot-plug por poll; sem dependência externa.
- Windows MIDI Services é a evolução natural (MIDI 2.0/CI, descoberta de dispositivos), mas exige Windows 11 atualizado — fica no backlog quando o host alvo suportar.
- Padrão de UX observado (openVJ, Ghost Arcade): learn por "toque o controle", mapeamentos persistidos junto do projeto e feedback visual do dispositivo — já adotado (`L`, `Ctrl+1..8`, HUD).

### Quarta varredura — 2026-12-04 (MIDI: APC40, APC Key 25 e comunidades)

#### Protocolo oficial e hardware

| Referência | Tipo | O que observar | Link |
|-----------|------|----------------|------|
| **Akai APC40 — Communications Protocol (mk1)** | PDF oficial (2009) | Faders CC7 nos canais 1–8; master CC14; crossfader CC15; knobs de dispositivo CC16–23; cue CC47; knobs de track CC48–55; clip launch notes 53–57 por canal; cena notes 82–86 | https://cdn.inmusicbrands.com/akai/apc40/APC40_Communications_Protocol_rev_1.pdf_1db97c1fdba23bacf47df0f9bf64e913.pdf |
| **Akai APC40 mkII — Communications Protocol v1.2** | PDF oficial | Mesmo vocabulário no mkII (5x8 pads RGB, 9 faders, 16 knobs); LED por note-on/velocity | https://cdn.inmusicbrands.com/akai/attachments/apc40II/APC40Mk2_Communications_Protocol_v1.2.pdf |
| **Akai APC Key 25 mk2 — Communication Protocol** | PDF oficial | Pads/teclas por note-on/velocity; grid notes 0–39, laterais 64–71, cena 82–86; mk1 não tem tabela oficial | https://cdn.inmusicbrands.com/akai/attachments/APC%20Key%2025%20mk2%20-%20Communication%20Protocol%20-%20v1.0.pdf |
| **Akai APC Key 25 mk2 — User Guide** | PDF oficial | Setup de ports 1/2 no Live; contexto de uso do controlador | https://cdn.inmusicbrands.com/akai/apc-key-25-mkii/APC%20Key%2025%20mk2%20-%20User%20Guide%20-%20v1.2.pdf |
| **QLC+ — input profile Akai-APC40.qxi** | Perfil comunitário (Apache-2.0) | Fonte original dos números do mk1; todos marcados como não verificados pelo upstream, mas batem com o log do APC40 real | https://github.com/mcallegari/qlcplus/blob/6ed78ed0a697aaa48b1428271e004b22327e5be3/resources/inputprofiles/Akai-APC40.qxi |
| **open-audiovisual — perfil APC40** | JSON Apache-2.0 (importa QLC+) | Tabela máquina-legível por controle e canal; útil para conferir CCs sem abrir o PDF | https://openaudiovisual.com/controllers/akai-apc40/ |

#### Comunidades, fóruns e mapeamentos

| Referência | Tipo | O que observar | Link |
|-----------|------|----------------|------|
| **BeepStreet — APC Key 25 MIDI mapping** | Fórum | Confirma notes 0–39 (grade), 64–71 (laterais), 82–86 (cena) no mk1 e LED por velocity; relato de feedback por canal | https://forum.beepstreet.com/discussion/3811/apc-key-25-midi-mapping |
| **Ardour Discourse — APC Key 25 mk2 binding map** | Fórum | Bindings comunitários da grade 5x8 e botões laterais | https://discourse.ardour.org/t/midi-binding-map-for-akai-apc-key-25-mk2/111052 |
| **DJTechTools — APC40 MIDI layout** | Fórum (2009) | Layout comunitário do mk1; bate com o perfil QLC+ e com o CC7 observado no APC40 físico | https://forum.djtechtools.com/t/akai-apc40-midi-layout/4287 |
| **VJ UNION — MIDI** | Comunidade | Coletânea de conteúdo MIDI para VJs (artigos, tutoriais, discussões) | https://vjun.io/t/midi |
| **VJ UNION — mapping no Resolume com Akai MIDIMIX** | Tutorial em vídeo | Prática de learn ao vivo, um controle = um alvo, organização de presets | https://vjun.io/zsabbir/midi-mapping-in-dept-tutorial-resolume-with-akai-midimix-vj-tips-resolume-3ig8 |
| **TouchDesigner — APC40 mkII mapping** | Projeto open source | Como um app visual expõe clip grid/knobs; vocabulário de learn | https://github.com/NiDerLander/TouchDesigner-AKAI_APC_40_MKii |
| **Mixxx — APC40 controller mapping** | XML + JS | Semântica dos controles e feedback de LED; referência de script | https://github.com/paulusr/Mixxx-APC40-Controller |
| **Ableton — APC40 mkII control scripts (portes)** | Python | Como o Live usa o mkII por padrão; referência de comportamento esperado | https://github.com/xnamahx/APC40_MkIIx |

#### Bibliotecas e APIs

| Referência | Tipo | O que observar | Link |
|-----------|------|----------------|------|
| **DryWetMIDI** | Biblioteca .NET (MIT) | SMF, dispositivos, agendamento; alternativa gerenciada se o P/Invoke winmm crescer | https://github.com/melanchall/drywetmidi |
| **Windows MIDI Services** | API Microsoft (open source) | MIDI 2.0/CI e descoberta de dispositivos; exige Windows 11 25H2+ (o host atual atende) | https://github.com/microsoft/MIDI |

**Notas para o Vj_S0le_0 (Fase 7):**
- O vocabulário do HUD (`fader N`, `master fader`, `crossfader`, `knob dispositivo N`, `knob track N`) veio da necessidade real do artista (o hardware não mostra nomes) e os números batem com o protocolo oficial e o perfil QLC+.
- APC40 físico: `cc:7 ch0` (fader 1) aplicando opacidade está provado; pads/clip (notes 53–57) e cenas (82–86) ainda não foram exercitados; `scene.switch` por CC só aplica com valor ≥64.
- APC Key 25: usa notas (não CC) na grade; a unidade do artista está registrada no Windows mas ausente do winmm — teste pendente com `--midi-in "APC Key 25"`.
- winmm continua suficiente para short messages + poll de 2s; DryWetMIDI e Windows MIDI Services ficam como backlog, sem virar dependência agora.
- "Um controle = um alvo" (learn substitui a mesma tripla controle/número/canal) segue a prática de Resolume/Ableton e cabe no schema v4 sem mudança.

---

## 🎹 Webcam Piano (Fase 8)

Referência direta do **Modo Piano**: a obra e o código de Memo Akten, aplicados como algoritmo (não como dependência).

| Referência | Tipo | O que observar | Link |
|-----------|------|----------------|------|
| **Webcam Piano — série em 3 partes (Patreon)** | Tutorial pago (Parte 1 tem preview público) | Parte 1: detecção de movimento por frame differencing; Parte 2: MIDI com TouchDesigner + Ableton Live; Parte 3: POPs, Python, GLSL e Ableton. O fetch retorna 403; títulos/trechos públicos foram usados | https://www.patreon.com/memoakten/posts/webcam-piano-1-137574278 |
| **p5-Webcam-Piano-1.5** | Código Processing, **GPL-3.0** | Fonte pública do algoritmo: `vidMult=0.3125`, 15 fps, blur, cinza = média RGB, grid 8x6, decay 0,5, threshold efetivo ~0,02, velocity `movement*20`, 7 escalas, OSC `/msa/note` para Osculator/Max/Pd | https://github.com/memoakten/p5-Webcam-Piano-1.5 |
| **Memo Akten — projeto Webcam Piano (2010, openFrameworks)** | Página de projeto/portfólio | Versão original em openFrameworks: movimento vira música convencional e a gestualidade troca modos/escalas | https://memo.tv/projects/2010/webcam-piano/ |
| **Webcam Piano in Touchdesigner — downloads (Patreon, 2025-11)** | Pós pago (`.toe` bloqueado sem assinatura em 2026-12-08) | Série pública em 5 partes: frame differencing → POPs → MIDI/Python/GLSL → escalas/velocidades com Ableton Live. Decisão aplicada: overlay do piano desenha a imagem analisada da câmera **no mesmo retângulo dos pads** (princípio do p5 1.5: imagem e pads compartilham a mesma transformada), eliminando o desalinhamento da grade flutuante; saída pelo loopMIDI/Live TD já existente no `MidiModule` | https://www.patreon.com/memoakten/posts/downloads-for-in-144232191 |
| **daniel-maxwell/Air-Piano + roxanne007/Webcam-Piano (GitHub)** | Clones p5.js do Webcam Piano | Padrão da comunidade: grade sobre o feed da câmera **e slider de threshold ajustado ao vivo** ("set the movement detection threshold to suit your camera and environment") — aplicado como slider `PIANO SENS` no inspetor; limiar fixo invisível foi a causa de "nenhuma nota dispara" em câmera real | https://github.com/daniel-maxwell/Air-Piano |
| **SeanTKeegan/OpenCVPiano (GitHub)** | OpenCV + frame differencing | Reforça: fundo parado e pessoa centrada; a tecla mais ativa acima do threshold dispara. Nosso limiar efetivo (0,02) é o mesmo do p5 (0,2×0,1) — com slider, o operador compensa luz/câmera | https://github.com/SeanTKeegan/OpenCVPiano |
| **microsoft/MIDI issues #835/#1275 + loopMIDI multi-client (Tobias Erichsen)** | Comunidade Windows MIDI | Porta virtual adicionada/enumerada pode não ativar conforme ordem de abertura; loopMIDI moderno é multi-client (até 8 apps). Aplicado: o Vj_S0le_0 abre **só a saída** "Live TD" (nunca segura a entrada do mesmo cabo) e o synth (Vital) é o único dono da escuta; fallback de saída no `MidiModule` se a porta preferida falhar | https://github.com/microsoft/MIDI/issues/835 |

**Notas para o Vj_S0le_0 (Fase 8):**
- O app já tinha as duas pontas (webcam BGRA do `WebcamMediaSource` e saída `SendNoteOn/Off` do `MidiModule`), então o Osculator/Max do tutorial foi substituído pela saída MIDI interna.
- Fidelidade mantida: análise em 160x120 (≈ a redução do original), tick de 15 Hz, cinza pela média RGB, blur 3x3, frame differencing com normalização por área, decay por tick, nota = root + oitava*12 + intervalo e 7 escalas.
- Desvios deliberados: **all-notes-off** ao desligar/shutdown (o original não resolve nota presa), canal MIDI configurável, persistência em schema v5 e overlay GL dos pads.
- O tutorial não sintetiza som: ele emite OSC e delega o timbre. Aqui o timbre continua sendo escolhido no sintetizador/DAW externo — o gate físico da Fase 8 é camera real + synth.

---

## 🎚️ Áudio Reativo (Fase 9)

Captura e análise implementadas sem dependência nova; estas referências guiaram o interop, a FFT e os onsets.

| Referência | Tipo | O que observar | Link |
|-----------|------|----------------|------|
| **waveInOpen / waveInAddBuffer (Win32)** | API oficial | Ciclo prepare→add→start→reset→unprepare; `CALLBACK_FUNCTION` e a regra de não re-adicionar buffer durante o reset | https://learn.microsoft.com/en-us/windows/win32/api/mmeapi/nf-mmeapi-waveinopen |
| **NAudio** | Biblioteca .NET, MIT | Referência de captura winmm/WASAPI e de análise (não foi adicionada como dependência) | https://github.com/naudio/NAudio |
| **The Scientist and Engineer's Guide — Cap. 12 (FFT)** | Livro online | Radix-2, bit-reversal e janela (Hann) usados em `AudioModule` | https://www.dspguide.com/ch12.htm |
| **librosa — onset_strength** | Docs, BSD | Spectral flux como base para onset; limiar adaptativo e cooldown adotados | https://librosa.org/doc/latest/generated/librosa.onset.onset_strength.html |
| **VB-Audio Virtual Cable** | Driver gratuito (doação) | Loopback virtual para reagir ao player sem microfone (fluxo de show) | https://vb-audio.com/Cable/ |

**Notas para o Vj_S0le_0 (Fase 9):**
- A FFT e o detector são próprios (sem NuGet): 2048 pontos Hann, 1024 bins, bandas fixas low 20–250 / mid 250–2000 / high 2000–8000 Hz.
- O BPM usa a mediana dos últimos 8 intervalos entre onsets (janela de 100–2000 ms), não um autocorrelograma — suficiente para o smoke sintético e para o uso ao vivo inicial.
- O gate físico é música real entrando pela interface; `--list-audio` mapeia as entradas e `--audio-in <indice|trecho>` escolhe a usada.

---

## 🎚️➜🎛️ Reatividade simbólica (symmetry/scale/speed) — `[IA-minimax]` 2026-12-14

Além do contrato `u_audio_low/mid/high/level/peak/centroid/rms/onset/beat` (Fase 9), os 6 shaders da `ShaderLibrary/` agora consomem um par **simbólico** de uniforms: `u_audio_symmetry` (Low), `u_audio_scale` (Mid), `u_audio_speed` (High). O mapeamento banda→efeito é convenção universal em software VJ — referência abaixo.

| Referência | Tipo | O que observar | Link |
|-----------|------|----------------|------|
| **Resolume — Audio reactivity** | Docs | "Reactivity" e a divisão low/mid/high; bass/mid/treble mapeados em parâmetros visuais (size/speed/rotation) | https://resolume.com/support/manual/en/audio-reactivity |
| **VDMX — Audio analysis FFT** | Docs | FFT por bandas, cada banda "ligada" a um parâmetro via "Audio Bind" | https://vidvox.net/wiki/index.php?title=Audio_analysis_FFT |
| **Magic Music Visuals — Audio FFT** | Docs | Mesmo padrão: low/mid/high por slider; visual users aprendem a banda pelo efeito | https://magicmusicvisuals.com/forum/viewtopic.php?t=5678 |
| **ISF — Audio input (isf-audio)** | Spec | Audio reactive em ISF; bandas FFT expostas como `audioFreq`/`audioWave`/`fft` | https://www.interactiveshaderformat.com/sponsors |
| **hydra — FFT analysis** | Docs | `a.setBins(n)`, `a.fft[0..n-1]`; o split low/mid/high virou idiomático na cena | https://hydra.ojack.xyz/docs/docs/learning/sequencing/ |
| **TouchDesigner — Audio Analysis CHOP** | Docs | `FFT` por bandas (LowBand/MidBand/HighBand); export para constantes em GLSL | https://docs.derivative.ca/index.php?title=Analysis_CHOP |
| **ISF docs — Reactive contracts** | Spec | Como shaders declaram `uniform float` e leem reatividade externa | https://www.interactiveshaderformat.com/programmers |

**Notas para o Vj_S0le_0 (extensão 2026-12-14):**
- **Mapeamento v2 (2026-12-14)**: Low → symmetry, **High → scale** (era MID), **Mid → speed** (era HIGH). O pedido do usuário foi "Low/Sym e High/Scale mais marcados" — então Low e High passam por boost perceptual `pow(x,0.6)*1.5` (clamp 1) enquanto Mid fica linear. Guitarra (body grave + pluck agudo) acende `u_audio_symmetry` no corpo e `u_audio_scale` no ataque.
- Implementação em `Vj_S0le_0.Audio.AudioReactiveUniforms.Compute` (helper estático, testável); mesma fórmula nas duas pass de render (`DrawShader` para shader ativo + `SetGenerativeUniforms` para a pass generativa). Chão de 0.15 quando o áudio está ausente — shader não congela em silêncio mas silêncio ainda é distinto de um grave quieto.
- A leitura perceptual continua válida: **baixo é "peso" (gravita em torno de eixos), agudo é "ritmo" (define cadência e densidade), médio é "corpo"** (define escala/rotação). O que mudou é o mapeamento High→scale (agora o agudo controla densidade/frequência espacial, não mais velocidade de rotação).
- Aplicação nos 6 shaders sem exceção (plasma/audio-rings/blob-field/video-datamosh/video-pointcloud/isf-gradient): cada shader consome os 3 uniforms de forma idiomática (lista exata em `DECISIONS.md`). Teste `ShaderUniformContractTests` garante que um shader novo sem a contract falhe o build em vez de ficar visualmente inerte.

---

## 🎚️➜🎛️➜🌀 Reatividade profunda — domain warp + onset burst + Andino (`[IA-minimax]` 2026-12-14)

Estende o contract anterior com 3 novos uniforms (burst/amp/hue + log bands por oitava) e reescreve todos os shaders para usar **domain warping multi-oitava** (técnica padrão em ISF/Shaders profissionais). Adiciona também 3 shaders andinos/fractais (chakana, nasca-zigzag, fractal-warp) — estética psicodélica andina alinhada com o modo `precolombian` já existente.

| Referência | Tipo | O que observar | Link |
|-----------|------|----------------|------|
| **ISF Lacquer (erewhon)** | Shader ISF de referência | "kaleidoscope fold + multi-octave domain warp + per-RGB dispersion" — exatamente o padrão aplicado | https://editor.isf.video/shaders/6af0ee5b152f5b001a7a1a80 |
| **Organic Orb Ray Marching (Om)** | ISF | "fog-lit fractal organisms with sine-warped folds, branchiness, subsurface glow, full camera control and warp-offset knob for audio reactivity" — domain warp aninhado | https://editor.isf.video/shaders/68553c335d14de001ac79585 |
| **Audioreaktiv Tunnel (ReadyMedia)** | ISF | "3D wormhole-tunnel med organisk, flytende innsug [...] turbulent domain-warped kantstruktur" — domain warp + radiação | https://editor.isf.video/shaders/69aa023ad1b29b00191612e4 |
| **shader-fractals (pedrotrschneider)** | Repo GLSL | Mandelbrot, Julia, Sierpinski, Koch — referência de fractal shading | https://github.com/pedrotrschneider/shader-fractals |
| **Introducing Animation Fractal (midirus.com)** | Blog | IFS e SDF ray marching para GLSL Shadertoy — base teórica do pattern fractal | https://midirus.com/blog/introducing-animation-fractal.html |
| **InfiniBlend (GregP-Navdna)** | Repo | FBM noise layers, Voronoi, Julia fractals, Menger sponge — multi-algoritmo generativo | https://github.com/GregP-Navdna/InfiniBlend |
| **Andean chakana iconography** | Cultural | Cruz escalonada andina — geometria sagrada (3 níveis, 4 braços, quadrado central). Chakana.fs reproduz a estrutura como SDF | https://en.wikipedia.org/wiki/Chakana |
| **Nasca geoglyphs (spirals, zigzags)** | Cultural | Padrões geométricos em espiral/zigue-zague que inspiraram nasca-zigzag.fs | https://en.wikipedia.org/wiki/Nazca_Lines |
| **Hydra — `osc(thresh)` e FFT** | Docs VJ | Onset detection via thresholding (referência para o "burst" em `u_audio_burst`) | https://hydra.ojack.xyz/docs/docs/learning/audio/ |

**Notas para o Vj_S0le_0 (extensão 2026-12-14):**
- **Por que domain warping multi-oitava**: shaders "chapados" (1 só nível de sin/cos) parecem estáticos mesmo com reatividade. Domain warp iterativo (shader de 2 ou 3 níveis de deslocamento) é o que dá a "textura fractal" e Andean visual. Técnica padrão em ISF profissional.
- **`u_audio_burst` = onset × amp**: combina o pulso de onset (já decaía ~9/s no AudioModule) com a amplitude atual. Curva `onset × (0.4 + 0.6*amp)` mantém kick forte em set cheio, kick mais sutil em volume baixo.
- **`u_audio_bands[12]` em log-spacing 30 Hz..20 kHz**: cobre todo o espectro musical com resolução constante por oitava. Guitarra (E2=82Hz, A2=110Hz) ilumina bands 1-3; voz (300-3000Hz) ilumina bands 5-8; prato (8kHz+) ilumina bands 9-11.
- **`u_audio_hue`**: spectral centroid já é 0..1 (AudioModule normaliza por nyquist). Shaders rotacionam vec3(cos(h+0/2.1/4.2)) para trocar a paleta pelo timbre da fonte.
- **3 novos shaders (andinos/fractais)**: chakana = cruz escalonada (SDF, 3 níveis); nasca-zigzag = padrões polares em zigue-zague; fractal-warp = 3 níveis de domain warp com seed espectral.
- **Contract test atualizado**: `ShaderUniformContractTests` agora exige os 6 uniforms (`symmetry/scale/speed/burst/amp/hue`) em todos os 9 shaders — invariante do build.

---

## 🎛️ Shaders GLSL/ISF (Fase 10)

Biblioteca e compilação próprias; estas referências fixaram o contrato de uniformes e o subconjunto ISF aceito.

| Referência | Tipo | O que observar | Link |
|-----------|------|----------------|------|
| **ISF Spec (Vidvox)** | Especificação | Header JSON, `TIME`/`RENDERSIZE`, tipos de input e semântica de Generator/Filter | https://github.com/Vidvox/ISF-Spec |
| **ISF (isf.video)** | Site oficial | Catálogo de shaders e convenções de autoria | https://isf.video |
| **fand/veda** | Código aberto (TypeScript/WebGL) | Edição ao vivo de fragment shaders para VJ; referência de fluxo (Fase 10) | https://github.com/fand/veda |
| **Shadertoy** | Comunidade GLSL | Ideias de shaders; atenção: Shadertoy usa GLSL ES e uniforms próprios, o código precisa ser adaptado ao contrato `u_*`/1.20 | https://www.shadertoy.com |
| **The Book of Shaders** | Livro online | Fundamentos de fract/sin/uv para os geradores de exemplo | https://thebookofshaders.com |

**Notas para o Vj_S0le_0 (Fase 10):**
- Arquivos comuns usam o contrato `u_time`, `u_resolution`, `u_alpha` e `u_audio_low/mid/high`; ISF recebe `TIME`, `RENDERSIZE`, `DATE`, `PASSINDEX` e inputs escalares.
- Só `CATEGORY: Generator` é aceito nesta fase; filtros com imagem/áudio ficam para quando houver cadeia de texturas de entrada.
- O gate físico é um shader de autoria aprovado em projetor/saída real; o smoke usa cores sólidas apenas para provar compilação, blend e sonda de pixel.

---

## 🧰 Toolchain Microsoft (MSVC) e suporte

O Vj_S0le_0 hoje é 100% gerenciado (.NET 9/WPF), então **não redistribui MSVC**. Estas referências entram no radar quando houver dependência nativa (Spout/NDI, addons C++ na interoperabilidade) e para diagnosticar máquinas de show.

| Referência | Tipo | O que observar | Link |
|-----------|------|----------------|------|
| **Visual C++ Redistributable — latest supported** | Documentação oficial Microsoft | Pacotes v14 (VS 2015–2022+), versões suportadas e downloads x86/x64; base para pré-requisito de instalação em máquina de performance | https://learn.microsoft.com/en-us/cpp/windows/latest-supported-vc-redist?view=msvc-170 |
| **Troubleshoot Visual C++ Redistributable installation** | Documentação oficial Microsoft | Falhas de instalação/upgrade (códigos de erro comuns) que aparecem em PCs de palco sem toolchain | https://learn.microsoft.com/en-us/cpp/windows/troubleshoot-vc-redistributable-installation-issues?view=msvc-170 |
| **microsoft/STL** | Repositório oficial (GitHub) | Implementação da STL do MSVC; issues/PRs expõem bugs de runtime que afetam addons C++ e libs nativas | https://github.com/microsoft/STL |
| **What's new for MSVC** | Docs no GitHub (MicrosoftDocs/cpp-docs) | Versões do toolset (ex.: v145/14.51 na VS 2026 18.6); conferir antes de fixar toolchain de addon | https://github.com/MicrosoftDocs/cpp-docs/blob/main/docs/overview/what-s-new-for-msvc.md |
| **C++ Team Blog — Visual Studio 2026 18.0** | Blog oficial | Mudanças de compilador/ABI e novidades de produtividade; fonte primária para decidir upgrade | https://devblogs.microsoft.com/cppblog/whats-new-for-cpp-developers-in-visual-studio-2026-version-18-0/ |
| **Visual Studio Developer Community** | Fórum oficial de suporte | Onde reportar/acompanhar bugs de MSVC e VS; busca por erro de compilador antes de contornar no código | https://developercommunity.visualstudio.com/ |

**Notas para o Vj_S0le_0:**
- A partir do VS 2026, o Redistributable v14+ segue o **Modern Lifecycle Policy**, com ciclo separado do Visual Studio — não presumir que acompanha o VS.
- Enquanto o app for só .NET, o pré-requisito de máquina é o **.NET Desktop Runtime**, não o VC++ Redist. Só incluir o v14 quando entrar componente nativo (Spout/NDI/OF).

---

## 🌐 Varredura GitHub — tópicos `vj` / `vjing` (2026-12-04, 2ª passada)

Varredura dos tópicos [github.com/topics/vj](https://github.com/topics/vj) (432 repos) e [github.com/topics/vjing](https://github.com/topics/vjing) (110 repos), ordenados por estrelas. Critério: o que serve de referência concreta para o Vj_S0le_0.

| Repositório | Stack | O que observar para o projeto |
|-------------|-------|-------------------------------|
| [fand/veda](https://github.com/fand/veda) | TypeScript/WebGL | Live coding de shaders GLSL para VJ; referência de edição ao vivo de fragment shaders (Fase 10/Shaders) |
| [vcync/modV](https://github.com/vcync/modV) | JS/Electron/WebGL | Mixer modular com ISF e NDI; vocabulário de módulos e presets |
| [game-stop/veejay](https://github.com/game-stop/veejay) | C | Instrumento de vídeo em tempo real e sampler; referência histórica de sample/loop para a Fase 12 |
| [kevinraymond/fosfora](https://github.com/kevinraymond/fosfora) | Rust/wgpu | Engine VJ audio-reativa com NDI/Spout/Syphon e MIDI/OSC; confirma o caminho de interoperabilidade (Fase 19) |
| [im-knots/varda](https://github.com/im-knots/varda) | Rust/wgpu | VJ open source com roteamento estilo broadcast, NDI, projection mapping e dome; referência de cue/routing |
| [Utopian-Academy/Deckboy](https://github.com/Utopian-Academy/Deckboy) | C++ | Cue deck para teatro/vídeo ao vivo (NDI, SRT, SDI, ST 2110, MIDI Show Control, timecode); modelo para cue list da Fase 12 |
| [vuo/vuo](https://github.com/vuo/vuo) | C++/LLVM | Linguagem visual reativa; comparação de modelo de grafo com o editor de mapping/cenas |
| [Richard-Burns/SimpleMixer](https://github.com/Richard-Burns/SimpleMixer) | TouchDesigner/Python | Mixer de vídeo feito em TD; referência direta para o fluxo TD do artista e para a UI de mixer |
| [DanielArnett/360-VJ](https://github.com/DanielArnett/360-VJ) | C/FFGL | Pacote de efeitos Resolume para 360/fisheye/fulldome; referência para Fases 17/18 (imersivo) |
| [Pantani/tdmcp](https://github.com/Pantani/tdmcp) | TypeScript/MCP | Servidor MCP para TouchDesigner (agente monta rede de nós); ponte possível entre o agente e o TD |

**Notas para o Vj_S0le_0:**
- Padrão recorrente na geração atual: **wgpu/WGSL + NDI/Spout/Syphon + MIDI/OSC** (fosfora, varda) — coincide com a fila de interoperabilidade do roteiro.
- Deckboy e varda validam a direção de **cue list + roteamento de saída**; Veejay é a referência clássica de sampler.
- SimpleMixer e tdmcp são os elos mais úteis para o lado TouchDesigner do artista; nenhum vira dependência agora.

---

## Varredura — Kinect v1 (modelo 1473 / Xbox 360) — 2026-12-07

Hardware verificado no host: sensor **Connected**, `KinectSensors.Count=1`,
`SkeletonStream` disponível, `Kinect10.dll` + `KinectAudio10.dll` presentes em
System32, SDK MS completo em `C:\Program Files\Microsoft SDKs\Kinect\v1.8`
(com `inc/NuiSkeleton.h`, `lib/amd64/Kinect10.lib`, `Assemblies/Microsoft.Kinect.dll`).

| Fonte | O que se observou |
|---|---|
| [Kinect SDK 1.8 — JointType](https://learn.microsoft.com/en-us/previous-versions/windows/kinect/dn758662(v=ieb.10)) | 25 articulações no v1.8 (`SpineBase`...`ThumbRight`); o 1473 é da família v1, sem `HandTip`/`Thumb` úteis, mas com tronco/braços/pernas completos. |
| [Tracking Modes (seated/default)](https://learn.microsoft.com/en-us/previous-versions/windows/kinect-1.8/hh973077(v=ieb.10)) | Modo `Seated` rastreia só metade superior quando o público está sentado/parcialmente visível — essencial num contexto de instalação VJ. |
| [Amethyst docs — Xbox 360 setup](https://docs.k2vr.tech/en/360/setup/) | Confirma que o **Xbox 360 Kinect exige o SDK v1.8 completo** (não o Runtime) e que hubs USB degradam o sinal. |
| [Kinect Programming Guide (ch. audio array)](https://coe.psu.ac.th/ad/kinect/ch15/kinectMike.pdf) | 4 microfones, `SoundSourceAngle` exposto pelo `KinectAudioSource`, ~149 mm de baseline, ângulo no plano XZ. |
| [OF_Kinect_Tutorials (benMcChesney)](https://github.com/benMcChesney/OF_Kinect_Tutorials) | Padrão da comunidade OF: esqueleto → **OSC** (porta 54321) → outro software. Confirma que publicar sinais por osc/MIDI é o caminho, não ler imagem no shader. |
| [TouchDesigner Kinect CHOP](https://derivative.ca/UserGuide/Kinect_CHOP) | Leitura obrigatória invertida: o CHOP **não suporta hardware Xbox**. Serve de aviso — não assumir que "Kinect" no Windows = mesmo caminho de API. |

### Referente decisivo: `solemanuel-create/Circle-000` (Ctrl-v-0, C++/openFrameworks)

Lido o código, não só o README. O ponto que resolve o bloqueio:

`src/kinect1473.cpp` usa **NuiApi nativo** (`Kinect10.lib` + `inc/NuiApi.h`) num
processo **nativo** — `NuiGetSensorCount`, `NuiInitialize` com
`USES_DEPTH_AND_PLAYER_INDEX | USES_COLOR | USES_SKELETON`,
`NuiSkeletonTrackingEnable`, `NuiSkeletonGetNextFrame`. Provado em runtime no
**mesmo hardware** (1473, 640x480, ~30 fps). O sensor não está partido; o host
.NET 9 está errado — o SDK é nativo e não tolera CLR no meio.

Três padrões do Circle-000 que valem mais que o Kinect:

| padrão | onde | por que importa aqui |
|---|---|---|
| `hrText(HRESULT)` em frases | `kinect1473.cpp` | "sensor desconectado do USB", "outro programa está segurando o Kinect", "USB sem banda". Hoje nosso erro não vira frase. |
| **sinais por bus**, não por imagem | `blobModel.h` | energia, densidade, velocidade do centro de massa, atividade por zona, coerência entre zonas, nível ambiente. Bate 1:1 com `InputBinding` float do nosso `ShaderModule`. |
| **sonda que só mede** | `syncProbe.h` | três relógios (sensor/janela/motorista) sem soma comum; carimba instantes e conta idades. Mesma disciplina do nosso `ProbeFrame`. |

### Solução encontrada nas comunidades (bridge OSC)

| fonte | solução |
|---|---|
| [Zillode/OSCeleton-KinectSDK](https://github.com/Zillode/OSCeleton-KinectSDK) | Bridge **Kinect SDK v1.8 → OSC** em `localhost:7110`, `/joint` com type tag `siiffffd`. **Y invertido** para compatibilidade OpenNI. |
| [OSCeleton (OpenNI)](https://github.com/Sensebloom/OSCeleton) | Mesma ideia via OpenNI/NITE. |
| [jpbellona/simpleKinect](https://github.com/jpbellona/simpleKinect) | Centro de massa de todos os usuários, sem calibração de esqueleto. |
| [Kinect SDK C++ skeleton](https://ed.ilogues.com/Tutorials/kinect/kinect4.html) | `NUI_SKELETON_POSITION_COUNT = 20`, `ENABLE_SEATED_SUPPORT` para só tronco/braços. |
| [AudioBeam / SoundSourceAngle](https://learn.microsoft.com/en-us/previous-versions/windows/kinect/dn772690(v=ieb.10)) | `BeamAngle` e `SoundSourceAngle` no plano x-z após `Start()`; `Max/MinSoundSourceAngle` dão a faixa. |
**Consequência para o projeto:** o Kinect não é uma "webcam extra". Ele entrega
**articulações em coordenadas 3D** e **ângulo da fonte sonora** — ambos
escalares que o `RenderModule` já sabe consumir (como faz com `AudioModule`
para o glow). Aplicar como *sinal*, não como textura, é o que é coerente com a
arquitetura existente.

### Aplicado: bridge nativo em JSON (`KinectBridge.exe`)

O padrão acima foi implementado como processo nativo, não como cliente OSC.
O JSON por linha cumpre o mesmo papel do OSC (sinal escalar fora de banda),
sem adicionar dependência de rede nem biblioteca OSC ao projeto.

| o que se aprendeu | onde |
|---|---|
| SDK v1.8 é .NET Framework; `Microsoft.Kinect.dll` lança `TypeLoadException` no .NET 9 | medido aqui: `System.Diagnostics.Eventing.EventDescriptor` |
| o `NuiApi` nativo funciona no mesmo hardware | `NuiInitialize=0x0`, 296/300 frames |
| `E_NUI_DEVICE_IN_USE` é quase sempre **outro processo nosso** esquecido | 4 órfãos segurando o sensor |
| desinscrever um evento WinRT de dentro do próprio callback derruba o processo | `0xC0000005` em `EventSource.UnsubscribeFromNative` — mesma classe de crash do Circle-000 com o log do OF |
| um sensor que não abre deve dizer **por quê** em português | `hrText(HRESULT)`, ideia de `kinect1473.cpp` |

## 🤝 Contribuindo Referências

Encontrou novo recurso/comunidade? Abra PR em [REFERENCES.md](./REFERENCES.md).

> **Regra de ouro (ver `AGENTS.md`):** a pesquisa aqui não é só contribuição —
> é **obrigatória e periódica**. Todo bug/crash e toda decisão de design não
> trivial começa por uma varredura nas comunidades VJ e no GitHub, e toda
> varredura que influenciou código deixa registro nesta página com **o que** foi
> observado. Última varredura registrada: **2026-12-07** (PREVIEW/COMPOSITION,
> ADR-002).

---

**Última atualização:** 2026-12-04  
**Responsável:** @sole87

---

## 🎨 Varredura — Fase 11: Arte Generativa e shaders (2026-12)

Referências usadas para desenhar o `GenerativeModule` (noise/geometry/particles/feedback) e o pipeline de shaders da Fase 10.

| Referência | Stack | O que foi reaproveitado |
|------------|-------|------------------------|
| [sole87cv-coder/Rotroscop-Art](https://github.com/sole87cv-coder/Rotroscop-Art) | TypeScript/WebGL2 | Pipeline multi-passe com FBOs ping-pong (`memFbo`, `wetFbo`), memória temporal com `1 - exp(-dt/tau)`, seed fixa por preset, zero alocação por frame e uniforms de áudio (`uAudioRms`, `uAudioBands`, `uAudioOnset`) dirigindo parâmetros visuais. Inspirou o feedback FBO do modo `feedback` e o contrato de uniforms de áudio. |
| [solemanuel-create/Circle-000](https://github.com/solemanuel-create/Circle-000) | C++/openFrameworks | "Mesmo instante para imagem e som": envelope único alimenta shader e áudio. Inspirou o uso das bandas de áudio (low/mid/high) como modulação direta dos parâmetros generativos, e a disciplina de contrato `uEffect`/tabela de efeitos verificada contra o shader. |
| [ShaderToy](https://www.shadertoy.com) / [glslViewer](https://github.com/patriciogonzalezvivo/glslViewer) | GLSL | Convenções `u_time`/`u_resolution`/`u_delta`/`u_frame` e o padrão multipass com buffers de feedback. |
| [ISF Files](https://isf.video) / [modV](https://github.com/vcync/modV) | GLSL/JS | Formato ISF Generator, presets empacotáveis e vocabulário de módulos. |
| [Fosfora](https://github.com/kevinraymond/fosfora) / [recur_web](https://github.com/kotoak/recur_web) | Rust/JS | Feedback/persistência de frame anterior e reactive audio envelopes. |
| [TouchDesigner](https://derivative.ca) | Node-based GPU | Modelo de cadeia de passes e buffers; referência conceitual, não dependência. |

**Notas para o Vj_S0le_0:**
- O modo `feedback` usa FBO ping-pong RGBA8 dedicado (`_genFboIds`), separado dos FBOs de crossfade, com decay `u_trail` (0.80–0.985) e injeção de ruído/áudio por frame.
- Nenhuma alocação por frame: programas, uniforms e FBOs são reutilizados; troca de modo só recompila o fragment shader.
- As bandas `u_audio_low/mid/high` vêm do `AudioModule` (Fase 9) e modulam cor/intensidade nos quatro modos.

---

## 🎬 Varredura — Fase 12: Live Cinema, timeline, cues e controle temporal (2026-12)

Referências de cue lists, timecode chase e transporte usadas para desenhar o `CinemaModule`.

| Referência | O que foi reaproveitado |
|------------|------------------------|
| [404 TimeCode](https://404vj.com/software/404-timecode) | Persistência de estado da sessão (`playing`/`position`), autosave contra crash, um folder por música com offset próprio — base para o bloco `cinema` do schema v9 e para setlists futuras. |
| [LTCue](https://ltcue.app) | Cue dispara quando o relógio cruza o tempo do cue; lookahead compensa o disparo para cair no frame certo — virou o campo `lead` por cue. Modo "re-arm" ao fazer seek para trás sem re-disparar. |
| [OSC See](https://www.oscsee.com) | Timeline com Command Markers nomeados, fontes de tempo alternativas (SMPTE/áudio/free-run) e sync por label — referência para a futura edição visual da timeline e para cues nomeados. |
| [TAS Timeline](https://www.tasvisuals.com/TASTimeline/) | Três modos de tempo (Audio/BPM/Time) e "Mapping Mode" que silencia a timeline durante o patch — o modo BPM virou `cinema.bpm` + `AddCueAtBeat`. |
| [VJ-Link (Link-Suite)](https://link-suite.de/en/vj-link/) | Modo SHOW: running order com cues disparados por GO na barra de espaço — virou `FireNextCue()` + tecla `N`. |
| [Visualz — Show Control](https://visualzstudio.com/features/show-control) | Chase de timecode externo (MTC/LTC) com re-arm ao rebobinar — modelo para a futura entrada MTC/LTC via winmm. |
| [CueSync Theatre](https://www.cuesync.live/for/theatre) | CueStack com follow/autocontinue, Goto cues e timeline embutida no Show Editor — referência para navegação de cues e autocontinue futuro. |
| [Millumin](https://millumin.com/v5/) | Sequencer + Timeline misturando cues e animação; confirma que cue list e timeline podem coexistir no mesmo documento de projeto. |
| [Cuely](https://cuely.link/docs/) | Cue sheet editável com colunas (tempo, nome, token, fade, off) — referência de UX para a futura grade de cues na UI. |
| [TouchDesigner Timeline](https://derivative.ca/UserGuide/Timeline) | Transporte padrão (reset/pause/reverse/play/step), timecode vs beats e speed multiplier — speed ainda pendente no Vj_S0le_0. |
| [x42/libltc — `src/decoder.c`](https://github.com/x42/libltc) | Decoder LTC de referência (biphase-Manchester, sync word, BCD com paridade ímpar, drop-frame DF0/DF1, PLL de bit-rate). Portado para `Audio/LtcDecoder.cs` — fonte primária do algoritmo. |
| [x42/libltc — `src/encoder.c`](https://github.com/x42/libltc) | Codificação do quadro LTC (quadro de 80 bits com sync word, BCD+paridade ímpar, DF0/DF1, tons F1/F2 por bit) usada como referência do `Audio/LtcEncoder.cs` de teste. |
| [ARDOUR — `libs/ltc` / lua `LTC.lua`](https://github.com/Ardour/ardour) | Mesmo decoder libltc embutido em DAW — confirma que a abordagem C→C# é o padrão de hosts de áudio; LTC entra como mais um consumidor do buffer de áudio master. |

**Notas para o Vj_S0le_0:**
- O clock interno continua sendo o `Update(dt)` do módulo; as três fontes externas (MIDI Clock, MTC, LTC) convergem em `OnMidiClock`/`OnMtc`/`OnLtc` — mesmo padrão de re-arm ao seek do LTCue.
- O LTC é alimentado pelo funil único de PCM do `AudioModule` (`_pending` → `AppendAnalysis`): qualquer fonte de áudio (waveIn, NDI, `kinect:*:mic`, smoke) já entrega o sinal — não existe caminho paralelo.
- `FireTime(cue) = cue.Time - cue.Lead` é o único ponto de verdade temporal; HUD e `NextCue` usam o mesmo cálculo.
- Ações de cue são deliberadamente poucas (`scene.switch`, `layer.opacity`, `generative.mode`) para cobrir o show sem acoplar a timeline a módulos de saída.

---

## 🎬 Varredura — Fase 13: Videoarte, transporte e estruturas não lineares (2026-12-04)

Referências de transporte de vídeo (A-B loop, ping-pong, velocidade) consultadas antes de implementar o `IVideoTransport`.

| Referência | O que foi reaproveitado |
|------------|------------------------|
| Resolume Avenue/Alley | In/out points por clip, ping-pong como alternativa barata a corte visível em loops, direction/speed no transport — modelo do `IVideoTransport` (loop `once`/`loop`/`pingpong`, `in_point`/`out_point`, `speed` 0.25–4x). |
| Resolume Forum | Ping-pong deve resetar a direção ao re-disparar o clip; seek reverso por frame é o fallback quando o decoder não tem reverse nativo. |
| AUTOVJCLUB (comunidade VJ) | Ping-pong evita seam em footage sem loop natural — valida a escolha do modo `pingpong` para layers de cena. |
| Microsoft Learn — Media Foundation Source Reader | `SetCurrentPosition` para seek; SourceReader não tem rate control nativo → velocidade implementada por pacing do clock de leitura. |
| VJ loop guidance (comunidades VJ) | Loops seamless não devem duplicar o último frame; in/out points resolvem na camada de transporte sem re-encode. |

**Notas para o Vj_S0le_0:**
- O ping-pong usa seek reverso por frame (o decoder MF não expõe reverse); é funcional mas pesado — ring buffer de frames (como Resolume faz internamente) ficou como pendente de performance.
- **Bug encontrado e corrigido na varredura:** o crash `0xC0000005` em `UploadNv12` era `GL_UNPACK_ALIGNMENT=4` default vs. plano UV byte-packed — `PixelStore(UNPACK_ALIGNMENT,1)` resolveu (KNOWN_ISSUES).

Referências de playlist/deck por pasta (Auto Pilot) consultadas antes de implementar o `playlist_dir` (schema v29, 2026-12-18 `[IA-devin]`):

| Referência | O que foi observado |
|------------|---------------------|
| [Resolume 4 Avenue & Arena Manual — Auto pilot sequencing](https://resolume.com/download/Resolume-4-Manual-English.pdf) | Auto Pilot = "start playing the next clip in the layer when the current clip reaches its end"; ordem forward/backward/random por layer; empty slots skipped. Modelo adotado: `playlist_dir` por layer, avanço sequencial com wrap. |
| [Resolume Support — Autopilot](https://resolume.com/support/autopilot) | Autopilot por composição/grupo/layer/clip; duração por segundos ou beats; looping ligado por padrão no fim da sequência. |
| [Resolume Forum — Playlist mode (t=15458)](https://resolume.com/forum/viewtopic.php?t=15458) | Demanda de "playlist" = clips em sequência disparados sem respeitar colunas — confirma que o modelo certo é avanço automático por fim de clipe, não um deck separado. |

**Notas para o Vj_S0le_0:**
- O app não tem colunas/decks do Resolume — a playlist é por layer sobre uma pasta (mais simples que o modelo de colunas e suficiente para o caso "pasta de clipes toca sozinha"). Ordem = nome do arquivo; modos forward/random ficaram como possível extensão.
- **Armadilha própria descoberta em smoke:** `media.Resolve` cacheia sources por URI — reentrar num clipe já finalizado devolve a source com `EndReached` ainda true (strobe a cada frame). O advance faz `SeekTo(inPoint)` no transport re-resolvido; documentado em `SceneModule.AdvancePlaylists`.

---

## 🎨 Varredura — Modo `precolombian` (arte generativa andina) (2026-12-04)

Referências de iconografia pré-colombiana andina usadas para desenhar o 5º modo do `GenerativeModule`.

| Referência | O que foi reaproveitado |
|------------|------------------------|
| Chakana (cruz andina) — Tinkuy / Stevenson | Simetria quaternária do cosmos refletida em 4/8 setores espelhados — virou o fold angular `a` com `sectors` variando por `u_seed`. |
| Metropolitan Museum — tecelagem Wari (stepped fret) | Motivo "stepped fret" em registros verticais com espelhamento/inversões — virou a quantização radial `rq` em `registers` com dente alternado por registro (`tooth`). |
| Moche (Peru norte, 50–800 d.C.) — iconografia textile/pottery | Volutas em espiral e estrelas de 8 pontas — viraram `spiral` (espiral arquimediana `fract(r*1.9 - th*0.63662)`) e `star` (`pow(abs(sin(a*sectors*2)),10)`). |
| Paleta andina (terracota, ocre, ouro, turquesa, creme) | Ramp terroso `andean(i)` com transições suaves entre as 6 cores; slots por registro de fret animados por `floor(t*0.35)`. |

**Notas para o Vj_S0le_0:**
- O modo usa apenas os uniforms já existentes (`u_time`, `u_seed`, `u_scale`, `u_speed`, `u_audio_*`, `u_alpha`) — zero código novo no renderer.
- `u_seed` controla setores (8–14), número de registros (6–9) e fase da paleta: "inúmeras formas" com a mesma estética.
- Aliases aceitos: `precol`, `andean`, `inca`, `tiwanaku`, `moche`, `chakana`.

---

## 🖥️ Varredura — Fase 20: Video Wall / Multi-screen (2026-12-04)

| Referência | O que foi reaproveitado |
|------------|------------------------|
| Resolume multi-screen output | Uma janela/output por tela lógica; aqui simplificado para uma janela sobre a união das telas + viewport/scissor por célula (um contexto GL só). |
| vMix / Millumin multi-output | Atribuição de conteúdo por tela (célula → cena); no Vj_S0le_0 cada célula compõe uma `SceneData` inteira via `LayersForScene`. |
| Prática VJ de video wall 2x2 | Célula = tela física; quando as telas formam grid 2x2 físico, o mesmo mecanismo cobre. Modo `quadrants` cobre o caso de uma saída única dividida. |

**Notas:** overlays globais (generative/shader/piano/audio/mapping) ficam no modo single-view por ora; edge blending/warp por célula é pendente.

---

## 🖥️ Varredura — extensões generativas (2026-12-04)

| Referência | O que foi mapeado para o roteiro |
|------------|--------------------------------|
| [solemanuel-create/Circle-000](https://github.com/solemanuel-create/Circle-000) (Ctrl-v-0) | **Referência do modo `signals`:** silhueta abstrata, feixe de sinais, zonas 3x2 e envelope comum com o áudio. Tracking real, troca de fonte e ASIO continuam candidatos futuros; o modo atual não depende deles. |
| [sole87cv-coder/Rotroscop-Art](https://github.com/sole87cv-coder/Rotroscop-Art) | **Referência do modo `rotoscope`:** linhas que respiram, fibras, manchas e gotas reativas ao áudio (grave=grande/calma, agudo=pequena/nervosa). Reusa `u_bands[12]`/`u_beat` do `GenerativeModule`. |

---

## 🎭 Varredura — PREVIEW vs COMPOSITION (draft / promote / rollback) — 2026-12-07

Referências usadas no ADR-002 para resolver a coerência entre o monitor de PREVIEW e a
COMPOSITION enviada ao output. O padrão dominante na indústria é o mesmo: **um grafo,
dois pontos de apresentação, e uma transição explícita entre eles** — nunca duas
composições independentes.

| Referência | Tipo | O que observar |
|---|---|---|
| [OBS Studio — OBSBasic_StudioMode.cpp](https://github.com/obsproject/obs-studio/blob/master/frontend/widgets/OBSBasic_StudioMode.cpp) | Código (GPL-2.0) | Implementação de referência de "Preview/Program": `SetPreviewProgramMode` duplica a cena em escopo privado, `RenderProgram` desenha o program num display próprio e a transição preview→program é uma ação explícita do operador. |
| [OBS Studio — Scene API](https://docs.obsproject.com/reference-scenes) | Docs | `OBS_SCENE_DUP_REFS` vs `_PRIVATE_COPY`: mostra que duplicar com referências é barato e duplicar de verdade é caro — argumento direto contra "dois documentos vivos". |
| [OBS Studio — Frontend API](https://docs.obsproject.com/reference-frontend-api) | Docs | `obs_frontend_preview_program_trigger_transition` e `obs_frontend_set_preview_program_mode`: a promoção é uma chamada única e explícita, não efeito colateral de editar. |
| [OBS Studio — Sources Guide](https://obsproject.com/kb/sources-guide/) | Docs | Ordem da lista = ordem de empilhamento no preview; fonte **selecionada mostra bounding box** no preview para posicionar/redimensionar — padrão adotado nos overlays de layer bounds dos monitores PREVIEW/COMPOSITION, estendido para **drag-to-move/resize** (handles nos 8 anchors) escrevendo via `SetLayerRect`. |
| [Resolume — Clip transform / fit-fill](https://resolume.com/support/en/clips) | Docs | Fit/fill/stretch é propriedade **do clip**, não global — motivou `LayerData.FitMode` por layer (schema v23) no lugar do `MediaMode` único do RenderModule. |
| [TouchDesigner — Perform Mode](https://derivative.ca/UserGuide/Perform_Mode) | Docs | Separação Designer (edição) × Perform (ao vivo) por **modo**, compartilhando o mesmo grafo; `F1`/`Esc` alternam. |
| [Resolume — Manual (Previewing)](https://resolume.com/download/Resolume-4-Manual-English.pdf) | Manual | Preview Monitor serve para espiar camada/clip sem enviar ao output — projeção, não segunda composição. |
| [Resolume — Forum: output monitor com mapping do Advanced Output](https://resolume.com/forum/viewtopic.php?t=14190) | Fórum | Problema real da comunidade: querer o mapping do Advanced Output no monitor do operador. Confirma a necessidade de um preview que mostre a composição final, não um feed. |
| [Vorce](https://github.com/Vorce-Studios/Vorce) | GitHub | Composição multi-camada e mapping como *documento*, engine de render separada do modelo. |
| [openvj](https://github.com/openwave-studio/openvj) | GitHub | `openvj-core` (modelo de composição, beat clock, output mapping, unit-tested) separado de `openvj-render` (wgpu, frames como lista de fullscreen passes). Referência da divisão modelo × pipeline. |

**Conclusão aplicada:** PREVIEW é uma projeção não-comitada do mesmo grafo; o contrato
virou o tipo `RenderViewport(Kind, Fbo, Committed)` e o mirror roda em todo caminho.

---
## 🤝 Onde pedir ajuda (comunidades) e como pedir — 2026-12-07

### Comunidades

| Comunidade | Para quê | Link |
|---|---|---|
| VJ UNION | Fórum/artigos de VJ, lista de softwares, discussão de ferramentas | https://vjun.io/ |
| r/vjing | Dúvidas práticas de VJ, pipeline e performance | https://www.reddit.com/r/vjing/ |
| Ghost Arcade — Forums | Software de mapping/VJ open source; suporte, bugs e showcase | https://ghostarcade.live/forums |
| awesome-projection-mapping | Lista curada de ferramentas e recursos de mapping | https://github.com/gargakk/awesome-projection-mapping |
| Derivative — TouchDesigner Forum | Técnicas de realtime, GL/shaders e performance | https://forum.derivative.ca |
| Resolume Forum | Benchmark de workflow VJ e comportamento esperado | https://forum.resolume.com |
| openFrameworks Community | Arte generativa e realtime em C++ | https://openframeworks.cc/community/ |
| Processing Discourse | Generativo/visual, prototipagem rápida | https://discourse.processing.org |
| Stack Overflow (`wpf`, `opengl`, `sharpgl`, `media-foundation`) | Dúvida objetiva de código com repro | https://stackoverflow.com/questions/tagged/sharpgl |
| Okamirufu Vizualizer — coleção "Free VJ Loops" (Patreon) | Fonte de mídia | Loops VJ gratuitos para membros free — material de teste/demo para `media_bank` e validação visual dos modos generativos | https://www.patreon.com/collection/538046?view=expanded |

### Template de pedido de ajuda (usar o do projeto, não "não funciona")

```text
Título: [Vj_S0le_0] <sintoma curto> — WPF + SharpGL + Media Foundation

Contexto: app de VJ em C#/.NET 9 (WPF), render OpenGL via SharpGL 3.1.1
(RenderContextType=FBO, RenderTrigger=Manual, loop em CompositionTarget.Rendering),
vídeo por Media Foundation (NV12 -> 2 texturas Y/UV + shader GLSL 1.20).
Máquina: Windows 11, Intel UHD Graphics, OpenGL 4.6.0.

O que eu esperava: <resultado esperado>
O que acontece: <sintoma, com números>
  ex.: fps_avg=91,64 em 1080p H.264; após X minutos cai para Y.

Passos para reproduzir:
  1. dotnet run --project ... -- --smoke-seconds 70 --smoke-video --smoke-exit --no-dialog
  2. ...

Evidência (log [SMOKE-SUMMARY]):
  fps_avg=... fps_min=... handles=...:...:delta threads=...
  gl=4.6.0 - Build ...

O que já tentei: <tentativas>
Pergunta objetiva: <uma pergunta por tópico>
```

Regra: postar **um** problema por tópico, com log curto e números medidos; sem isso a comunidade não consegue ajudar.


### Varredura — softwares VJ open-source com mapping (2026-12-07)

| Referência | Stack / Licença | O que observar | Link |
|---|---|---|---|
| **Phosphor VJ** | Rust + wgpu + egui, GPL-3.0 | VDMX-style layers/clips + MadMapper-style mapping + LED pixel mapping; render graph e project model separados do app; ISF shaders (325); beat detection; Auto show/cue list | https://github.com/fillinthe/phosphor |
| **Ghost Arcade (repo principal)** | Rust/wgpu, AGPL-3.0 | Corner/mesh/**Bezier warp**, source cropping, curved masks, screen slices, **groups**, **edge blending**, multi-output, Looks beat-synced, decks+crossfade | https://github.com/riskcapital/ghost-arcade |
| **OpenVJ** | React/Three.js, MIT | Quad warp + **máscaras com formas** (circle/ellipse/diamond/star/polygon), lock de surface, browser | https://github.com/kniessner/openvj |
| **vmapper** | Python, open-source | Caneta bezier, warp grid, **magnet snap/point welding**, scene rectangle em cm reais, **edge blending**, export `.vmmap`, detecção de objetos por câmera | https://github.com/FabioPavanetto/vmapper |
| **Varda** | MIT | **Routing broadcast**: sources > decks > channels > mixer > surfaces > outputs; timeline + takeover manual — valida o futuro bus preview/program (TAKE/SAFE) | https://github.com/im-knots/varda |
| **WATCHOUT Corner Pinning** (docs) | Comercial | **Constraint de convexidade**: cantos que gerariam quad auto-intersectante são ajustados automaticamente — referência direta para o guard implementado no `MappingModule.SetCorner` | https://docs.dataton.com/watchout-7-new/watchout/effects-and-tweens/corner-pinning.html |

Ideias extraídas para o roteiro:

- **Máscaras com formas** (OpenVJ): círculo/elipse/estrela além do rect — nosso MASK hoje é só retângulo+feather; Shapes no shader seriam upgrade barato.
- **Bezier warp / warp grid** (Ghost Arcade, vmapper): nosso mesh é bilinear NxM; curves Would habilitar organic mapping.
- **Edge blending por saída** (Ghost Arcade, vmapper): confirma como pendência real do wall — ambos tratam como feature de primeira classe.
- **Magnet snap / point welding** (vmapper): alinhar cantos de superfícies adjacentes — UX de mapping profissional.
- **Scene rectangle em cm** (vmapper): mapeamento fisicamente calibrado (métrico real do palco/projetor).
- **Grupos de superfícies** (Ghost Arcade): opacidade/visibilidade por grupo.
- **ISF como formato de shader** (Phosphor/Ghost Arcade/OpenVJ): ecossistema de 300+ shaders compatíveis — caminho para importar conteúdo em vez de só GLSL próprio.
- **Routing broadcast** (Varda): arquitetura sources→decks→mixer→surfaces→outputs é o modelo do nosso futuro TAKE/SAFE program bus.
- **Auto show / cue list com timecode** (Phosphor): reforça Fase 12 (LTC/MTC já previsto).

## Menu bar / dispositivos / driver de áudio (pesquisa 2026-12)

Fontes consultadas para a decisão do menu colapsável + seleção de device/driver:

- **Resolume Preferences** (resolume.com/support/preferences): Preferences separa abas General/Audio/MIDI; MIDI tab tem toggles "MIDI Input/Output" por dispositivo + monitor de mensagens; Audio tab tem "Audio Output Device" e, quando ASIO, botão extra de settings ASIO; buffer size/sample rate expostos.
- **Resolume MIDI shortcuts** (resolume.com/support/midi-shortcuts): dispositivo só passa a responder depois de habilitado no Preferences — confirma que nossa UI precisa de seleção explícita de input/output.
- **Millumin device panel** (help.millumin.com/docs/connect/devices): painel único (CMD+K) com abas MIDI/OSC/DMX/Timecode — modelo do nosso overlay "// DISPOSITIVOS".

O que foi aplicado:

- Menu bar slim no topo (Arquivo/Efeitos/Dispositivos/Ajuda) — padrão desktop, nãofullscreen-friendly mas discreto; efeitos como itens checkable que refletem estado real.
- Painel de dispositivos overlay: combos MIDI IN/OUT (com "(auto)" que volta ao auto-select preferindo hardware), combo AUDIO IN listando devices winmm, botões PIANO/AUDIO ON-OFF.
- **ASIO adiado**: nossa captura é winmm/MME shared-mode; ASIO exige driver nativo C# (ex.: NAUDIO/portaudio) — registrado como fase futura; hint exibido no próprio painel.

## NDI SDK (pesquisa 2026-12-08)

- **Processing.NDI.structs.h** (mirror do SDK em github.com/anome/Unity-VideoOutput): layout exato de `NDIlib_video_frame_v2_t` (xres,yres,FourCC,fps_N/D,PAR float,frame_format_type,timecode,p_data,stride,p_metadata,timestamp = 72B x64), FourCC BGRA=0x42475241, frame types, `NDIlib_send_timecode_synthesize=INT64_MAX`.
- **Tractus.Ndi.Sdk / NDILibDotNetCoreBase** (NuGet): wrappers .NET existentes; o segundo está deprecated — decisão foi P/Invoke direto.
- **OBS obs-ndi** (github.com/Palakis/obs-ndi): referência de como receber/enviar NDI maduro; frames v2 com `line_stride_in_bytes` e timestamp.
- **docs.ndi.video**: frame types e semântica de FourCC (BGRA = bytes B,G,R,A não-premultiplicados).
- Aprendizado de campo: NDI Webcam Video N-1..4 são webcams virtuais que só produzem conteúdo quando o NDI Virtual Input/Studio Monitor alimenta; entrega UYVY via BufferMediaFrame.

## Tap tempo (pesquisa 2026-12)

Fontes consultadas para o algoritmo de TAP BPM do cinema:

- **UltimateVJ docs** (ultimatevj.com/docs/timing/tempo-link-and-quantization): spec de referência — mínimo 4 taps, janela de 8, gap >3s reseta, intervalos <0.12s ignorados, clamp 20–300 BPM.
- **Mixxx `bpmcontrol.cpp`** (github.com/mixxxdj/mixxx): confirma média de intervalos → BPM; ignora amostras <4.
- **LMMS PR #8098** (github.com/LMMS/lmms): median filtering rejeita double-click; EMA suaviza jitter; pausa >2s reseta.
- **makepad `beat_sync.rs`** (apps/vj): TAP_MAX_GAP 2.5s, TAP_MIN_GAP 0.25s, histórico de 6 gaps, 4 taps mínimos, tolerância de 35% reinicia run.

O que foi aplicado: mediana dos intervalos (robusta a double-tap, mais simples que EMA), janela de 8 toques, gap >2.5s reseta, intervalo <0.12s ignorado, snap de 0.5 BPM, clamp 20–300 via `CinemaModule.SetBpm`.

## NDI audio frame (pesquisa 2026-12)

- **NDIlib_audio_frame_v2_t** (docs.ndi.video frame-types + mirror Processing.NDI.structs.h + binding Rust ndi-sys): layout x64 = sample_rate/no_channels/no_samples (int×3), timecode i64, p_data float*, channel_stride_in_bytes, p_metadata, timestamp i64 → 56 bytes. Formato FLTP planar: canal c em p_data + c*stride, no_samples floats -1..1 por canal.
- **keylase/ndi NDIlib_Send_Audio.cpp**: confirma planar por canal (channel_stride = no_samples*4).
- Decisão de design: claim único do barramento de áudio (primeira fonte NDI com som vence; liberar no Close) — múltiplas fontes injetando na mesma fila _pending corromperia bandas/onsets.

## Mesh warp / Bezier em video mapping (pesquisa 2026-12-09)

- **Resolume Arena — Output Transformation / Edit Points** (resolume.com/support/en/output-transformation + fórum t=27095, t=13175): slices têm pontos de canto (perspectiva) e modo Bezier que adiciona handles de curvatura nas arestas; poligons auto-dividem em triângulos. Curve handles vivem na camada de output, não no clip.
- **HeavyM — Warping module** (help.heavym.net/articles/4410182398098 + 360018758119): dois tipos — Perspective (4 cantos) e Points (grid de subdivisões 1–15/eixo); modo Linear vs Bézier no mesmo grid de pontos; faces com pontos corner/symmetric/asymmetric.
- **Zmaper** (github.com/zenith600/Zmaper, MIT, Electron/WebGL2 — o análogo open-source mais próximo): Quad = homografia projetiva por frame; Mesh = grid n×m de pontos de controle, modo **Smooth = patch Catmull-Rom** (paredes curvas, colunas, domos), Linear = arestas retas; densidade do grid reamostra a forma sem resetar.
- **NawsMapper** (github.com/faradox/NawsMapper, Rust/wgpu): Mesh Warp `W` — grid até 12×12, "smooth curves through the points or straight lines"; cantos continuam pinando a superfície.

O que foi aplicado: schema `output_mesh` já existia (grid de vértices em espaço de slice); faltava o modo suave. Implementado `smooth` = patch bicúbico Catmull-Rom (mesma família do Zmaper/NawsMapper) tessellado no bake do UV lookup — custo zero por frame pois o bake é por revisão. Handles de bounding box (centro translada, meio de aresta escala) cobrem edição em massa que a pesquisa mostra ser necessária em grids.

## Kinect bridge órfão (bug 2026-12-09)

- Sintoma: "nao aparece imagem" — `kinect:*` sources e skeleton falhavam com "outro programa esta segurando o Kinect".
- Causa 1: `KinectBridge.exe` ausente do `bin/Debug` (só existia em Release e na pasta `KinectBridge/` do projeto — o rebuild copiou, `BridgePath()` cobre os dois caminhos).
- Causa 2: `KinectBridge.exe` órfão (PID 4428) sobrevivia ao app e segurava o sensor — o watchdog só mata o bridge quando o pai sai *enquanto ele vive*; órfãos de sessões anteriores persistem. Mitigação aplicada: kill manual + rebuild.
- Causa 3 (mesma família, 2ª ocorrência): stream bridges (`--stream`) não tinham watchdog nenhum — órfão de `taskkill /F` no app segurou o sensor de novo (PID 23436).

Fontes para o fix de órfãos (2026-12-09):

- **MS Learn — Job Objects** (learn.microsoft.com/windows/win32/procthread/job-objects): mecanismo canônico do Windows — `JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE` mata a árvore quando o último handle do job fecha (morte do pai inclusa).
- **comcomponent.com — Job Objects child lifetime** + **meziantou.net**: confirmam que `KILL_ON_JOB_CLOSE` é a opção para cleanup atado à vida do pai, incluindo crash; e que approaches gerenciados (`Kill(entireProcessTree)`) não cobrem pai morto antes.
- **Decisão:** implementado o equivalente pelo lado do filho — `parentWatchdog()` no `main.cpp` resolve o PPID via `NtQueryInformationProcess(ProcessBasicInformation)` e faz `WaitForSingleObject(SYNCHRONIZE)` no pai; pai morreu (qualquer motivo) → `ExitProcess(0)`. Escolhido contra Job Object porque: zero P/Invoke no app, cobre TODOS os modos do bridge (stream + skeleton) sem registro, e funciona mesmo se o app for morto antes de qualquer init gerenciado. Trade-off aceito: se o bridge for lançado manualmente por um shell, morre junto com o shell (comportamento desejado).

## Varredura — Kinect BGRA alpha / blend fixo (2026-12-09)

Bug: `kinect:color` preto com pipeline saudável. Causa raiz: byte X=0 do frame
de cor v1 interpretado como alpha sob `GL_BLEND`/`SRC_ALPHA` → textura
100% transparente. Referências consultadas para confirmar a semântica:

| Fonte | O que foi observado |
|---|---|
| [Kinect SDK v1 — NUI_IMAGE_FRAME / color format](https://learn.microsoft.com/en-us/previous-versions/windows/kinect-1.8/hh973095(v=ieb.10)) | Frame de cor é 32bpp; o 4º byte não é alpha definido pela aplicação — tratar como lixo/X, nunca assumir 255. |
| [OpenGL 2.1 spec — Blending](https://registry.khronos.org/OpenGL/specs/gl/glspec21.pdf) | Em fixed-function, `GL_SRC_ALPHA` usa o alpha **final do fragmento** (textura × cor) — textura A=0 descarta a fonte independente do `glColor`. Por isso o fix é nos dados (forçar A=255), não no blend state. |
| Prática OBS/ffmpeg/VLC | Fontes de vídeo sem alpha real sempre entregam A=255 opaco; "vídeo é opaco por definição" é o invariante que o protocolo KFB1 passa a garantir. |

Decisão aplicada em `KinectBridge/main.cpp` (`getColorFrame`) + defesa em
`KinectMediaSource.ReadLoop`; ADR correspondente em DECISIONS.md.

## Varredura — reatividade sensor→shader (uniforms normalizados) — 2026-12-09

Feature: stats por frame do Kinect expostos como `u_kinect_level/motion/
presence/peak` para generativo e shaders custom. Referentes consultados:

| Fonte | O que foi observado |
|---|---|
| [Guipper (guipper/Guipper)](https://github.com/guipper/Guipper) | Padrão da comunidade para reatividade em shader generativo: **uniforms normalizadas** (bandas, onsets, spectrum bins) injetadas globalmente — o shader decide como consumir. Mesmo contrato que `u_audio_*`/`u_bands[12]` já usa aqui. |
| [TouchDesigner forum — Kinect depth em shader](https://forum.derivative.ca/t/kinect-clamp-detection-range/11366) | depth→uniform escalar (`uDepthThreshold`) e threshold/culling em GLSL; sensores entregam canais normalizados, não texturas cruas, para drives. |
| [KinectPyEffects (ic23)](https://github.com/ic23/KinectPyEffects) | depth→estatísticas (presence/coverage) em pipeline GPU; valida "presence = fração de pixels acesos" como sinal útil de sujeito. |
| [CirqueInvisible (yonatttan)](https://github.com/yonatttan/CirqueInvisible) | depth→silhueta/trilhas/point-cloud: motion temporal como driver de efeitos — origem do `u_kinect_motion` (diff frame-a-frame). |

Decisão: 4 canais normalizados por frame (grade 80×60 no reader thread,
~4.8k amostras — custo desprezível), semântica por modo documentada no
README; modos generativos embutidos reagem nos mesmos pontos dos
audio-uniforms, shaders custom recebem os mesmos nomes. Zero quando não
há layer kinect — setups sem sensor ficam intactos. ADR em DECISIONS.md.

## Varredura — curadoria arte reativa Kinect v1 (mãos→MIDI/OSC, mic array, point cloud, tipografia) — 2026-12-09

Pesquisa pedida para a instalação reativa (Win11 + Kinect 1473 + SDK 1.8).
Fontes organizadas por sistema; o que se aplica ao stack C#+KinectBridge
está marcado.

### Hand tracking → MIDI/OSC

| Fonte | O que foi observado |
|---|---|
| [clovistessier/kinect-hand-tracker-osc](https://github.com/clovistessier/kinect-hand-tracker-osc) | oF+ofxKinect+ofxOsc: mãos como **blob de depth** (centroide → XYZ → OSC). Alternativa ao esqueleto quando só posição importa. |
| [mihoo/KinectTrackingApplication](https://github.com/mihoo/KinectTrackingApplication) | Referência de arquitetura oF: mãos+esqueleto+blobs → OSC com config XML. |
| [jonasfehr/HandTracker_KinectV1](https://github.com/jonasfehr/HandTracker_KinectV1) | Palms via contour de antebraço + mundo real — precisão além do skeleton SDK. |
| [bmwesting/Kinect-Hand-Processing](https://github.com/bmwesting/Kinect-Hand-Processing) | OpenCV: hull+convexity defects → **fingertips** — método clássico de dedos abertos no v1. |
| [jackromo/gestures](https://github.com/jackromo/gestures) | Dedos abertos/fechados por **regiões angulares da palma** — heurística simples de portar. |
| [krmnn/midiKinect](https://github.com/krmnn/midiKinect) | grid depth→notas MIDI via ofxMidi (RtMidi). Conceito grid→nota. |
| [Aresga/HandSynth](https://github.com/Aresga/HandSynth) | Melhor mapa gesto→CCs: pinch→cutoff, openness→LFO, finger count→reso, tilt→attack — tabela de referência para gestures→parâmetros. |

Nota: SDK v1.8 não tem hand tracking dedicado — `HandLeft/Right`+`Wrist*`
são os joints; "aberta/fechada" é sempre heurística derivada.

### Mic array → FFT / beamforming

| Fonte | O que foi observado |
|---|---|
| [ovrsr/kinect-senses](https://github.com/ovrsr/kinect-senses) | ⭐ Referência máxima: libfreenect+libusb sem runtime MS, **funciona com HVCI**. `kinect_audio.py` (WAV 4ch), `kinect_doa.py` (**SRP-PHAT→azimute**), `kinect_fusion.py` (som→XYZ na depth). Documenta: array = interface 3 do composite `045E:02BB`, driver no *parent* via Zadig. |
| [birbilis/KinectAudioPositioning](https://github.com/birbilis/KinectAudioPositioning) | C#+WPF SDK 1.8: `INuiAudioBeam.GetPosition` → `BeamAngle`+`SourceAngle` — prova de que beam angle nativo funciona. |
| [izmhr/KinectAudioBasics](https://github.com/izmhr/KinectAudioBasics) | Port oF do AudioBasics-D2D: loop ProcessOutput + ring buffer de volume/ângulo. |
| [microsoftarchive/KinectCommonBridge](https://github.com/microsoftarchive/KinectCommonBridge) | Fonte canônica do DMO (`DataStreamAudio.cpp`, `KinectAudioStream.cpp`) — validou que a implementação do `--mic` no bridge está correta; falha é ambiental (Audiosrv). |

### Point cloud + GLSL

| Fonte | O que foi observado |
|---|---|
| [shiffman/OpenKinect-for-Processing](https://github.com/shiffman/OpenKinect-for-Processing) | `PointCloud.pde` + `PointCloudOGL` com `vert.glsl`/`frag.glsl` — depth→world `z=1/(d*-0.0030711016+3.3309495161)`. |
| [ThomasLengeling/KinectPV2](https://github.com/ThomasLengeling/KinectPV2) | PointCloudOGL com **VBO na GPU** — upload 1×, N draws — padrão eficiente. |
| [kamend/Kinect-DOF](https://github.com/kamend/Kinect-DOF) | point cloud + depth-of-field em GLSL — referência estética de deformação. |

### Tipografia cinética

| Fonte | O que foi observado |
|---|---|
| [seanburg.com/din-flux](https://seanburg.com/din-flux/) | letterforms Geomerative + pontos deformados por movimento — tipo cinético clássico. |
| [matthalm/kinect-write](https://github.com/matthalm/kinect-write) | ⭐ Mais direto: Processing+Kinect — escreve com as mãos; velocidade→peso, depth→cor, tempo→tamanho. 8 sketches. |
| [sarweshshah/truth_fabric](https://github.com/sarweshshah/truth_fabric) | blob depth → partículas de texto atraídas — gesto→tipografia. |

### Drivers / plataforma

| Fonte | O que foi observado |
|---|---|
| [i4M1k0SU/kinect-winusb](https://github.com/i4M1k0SU/kinect-winusb) | `kinect10.dll` drop-in: SDK v1.x funciona COM Memory Integrity (HVCI) — só a câmera precisa de workaround. |
| [ovrsr/kinect-senses — seção Zadig](https://github.com/ovrsr/kinect-senses) | Receita USB completa: camera `045E:02AE`→libusbK, motor `02B0`→WinUSB, **audio composite parent `02BB`→libusbK** (não a interface — senão o array não funciona). |
| [ofxKinect README](https://github.com/openframeworks/openframeworks/blob/master/addons/ofxKinect/README.md) | Confirma: ofxKinect=libfreenect, exige driver Zadig — **incompatível com driver Kinect for Windows**; modelos 1473+ têm firmware que congela no OSX (Windows OK). |
| [Microsoft Q&A / pangodream — Win10/11](https://www.pangodream.es/xbox-360-kinect-windows-10) | Sintomas clássicos: Code 39 Bad Image no Windows 11, fix = SDK 1.8 (não 2.0), driver correto por modelo, cabos/porta USB. |
| Microsoft Learn — [Getting Started SDK 1.8](https://learn.microsoft.com/en-us/previous-versions/windows/kinect-1.8/hh855354(v=ieb.10)) | Regra oficial: sensor NÃO pode estar plugado durante install do SDK; upgrades 1.x são retrocompatíveis. |

Decisão/estado: implementação `--mic`+`:mic`+`PcmReady` commitada; bloqueio
real = `Audiosrv` em crash-loop na máquina de desenvolvimento (documentado
em KNOWN_ISSUES.md com cadeia causal completa). Fallback waveIn = selecionar
"Kinect USB Audio" no picker `// AUDIO` quando o serviço estabilizar —
nenhuma linha extra necessária (`FindDeviceIndex` já faz substring match).

## 🫧 Modo generativo `acid` (liquid/fluid, Fase generativa)

Pesquisa de referentes para o modo "liquid fluid acid" — domain warping +
paleta ácida. Decisão: implementar como **modo generativo built-in** (mesmo
contrato `u_*`/`u_kinect_*`/`u_audio_*`, GLSL 1.20, zero dependência nova),
não como fluid sim Euleriana — o custo/benefício de Navier-Stokes em FBO
ping-pong não compensa vs. o domain warp encadeado que já entrega o visual
"líquido" no shader de fragmento único.

| Fonte | O que foi observado |
|---|---|
| [Inigo Quilez — domain warping](https://www.iquilezles.org/www/articles/warp/warp.htm) e [shadertoy 4dwGzs](https://www.shadertoy.com/view/4dwGzs) | Receita canônica: `q=fbm(p+t)`, `r=fbm(p+warp*q)`, `f=fbm(p+warp*r)` — warp encadeado 2× gera o "líquido" sem simulação. |
| [shader.gallery — Slick](https://shader.gallery/slick/) | Variante oil-slick: mesmos warps + banda senoidal de iridescência (`sin(6.28*(f*1.6+len(r)))`) — adotada como caustic ridge. |
| [merrypranxter — PRISMACORE_001](https://shaderkit.com/s/pHWo1Q) | Paleta ácida (pink/roxo/verde-ácido/ciano), chromatic aberration por warp path — referência de cores. |
| [PavelDoGreat/WebGL-Fluid-Simulation](https://github.com/PavelDoGreat/WebGL-Fluid-Simulation) | Navier-Stokes GPU real ( Stam stable fluids, multi-pass FBO) — **rejeitado**: exige ping-pong de velocidade/densidade/pressão, ordens de magnitude mais caro que o modo `feedback` atual; domain warp dá 90% do visual por 5% do custo. |
| [hongtaooMA/kinect_fluid3](https://github.com/hongtaooMA/kinect_fluid3) | Processing+KinectV2+PixelFlow: instalação "espelho mágico" — fluido projetado onde o corpo está; confirma que **reatividade por presença/movimento** é o padrão, não simulação de fluido real. |
| [sophiadigitalart/KinectFluid](https://github.com/sophiadigitalart/KinectFluid) | Cinder+CinderFx fluid desenhado pelo esqueleto via OSC — mesma conclusão: skeleton→parâmetros do sim, não fluido físico. |
| [ElementMo/InteractiveFlowField](https://github.com/ElementMo/InteractiveFlowField) | Flow field + KinectV2 em Processing — emissor segue posição do corpo (mesma ideia: `u_kinect_presence`/motion dirigem o campo). |

Decisão: modo `acid` = domain warp encadeado + caustic ridges + paleta
cosine ácida, com `u_kinect_motion`/`presence`/`peak`/`k_beat()` modulando
intensidade do warp, energia e deriva de matiz — coerente com o contrato
reativo já entregue aos outros 7 modos. Aliases: `fluid`, `liquid`, `warp`,
`goop`, `oil`, `slick`.

## 🎬 Cinema — setlist auto-next (Fase 12)

Pesquisa de referentes para o auto-avanço de setlist ao fim da timeline.
Decisão: implementar como toggle opt-in (`cinema.auto_next` + botão `AUTO`),
mesma semântica "next" dos referentes — sem crossfade/shuffle por ora
(posição de playhead reinicia em 0 na próxima música).

| Fonte | O que foi observado |
|---|---|
| [QLab 5 — Playlist Group cues](https://qlab.app/docs/v5/fundamentals/group-cues/) | Filhos de uma playlist tocam **sequencialmente, um por vez** — o padrão "próxima música" de show; nosso setlist = playlist group, `StepSetlist(+1)` = próximo filho. |
| [QLab — Cue sequences (auto-follow)](https://qlab.app/docs/v5/fundamentals/cue-sequences/) | auto-follow dispara o próximo cue quando o anterior **completa** — mesmo gatilho do nosso fim-de-timeline. |
| [Resolume — Autopilot](https://resolume.com/support/autopilot) | Avanço automático para próximo clip com direção/duração configuráveis; "next" é o caso trivial que implementamos (random/bag ficam como evolução futura). |
| [Resolume forum — autopilot improvements 7.22](https://www.resolume.com/forum/viewtopic.php?t=27125) | Autopilot por coluna/camada com timing em segundos ou beats — valida que avanço por fim-de-faixa é o modelo mental do operador VJ. |

## 🔊 Reatividade de áudio estendida + mídia local

| Fonte | O que foi observado |
|---|---|
| [mfapi.h (Wine mirror / Microsoft Learn)](https://github.com/K0bin/wine/blob/master/include/mfapi.h) + [MF_MT_AUDIO_* docs](https://learn.microsoft.com/en-us/windows/win32/medfound/mf-mt-audio-samples-per-second-attribute) | GUIDs exatos de `MFMediaType_Audio`, `MFAudioFormat_PCM`, `MF_MT_AUDIO_NUM_CHANNELS/SAMPLES_PER_SECOND/BITS_PER_SAMPLE` — base do decode MP3→PCM via `MFCreateSourceReaderFromURL` + `SetCurrentMediaType` (PCM s16 mono 48k, MF insere decoder+resampler). |
| [microsoft/psi — Guids.cs](https://github.com/microsoft/psi/blob/master/Sources/Audio/Microsoft.Psi.Audio.Windows/ComInterop/Guids.cs) | Confirmação independente dos mesmos GUIDs MF_MT_AUDIO_* — segunda fonte antes de fixar constantes. |
| Prática Web Audio API (spec do usuário) | Conceitos portados: pipeline único de análise → uniforms normalizados 0..1; attack/release no envelope; noise gate com histerese; auto-gain com alvo fixo e limites; pitch por autocorrelação com confidence gate. |

### Curadoria VJ — reatividade de audio (pos-implementacao, 2026-12-09)

Varredura feita DEPOIS do primeiro commit da feature (correcao da regra de ouro).
Comparativo do que a comunidade faz vs. o que foi entregue:

| Fonte | O que foi observado | Status no Vj_S0le_0 |
|---|---|---|
| [openwave-studio/openvj](https://github.com/openwave-studio/openvj) | Par direto (VJ layer-based, Rust/wgpu): FFT 2048, 4 bandas auto-gained com release ajustavel, **"Reactivity" global 0-200%** que escala tudo que segue audio, e **parameter mapping** (banda->parametro, depth, hits por banda, fases de tempo). | FFT/bandas/auto-gain alinhados. **Reactivity global implementado** (`audio.reactivity`, combo R no // AUDIO). Parameter mapping por shader = diferenca consciente (ver DECISIONS). |
| [MarlonXDev/NyrexVJ](https://github.com/MarlonXDev/NyrexVJ) | Modulation slots banda->opacidade/escala/velocidade/hue; **Gate mode** (efeito so aparece com a banda alta); beat threshold ajustavel; "Sync BPM to audio". | Gate de ruido existe no AudioModule (threshold global, nao por efeito). Gate-mode por shader = futuro. |
| [kevinraymond/fosfora](https://github.com/kevinraymond/fosfora) | 85 features @86Hz: beat/bar/key, percussive vs harmonic, drop prediction; reactivity 0-200%; modo `--signal` OSC como "cerebro de analise" para TouchDesigner/Resolume. | Temos subconjunto (bands/onsets/BPM/pitch/centroid). Drop prediction e per-band hits = roadmap. Ideia `--signal` OSC espelha nosso MIDI-out — validar se.shader-side mapping virar dor real. |
| [swayamsgit/beat-to-shader](https://github.com/swayamsgit/beat-to-shader) | WebGL+WebAudio: spectral-flux onset, BPM estimate, **build/drop detection**, mood readout. | Onset por fluxo espectral + BPM implementados; build/drop detection = futuro. |
| [syedjafri06193/Audio-Reactive-Shader-Playground](https://github.com/syedjafri06193/Audio-Reactive-Shader-Playground-proj) | Insights valiosos: **banda log e media (nao soma)** — soma faz treble dominar por construcao; **dois smoothing constants** (cor vs batida — um so nao serve aos dois); onset por fluxo normalizado por energia com threshold adaptativo; beat tracking com **confianca honesta**. | Ja tnhamos `u_bands[12]` log-espacado com media, onset pulse separado do smoothing de bandas, threshold adaptativo (`_fluxAvg*1.5`). Pitch confidence segue o mesmo principio. |
| [anwaraliahmad/staccato](https://github.com/anwaraliahmad/staccato) | Uniform `onset` decai (como nosso `u_onset`), `spectrum(t)`/`echo(t)` helpers, `frequency[512]`. | Contrato de uniforms compativel; `u_bands[12]` cobre o papel de spectrum(). |
| [sandner-art/Audio-Shader-Studio](https://github.com/sandner-art/Audio-Shader-Studio) | Tabela de uniforms Web Audio: `u_audioLevel/u_bassLevel/u_trebleLevel/u_spectralCentroid/u_beatDetected/u_onsetDetected/u_beatCount`. | Nomes diferem (snake_case do projeto) mas cobertura equivalente; `u_beat_count` nao implementado (marginal). |
| [CaYatur/SoundVisualizer](https://github.com/cayatur/soundvisualizer) | Captura WASAPI loopback de saida do sistema + mix de multiplas fontes + painel de analise profundo. | Nossa captura e waveIn (entrada). **Loopback de saida (WASAPI) e gap real** para VJ que recebe audio do DJ software — documentado como limitacao. |
| [paulrobello/audio-viz-1](https://github.com/paulrobello/audio-viz-1) | AnalyserNode 2048 + bandas + centroide + beat por fluxo; usuario cola shader GLSL com uniforms fixos. | Mesmo modelo de contrato fixo de uniforms — validado. |

**Conclusao da curadoria:** a arquitetura (pipeline unico -> uniforms
normalizados -> presets globais) esta alinhada com openVJ/NyrexVJ/fosfora.
Deltas conscientes: parameter mapping arbitrario por shader (precisaria de
schema novo — o contrato fixo ja cobre o caso de uso), gate-mode por efeito,
build/drop detection, pitch por YIN (autocorrelacao basta para uniforms),
captura loopback WASAPI de saida.

### Curadoria visual — motivos pre-colombinos (2026-12-09, modo `precolombian`)

Pesquisa de referentes VISUAIS feita antes do rewrite do shader generativo
(regra de ouro aplicada a decisao de design nao trivial). Fontes:

| Fonte | O que foi observado | Como foi aplicado |
|---|---|---|
| [Museo Chileno de Arte Precolombino — Chakana](https://www.precolombino.cl/) | Chakana = cruz andina de bracos com **3 degraus por lado**, simetria quadripartita, circulo central (sol); nao e um losango liso — os degraus sao horizontais e escalonados. | `chakana(uv)` procedural: perfil de borda por degraus + ponta, mascara por quadrante. |
| [Smarthistory — Nasca lines](https://smarthistory.org/) | Linhas de Nasca sao **traços continuos finos** em escala paisagistica, bordas de pedras; espiral de Nasca = **duas familias de semicírculos concentricos deslocadas**. | `nascaZigzag(uv)` = tracos finos de linha; motivo "spiral" usa familias de arcos deslocados. |
| [Bridges — labyrinths/spirals research](https://archive.bridgesmathart.org/) | Espiral quadrada (square spiral) como motivo universal pre-colombino/Andino; repeticao modular por celula. | `squareSpiral(uv)` = espiral quadrada por celula com rotacao por indice. |
| [Klüver/Lewis-Williams — form constants](https://www.researchgate.net/)(Bressloff et al., striate cortex) | Arte entoptica classifica-se em **4 classes**: reticulas/favos (honeycomb), teias (cobweb), tuneis/funis (tunnel/funnel), espirais — base neurologica das visoes xamanicas andinas. | `entoptic(uv)` implementa as 4 classes selecionadas por hash da celula; tunel centrado no centroide corporal (`u_kinect_cx/cy`). |
| Wari (Bolivia) campo axadrezado | Motivo textil/geoglifo de tabuleiro xadrez repetido — preenchimento modular. | `wariChecker(uv)` = campo axadrezado por celula. |
| Iconografia Moche/Nasca/Maya/Inca | Felinos, aves, serpentes, antropomorfos estilizados — leitura em silhueta e traco, nao fotorrealismo. | `serpent()` = serpente estilizada Moche revelada por presenca; `andean()` = paleta (umber, ocre, terracota, vermelho profundo, turquesa, azul-maia, preto/branco). |

**Conclusao:** a paleta saiu de gradientes genericos para a rampa de pigmentos
de museu (ocres/terracota/turquesa/azul-maia sobre fundo umber) e os motivos
passaram de abstratos para geometria documentada — releitura respeitosa,
nao caricatura (criterio de aceitacao do spec).

### Curadoria — arquitetura de saida multi-tela (2026-12-09, Gate A)

Pesquisa antes de mexer no modo console/output (regra de ouro). Fontes:

| Fonte | O que foi observado | Coerencia com o Vj_S0le_0 |
|---|---|---|
| [Resolume — Output Setup](https://resolume.com/support/output-setup) | "Fullscreen" envia a saida para o display escolhido; a interface permanece no monitor principal. Setup exige extended desktop (nao mirror). | Nosso `--wall --wall-screens=0,1 --wall-console=0` reproduz exatamente isso: janela une as telas, chrome confinado ao console screen, programa limpo no outro display. |
| [Resolume — Screens (Advanced Output)](https://resolume.com/support/en/screens) | Cada "screen" = uma saida fisica; video nunca e duplicado para o projetor "confuso" — 1 output = 1 frame. Syphon/Spout/NDI como saidas virtuais. | Equivalente: nossas `wall.Screens` + NDI sender ja cobrem saida virtual. |
| [Resolume Forum — dual screen](https://resolume.com/forum/viewtopic.php?t=6459) | Caso classico do usuario: "quero mixar enquanto o video sai em fullscreen no outro monitor" — resposta oficial: Fullscreen -> Display 2, monitor principal fica sendo console. | Mesmo fluxo que implementamos; o erro comum e mandar fullscreen para a tela errada e perder a UI (temos fallback: `W` desliga wall). |
| [MadMapper — Outputs tab](https://docs.madmapper.com/madmapper/6/6.-outputs) | Saida = destino final do pipeline; buffers off-screen para compositar antes do output; safety masks globais por output. | Nosso modelo: composition FBO -> viewport unico (console mode) ou celulas por tela; mask global seria equivalente ao `OutputTransform`/mapping. |
| [MadMapper FAQ/forum](https://madmapper.com/madmapper/faq) | Multiplos projetores = multiplos outputs autonomos; erro comum: fullscreen cobrindo a tela da interface — a UI deve ficar na tela principal. | Reforca: console screen = tela do operador; demais telas = so programa. |

**Conclusao:** a arquitetura "janela unica sobre a uniao das telas + chrome
confinado ao console screen + programa limpo nos demais displays" e o
padrao Resolume/MadMapper — ja implementada como `wall.ConsoleScreen`.
**Gap identificado:** Resolume tem decks preview/program com TAKE
(experimental -> program); nosso app nao tem staging — toda alteracao na
composicao sai ao vivo imediatamente. Registrado como limitacao; um
"preview scene" verdadeiro e feature de fase futura (ver ROADMAP).

### Adendo — Program Out dedicado (2026-12-09)

Complemento da curadoria multi-tela: alem do console-screen (janela unica),
 softwares profissionais tambem oferecem **saida dedicada** — janela
exclusiva de programa em fullscreen no display de destino:

| Fonte | O que foi observado | Aplicacao |
|---|---|---|
| Resolume Output > Fullscreen > Display N | Saida dedicada por display; a janela de interface nunca e bloqueada pela saida. | `ProgramOutWindow`: borderless/topmost/sem cursor/taskbar no display escolhido; UI permanece na tela 1. |
| Padrao "clean feed" de video mapping | Saida = somente composicao final, sem HUD; render em resolucao do output, nao da janela de UI. | Composition FBO passa a renderizar em `program_out.width/height` (native/HD/QHD/UHD) independente do tamanho da janela; present faz aspect-fit (letterbox) no preview. |
| Limitacao conhecida | GPUs/GL contexts separados nao compartilham texturas trivialmente (SharpGL/WPF nao expoe share lists). | Feed via readback PBO ping-pong do framebuffer de composicao — mesmo caminho do NDI/monitores, mas por frame. Custo: ~8 MB/frame em 1080p; UHD sai mais pesado (otimizacao futura: frame-skip ou DXGI share). |

### Adendo 2 — Output transform estendido (rot/mirror/crop) (2026-12-09)

Pesquisa antes de estender o `OutputTransform` (regra de ouro):

| Fonte | O que foi observado | Aplicacao |
|---|---|---|
| [Resolume — Transform](https://resolume.com/support/en/transform) | Transform (posicao/escala/rotacao/anchor) e aplicado por clip/layer/group **e a composicao inteira**; o widget edita direto no monitor. | Nosso `OutputTransform` e o equivalente composition-level: scale/offset ja existiam; rotation/mirror/crop completam o conjunto Resolume-style. |
| [Khronos — General OpenGL: Transformations](https://wikis.khronos.org/opengl/General_OpenGL%3A_Transformations) | NDC [-1,1] -> janela via viewport; modelview/projection se aplicam a `ftransform()` em shaders GLSL 120. | O transform e feito em **vertex space** (quad NDC calculado em C#), nao por matriz GL — mesmo resultado, sem depender de `glRotatef`/`glOrtho` deprecated. |
| [LearnOpenGL — Framebuffers](https://learnopengl.com/Advanced-OpenGL/Framebuffers) / [RasterTek FBO](https://www.rastertek.com/gl4linuxtut25.html) | Todo render target exige `glViewport` no tamanho do alvo; textura FBO e "render output armazenado em imagem". | `RenderProgramPresent` faz bind do `_programPresentFbo` + viewport no tamanho do program-out antes do blit transformado — padrao identico ao mirror master/monitores. |

**Conclusao:** a arquitetura (transform no present, FBO dedicado para o
program-out, viewport por alvo) segue o padrao da industria. O bug
encontrado na validacao era estado GL local (unidade de textura ativa /
caminho fixed-function vs shader composto), nao conceitual — corrigido
roteando o blit transformado pelo `_compositeProgram` quando disponivel.

### Adendo 3 — Máscaras poligonais no UV remap (2026-12-09)

Pesquisa antes de implementar máscaras poligonais reais (regra de ouro —
o schema `AdvancedMaskData.Polygon` ja existia, mas o bake usava so o
bounding rect):

| Fonte | O que foi observado | Aplicacao |
|---|---|---|
| [MadMapper — Masking tutorial (PDF)](https://madmapper.com/files/04-Masking.pdf) | Mascara = path livre desenhado pelo artista; **Alt+click adiciona ponto, Delete remove ponto selecionado**, right-click alterna Bézier; stack de layer masks com invert. | Mesmo modelo de interacao: vertices arrastaveis no stage, `+`/`-` no inspector para adicionar/remover pontos. Béziers ficam fora de escopo (poligono linear). |
| [NawsMapper (Rust/wgpu)](https://github.com/faradox/NawsMapper) | Formas livres: "click an edge to add one, drag points" — edicao direta de vertices/arestas no stage. | `mask-add` insere o ponto medio da **aresta mais longa** (deterministico); vertices magenta arrastaveis sobre o quad deformado. |
| [Khronos Forums — Polygon Masking](https://community.khronos.org/t/polygon-masking/69096) | Padrao classico: rasterizar a mascara numa textura alpha e `discard` no fragment. | Preferimos avaliacao analitica no shader (even-odd + distancia a aresta para feather) — sem upload de textura por slice e sem FBO extra; cadeia UV bake ja e por frame. |
| [MadMapper — MadSDF.glsl](https://docs.madmapper.com/madmapper/6/14.-technical-notes/glsl-shader-functions-reference) | Comunidade usa SDF para formas 2D nítidas; poligono arbitrario continuaria precisando de rasterizacao. | SDF nao se aplica a poligono arbitrario do artista; even-odd e a escolha direta. |

**Conclusao:** interacao segue MadMapper/NawsMapper (vertices + add/del);
render usa point-in-polygon analitico em GLSL 120 — mesmo truque do
`glPolygonStipple` moderno, sem textura intermediaria. Limite de 32
vertices por slice (uniform array) e documentado; poligonos maiores sao
truncados no upload.

### Adendo 4 — Homografia inversa + coerência output↔monitor (2026-12-10)

Pesquisa antes de corrigir o bug "OUTPUT LIVE não encaixa com o Display 2"
e a causa raiz do slice invisível (regra de ouro):

| Fonte | O que foi observado | Aplicacao |
|---|---|---|
| [McGill 557 — lecture 16 Texture mapping](https://cim.mcgill.ca/~langer/557/16-slides.pdf) | Texture mapping por projeção: "for each pixel in the image projection of the polygon, use the **(inverse) homography** to compute the corresponding texel position" — o shader precisa da homografia **tela→textura**, não da direta. | `AdvancedOutputMath.TryComputeInverseHomography` resolvia a DLT no sentido UV→NDC apesar do nome; corrigido alimentando as correspondências trocadas (NDC como fonte, quadrado unitário como destino) — mesmo resultado de inverter a matriz 3x3, sem segunda inversão numérica. |
| [Resolume Forum — "set preview monitor to display advanced output?"](https://resolume.com/forum/viewtopic.php?t=11535) | No Resolume o output monitor mostra a master texture **antes** do Advanced Output — limitação conhecida e documentada pelo próprio Joris (Res 4 não muda a fundação). | Nosso caso é diferente por design: o card COMPOSITION é rotulado "o que está saindo no projetor", então a referência correta é o **frame apresentado** (composição + output transform), não a textura intermediária. Resolume valida a leitura de que monitor de saída deve espelhar o programa, não o pré-processamento. |
| [CMU — Projective Mappings for Image Warping](http://www.cs.cmu.edu/%7Eph/869/www/notes/proj/proj.pdf) | "The inverse of a projective mapping is a projective mapping" — a matriz inversa existe e é única (adjunta/determinante). | Confirma que trocar src/dst na DLT produz exatamente H⁻¹; não é aproximação. |

**Conclusao:** o bug era de direção matemática (homografia direta alimentada
onde o shader espera a inversa — todo fragment caía no `discard` de UV fora
de [0,1]) e de fonte de captura (monitor lia o FBO pré-transform). Ambos
corrigidos na fonte, não com workaround visual.

### Adendo 5 — Viewport GL confinado a um container dedicado (2026-12-10)

Pesquisa antes de corrigir o bug "menus/painéis aparecem sobre o LIVE
OUTPUT" (regra de ouro):

| Fonte | O que foi observado | Aplicacao |
|---|---|---|
| [SharpGL — OpenGLControl.xaml.cs](https://github.com/dwmkerr/sharpgl/blob/master/source/SharpGL/Core/SharpGL.WPF/OpenGLControl.xaml.cs) | O controle faz `gl.SetDimensions(w,h)` + `Viewport(0,0,w,h)` com o **seu próprio RenderSize** no `Loaded`/`SizeChanged` — ou seja, o viewport GL é sempre o retângulo do controle, não o da janela. | Move-lo para dentro da célula `LiveOutputArea` (Grid `*` da coluna central) faz o viewport encolher junto — sem código extra de viewport. |
| [CodeProject — OpenGL in .NET Getting Started](https://www.codeproject.com/Articles/749543/OpenGL-in-NET-Getting-Started) e [OpenTK/WPF integration](https://www.codeproject.com/Articles/5378432/OpenGL-and-WPF-Integrating-an-OpenGL-Window-inside) | Todos os exemplos hospedam o controle GL dentro de um container de layout (Grid/DockPanel cell); a alternativa de janela GL "por cima" exige clipping manual e fica "glued" à área designada — reinventar isso em WPF não compensa. | O padrão da comunidade é exatamente o que foi aplicado: GL como filho da área de vídeo, painéis como irmãos no Grid — nunca `RowSpan` sobre a janela toda. |

**Conclusao:** o bug era arquitetural — `OutputLayer` com `RowSpan=3`
desenhava o GL atras de todos os paineis e a coluna central ficava vazia.
A correcao segue o padrao SharpGL/WPF: controle dentro do proprio
retangulo de video. Os overlays de mapping (`GetOverlayRegions` /
`SyncOverlayHitRects`) ja clipavam em `LiveOutputArea` — agora o rect
coincide de fato com o viewport GL.

### Adendo 6 — Video-to-particles (modo generativo `particles`) (202612-10)

Pesquisa antes de reescrever o modo `particles` (era um campo abstrato de
orbita; pedido: "transform any video to particles — webcam"):

| Fonte | O que foi observado | Aplicacao |
|---|---|---|
| [cyborg-garden/lighteater](https://github.com/cyborg-garden/lighteater) | "Turn video and sound into flowing particle visuals": camera -> matte -> nuvem de particulas; fontes de mate incluem luma/edges/motion; templates `portrait`/`textured` usam as cores reais do frame. | Particulas amostram posicao+cor do frame no seu "lar"; gate por luma esconde areas escuras (equivalente ao matte-luma). |
| [trusch/echo](https://github.com/trusch/echo) | ~100k particulas GPGPU: estado em ping-pong RGBA16F, spring-to-home + impulse de toque, optical flow do video vira vento. | Adoptamos spring-to-home implicito: offset radial por particula que cresce com `u_beat`/`u_onset`/Kinect e volta pelo decaimento exponencial do beat — sem ping-pong de estado (GLSL 120 nao tem transform feedback; um FBO extra por particula seria overkill para o look VJ). |
| [kjellr/fragment](https://github.com/kjellr/fragment) | "Particles sample pixel positions and colors from an uploaded image/video; cursor scatters them; they spring back." | Mesma ideia: cor = `texture2D(u_video, home)`, posicao = home + offset procedural. |
| [naughtyduk/particlesGL](https://github.com/naughtyduk/particlesGL) | DOM/video -> particulas com deslocamento por mouse e "velocity-based interactions". | Dispersao dirigida por reatividade (audio+Kinect+beat) em vez de mouse — coerente com o pipeline reativo do app. |
| [tomjohndesign/shadercam stipple](https://github.com/tomjohndesign/shadercam) | Stipple GPU: densidade de pontos rastreia luminancia do video. | Gate `smoothstep` na luma = densidade proporcional ao brilho do frame. |

**Decisao de arquitetura:** em vez de GPGPU real (echo), o modo usa uma
passada fragment-shader O(1)/pixel — cada pixel resolve a celula da grade
que o contem e avalia o disco da particula daquela celula. O frame de video
chega via `u_video`: `RenderModule` re-renderiza a ultima media desenhada
(`_genVideoSrc`, setado em `DrawLayer`) num FBO snapshot
(`_genVideoFbo`, RGBA8 no tamanho do viewport) — `DrawLayer` ja trata
BGRA/NV12 e letterbox, entao o snapshot e pixel-coerente com a saida.
Custo: 1 quad extra por pass generativo, apenas para modos que declaram
`u_video`. Sem fonte de video, `u_video_on=0` cai num fallback abstrato.
### Adendo 7 - Encoding de fonte, BOM, LF/CRLF e o pin de System.Drawing.Common (2026-12-10)

Pesquisa antes de corrigir a corrupcao de encoding e o alerta de CVE (regra de ouro):

| Fonte | O que foi observado | Aplicacao |
|---|---|---|
| [Git - gitattributes](https://git-scm.com/docs/gitattributes) | `text` normaliza para LF **no indice** a cada checkin; `eol` escolhe o estilo no working tree (`eol=crlf` so tem efeito se `text` ou `text=auto` estao setados). **"Set to string value auto": se o arquivo ja estava no Git com CRLF, nenhuma conversao e feita** - ou seja, `text=auto` sozinho NAO normaliza um indice ja inconsistente; para isso precisa `git add --renormalize .`. | `.gitattributes` com `* text=auto` + `*.bat/*.ps1/*.cmd text eol=crlf` (cmd.exe quebra com LF em `goto`/labels), e um `git add --renormalize .` para konsertar o indice. O indice do repo estava com 83 LF / 18 CRLF / 1 misto. |
| [Microsoft Learn - Breaking change: System.Drawing.Common only supported on Windows](https://learn.microsoft.com/en-us/dotnet/core/compatibility/core-libraries/6.0/system-drawing-common-windows-only) | Desde o .NET 6 o pacote e Windows-only: em macOS/Linux dispara `TypeInitializationException` com `PlatformNotSupportedException` por dentro (o `libgdiplus`). O proprio guidance aponta SkiaSharp/ImageSharp para quem precisa cross-platform. | O CVE so e acionavel em Unix, e o app e Windows-only - mas o pin explicito impede que um build multiplataforma futuro herde o 4.7.0. |
| [GitHub Advisory GHSA-rxg9-xrhp-64gj](https://github.com/advisories/GHSA-rxg9-xrhp-64gj) / [Snyk](https://security.snyk.io/vuln/SNYK-DOTNET-SYSTEMDRAWINGCOMMON-3063427) | CVE-2021-24112 (RCE ao parsear arquivos graficos), faixa vulneravel `>=4.0.0 <4.7.2` e `>=5.0.0 <5.0.3`, primeira versao corrigida 4.7.2. "This vulnerability only impacts systems running non-Windows". | `SharpGL.SceneGraph` exige `System.Drawing.Common` **exatamente 4.7.0**; pin em 9.0.23. |
| [MSVC Warning C4819](https://learn.microsoft.com/en-us/cpp/error-messages/compiler-warnings/compiler-warning-level-1-c4819) / [C4819 em UTF-8 sem BOM](https://stackoverflow.com/questions/27544958/warning-c4819-in-visual-studio-c-2013-express-utf8-files-without-bom) | Sem BOM o MSVC assume a **codepage do sistema** (CP1252 aqui); um caractere fora dela gera C4819. A solucao canonica e a flag `/utf-8`, que fixa UTF-8 para fonte e execucao. | `build.bat` do KinectBridge passou a compilar com `/utf-8` - o `main.cpp` tem 6 em-dashes (U+2014) que o CP1252 leria errado. |
| [PowerShell 5.1 Parser Bug: Failure to Parse UTF-8 (No BOM) Script](https://learn.microsoft.com/en-us/answers/questions/3850223/powershell-5-1-parser-bug-failure-to-parse-utf-8-n) e [Get-Content garbles UTF-8 without a BOM](https://dev.to/rootoffork/powershell-51-get-content-garbles-utf-8-without-a-bom-the-mojibake-happens-on-the-read-3aep) | **Windows PowerShell 5.1 le um script sem BOM como a ANSI do sistema** (1252 aqui) - todo acento ja vem estragado antes do script rodar. A Microsoft recomenda **UTF-8 COM BOM** para scripts. | `package-portable.ps1` (24 chars nao-ASCII) e `vj-test.bat` (3) estavam sem BOM: o primeiro gerava o `LEIA-ME.txt` com mojibake dentro do pacote portable. Ambos ganharam BOM. Scripts com non-ASCII **exigem** BOM; os que so tem ASCII nao precisam. |
| [MS Learn - dotnet list package](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-list/package) | `dotnet list package --vulnerable --include-transitive` reporta a faixa da **cadeia de resolucao**, nao o que vai para o artefato. | No build `net9.0-windows`, o `System.Drawing.Common.dll` real vem do **runtime pack WindowsDesktop** (9.0.2326.52207, corrigido); o 4.7.0 do NuGet nunca chegava ao bin. O pin segue valendo para silenciar o scanner e blindar um futuro build multiplataforma. |

**Achado de campo (nao e artefato de console):** o `LEIA-ME.txt` dentro de
`dist/VjS0le-portable/app` (build de 08/12) estava de fato com mojibake
("Dependencias" virando "Dependencias" com acento trocado), porque o
`package-portable.ps1` sem BOM era lido por PS 5.1 como ANSI antes de escrever
o arquivo. Isso corrige a suspeita de que 54 arquivos "corrompidos" (detectados
por leitura direta de byte) estavam tous - **55 dos 56 hits eram artefato do
console PowerShell 5.1**, que decodifica UTF-8 sem BOM como ANSI. A contagem
real de mojibake no repositorio era **1 arquivo** (`KinectBridge/main.cpp`).

**Conclusao:** a corrupcao nao era "UTF-8 corrompido no repo" e sim **um
arquivo reescrito pela ferramenta errada** (leu como Windows-1252, gravou como
UTF-8, prependeu BOM). A defesa correta nao e normalizar tudo as custas, e sim:
(1) `.gitattributes` para o indice ficar consistente, (2) `/utf-8` no MSVC,
(3) BOM nos scripts com non-ASCII, e (4) **teste de regressao** que falha se
qualquer fonte virar UTF-8 invalido, ganhar BOM, ou trouxer a sequencia de
mojibake - `SourceEncodingTests`.
### Adendo 8 - Fase 14.2: webcam_motion (frame-diff) e sinais de tracking -> uniforms (2026-12-10)

Pesquisa antes de implementar a fonte `webcam_motion` e o consumo dos sinais
(regra de ouro):

| Fonte | O que foi observado | Aplicacao |
|---|---|---|
| [TouchDesigner - Blob Track TOP](https://derivative.ca/UserGuide/Blob_Track_TOP) | "Reducing the resolution of the input image can greatly improve performance while still giving accurate tracking"; dois workflows: SimpleBlobDetector (sem fundo conhecido, mais lento) e **Background Subtraction** (com segundo input = fundo, muito mais rapido). Implementado sobre OpenCV. | Adoptamos o caminho "background subtraction" simplificado: grade 80x60 (vs 160x120 do PianoModule — bem abaixo do recomendada "quarter resolution" do forum) + absdiff frame-a-frame. Sem OpenCV, sem fundo estatico: o "fundo" e o frame anterior, que e o que importa para movimento ao vivo. |
| [TD forum - Blob Tracking Performance](https://forum.derivative.ca/t/blob-tracking-performance/10916) | Sugestao da comunidade para tracking barato: "drop the input video down to a low res grid of pixels ... use video differencing to check if there is a change" em vez de blob tracking completo quando so se quer presenca/energia. | Exatamente o que `webcam_motion` faz: nao detecta blobs/retangulos — so energia de dif por celula -> presence/motion/centroide. Suficiente para modular shaders. |
| [TD forum - Preparing a camera signal for Blobltracking](https://forum.derivative.ca/t/preparing-a-camera-signal-for-blobltracking/241808) | Pipeline recomendado: monocromo -> Luma Level -> (opcional) Blur/Threshold/Difference TOP; "6 Frames delay cache as reference" e imagens para background subtraction. | Nossa grade grey ja e luma; threshold fixo (diff>=14/255) faz o papel do Luma Level/Threshold; sem blur (custo) — o block-average do downsample ja suaviza. |
| [TD forum - TRACK PEOPLE + SHADER MAPPING](https://forum.derivative.ca/t/track-people-shader-mapping/11087) | Kinect CHOP "can output values in UV space, which you can use to position things in GLSL by passing it into the shader via the uniforms" — tracking corporal alimenta shaders via uniforms. | Validou o desenho `u_tracking_*`: sinais normalizados 0..1 + centroide como uniforms nos 3 caminhos de shader (custom .fs/.isf, generativo, wall por celula). |
| [Resolume forum - Mapping osc from Kinect](https://resolume.com/forum/viewtopic.php?t=9060) | Fluxo tipico Kinect->Resolume e via **OSC externo** (programas terceiros enviam OSC; Arena faz map). | Rejeitado: nosso app ja tem o sensor dentro — uniforms internos + CCs MIDI diretos evitam uma ponte OSC/processo extra (menor latencia, menos um ponto de falha). Registrado como alternativa caso se queira interoperar com software externo no futuro (Fase 19). |

**Fontes in-repo reutilizadas:** `PianoModule` (mesmo frame-diff 160x120 + `PixelsBgra` peek sem roubar frames do renderer — compartilhamos a mesma `IMediaSource` via `MediaModule.Resolve`, entao tracking e piano podem coexistir na mesma camera sem abrir device duplo) e o padrao `u_kinect_*` -> `u_tracking_*`.

### Adendo 9 - BlobTrack (@V1su4rt): nucleo de blobs -> BlobTrackerCore (2026-12-10)

Fonte: projeto BlobTrack fornecido pelo usuario (app web/PWA de tracking de
movimento por camera, sem identificacao de pessoas nem profundidade). Ideia
adaptada ao `webcam_motion` — apenas as partes compativeis com a arquitetura.

| Pec ca do BlobTrack | O que foi observado | Aplicacao no Vj_S0le_0 |
|---|---|---|
| Fundo aprendido | Cada pixel comparado com fundo aprendido (nao frame-a-frame) — resolve fantasma de cenario e objeto parado grudento | `BlobTrackerCore._bg`: EMA por pixel; aprende rapido (4%/frame) so onde NAO ha diff + deriva global lenta (0.8%) em todos + deriva minima (0.04%) em pixels mudados (anti dif cronico sem "salvar" o sujeito —objeto parado segue detectado por ~minutos, melhor para presenca em VJ que a absorcao de 8 frames do original) |
| BFS em componentes | Pixels vizinhos agrupados em manchas (blobs) apos limiar | BFS 4-vizinhanca sobre mascara 80x60; grade bem abaixo dos 320x180 do benchmark original (4x menos pixels -> custo desprezivel) |
| Associacao de IDs | Mantem IDs de blobs entre quadros | Assoc. gulosa por centróide (max dist 0.15 normalizado, um previo por blob); sem predicao/trilhas — suficiente p/ "blob mais forte"; trilhas completas = upgrade futuro documentado |
| Limites de area | minAreaRatio=0.00025 (piso 6px), maxAreaRatio=0.72 | Adotados literalmente: MinArea=6, MaxAreaRatio=0.72 |
| Buffers reutilizados | "meta: nao criar trabalho por pixel em cada quadro" | Todas as estruturas (_bg/_mask/_queue/_labels/_prevBlobs) alocadas no ctor; zero alloc por frame; sorting insertion n<=16 |
| Limiar de sensibilidade | Threshold ajustavel na app | Threshold=14/255 fixo no core (equivalente ao nosso diff anterior); exposicao via settings = melhoria futura |
| ROI / rede de blobs / perfis de aparelho / Web Audio / gravacao / PWA | Especificos do app web/mobile | NAO adotados — sem equivalente/coerencia com o Vj_S0le_0 desktop WPF/GL; rede entre centros de blobs poderia virar overlay futuro (registrado em Sugestoes) |

**Validacao:** 7 testes unitarios do core (aprendizado de fundo, blob unico/
duplos, min-area, IDs estaveis, absorcao de parado, reset) + smoke live
30s com webcam real (blobs 2-6 detectados, fps saudavel).

### Adendo 10 - Hot-plug de displays: program-out re-target por DeviceName (2026-12-10)

Fontes consultadas ao investigar o gap de hot-unplug do program-out:

| Fonte | O que foi observado | Aplicacao no Vj_S0le_0 |
|---|---|---|
| StackOverflow #35006524 (WPF keep maximized on screen switch) | Reagir a DisplaySettingsChanged imediatamente falha; resposta deve ir para o Dispatcher com prioridade baixa para rodar depois que o OS assenta | `OnSystemDisplaySettingsChanged` -> `Dispatcher.BeginInvoke(..., Background)` antes de re-resolver telas |
| dotnet/wpf issue #9042 | Monitores desligados podem derrubar render thread (UCEERR_RENDERTHREADFAILURE) com D3DImage; workaround = ouvir DisplaySettingsChanging/Changed | Nao aplicavel diretamente (program-out usa WriteableBitmap, nao D3DImage; GL e' SharpGL/OpenGL), mas reforca a necessidade de re-resolver no evento em vez de confiar em estado stale |
| SciChart blog "Window Positioning and DPI in WPF" | Bounds/posicao em pixels fisicos; dividir por DPI scale por monitor; MoveWindow como alternativa a Left/Top | `ShowFullscreenOn` ja divide por `DpiScaleAt` — reuso no retarget; sem mudanca necessaria |
| Resolume forum t=20248/t=17969/t=10538 | Indices de display do OS mudam entre reboot/hotplug de forma imprevisivel — dor conhecida da industria; workaround de hardware = EDID manager | Persistir `screen_device` (DeviceName estavel, ex. \.\DISPLAY5) alem do indice; resolver por nome primeiro, indice so' como fallback |
| OutputModule.OnDisplaySettingsChanged (interno) | Ja re-aplica a janela principal no evento — o gap era so' o program-out | Novo handler no MainWindow cobre o program-out; OutputModule inalterado |

**Bug corrigido:** program-out nao reposicionava/reabria quando um display
saia ou entrava — a janela ficava stale no desktop virtual e o feed podia
cair na tela errada. Agora: DeviceName persistido, suspensao quando o alvo
some (nunca cobre o console no meio de um set) e reabertura automatica na
reconexao.

**Bug 2 (hot-unplug real, 2026-12-10):** com cabo HDMI de verdade o app
congelou na desconexao — log parou em "Display settings changed" dentro do
callback do OutputModule, antes do Apply completar. Reproducao por
`displayswitch /internal`+`/extend` NAO congela (topologia muda limpa) —
a diferenca e' o teardown do driver/GPU em cabo real, que dispara varios
WM_DISPLAYCHANGE enquanto o monitor ainda esta sendo desmontado. Correcao em 3 camadas:
(1) `DispatcherTimer` 750ms coalescente em OutputModule E MainWindow —
so' tocamos geometria depois que a topologia assenta; (2) hook Win32
WM_DISPLAYCHANGE (0x007E) no ProgramOutWindow via HwndSource que chama
SetWindowPos p/ primaria ANTES do WPF media layer processar o monitor
morto — decisivo: sem isso deadlock total (0 CPU); com isso, cabo real
validado (suspend->reopen, feed volta sozinho). Teste A sem program-out
provou que o gatilho e' janela WPF no display fisicamente removido.
Padrao consagrado: subclassing de wndproc p/ interceptar mensagens antes
do framework (mesma familia do workaround da issue dotnet/wpf #9042).


## Adendo 10 — Arbitragem USB webcam×kinect + recuperacao de drivers (2026-12-10)

Fontes consultadas antes de implementar:

- **Microsoft Learn — PnPUtil command syntax** (learn.microsoft.com/windows-hardware/drivers/devtest/pnputil-command-syntax):
  `/restart-device`, `/disable-device`, `/enable-device`, `/scan-devices`.
  "Administrator rights are required for most PnPUtil commands" — confirma que
  o app NAO pode reiniciar drivers silenciosamente; o maximo e' helper elevado.
- **Microsoft Q&A — CM_Reenumerate_DevNode/CM_Disable_DevNode as user**:
  CM_* retornam CR_ACCESS_DENIED (51) sem admin; "Run as Administrator" resolve.
  Mesma conclusao: sem elevacao, impossivel.
- **Depthkit forums + ElBruno blog + Nathan Brooks (OpenNI drivers)**:
  quedas/intermitencia do Kinect por USB selective suspend e "Allow the computer
  to turn off this device to save power" sao causas documentadas ha anos.
  Mitigacao: powercfg USB selective suspend = Disabled (incluida como flag
  -NoSelectiveSuspend no kinect-recover.ps1).
- **Amethyst Docs (Kinect troubleshooting)**: E_NUI_NOTPOWERED tbem ocorre por
  instalacao de driver corrompida (dispositivos "unknown" no Gerenciador) —
  o kinect-recover.ps1 cobre com restart-device + scan-devices.
- **libfreenect2 troubleshooting**: adaptador AC dedicado e' obrigatorio;
  quedas sob stream = energia/banda insuficiente — coerente com a validacao
  local (standalone ~650MB/20s ok; webcam+kinect simultaneos = NOTPOWERED).

O que foi aplicado: arbitragem por "ultimo pedido vence" no MediaModule.Resolve
(webcam:* x kinect:* exclusivos —Validatei que Resolve so' roda em rebuilds,
nunca por frame, entao nao ha thrash) + skeleton bridge cedendo ao USB com
retomada automatica (KinectModule.UsbCompetitorActive poll + DeviceClaimed
pre-emptivo) + tools/kinect-recover.ps1 elevado + botao REC no painel.

O que foi rejeitado: "kinect prioridade fixa" (sources ficam em cache entre
cenas — bloquearia webcam para sempre apos o primeiro uso do Kinect);
arbitragem por timestamp/janela (Resolve ja' e' o sinal de demanda);
reinicio de drivers silencioso no app (impossivel sem admin — UAC obrigatorio).

### 2026-12-10 — reescrita dos shaders da biblioteca sobre o contrato reativo

- **Ghost Arcade — Making ISF shaders** (ghostarcade.live/docs/contribute/shaders):
  convencao de uniforms de audio reativo (audioLevel/audioBass/audioBeat...) e,
  principalmente, a regra de **idle fallback** — "give each one an idle fallback
  such as max(audioBass, 0.25); keeps moving in silence". Aplicado: todo shader
  da biblioteca mantem movimento proprio com fontes desligadas.
- **ISF Documentation — Audio Visualizers / Data Types** (docs.isf.video):
  audio chega como textura imagem nos hosts ISF reais; nosso app usa uniforms
  escalares (contrato proprio coerente com o pipeline 2D existente) — mantido,
  pois ja cobre bands+onset+centroid+pitch+tracking, mais rico que o padrao.
- **Derivative/TouchDesigner — Audio Reactive & Motion Controlled Visuals**:
  TD injeta bands/motion como uniforms no GLSL TOP — mesmo padrao adotado
  (u_audio_*/u_kinect_*/u_tracking_*), confirmando que a arquitetura de
  uniforms escalares e a via dominante em VJ software.

### 2026-12-10 — u_video nos shaders custom + efeitos video-pointcloud/datamosh

- **TouchDesigner — "Convert any Video to Point Clouds" / Okamirufu POPs
  tutorial / Derivative "Interactive Particles (webcam+kinect)"**: a tecnica
  canonica e' amostrar o frame por celula de grade e emitir pontos cujo
  tamanho/posicao vem da luminancia/profundidade do pixel — adotado em
  video-pointcloud.fs (raio ~ luma^0.75, cor = chroma do proprio frame,
  parallax por centroide = pseudo-3D "depth through brightness").
- **Grow Labs — "Depth Through Brightness" (Three.js)**: pixels mais
  brilhantes = mais perto — base do mapeamento luma->tamanho do ponto.
- **douglasgoodwin/shader-playground (stipple renderer) + Hodgin magnetic
  particles**: em fragment shader nao da' pra simular particulas; a
  aproximacao e' grade multi-escala + raio por luminancia + jitter hash —
  exatamente a estrutura do nosso point cloud.
- **ISF spec / Ghost Arcade**: video entra como input "image"/textura;
  nosso equivalente e' o sampler u_video (mesmo _genVideoFbo dos generativos,
  letterboxed) — decisao de nao duplicar pipeline de snapshot.
- **Datamosh/VJ glitch**: shear horizontal por fatias + split RGB por
  onset e movimento — padrao consagrado em resolume/datamosh; implementado
  em video-datamosh.fs com hash por linha e janelas de tear.

### Instalações interativas & watchdog (Fase 15, 2026-12-10)

| Recurso | O que foi observado |
|---|---|
| [Dougu Watchdog](https://dougu.dev/watchdog.en) | Processo externo vigia app por PID/janela/**heartbeat UDP**/HTTP/file-mtime; mata+reinicia; backoff 30s→5min em falhas repetidas; scheduled uptime e boot no startup. Inspirou o canal de heartbeat e o backoff. |
| [interactiveimmersivehq/Stalker](https://github.com/interactiveimmersivehq/Stalker) | Watchdog p/ TouchDesigner: heartbeat por TCP do projeto, restart em stall, screenshot+log no crash, reboot após crashes repetidos. Padrão "app emite sinal de vida". |
| [pixeldestrukt/vj-show](https://github.com/pixeldestrukt/vj-show) | Player generativo unattended: schedule avança por **show-time de timer, não por frames** — janela oculta/throttled não perde o ritmo. Aplicado no SchedulerModule (relógio de parede). |
| [Exaplay 3 docs](https://docs.exaplay.one/v3.5/workflows/installations) | Auto-Heal: estado de playback salvo continuamente, watchdog service reinicia e **retoma de onde parou**; scheduler open/close; kiosk = 1 PC + auto-restart + Ethernet. |

### Iluminação / DMX / Art-Net / sACN / ESP32 (Fase 16, 2026-12-10)

| Recurso | O que foi observado |
|---|---|
| [Art-Net 4 spec (art-net.org.uk)](https://art-net.org.uk/downloads/art-net.pdf) | OpDmx `0x5000` LE, header 18B: `"Art-Net\0"` + opcode + protVer 14 + sequence + physical + universe (15-bit: Net<<8 \| SubNet<<4 \| Universe) + length BE + payload. UDP 6454. Port-Address válido 1–32767 (0 deprecado p/ compat sACN). Sequence=0 desativa reorder. |
| [Exaplay 3 — Art-Net/DMX](https://docs.exaplay.one/v3.5/features/artnet-dmx) | Confirma layout do OpDmx; envia só até o maior canal escrito (par, 2–512) — nós enviaremos 512 fixo por simplicidade/determinismo. |
| [ANSI E1.31-2018 (sACN)](https://tsp.esta.org/tsp/documents/docs/E1-31-2018.pdf) + [sacn-unofficial Packet-Structure.pdf](https://docs.rs/crate/sacn-unofficial/latest/source/documentation/Packet-Structure.pdf) | 3 PDUs ACN aninhados (root→framing→DMP), cada um abrindo com flags-and-length `0x7xxx` (12 bits = resto do pacote), proto `0x0004`, CID UUID, priority default 100; framing carrega universe 32-bit + sequence; DMP carrega universe 16-bit + start code 0 + length 513 + slots. UDP 5568; multicast 239.255.x.y derivado do universe ou unicast. Big-endian em tudo. |
| [KromaDMX — sACN explained](https://kromadmx.app/protocols/sacn/) | Universes sACN são 1–63999 (diferente do Art-Net 0–32767). |
| [skyplayser/VJ-LINK](https://github.com/skyplayser/VJ-LINK) + [wiki-desk](https://skyplayser.github.io/VJ-LINK/wiki-desk.html) + [wiki-connections](https://skyplayser.github.io/VJ-LINK/wiki-connections.html) | **Par direto do projeto** (VJ controlado por mesa de luz — nós fazemos o inverso). Padrões aproveitáveis: (1) app se comporta como "fixture" — aqui o app é o **consolador** que envia DMX; (2) canais com start address e lista CSV patchável na mesa; (3) "só canais que mudam atuam" — overlap manual×DMX; (4) seleção de adaptador de rede p/ não vazar pacotes; (5) contadores de pacotes e valores vivos na UI. Escopo deles: master/strobe/scene/transição/tempo + 5 slots de cor + 4 layers — nosso equivalente: universos DMX com patches por fonte. |
| [WLED docs — E1.31/Art-Net](https://kno.wled.ge/interfaces/e1.31-dmx/) + [settings](https://kno.wled.ge/features/settings/) | **ESP32 = WLED**: recebe Art-Net/sACN nativo, modo DMX "Multi RGB" empacota 170 px RGB/universe; start universe + DMX start address + timeout; recomenda ≤3 universes p/ 40fps fluido; sACN unicast por IP se 1–2 controllers, multicast p/ vários. DDP também suportado (adiado). |
| [PixDrive — WLED Art-Net/sACN setup](https://pixdrive.studio/en/wled-art-net-sacn-setup/) + [ESP32-Artnet-Node-receiver](https://github.com/mdethmers/ESP32-Artnet-Node-receiver) | Confirma "Multi RGB": 3 canais/px consecutivos; universes por output; pixels/fixture p/ copiar em tiras; universe Art-Net conta de 0, sACN de 1 — pegadinha clássica de patch. |
| [Resolume/VJ consoles — DMX out](https://resolume.com) (conhecimento consolidado) | Prática de mesa: Art-Net/sACN unicast ao IP do node dongle (Art-Net→DMX físico tipo ENTTEC/Open DMX); DMX físico direto exige dongle USB-serial — no MVP o serial é best-effort (break/MAB não é trivial via SerialPort). |

**Decisões de escopo F16 (registradas em DECISIONS.md):** app mantém até 4
universos DMX de 512ch em runtime; patches persistidos mapeiam fonte
(const/áudio/tracking/cena) → canal com remap in/out; outputs Art-Net +
sACN + serial best-effort a ~40 Hz; pixel maps leem `ProgramFramesReady`
(program-out BGRA) e empacotam RGB p/ modo "Multi RGB" do WLED — cobre o
"ESP32" do roadmap sem protocolo novo.

### Profundidade / RealSense / tracking por depth (Fase 17, 2026-12-10)

| Recurso | O que foi observado |
|---|---|
| [librealsense — C# wrapper (GitHub)](https://github.com/IntelRealSense/librealsense/blob/master/wrappers/csharp/readme.md) + [dev.intelrealsense.com/docs/csharp-wrapper](https://dev.intelrealsense.com/docs/csharp-wrapper) | Wrapper oficial é P/Invoke fino sobre `realsense2.dll`; exige a lib nativa ao lado do app. Exemplos: `Pipeline`/`WaitForFrames`/`DepthFrame.GetDistance`. |
| [librealsense issue #13281 — nuget package](https://github.com/IntelRealSense/librealsense/issues/13281) | **Intel removeu os collaterals C# do SDK desde a 2.54.1** — sem pacote oficial atualizado; hoje = build from source ou wrappers da comunidade (`DotNetWrapper.Intel.RealSense` no NuGet, alvo .NET 7+). Reforça a decisão de bridge nativa em vez de referência gerenciada. |
| [TouchDesigner — Kinect TOP](https://docs.derivative.ca/Kinect_TOP) + [Kinect Azure TOP](https://docs.derivative.ca/Kinect_Azure_TOP) | Paridade de modos confirmada: Color/Depth/RawDepth/Infrared/PlayerIndex/ColorPointCloud — os mesmos 7 do nosso bridge. TD expõe depth como textura 0–1 (Kinect2: metros até 8.191); Azure/Orbbec exigem SDK nativo próprio — mesmo padrão bridge. |
| [TouchDesigner — Kinect CHOP](https://docs.derivative.ca/Kinect_CHOP) | Skeleton em "depth space" (depthu/depthv/tz) — possível incremento futuro: expor joints do `KinectModule` em coordenadas de profundidade p/ shaders. Near Depth Mode (40cm vs 80cm) anotado. |
| [TD forum — "Kinect projection body tracking"](https://forum.derivative.ca/t/kinect-projection-body-tracking-question/4709) | Prática consagrada: threshold/chroma-key sobre o depth p/ isolar o corpo (equivalente ao nosso `rawdepth` + sinais de presença por cobertura). |

**Decisões de escopo F17 (registradas em DECISIONS.md):** fonte
`kinect_depth` = sinais absolutos de proximidade sobre o stream `kinect:*`
em cena (nunca abre hardware — single-owner/USB); RealSense e demais
câmeras de profundidade **adiadas até haver device físico**, com o padrão
bridge KFB1 como caminho de integração.

### Point Cloud / volumetria (Fase 18, 2026-12-10)

| Recurso | O que foi observado |
|---|---|
| [ProceduralPixels — "3D particles with no CPU code, no meshes, no instancing"](https://www.proceduralpixels.com/blog/grid-based-particles-in-fragment-shaders-implementation-and-optimization) | Técnica canônica de partículas em fragment shader: `cellID=floor(uv*cells)`, `cellUV=fract`, hash por célula, disco com `smoothstep`, movimento animado por seno+hash — mesma estrutura do nosso modo `particles`, estendida com projeção 3D. |
| [grigM/ISF-shaders — Point_Tunnel_Xlt3R8.fs](https://github.com/grigM/ISF-shaders-collection/blob/master/Point_Tunnel_Xlt3R8.fs) | Point cloud em "túnel": camadas de anéis com offset senoidal, `pointSize` por distância, fade por profundidade — referência de atenuação size/alpha por z. |
| [Okdalto — GLSL Volumetric Rendering (gentle)](https://okdalto.github.io/en/glsl-volumetric-rendering-gentle/) + [Of Shaders & Triangles — Raymarching Clouds](https://blog.42yeah.is/rendering/2023/02/11/clouds.html) | Raymarch volumétrico = passo fixo + densidade fbm +Beer-Lambert/transmittance com early-out. Adiado: ~10-20× o custo do modo atual; a névoa domain-warped cobre a estética por ~5% do custo. |
| [douglasgoodwin/shader-playground](https://github.com/douglasgoodwin/shader-playground) (já referenciado) | Luminance→Z depth landscape com órbita — mesma família do `video-pointcloud.fs`; o modo generativo `pointcloud` é a versão procedural (sem vídeo). |

**Decisões de escopo F18 (registradas em DECISIONS.md):** modo generativo
`pointcloud` em fragment shader (partículas 3D por célula + órbita de
câmera + névoa volumétrica barata); RGBD real (`kinect:rgbd`) e textura
`u_depth` para shaders ficam pendentes de bridge/hardware.

### Interoperabilidade / OSC (Fase 19, 2026-12-10)

| Recurso | O que foi observado |
|---|---|
| [TouchDesigner Docs — OSC Out CHOP](https://docs.derivative.ca/OSC_Out_CHOP/) | OSC sobre UDP; bundles com timetag; send-on-change para reduzir tráfego — nosso `/vj/gen/mode`, `/vj/scene/name` e `/vj/gen/enabled` só emitem na troca, mesmo padrão. |
| [AbletonOSC](https://abletonoss.github.io/abletonosc-doc/) | Convenção `/live/<track>/<device>/<param>` com args tipados f/i/s — valida o esquema de endereços hierárquicos `/vj/<domínio>/<sinal>` adotado. |
| [TDAbletonOSC](https://docs.derivative.ca/TDAbletonOSC_TOP/) + [OSC 1.0 spec](https://opensoundcontrol.stanford.edu/spec-1_0.html) | OSC 1.0: strings NUL-terminated + pad 4, typetags, `#bundle` com timetag — implementado no codec puro `OscPacket` (decode achata bundles). |
| [kevinraymond/fosfora](https://github.com/kevinraymond/fosfora) | Engine VJ Rust/wgpu com NDI/Spout/Syphon + MIDI/OSC — confirma OSC como protocolo comum VJ↔externo (Spout/Syphon ficam como bridges futuras). |

**Decisões de escopo F19 (registradas em DECISIONS.md):** ponte OSC
bidirecional UDP (sinais `/vj/*` out + comandos in roteados aos módulos);
NDI/MIDI/Art-Net já existiam — OSC cobre TD/Ableton/Blender/Resolume.
Spout (Windows) e Syphon (macOS) exigem bridges nativas e ficam pendentes.

### Barramento de sinais (Fase 21, 2026-12-10)

| Recurso | O que foi observado |
|---|---|
| [solemanuel-create/Circle-000 — `src/cvModel.h`](https://github.com/solemanuel-create/Circle-000/blob/master/src/cvModel.h) + `ofApp.cpp::updateSignals` | `CvSignals`/`CvEnvelope` portados 1:1 para `SignalBusCore`: energia (fração da máscara), densidade (área×3), velocidade do centróide (larguras de quadro/s×2), coerência entre zonas 3×2 (`1−CV/média×0,45`), ambiente (média móvel ~2s), `CvEnvelope` exponencial ataque 0,06s/decay 0,45s (zonas 0,9s). Leitura direta do código-fonte — fórmulas exatas, não aproximadas. |

### Video local com áudio / clip A/V (Fase 22, 2026-12-10)

| Recurso | O que foi observado |
|---|---|
| [TouchDesigner Docs — Audio Movie CHOP](https://docs.derivative.ca/Audio_Movie_CHOP) | O CHOP de áudio de filme **segue a posição do Movie File In TOP** (não tem transporte próprio): play/pause/seek/scrub do vídeo arrastam o áudio; parâmetro `Audio Sync Offset` compensa latência do Device Out. Inspirou o `VideoAudioBus`: janela de PCM cortada em `PositionSeconds` por frame — sync/seek/loop grátis, offset manual fica como pendente. |
| [Resolume — Preparing Media](https://resolume.com/support/en/preparing-media) | Recomendam áudio e vídeo em arquivos separados (clip A/V junta os dois no clip); análise FFT por clip/layer/composition dirige parâmetros — nosso equivalente: `audio_enabled` por layer alimenta o `AudioModule` único (análise global dos shaders). |
| [Resolume — Support/Clips](https://resolume.com/support/en/clips) | Clip = vídeo, imagem, áudio ou combinação; drag&drop de arquivos = o gesto que o file picker multiselect replica. |

## 2026-12-11 - Video mapping / máscaras (coerência de mapeamento)

### Fontes (comunidades / ferramentas / docs)
- MadMapper (GarageCube) - produto/docs (referência de mercado): bezier masking, curvas/arestas, mapeamento preciso por superfície/quad/mesh, scanner 3D. https://madmapper.com/ (proprietário)
- Resolume (Arena/Avenue) - docs/forum (comunidade grande de VJs): slice/layer masks, warping/transform, workflow de show ao vivo. https://resolume.com/ | https://forum.resolume.com/ (proprietário; DXV codec/ecossistema próprio)
- HeavyM - docs/produto: desenho de formas no mundo real, efeitos prontos. https://www.heavym.net/ (proprietário)
- Ghost Arcade (open source) - projection mapping/VJ: layer shape masks (retângulo/elipse/polígono livre), combinar máscaras, inverter, feather, paint mask; mesh warp com curvas Bezier (alças, Alt arrasta separado, duplo-clique endireita). Docs: https://ghostarcade.live/docs/projection-mapping | Repo: https://github.com/ghostarcade (licença: verificar no repo antes de reutilizar código; aqui usado só como referência de UX)
- HoloMapper - mesh warping, bezier, custom shapes, masks. https://holomapperstudio.com (proprietário)
- Isadora / IzzyMap (TroikaTronix) - bezier mapping slice (grade personalizável), máscaras com blend/feather/intensidade. https://support.troikatronix.com/support/solutions/articles/13000014931-isadora-getting-started-with-projection-mapping-izzymap- (proprietário)
- projection_mapper (p5.js, open source) - corner-pin warping + bezier masking; clique adiciona ponto, Shift+clique adiciona ponto/bezier, arrastar pontos/alças. https://github.com/dioptre/projection_mapper (licença: MIT - referência de interação; não copiar código, só padrão de UX)
- SMODE docs - método de máscara Bezier (Ctrl+clique adiciona ponto), feather nas bordas para suavizar sobreposição. https://doc.smode.io/userGuide/tutorialsAndHow-Tos/videoMapping/fbxMethod/index.html
- Comparativos/comunidade (contexto de prática): VJ Union https://vjun.io/zsabbir/madmapper-vs-heavym-vs-resolume-27ih ; Studio Z https://studio-z.ca/madmapper-vs-heavym-vs-resolume ; Reddit r/VIDEOENGINEERING, r/video_mapping, r/vjing (relatos de palco: máscara recorte de janelas/bordas, warping por superfície).

### O que isso significa para o Vj_S0le_0 (decisão de coerência)
- Máscara por superfície/fatia (slice) com polígono editável é o padrão de mercado (MadMapper/Resolume/Ghost Arcade/Isadora): pontos (nós) adicionáveis/removíveis para adaptar à forma real.
- **Estado atual no código (já existe):** máscara de slice = polígono com vértices arrastáveis, **+ adiciona nó** (no maior lado) e **- remove nó** (mín. 3), feather (suavização de borda). Grade/mesh de slice e máscara de superfície (none/rect/ellipse) também existem. (ver `Mapping/AdvancedOutputModule.cs`, `Render/RenderModule.cs`, UI MASK/+/−/FEATHER em `MainWindow.xaml`).
- **Lacunas de coerência profissional (próximos passos, sem quebrar o que existe):** (1) permitir adicionar nó no duplo-clique da aresta (além do +), seleção visível do nó; (2) opção de inverter máscara e máscara com curva Bezier/alças (como Ghost Arcade/IzzyMap) para superfícies curvas; (3) unificar nomenclatura PT (máscara/nós/suavização) e tooltip claro; (4) máscara por polígono também na superfície de mapping (hoje superfície = rect/ellipse) mantendo fallback; (5) persistência já existente no projeto - manter.
- **Regra de ouro:** adaptar antes de reescrever, integrar antes de duplicar; módulo opcional (desligado = sem máscara/pass-through), estado explícito/persistente, sem quebrar mixagem/contratos. Não copiar código de projetos terceiros: apenas padrões de UX; respeitar licenças (MIT/GPL/etc.) se algum dia houver reutilização.

## 2026-12-11 - Shaders/FX como camadas (modelo Resolume)

### Fontes (comunidades / docs / pr?tica)
- Resolume (manual/guia): composi??o por **camadas (layers)** empilhadas; cada camada toca 1 clip por vez (v?deo/?udio/source/generador) e as camadas se misturam (opacity/blend). Efeitos (FX) podem ser aplicados como **source/clip/layer/composition** e encadeados; permitem mixar/gerar conte?do ao vivo. https://resolume.com/ | https://resolume.com/support/en | manual PDF (layers/sources/effects): https://resolume.com/download/Resolume-4-Manual-English.pdf
- Comunidade VJ (pr?tica): organiza??o por layers facilita escolher e misturar efeitos/geradores com m?dia (v?deo/mp3) em performance. Refs de contexto: https://vjun.io/zsabbir/madmapper-vs-heavym-vs-resolume-27ih , https://kott.io/journal/resolume-vs-heavym-vs-touchdesigner-first-vj-software , Reddit r/vjing / r/VIDEOENGINEERING.
- TouchDesigner (refer?ncia de n?/generativo): sistema por operadores (flex?vel), mas curva maior; ?til como refer?ncia de "shader/FX como bloco" e n?o como UX alvo. https://derivative.ca/

### Decis?o (regra de ouro) para o Vj_S0le_0
- **Dire??o coerente:** tratar shaders/FX visuais como **camadas/blocos de efeito** organizados (stack por layer), podendo combinar com **m?dia do usu?rio** (v?deo/imagem) e reagir ao **?udio** (mp3/mic) ? no esp?rito do Resolume, mas sem copiar c?digo.
- **Estado atual (n?o quebrar):** hoje existe 1 shader global (overlay) + generativo por m?dulo (`shader.enabled` schema v7; generativo em `RenderModule/Generative`) e layers de m?dia/c?mera/Kinect. Isso funciona e ? pass-through quando desligado.
- **Evolu??o planejada (adaptar antes de reescrever):** (1) FX/shader **por layer** (efeito aplicado ? layer) e/ou layer de tipo "efeito/generador" no stack, com opacity/blend/enable igual ?s outras; (2) biblioteca/picker de efeitos organizado (nome/categoria/preview) em vez de ciclo cego; (3) manter compat: projeto antigo com 1 shader global vira equivalente (1 FX) ao migrar; (4) desligado = neutro (pass-through), estado expl?cito/persistente, sem quebrar mixagem/contratos. N?o reescrever o render: integrar no pipeline existente (composi??o -> FX -> sa?da).
- **Risco a medir:** custo GPU por FX por layer (um pass extra por efeito); manter fallback/limite e medir FPS (regra de performance).

## 2026-12-14 — SL3000, Enttec Open DMX e perfis de ParLed 7ch (bug: ParLeds sem reação)

| Recurso | O que foi observado |
|---|---|
| [Sourlight — SL3000 (site oficial)](https://sourlight.com.br/sl3000) | Interface USB/DMX de 512 canais com isolação galvânica; **compatível com o padrão Enttec Open DMX**. Não é DMX USB Pro. Isso explica por que o LED da interface piscava (havia tráfego serial) mas os ParLeds não reagiam: estávamos enviando o frame Pro (`0x7E, 6, len, ..., 0xE7`) a 115200 8N1 para um dispositivo que espera DMX cru. |
| [ENTTEC — DMX USB Pro User Manual / LED status](https://support.enttec.com/user-manuals/dmx-usb-pro) | No Pro, LED piscando = dados DMX ativos; fixo = erro; apagado = idle. Referência usada para interpretar o relato "o SL3000 tem sinal" como "serial viva, protocolo errado". |
| [ENTTEC — DMX USB Pro API (PDF)](https://cdn.enttec.com/pdf/assets/70304/70304_DMX_USB_PRO_API.pdf) | Message 6 = `Output DMX packet`; framing `0x7E`, label, length LSB/MSB, payload com start code, `0xE7`. Confirma que esse formato pertence ao **Pro**, não ao Open DMX. |
| [ENTTEC — Open DMX USB datasheet](https://cdn.enttec.com/pdf/assets/70303/70303_OPEN_DMX_USB_DATASHEET.pdf) + [Open DMX USB (produto)](https://www.enttec.com/product/dmx-usb-interfaces/open-dmx-usb/) | Open DMX = 512 canais via FTDI em modo serial; sem firmware/API de label — o host gera o break/MAB. Configuração de porta usada pelos projetos de referência: **250000 baud, 8N2, sem handshake**. |
| [node-dmx/dmx issue #93](https://github.com/node-dmx/dmx/issues/93) + [QLC+ `enttecdmxusbpro.cpp`](https://github.com/mcallegari/qlcplus/blob/master/plugins/dmxusb/src/enttecdmxusbpro.cpp) + [MagicQ/Enttec USB notes](https://wyhinton.github.io/2026/09/18/MagicQ-To-Enttec-DMX-USB-Pro-Via-ArtNet) | Drivers FTDI precisam de `clearRts()` após abrir a porta: RTS/DTR configurados antes do `Open()` podem não ser aplicados. Por isso o `LightingModule` limpa RTS/DTR depois de abrir e usa `Handshake.None`. |
| [Open Fixture Library — Stairville LED PAR 64 (7ch)](https://open-fixture-library.org/stairville/led-par-64) | Mapa 7ch **diferente** do pressuposto: `1=R, 2=G, 3=B, 4=Macro, 5=Speed/Strobe, 6=EffectMode, 7=Dimmer`. Mostra que "7 canais" não define ordem — daí o perfil `RGB7B`. |
| [Daslight forum — Ledpar problems](https://forum.daslight.com/viewtopic.php?t=912&view=print) + [Cameo CLMFXBAREZ DMX table (PDF)](https://adamhall.s3.amazonaws.com/media/MARKEN/CAMEO/CLMFXBAREZ/CLMFXBAREZ_Cameo_DMX_Control_Table_EN.pdf) | Em ParLeds comuns, valores altos em canais de macro/strobe ativam **auto-programa/stroboscópio** e podem ignorar RGB. Consequência direta: o antigo "Teste FIXO = todos 255" era inválido em 7ch; efeitos precisam ficar em 0. |
| [Showtec Par64 LED Q4 RGBA manual (PDF)](https://chinnicks.com/wp-content/uploads/2019/11/Showtec-Par64-LED-120Z-Q4-RGBA-User-Manual.pdf) | Channel 7 = Strobe; canais de intensity/efeito precisam estar "open" para RGB aparecer. Reforça a regra de nunca usar 255 cego em canal desconhecido. |

## 2026-12-14-editor — adicionar aparelhos/parâmetros na UI e descobrir endereço

| Recurso | O que foi observado |
|---|---|
| [QLC+ — Add/Edit Fixtures (docs oficiais)](https://docs.qlcplus.org/v4/fixture-manager/add-edit-fixtures) | O operador escolhe **Universe**, **Address** (primeiro canal), nome e modo ao adicionar fixtures; várias instâncias do mesmo tipo recebem endereços consecutivos. Base para os campos "Uni/End. inicial/Qtd" da subjanela DMX. |
| [QLC+ — Modes (Fixture Definition Editor)](https://docs.qlcplus.org/v4/fixture-definition-editor/modes) + [Channels](https://docs.qlcplus.org/v4/fixture-definition-editor/channels) | Na aba *Channels* o usuário coloca os canais **na ordem que o aparelho entende** e define faixas de valor/capacidades. Justifica o mapa editável por slot (`Dim/R/G/B/...` + fonte + faixa) em vez de um perfil fixo compilado. |
| [QLC+ — Fixture Browser (v5)](https://docs.qlcplus.org/v5/fixtures-and-functions/fixture-browser) | "Channels" é definido pelo **Mode** e é somente-leitura quando o fixture tem modos; para *generic/dimmer* sem modos o usuário define a quantidade. Separamos `Mode/Channels` de `Patch/Address` no catálogo. |
| [GrandMA2 — Adding fixtures to the show](https://help.malighting.com/grandMA2/en/help/key_patch_add_fixtures.html) + [GrandMA3 — What are Fixtures](https://help.malighting.com/grandMA3/2.4/HTML/patch_what_are_fixtures.html) | **Fixture Type + Mode** definem o footprint de canais; **Patch** é o endereço DMX. "Propriedades do fixture vivem no patch" — mesma lógica adotada: editar endereço não recria o aparelho. |
| [GrandMA2 — Anatomy of a Fixture Type](https://help.malighting.com/grandMA2/en/help/key_adv_fixture_anatomy.html) | Perfis de canal podem ser **criados/editados pelo usuário** (*Select DMX Profile* → Graph Editor). Referência direta para o modo `Custom` com funções editáveis. |
| [ETC — About RDM](https://etcconnect.com/webdocs/controls/colorsource_onlinehelp/en/Content/HelpAboutRDM.html) + [Unilighter — Discovery RDM](https://unilighter.cc/info/course/module-01/lesson-05) | RDM descobre aparelhos na linha e permite ler/alterar endereço inicial e modo. **Não aplicável ao SL3000** (Open DMX, sem RDM); fica como gate da Lumikit Pro2 RDM. |
| [SweetCare — DMX Troubleshooting Guide](https://www.sweetwater.com/sweetcare/articles/dmx-troubleshooting-guide/) + [OnStage Lighting — DMX Fault Finding](https://www.onstagelighting.co.uk/lighting-equipment/stage-lighting-control/dmx-fault-finding-and-fixing-dmx-problems/) | Quando só alguns aparelhos respondem, a causa típica é endereço/patch errado ou air-gap/terminação no cabo. Daí a sonda por bloco: isolar o endereço antes de culpar o protocolo. |
| [nightfall-lightdesk (GitHub)](https://github.com/stewartadam/nightfall-lightdesk) + [stageLX (GitHub)](https://github.com/BlueJayLouche/stageLX) + [ASLS Studio (GitHub)](https://github.com/ASLS-org/studio) | Projetos open-source fazem patch visual de fixtures, perfis editáveis e `DmxChannelMap` pré-computado por fixture (sem lookup de string por tick). Confirma que mapa por fixture é estrutura comum; o pré-compute é melhoria futura (hoje o mapa é lido só ao gerar patches). |

**Aplicado:** `channel_map` por fixture + tabela editável na subjanela DMX, sonda `StartProbe/StopProbe` no `LightingModule`, botoes `Testar endereco/Proximo/Parar`. RDM ficou pendente até testar a Lumikit Pro2.

**Aplicado:** `sl3000` passou a `serial` raw (250000/8N2 + break/MAB), com migração automática de projetos salvos; `lumikit_pro2_rdm`/`generic_dmx` seguem em `enttec_pro` até confirmação física. Catálogo de fixtures ganhou perfis `RGB7` e `RGB7B`; teste FIXO e patches audio-reativos passaram a respeitar canais de efeito. Fontes acima são as que orientaram a correção — não houve "chutar valores".

## 2026-12-14-dmx-thread — I/O DMX fora da thread de render (vídeo × iluminação)

| Recurso | O que foi observado |
|---|---|
| [QLC+ — DMX USB plugin rework](https://github.com/mcallegari/qlcplus/issues/1771) + [QLC+ `enttecdmxusbopen.cpp`](https://github.com/mcallegari/qlcplus/blob/master/plugins/dmxusb/src/enttecdmxusbopen.cpp) | O rework do plugin DMX USB do QLC+ tornou a transmissão **assíncrona**: o engine de show agenda frames e um sender dedicado escreve na porta — serial/USB bloqueante não roda no thread de UI/engine. É o mesmo padrão adotado aqui (`Lighting-DMX`). |
| [Open Lighting Project — `ThreadedUsbSender`](https://github.com/OpenLightingProject/olp/tree/master/libs/libusb) | A biblioteca de envio DMX USB do OLP já usa uma thread dedicada para writes seriais; corrobora que DMX512 a ~40 Hz com break/MAB é trabalho de I/O thread, não de render loop. |
| [gunim-dmx (GitHub)](https://github.com/omersayadi/gunim-dmx) + [stampzilla `opendmx_linux`](https://github.com/stampzilla/opendmx_linux) | Implementações Enttec Open DMX geram break/MAB no host via serial em ~250000 8N2; documentam que o timing é software e tem jitter — aceitável para DMX, mas reforça que o write não deve disputar CPU/thread com vídeo ao vivo. |
| [Resolume forum — DMX output frame rate](https://forum.resolume.com/) | Comunidade VJ trata DMX como canal de controle de ~40 Hz; quando interface serial/USB satura, o sintoma relatado é exatamente travamento do preview/output — valida a separação vídeo×iluminação. |

**Aplicado:** `LightingModule` publica `SenderFrame` imutável na render thread e a thread `Lighting-DMX` executa Art-Net/sACN/serial (break/MAB incluído). Nenhum protocolo mudou; SL3000 continua raw Open DMX. Bug correlato: `u_audio_bands[12]` passou a ser cacheado no passe de shader custom.


## 2026-12-14-mix — mistura aditiva por canal DMX (RGB reativo)

| Recurso | O que foi observado |
|---|---|
| [QLC+ Documentation — Channels (Fixture Definition Editor)](https://docs.qlcplus.org/v4/fixture-definition-editor/channels) | Canais têm **precedência HTP/LTP** — a consola resolve um único valor por canal antes de enviar DMX. Não existe "dois masters" somando no mesmo byte; a combinação acontece na lógica de funções/cenas. |
| [QLC+ forum — Multiple functions to one single DMX channel](https://www.qlcplus.org/forum/viewtopic.php?t=16031) + [prosoundweb — DMX channels](https://forums.prosoundweb.com/index.php?topic=170171.0) | "Channels cannot overlap" — dois endereços no mesmo canal físico recebem o mesmo dado; para comportamento diferente é preciso endereço distinto. Reforça que a mistura RGB tem que acontecer **antes** do byte, no software. |
| [nightfall-lightdesk / stageLX / ASLS Studio (GitHub, já citados)](https://github.com/stewartadam/nightfall-lightdesk) | Patch visual de fixtures com `DmxChannelMap` pré-computado por fixture — mesmo modelo "um valor final por canal"; a soma de fontes é resolvida na geração do mapa/valor. |

**Aplicado:** `LightingPatch.Combine="add"` — patches aditivos somam sobre a base do frame com clamp 0..255, em duas fases determinísticas (replace → add), zerados a cada Update para nunca acumular. Usado no retune dos ParLEDs: LOW→Dim+R, MID→violeta (R+B), HIGH→branco/amarelo (RGB).


## 2026-12-14-dmx-smooth — fade attack/release na saída DMX ("distorcer" dos LEDs)

| Recurso | O que foi observado |
|---|---|
| [Aputure — What is DMX Smoothing](https://help.aputure.com/en/education/what-is-dmx-smoothing) | Fixtures Aputure têm "DMX Smoothing" com modos Off/Smooth/Super Smooth/Feather aplicado **sobre os valores DMX recebidos** — Super Smooth interpola ~0,5 s. Mostra que suavizar no lado do controlador é prática de mercado, não gambiarra. |
| [Creamsource Vortex — DMX Implementation Tables](https://creamsource.com/wp-content/downloads/dmx-tables/CS_Vortex_DMX_V1.1.pdf) + [Micro DMX tables v1.2](https://knowledge.creamsource.com/hubfs/CS_MicroColor_DMX_V1.2.pdf) | "DMX Smoothing: OFF / SMOOTH (2 frames) / SUPER SMOOTH (4 frames)"; refresh ideal 40–44 Hz; interpolação **não afeta o response time** percebido em fades longos. Cross-check do nosso output a 40 fps. |
| [ETC — LED fixture fades instead of snapping (Zero Count)](https://support.etcconnect.com/Source_Articles/ETC/Fixtures/ColorSource/My_LED_Fixture_Fades_Instead_of_Snaps_When_Turned_Off_in_a_Zero_Count) | ETC descreve o mesmo algoritmo que implementamos: **mudança grande aplica rápido, mudança pequena aplica devagar** — smoothing interno do fixture para curvas suaves. Nós fazemos o equivalente no consolador (attack rápido / release lento). |
| [ADJ — Fix stepped/choppy dimming](https://support.adj.com/kb/a/fix-stepped-or-choppy-dimming-at-low-percentages) | "Dimmer delay/stage mode" suaviza transições entre valores DMX — mesmo conceito de fade por canal. |

**Aplicado:** `LightingSettings.smoothing` (0–0,95) → `ApplyOutputSmoothing` no `LightingModule`: buffer `_smoothed` float por universo com attack ~8 ms e release ~60 ms escalados por `1+s*19` (s=0.5 ⇒ attack ~86 ms / release ~645 ms). Só a saída DMX é suavizada — `audio.smoothing` e os shaders ficam intocados (isolamento vídeo × luz). Slider `SMOOTH` na seção `// LIGHT`. Bug correlato corrigido: a sonda de endereço deixava canais não patchados travados no último valor — footprint da sonda agora é zerado quando ela expira.


## 2026-12-14-dmx-bands — bandas LOW/MID/HI dedicadas + sensibilidade

| Recurso | O que foi observado |
|---|---|
| [Audio Reactive Visuals — band energy practice](https://github.com/topics/audio-reactive) + docs de AnalyserNode/WebAudio | Prática comum em VJ/instalação: energia por banda deve ser **comparável entre bandas** — soma bruta favorece a banda mais larga (aqui MID ~7× LOW). Normalizar por largura (densidade) ou ponderar é o padrão; tom puro precisa de resposta própria → híbrido RMS+pico. |
| [QLC+/consoles — intensity vs. effect separation](https://docs.qlcplus.org) | Separar "força" (intensidade/sensibilidade) de "suavização" (fade) é o modelo das mesas: dois controles independentes — virou `SENS` × `SMOOTH`. |

**Aplicado:** `LightingBandAnalyzer` (max(RMS, pico²), 20–250/250–2000/2000–8000 Hz) só na iluminação; `lighting.sensitivity` escala fontes reativas sem tocar `const`/`manual`.


## 2026-12-15-ui-arquitetura — inventário de UI + referências de layout de VJ/software visual

Inventário automatizado da UI atual (parser do `MainWindow.xaml` + `MainWindow.xaml.cs`),
base para a reorganização proposta na seção 4 do README.

| Recurso | O que foi observado |
|---|---|
| [Resolume — Decks](https://resolume.com/support/decks) + [Resolume — Clips (Column Triggering)](https://resolume.com/support/en/clips) | **"A layer is a horizontal row of clip slots"** e **"A column is a vertical row of clip slots. Then you can play them all at the same time by triggering the column, using the column itself as the trigger."** Valida o modelo Layer(linha) × Column(coluna) com a **coluna como trigger** — a base do item I2. |
| [Resolume 4 Avenue & Arena Manual (PDF)](https://resolume.com/download/Resolume-4-Manual-English.pdf) | A Composition tem **3 layers × 10 colunas + faixa de saída inferior** (A/B/M) e **controles por layer** (`X, B, S, M, A, V, Add` — exclusive, blend, solo, mute, áudio, vídeo, add). Valida: (a) controles com **escopo por layer**, nunca duplicados sem rótulo (item I3); (b) a faixa de performance fica **logo abaixo das layers**, não no rodapé da janela. |
| [Ableton Live — Session View](https://www.ableton.com/en/manual/session-view/) + [Live Concepts](https://www.ableton.com/en/manual/live-concepts/) | **"Each vertical column, or track, can play only one clip at a time"**; *"one usually places clips that should play alternatively in the same Session View column, and spreads out clips that should play together across tracks in rows, or what we call scenes"*. Valida o grid de **random access** (grade) como padrão de mesa ao vivo, e o par **clip × cena**. |
| [MadMapper — Introduction to the User Interface (PDF, §5 Tool Panels)](https://madmapper.com/files/01-Introduction%20to%20the%20User%20Interface.pdf) | Painéis de ferramenta escolhidos por dropdown (**Scenes/Cues, Control List, Library, MadLight Recorder, DMX Monitor, Fixture Editor, Code Editor**) + botão **undock** (*"the panel will detach"*) + *"Keep this panel on top of other windows"*. Valida: (a) **um painel = uma tarefa** (item I1); (b) o padrão de mercado tem **`DMX Monitor` e `Fixture Editor` como painéis separados** — o mesmo recorte que o `LightingConfigWindow` faz no Vj_S0le_0. |
| [After Effects — Workspaces, panels, and viewers](https://helpx.adobe.com/after-effects/desktop/get-started/get-familiar-with-the-interface/workspaces-panels-viewers.html) | *"You can drag panels to new locations, move panels into or out of a group, place panels alongside each other, and undock a panel so that it floats in a new window above the application window"*; *"Workspaces are stored in XML files in the preferences folder"*; [Tooltorial — Reset, Save and Arrange Panels](https://tooltorial.net/after-effects/workspaces-reset-save-panels/) detalha **Reset to Saved Layout / Save Changes to this Workspace / Save as New Workspace**. Valida o item I5 (workspaces salvos + reset em 1 clique). |
| [TouchDesigner — Layout](https://derivative.ca/UserGuide/Layout) + [Pane](https://derivative.ca/UserGuide/Pane) | *"A Layout is made of one or more panes, each pane can contain a Network Editor, Viewer, Panel, etc."*; Layout Strip com **5 layouts padrão** (single, quad, vertical split, horizontal split, tri split) e layouts salvos **no próprio projeto** (`.toe`, `/local/layouts`). Valida o item I5 (workspace persistido com o projeto) e o I6 (pane split por layout, não porPosition livre). |
| [MCast Studio — Arrange the workspace as floating panels](https://mcaststudio.com/help/articles/floating-workspace/) + [restore workspace](https://mcaststudio.com/help/workflows/how-to-restore-workspace/) | Software de VJ contemporâneo: *"Move and resize panels, and group compatible panels as tabs in the same workspace"*, *"Save the arrangement through View > Workspace > Save Workspace"*, *"Load Workspace restores a saved arrangement. Reset Workspace restores the default arrangement"*. Valida o item I6 (flutuantes redimensionáveis, agrupáveis em abas) e o I5 (save/load/reset). |
| [WCAG 2.1 — Contrast (Minimum)](https://www.w3.org/WAI/WCAG21/quickref/) + [Labels or Instructions](https://www.w3.org/WAI/WCAG21/Understanding/use-of-color.html) | AA = 4,5:1 para texto normal (3:1 só para texto grande); cor **não pode ser o único sinal** de estado. Base do cálculo de contraste da paleta do app (medido: texto 16,6:1, ciano 10,7:1, magenta 5,7:1, `AccDim` **3,34:1 — reprova**) e do item I3 (rótulo **e** cor por escopo). |
| [QLC+ — Fixture Browser](https://docs.qlcplus.org/v5/fixtures-and-functions/fixture-browser) | Patch por **Universe / Address / Quantity / Channels**, com *Channels* derivado do **Mode** (não editável quando há modos). Mesma separação adotada no Vj_S0le_0: `LightingFixture.Mode` (footprint) × `StartChannel` (patch). |
| [grandMA2 — Adding fixtures to the show](https://help.malighting.com/grandMA2/en/help/key_patch_add_fixtures.html) | *"First number is the universe, second number is the DMX address"* (separados por ponto) e **Fixture Type + Mode** definem o footprint, enquanto o **Patch** define o endereço. Validou a convenção do export CSV do item de interop (`GrandMaInterop`): universo/endereço base 1, tipo+modo como identidade do aparelho. |

**Aplicado (nesta data):** nada foi alterado no layout — a seção 4 do README é
**proposta documentada**. O inventário medido (748 controles, 194 handlers,
1 código morto, `ChromeRight` com 127 controles, 144 tooltips de 748) e o cálculo
de contraste viraram a linha de base dos itens I1–I9.

---

## 2026-12-15-ui-clareza — PREVIEW/COMPOSITION, matriz e ajuda contextual

| Fonte | O que foi observado | Aplicação no projeto |
|---|---|---|
| [Resolume — Composition](https://resolume.com/support/en/composition) | *"The composition composites all your layers together, applies the final effects and then sends it to your screen."* (Advanced Output apenas recorta/warpa a composition). O botão Composition da interface *"will let you preview the composition, even when it's faded down"* — preview é visualização da composition, não um segundo grafo. | Confirma o contrato já implementado em `RenderModule.MirrorCompositionToMaster` (`RenderModule.cs:3259-3291`) e em `PreviewCompositionTests`: **PREVIEW = cópia espelhada da COMPOSITION**; COMPOSITION = programa que vai ao projetor/gravação/NDI. Rótulos e ajuda foram corrigidos para dizer isso. |
| [Resolume — Layers](https://resolume.com/support/en/layers) | *"We start at the bottom, with a blank canvas. Layer 1 is the first layer of paint... slowly adding more and more layers on top."* Colunas disparam clips em várias layers; opacidade/blend são por layer. | Matriz do inspector explicada explicitamente: **linha = layer (L01=fundo), coluna = cena**, ● = layer presente na cena; clique no cabeçalho ativa a cena, clique na célula seleciona a layer. |
| [Microsoft Learn — Tooltips (Windows apps)](https://learn.microsoft.com/en-us/windows/apps/design/controls/tooltips) | *"Use a tooltip to reveal more info about a control before asking the user to perform an action... Use sparingly... Don't use a tooltip to display text already visible in the UI... If the information is essential, put it directly in the UI."* | Tooltips só como suplemento; a semântica PREVIEW/COMPOSITION e da MATRIX foi para **rótulos inline + ajuda**, não escondida em tooltip. Contrato congelado em `UiLabelContractTests`. |
| [Resolume — Output Setup / Advanced Output](https://resolume.com/support/en/output-setup) (via índice oficial de suporte) | Saídas secundárias são configuradas por display; Advanced Output atua sobre a composition já pronta. | Reforça que `GO LIVE` é apenas o destino fullscreen da COMPOSITION e não uma troca de cena nem um "take" entre preview e programa. |

**Pesquisa adicional:** `websearch` falhou com HTTP 402 nesta sessão; as páginas acima foram lidas diretamente por `webfetch`. Não havia referência melhor para o contrato PREVIEW/COMPOSITION do que a documentação oficial do Resolume, que coincide com o código já existente — nenhuma reescrita de pipeline foi adotada.

---

## 2026-12-15-video-pasta — formatos MF e aspect Fit

| Fonte | O que foi observado | Aplicacao no projeto |
|---|---|---|
| [Microsoft Learn — Supported Media Formats in Media Foundation](https://learn.microsoft.com/en-us/windows/win32/medfound/supported-media-formats-in-media-foundation) | Containers nativos: ASF (.asf/.wma/.wmv), AVI, MP3, MPEG-4 (.m4a/.m4v/.mov/.mp4), 3GP, ADTS, WAVE, SAMI. Codecs: H.264, MPEG-4 Part 2, WMV7/8/9, MJPEG, DV. | O picker VIDEO LOCAL oferecia .wmv/.m4v que o MediaModule recusava -> placeholder instantaneo. Lista de VideoExts alinhada ao picker; WPF MediaPlayer segue como fallback para o que o MF rejeitar. |
| [Microsoft Learn — MKV support in Media Foundation](https://learn.microsoft.com/en-us/windows/win32/medfound/mkv-support) | MF reproduz MKV nativamente (Win10+): primeira track de video + primeira de audio; codecs suportados = H.264, MPEG-2, MPEG-1, MPEG-4, VC-1, etc. | .mkv passou a ser decodificado pelo caminho rapido MF em vez de virar MissingMediaSource. |
| [Microsoft Learn — Processing media data with the Source Reader](https://learn.microsoft.com/en-us/windows/win32/medfound/processing-media-data-with-the-source-reader) | SourceReader enumera/seta media types por stream; decode acontece quando se pede formato descomprimido. | Confirma que a arquitetura atual (MF SourceReader -> NV12/RGB32) ja e o caminho correto; nenhuma mudanca de pipeline necessaria. |


---

## 2026-12-15-layer-gen — shader generativo por layer (FBO privado)

| Fonte | O que foi observado | Aplicação no projeto |
|---|---|---|
| [Resolume — Support: Effects](https://resolume.com/support/en/6/effects) | Efeitos existem em 3 níveis — **clip, layer e composition** — e cada nível recebe a saída do anterior como textura de entrada ("You send this little program whatever is currently playing... it spits out the result back"). Plugins FFGL rodam em FBO/texture compartilhada com o host. | Valida o desenho "shader por layer = textura intermediária por layer": a layer-gen renderiza offscreen e compõe como quad — mesmo modelo mental do Resolume, sem reescrever o pipeline de fontes. |
| [Resolume Forum — FFGL plugin thread](https://resolume.com/forum/viewtopic.php?t=12880) | FFGL é "a framework that lets you create plugins for a FreeframeGL host... exchange parameter and texture data between your plugin and the host", usado por Resolume/VDMX/Isadora; efeito aplicado "on the clip, layer or composition level". | Confirma que "nível de aplicação" é o conceito certo — implementado como `LayerData.GenMode` (nível layer), análogo a `SceneData.GenMode` (nível cena/wall cell). |
| [Derivative — Feedback TOP](https://derivative.ca/UserGuide/Feedback_TOP) | O Feedback TOP usa um **Target TOP** e passa a saída dele como fonte quando ativado — feedback é uma relação FBO↔FBO dedicada (ping-pong), não um uniform. | Suporte à decisão de **rejeitar `feedback` por layer no v1**: o modo precisa do par ping-pong do passe global; replicar por layer multiplicaria FBOs sem demanda. |
| [TouchDesigner forum — GLSL TOP feedback / Num Passes](https://forum.derivative.ca/t/porting-from-c-cinder-fbo-ping-ponging/1742) | Ping-pong de FBOs é o padrão para feedback temporal em TD; `Num Passes`/`uTDPass` roda o shader N vezes por frame realimentando a textura anterior. | Confirma que nosso `DrawGenerativeFeedback` (par `_genFboIds`) segue o mesmo padrão; e que uniforms reativos + `u_time`/`u_seed` por layer são suficientes para os modos não-feedback. |
| [TouchDesigner — Layer Mix TOP](https://docs.derivative.ca/Layer_Mix_TOP) | Compositor de N layers com controles por layer (crop/scale/rotate/translate/opacity/blend) — ordem back-to-front, background plate opcional. | Nossa pilha de layers (rect + opacity + ordem de lista, último desenha por cima) é o mesmo modelo; o LAYER SHADER é só "mais uma fonte de pixels por layer". |
| [Resolume FFGL — issue #73 (FBO recreate por dimensão)](https://github.com/resolume/ffgl/issues/73) | Bug clássico: FBO recriado a cada frame quando as dimensões do preview e do layer diferem → memory leak de GBs. | **Lição aplicada:** nosso FBO por layer é keyed por `LayerData.Id` e só recriado quando modo/aspecto mudam (não por frame); dimensões clampadas (32–1024) e compartilhadas entre preview/composition porque o aspecto vem do rect normalizado, não do viewport. |

---

## 2026-12-15-fatima-c — modelo Arena: audição de cena + TAKE

| Fonte | O que foi observado | Aplicação no projeto |
|---|---|---|
| [Resolume — Composition/Decks (documentação de suporte)](https://resolume.com/support/en/) | O preview monitor do Arena mostra a textura real do que está "na fila" (on deck): clicar no **título** do clipe/cena abre preview, clicar na **miniatura** dispara live; a unidade de take é o clip/cena inteiro, não um draft de edições. Edições de layer (opacidade/efeitos) são por layer e valem imediatamente no que estiver sendo exibido. | Modelo adotado: `SceneModule.SetEditingScene` = "on deck" da cena; PREVIEW renderiza `EditingLayers` enquanto COMPOSITION segue na ativa; TAKE = `SwitchTo` explícito (botão TAKE →, teclas 1–9, OSC). Edições de layer redirecionadas para `EditingSceneIndex` — mesmo princípio "edição por layer vale na cena em exibição". |
| [OBS Studio — Studio Mode (`OBSBasic_StudioMode.cpp`)](https://github.com/obsproject/obs-studio/blob/master/frontend/widgets/OBSBasic_StudioMode.cpp) | Preview/Program é o padrão da indústria: transição explícita entre o que se prepara e o que vai ao ar. | Reforça a separação já decidida no ADR-002: TAKE nunca é implícito — só `SwitchTo` ativa. |

## 2026-12-15-live-deck — layout de monitores estilo mockup do usuário

| Fonte | O que foi observado | Aplicação no projeto |
|---|---|---|
| `mockups/vj-live-deck/index.html` (mockup fornecido pelo usuário) | Grid 48px/1fr/180px: topo = logo+LEDs+clock+BPM+PANIC; esquerda = SCENE/CLIP GRID; centro = monitor PREVIEW (topo) sobre monitor PROGRAM/OUTPUT (embaixo) com transport; direita = INSPECTOR + QUICK FX + GENERATIVE MODE chips; base = XY pad + faders + BPM + PANIC. | Layout adotado no centro: PREVIEW (imagem WPF) sobre PROGRAM (canvas GL real). O card COMPOSITION-imagem foi removido — no WPF o `OpenGLControl` é `HwndHost` e **não aceita overlay WPF**, então bounds interativos/badges do programa vivem só no preview; o GL já É o programa visível. Controles S/M/L/XL de tamanho removidos (mockup usa altura fixa proporcional). QUICK FX/gen chips do mockup já existem como `GenModePanel`+params nas strips inferiores — mantidos (equivalentes funcionais, mover seria cosmético). |
| WPF/Win32 — `HwndHost` airspace | Elementos WPF não renderizam sobre janelas-filhas HWND (OpenGL/WinForms); o oposto (GL sobre WPF) funciona. | Confirma a limitação que definiu o novo layout: monitor program **não pode** ter overlay WPF de layers — por isso o preview é a superfície de composição e o programa mostra só status/badges no header. |

## 2026-12-15-overlay-quad — bounds interativos sobre o quad renderizado

| Fonte | O que foi observado | Aplicação no projeto |
|---|---|---|
| [OBS Studio — source transform / bounding box](https://obsproject.com/kb/source-transform) | O bounding box do preview envolve a fonte **como ela é exibida**; com letterbox o box segue o conteúdo visível, não o retângulo teórico. | `GetOverlayQuadPx` espelha `GetLayerQuad`: bounds = quad visível (letterbox), não o rect cru. |
| [Resolume — clip aspect / bounds](https://resolume.com/support/en/) | Clips mantêm aspecto da fonte ao redimensionar pelas bordas; Shift/modificadores liberam o aspecto. | Resize uniforme sob "fit" (aspecto travado), Shift+drag = livre. |

## 2026-12-15-midi-pads — ações de pad para APC40/APC25 (Fase A)

| Fonte | O que foi observado | Aplicação no projeto |
|---|---|---|
| [openVJ — clip grid + MIDI learn](https://github.com/openwave-studio/openvj) | Modelo quase idêntico ao nosso: clip grid layers×colunas, header de coluna = launch da coluna inteira, learn Cmd+M com comportamentos Fader/Toggle/Press/Hold por mapping. | Valida o desenho: ações de pad (`layer.visible` toggle, `layer.select`, `layer.genmode.cycle`) como mappings normais com learn — não um modo especial. Comportamento Press/Toggle do openVJ fica como evolução futura do `MidiMappingData` se o edge-gate atual se mostrar insuficiente. |
| [Protocolo APC40 mkII (AKAI)](https://openaudiovisual.com/controllers/akai-apc40-mk2/) | Clip launch = notes por canal de track; scene launch = notes 82-86; bank/select mudam a janela visível do grid. | Nosso `NoteNameForDevice` já decodifica APC40/APC Key 25; ações novas usam o mesmo edge-gate de `scene.switch` (note-on ou CC≥64) — pads são o controle pretendido, faders contínuos não são. |
| [Phosphor — "Listen" em qualquer controle](https://phosphorfx.com/) | Learn por controle direto na UI (botão direito → Listen), não só overlay central. | O MIDI MAP overlay (Ctrl+M) já cobre; click-to-learn direto nos pads da futura pad grid (Fase B) segue o mesmo padrão. |
| [Verso — esquema OSC `/composition/layers/N/clips/M/connect`](https://github.com/elisalien/verso) | Convenção de endereçamento layer/clip adotada por VJs open-source. | Reforça índice RAW de layer como target estável de mappings (layers ocultas continuam endereçáveis — resolvido `EditingLayers` as filtraria). |

### Fontes LED (Fase D)

| Fonte | O que foi observado | Aplicação |
|---|---|---|
| [APC mini mk2 Communications Protocol v1.0 (AKAI)](https://cdn.inmusicbrands.com/akai/attachments/APC%20mini%20mk2%20-%20Communication%20Protocol%20-%20v1.0.pdf) | LEDs por note-on de 3 bytes: byte1=status+canal (canal define comportamento — 6=0x96 sólido 100%), byte2=pad/botão, byte3=cor RGB (pads) ou estado (botões). | `MaybeRefreshApcFeedback` usa canal 6 para mappings "any channel" — sólido total, sem cor (velocity 127). |
| [APC40 Communications Protocol (AKAI)](https://cdn.inmusicbrands.com/akai/apc40/APC40_Communications_Protocol_rev_1.pdf_1db97c1fdba23bacf47df0f9bf64e913.pdf) | LEDs por note-on: "note number" identifica o LED, canal indica track para certos LEDs, velocity = estado/cor. | APC40 recebe note+channel do próprio mapping (canal=track). |
| [Bome Forum — APC mini mk2 LED mapping](https://forum.bome.com/t/new-akai-pro-apc-mini-mk2-initial-led-mapping-summary/4752) | Matrix LED note numbers iguais ao APC mini original; canal >7 cria velocidades de blink. | Confirma que notes dos pads servem de id de LED — reutilizamos mapping.Number. |

### Fontes media browser (I9)

| Fonte | O que foi observado | Aplicação |
|---|---|---|
| [Resolume Support — Decks/Files browser](https://resolume.com/support/en/decks) | Browser de arquivos à parte do deck: clipes são "arrastados" para slots; favoritos e thumbnails opcionais; preview duplo-clique. | Media bank = paleta persistida; envio à cena é gesto explícito (clique), não drag — WPF drag-drop entre painéis é frágil, clique cumpre o mesmo papel com 1 passo. |
| [Resolume tutorial — Loading Content](https://resolume.com/training/2/8/42) | Conteúdo entra por drag do SO ou pelo browser embutido; preview antes de carregar. | Mantido o OpenFileDialog do SO como caminho de entrada (\"＋ adicionar ao banco\"); \"⟳\" reindexa media/bank. Thumbnails de vídeo ficam como melhoria futura (decoder pesado). |

### Fontes painéis flutuantes (I6)

| Fonte | O que foi observado | Aplicação |
|---|---|---|
| [SO — reparent WPF UIElement p/ outra Window](https://stackoverflow.com/questions/4085844/how-can-i-reparent-a-wpf-uielement) | Remover o elemento do Children do parent desanexa visual+logical; campos x:Name continuam válidos (apontam a instância). | `ToggleFloatPanel`/`RedockFloatPanel` reparentam os StackPanels de aba direto — zero clone, handlers preservados. |
| [SO — painel arrastável fora da janela (VS-style)](https://stackoverflow.com/questions/2594473/how-do-you-create-a-panel-in-wpf-that-can-be-dragged-outside-the-main-window) | Técnica padrão: novo Window top-level + mover o controle para ele. | Janela flutuante criada sob demanda com Owner=MainWindow; conteúdo vai num ScrollViewer próprio. |
| [Resolume — Decks/Files](https://resolume.com/support/en/decks) | Conceito de painéis/docks desacopláveis do fluxo principal. | Inspiração de produto: inspector destacável por aba, não por sub-painel (menor superfície de risco). |

### Fontes layouts APC (correção do preset — regra de ouro)

| Fonte | O que foi observado | Aplicação |
|---|---|---|
| [APC40 mkII Communications Protocol v1.2 (AKAI)](https://cdn.inmusicbrands.com/akai/attachments/apc40II/APC40Mk2_Communications_Protocol_v1.2.pdf) + [open-audiovisual](https://openaudiovisual.com/controllers/akai-apc40-mk2/) | Grade clip = notes 0-39 num canal, origem bottom-left; scene launch notes 82-86; 9 faders (8 track cc7 ch0-7 + master cc14) + crossfader cc15. | `SeedApcMappings("apc40")` agora detecta mkII pelo nome ("mk2"/"mkII") → notes 0-39 ch0; mkI mantém 53-57 por canal. Sem mappings mortos (LED feedback não erra pads). |
| [APC mini mk2 Communications Protocol v1.0](https://cdn.inmusicbrands.com/akai/attachments/APC%20mini%20mk2%20-%20Communication%20Protocol%20-%20v1.0.pdf) + [openaudiovisual](https://openaudiovisual.com/controllers/akai-apc-mini-mk2/) | 64 pads notes 0-63; scene launch = notes 112-119 (OITO botões); track buttons 100-107; faders cc7 ch0-7. | Seed corrigido: cenas 112-119 (antes só 5). |
| [APC Key 25 mk2 Protocol v1.1](https://cdn.inmusicbrands.com/akai/attachments/APC%20Key%2025%20mk2%20-%20Communication%20Protocol%20-%20v1.1.pdf) + [BeepStreet](https://forum.beepstreet.com/discussion/3811/apc-key-25-midi-mapping) | Grade 8×5 = notes 0-39 row-major; side/clip-stop 64-71; scene launch 82-86; play 91. | Seed apc25 já estava correto — confirmado pela doc oficial. |
| [Ableton — APC40 mkII clip launch](https://www.ableton.com/en/products/controllers/apc40mkii/clip-launch/) | Colunas=tracks, linhas=scenes; scene launch dispara a linha inteira; cores = estado do clip. | Modelo mental: faders=tracks(layers), linhas=scenes — nosso seed segue exatamente isso. |

### Fontes drag&drop deck (Sonomika/Arena)

| Fonte | O que foi observado | Aplicação |
|---|---|---|
| [Sonomika for VJ (Patreon — 403, conteúdo não acessível)](https://www.patreon.com/sonomika/posts/sonomika-for-vj-164860487) | Referência indicada pelo usuário: workflow VJ com arraste de mídia direto pro deck. Conteúdo bloqueado — aplicado o padrão conhecido de drag&drop de clipes (Resolume/Arena/Sonomika convergem). | `AllowDrop` na grade // PADS (vira layers) e no MEDIA BANK (vira entradas do banco); filtro por `SceneModule.IsMediaFile`. |

## 2026-XX — Reorganizacao do deck de clipes (// CLIPS · DECK)

- **TouchDesigner VJ systems (Matthias Meissen, "VJ System in TouchDesigner")** — separacao Model/View/Controller: a UI de performance e' um deck de clipes/banco, nao uma lista. Validou mover o deck para o topo da aba MAPA.
- **PATCHDECK (jaschasuess, TouchDesigner live interface)** — interface A/B decks com knobs/botoes/sliders por deck, mapeavel para APC40/APC25/LaunchControl. Validou granularidade "deck = alvo principal".
- **Crescent Sun (Enviral Design, TouchDesigner stage software)** — "Live mode" = quatro content decks + controles de efeito/fade; editor separado do modo live. Validou separacao setup x performance.
- **Resolume Arena / Sonomika** (ja registrado) — clip grid como gesto primario; 1 clique = launch+select.

## 2026-12-15 — acessibilidade das abas do inspector

- [Microsoft Learn — WPF: Making a button keyboard focusable](https://learn.microsoft.com/en-us/accessibility-tools-docs/items/wpf/button_iskeyboardfocusable): botões de ação devem integrar a ordem de tabulação e responder a Enter/Espaço. Aplicação local: os botões de aba já são `Button` e mantêm o fluxo de teclado; o template personalizado agora desenha um contorno ciano quando recebem foco.
- [Microsoft Learn — Styling for Focus in Controls, and FocusVisualStyle](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/styling-for-focus-in-controls-and-focusvisualstyle): WPF oferece feedback visual de foco como recurso de acessibilidade. Aplicação local: indicador adicionado ao template compartilhado `PanelBtn`.
- [Microsoft Learn — UI Automation of a Custom Control](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/controls/ui-automation-of-a-custom-control): UI Automation permite que tecnologias assistivas consultem controles e seu estado. Aplicação local: `AutomationProperties.ItemStatus` anuncia “Aba selecionada”/“Aba não selecionada” nas cinco abas do inspector sem mudar seu papel nem a interação.
- [Resolume — Decks](https://resolume.com/support/en/decks): confirma que organizar clipes relacionados em colunas e disparar a coluna como conjunto é um fluxo estabelecido de performance. Mantido como referente do deck existente; sem mudança de semântica de cena/coluna nesta rodada.

## 2026-12-15 — correções de interop DMX/QLC+ e interface

- [Microsoft Learn — WPF Threading Model](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/threading-model): operações que bloqueiam a thread da UI impedem processamento e renderização; `DiscoverNodes_Click` agora usa `Task.Run` e atualiza os controles após o `await`.
- [QLC+ Art-Net plugin](https://docs.qlcplus.org/v5/plugins/art-net): o plugin suporta múltiplos universos e endereços de saída por universo; o universo de rede pode divergir do universo interno. Exportação agora preserva `SourceUniverse`, `Address` e `Target` em cada mapping ativo.
- [QLC+ I/O documentation](https://docs.qlcplus.org/v5/input-output): um universo pode ter uma ou mais linhas de saída. O exporter produz uma linha para cada output de rede ativo associado ao universo, sem inventar patch de saída quando o projeto não tem output ativo.
- [QLC+ workspace example 4.10.5b](https://gist.github.com/willivolt/78323b6c134986acd21ebe1d4ea1bc5c): o identificador persistido é `Plugin="ArtNet"`; substitui o nome incorreto `Art-Net` nos workspaces gerados.
- [QLC+ E1.31/sACN plugin](https://docs.qlcplus.org/v4/plugins/e1-31-sacn): plugin aceita múltiplos universos, multicast ou unicast e `outputUni` remapeia o universo emitido. O UI do QLC+ documenta grupos multicast até 239.255.0.255; por isso manter destinos acima do universo 255 como limitação a validar na abertura real do .qxw.

## 2026-12-15 — framing serial explícito do SL3000

- [ENTTEC — DMX512 and DMX USB Pro](https://support.enttec.com/dmx/usbdmx-dmx-usb-pro-70304/the-story-of-the-dmx-usb-pro): DMX512 usa serial 250 kbit/s e break/MAB antes dos slots; o USB Pro implementa seu próprio protocolo serial enquadrado. Sustenta manter `sl3000`/Open DMX no caminho raw 8N2, distinto do framing Pro.
- [ENTTEC — Open DMX USB datasheet](https://cdn.enttec.com/pdf/assets/70303/70303_OPEN_DMX_USB_DATASHEET.pdf): Open DMX USB é adaptador USB/serial que requer geração dos frames DMX pelo software anfitrião. Aplicação: `LightingModule.SendSerial` configura 250000 8N2 e emite break/MAB + start code e slots para `sl3000`.
- **Decisão humana (2026-12-15):** após apontamento da divergência em `LightingModule.SendSerial`, o usuário escolheu tratar `sl3000` direto como serial raw DMX 250k 8N2. O classificador foi corrigido; `enttec_pro` e `lumikit_pro2_rdm` mantêm o frame Enttec Pro.

## 2026-12-15 — Clip Grid de performance e aspecto do vídeo local

- [Resolume — Decks](https://resolume.com/support/en/decks): layers são linhas horizontais; cenas/looks podem ser organizados em colunas e disparados juntos. Aplicação: a grade de performance expõe as cenas do Vj como colunas e as layers existentes como linhas; clique na célula continua audição/edição e o cabeçalho usa o TAKE atual. Nenhum modelo paralelo de clips foi introduzido.
- [Resolume — Basic Vocabulary](https://resolume.com/support/en/6/vocabulary): só um clipe por layer pode tocar por vez e layers compõem/blendam a saída. Aplicação: manter cada célula vinculada à layer/cena e exibir layers sobrepostas via PREVIEW/PROGRAM existentes; não criar um deck A/B de fontes concorrente.
- [Resolume — Conversion / scaling](https://resolume.com/support/conversion-with-alley): Fit preserva a imagem completa sem distorcer, Fill cobre o frame por crop, Stretch distorce. Aplicação: mídias locais novas recebem `fit` na própria layer, sem mudar o `MediaMode` global das layers do show.
- [Microsoft Learn — WPF MediaPlayer.NaturalVideoWidth](https://learn.microsoft.com/dotnet/api/system.windows.media.mediaplayer.naturalvideowidth): `NaturalVideoWidth` é largura em pixels. [Microsoft Learn — Picture Aspect Ratio](https://learn.microsoft.com/en-us/windows/win32/medfound/picture-aspect-ratio) e [MF_MT_PIXEL_ASPECT_RATIO](https://learn.microsoft.com/en-us/windows/win32/medfound/mf-mt-pixel-aspect-ratio-attribute) explicam que DAR depende do pixel aspect ratio (PAR), que pode não ser 1:1. Limite: sem um arquivo de exemplo anamórfico não foi possível determinar se o caso do usuário contém PAR não quadrado; o fix local corrigiu o vazamento de `MediaMode` global, mas PAR não quadrado segue como hipótese a validar caso a distorção persista.
## 2026-12-15 — pitch de vídeo NV12 / Media Foundation

- [Microsoft Learn — IMF2DBuffer](https://learn.microsoft.com/en-us/windows/win32/api/mfobjects/nn-mfobjects-imf2dbuffer): uma superfície de vídeo 2D pode ter padding entre linhas e pitch maior que a largura; `Lock` retorna representação contígua, enquanto `Lock2D` expõe pitch da superfície. Aplicação: não assumir largura visível como stride NV12 quando o media type omite `MF_MT_DEFAULT_STRIDE`; delegar ao decoder WPF independente quando faltar pitch; o fallback RGB32 no mesmo SourceReader ainda reproduziu o artefato.
- [Microsoft Learn — IMF2DBuffer::Lock2D](https://learn.microsoft.com/en-us/windows/desktop/api/mfobjects/nf-mfobjects-imf2dbuffer-lock2d): o pitch devolvido é o deslocamento entre linhas e pode ser negativo; padding pode não ser acessível como pixel. Sustenta a causa dos artefatos diagonais reproduzidos em NV12 e o fallback conservador. O backend WPF tem custo adicional de cópia CPU→bitmap; pitch NV12 declarado preserva o caminho GPU mais rápido.
- **P1-3 (2026-12-18) — resolução final do stride NV12:** (a) `MF_MT_DEFAULT_STRIDE` pode ser omitido pelo decoder mesmo quando o NV12 é aceito — retry de `SetCurrentMediaType` com stride hint (`width`, alinhado) faz o decoder reportar o pitch real; verificado nos 5 mp4 do artista (`stride=720`/`512`/`1114` corretos). (b) `IMF2DBuffer::Lock2D` por frame é a rede de segurança: pitch real ou buffer packed (`len == w*h*1.5`) → senão exceção → WPF. (c) **Conversão de tipo (RGB32) como fallback de stride foi rejeitada por evidência:** `IMFSourceReader.ReadSample` crashou `0xC0000005` em rotroscop-180754/181104 — o MF aborta dentro do próprio reader em arquivos hostis. Nunca negociar tipo de mídia alternativo para resolver stride.
- **NV12 skew real (2026-12-18, screen recording 550×672):** `MF_MT_DEFAULT_STRIDE` reportou **550 = largura visível**, mas `pcbCurrentLength`=564.480 = **560×(672+336)** → pitch real **560** (alinhamento a 16). Ler com 550 desloca cada linha → distorção diagonal. `IMFMediaBuffer::GetCurrentLength` retornou 580.608 (tamanho alocado) — **só `pcbCurrentLength` do `Lock` é válido para layout**. Regra: pitch NV12 = `pcbCurrentLength ÷ (altura + altura/2)` quando divisível; `IMF2DBuffer` não é implementado por esses samples.


## 2026-12-15 — revisão do WIP de interop DMX

- [Microsoft Learn — WPF Threading Model](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/threading-model): trabalho bloqueante dentro de evento da UI impede a Dispatcher de atender entrada e renderizar; `DiscoverNodes_Click` chama `ArtNetDiscovery.Discover(..., 1500)` sincronicamente, então a busca deve ir para background e devolver a lista via Dispatcher.
- [QLC+ Manual 4.14 — Art-Net output settings](https://www.qlcplus.org/downloads/4.14.0/QLC%2B_4.14.0_user_manual.pdf#page=76): IP, Art-Net Universe e Transmission Mode são parâmetros por universo de saída; isso sustenta revisar `TargetFor(outputs, u)` e o uso de `u` em `outputUni`, que hoje não consultam `LightingOutput.SourceUniverse`, `Address` e associação de destino.
- [QLC+ I/O documentation](https://docs.qlcplus.org/v5/input-output): cada universo aceita uma saída ou várias; validar a exportação declarada como Art-Net **e** E1.31 contra o formato esperado e o app real.
- [Exemplo de workspace QLC+ 4.10.5b](https://gist.github.com/willivolt/78323b6c134986acd21ebe1d4ea1bc5c): os `.qxw` usam `Plugin="ArtNet"`; o WIP em revisão emite `Plugin="Art-Net"`, por isso confirmar o identificador exato no QLC+ 4.10.5b antes de tratar o teste de XML como prova de interoperabilidade.

## 2026-12-15 — composição, ordem e escala por layer
- [Resolume — Layers](https://resolume.com/support/layers): descreve composição de baixo para cima, reordenação por arraste, blend alpha e opacidade que revela layers inferiores. Aplicação: lista do Vj ordena FRENTE→FUNDO com comandos visíveis e shader alpha sobre a fonte da layer.
- [Resolume — Effects](https://resolume.com/support/en/effects): efeitos na layer processam o conteúdo que toca nela. Aplicação: shader selecionado por layer, mantendo mídia local/câmera na própria composição.
- Confirmação de UX para ADR-018: a documentação permite aplicar efeito diretamente à layer; por isso o picker `FX DA LAYER` fica na própria linha da fonte e o FX de composição continua separado. Pesquisa não justificou introduzir uma camada de efeito de dados separada neste projeto.
- [TouchDesigner — Transform TOP](https://docs.derivative.ca/Transform_TOP): escala é transformação da imagem separável de translação/rotação. Aplicação: `gen_scale` altera o padrão generativo daquela layer, sem alterar `fit_mode` da mídia.

### 2026-12-16 - Consulta para shader reativo isolado (bass/guitar/piano)
| **Shadertoy / ISF** | Referencias ja catalogadas: visualizacao radial por banda espectral, warp de dominio e mapeamento banda->parametro. Consultadas via busca local (`REFERENCES.md`) porque websearch externo falhou (HTTP 402) e fetch direto retornou 403/404. Nenhum codigo externo copiado; apenas padroes ja usados no projeto aplicados a `audio-trio-reactive.fs`. |
| **Resolume / TouchDesigner** | Referencia de workflow VJ: limiar por banda + onset/punch para separar instrumentos e evitar saturacao;documentado em `REFERENCES.md` e `AGENTS.md`. Aplicado como calibracao de limiares (LOW/MID/HI) no shader isolado. |
| **Microsoft Learn - per-component math** | https://learn.microsoft.com/en-us/windows/win32/direct3dhlsl/dx-graphics-hlsl-per-component-math - confirmado que operacoes vetoriais componente-a-componente sao a base de expressoes de cor/intensidade;padrao ja empregado nos shaders GLSL do projeto. |

### 2026-12-16 - Captura de audio (MME), latencia e batida com fase
| **Fonte** | **O que foi observado (e como foi aplicado)** |
|---|---|
| **Microsoft Learn — WAVEINCAPS** | https://learn.microsoft.com/en-us/windows/win32/api/mmeapi/ns-mmeapi-waveincapsa - `dwFormats` e' uma combinacao de flags de formato (16-bit, 48 kHz, mono/stereo) e `wChannels` diz quantos canais o device anuncia. Aplicado: a enumerate agora le `wChannels`, e a escolha do formato passou a usar as flags em vez de um 48 kHz fixo. |
| **Windows SDK — `mmsystem.h` / `mmreg.h`** | https://raw.githubusercontent.com/wine-mirror/wine/master/include/mmsystem.h (espelho do header oficial) - `WAVE_FORMAT_4M16 = 0x00000400`, `WAVE_FORMAT_4S16 = 0x00000800`, `WAVE_FORMAT_48M16 = 0x00004000`, `WAVE_FORMAT_48S16 = 0x00008000`. **Achado:** os valores que o projeto usava (`0x02000000` / `0x00200000`) sao `WAVE_FORMAT_16S16` e `WAVE_FORMAT_1S16` — flags de **ESTEREO**; por isso a checagem de capacidade nunca casava com nenhum device e a taxa vivia num fallback fixo. Aplicado como `AudioCaptureFormat` (publico + testado). |
| **Stack Overflow — "How do I process the microphone input in real-time?"** | https://stackoverflow.com/questions/258551/how-do-i-process-the-microphone-input-in-real-time - "realistically you will need to keep latency to less than 10 ms for useful realtime processing"; o tamanho do buffer e' o que define a granularidade da leitura. Aplicado: buffers de waveIn de 1024 -> 256 amostras (21,3 ms -> 5,3 ms), sem mexer na janela do FFT. |
| **BBC BASIC Programmers' Reference — captura de audio** | https://bbcbasic.net/wiki/doku.php?id=inputting_20real-time_20audio - "you should have at least three buffers: one inputting the sampled sound, one being processed by your program, one free". Aplicado: 4 buffers (>= 3) em vez de 3, para que nenhum callback chegue atrasado. |
| **NAudio (referencia de comunidade, ja dependencia do projeto)** | https://github.com/naudio/NAudio/blob/master/NAudio.WinMM/WaveInEvent.cs - `NumberOfBuffers` default 3 e `BufferMilliseconds` configuravel; a captura por callback e o padrao da comunidade .NET para audio reativo. Aplicado: o anel de buffers segue esse desenho (4 buffers, tamanho pequeno para reatividade). |
| **Resolume / TouchDesigner / Ableton (batida com fase)** | Referencias de workflow VJ ja catalogadas no projeto: *"a column is a vertical row of clip slots"* (Resolume) e a pratica de vincular visual a compasso. Aplicado: `u_beat_phase`/`u_bpm` como sinal NOVO (o `u_beat` continua sendo o transiente), com lock exigido por estabilidade do BPM para nao pulsar fora do compasso. |

## 2026-12-16 — Shader reativo v2: bandas normalizadas + fase de compasso

- **Ghost Arcade — docs ISF (audio uniforms)** (https://ghostarcade.live/docs/contribute/shaders): `audioBeatPhase` 0-1 no compasso, `audioBPM`; diretriz explicita "drive size/brightness/speed com bandas continuas; beat so' para acentos — frame inteiro piscando no kick cansa em 1 minuto"; floor idle para nunca morrer entre faixas. Aplicado: braco de varredura usa fase (movimento) e beatEnv e' acento sutil.
- **Hornfisk/vgalizer** (https://github.com/Hornfisk/vgalizer): beat tracker PLL — grid de batida so' dispara com lock; fase visivel so' quando BPM confiavel. Coerente com nosso `BeatPhase=0 sem lock`.
- **Hypercolor audio API** (https://hyperb1iss.github.io/hypercolor/effects/audio/): anti-padroes — nao acender bass+mid+treble juntos (usar um drive max), beat cru como threshold pisca (usar envelope decrescente), nao depender de tempo estimado. Aplicado: `driveN = max(...)` unico, `beatEnv = 1-phase` com fallback para onset.
- **paulrobello/audio-viz-1** (https://github.com/paulrobello/audio-viz-1): auto-gain/beat-sync — loudness-normalized reactivity validou a camada `u_audio_*_n` como drive secundario.
- **Deus audio-reactive shaders** (https://deus-soft.com/blog/audio-reactive-shaders/): `u_level_integral` (relógio energetico) — inspiration para driveN modular energia global sem tocar calibracao.
- **VibroMusic — adaptive normalization** (https://vibromusic.com/blog/audio-reactive-shaders.html): RMS + tilt perceptual + rolling AGC = equivalente ao nosso `Norm*` (piso/teto medidos) ja implementado pelo opencode.

## 2026-12-16 — Upgrade da ShaderLibrary: sync LOW/MID/HI + morph rana→chakana

- **Moche frog stirrup-spout vessel** (https://precolumbian.com/collection/moche-spotted-frog-stirrup-spout-vessel.html e Met Museum 1992.60.8): gramatica visual da rana — agachada alerta, cabeca triangular erguida, olhos circularmente salientes, boca larga, patas palmadas dobradas, dorso manchado ocre; paleta slip vermelho-ocre + creme. Aplicado no `frogSDF`: corpo eliptico + 2 olhos salientes c/ pupilas + arco de boca + coxas/pesLaterais + spots ocre no dorso.
- **Nazca frog effigy vessel** (https://precolumbian.com/collection/nazca-frog-spout-bridge-vessel.html): corpo em camara arredondada, bandas curvas na parte mais larga — confirmou a silhueta globular frontal.
- **Ghost Arcade — Making ISF shaders** (https://ghostarcade.live/docs/contribute/shaders): `audioBeatPhase`/`audioBPM` — reforca: beat so' para acentos/movimento ritmado, bandas continuas para o corpo do visual. Aplicado em todos os .fs: `beatEnv = 1-phase` (fallback `u_beat`) + `driveN = max(low_n, mid_n*0.8, high_n*0.6)`.
- **Deus — audio-reactive shaders** (https://deus-soft.com/blog/audio-reactive-shaders/): `u_bass_pulse` (pulso decrescente no grave) e `u_level_integral` (relogio energetico) — validam o envelope de fase + drive normalizado como substitutos baratos dentro do shader.
- **Pururut player guide** (https://pururut.dev/player/guide/): `uChrono` = integral das bandas para rotacao que segue a musica — tecnica correlata ao nosso `u_beat_phase` (fase do compasso) para movimento ritmado sem depender de `u_time` cru.
- **Glowtrope shader guide** (https://docs.glowtrope.com/guide/shaders): `GLOW_BEAT_PHASE` previsto + `GLOW_BEAT_PULSE` envelope — mesmo par fase/envelope adotado (`u_beat_phase` + `beatEnv`).
- **IKANDY shader import** (https://ikandy.app/guide/shader-import.html): `u_bassS/u_midS/u_trebleS` envelope-smoothed para parametros que devem planar — equivalente ao nosso `Norm*` + uso de `max()` unico (anti-padrao Hypercolor ja registrado).
- **Tecnica de morph SDF** (comunidade Shadertoy/iq): misturar campos de distancia `mix(dA, dB, t)` derrete silhuetas quando as topologias diferem — base da transicao psicodelica rana→chakana, com fator de caos `sin(pi*m)` para domain warp + rotacao de matiz no pico do morph.

## 2026-12-16 — Papéis de banda LOW=cor / MID=fragmentação / HI=distorção

- **MasterAllArts — Audio-Reactive From Zero, ep.04 Frequency Bands** (https://masterallarts.com/learn/audio-reactive-from-zero/04-frequency-bands/): "Picking which band drives which parameter is the whole art" — cada banda com um trabalho visual distinto e consistente. Aplicado: LOW/MID/HI com papeis fixos em toda a biblioteca.
- **BeamTracer — Audio Modulation matrix** (https://beamtracer.com/docs/viz/modulation-matrix): bass→pulse/force/glow, mid→rotation/morph/motion, high→detail/particle/shimmer — confirma a pratica de "uma banda = um parametro" em vez de todas moverem tudo.
- **IKANDY shader import** (https://ikandy.app/guide/shader-import.html): "Bands are for light and color" — knobs de cor seguem bandas; knobs de movimento NAO seguem banda (so' punch de batida). Coerente com nosso mapeamento: LOW→matiz (cor), MID/HI→deslocamento/warp (geometria, nao knob manual).
- **TravisBreaks — The Frequency Is the Form** (https://travisbreaks.org/transmissions/051-the-frequency-is-the-form/): mids dirigem variacao individual por elemento (fragmentacao), treble dirige flutter/detalhe (distorcao fina) — mesma separacao adotada.
- **Decisao do produto (usuario):** o mapeamento LOW=COR / MID=FRAGMENTACAO / HI=DISTORCAO foi pedido explicitamente — difere do padrao comum (bass→scale/pulse) por escolha de legibilidade para a plateia: o grave literalmente "pinta", o medio "quebra", o agudo "distorce". Documentado no cabecalho de cada .fs como contrato visual.

## 2026-12-16 — Modos generativos GEOMETRY/FEEDBACK/ROTOSCOPIA v2

- **FreeVJ — Retro Grid loop** (https://freevj.nett.kr/en/loops/pattern/retro-grid/): grade synthwave que "rola uma linha por batida" — formula de referencia `z = 1/(horizon - uv.y)` com linhas de mundo convergindo no horizonte e scroll amarrado ao beat. Aplicado no GEOMETRY: `z = horizon - p0.y`, scroll acelerado pelo LOW, sol com slats.
- **open-design webgl-neon-grid** (https://github.com/nexu-io/open-design): cena synthwave completa em um fragment shader — ceu com gradiente + sol banded + estrelas + piso em perspectiva; valida a decomposicao ceu/sol/chao usada no novo GEOMETRY.
- **Visualz effects catalog** (https://visualzstudio.com/features/effects): `core.feedback` (decay+rotation+zoom — o loop infinit Tunnel/trails que o FEEDBACK ja seguia) e `core.edgeDetect` (Sobel-style outline p/ line-art em video) + `core.watercolor` (bilateral + edge re-injection + paper grain — pipeline do ROTOSCOPIA). Reforca a arquitetura existente em vez de substitui-la.
- **Bousseau real-time watercolor** (https://texelatlas.vercel.app/t/watercolor-bousseau-realtime/): edge-darkening por magnitude do gradiente + pigment granulation + paper grain com coerencia temporal — e exatamente o que o Sobel 8-tap + tinta local + granulo do ROTOSCOPIA v2 aproxima.
- **Shadertoy/Bousseau — tinta tingida pela cor local:** em rotoscopio painterly a linha herda a paleta do sujeito (nao preto fixo) — implementado via media das 9 amostras do Sobel (`localPaint`) tingindo `inkCol` e o fill posterizado.
- **Decisao do produto (usuario):** "mudancas contundentes e perceptivas" + mesmo contrato LOW=cor/MID=fragmentacao/HI=distorcao da ShaderLibrary, estendido aos modos generativos embutidos via `u_audio_*_n` + `u_beat_phase`.

## 2026-12-16 — tunnel.fs (mergulho dark/sóbrio)

- **Vortexia — Bass Tunnel** (https://vortexia.live/visuals/bass-tunnel-visualizer-infinite): "tunnel engine" polar flat — velocidade do voo ∝ energia do baixo (breakdown = deriva, grave = arremesso), anéis acendem no hit, mids ondulam paredes, highs mudam cor. Beat detector até 240 BPM. Base direta do nosso `speed ∝ bass`.
- **Deus — Acid Tunnel preset** (https://deus-soft.com/presets/acid-tunnel/): túnel de anéis concêntricos em 8 camadas de profundidade com dobras kaleidoscopicas; bass abre o túnel (zoom in no hit) e empurra anéis para fora; cada camada de profundidade = uma faixa do espectro. Inspirou `fovOpen` + `depthFade`.
- **Zeltor Labs — Vortex Tunnel** (https://zeltorlabs.com/effects/vortex-tunnel): raymarch cylinder deformado com twist **quantizado na grade do beat**, morph de seção reta (cilindro→polígono) em drops — validou acoplar twist/estrutura ao `u_beat_phase`.
- **Decisao do produto (usuario):** túnel em loop "com sensacao de estar indo dentro", dark e sóbrio, reacao FORTE aos baixos — o LOW virou motor de velocidade (excecao consciente ao papel LOW=cor da biblioteca, pois aqui cor E velocidade respondem ao grave).

## 2026-12-16 — Camera mask: fusao real (silhueta dentro do visual)

- **VJ-Link — camera looks:** documenta o padrao profissional de camera em VJ: "Mask positive — on the top layer: the visuals below are only visible inside the person" e "Outline — a glowing line around the person" (https://skyplayser.github.io/VJ-LINK/wiki-camera.html). Silhueta via segmentacao; nosso equivalente barato: `camMask` de bordas+luminancia+frame-diff.
- **Resolume — track matte / layer router:** video como mascara para video sobreposto (forum t=11766) — mesma ideia: a camera recorta onde o visual aparece.
- **Decisao:** em vez de tint difuso (invisivel), `camMask` revela os pixels reais da camera dentro do shader + outline glow nas bordas — o performer literalmente aparece dentro dos anéis/tuunel/plasma. Coerente com "misturar, combinar, mesclar" pedido pelo usuario.

## 2026-12-16 — Camera dirige shaders: camL/camE/camM (frame-diff + features)

- **TouchDesigner — frame differencing (cache -1):** subtrair frame atual do anterior gera a máscara de movimento — abordagem barata padrão para "camera control" sem depth/ML (https://www.youtube.com/watch?v=ZVHfVBCpDcs e tutoriais TD de webcam piano). Nosso equivalente: `u_video_prev` snapshot no `RenderModule` + `camM = length(cur - prev)` no shader.
- **TouchDesigner — Optical Flow TOP:** converte movimento em vetores/cor — overkill para nosso caso (sem direção, só magnitude); frame-diff cobre o "corpo se moveu" que os shaders precisam. Referência: https://interactiveimmersive.io/blog/touchdesigner-lessons/touchdesigner-gpu-particles/
- **Derivada community (TD motion tracking):** threshold no diff elimina ruído de sensor estático — nosso `camM` usa `*2.5` + clamp para ganho, e `camE` (gradiente de luminância 4 taps) extrai a silhueta sem OpenCV.
- **Decisão:** features por-pixel (não uniforms globais) — cada região da tela reage ao que a câmera vê ali: a silhueta recorta o padrão, o movimento o agita, a luz o acende. Coerente com a linguagem LOW/MID/HI do projeto: a câmera é um quarto "instrumento".

## 2026-12-16 — Camera fusion: shaders reagem aos pixels do video

- **Resolume/AV pro-tools:** camera como layer de midia + shader layer acima com blend — o video continua visivel atraves do efeito. Nosso equivalente: `u_video` (frame letterboxed da ultima midia desenhada) + `u_video_on`, com multiply-tint por shader para nao lavar o fundo dark.
- **TouchDesigner/Notch camera-input shaders:** shaders que declaram o TOP de camera como input amostram-na-cor certa; rejeitamos depender de input nomeado por shader — o renderer liga `u_video` automaticamente quando declarado, e `u_video_on` so' liga com feed vivo.
- **Decisao:** fusao por multiply-tint (`col*(k+vc*m)+vc*a`) em vez de screen blend — preserva a identidade dark/sobria dos visuais e deixa a camera "sangrar" nas areas escuras, coerente com a linguagem visual do projeto.
- **Correcao pos-teste (tela branca):** Resolume documenta blends de camera como multiply/screen **controlados por opacidade** — nunca ganho aditivo aberto (https://resolume.com/support/en/blend-modes). A formula inicial `col*(k+vc*1.15)+vc*0.06` somava luz e explodia com frame claro; a versao final e' tint multiplicativo puro (`col *= mix(1.0, 0.72+vc*0.75, w)`) que so' tinge, alem do gate `u_cam_on` restrito a fontes de camera (Webcam/Kinect/NDI) para nao fundir com imagem/arquivo de video comum.
- **Bug real encontrado no probe (nao era a formula):** `--smoke-webcam --shader --probe` media `avg=255` com QUALQUER shader + webcam — `DrawShader` chamava `EnsureGenVideoFrame` (que renderiza midia via `DrawLayer`) **depois** de `gl.UseProgram`, e `DrawLayer` troca o program bound. O quad do shader era desenhado com o programa errado. Licao de OpenGL de pipeline: todo call que pode trocar estado GL (programa, FBO, textura) no meio de um passe precisa re-emitir `UseProgram`/estado ao voltar — os caminhos generativos ja' faziam `EnsureGenVideoFrame` ANTES do `UseProgram`, so' o `DrawShader` estava na ordem errada.

### 2026-12-18 - Diagnóstico cirúrgico / organização para manutenção
| **Resolume Support — Effects** | https://resolume.com/support/en/effects | Efeitos aplicáveis em clip, layer, group ou composition; cada efeito tem `opacity` + `blend mode`; stacks têm ordem e presets. Observação aplicada: organizar FX por camada exige picker/ordem/opacidade/blend explícitos, não apenas ciclo global. |
| **Resolume Support — Composition** | https://resolume.com/support/en/composition | A composição mistura layers e aplica efeitos finais; Advanced Output é caminho alternativo. Observação aplicada: separar claramente composição, FX global e saída no diagnóstico. |
| **Resolume Support — Layers** | https://resolume.com/support/en/layers | Primeira camada é aplicada sobre preto; blend `Add` com várias camadas tende a "sopa branca"; alpha/darken controlam contraste. Observação aplicada: reforçar `cena vazia = preto` e ganho multiplicativo nos shaders. |
| **Resolume Support — Vocabulary** | https://resolume.com/support/en/vocabulary | Vocabulário canônico clip/layer/composition/effect/parameter/shortcut. Observação aplicada: usar esses termos para nomear fatias e evitar ambiguidade entre shader global e FX por layer. |
| **VJ Academy — Effect Stacks** | https://vjacademy.info/effect-stacks | Padrão Generator → Foundation → Aesthetics; "bypass > delete"; copiar stack antes de mudar hierarquia; FFT externo guiado pelo ouvido. Observação aplicada: priorizar estabilidade/bypass e validação antes de adicionar efeitos. |

---

## 🎥 Webcam / MediaFrameReader — shutdown sem crash (Fatia 2, 2026-12-18)

| Fonte | Tipo | O que foi observado | Link |
|---|---|---|---|
| **MediaFrameReader Class (Microsoft Learn)** | Documentação oficial | `FrameArrived` é disparado na thread do reader; o teardown correto passa por `StopAsync()` antes de desinscrever o handler e descartar reader/capture. Aplicado: `CleanupCapture` para primeiro, espera 2 s, desinscreve e só depois descarta. | https://learn.microsoft.com/en-us/uwp/api/windows.media.capture.frames.mediaframereader |
| **Process media frames with MediaFrameReader (Microsoft Learn)** | Documentação oficial | Padrão de adquirir/processar cada frame no callback e liberar recursos fora dele; nenhuma limpeza deve acontecer de dentro do handler. Aplicado: manter `CleanupCapture` fora do callback e abandonar frames que chegarem depois de `Close()`. | https://learn.microsoft.com/en-us/windows/uwp/audio-video-camera/process-media-frames-with-mediaframereader |
| **DataReader Class (Microsoft Learn)** | Documentação oficial | `FromBuffer(IBuffer)` + `ReadBytes(Byte[])` é a leitura explícita de um buffer WinRT; um `DataReader` não suporta leituras concorrentes. Aplicado: substituir `bufferFrame.Buffer.ToArray()` (caminho `WindowsRuntimeBufferExtensions.CopyTo`, que faultou o CLR) por leitura com `DataReader` descartável. | https://learn.microsoft.com/en-us/uwp/api/windows.storage.streams.datareader |
| **Busca de issues no GitHub (2026-12-18)** | Varredura de comunidade | `MediaFrameReader StopAsync FrameArrived dispose crash` → 3 resultados, nenhum com o mesmo `Fatal error 0x80131506`; `"WindowsRuntimeBufferExtensions.CopyTo" crash` → 0 resultados. Não havia referente público melhor que a documentação oficial e o padrão local já usado em `Capture_Failed`. Registrado como "pesquisei e não havia nada melhor". | https://api.github.com/search/issues?q=MediaFrameReader+StopAsync+FrameArrived+dispose+crash |

**Notas para o Vj_S0le_0 (Fatia 2):**
- O crash era **fatal de CLR** (`0x80131506`), não exceção gerenciada: o `try/catch` do callback não podia contê-lo. A defesa é não tocar no buffer quando o app já está fechando — não "capturar melhor".
- A câmera do smoke entregou **I420** (`{30323449-...}`), exatamente o caminho `TryConvertBufferToBgra` alterado: a correção foi exercitada em hardware real, 2/2 smokes com `shutdown clean`.

---

## 🎯 Probe generativo — detecção de frame por amostragem múltipla (P2, 2026-12-18)

| Fonte | Tipo | O que foi observado | Link |
|---|---|---|---|
| **Khronos — glReadPixels (OpenGL 4 Reference Pages)** | Documentação oficial | `glReadPixels` lê um **bloco retangular** de pixels do framebuffer atualmente ligado, com origem no canto inferior esquerdo. Aplicado: trocar a leitura de 1×1 no centro por 9 blocos 16×16 em grade 3×3, sempre sobre o FBO da composição. | https://registry.khronos.org/OpenGL-Refpages/gl4/html/glReadPixels.xhtml |
| **omacom/omareel — PR #47** | PR de comunidade (readback) | Export saía todo preto porque o `readPixels` rodava com o FBO errado; a correção religa o FBO imediatamente antes da leitura e distingue frame vazio `(0,0,0,0)` de preto opaco `(0,0,0,255)`. Aplicado: bind/restaura explícito de `_compositionFbo[0]` em `finally` e evidência com contagem `lit=N/M` em vez de só média. | https://github.com/omacom/omareel/pull/47 |
| **EdgeFirstAI/hal — issue #372** | Issue de driver | Um `glReadPixels` 1×1 forçava `glClear` em driver PowerVR — sintoma parecido, causa diferente (limpeza por driver, não amostra errada). Consultado e **descartado** como referente deste bug. | https://github.com/EdgeFirstAI/hal/issues/372 |
| **GitHub API — busca de issues** | Varredura de comunidade | `glReadPixels black frame detection OpenGL` e `repo:obsproject/obs-studio detect black frame pixel sample` → OBS #3600 trata detecção de cena/blackout, não amostragem de readback; nenhum referente idêntico ao `pointcloud` esparso. | https://api.github.com/search/issues?q=glReadPixels+black+frame+detection+OpenGL |
| **DuckDuckGo HTML / Bing / Khronos wiki** | Varredura (resultado negativo) | Busca por "VJ software detect black frame average luminance": DuckDuckGo devolveu CAPTCHA, `wikis.khronos.org/opengl/Read_Pixels` retornou 403, Bing não trouxe referente aplicável. Registrado como "pesquisei e não havia nada melhor" — a decisão veio da doc oficial somada ao padrão local de `ProbeFrame`. | https://html.duckduckgo.com/html/?q=VJ+software+detect+black+frame+read+pixels+average+luminance |

**Notas para o Vj_S0le_0 (P2):**
- O falso negativo tinha **duas causas**: espacial (1 pixel no centro) e temporal (probe dentro de `DrawGenerative`, antes do shader global compor e antes de `feedback`/`pointcloud` acenderem). Mudar só a amostragem deixou 2/9 modos vermelhos; mover o probe para depois do frame inteiro fechou 9/9.
- `lit=N/M` é contagem inteira: uma fração de 1/2304 que arredonda para "0%" ainda é hit. O legado `px=` continua nos probes de cor do shader (`ProbeIs`) e não foi alterado.

---

## 🧊 Modo generativo `geometry` v3 — tesseract 4D + Metatron + Flower of Life (2026-12-18)

Pedido do usuário: "mais psicodélico andino, fractais geométricos tipo Metatron e hipercubos tridimensionais". Pesquisa de referentes antes de implementar (regra de ouro).

| Fonte | Tipo | O que foi observado | Link |
|---|---|---|---|
| **shader.gallery — Tesseract** | Shader GLSL de referência | Hipercubo 4D em #version 120: 16 vértices por bits, arestas entre vértices que diferem em 1 bit, **rotação nos 6 planos 4D** e projeção 4D→3D→2D com divisão pela coordenada w (perspectiva real da 4ª dimensão, não só escala). Arestas "mais perto" em w ficam mais brilhantes — adotado como `TW[]`/`bright`. | https://www.shader.gallery/edit/hypercube/ |
| **bostelk — hypercube.glsl (gist)** | Gist GLSL | Helpers `mat4 rot4xy/yz/zx/xw/yw/zw` — confirma que rotação 4D é composição de rotações de plano; adotado o subconjunto xy/zw/xw em `vec4` puro (sem mat4, mais barato p/ 16 vértices). | https://gist.github.com/bostelk |
| **Wolfram — Cubo de Metatron / solids from 13 circles** | Demo interativa | 13 círculos geram os 5 sólidos platônicos; a leitura VJ é: **cubo + octaedro + icosaedro sobrepostos** = a "firma" geométrica sagrada. Adotado como composto de 3 wireframes com cores distintas e rotações em sentidos opostos. | https://demonstrations.wolfram.com/MetatronsCube/ |
| **ISF.video — Metatron** | Shader ISF | Transições tetraedro→dodecaedro com linhas de construção — confirma que morph entre platônicos é viável; **morph real rejeitado** (custo de interpolar topologia em GLSL 120 não compensa; composto sobreposto dá o mesmo impacto visual). | https://www.isf.video/ |
| **eskdale.net — Flower of Life** | Artigo/técnica | Flower of Life = reticulado hexagonal axial com centros em i²+ij+j²≤2 (19 círculos); as linhas do "Cubo de Metatron" são as arestas do padrão. Adotado como trama axial 2D com arestas só nos 3 sentidos forward (cada linha 1×, sem duplicatas). | https://eskdale.net/ |
| **Michael Walczyk — polychora writeup** | Artigo técnico | Celhas do hipercubo: o cubo "interno" está "mais fundo em w" — valida a leitura de `w` como profundidade e a cor por `TW[i]` (near/far na 4ª dimensão). | https://michaelwalczyk.com/blog/hypercube/ |

**Decisões e trade-offs:**
- **GLSL 120 estrito mantido:** sem `bitwise` (o XOR de vértices do tesseract vira `i ± 2^k` com `mod/floor`), arrays com tamanho constante, loops com bounds fixos — mesmo padrão dos outros modos.
- **Custo:** ~60 arestas de `sdSeg` por pixel (32 tesseract + 36 platônicos + ~80 flower + 9 sierpinski) + 1 `gfbm` — roda a 30+ fps no smoke (`fps_avg=31,43`, `render_ms_avg=0,98`). Se pesar em GPUs fracas, o knob é `u_detail`/`u_symmetry` ou desligar a camada.
- **Contrato de bandas preservado:** LOW=cor/hue+respiração+tamanho, MID=fragmentação de arestas (`edgeOn` por hash) + velocidade de rotação, HI=wobble de projeção, `beat_phase` = anel de compasso.
- **Armadilha registrada:** o marshal OpenGL **falha com "unmappable character"** se o GLSL contiver não-ASCII (acentos em comentários) — o bloco `GeometrySource` foi sanitizado para ASCII puro (acentos viraram `?`/transliteração só nos comentários internos da string).

## 2026-12-18 — Seletor de FX por layer

- [Resolume — Effects](https://resolume.com/support/effects), documentação pública. Efeitos podem ser aplicados a composição, layer ou clipe. O seletor mantém a aplicação por layer já existente.
- [Microsoft Learn — Group Items in a ListView](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/controls/how-to-group-items-in-a-listview-that-implements-a-gridview), documentação pública. O exemplo separa itens por categoria. Para manter o controle existente, o ComboBox usa cabeçalhos desabilitados.
- [openFrameworks — GPU Particle System Example](https://github.com/openframeworks/openFrameworks/blob/master/examples/gl/gpuParticleSystemExample/README.md?plain=1), exemplo de projeto aberto. Distingue sistemas de partículas como técnica visual. Nenhum código foi incorporado.

## 2026-12-18 — Legibilidade da interface

- [Microsoft Learn — Accessible text requirements](https://learn.microsoft.com/en-us/windows/apps/design/accessibility/accessible-text-requirements), documentação pública. Recomenda atenção ao tamanho, contraste e escala do texto. Orientou a revisão dos estilos e rótulos.
- [MaterialDesignInXamlToolkit — Overriding font size](https://github.com/MaterialDesignInXAML/MaterialDesignInXamlToolkit/discussions/3603), discussão pública. Os estilos dos controles podem definir tamanhos próprios, então a revisão incluiu XAML e controles criados em C#.
- [Resolume — Preferences](https://resolume.com/support/en/preferences), documentação pública. Referência de organização de preferências de operação. Nenhum código foi reutilizado.

## 2026-12-18 — Profundidade e zonas

- [Resolume — Effects](https://resolume.com/support/effects), documentação pública. Descreve aplicação de efeitos em diferentes níveis da composição.
- [TouchDesigner — MIDI](https://docs.derivative.ca/MIDI), documentação pública. Apresenta o fluxo de entrada MIDI para controle de parâmetros.
- [Chroemli](https://github.com/lodsb/chroemli), projeto aberto. A referência ajudou a considerar o ciclo de notas mantidas ao mudar o mapeamento.
- [OpenTK — Textures](https://github.com/opentk/opentk.net/blob/docfx/learn/chapter1/5-textures.md), tutorial público. Demonstra associação de texturas e unidades do sampler.
- [Khronos — OpenGL 4.4](https://registry.khronos.org/OpenGL/specs/gl/glspec44.core.pdf), especificação pública. O alinhamento de linhas orientou o upload da grade de um byte por amostra.

Nenhum código externo foi incorporado.

## 2026-12-18 — Biblioteca de prévias

- [Resolume — Effects](https://resolume.com/support/en/7.7/effects), documentação pública. O navegador permite experimentar um efeito no preview antes de aplicá-lo.
- [Microsoft — BitmapCacheOption](https://learn.microsoft.com/en-us/dotnet/api/system.windows.media.imaging.bitmapcacheoption), documentação pública. Descreve o armazenamento de imagens em memória no WPF.
- [openFrameworks — ofFbo](https://openframeworks.cc/documentation/gl/ofFbo/), documentação pública. Descreve leitura de pixels de um framebuffer. A prévia reutiliza o framebuffer pequeno existente e limita a leitura a cinco vezes por segundo.
- [OpenTK GLWpfControl — issue 101](https://github.com/opentk/GLWpfControl/issues/101), discussão pública. Relata problemas de estado de framebuffer em outra integração WPF/OpenGL. A implementação restaura framebuffer e viewport após a prévia.

Nenhum código externo foi incorporado.

## 2026-12-18 — Validação Kinect físico

- [Microsoft — DepthImageStream](https://learn.microsoft.com/en-us/previous-versions/windows/kinect-1.8/hh855242(v=ieb.10)), documentação do SDK 1.8. Descreve o fluxo de imagens de profundidade.
- [Microsoft — System.Text.Json](https://learn.microsoft.com/dotnet/standard/serialization/system-text-json/deserialization), documentação pública. A desserialização é seguida pela validação própria do projeto, que precisa aceitar todas as fontes oferecidas na interface.
- [dotnet/runtime — enum strings](https://github.com/dotnet/runtime/issues/57031), discussão pública sobre valores de enum desconhecidos. O projeto mantém sua validação explícita de strings e adiciona teste das fontes aceitas.

## 2026-12-18 — Nuvens de pontos Kinect

- [Microsoft — Kinect Human Interface Guidelines](https://download.microsoft.com/download/B/0/7/B070724E-52B4-4B1A-BD1B-05CC28D07899/Human_Interface_Guidelines_v1.7.0.pdf), documentação pública. Distingue a câmera RGB e a medição de profundidade em milímetros.
- [getdepth](https://github.com/tokoik/getdepth), projeto aberto. Mostra a transformação de coordenadas de profundidade e a amostragem da cor. Nenhum código foi incorporado.

## 2026-12-18 — Shaders por tela

- [Khronos — OpenGL 4.3](https://registry.khronos.org/OpenGL/specs/gl/glspec43.core.pdf) descreve coordenadas de fragmento e framebuffers. Os shaders por área usam um framebuffer local para manter as coordenadas de cada tela.
- [openFrameworks — ofShader](https://github.com/openframeworks/openFrameworks/blob/master/libs/openFrameworks/gl/ofShader.cpp) mostra compilação e ligação de programas. O projeto mantém o cache de programas por entrada da biblioteca.
- [openFrameworks — exemplo de framebuffer](https://github.com/openframeworks/openFrameworks/blob/master/examples/gl/gpuParticleSystemExample/README.md?plain=1) demonstra passes em texturas intermediárias.
- [Resolume — Input Selection](https://resolume.com/support/en/input-selection) descreve seleção de regiões de entrada em composições. A interface identifica as áreas pela posição na grade.

## 2026-12-18 — Operação do Video Wall

- [Microsoft — Screen.AllScreens](https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.screen.allscreens) fornece os displays disponíveis ao Windows. O painel apresenta o nome do dispositivo e suas dimensões.
- [Microsoft — MediaFrameReader](https://learn.microsoft.com/en-us/windows/apps/develop/camera/process-media-frames-with-mediaframereader) descreve captura por leitor e compartilhamento somente leitura. A seleção reutiliza o módulo de câmera existente.
- [Resolume — Screens](https://resolume.com/support/en/screens) descreve saídas independentes e sua ativação. [Slice Routing](https://resolume.com/support/en/slice-routing) descreve o roteamento de fontes para regiões.
- [OBS Studio — obs-scene.c](https://github.com/obsproject/obs-studio/blob/master/libobs/obs-scene.c) mantém visibilidade por item de cena. [Discussão sobre roteamento 1 HDMI para processador](https://www.reddit.com/r/resolume/comments/1gy7jbt/1_main_screen_and_2_side_wings_over_1_hdmi_to_1/) reforça a necessidade de identificar regiões em uma saída compartilhada.

## 2026-12-18 — Atalhos de saída

- [Microsoft — PreviewKeyDown](https://learn.microsoft.com/en-us/dotnet/api/system.windows.input.keyboard.previewkeydown) descreve o evento de entrada antes do tratamento pelo controle. O console usa esse evento para os atalhos.
- [Microsoft — eventos roteados](https://learn.microsoft.com/en-us/dotnet/framework/wpf/advanced/marking-routed-events-as-handled-and-class-handling) explica a marcação de eventos tratados. Os atalhos consumidos são marcados como tratados.
- [OBS projector hotkeys](https://github.com/DavidKMagnus/projector-hotkeys) mostra atalhos dedicados a projetores. [Discussão do OBS](https://github.com/obsproject/obs-studio/discussions/6294) reúne pedidos de operação por atalhos.
- [Resolume — saída](https://resolume.com/support/en/6/output-setup) separa a configuração de saída da composição. [Atalhos](https://resolume.com/index.php/support/en/shortcuts) documenta controles de operação. O projeto conserva a saída dedicada existente.

## 2026-12-18 — Ajuda de operação

- [Microsoft — WPF Menu](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/controls/menu-overview) documenta itens de menu e indicações de atalhos. A ajuda usa o menu existente para abrir a seção correspondente.
- [Resolume — Output Setup](https://resolume.com/support/en/output-setup) descreve a seleção de saída e a identificação de displays. O guia distingue o display do Windows das áreas do splitter.
- [Comunidade Resolume](https://www.reddit.com/r/resolume/comments/1g5ib84/grandma_2_high_light_question/) discute a identificação de áreas. O guia indica o botão Identificar áreas existente.

## 2026-12-18 — Calibração, efeitos e horários

- [Resolume — Effects](https://resolume.com/support/effects) descreve efeitos por camada, ordem e mistura. A cadeia do projeto mantém os efeitos generativos como sobreposições.
- [TouchDesigner — projectorBlend](https://docs.derivative.ca/Palette%3AprojectorBlend) descreve transições entre projetores e parâmetros por projetor.
- [GitHub — Edge Blending](https://github.com/interactiveimmersive/Introduction-to-touchdesigner/blob/master/Outputting-Content-for-Deployment-and-Performance/10-5-Edge-Blending.md) mostra recortes com sobreposição para alinhar a imagem.
- [OSC 1.0](https://opensoundcontrol.stanford.edu/spec-1_0.html) define os horários e bundles aninhados. [CNMAT OSC](https://github.com/CNMAT/OSC/blob/master/API.md) documenta o timetag imediato.
- [Microsoft — WPF DPI](https://learn.microsoft.com/en-us/windows/desktop/hidpi/declaring-managed-apps-dpi-aware) descreve o dimensionamento por monitor. A legibilidade em escala de 125% ainda requer inspeção visual.

## 2026-12-18 — Miniaturas de shaders

- [Resolume — Effects](https://resolume.com/support/en/7.7/effects) oferece busca e prévia de efeitos no navegador.
- [Resolume — Clips](https://resolume.com/support/en/clips) permite atualizar a miniatura com o quadro e os efeitos.
- [GitHub — Shader Explorer](https://github.com/ryedesignstudio/shader-explorer) combina prévia ampliada e galeria de presets.
- [Microsoft — DecodePixelWidth](https://learn.microsoft.com/en-us/dotnet/api/system.windows.media.imaging.bitmapimage.decodepixelwidth) documenta imagens dimensionadas na decodificação. Aqui as imagens já são renderizadas em 160×90.

- [Microsoft — Text trimming](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/how-to-enable-text-trimming) mostra o uso de reticências para textos limitados. Os cartões usam nomes de arquivo com largura fixa.

## 2026-12-20 — Timeout do smoke de cenas

- [Playwright — Locators/auto-waiting](https://playwright.dev/docs/locators#automatic-waiting): locators são o mecanismo de auto-waiting/retry; cada ação volta a consultar o estado atual em vez de assumir um intervalo fixo. Aplicado como princípio: o smoke continua pesquisando `ActiveSceneIndex`/`Transitioning` e só usa o prazo como rede de segurança.
- [Microsoft — Task.WaitAsync(TimeSpan)](https://learn.microsoft.com/en-us/dotnet/api/system.threading.tasks.task.waitasync?view=net-9.0): documenta timeout explícito quando a operação não termina. Não adotamos a API (o smoke é poll síncrono em UI/GL), mas o contrato observado justifica derivar o prazo da duração da operação em vez de chutar um valor.
- [OBS Studio — issue #11914](https://github.com/obsproject/obs-studio/issues/11914): relato confirmado de troca de cenas antes do fim de uma transição com duração configurada; reforça que o smoke não deve competir com a duração da transição. Não há correção upstream aplicável ao harness local.
- Sem resultado aplicável nesta varredura: websearch HTTP 402, MDN `transitionend` 404, busca de código do GitHub exigiu login, grep.app 429 e fórum Resolume 403. Registrado para cumprir a regra de ouro; nenhum deles sugeria uma correção melhor que o prazo derivado de `TransitionMs`.

## 2026-12-20 — Encerramento da Fase 13 e Gate A

- [PresentMon — repositório oficial](https://github.com/GameTechDev/PresentMon): descreve o console, o serviço e a captura ETW de métricas de apresentação em DirectX/OpenGL/Vulkan. Observado: métricas como `DisplayLatency`, `MsBetweenPresents` e `MsAllInputToPhotonLatency` medem apresentação/scanout, que o `--smoke-latency` do app não cobre. Aplicado apenas como critério do gate; nenhum código foi alterado.
- [PresentMon — README-ConsoleApplication.md](https://github.com/GameTechDev/PresentMon/blob/main/README-ConsoleApplication.md): documenta `--timed seconds`, `--terminate_after_timed`, `--output_file` e as colunas de latência. O binário local `PresentMon_x64.exe` da NVIDIA FrameViewSDK aceita `--timed`/`--terminate_after_timed`, mas rejeitou `--v2_metrics`/`--write_display_metadata` (voltou ao help); com apenas as flags suportadas terminou com `exit=1` e sem CSV. Sem UAC/elevação autorizada, a medição objetiva segue pendente.
- [Microsoft — EnumDisplaySettingsW](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-enumdisplaysettingsw): `ENUM_CURRENT_SETTINGS` devolve `dmPelsWidth`, `dmPelsHeight` e `dmDisplayFrequency` em pixels físicos, sem DPI virtualization. Aplicado somente para confirmar `DISPLAY5 = 1920×1080@60 Hz` (console `DISPLAY1 = 1920×1080@144 Hz`) antes do Gate A.
- [Resolume — índice de suporte](https://resolume.com/support/en/projection-mapping): o URL tentado devolveu o índice geral, não um artigo de projection mapping; o índice aponta Advanced Output, Output Transformation, Input Maps, Slice Routing e Edge Blending como conceitos análogos. Nada ali sugeriu mudança no harness local; o mapeamento de quads no projetor físico permanece com o artista.

---

## 🧊 GEOMETRY v5 — Cubo de Metatron protagonista (2026-12-20)

Pedido do usuário: "um metatron geométrico... LOW com cor, MID com escala e HI com quantidade de círculos do metatron". Complementa a pesquisa de 2026-12-18 (tesseract/Metatron).

| Fonte | Tipo | O que foi observado | Link |
|---|---|---|---|
| **Eskdale — The Flower of Life, Drawn Live in WebGL** | Técnica/artigo | Flower of Life = 19 círculos no reticulado hexagonal; "the glowing points are where the circles cross" — **os nós de cruzamento são os pontos de interseção reais dos círculos adjacentes** (ponto médio da aresta no nosso lattice). Cada círculo é "um shader que desenha um anel brilhante e o varre" — draw-on progressivo. Adotado: glow nos midpoints das arestas + respiração por círculo. | https://eskdale.net/flower-of-life |
| **ISF.video — Fruit of Life to Metatron (vdmo)** | Shader ISF | Transição generativa Fruit of Life → Metatron's Cube — confirma que as duas figuras são a mesma trama em estágios de densidade. | https://editor.isf.video/shaders/68597085932476001a3a58a1 |
| **Matemática — norma de Eisenstein** | Derivação própria | `i²+ij+j²` assume só {0,1,3,4,7,...}: **não existe norma 2**. Patamares: ≤1→7 círculos (Seed of Life), ≤3→**13 (Metatron proper)**, ≤4→19 (Flower of Life). Isso dá 3 estados dramatizados para o HI sem loops variáveis. | — |

**Decisões:**
- **HI = quantidade de círculos** via `maxN` ∈ {1,3,4} — transições Seed→Metatron→Flower, cada salto é um "momento" psicodélico.
- **MID = escala**: `fs` encolhe com médios → padrão abre (zoom na mandala).
- **LOW = cor**: hue salta com grave + brilho dos nós.
- Tesseract permanece como **acento 4D** (o pedido de hipercubo não foi descartado, só rebaixado na hierarquia).

## 🛕 CHAKANA v3 — degraus, pachas sonoras e olho Tiwanaku (2026-12-20)

Pedido: "aprimorar só o shader CHAKANA". Fontes novas sobre a iconografia:

| Fonte | Tipo | O que foi observado | Link |
|---|---|---|---|
| **Saberes geométricos en la Chakana andina (RIMCI 2025)** | Paper | Construção formal: 5 quadrados em cruz → quadrado dos pontos médios → círculo circunscrito; **20 ângulos retos** de precisão milenar; sem explicação histórica do método (possível precursor de Pitágoras). | https://doi.org/10.21017/rimci.1129 |
| **seiyaku.com — Chakana Cross** | Referência | 3 degraus = **Hanan Pacha / Kay Pacha / Ukhu Pacha** (3 mundos andinos); furo central = portal entre níveis / "olho de deus"; 12 pontos = 12 meses; 4 braços = direções/elementos/Southern Cross. | https://seiyaku.com/customs/crosses/chakana.html |
| **Wikipedia — Chakana** | Enciclopédia | Símbolo de 4.000 anos (Chavín→Tiwanaku→Wari→Inca); **qirus Tiwanaku trazem motivo de olho central**, às vezes verticalmente dividido; "one of the most ubiquitous, if least understood elements in Tiwanaku iconography" (Kolata). | https://en.wikipedia.org/wiki/Chakana |
| **fotw.info — Chakana** | Vexilologia | Contorno canônico = linha de **12 segmentos em ângulo reto** (convexos e côncavos), 2 eixos de simetria; forma mais elegante = quadrado + 2 retângulos inscritos em círculo. | https://www.fotw.info/flags/xi'ch.html |

**Decisões:**
- **Degraus nos cantos** (2 cortes `sdBox` por canto por nível) em vez de arestas escalonadas integrais — aproxima a silhueta em custo aceitável (~24 evals).
- **Mapeamento bandas↔pachas** estende o contrato LOW=cor do shader: cada nível responde à SUA banda normalizada (Ukhu=LOW, Kay=MID, Hanan=HI) — coerente com a cosmologia de 3 mundos.
- **Olho central** = motivo documentado dos qirus Tiwanaku; pupila segue `u_audio_centroid` (brilho espectral = "direção do som").

## 🖐️ Fase 24 — Hand Tracking via OSC + MediaPipe (2026-12-20) — ⚠️ REMOVIDA em 2026-12-28

> **Removida a pedido do usuário em 2026-12-28** (ver `DECISIONS.md` e `CHANGELOG.md`). As fontes abaixo são registro histórico da fase; nenhum código/sidecar/setting/shader dela permanece no projeto.

Pedido: replicar o efeito do vídeo "Finger Tracking TouchDesigner VFX" (nicholaspjm — MediaPipe Hands → VFX por dedo). Fontes consultadas:

| Fonte | Tipo | O que foi observado | Link |
|---|---|---|---|
| **nicholaspjm — Finger Tracking TouchDesigner VFX** | Vídeo/tutorial | MediaPipe Hands (extensão TD) → 21 landmarks/mão → cada fingertip vira emissor de VFX (partículas/traços seguem o dedo). Referência visual do efeito pedido. | https://www.youtube.com/watch?v=om4VRC4TU_o |
| **MediaPipe Hands (Google)** | Documentação | 21 landmarks normalizados (x,y,z) por mão + handedness; palma = média de {0,5,9,13,17}; pinch = distância polegar(4)↔indicador(8) normalizada pelo tamanho da mão. | https://ai.google.dev/edge/mediapipe/solutions/vision/hand_landmarker |
| **mediapipe2osc / Handmate-OSC** | Projetos community | Padrão consagrado p/ VJ: processo sidecar detecta mãos e envia landmarks por OSC — desacopla inferência pesada do app de VJ (mesma arquitetura adotada aqui). | https://github.com/olivebarra/mediapipe2osc , https://github.com/fullofcaffeine/Handmate-OSC |
| **MediaPipe.NET (cosyneco)** | Biblioteca .NET | Existe binding C# mas exige runtime nativo MediaPipe + GPU — pesado e frágil no pipeline WPF/OpenGL do app; rejeitado em favor do sidecar OSC (ver DECISIONS.md). | https://github.com/cosyneco/MediaPipe.NET |

**Decisões:**
- **Sidecar Python + OSC** em vez de inferência in-process: zero deps nativas no app, isolamento total (a câmera pertence ao sidecar — não pode ser a mesma source de vídeo aberta pelo app ao mesmo tempo), reuso do listener OSC `:9001` já existente.
- **Sinais derivados no app** (`HandLandmarkCore`): pinch, dedos estendidos, centro de palma — o Python fica "burro" (só landmarks crus), toda a semântica VJ fica testável em C#.
- **y invertido no parse** para casar com `gl_FragCoord`/`u_tracking_cy`.

## 🔧 Fix uniforms mortos — ShaderLibrary × RenderModule (2026-12-20)

| Fonte | Tipo | O que foi observado | Link |
|---|---|---|---|
| **Khronos — Uniform (GLSL) wiki** | Documentação oficial | Locations de uniform são **por program object**: cada uniform que se pretende escrever precisa de `glGetUniformLocation` naquele programa; nome não consultado nunca pode ser setado (o `glUniform` resultante é no-op silencioso). Exatamente a classe de bug encontrada: 14 uniforms declarados e usados nos `.fs` mas ausentes da lista de registro. | https://wikis.khronos.org/opengl/Uniform_(GLSL) |
| **Khronos — GLSL: common mistakes** | Documentação oficial | `glGetUniformLocation` retorna -1 para uniform inexistente/otimizado; drivers removem uniforms não usados — por isso a lista de registro deve cobrir todo nome que o renderer escreve, e uniforms declarados-e-não-usados simplesmente não custam nada. | https://wikis.khronos.org/opengl/GLSL_:_common_mistakes |

## ⚙️ Otimização generativa — fetches condicionais e branch culling (2026-12-20)

| Fonte | Tipo | O que foi observado | Link |
|---|---|---|---|
| **Khronos Community — "If statements in shaders" (GClements)** | Fórum oficial Khronos | Branch em shader só custa quando fragmentos vizinhos divergem; condições baseadas em **uniform** são triviais (driver pode até compilar duas versões). Valida o gate `if (u_video_on > 0.5)` — uniform ⇒ fluxo uniforme ⇒ sem divergência. | https://community.khronos.org/t/if-statements-in-shaders-confused-by-results/73518 |
| **OpenGL.org Pipeline — "New Texture Functions with Awkward Names"** | Artigo clássico (Cass Everitt) | `texture2D` dentro de fluxo de controle **não-uniforme** tem derivadas indefinidas (artefatos de mip). Nosso caso é seguro porque a condição é uniform — mas o artigo documenta exatamente o limite que respeitamos. | https://www.opengl.org/pipeline/article/vol001_5/ |

## 📷 Fonte de captura OFF — frame congelado (2026-12-20)

| Fonte | Tipo | O que foi observado | Link |
|---|---|---|---|
| **OBS Studio PR #11881** — "Fix bug with last frame showing on video restart" | Issue/PR oficial | Bug reconhecido upstream: frame cacheado aparecendo após desativar/reativar fonte é tratado como defeito — a expectativa da comunidade é fonte desativada não exibir frame velho. | https://github.com/obsproject/obs-studio/pull/11881 |
| **OBS Studio issue #6692** — "Sources with Video Delay show stillframe when re-enabled" | Issue oficial | Discussão conclui que ao reabilitar fonte o correto é "all-black image, or simply an image of alpha=0 ... until fresh frames are available" — nunca frame de antes do disable. | https://github.com/obsproject/obs-studio/issues/6692 |
| **DistroAV PR #1330** — "Keep Last Received Frame/Timeout" | PR merged | Manter último frame ao perder sinal é funcionalidade **opt-in** (checkbox); o default do ecossistema é limpar o frame quando o sender desconecta. | https://github.com/DistroAV/DistroAV/pull/1330 |
| **vMix forum** — "Go blank instead of freeze frame on input lost" | Fórum de usuário VJ | Perda de sinal em vMix/Blackmagic vai a **preto** por padrão; freeze frame é exceção configurável no driver. Confirma a convenção para capture ao vivo. | https://forums.vmix.com/posts/t18858-Go-blank-instead-of-freeze-frame-on-input-lost |

## 📐 Anti-aliasing de SDF/traços — footprint de pixel (2026-12-20)

| Fonte | Tipo | O que foi observado | Link |
|---|---|---|---|
| **Inigo Quilez — "Band limiting"** | Artigo técnico (iq) | Filtragem analítica de sinais procedurais: desativar progressivamente octavas/detalhes cuja feature fica abaixo da resolução de tela elimina o aliasing na fonte — aplicado no `gfbmBand` (peso `smoothstep` por `fwidth` propagado com o doubling). | https://iquilezles.org/www/articles/bandlimiting/bandlimiting.htm |
| **pkh.me — "Perfecting anti-aliasing on signed distance functions"** | Artigo técnico | SDF com gradiente 1 permite transição de ~1px centrada na borda; largura de transição proporcional à pegada do pixel (`fwidth(d)`) — base dos pisos de largura e do horizonte `smoothstep`. | http://blog.pkh.me/p/44-perfecting-anti-aliasing-on-signed-distance-functions.html |
| **redblobgames — "SDF antialiasing"** | Artigo técnico | Confirma a fórmula prática: `aa_px / px_per_unit` dá a largura em unidades de mundo — equivalente ao nosso `fpx`/`fpxF` (unidades por pixel invertidas). | https://www.redblobgames.com/blog/2024-09-22-sdf-antialiasing/ |

## ✋ Controles de fingertip — orbe/portal (2026-12-20)

| Fonte | Tipo | O que foi observado | Link |
|---|---|---|---|
| **TouchDesigner + MediaPipe Hand Tracking (Okamirufu/Nvidia Flex)** | Tutorial em vídeo | Convenção de controle por fingertip: marcador esférico na ponta do dedo com pinch (polegar+indicador) modulando escala/estado — "pinch fecha = controle ativo/menor". Base do desenho orbe+pinch. | https://www.youtube.com/watch?v=vR2r3JlxlmU |
| **gesture-galaxy-touchdesigner (GitHub)** | Projeto open-source | Hand tracking MediaPipe em TouchDesigner: pinch como gesto discreto de controle (aumenta brilho), mãos como "interface espacial" sem UI em tela — coerente com a filosofia do projeto (o corpo é o controle). | https://github.com/troulierkilian-blip/gesture-galaxy-touchdesigner |
| **omniesthesia (GitHub)** | Projeto open-source | "Every gesture bends both sound and image" — fingertip ripple visual + Gesture→som simultâneo; valida a ideia de esfera/onda na ponta do dedo como feedback visual primário. | https://github.com/lludingirra/omniesthesia |

## 🎛️ FX por layer — modelo FFGL/effect chain (2026-12-22, Fase 23)

Pesquisa para a decisão "shader `.fs` como efeito de layer" (pendência do ROADMAP Fase 23). Fontes consultadas:

| Fonte | Tipo | O que foi observado | Link |
|---|---|---|---|
| **Resolume Forum — "Which is the way to go?" (Joris, staff)** | Fórum oficial | FFGL effect recebe **a saída do clip/layer/composition como textura de entrada** e o que o plugin desenha **substitui** essa saída — "visual sidechaining". Effect pode ser aplicado em clip, layer, group ou composition. | https://resolume.com/forum/viewtopic.php?t=12880 |
| **onshworks-vj — FFGL Plugin Development Guide (Resolume 7)** | Guia técnico | Três tipos: `FF_SOURCE` (0 inputs, geradores), `FF_EFFECT` (1 input texture, filtros), `FF_MIXER` (2 inputs, transições). `SetMinInputs/SetMaxInputs` definem as texturas que o host fornece. | https://onshworks-vj.github.io/resolume-dev-docs/ffgl/ffgl-guide.en.html |
| **spxlQuadGradient (subpixels)** | Plugin FFGL de referência | "The size of the texture (the clip, layer, group or composition that the FFGL Effect is applied to) is maintained" — efeito opera **sobre a imagem da camada**, não como overlay procedural. | http://subpixels.com/resolume/ffgl/release/spxlQuadGradient/ |

**Leitura para o projeto:** os efeitos generativos de layer atuais (`LayerEffect[]`) são semanticamente **FF_SOURCE** (geram imagem procedural sobreposta à mídia), não **FF_EFFECT** (processam a imagem da mídia). Um `.fs` como FX de layer no modelo Arena exigiria renderizar a layer para FBO → shader recebe essa textura como input → saída substitui/compõe. O pipeline atual (`DrawGenLayerClip`) não tem esse input de textura — é a diferença arquitetural central da decisão pendente.

### Complemento 2026-12-22 (implementação `fs:` layer FX)

| Fonte | Tipo | O que foi observado | Link |
|---|---|---|---|
| **resolume/ffgl — AddSubtract.cpp (SDK oficial)** | Código-fonte | `FF_EFFECT` declara `SetMinInputs(1)/SetMaxInputs(1)`; `ProcessOpenGL` recebe a textura do clip/layer e o output **substitui** a saída do nível — confirma o modelo blit-input + shader-over implementado em `DrawLayerFsPass`. | https://github.com/resolume/ffgl/blob/master/source/plugins/AddSubtract/AddSubtract.cpp |
| **TouchDesigner forum — "FBO ping-ponging" (archo-p/malcolm)** | Fórum | Ping-pong entre dois FBOs dentro de um shader de cadeia é a técnica padrão para efeitos multi-passe sobre textura acumulada — mesmo desenho dos `_layerfx_*`/`_b` do `DrawSceneLayerFxChain`. | https://forum.derivative.ca/t/porting-from-c-cinder-fbo-ping-ponging/1742 |

### Complemento 2026-12-22 (bug "S/G não funcionam" — foco de teclado)

| Fonte | Tipo | O que foi observado | Link |
|---|---|---|---|
| **Microsoft Learn — IKeyboardInputSink (IKIS)** | Doc oficial WPF | Teclado vai para o HWND/foco atual; `TranslateAccelerator` na cadeia IKIS é o mecanismo que permite a um HwndHost interceptar/compartilhar teclas — confirma que foco em janela/HwndHost separado tira os atalhos do `PreviewKeyDown` da janela principal. | https://learn.microsoft.com/en-us/archive/blogs/nickkramer/ikeyboardinputsink-ikis |
| **dwmkerr/sharpgl — OpenGLControl.xaml.cs** | Código-fonte | `OpenGLControl` é `UserControl` WPF (não HwndHost) — não rouba foco por si; o sintoma "S/G mortos" era foco da janela fora do app, não o controle GL. | https://github.com/dwmkerr/sharpgl/blob/master/source/SharpGL/Core/SharpGL.WPF/OpenGLControl.xaml.cs |
| **sunshaking — "How to let SharpGL capturing KeyDown"** | Blog técnico | Para o GL receber teclas é preciso `Focusable="True"` + `Focus()` explícito — ou seja, por default ele NÃO captura teclado; o inverso (atalhos globais) exige a janela manter foco. | http://sunshaking.blogspot.com/2016/11/how-to-let-sharpgl-capturing-keydown.html |

**Diagnóstico aplicado:** prova empírica via UI Automation + SendKeys — com a janela em foco, `S`/`G` ciclam shader/generativo normalmente (`compile ok` por ciclo). Causa raiz = janela sem foco (clique fora/IDE), não handler quebrado. Correções: hint visual no `Deactivated`, guard global de edição de texto e forward de `PreviewKeyDown` nos painéis flutuantes.

### Complemento 2026-12-22 (replug Kinect — respawn do bridge)

| Fonte | Tipo | O que foi observado | Link |
|---|---|---|---|
| **microsoftarchive/KinectCommonBridge — KinectSensor.cpp** | Código-fonte oficial MS | O SDK trata desconexão via `NuiStatusNotification` (`E_NUI_NOTCONNECTED`) e a recuperação é **re-inicializar o device** (`ResetDevice`/`UpdateSensor`) — ou seja, depois de replug o caminho correto é derrubar e subir o cliente do sensor de novo, nunca reaproveitar estado velho. | https://github.com/microsoftarchive/KinectCommonBridge/blob/939c0e2c/KinectCommonBridge/KinectSensor.cpp |
| **DeepWiki — KinectCommonBridge Device Lifecycle** | Doc derivada do fonte | `ResetDevice` é o mecanismo central de recuperação; após reset o sensor permanece no mapa e a próxima operação re-cria/re-inicializa — valida o desenho "Stop() zera estado → Start() respawna limpo". | https://deepwiki.com/microsoftarchive/KinectCommonBridge/6.3-device-lifecycle-and-error-handling |
| **StackOverflow — "Kinect NotReady status"** | Q&A | Release notes do SDK: em replug/rearranjo USB o app pode precisar **reiniciar** — não há hot-plug garantido no SDK v1; respawn do processo bridge é o equivalente prático dentro do nosso processo pai. | https://stackoverflow.com/questions/9982005/kinect-gives-a-notready-status-in-net-samples-works-in-c-samples |

**Diagnóstico aplicado:** o retry do `KinectModule` já existia (5s), mas `Start()` saía no `_process != null` — o fix replica o ciclo de vida do KinectCommonBridge: processo morto/zumbi é descartado e o bridge renasce com estado zerado.

### Complemento 2026-12-22 (point cloud 3D — pesquisa TouchDesigner/openFrameworks)

| Fonte | Tipo | O que foi observado | Link |
|---|---|---|---|
| **TouchDesigner — Point Sprite MAT / POPs to SOPs** | Doc/comunidade | Nuvens de pontos renderizadas como sprites GPU (`gl_PointSize`), com cor por atributo e tamanho atenuado por distância — o modelo "emitir pontos crus, projetar no vertex shader" em vez de rasterizar CPU. | https://docs.derivative.ca/ |
| **openFrameworks — depth→point cloud examples (ex.: `examples/gl/point-cloud`)** | Código-fonte | Padrão clássico: VBO com posições não-projetadas, vertex shader faz `gl_Position = MVP * pos` e `gl_PointSize = size / -mvPosition.z`; fragment usa `gl_PointCoord` para sprite circular com `discard` na borda. | https://openframeworks.cc/ |
| **KinectSDK — `NuiTransformDepthImageToSkeleton`** | Doc oficial | Já usado pelo bridge nos modos antigos: converte pixel depth → `Vector4` em **espaço skeleton/câmera** (metros) — é a fonte dos `f32 xyz` dos registros de 16B. | https://learn.microsoft.com/en-us/previous-versions/windows/kinect-sdk-1.8/jj131024(v=ieb.10) |
| **GLSL 1.20 spec — `gl_PointSize`/`gl_PointCoord`** | Spec | `gl_PointSize` define o diâmetro em pixels do sprite (clampado pelo driver); `gl_PointCoord` em [0,1]² dentro do fragment permite o falloff circular — base do fragment shader implementado. | https://registry.khronos.org/OpenGL/specs/gl/GLSLangSpec.1.20.pdf |

**Decisão aplicada:** pipeline de 3 estágios (bridge emite registros crus → C# expõe buffer + stats → renderer `GL_POINTS` com projeção pinhole no vertex shader). Rejeitado: splat CPU (custo/pixel, sem paralaxe), VBO dedicado `#version 150` (contexto SharpGL é compat-fixo — client arrays resolvem), step 1 (4× custo no bridge sem ganho visível).

### Complemento 2026-12-22 (nuvem humana luminosa e áudio)

| Fonte | Tipo | O que foi observado | Link |
|---|---|---|---|
| **PJ Creations — Kinect Pointclouds with Pops in TouchDesigner** | Tutorial em vídeo (referência do artista) | Silhueta humana branca e brilhante em fundo preto; fibras de pontos acompanham o corpo, com ajuste de reatividade ao áudio. Direção visual aplicada sem copiar a rede/operação do projeto. | https://www.youtube.com/watch?v=FQMhAx6HiJs&t=328s |
| **Derivative — How I Build Interactive Installations with Depth Cameras + TouchDesigner** | Tutorial/comunidade | POPs filtram nuvens de profundidade e máscaras removem regiões indesejadas; apoia usar player-index do Kinect para isolar a pessoa antes do envio ao renderer. | https://derivative.ca/community-post/tutorial/how-i-build-interactive-installations-depth-cameras-touchdesigner/74384 |
| **Derivative — Point Sprite MAT** | Documentação oficial | Sprite possui tamanho de tela controlável e atenuação próxima/distante; informa calibrar tamanho relativo à resolução e à densidade de pontos. | https://docs.derivative.ca/Point_Sprite_MAT |
| **Kinect v1 SDK Programming Guide** | Documentação técnica | Player index de profundidade só é preenchido com o stream de esqueleto habilitado. | https://schupen.net/lib/tu/Kinect%20for%20Windows%20SDK%20Programming%20Guide/Kinect.for.Windows.SDK.Programming.Guide.pdf#page=164 |
| **ElPepe101 — Kinect-TouchDesigner-point-cloud** | GitHub / projeto comunitário | Pipeline de depth TOP → Threshold/Level → pontos; filtra a profundidade antes de criar geometria, o que sustenta fallback por faixa de distância quando player-index não chega. | https://github.com/ElPepe101/Kinect-TouchDesigner-point-cloud |
| **Derivative — Palette:kinectPointcloud** | Documentação oficial TouchDesigner | O componente gera XYZ em metros a partir de depth e color; tamanho de ponto é ajustável. Confirma que depth é a geometria e a cor pode ser uma etapa selecionável. | https://derivative.ca/UserGuide/Palette%3AkinectPointcloud |
| **Derivative — Kinect SOP** | Documentação oficial TouchDesigner | No Kinect v1, oferece skeleton full/seated e near-depth mode; enumera canais de contagem de pontos. | https://docs.derivative.ca/Kinect_SOP |
| **Derivative — Kinect TOP** | Documentação oficial TouchDesigner | Confirma os modos independentes Color/Depth/Infrared/Player Index e descreve o remapeamento de espaço de profundidade para cor; manter geometria depth separada da textura RGB/IR ajuda a isolar falhas de tracking da captura. | https://docs.derivative.ca/Kinect_TOP |
| **NateJL — Kinect-Unity** | GitHub / Kinect v1 | Recebe depth continuamente por callback e filtra distância antes de exibir a pessoa; reforça validar primeiro frame depth e limiar de distância independentemente do RGB. | https://github.com/NateJL/Kinect-Unity |
| **Microsoft Learn — INuiSensor (SDK 1.8)** | Documentação oficial | API lista abertura/leitura/liberação de image frames, skeleton frames e transformação depth→color como operações distintas; sustenta os probes isolados usados para diferenciar stream depth de máscara/skeleton. | https://learn.microsoft.com/en-us/previous-versions/windows/kinect-1.8/hh855326(v=ieb.10) |
| **Derivative — Kinect Point Cloud Particles (Dean Cheesman)** | Tutorial TouchDesigner | Mostra filtrar pixels indesejados antes de aplicar cor, manipulação de pontos e feedback; apoia máscara/filtro no estágio de entrada e efeitos GPU depois. | https://www.youtube.com/watch?v=6SsMsgLgOHA |

**Aplicação:** nos modos 3D, usar player-index quando há amostra suficiente; se o SDK não popular esse índice, filtrar a camada mais próxima por profundidade em vez de descartar a imagem inteira. Depth continua definindo XYZ e RGB/IR identificam a textura de captura selecionada. O renderer torna os pontos menores e acrescenta deslocamento de baixa amplitude dirigido por bandas e onset para movimento fibroso sem perder a forma do corpo. RGB e IR seguem modos alternativos no Kinect v1; não são simultâneos.
### 2026-12-22 — HD User Facing / Hand Tracking diagnóstico

| Fonte | Tipo | O que foi observado | Link |
|---|---|---|---|
| **Microsoft Learn — Process media frames with MediaFrameReader** | Documentação oficial | `MediaCapture` enumera fontes e `MediaFrameReader` captura frames; o modo exclusivo pode falhar quando outro app controla a câmera. Mantemos uma única captura no app e compartilhamos frames com o detector. | https://learn.microsoft.com/en-us/windows/apps/develop/camera/process-media-frames-with-mediaframereader |
| **TouchDesigner MediaPipe — issue #34** | GitHub / comunidade VJ | Uma fonte de vídeo já aberta pode impedir o componente MediaPipe de abrir a mesma webcam; recomenda-se escolher uma única fonte e encaminhar o vídeo ao tracking. | https://github.com/torinmb/mediapipe-touchdesigner/issues/34 |
| **MediaPipe TouchDesigner** | GitHub | Exemplo de pipeline de webcam → landmarks → controles visuais, incluindo calibração da faixa de coordenadas; confirma a arquitetura de captura única e saída de landmarks. | https://github.com/LucieMrc/MediaPipe_TD_EN |

**Aplicação:** o hand tracking deste projeto também usa captura única: o app abre a HD User Facing e publica frames para o sidecar via memória compartilhada. A causa verificada aqui está depois da captura: selecionar `hand: osc` apenas abre OSC In, mas não inicia o sidecar Python; sem ele o status ficava em `waiting`. A interface agora explica como iniciar o detector e diferencia a ausência inicial de dados de um fluxo OSC interrompido. Não foi possível validar landmarks neste laptop enquanto o runtime Python estava ausente.

### Complemento 2026-12-23 (ganho visual por banda × EQ de monitor — separação análise/saída)

| Fonte | Tipo | O que foi observado | Link |
|---|---|---|---|
| **Resolume Forum — "Increase audio FFT gain & multiple external audio inputs" (Rene/Tecno`)** | Fórum | Pedido idêntico ao do usuário: "EQ no clip afeta o master output — e isso não deveria acontecer". Workaround da comunidade = EQ no clip só para o FFT, mas a solução correta é ganho dedicado no caminho de **análise**, separado da saída. | https://resolume.com/forum/viewtopic.php?t=9884 |
| **Resolume manual — Audio Preferences / Parameter Animation** | Doc oficial | "External FFT Input — you can boost the gain if the signal is coming too low" é preferência de **análise**, independente do audio output; e o "Gain" por parâmetro (L/M/H + fall) é o controle de sensibilidade visual por banda. | https://resolume.com/support/en/preferences |
| **TouchDesigner — AudioReactiveVisuals workflow / TDAudioAnalysis (JonathanDCohen)** | Comunidade/GitHub | Pipeline padrão: ganho/trim na etapa de **análise** (Analyze CHOP + bandas), EQ (Audio Band EQ / MEqualizer) só existe como insert na cadeia de áudio quando o artista quer timbre — nunca como controle reativo. | https://github.com/JonathanDCohen/TDAudioAnalysis |

**Decisão aplicada:** os sliders LOW/MID/HI saíram da cadeia de saída (`AudioOutputDevice` perdeu os biquads RBJ — monitor agora é resample+volume, bit-transparent) e viraram `audio.band_*_db` → `AudioModule` multiplica `_bands` por `DbToGain(dB)` após o trim de palco, antes do auto-range — mesmo ponto onde `CalibrationTrim` já atuava, então todos os consumidores (`u_audio_*`, medidores, generativos) veem o mesmo nível.

### Complemento 2026-12-23 (reorganização da barra de menus — convenção VJ)

| Fonte | Tipo | O que foi observado | Link |
|---|---|---|---|
| **Resolume manual/support — Vocabulary, Layouts, Decks** | Doc oficial | Vocabulário separa Clip/Layer/Group/Composition/Deck/Effect; painéis são escondíveis (View menu) e customizáveis; a organização mental é por FUNÇÃO (conteúdo × efeitos × saída), não por tipo de hardware. Decks = "record bag" organizado por contexto de uso. | https://resolume.com/support/en/vocabulary · https://resolume.com/support/en/layouts |
| **monoton / Haruma Tasaki — "Screen layout and MIDI controller mapping of my current VJ system"** | Comunidade VJ | Sistema VJ próprio (TouchDesigner): esquerda = material visual, direita = efeitos, topo = status/controles de saída — separação conteúdo/efeitos/saída como convenção de layout. | https://monotonmusic.com/articles/vj-system-layout-2025-12/en/ |

**Decisão aplicada:** barra de menus reorganizada de 5 grupos "gaveta" (Opções misturava REC+wall+qualidade; Configurações misturava status+painéis+saídas) para 5 grupos por função: **Arquivo** (projeto), **Saída** (tudo que determina o frame final: REC, tela cheia, test card, wall, program out, NDI out, qualidade, mídia fit), **Dispositivos** (entradas de hardware e protocolos: drivers, áudio, câmera, Kinect, MIDI/OSC/DMX), **Efeitos** (shader/generativo/só-vídeo), **Ajuda**. Nenhum handler mudou — só reparenting no XAML. `SyncOptionsMenu` passou a varrer `MainMenuBar` inteira (antes iterava `OptionsMenuRoot` — itens movidos de menu perderiam o check de scale:/media:/out:). Overlay de ajuda atualizado com os novos nomes.

### Complemento 2026-12-23 (modo `precolombian` → rã botânica Moche + chakana)

| Fonte | Tipo | O que foi observado | Link |
|---|---|---|---|
| **British Museum — vessel Am1920,0212.3 "Botanical Frog"** | Acervo | Descrição técnica do sapo botânico Moche: olhos esbugalados, boca larga, glândulas parótidas, orelhas/fangs/claws felinos, **bandas de pigmentação nas pernas**, mácula de jenipapo/feijões por todo o corpo, planta de mandioca no dorso e espigas de milho laterais. Modo de decoração: **slip pintado + low-relief + fine-line**. | https://www.britishmuseum.org/collection/object/E_Am1920-0212-3 |
| **The Met — Stirrup Spout Bottle: Frog (Moche, séc. II–V)** | Acervo | Sapo realista com **garganta inchada do macho coaxando** (bulge sob a boca), coloração em slip; rãs/sapos aparecem após a chuva → fertilidade/regeneração. | https://www.metmuseum.org/art/collection/search/316720 |
| **McClelland — "The Moche Botanical Frog" (Arqueologia Iberoamericana 10:30-42)** | Paper acadêmico | O Botanical Frog é **compósito**: anuro + felino + planta (Leptodactylus pentadactylus como base). Figuras compostas são a marca do panteão Moche; fine-line e low-relief são os dois suportes. | http://www.laiesken.net/arqueologia/pdf/2011/AI1003.pdf |
| **Donnan/McClelland categories — Dumbarton Oaks Moche Archive** | Arquivo | Categoria "Botanical Frogs" = 71 peças; "Geometric Designs" = 77 — a iconografia geométrica (incl. chakana/stepped fret) coexiste com o figural na mesma cultura. | https://www.doaks.org/resources/moche-iconography/donnan-mcclelland-categories |

**Decisão aplicada:** o modo `precolombian` do `GenerativeModule` foi reescrito com a rã como hero SDF (`frogDist`: corpo elíptico largo + 2 olhos + coxas dobradas + pés, `smin` orgânico, `breath` 0..1 inflando pelo MID/beat/kinect). Chakana renderizada **atrás e maior** que a silhueta, com oclusão `frogOcc` + erosão `fbm` → o traço se dissolve na rã (equilíbrio pedido pelo artista, em vez da sobreposição anterior). Detalhes iconográficos: pintas (polka dots) no dorso, bandas nas coxas, crista dorsal em 3 degraus (eco do stepped fret), boca larga com "dentição" em ticks, pupilas + glint que acende com HI/kinect. Paleta `andean()` enriquecida (ink/cream/terra/red/ochre/turq/maya) + jade `frogJade` para o dorso. Serpent rebaixado a fauna de fundo (peso 0.35, ocluído pela rã). Aliases e `u_*` intactos — zero mudança de renderer.
### 2026-12-25 — Exceções escapadas em módulo

| Fonte | Tipo | O que foi observado | Link |
|---|---|---|---|
| **Microsoft Learn — Exceptions and Exception Handling (C#)** | Documentação oficial | Recomenda capturar exceção somente quando a aplicação pode tratá-la e deixar o estado conhecido; uma captura genérica que apenas engole o erro não basta. Isso apoia marcar/quarentenar a unidade que falhou e tornar a falha visível. | https://learn.microsoft.com/dotnet/csharp/fundamentals/exceptions/ |
| **EXILED Loader — EnablePlugins** | GitHub / sistema de plugins | Cada plugin é habilitado dentro de try/catch próprio; uma exceção é contextualizada no log sem impedir o processamento dos demais plugins. O projeto adota o isolamento por módulo, sem copiar implementação. | https://github.com/Exiled-Team/EXILED/blob/master/Exiled.Loader/Loader.cs |

**Aplicação:** `ModuleManager` registra a primeira exceção escapada, deixa de invocar o módulo no ciclo de frames, tenta `Shutdown` normalmente e informa o nome no status. Não houve alteração na política de falhas tratadas internamente por cada módulo.

### Complemento 2026-12-25 — estados persistentes e agrupamento da saída

| Fonte | Tipo | O que foi observado | Link |
|---|---|---|---|
| **Microsoft Learn — MenuItem (WPF)** | Documentação oficial | `IsCheckable`/`IsChecked` representam o estado persistente de uma ação; submenus e separadores permitem agrupar comandos por função. O app mantém sincronização explícita porque alguns estados também mudam por atalhos e pelo painel de efeitos. | https://learn.microsoft.com/en-us/dotnet/desktop/wpf/controls/menuitem |
| **Resolume — Effects** | Documentação oficial / VJ | Efeitos podem atuar em clip, layer ou composição; efeitos de composição ocorrem após a mistura de layers. Isso reforça manter efeitos e saída em grupos distintos e nomear o escopo do FX. | https://resolume.com/support/effects |

**Aplicação:** a raiz do menu não mudou por causa do contrato existente. Dentro de Saída, ações ao vivo continuam diretas; destino e qualidade/enquadramento ficam em submenus separados. REC e Só vídeo mostram o estado também fora do menu; os LEDs de saúde incorporam falhas isoladas pelo manager.

### Complemento 2026-12-25 — estado indisponível de botões

| Fonte | Tipo | O que foi observado | Link |
|---|---|---|---|
| **Microsoft Learn — WPF dependency property value precedence** | Documentação oficial | Um `ControlTemplate` customizado pode substituir o feedback padrão do tema; um trigger explícito `IsEnabled=False` é o caminho para manter o estado desabilitado visível. Propriedades locais de texto podem prevalecer sobre o Foreground do estilo, por isso o estilo comum usa também opacidade e cursor. | https://learn.microsoft.com/en-us/dotnet/desktop/wpf/properties/dependency-property-value-precedence |

**Aplicação:** `PanelBtn` agora reduz opacidade e usa cursor de seta quando desabilitado. Não alterei os tamanhos tipográficos: a conferência de leitura a distância precisa do monitor/DPI de palco.

## 2026-12-25 — Grade e transformações por layer
- Resolume Support, “Clips” — https://resolume.com/support/clips — documentação da relação entre layers, slots de clipe e disparo por coluna; usada como referência de modelo de interação, sem impor mudança no schema atual.
- Resolume Support, “Decks” — https://resolume.com/support/en/decks — descreve layer como linha de slots e coluna como disparo conjunto; informa a diferença entre grade de performance e organização do deck.
- MadMapper, “Introduction to the User Interface” — https://madmapper.com/files/01-Introduction%20to%20the%20User%20Interface.pdf — separa coordenadas da fonte das coordenadas de superfície/output e documenta gestos de scale/rotate/corner; referência para manter transform da layer separado de mapping.

## 2026-12-25 — resolução e enquadramento de layer
- Khronos OpenGL Registry, `glGetIntegerv` / `GL_MAX_TEXTURE_SIZE` — https://registry.khronos.org/OpenGL-Refpages/gl4/html/glGet.xhtml — limite máximo de textura consultado no contexto; usado para evitar FBO acima da capacidade declarada.
- TouchDesigner GLSL TOP — https://docs.derivative.ca/GLSL_TOP — resolução de render customizável e impacto da resolução em custo/detalhe; usado como referência para escala de FX independente da saída.
- Resolume Support, “Clips” — https://resolume.com/support/clips — modos de ajuste/recorte e disparo por coluna, referência para vocabulário de enquadramento e organização da grade.

## 2026-12-25 — Fase 3: estado de mídia e isolamento de mapping
- Resolume Support, “Media Manager” — https://resolume.com/support/en/media-manager — mídia offline é um estado operacional que precisa ser localizado e reconectado pelo operador; referência para identificar erro junto ao clip/layer em uso.
- Resolume Support, “Output Transformation” — https://resolume.com/support/en/output-transformation — seleção de entrada, geometria de slice e transformação de saída são ajustes distintos; referência para manter mapping de surface independente da transformação da layer e do programa.

**Aplicação:** os avisos acompanham somente a cena em audição, porque cenas inativas não têm suas fontes resolvidas pelo renderer. A consulta à assinatura de estado acontece no pulso de interface de 1 s; painéis só são refeitos quando o estado/erro muda.

## 2026-12-25 — Runtime LTS e dependências NuGet
- Microsoft .NET lifecycle — https://learn.microsoft.com/en-us/dotnet/core/releases-and-support — .NET 9 saiu de suporte em 2026-11-10; .NET 10 LTS está ativo até 2028-11-14. Base para retargetar o app antes de permanecer sem correções de runtime.
- NAudio 3.4.0 release notes — https://github.com/naudio/NAudio/releases — corrige descarte WASAPI concorrente com `PlaybackStopped` e corrida de Stop/Dispose em WaveOut; mudança relevante para playback/captura sem alterar os contratos usados pelo app.
- NuGet `System.IO.Ports` 10.0.16 — https://www.nuget.org/packages/System.IO.Ports/10.0.16 — patch estável da linha .NET 10 disponível para a dependência serial do DMX.
- NuGet `System.Drawing.Common` — https://www.nuget.org/packages/System.Drawing.Common/10.0.16 — a restauração reportou NU1510 para o pin explícito no app WPF; remoção deixa o pacote do Windows Desktop fornecer a assembly e elimina uma referência direta redundante.
- xUnit Visual Studio adapter 4.0.2 — https://xunit.net/releases/visualstudio/4.0.2 e NuGet `Microsoft.NET.Test.Sdk` 18.13.0 — adapter atual declara suporte a xUnit v1/v2/v3 e .NET 8+; SDK atual mantém integração VSTest.
- SharpGL 3.1.1 — https://www.nuget.org/packages/SharpGL/3.1.1 — pacote sem atualização NuGet mais recente desde 2020; sem alternativa compatível validada, manter e monitorar é menos arriscado que trocar o renderer.

**Trade-off:** upgrade de runtime é uma mudança grande, mas .NET 10 já está instalado neste host e o projeto é Windows-only. As versões de Microsoft `System.*` foram alinhadas ao patch .NET 10; NAudio/test tooling foram atualizados nas versões estáveis disponíveis. Não migrar xUnit v2 para v3 nem trocar SharpGL neste lote.

## 2026-12-25 — Captura Studio 24c e controles de áudio reativo
- Microsoft Learn, `waveInGetDevCapsW` — https://learn.microsoft.com/en-us/windows/win32/api/mmeapi/nf-mmeapi-waveingetdevcapsw — `WAVEINCAPS` é a descrição/capacidade do dispositivo waveIn; a enumeração observada no host identificou a entrada física Studio como estéreo (2 canais). O app abria esse endpoint em mono, podendo omitir sinal do segundo canal.
- Microsoft Learn, “Devices and Data Types” — https://learn.microsoft.com/en-us/windows/win32/multimedia/devices-and-data-types — recomenda WASAPI/Audio Graphs para código novo e descreve Waveform Audio como API legada; mantemos MME como default por validação histórica do app e WASAPI shared como escolha explícita.
- NAudio, “WasapiRecorder” — https://github.com/naudio/NAudio/blob/main/Docs/WasapiRecorder.md — shared capture usa endpoint de gravação enumerado por `MMDeviceEnumerator`; no host o nome WASAPI inclui `Studio 24c` completo, enquanto WAVEINCAPS do endpoint físico MME é limitado ao campo de 32 caracteres.
- Resolume Support, “Parameter Animation” — https://resolume.com/support/parameter-animation — fluxo de áudio visual seleciona a entrada de áudio antes de usar o sinal para dirigir parâmetros; referência para aproximar seleção/status da entrada do bloco de medidores e manter a configuração de dispositivos acessível.

**Aplicação e evidência local:** `--list-audio` encontrou 7 entradas MME, incluindo `Mic/Inst/Line In 1/2 (3- Studio…` e `Virtual 1/2 (3- Studio 24c)`. Abrir a primeira com MME confirmou 48 kHz, mas estava em `ch=1`; WASAPI shared abriu o endpoint com nome completo em 48 kHz, estéreo. A captura agora tenta estéreo primeiro para devices de 2+ canais e faz downmix L+R (com fallback mono); o painel apresenta driver/fonte/canais, toggle visível e refresh. A tecla A funciona com ComboBox fechado focado, mas preserva edição de texto e seleção quando o dropdown está aberto.

- Microsoft Learn, `DXGI_GPU_PREFERENCE` — https://learn.microsoft.com/en-us/windows/win32/api/dxgi1_6/ne-dxgi_gpu_preference — descreve a preferência High Performance para GPU dedicada e Minimum Power para integrada; a preferência seleciona um adaptador para o app, não soma GPUs num contexto.
- NVIDIA Optimus Rendering Policies — https://developer.download.nvidia.com/devzone/devcenter/gamegraphics/files/OptimusRenderingPolicies.pdf — documenta seleção de GPU dedicada para renderização e exibição física ainda conectada à integrada. O projeto mantém a escolha no Windows por executável para evitar export nativo específico no app .NET.
- Microsoft Learn, Garbage collector config settings — https://learn.microsoft.com/en-us/dotnet/core/run-time-config/garbage-collector — configurações de GC afetam uso de heap/throughput; manter o GC padrão de aplicação desktop evita impor um teto de RAM sem medidas que o justifiquem.
- Microsoft Support, “Optimizations for windowed games in Windows 11” — https://support.microsoft.com/en-us/windows/hardware/display-graphics/optimizations-for-windowed-games-in-windows-11 — documenta a preferência gráfica por aplicativo, as opções Let Windows decide/Power saving/High performance e que é preciso reiniciar o app.

## 2026-12-25 — Point cloud estruturado (grade fixa, wire/mesh e auto-órbita)
- [TouchDesigner — Grid POP](https://docs.derivative.ca/Grid_POP) e [Connectivity POP](https://docs.derivative.ca/Connectivity_POP): conectividade por linhas/line-strips em X e Y sobre uma grade de pontos; base para ligar vizinhos de linha/coluna na malha `GL_LINES` sem alterar o registro de 16 B.
- [Stack Overflow — Create mesh from point cloud on a 2D grid (Kinect/OpenGL)](https://stackoverflow.com/questions/27108536/creat-mesh-from-point-cloud-on-a-2d-grid): descarta arestas/triângulos quando Z entre vizinhos passa de um threshold e trata buracos de profundidade inválida; referência direta para `PcLineDepthJumpM = 0,08 m` e slots `alpha=0`.
- [Microsoft — Azure-Kinect-Samples, PointCloudShaders.h](https://github.com/microsoft/Azure-Kinect-Samples/blob/master/body-tracking-samples/sample_helper_libs/window_controller_3d/PointCloudShaders.h): reconstrói posição 3D e normais a partir dos vizinhos imediatos do pixel de depth e marca leitura inválida como zero; confirma adjacência estruturada em vez de reconstrução arbitrária de malha.
- [kevinraymond/touchdesigner-effects — build_point_cloud.py](https://github.com/kevinraymond/touchdesigner-effects/blob/main/effects/point_cloud/build_point_cloud.py): nuvem de grade com profundidade como Z, câmera que oscila sozinha ("as the camera sways round it, the depth shows") e parâmetros Turn/Tilt/Sway; referência para auto-órbita suave e preservação da cor da imagem no modo colorido.
- [ic23/KinectPyEffects](https://github.com/ic23/KinectPyEffects): filtro de bordas em descontinuidades de depth (10–200 mm) e tamanho de ponto atenuado por profundidade em pipeline Kinect v1; apoia o corte de 80 mm e os sprites atenuados, sem adotar compute shader (fora do contexto OpenGL legado do projeto).

## 2026-12-26 — Point cloud 3D audio-reactive (nível/centroide/fase)
- [uisato — Realtime Audioreactive Pointclouds (TouchDesigner presets)](https://www.patreon.com/uisato/posts/realtime-v1-5-85942736): sistema maduro de nuvem de pontos Kinect dirigindo tamanho, deslocamento e cor pelo áudio em tempo real; confirma que o nível do programa deve modular a amplitude global do movimento, não só bandas isoladas.
- [Derivative — Audio Reactive 3D Point Clouds in TouchDesigner](https://derivative.ca/community-post/tutorial/audio-reactive-3d-point-clouds-touchdesigner/68021): técnica canônica de instancing de pontos reativos a áudio; transientes e nível sustentado atuam em canais separados (burst vs. respiração).
- [devangkantharia/Heineken-Audio-Reactive-Digital-Mirror](https://github.com/devangkantharia/Heineken-Audio-Reactive-Digital-Mirror): instalação festival com Kinect + áudio reativo em TouchDesigner; matriz depth→pontos com energia proveniente do sinal sonoro.

## 2026-12-26 — Nuvem de pontos 3D a partir de fonte 2D (webcam/NDI)
- [Kaggle/discussions & ShaderToy "point cloud from image"](https://www.shadertoy.com): técnica consagrada de depth-from-luminance — pixel claro = perto, escuro = longe — produz o relevo "foto em 3D" sem sensor de profundidade; adotado como `PointCloudSynth` (luma Rec.601 + gamma 0,75 → z em 0,85–4,40 m).
- [TouchDesigner — Camera COMP → point cloud workflows](https://derivative.ca): fontes de vídeo 2D alimentam geometrias de pontos via grade amostrada; a grade fixa 320×240 replica o Grid POP do pipeline Kinect para reutilizar a malha `GL_LINES` sem código novo.
- Isolamento por URI (`:pointcloud` sufixo) segue o mesmo padrão de `kinect:*:mic` e mantém webcam/NDI independentes do hardware Kinect — a arbitragem USB existente (webcam↔kinect, last-demand-wins) continua valendo.

## 2026-12-27 — Performance: overdraw de point sprites, overlay WPF e upload BGRA
- [Owen Hindley — Depth Scatter Rendering in TouchDesigner](https://www.owenhindley.co.uk/blogposts/depth-scatter/): avisa explicitamente que geometrias de ponto grandes causam "lots of overdraw" e derrubam o viewer; confirma que o custo do point cloud é fill-rate/overlap de sprites, não contagem de vértices — base para medir `pc-layer` por passe e reduzir densidade de wire em vez de mexer no visual dos sprites.
- [TouchDesigner — Point Sprite MAT](https://docs.derivative.ca/Point_Sprite_MAT): point sprites são a técnica padrão de render de nuvem de pontos em VJ; tamanho/escala controlados por parâmetro — valida manter `gl_PointSize` por profundidade e não inflar sprites para compensar.
- [arXiv 2204.01287 — Software Rasterization of 2 Billion Points](https://arxiv.org/html/2204.01287v1): estado da arte descarta fragmentos ocluídos cedo (early-depth) — em GL legado sem depth-prepass o equivalente pragmático é reduzir overdraw e uploads, não reescrever o rasterizador.
- [Microsoft Learn — WriteableBitmap](https://learn.microsoft.com/en-us/dotnet/api/system.windows.media.imaging.writeablebitmap): `WritePixels` é o caminho documentado para update fora da thread de UI (TryLock interno) — sustenta manter o `ProgramOut-Presenter` cross-thread em vez de marshalar cada frame pelo Dispatcher.

## 2026-12-27 — Fumaça do point cloud dirigida pelo microfone do Kinect
- [uisato — Realtime Audioreactive Pointclouds v2.0 (TouchDesigner)](https://www.patreon.com/uisato/posts/realtime-v1-5-85942736): presets maduros de nuvem Kinect onde o áudio dirige comportamento das partículas, incluindo **disintegration of the body into ash** — pontos do corpo se desprendem e viram cinza/faísca com o som. É a referência direta do efeito `u_smoke`: seleção estável por hash de posição + loop de vida `fract(time*speed+seed)` + subida em Y com redemoinho lateral.
- [Derivative — gpuParticles / audio-reactive particle workflows](https://derivative.ca): partículas instanciadas com vida por partícula (`life`/`seed`) é o padrão canônico — como o point cloud do projeto é reescrito por frame via client arrays (sem estado persistente por partícula), o loop determinístico `fract(u_time*speed+seed)` é o equivalente exato: mesma partícula, mesma trajetória, zero estado extra.
- Decisão de canal: o PCM do `kinect:*:mic` já alimenta o barramento principal via `PcmSink`; a fumaça usa análise **dedicada** (`UpdateMicStats`: RMS×7 + onset por salto vs. média móvel) para não disputar o envelope do programa — fala/batidas próximas ao array viram "puffs" sem poluir `u_audio_*` da música.

## 2026-12-28 — Program-out preto: WriteableBitmap.WritePixels não é thread-safe
- Evidência própria (sonda `--program-out --out-screen=1 --smoke-latency`): `WritePixels` na thread "ProgramOut-Presenter" lançava `InvalidOperationException` (VerifyAccess do DispatcherObject) em TODO frame — o `catch{}` escondia e a janela ficava preta para sempre. Frames fluíam (`cap-prog ~1ms`), a falha era só no present WPF.
- Correção: dreno do slot pending movido para `DispatcherTimer` na UI thread (~30fps, latest-wins preservado) — única thread autorizada pelo VerifyAccess. Custo medido: ~2-3fps de impacto no console (fps_avg 29,9 com program-out 1080p ativo vs ~32 sem), ordens de melhor que o flip+WritePixels síncrono original (~8fps).
- Lição para a regra de ouro: a suposição anterior ("TryLock interno = thread-safe") estava errada para `WriteableBitmap` no .NET 10 — sempre validar comportamento de threading com sonda antes de afirmar no comentário.

## 2026-12-28 — Interface: coerência, tema minimalista e refresh focado no visível
- [Resolume Arena — Interface Layouts](https://resolume.com/support/en/7.6/layouts): painéis podem ser ocultados/movidos e salvos em layouts; cor identifica clipes/grupos/colunas/layers; esconder o que não está em uso reduz ruído visual. Observação: o console já tem workspaces salvos no projeto (`ui`), então a limpeza da UI seguiu na direção de remover duplicatas (PANIC, botões de projeto no rodapé) e padronizar a linguagem dos títulos, sem criar outro sistema de layouts.
- [Mago — Video Wall Controller vs Software](https://mago.io/blog/video-wall-controller-vs-software): controlador de software multi-display concentra roteamento e preview de todas as telas num console só, com canvas por display; hardware é roteamento fixo. Observação: o Video Wall 2×2 + Program Out são o caminho de saída; o refresh da UI do console para de repintar painéis escondidos em tela cheia e só atualiza a aba/pane visível, liberando a thread de UI para o present da saída.
- [UX Pilot — 12 Dashboard Design Principles](https://uxpilot.ai/blogs/dashboard-design-principles): carga extrínseca/clutter (46,7% de sobrecarga relatada), Lei de Fitts (ações críticas grandes e alcançáveis), Lei de Hick/divulgação progressiva, agrupamento Gestalt, contraste acessível (4,5:1) e rótulos que não dependem só da cor. Observação: PANIC único e grande no topo, ações do Video Wall com hierarquia primária/secundária/perigo (cor + rótulo), estados das áreas como chips `ATIVO`/`DESLIGADO` e status de fonte com texto + cor (não só cor).
- Nenhuma biblioteca, dependência ou código externo foi adicionado; as referências orientaram apenas organização visual, linguagem e gating de refresh.
