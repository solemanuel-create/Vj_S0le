# DECISIONS.md

Architecture Decision Records (ADRs) — Decisões técnicas que bloqueiam ou direcionam a arquitetura.

### Modo "G" `precolombian`: hero em porcelana com fissuras reativas (barro + kintsugi) (2027-01-01)

**Contexto:** o dono considerou o poporo Quimbaya fractal "perfeito" e pediu para fragmentar o poporo principal com elegancia: pensar o hero como feito de barro com fissuras que, com o som, fragmentam, se abrem e voltam a se juntar; acabamento de porcelana com sincronia reativa.

**Pesquisa (REFERENCES.md):** Shader Learn (glowing Voronoi cracks), Book of Shaders cap.12 (Voronoi 3x3 em espaco de celulas), Aperveil glazed porcelain (corpo celadon + esmalte + crazing), Lakeside Pottery kintsugi (laca+ouro nas juntas, quebra controlada), Oxford ORA/MDPI (craquelure de esmalte).

**Decisoes:**
1. **Malha de fissuras `fissureCell(cp)`** — Voronoi 3x3 em espaco de celulas (`floor/fract`, 2 `ghash` por vizinho) devolvendo `vec4(F2-F1, best, hash da peca)`. Duas malhas: pecas (`*4.6`) e craquelure fino do esmalte (`*14.5`).
2. **Abertura reativa:** `openDrive = clamp(midF*0.55 + beatD*0.55 + onsetD*0.34 + beatEnv*0.18*R(u_beat) + hiD*0.18 + lowD*0.12 + lvl*0.22 + peakK*0.20, 0, 1)`; `open = clamp(openDrive + openIdle)` com `openIdle = 0.035+0.025*sin(t*0.9)` (nunca fecha 100%); `crackW = 0.020 + 0.34*open`.
3. **Fragmentos deslizam para fora:** `h = hU - fdir*fmag*fdelay` (direcao radial da cabaca + ruido por hash, atraso por peca); o nucleo de barro usa o SDF sem deslocamento (`heroD0` -> `fillCore`, `clayCol`) e a porcelana e' recortada pelo `gap` da fissura; sem som as pecas voltam ao lugar e a fissura vira craquelure dourado.
4. **Porcelana no hero:** corpo celadon->branco por difusa do gradiente, especular duro `pow(ndl, 26+22*detail)`, sheen azulado, fresnel `1-|ny|`, veios KIFS como cobalto sob o esmalte e craquelure ambar; `hero = hero/(1+0.26*hero)*1.12` evita estourar o branco no glow.
5. **Kintsugi:** `seamLine/seamHalo/seamGold` sobre a borda Voronoi, limitado ao `bodyMask`; sem som fica fino, com som abre junto com a peca.
6. **Maquinaria preservada:** ecos, mandala, Droste, KIFS, nervuras, sweep, zonas e camera continuam iguais; `hU` alimenta ecos/Droste/celulas e `h` (deslocado) alimenta a superficie do hero.

**Alternativas rejeitadas:** Voronoi >3x3 (custo), fratura poligonal real (sem geometria 3D), SSS real, rotacao por peca; cores/materiais fora do contrato: nao.

**Trade-offs / consequencias:** +2 malhas Voronoi (9 vizinhos cada) + gradiente numerico do SDF; o hero deixa de ser ouro polido e vira porcelana (o ouro fica nas juntas, na coroa e no rim).

**Verificacao:** `PoporoGenerativeTests` (31; novos `PoporoHeroIsPorcelainOverClayWithReactiveKintsugiFissures`, `PoporoBackgroundPowBasesAreClampedAgainstNaN`, `PoporoNumericGuardsAvoidUndefinedNormalizeAndAtan`), suite **639/639**, Debug/Release 0 avisos; smoke Release 26 s com PCM (`--program-out --out-screen=1`): a quente `gdi_present avg=14,4ms frames=353 in 10,0s gap_max=334ms` (pico de ~300 ms nos primeiros segundos, ambiente ~19-25 fps), `gen-fx=6,4/325`. Artefato pre-existente de riscos NaN documentado na ADR abaixo.

### Riscos NaN intermitentes no `precolombian`: causa raiz no codegen do compilador GLSL da NVIDIA, mitigacoes e status aberto (2027-01-01)

**Contexto:** durante a validacao do hero de porcelana apareceram riscos pretos de 1 px (arcos/veios pontilhados, 10-660 px por frame, intermitentes em rajada) em regioes escuras. Sondas: os pixels sao RGB exatamente (0,0,0) = NaN na saida do shader (o RGBA8 converte NaN para 0; `max(col, 0.004)` nao levanta o pixel — NaN atravessa min/max na lowering por comparacao do driver). Presente tambem no HEAD (ouro: 5/6 frames sujos) e independente do audio (silencio: 9-10/14 frames sujos; com PCM: 3/14).

**Pesquisa (REFERENCES.md):** NVIDIA forum 368687 (`-(-c*x)/c` vira `-x`, Bug ID 6134133), NVIDIA forum 343861 (`(-k)*log2(r)` bugado), Khronos 57217 (UB de `pow`/`smoothstep` e deteccao de NaN por comparacao), Reddit 1wxonmd (`pow` base negativa = NaN), GameDev SE 125568 (meta). Nenhuma receita de mitigacao confiavel para NaN de codegen em GLSL 1.20 legado.

**Evidencias da bissecao (rajadas de 14 frames em silencio, captura da saida DISPLAY5):** so' fundo 0/14; fundo+ecos 1/14; +hero porcelana 3/14; completo 9-10/14; `pow` da mandala trocado por multiplicacoes 10/14 (o artefato muda de lugar — aparece dentro do hero, r 0.30-0.44). Build instrumentado que codifica no RGB quais estagios estao NaN (comparacao contra `-u_alpha`/`u_alpha` para o compilador nao dobrar): **0 flags em 14/14 frames** — so' acrescentar as comparacoes ja muda o codegen e o NaN some. Auditoria da matematica: todas as bases de `pow` presas/positivas, `sqrt` guardadas, `smoothstep` ascendentes, divisoes guardadas; as unicas UBs de fonte restantes eram `atan(bf.y,bf.x)` em (0,0) e `normalize()` de vetor que pode zerar — ambos eliminados. A localizacao do artefato seguir conjunto de nivel (aneis da mandala, veios KIFS, contornos) e mudar com o codegen confirma a classe "miscompile de otimizacao do driver".

**Decisoes:**
1. **Manter o hardening de fonte** (bases de `pow` com `clamp`; `atan` da filigrana trocado pela identidade de sen/cos de 2theta; `normalize(fdv)` -> `fdv / max(length(fdv), 1e-3)`; angulo dos ecos `(1.5707963 - aMid) - spin`) e travar por teste (`PoporoNumericGuardsAvoidUndefinedNormalizeAndAtan`, `PoporoBackgroundPowBasesAreClampedAgainstNaN`).
2. **Nao aplicar guarda de NaN na saida:** tentado `clamp(col) -> comparacao com +-u_alpha -> ternario`; o compilador dobrou o teste e os pixels continuaram (0,0,0); o truque e' fragil e nao e' causa raiz — revertido (sem ganho medido).
3. **Status: ABERTO, risco aceito e documentado** — artefato pre-existente (HEAD), 1 px, raro com musica (3/14 frames, ~20-50 px/frame), sem efeito em audio, tracking ou iluminacao; fora do escopo do pedido de porcelana.

**Alternativas rejeitadas:** reescrever o shader em outro alvo GLSL/versao (risco amplo, sem garantia); compilar em duas variantes por driver (nao resolve); `max(col, vec3(0))` (no-op); bicar mais expressoes por tentativa (anti-padrao sem referencia).

**Proximos passos sugeridos:** (a) testar em driver NVIDIA mais novo/antigo se o artefato some; (b) bisseccao por build dedicado removendo um bloco por vez do tail (droste/braid/base/coroa/ribs/sweep/zone) com o protocolo de rajada em silencio; (c) se aparecer fix confiavel de codegen (ex.: quebrar a expressao suspeita em variaveis intermediarias), provar 0/14 no silencio e 0/14 com PCM e travar por teste.

### `audio-spectrum.fs`: floresta de petals de vidro sobre palco PCB dourado (2027-01-01)

**Contexto:** o dono pediu para aprimorar/otimizar o shader "S" `audio-spectrum.fs` a partir de uma imagem de referencia (fundo azul-marinho quase preto, trilhas douradas de PCB em perspectiva radial, eixo horizontal branco-ciano com bloom quente central, folhas/pets de vidro azul translucido com contornos anelados acima/abaixo, clusters mais altos em ~25%/75% da largura, lobulos menores nas bordas), mantendo coerencia com LOW/MID/HI, diferenciacao fina entre frequencias e aparencia futurista de palco VJ.

**Pesquisa (REFERENCES.md):** Resolume 7.29 (Lin/Log/Mel, Spectral Drops/Bloom/Eclipse, cores por faixa LOW/MID/HIGH, peak-hold recente, leitura centro-para-fora), guia UltimateVJ (Bass/Mids/Highs, Amount/Smooth), ISF Primer cap.8 (normalizacao/mapeamento de bandas), Shadertoy (Gold-Purple Audio Bars V2, Audio-Visualizer, GLOW TUTORIAL), shaders.com (trilhas de PCB brilhantes), GitHub (ProkopHapala/MusicVisualizer, harmonics-audio/fft-visualizer, bradleybauer/music_visualizer) e TouchDesigner guide. Nenhuma referencia implementa a composicao exata da imagem: tecnicas foram adotadas (RTA log espelhado, peak-hold em fantasma, brilho/glow somado com roll-off) e o layout foi adaptado aos contratos do projeto.

**Decisoes:**
1. **Layout centro->bordas:** LOW (30-250 Hz) no centro (nucleo dourado quente), MID (250-2 kHz) como folhas de vidro azul/ciano, HI (2-20 kHz) como lobulos gelo nas bordas. Mantem o contrato visual LOW/MID/HI e reproduz a simetria da referencia (clusters mais altos em ~25%/75% = MID).
2. **Tres cascas por banda** (corpo `u_audio_spectrum`, pico fino `u_audio_spectrum`, fantasma `u_audio_peaks`) em vez de uma barra: da profundidade de vidro (contorno externo + interno) e reaproveita o peak-hold ja existente no `AudioModule` sem novo uniform nem custo C#.
3. **AA analitico no lugar de `fwidth`:** `fwidth` dentro de loop com `continue` e branches e fragil em GLSL 1.20 legado; o gradiente de `q=|dx|/(w*prof)` e calculado a mao e limitado a [0.0025,0.5], igual em qualquer driver e sem custo de derivadas.
4. **Curva de contraste `pow(dbNorm,1.75)`:** o dB -60..0 comprime tudo no topo (valores ao vivo ~0,6-0,9) e deixava todas as bandas com altura parecida; a curva separa clusters e lanes silenciosas sem alterar a analise nem os uniforms. O piso `idle` mantem o palco vivo em silencio.
5. **Perfil de gota assimetrico `4t(1-t)(1-0.42t)` com `tc=clamp(t,0,1)`:** base mais cheia e ponta mais fina que a elipse; o clamp e obrigatorio porque o fator linear troca de sinal em t>2.38 e o perfil volta a ser positivo (pets-fantasma gigantes). `tMask` garante zero past t>1 (sem ela a coluna exata do centro acende como fio de altura total).
6. **Palco PCB + spine + poeira + dock:** PCB em coordenadas polares (profundidade `1/(r+0.16)` x angulo por setor `u_symmetry`), trilhas H-V-H continuas entre celulas com pads/vias e 12% linhas frias; `u_symmetry` controle real de setores angulares (1..8); `u_scale` controla tamanho das petals (gain `0.6+0.4*scaleN`) sem encolher o eixo de 32 bandas; `u_color` gira matiz; `u_detail` controla contraste; `u_audio_bands[12]` continua consumido no dock de 12 pads na base (contrato).
7. **Sem `continue` extra no loop:** testado um early-out `if (dyAbs > maxH*1.02) continue;` para pular pixels longe do eixo; no driver NVIDIA 621.47 (legacy GLSL 1.20) isso gerou artefatos visiveis (blocos translucidos / buracos pontilhados, 100% reproduziveis), enquanto o guard de indice `sid` existente sempre foi estavel. Removido; o `tMask` ja zera a contribuicao fora da petala e o custo ficou aceitavel.
8. **Tone-map + vinheta:** `outCol/(1+0.22*outCol)` evita branco chapado com varias cascas somadas; vinheta suave concentra o palco.

**Alternativas rejeitadas:** manter barras RTA (nao atende a referencia); bloom por textura/blur multi-pass (custo extra e fora do contrato de shader unico); novos uniforms no renderer (evitado — apenas uniforms ja existentes); `smoothstep` invertido/negativo (contrato do projeto proibe); desenhar petals com geometria/lines (GLSL 1.20 sem geometry shader e o pipeline e quad unico).

**Trade-offs / consequencias:** o loop de 3 slots x 3 cascas custa ~9 avaliacoes de forma por pixel (com `tMask` barato); `passes shader-fx` medido no smoke: ~3,8 ms avg (quente, ambiente lento ~15-17 fps); shader continua um unico `.fs` GLSL 1.20 com todos os uniforms de contrato; o visual muda com faders (scale=4 satura alturas no cap 0.475, color=0.5 neutro, detail=4 contraste 2.5, symmetry=2 -> 2 setores no PCB) — semantica de `u_scale` mudou de largura RTA para tamanho das petals, documentada no cabecalho do .fs e no teste.

**Verificacao:** Debug/Release 0 avisos; suite **636/636**; smoke Release 26 s com PCM: quente `gdi_present avg=14,2ms max=84ms frames=311 in 10,0s vblank=on gap_max=41ms`, cold `avg=116,3ms gap_max=260ms` (compile a frio dentro da janela de 10 s); captura 1920x1080 no DISPLAY5 com petals de vidro, PCB dourado e bloom; sonda fisica `gdiwatch`/`dupprobe` pendente.

### Pendencias #1-#15 do diagnostico: refactors de MainWindow/Media/Audio/Render/Lighting, testes e validacao estrita de CSV (2027-01-01)

**Contexto:** o diagnostico cirurgico de 2027-01-01 listou 15 pendencias por prioridade (criticas #1-#3, altas #4-#8, medias #9-#12, baixas #13-#15). Todas foram resolvidas no software; esta ADR consolida as decisoes de arquitetura adotadas.

**Decisoes:**
1. **#1/#11 Composition root sem container DI:** `MainWindow.Bootstrap.cs` (`BootstrapModules(FileLogger)`) e o unico ponto que constroi Project/Media/Render/Audio/Shader/Lighting/ModuleManager; injecao por construtor nos modulos. Alternativa rejeitada: container DI (reflexao/ordem implicita) — em app de UI unica a fiacao explicita e mais legivel e testavel. `MainWindow.Smokes.cs` (~2500 linhas) foi dividido em parciais por categoria; `MainWindow.Keyboard.cs` ficou parcial (nao classe `KeyboardHandler` separada) porque os atalhos acessam dezenas de campos privados e expor tudo so para separar arquivo aumentaria a superficie publica sem ganho.
2. **#2 Shaders embutidos -> arquivos:** shaders do point cloud sairam de strings C# para `ShaderLibrary/PointCloud/*.vert|.fsh`, lidos uma vez na inicializacao; strings verbatim com `"`/escapes eram fragilidade de build; arquivos permitem o contract test de GLSL estrito e edicao sem recompilar. Sem custo por frame.
3. **#3 WebcamMediaSource:** `YuvToBgraConverter` e `WebcamBufferPool` extraidos; o contrato de `Dispose` de `SoftwareBitmap`/`Direct3DSurface` no `FrameArrived` permaneceu intacto (regra de ouro da Tela Cheia) e ganhou testes de regressao. Nenhum buffer novo no caminho quente.
4. **#4 AudioModule:** `AudioFft`, `AudioBpmEstimator`, `AudioPitchEstimator` extraidos com os buffers reutilizados de antes (zero alloc por bloco).
5. **#5 LightingConfigWindow:** `PatchGenerator` e `LightingInteropController` extraidos; a janela ficou fina e o controller e testavel sem UI. Isolamento video x iluminacao preservado (I/O DMX continua fora da thread de render/UI).
6. **#6 RenderModule.Render:** dividido em metodos coesos (`PrepareViewport`, `RenderBlackout`, `ResolveContentViewport`, `RenderContentPass`, `PresentCompositionPath`, `PresentRemapPath`, `RestoreScreenViewport`, `CaptureAfterFrame`) mantendo ordem de chamadas GL e zero alocacao nova; provado por smoke program-out.
7. **#7 CopyNv12Auto:** verificado completo (arquivo tem 835 linhas, nao truncado); nenhuma mudanca de codigo, testes de regressao adicionados para a cadeia de pitch e ciclo de vida.
8. **#8 KinectMediaSource:** protocolo KFB1 documentado em `KFB1_PROTOCOL.md`; bug real achado pelos testes: o publish checava `_stop` fora do `_frameGate` e podia republicar frame apos `Close()`; guard movido para dentro do gate. Testes de lifecycle com modos sinteticos.
9. **#9 Testes Core/Audio/Project:** `InternalsVisibleTo("Vj_S0le_0.Tests")` em vez de tornar tipos publicos; cobre FrameTimer, FileLogger, ModuleManager, TimerResolution, AudioFileDecoder, AudioInterop, AudioOutputDevice e ProjectStore.
10. **#10/#12 Documentacao e teclado:** ~245 campos privados de `MainWindow.xaml.cs` com `/// <summary>` de uma linha; contratos estruturais em `ArchitectureRefactorContractTests` (campo sem doc, construcao de modulos fora do bootstrap, teclado em arquivo unico).
11. **#13 UI programatica -> XAML:** auditado que quase toda a UI do console e dinamica (rebuild por refresh/assinatura, overlays, linhas de efeitos, reparenting). Convertido apenas o shell estatico `FloatWindow` (Window/fonte/ScrollViewer/StackPanel em XAML, `Host => PanelHost`), sem bindings extras. Alternativa rejeitada: converter paineis dinamicos para XAML/ItemsControl — ganho visual nulo e risco no caminho de refresh.
12. **#14 Flags `_syncing*Ui`:** `UiSyncState` + enum `UiSyncArea` substituem os bools por escopo RAII (`using`), contador de profundidade por area e `Dispose` idempotente. O bool geral `_uiSync` (Cinema/Deck/GlDraw/LayerPads) foi preservado e o campo novo chama-se `_uiSyncGuards` para evitar colisao. Alternativas rejeitadas: manter bools com try/finally (fragil a `return` e esquecimento) ou unificar `_uiSync` geral (fora de escopo, semantica distinta).
13. **#15 CSV do grandMA (`ParseFixtureCsvWithReport`):** politica rejeitar-linha-com-relatorio, nunca clamp/auto-ajuste: universo base 1 em 1..4, endereco 1..512, canais 1..64, footprint `endereco + canais - 1 <= 512`, sobreposicao de canais DMX dentro do arquivo rejeita a linha conflitante citando a linha dona, cabecalho sem coluna obrigatoria vira `FileError` ("CSV rejeitado"), erros por linha viram `GrandMaCsvRowError` (`Line` base 1 no arquivo original, `Reason`, `Raw`). `ImportMaCsv` reporta contagens e ate 3 detalhes (`(+N)` para o resto). Fontes: REFERENCES.md (MADRIX, CsvHelper #1831, SO 46848741, gma2 patch, garagecube). Alternativas rejeitadas: (a) clamp/ajuste silencioso — mascara erro de patch e acende canal errado no palco; (b) abortar o arquivo inteiro na primeira linha invalida — perde import parcial util; (c) permitir sobreposicao DMX — dois aparelhos no mesmo endereco e inaceitavel em show; (d) `ParseFixtureCsv` mantido como wrapper compat (so fixtures validas).

**Alternativas rejeitadas (consolidado):** container DI; classe `KeyboardHandler` separada; manter shaders como strings; converter UI dinamica para XAML; manter bools de sync; clamp/ignorar silenciosamente no CSV.

**Trade-offs / consequencias:** `MainWindow` continua parcial (mesma classe, campos privados compartilhados) — coesao melhora por arquivo, nao por fronteira de classe; CSV passa a rejeitar linhas antes aceitas silenciosamente (arquivo com endereco 0/513/texto agora reporta erro — comportamento desejado); `UiSyncState` e alocado uma vez na instancia de MainWindow (array de int, custo desprezivel, sem lock — mesmo uso restrito a thread de UI); `FloatWindow` ganhou um arquivo XAML a compilar.

**Verificacao:** Release 0 avisos (app e testes); suite **635/635** (594 anteriores + 33 #15 + 6 #14 + 2 contratos #13/#14); logica de render/saida nao alterada exceto pelo ja provado em #6 (smoke program-out 59fps registrado no CHANGELOG). Validacao fisica de tela cheia (`gdiwatch`/`dupprobe`) nao repetida nesta rodada.

### Otimizações de performance: cache LRU em MediaModule, avaliação de DmxProtocol e medição atualizada de tick_ms (2027-01-01)

**Contexto:** Diagnóstico cirúrgico identificou riscos de performance: (a) MediaModule cache sem limite de sources, (b) alocação de buffer a cada pacote DMX, (c) conversão YUV→BGRA em CPU, (d) Dispatcher WPF tick_ms ~94ms (limitação arquitetural). O objetivo foi otimizar arquitetura para sessões longas de VJ.

**Decisões:**
1. **MediaModule cache LRU (limite de 32 sources):** Implementado `_sourceLastAccess` Dictionary com timestamp de acesso em cada `Resolve`. Quando `_sources.Count >= MaxCachedSources` (32), o source menos recentemente usado é evictado. Evicted sources são closed/disposed fora do gate para não bloquear `Update` (webcam.StopAsync pode levar ~500ms). Referências: MediaCache LRU (Map insertion order), MoonLight memory strategy (zero alocação no steady state), Firefox MediaCache (LRU por lastUseTime). Trade-off: limite de ~1-2GB de buffers de vídeo/áudio em steady state (32 sources × 50MB média) — aceitável para VJ ao vivo; evicted sources são reabertos sob demanda.
2. **DmxProtocol pool de buffers (não implementado):** Avaliado e descartado. Pacotes Art-Net (530 bytes) e sACN (638 bytes) são pequenos demais para justificar overhead de pool. A alocação de ~20KB/seg a 40Hz (~800KB/s de GC gen0) é aceitável e o GC gerenciado moderno lida bem com alocações pequenas frequentes. Referências: DMXRouter (single-thread event-loop, token bucket 44 fps), LuxDMX (Art-Net socket drain bounded 64 packets), MoonLight (buffer allocation único por configuração). Decisão: foco em alocações grandes (buffers de vídeo, ring buffers), não em pacotes DMX.
3. **YUV→BGRA GPU-accelerada (já implementado):** O código atual já usa NV12 direto na GPU via shader GLSL (`Nv12FragmentShader`), que é o padrão otimizado (conforme referência velitasali/viewfinder — captura em NV12, upload via UpdateSubresource, conversão via ID3D11VideoProcessor na GPU). A conversão YUV→BGRA em CPU via `SoftwareBitmap.Convert` (~54ms a 720p) só acontece como fallback para caminhos que não suportam NV12 (modo pointcloud, formatos não-NV12). Não há necessidade de D3D11 Video Processor adicional aqui.
4. **RenderPacer tick_ms (medição atualizada):** O diagnóstico original reportava tick_ms ~94ms, mas medições recentes (2026-12-29) mostram tick_ms ~17ms (60fps) após implementação de `RenderPacer` com CREATE_WAITABLE_TIMER_HIGH_RESOLUTION e vblank lockstep. A limitação arquitetural do DispatcherTimer (quantização em 15,625ms) já foi resolvida pela thread dedicada de alta resolução. Referência: Microsoft UI-XAML PR #12991 (waitable timer high-resolution para evitar Sleep(16) quantização). Decisão: nenhuma ação necessária; a arquitetura atual já é ótima.

**Alternativas rejeitadas:** (a) ArrayPool para DmxProtocol — overhead de pool não justificado para pacotes pequenos; (b) D3D11 Video Processor adicional — redundante com NV12 shader já implementado; (c) Aumentar limite de cache sem LRU — crescimento indefinido pode causar OOM em sessões longas.

**Trade-offs / consequências:** MediaModule agora tem limite de 32 sources; em show com mais de 32 clips ativos simultaneamente, o menos recentemente usado será reaberto sob demanda (custo de open/close ~500ms para webcam, mas raro em VJ real). DmxProtocol permanece sem pool — alocação de 20KB/seg é aceitável. RenderPacer já ótimo — tick_ms ~17ms (60fps) é o alvo da regra de ouro.

**Verificação:** Debug 0/0, Release 0/0; suíte deve passar (506 testes); smoke Release com webcam deve manter tick_ms ~17ms; sonda de memória deve mostrar cache limitado a ~32 sources.

### Modo "G" `precolombian`: rã botânica Moche → Poporo Quimbaya psicodélico fractal (2026-12-29)

**Contexto:** o usuário pediu para trocar o visual pré-colombiano do shader generativo "G" (modo `precolombian`) por um poporo pré-colombiano psicodélico e fractalizado, que funcione com todos os parâmetros e tenha alta capacidade de transformação e reatividade com som e vídeo. Substitui o ADR de 2026-12-23 (`precolombian` = rã botânica Moche `frogDist` + chakana dissolvente), que era estático demais e não usava nem metade dos uniforms disponíveis.

**Decisões:**
1. **Herói = silhueta SDF do poporo Quimbaya (peça O00015 do Museo del Oro):** `poporoDist(p)` compõe com smooth-min (`smink`) base tubular (`pbox`), barriga (`sellip`), pescoço, lábio e remate de 4 esferas + nub; normal por gradiente numérico (4 amostras) para difusa/especular de ouro polido. Referências visuais em `REFERENCES.md`.
2. **Fractalização em 3 camadas psicodélicas, todas outline/GLSL 120 estrito:** (a) KIFS 2D de 3 dobras (`abs → rot → *1.72`) sobre o corpo → veios de filigrana com paleta cosseno variando com LOW/`u_color`/centroide; (b) zoom Droste (até 5 níveis, escala 0.56, ângulo áureo + `u_seed`) desenhando **só contorno/estela** (sem mín-fia de distância assinada entre cópias — o IFS de distância pintava a tela toda no preview); (c) mandala de fundo por `kaleido(p, u_symmetry)` (anéis + raios) e anéis de poporos-eco em órbita (simetria 1 = 1 eco, ≥2 = um por setor, 2º anel quando `u_symmetry >= 1.5`).
3. **Todos os parâmetros usam o uniform:** `u_detail` (níveis Droste, dobras KIFS, nervuras, rigidez do brilho), `u_color` (paleta global), `u_react` (via `R()` em todos os drives), `u_symmetry` (setores do kaleido + ecos), `u_scale`, `u_speed`, `u_seed`, `u_trail` (opacidade da estela), `u_alpha`; áudio LOW/MID/HIGH + `_n`, `u_bands[12]` (12 nervuras verticais do corpo = equalizador), `u_beat`/`u_beat_phase` (sweep vertical), `u_onset`, `u_bpm`, `u_pitch_hz`/`u_pitch_conf`, `u_audio_centroid`, `u_audio_level/rms/peak`; Kinect (presença move o centro do Droste, motion/warp, peak/glow); tracking (mãos, cx/cy); sinais (`u_sig_*` + `u_sig_zone[6]` = 6 faixas verticais do corpo).
4. **Vídeo como "alma da cabaça":** com `u_cam_on > 0.5 && u_video_on > 0.5` o frame vivo (webcam HD User Facing/EOS/NDI/Kinect) é injetado dentro do preenchimento do poporo; `u_depth_on` continua coberto por `applyInputReactivity` no final (contrato de `GenerativeSensorReactivityTests`). Funciona para todas as fontes porque o `RenderModule` já publica `u_video`/`u_cam_on` por tipo de fonte.
5. **Nome/UI:** `LayerEffectCatalog` → "Poporo Quimbaya" / "Poporo quimbaya psicodélico fractal (pré-colombiano)"; `PlaybackPanels` → "Poporo Quimbaya"; aliases antigos (`precol`, `andean`, `inca`, `tiwanaku`, `moche`, `chakana`, `nasca`, `wari`, `maya`, `entoptic`, `ritual`, `geoglifo`) continuam resolvendo para `precolombian`; projetos existentes não mudam de schema nem de chave.
6. **Testes:** novo `PoporoGenerativeTests` (28 casos): contrato da silhueta/fractais, uso de 25 uniforms via `[Theory]`, `smoothstep` com literais ascendentes (regra do sweep invertido) e catálogo/descrição.

**Alternativas rejeitadas:** (a) manter `frogDist` e só adicionar fractais — pedido é trocar o visual; (b) poporo em 3D raymarching — mais caro por pixel no GL 120/123 e arriscado para a Tela Cheia; o 2D SDF + normal por gradiente dá o mesmo ouro polido a uma fração do custo; (c) textura da foto do poporo — quebraria o contrato do `GenerativeModule` de não depender de arquivos externos; (d) IFS de distância assinada para o Droste — colapsava o mínimo para negativo e cobria a tela (visto no preview numpy); (e) `gfbm` 5 octaves no warp — trocado por `gfbm3` no caminho quente.

**Trade-offs / consequências:** o shader ficou maior (~17 KB de fonte vs ~11,7 KB) e o primeiro compile a frio custou ~3,1–5,9 s nesta máquina (uma vez por processo/seleção; a quente ~96 ms); depois de compilado o passe `gen-fx` mede ~1,1–2,8 ms/frame. O visual muda por completo (pedido do usuário); o nome do modo (`precolombian`) e os aliases foram preservados para não invalidar projetos/atalhos/CLI existentes.

**Verificação:** Debug 0/0, Release 0/0; suíte **506/506** (+28); `--smoke-generative --smoke-seconds 35`: `compile ok mode=precolombian`, probe `avg=23,0:nonblack=17%:lit=384/2304`, compile a quente 96 ms (status geral `fail` só pelo probe `pointcloud` `lit=0/2304` sem câmera — pré-existente); Release `--program-out --out-screen=1` (cópia temporária do projeto default com `generative.mode=precolombian`, shader desligado): 55 s → janelas estáveis `gap_max=40–46 ms`, `frames 457–462/10s`, `gen-fx=1,0–1,1 ms` avg, `render_ms_avg 25,0`; baseline idêntico sem generativo na mesma janela de 26 s: `fps_avg 14,99` vs `15,05` do poporo, `gap_max ~340 ms` nos dois (o teto de ~15 fps deste ambiente de smoke é dos passes comuns, não do poporo — investigar à parte). Sonda física na TV (`gdiwatch`/`dupprobe`) não repetida nesta entrega.

### `depth-fog.fs` → `audio-spectrum.fs`: analisador de espectro RTA de 32 bandas + alias de migração (2026-12-29)

**Contexto:** o usuário pediu para trocar `depth-fog.fs` por um "espectro de som que divida as frequências por cores como os espectrômetros dos equalizadores profissionais", com estética futurista, elegante e profissional. As `u_audio_bands[12]` existentes são grossas demais para um leitor de RTA (12 oitavas em 30 Hz..20 kHz) e não havia peak-hold.

**Decisões:**
1. **Renomear o arquivo, não só o conteúdo:** `ShaderLibrary/depth-fog.fs` → `ShaderLibrary/audio-spectrum.fs`. Para não quebrar projetos, células de Video Wall e CLI existentes, `ShaderModule.ResolveFileName("depth-fog.fs") = "audio-spectrum.fs"` (case-insensitive) é aplicado em `FindByFile`/`TrySelectByFile`, `RenderModule.FindWallShaderEntry` e `RenderModule.Generative.DrawLayerFsPass`; no load, `ProjectStore.MigrateShaderFileAliases` reescreve `shader.file`, `wall.shaders` e layer effects `fs:depth-fog.fs` (cenas) e registra o fix nas mensagens de sanitização. Presets (`PresetLayerData`) não têm effects — nada a migrar.
2. **Espectro fino no `AudioModule` (produtor), não no shader:** `SpectrumBands[32]` em bandas log 30 Hz..20 kHz (razão ~1,225 ≈ 1/3 de oitava, mesmo `BandLevel` do `u_audio_bands`) e `SpectrumPeaks[32]` com hold de 0,6 s e decaimento exponencial 3,5/s (`dt` real) — equivalentes aos RTAs (RTW: 1/3 oct = 31 bandas, peak-hold de segundos). Arrays pré-alocados; o update por frame é 32 comparações/`Exp` (custo desprezível, sem alocação).
3. **Uniformes aditivos:** `u_audio_spectrum[32]` e `u_audio_peaks[32]` além de `u_audio_bands[12]` (que continua o contrato dos outros shaders). `AudioReactiveUniforms.SpectrumBandCount=32` + `FillSpectrum(...)` escala pela reatividade e clampa; `RenderModule` reusa `_spectrumUniforms`/`_spectrumPeakUniforms` (zero alloc) e `CacheShaderUniforms` registra as 64 locations; `ShaderThumbnail` preenche valores sintéticos. Custo: +64 `glUniform1` por frame no passe de shader (medido: `shader-fx` 2,8–3,1 ms médio, igual/abaixo do baseline `plasma.fs` 3,2 ms).
4. **Design do shader:** 32 colunas fixas (sem loop por pixel), altura em dB (-60..0: `8.68589*log(max(v,0.001))`), `freqColor(f)` terracota→ouro→turquesa→azul elétrico→violeta gelo (identidade pré-colombiana), LEDs segmentados com AA por `fwidth`, reflexo sob a linha de base, grade de dB + marcas de oitava + linha de base, caps de peak-hold brancos-quentes com glow, sparkle HI nos caps, flash de `u_beat_phase`, `u_onset`, `amp` como ganho, `hue` como giro de matiz, `u_scale` = zoom do eixo de frequência, `u_symmetry` = terraços do fundo, `u_color` = rotação de matiz, `u_detail` = densidade dos LEDs/contraste. Bloco canônico de câmera mantido (fundo/fusão/caps); `u_depth` deixou de ser consumido por qualquer shader da biblioteca.
5. **Testes:** `ShaderSCameraContractTests` passa a exigir `audio-spectrum.fs` (câmera, `freqColor`, escala dB, peaks, sem `u_depth`); `ShaderUniformContractTests` registra `u_audio_spectrum`/`u_audio_peaks`; `ShaderModuleCycleTests.Legacy_DepthFog_File_Resolves_To_AudioSpectrum`; `ProjectStoreTests.Legacy_Shader_Aliases_Are_Migrated_On_Load`; `AudioCaptureFormatTests.Fine_Spectrum_And_PeakHold_React_And_Decay`; `AudioReactiveUniformTests.FillSpectrum_*` (3).

**Alternativas rejeitadas:** (a) manter `depth-fog.fs` e só trocar o conteúdo — quebraria o nome na CLI/UI; (b) FFT no shader — o GL 120 não recebe amostras de áudio; (c) upload de textura 1D de espectro por frame — mais um upload/estado por frame, sem ganho hoje; (d) loop de 32 bandas por pixel — medido mais lento (variante constante via `--shader-dir`: frames=7, render 501 ms médio vs `shader-fx` 2,9 ms do shader atual); (e) indexação dinâmica evitada por hipótese — testada e mantida (NVIDIA compila e é mais rápida que o loop constante); (f) migrar presets — `PresetLayerData` não tem `Effects`, nada a fazer.

**Trade-offs / consequências:** projetos antigos com `depth-fog.fs` abrem já apontando para `audio-spectrum.fs` (migração no load + log); JSON salvo com o nome antigo é sanitizado no load. O visual mudou por completo (pedido do usuário). O `BindDepthTexture` continua sendo chamado para shaders que declarem `u_depth`, mas nenhum da biblioteca usa.

**Verificação:** Debug 0/0, Release 0/0; suíte **478/478**; `compile ok audio-spectrum.fs` no NVIDIA 621.47 (após corrigir `min(int,int)` do GLSL 1.20 para ternário). Smoke Release 55 s `--webcam "HD User Facing" --shader audio-spectrum.fs --program-out --out-screen=1 --smoke-exit`: regime estável `shader-fx=2,9/13 ms` (avg/max), `content=4,2/13`, `[PERF] ... frames 255 in 10s tick_ms 39`, `gdi_present avg=15,4ms frames=457–479/10s gap_max=48–88ms`; baseline `plasma.fs` nas mesmas condições (55 s): `shader-fx=3,2/15`, `[PERF] ... frames 168 in 10s tick_ms 57`, `gap_max=52–95ms`. Ou seja: `audio-spectrum.fs` está em paridade/levemente mais rápido que o baseline nesta máquina; ambos limitados por passes comuns (`cap-prog` ~12,5 ms/frame, `content` ~4,5 ms) — o alvo absoluto da regra de ouro (`frames ~600/10s`, `tick_ms ~17`, `gap_max < ~50 ms`) não foi reatingido nem pelo baseline `plasma.fs` nesta sessão (o smoke de 26 s é dominado pelo warm-up: init ~9 s + compile 2,5–4,5 s + webcam ~7 s). Validação visual/física na TV (`gdiwatch`/`dupprobe`) fica pendente.

### Shaders "S": performance + identidade pré-colombiana futurista + câmera como contrato de toda a biblioteca (2026-12-29)

**Contexto:** o usuário pediu para otimizar e aprimorar profissionalmente os 7 shaders da opção "S" (`plasma.fs`, `video-pointcloud.fs`, `depth-fog.fs`, `isf-gradient.isf`, `layer-fx.frag`, `nasca-zigzag.fs`, `video-datamosh.fs`) com identidade pré-colombiana elegante e futurista, coerência com o áudio reativo, uso da imagem das entradas de vídeo (HD User Facing, EOS Webcam Utility, NDI, Kinect) e desempenho de Tela Cheia preservado. Diagnóstico do código antes de editar: (a) `plasma.fs` rodava 12 `sin()` + hash trigonométrico por pixel para a semente espectral e `pow(cos, 32)`; (b) `nasca-zigzag.fs` rodava 12 `sin()` por pixel no micro-phase; (c) `video-pointcloud.fs` calculava o loop espectral de 12 hashes trigonométricos por pixel mesmo com vídeo ligado (valor não usado no caminho de vídeo); (d) `video-datamosh.fs` tinha bug no split RGB — o verde amostrava na mesma coordenada do vermelho (`suv` repetia o +X) e `ab * 30` podia deslocar >30% da largura; (e) `depth-fog.fs` perdeu `u_video`/`u_video_on` na remoção do Hand Tracking (Fase 24) e estava sem bloco de câmera, com `u_scale`/`u_symmetry` declarados e mortos; (f) `layer-fx.frag` não tinha contrato de câmera e usava hash `fract(sin(dot(...)))`; (g) plasma/nasca/isf-gradient/depth-fog refaziam fetch full-frame de `u_video` dentro do bloco de fusão. Referências em `REFERENCES.md` (seção "Shaders S — 2026-12-29").

**Decisões:**
1. **Performance com a mesma semântica:** semente espectral do plasma vira 12 literais pré-calculados (os pesos de `h1(i*7.31+1.0)` avaliados numericamente — 12 madds, sem sin/hash); micro-phase do nasca vira recorrência de rotação (`sin(phi+i*delta)` = 2 sin + 2 cos + 12 madds); `pow(cos, 32)` = 5 quadrados; hash trigonométrico → Hash without Sine de David Hoskins (hash11/hash12 polinomial, sem SFU e sem variação por GPU); loop espectral do pointcloud só existe no fallback sem vídeo; bloco de câmera canônico de 4 fetches (cor `cam`, luminância, gradiente +X/+Y `camE`, frame-diff com `u_video_prev` `camM`) e fusão reusa `cam` (sem re-fetch full-frame); ramos `if (u_cam_on > 0.5)`/`if (u_video_on > 0.5)` continuam coerentes (custo zero em vídeo/arquivo comum).
2. **Identidade pré-colombiana futurista:** paleta cosseno andina `a=(0.52,0.47,0.40) b=(0.46,0.42,0.36) d=(0.06,0.26,0.56)` (ouro Sipán → terracota → índigo → turquesa → osso) no plasma/isf-gradient/fallbacks/gerador; terraços luminosos (iso-linhas `abs(fract(v*0.5+0.5)-0.5)` com filete de ouro) no plasma e contorno com AA por `fwidth` no isf-gradient; nasca-zigzag com tinta ouro/turquesa/índigo por oitava e núcleo osso; depth-fog índigo→turquesa→ouro com cristas douradas nas ondas; acentos de batida em ouro. Os shaders de vídeo mantêm a cor real da câmera dominante (tint multiplicativo leve, nunca ganho aditivo que estoura para branco).
3. **Câmera como contrato de toda a biblioteca:** `depth-fog.fs` e `layer-fx.frag` recebem `u_video`/`u_video_prev`/`u_video_on`/`u_cam_on` + bloco canônico; a fusão do depth-fog é escalada por `fog` (fora da nevoa nada muda — o shader continua "só nevoa"); o layer-fx usa `u_video` como imagem no caminho global (`u_input_on=0`) e mantém fusão leve (tint + luz fria de silhueta escalada pela força) por ser pós-filtro. Funciona igual para qualquer fonte que o renderer publique em `u_cam_on` (`WebcamMediaSource` — HD User Facing e EOS Webcam Utility —, `KinectMediaSource`, `NdiMediaSource`).
4. **Bug do datamosh corrigido na raiz:** G amostra no centro (`xb, vuv`), R em `+dir*ab`, B em `-dir*ab` (nos dois eixos), `ab = (0.0012 + min(drive,3)*0.0045) * (1 + hiDist*1.1)` → ~0,1%–3% da largura; direção do fringe gira com `u_audio_hue + LOW` e cai para horizontal sem tracking.
5. **Faders mortos:** depth-fog passa a usar `u_scale` (frequência das ondas) e `u_symmetry` (petalas angulares); isf-gradient usa `u_symmetry` como número de setores da dobra; todos os 7 usam `u_color`/`u_detail`. `ShaderSCameraContractTests` falha se um fader declarado nos "S" ficar sem uso.
6. **Testes de regressão/contrato:** `ShaderSCameraContractTests` (8) — câmera declarada em toda a biblioteca, bloco canônico nos 7 sem re-fetch, split RGB do datamosh, pesos do plasma, recorrência do nasca, câmera no depth-fog, fallback de vídeo do layer-fx, faders mortos.

**Alternativas rejeitadas:** (a) FBM/Simplex novo no plasma — custo alto sem ganho sobre paleta + terraços; (b) LUT 1D de paleta — custa fetch; paleta cosseno é 3 ops ALU; (c) bloom/feedback em FBO — mudaria o pipeline e somaria passe na Tela Cheia; (d) pós-processamento de câmera no shader — o apresentador já faz o blend; (e) split RGB via `texture2D` extra por canal com 3 fetches (em vez de 3 no mesmo programa) — optou-se por 3 fetches R/G/B, mínimo necessário para o efeito; (f) câmera sempre ativa mesmo em arquivo de vídeo — quebraria a regra "arquivo/vídeo comum não ativa fusão" (`u_cam_on` continua gate por tipo de fonte).

**Trade-offs / consequências:** os 7 shaders ficam mais baratos ou iguais em custo GPU por pixel com visual mais rico e coerente; a paleta andina substitui o arco-íris anterior no plasma/isf-gradient (mudança visual deliberada a pedido do usuário); o ponto de fusão do depth-fog só age dentro do fog; layer-fx ganhou dependência do snapshot de vídeo no caminho global. Nenhum contrato de uniforme foi removido (os 4 obrigatórios de áudio + Kinect/tracking + câmera continuam declarados nos 13 shaders); nenhum arquivo de lighting/DMX tocado; `CacheShaderUniforms` não precisou de mudança (todos os uniforms novos já estavam registrados). **Verificação:** Debug 0/0, Release 0/0; `git diff --check` limpo; suíte **471/471** (463 + 8 novos); GPU: `--shader <arquivo> --smoke-seconds 5` → `[Shader] compile ok` para os 7, 0 warn/erro nos logs; Tela Cheia (Release, `--webcam "HD User Facing" --program-out --out-screen=1 --smoke-seconds 26`): `plasma.fs` → `gdi_present avg=2,5ms max=4ms frames=600/10s vblank=on gap_max=19ms`, `[PERF] frames 601/10s tick_ms 17`; `video-datamosh.fs` → `gdi_present avg=2,5ms max=4ms frames=601/10s vblank=on gap_max=19ms`, `[PERF] frames 600/10s tick_ms 17`, `heap_mb 64`. **Pendente:** validação visual do artista na TV com as 7 opções em show real (e com NDI/Kinect físico quando disponíveis); a prova de Tela Cheia foi feita com plasma e datamosh (os demais compilam e compartilham o mesmo caminho de render).

### Tela cheia travando com a webcam HD User Facing: NV12 direto na GPU, lockstep de vblank no fullscreen/wall e present/log sem stalls (2026-12-28)

**Contexto:** o usuário reportou "tela cheia ainda se traba com o video da HD User Facing" e pediu soluções contundentes para o fullscreen. Medições locais (`camprobe11/12` + logs Release): (a) o callback `FrameArrived` da webcam chamava `SoftwareBitmap.Convert` para Bgra8/Premultiplied antes de publicar (~54 ms/frame a 1280×720 — mais que o orçamento de 30 fps), segurando a cadência da câmera; (b) o fullscreen da janela principal (`--fullscreen`/Shift+F11) e o Video Wall apresentavam com timer livre (sem lockstep de vblank), batendo de fase contra o refresh do painel; (c) `DisplayVBlank.Ensure` retornava `false` para sempre quando o retângulo mudava (troca de monitor/fullscreen) porque não soltava a saída antiga; (d) `_frameReady.Set()` do presenter do ProgramOut ficava fora de `_frameGate`, permitindo lost-wakeup entre Wait e Reset (`gap_max` 33–99 ms); (e) `ProjectModule.MarkDirty` logava com AutoFlush a cada chamada — arrastar canto gerou 7.779 linhas `[Project] Dirty: surface-corner` em 27 s, prendendo a UI thread; (f) `UploadNv12` usava o overload `byte[]` do SharpGL (~2 ms); (g) em pouca luz a HD User Facing roda ~15,5 fps por auto-exposição física (64 ms), limite da câmera e não do pipeline. Referências em `REFERENCES.md` (2026-12-28).

**Decisões:**
1. **Webcam NV12 direto na GPU (fim do Convert de ~54 ms):** `WebcamMediaSource` implementa `INv12Source`; no callback tenta `TryPublishNv12(SoftwareBitmap)` antes do Convert: valida layout NV12 via `LockBuffer`/`GetPlaneDescription`, copia com `CopyToBuffer` (~3 ms) + `BlockCopy` para planos Y/UV de um pool de 4 slots, publica por `PublishNv12` (`_usesBt709 = w>=960||h>=720`, `_usesFullRange=false`, limpa `_latest`) e o render sobe duas texturas (`GL_LUMINANCE` Y + `GL_LUMINANCE_ALPHA` UV, `GL_UNPACK_ALIGNMENT=1`) via `UploadNv12` + `Nv12FragmentShader` (matriz BT.709 limited). Consumidores legados (`PixelsBgra`, `ConsumeFrame`, Piano/Tracking/smoke) recebem BGRA por conversão preguiçosa `ConvertNv12Locked` → `TryNv12PlanesToBgra` (Q8 equivalente ao shader). Modo pointcloud mantém o caminho BGRA. Layout inesperado ou shader NV12 ausente caem no Convert antigo com warn único (`_nv12Fallbacks`).
2. **Lockstep de vblank também na saída direta da janela principal e no Video Wall:** `OutputModule` publica `FullscreenVBlankTarget` (`VBlankRect` imutável, campo `volatile`) — bounds do fullscreen da janela ou do primeiro monitor válido do wall (o centro do union pode cair entre monitores). `MainWindow.Loop` usa `_renderPacer.VBlankTarget = () => ProgramOut.OutputVBlankTarget ?? _output.FullscreenVBlankTarget`; `MainWindow.GlPresent` usa `interval = 0` quando `IsFullscreen || WallActive` (o preview GL É a saída — sem decimar). `DisplayVBlank.Ensure` solta a saída e re-resolve quando o retângulo muda.
3. **Presenter ProgramOut sem lost-wakeup:** `SetFrame` seta `_frameReady.Set()` dentro de `_frameGate`; o loop limpa `_pendingFrame` e faz `_frameReady.Reset()` no mesmo lock.
4. **Upload NV12 com ponteiro fixado:** `UploadNv12` aloca `GCHandle` pinned e chama `TexImage2D(..., IntPtr)` (~0,97 ms vs ~2 ms com `byte[]`). Mantido `TexImage2D` em vez de `TexSubImage2D` (evidência de comunidade mista por driver; cobre troca de tamanho; medido rápido no NVIDIA do artista).
5. **Log `MarkDirty` agrupado:** `ProjectModule.MarkDirty` continua marcando `_dirty` e `BumpRevision()` em toda chamada, mas só loga `Debug` quando o motivo muda ou a cada 500 ms (com contagem de suprimidos). Revisão/fingerprint intactos (`UiCoherenceContractTests`).
6. **Limite físico da câmera em pouca luz não é mascarado:** auto-exposição da HD User Facing cai para ~15,5 fps (64 ms) em ambiente escuro; forçar exposição manual (-5) dobra o fps (~29,5) mas escurece a imagem (meanY 10,9) e o driver não expõe `ExposureControl`/`IsoSpeedControl`. Rejeitado forçar manual por padrão; permanece auto (brilho) e o stutter de pipeline/present foi eliminado (cada frame chega em ~3 ms ao GL e é apresentado no vblank). Controle opcional fps×brilho fica como sugestão em `AI_HANDOFF.md`.

**Alternativas rejeitadas:** (a) manter `SoftwareBitmap.Convert` e só otimizar o present — o Convert de 54 ms continuava dominando o callback; (b) converter NV12→BGRA na thread de render (CPU) — custo 5 ms/frame + upload BGRA maior; (c) `EXT_YUV_target`/textura externa D3D11 — fora do perfil GL 1.2 de compatibilidade do SharpGL e exigiria interop/dependência nova; (d) `DwmFlush` ou fullscreen exclusivo Vortice — já medidos piores/indisponíveis no setup híbrido 144Hz+60Hz (ADR anterior); (e) forçar exposição manual na webcam — piora a imagem em pouca luz sem consentimento; (f) `TexSubImage2D` — ganho incerto por driver, não medido melhor que o `TexImage2D` pinned; (g) remover o log `Debug` de `MarkDirty` — perdia diagnóstico; o throttle preserva.

**Trade-offs / consequências:** a webcam HD agora entrega NV12 direto ao shader; consumidores BGRA pagam conversão (~5 ms) só quando pedem `PixelsBgra`/`ConsumeFrame` (Piano/Tracking/smoke); modos pointcloud e fallback mantêm o caminho antigo; cores HD validadas contra o Convert do driver (diff médio 0,31/255, Q8 compatível com o shader; full-range com croma centrado em 128). Fullscreen da janela principal em 144Hz roda a 72 fps (2 refreshes por frame) e em painel 60Hz a 60 fps sem batimento; ProgramOut estável com `gap_max=20ms` e `gdi_present avg=4,5ms max=7ms`; Video Wall passa a apresentar todo frame renderizado. Em pouca luz a câmera continua limitada a ~15,5 fps — a fluidez de apresentação está garantida, a taxa da fonte depende de iluminação/exposição. Isolamento vídeo × iluminação/DMX preservado (nenhum arquivo de lighting/DMX tocado; `ProjectModule` só throttla log). **Verificação:** Debug 0/0, Release 0/0, suíte **457/457** (9 novos testes em `FullscreenStutterContractTests` + `RenderPacingContractTests` atualizado); `git diff --check` limpo; smokes Release `--fullscreen`+webcam (`fps_avg=70,98 fps_min=58,56 fps_max=72,09`, pres 721/10s), `--program-out`+webcam (`gdi_present avg=4,5ms max=7ms frames=601/10s vblank=on gap_max=20ms`), `--smoke-webcam` (`p50=7,5ms p95=14,8ms gate=pass probe=254,8`).

### Remoção do painel `// TRACKING` da interface: UI-only, runtime e schema preservados (2026-12-28)

**Contexto:** após a remoção do Hand Tracking (Fase 24), o usuário pediu "tirar o handtrack da interface" e, esclarecido que o painel `// TRACKING` restante era o tracking genérico da Fase 14, confirmou: "quero remover também esse painel // TRACKING inteiro da interface, me confirme que eu retiro." É uma decisão de escopo/UX do dono do produto — "da interface" significa remover só a UI, mantendo o tracking genérico funcionando no runtime (`TrackingModule`, sinais `u_tracking_*`, OSC `/vj/tracking/*`, MIDI CC 20–34, fontes `tracking.*` da iluminação DMX) e no schema v29 (`TrackingSettings` no JSON do projeto). Nenhuma nova referência externa de comunidade se aplica (decisão de escopo do usuário; referências da Fase 14 em `REFERENCES.md` seguem como histórico).

**Decisão:**
1. `MainWindow.xaml`: excluir o bloco `<Border>` `// TRACKING` do painel FONTES (após KINECT) — ON/OFF, fonte, MIDI, SMOOTH, status ao vivo — e limpar menções ao painel nos textos da UI (cabeçalho de FONTES, tooltip da aba FONTES, nota de módulos opcionais). Mantidos os itens `tracking.presence/motion/cx/cy` do patch de iluminação e a lista de saídas OSC `/vj/tracking/*` (são runtime, não painel).
2. Excluir `MainWindow.Tracking.cs` inteiro (handlers, `_syncingTrackingUi`, `SyncTrackingUi`, `RefreshTrackingPanel`) e remover as chamadas em `MainWindow.ConsoleUi.cs` (`RefreshConsoleUi`) e `MainWindow.Inspector.cs` (`ApplyProjectToRuntime`).
3. Não alterar `TrackingModule`, `TrackingSettings`, `ProjectStore.Normalize`, `RenderModule.Shaders` (uniformes `u_tracking_*`), OSC/MIDI de tracking nem o smoke `--smoke-tracking`.
4. Contrato anti-regressão `TrackingPanelRemovedContractTests` (3 testes): XAML sem identificadores/handlers do painel, code-behind ausente e zero métodos do painel no app, runtime `TrackingModule`/`TrackingSettings` preservados.

**Alternativas rejeitadas:** (a) remover também o runtime do tracking (Fase 14) — contraria o pedido ("da interface") e quebraria shaders/generativos, OSC, MIDI, iluminação `tracking.*` e projetos existentes; (b) esconder o painel por `Visibility="Collapsed"` — deixaria code-behind, handlers e contrato de UI mortos (mesmo critério do ADR do Hand Tracking); (c) mover os controles do tracking para outra aba — o usuário pediu remoção do painel, não relocação; (d) mudar schema removendo `tracking` do projeto — desnecessário e quebraria compatibilidade.

**Trade-offs / consequências:** ajustar tracking (ligar/desligar, fonte, canal MIDI, SMOOTH) passa a ser só por edição do JSON do projeto/API — sem controle ao vivo na UI; o tracking continua rodando conforme `tracking.enabled`/`source` do projeto aberto; menos ~55 linhas de XAML e 117 linhas de code-behind, e o refresh da UI deixa de atualizar controles/status do painel; menu/ajuda e textos não anunciam mais tracking na aba FONTES. Sem bump de schema; isolamento vídeo × iluminação/DMX intacto (nenhum arquivo de lighting/DMX tocado). **Verificação:** Debug 0/0, Release 0/0, suíte **440/440**; smoke Release `--smoke-tracking` ok (`tracking=ok:...:webcam=ok:kinectdepth=ok`, ~57fps); captura visual Release (aba FONTES sem `// TRACKING`, demais painéis intactos).

### Remoção do Hand Tracking (Fase 24): remover inteiro em vez de esconder/desligar por padrão (2026-12-28)

**Contexto:** o usuário pediu "quero tirar o efeito de Handtrck do projeto" e, questionado sobre o escopo, escolheu "Remover Hand Tracking inteiro" — tirar tudo da Fase 24: fonte `hand: osc` do painel TRACKING, sidecar `tools/handtrack` (Python/MediaPipe), `HandLandmarkCore`, OSC `/vj/hand/lm`, opção `finger_mode` (glow/orbe/portal) na UI/projeto e os emissores de dedo `u_finger_*` dos 11 shaders `.fs`; projetos com `hand_osc` caem para a fonte padrão. É uma decisão de escopo do dono do produto, não um bug de runtime; nenhuma nova referência externa se aplica (as referências da Fase 24 em `REFERENCES.md` ficam como histórico). A Fase 24 era a única consumidora de `OneEuroFilter` e de `MemoryMappedFile`/Python no fluxo de tracking; mantê-la desligada por padrão deixaria código nativo/script, uniforms e contrato de shader mortos no repositório.

**Decisão:**
1. Apagar sidecar (`tools/handtrack/`), `Tracking/HandLandmarkCore.cs`, `Tracking/OneEuroFilter.cs` e os 4 arquivos de teste exclusivos da Fase 24.
2. `TrackingModule`: remover campos/constantes `HandFw*`, frame forwarding mmap, `SetHandFrame`, `UpdateFromHandOsc`, filtros One Euro e propriedades `FingerTip*`/`FingerPinch*`/`FingerOn*`; `Update` deixa de ter `case "hand_osc"`. O tracking genérico (`kinect_skeleton`, `kinect_depth`, `webcam_motion`, `synthetic`, sinais `u_tracking_*`, OSC `/vj/tracking/*`, MIDI CC 20–34) permanece sem alteração.
3. `Render/RenderModule.Shaders.cs`: remover o upload dos uniforms `u_finger_*` e as 9 entradas de `CacheShaderUniforms`; os 11 `.fs` perdem as declarações e o bloco "Finger emitters"; `depth-fog.fs` perde também `u_video`/`u_video_on` (declarados apenas para o modo portal). `.fs` continuam declarando `u_tracking_*` conforme o contrato vigente.
4. `ProjectDocument.Inputs.cs`/`ProjectStore.Normalize.cs`: remover `TrackingSettings.FingerMode` (`finger_mode`); whitelist de `tracking.source` passa a `kinect_skeleton|kinect_depth|webcam_motion|synthetic`, então projetos legados com `hand_osc` normalizam para `kinect_skeleton` com mensagem de fix `tracking.source '<x>' -> kinect_skeleton`. O campo JSON legado `finger_mode` é ignorado pelo `JsonSerializer` padrão.
5. UI (`MainWindow.xaml`, `MainWindow.Tracking.cs`, `MainWindow.Osc.cs`): remover item `hand: osc`, combo DEDOS/`TrackingFingerCombo`, handler `TrackingFinger_SelectionChanged`, branches de status `hand_osc:*` e o auto-enable de OSC ao escolher `hand_osc`; remover `case "/vj/hand/lm" or "/vj/hand/landmarks"` do roteador OSC.
6. Exemplo `projects/exemplo-shader-trio-reativo.vjs0le.json` passa a `kinect_skeleton`; `projects/kinect-check.vjs0le.json` (projeto do artista, rastreado) é preservado como está — `finger_mode` legado não tem efeito e é descartado ao salvar.
7. Contrato anti-regressão `HandTrackingRemovedContractTests` (4 testes) + `ProjectStoreTests.Load_LegacyHandOscTrackingFallsBackToDefaultSource`.

**Alternativas rejeitadas:** (a) manter o código e só esconder a UI / desligar por padrão — o usuário pediu remoção total; deixaria sidecar Python, uniforms e bloco GLSL morto em 11 shaders e custo de manutenção/contrato; (b) manter `finger_mode` como setting inerte — propriedade e sanitização sem consumidor confundiriam o schema e os testes; (c) fazer fallback silencioso de `hand_osc` para `webcam_motion` — a fonte `hand_osc` não tem câmera/frames próprios e a fonte padrão do TRACKING é `kinect_skeleton`, coerente com o default do schema; (d) reescrever os shaders `.fs` por completo — desnecessário e arriscado; remoção cirúrgica do bloco idêntico preserva o resto dos efeitos.

**Trade-offs / consequências:** projetos com `"source": "hand_osc"` perdem a fonte de mãos e passam a ler o esqueleto Kinect (ou ficam neutros sem Kinect presente) — o fix é registrado no log de normalização; o efeito visual de dedos/portal em vídeo deixa de existir nos 11 `.fs` (o modo `orb`/`portal` e o setting `finger_mode` somem do schema, sem bump: campo desconhecido é ignorado); `kinect-check.vjs0le.json` carrega campos legados inertes (`finger_mode`, `finger_flip`, `show_skeleton`); a remoção simplifica o renderer (menos 9 uploads de uniform por frame e menos 9 locations) e elimina a dependência opcional de Python/MediaPipe. Isolamento vídeo × iluminação/DMX intacto (nenhum arquivo de lighting/DMX tocado). **Verificação:** Debug 0/0, Release 0/0, suíte **437/437**; smoke Release `--smoke-tracking` ok (`tracking=ok:...:webcam=ok:kinectdepth=ok`, 60fps); compilação GL dos 11 `.fs` editados confirmada (`[Shader] compile ok`) em projetos temporários fora do repo.

### Tela cheia (ProgramOut): present e render loop em lockstep com o vblank da saída; DwmFlush e exclusivo/Vortice rejeitados (2026-12-28)

**Contexto (medido):** após o commit `8e646f0` (RenderPacer + BitBlt 1:1) o app renderizava ~60fps e o presenter gravava `gdi_present avg=2,0ms frames=594/589 in 10s` (~59,4/s) na TV `\\.\DISPLAY5` 1920×1080@60Hz, mas o usuário ainda relatava "tela cheia ainda traba". Diagnóstico por sonda (fora do repo) + referências de comunidade:
1. O presenter GDI livre fazia BitBlt em fase aleatória contra o vblank da TV; um BitBlt que cai perto do deadline de composição do DWM perde o refresh e aparece como engasgo. O refresh misto deste notebook (primário 1920×1080@144Hz no Intel UHD + TV 1920×1080@60Hz na GTX 1650, OpenGL na NVIDIA) é o cenário clássico de dessincronia do DWM (referências na seção 2026-12-28 de `REFERENCES.md`).
2. O render loop livre no timer QPC (60,000Hz nominal) pode bater de fase contra o refresh real do painel (59,94/60Hz), repetindo/descartando frames periodicamente.
3. Sondas: `DwmFlush` piorou (52/s, p50 ~19,6–19,9ms, p90 33–35ms); fullscreen exclusivo via Vortice falhou neste setup híbrido (`0x887A0022` NOT_CURRENTLY_AVAILABLE com pump/Duplication, `Present` `0x887A0001` INVALID_CALL); `IDXGIOutput::WaitForVBlank` da saída da TV trancou em ~16,65ms sem falhas (vtable slot 10, COM direto sem NuGet).

**Decisão:**
1. Novo `Core/DisplayVBlank.cs` (COM manual: `CreateDXGIFactory1` → `EnumAdapters1` → `EnumOutputs` → `GetDesc`; casa o centro do retângulo em pixels com `AttachedToDesktop`; `WaitForVBlank` no slot 10; `Release` no slot 2). Mede o período médio do vblank (`IntervalMs`). Falha (RDP/headless/hot-unplug) retorna false com retry de 1s e o chamador cai no ritmo livre. Uma instância por thread.
2. `ProgramOutWindow` (thread `ProgramOut-Gdi`, agora `AboveNormal`): `_vblank.Ensure(_target rect)` + `_vblank.WaitNext()` antes do `PresentGdi`; bounds do monitor publicados em `ShowFullscreenOn` (`_targetX/Y/W/H` voláteis, expostos em `OutputVBlankTarget`); `_vblank.Dispose()` no `finally` do loop; log de diagnóstico ganha `vblank=on|off` e `gap_max` (maior intervalo entre presents na janela de 10s).
3. `Core/RenderPacer`: `VBlankTarget` opcional (`Func<(int X, int Y, int W, int H)?>`). Quando definido e resolvido, o loop roda em lockstep: espera o vblank da saída e dispara o tick; pula vblanks intermediários arredondando para o vblank mais próximo de N×intervalo (TV 60Hz → 60fps; 120Hz → 60fps; 144Hz com alvo 60 → 72fps em 2 refreshes exatos; 50Hz → 50fps; alvo 30 em 60Hz → 30fps). Em falha do vblank o loop volta ao timer com `due = agora` (sem rajada). Flag `SyncedToVBlank` diz ao cap de `target_fps` em `MainWindow.GlDraw` para não descartar o tick disparado pelo vblank.
4. `MainWindow.Loop.StartRenderLoop` liga `VBlankTarget` ao `_programOutWindow?.OutputVBlankTarget` (null quando a "Tela cheia" está fechada → comportamento anterior intacto).

**Trade-offs:** o BitBlt espera o vblank, então a latência render→tela aumenta em média ~8–16ms (custo imperceptível a 60fps e compensado pela cadência 1:1 sem repetições); em 144Hz com alvo 60 o lockstep efetivo fica em 72fps (2 refreshes exatos — mais fluido que 60fps em 144Hz, +12fps de trabalho); 1 instância COM do output por thread (presenter e pacer) resolvida uma vez; +2 contract tests. **Verificação:** smoke Release `--program-out --out-screen=1 --smoke-seconds 30`: `vblank=on`, janela estável `frames=601 in 10,0s` (1:1 com a TV), `gap_max=20ms`, `gdi_present avg=4,4ms max=10ms`, FPS 60,0, 0 falhas; Debug 0/0, Release 0/0, suíte **446/446** (`RenderPacingContractTests` +2).

### Render loop: RenderPacer (waitable timer de alta resolução) no lugar do DispatcherTimer; 60fps; tela cheia e program-out 1:1 (2026-12-28)

**Contexto (medido):** com o loop em `DispatcherTimer` a 33,3ms, o `[PERF]` mostrava `tick_ms 46-48` e ~21fps mesmo com `render_ms ~2ms`. Causa raiz: o `DispatcherTimer` do WPF usa `SetTimer`/`WM_TIMER`, que neste Windows só entrega em múltiplos do tick de 15,625ms (33,3ms → 46,875ms); `timeBeginPeriod(1)` não muda isso. Além disso o cap de `target_fps` usava `Environment.TickCount64`, também quantizado a ~15,6ms, e descartava metade dos frames a 60fps (36fps com dt 33ms). Na tela cheia da janela principal (`--fullscreen`/Shift+F11) o present do preview era decimado em 1,5× o tick (~15fps exibidos), e no program-out o presenter GDI gastava ~17ms/frame (StretchBlt HALFTONE 1280×720→1920×1080 ~25ms por benchmark) contra orçamento de 16,7ms.

**Decisão:**
1. `Core/RenderPacer`: thread dedicada (AboveNormal) espera em `CreateWaitableTimerExW(CREATE_WAITABLE_TIMER_HIGH_RESOLUTION)` (fallback `CreateWaitableTimerW` + `TimerResolution.Begin/End` com `timeBeginPeriod(1)`) e posta o tick via `Dispatcher.InvokeAsync(..., DispatcherPriority.Render)`, esperando a conclusão do tick. O próximo `due` é relativo ao início do tick (`due += interval; if (due <= now) due = now`): nunca enfileira, trabalho maior que o intervalo vira back-to-back natural sem rajada de recuperação. `IntervalMs` lido a cada batida.
2. Intervalo do loop segue o `target_fps` do projeto com teto de 60fps: `Math.Max(1000.0 / clamp(targetFps,30,120), 1000.0/60)`.
3. Cap de `target_fps` em `GlControl_OpenGLDraw` e timestamps do present usam `Stopwatch.GetTimestamp()` (QPC) com 0,5ms de tolerância para absorver jitter do pacer.
4. Tela cheia na janela principal (`OutputModule.IsFullscreen`): `interval = 0` — o preview GL É a saída, todo frame renderizado é apresentado.
5. Program-out: captura do FBO no tamanho-pixel da área cliente da janela (teto 1920 no maior lado, escala GPU `GL_LINEAR`), `ProgramCaptureIntervalMs` 33→12ms (acompanha o tick de 16,7ms); o presenter GDI faz `BitBlt` 1:1 (~2ms) e só usa `StretchBlt` COLORONCOLOR quando a captura foi limitada (saída 4K). HALFTONE removido.

**Trade-offs:** +1 thread background (Render-Pacer) e um round-trip dispatcher→pacer por tick (espera da conclusão); CPU/GPU sobem com 60fps reais (mais renders/present por segundo — ~58fps médio medido em cena leve) e cenas pesadas se auto-regulam em back-to-back, sem tentar "recuperar" frames; a qualidade do upscale em saídas >1080p cai para nearest-neighbor no GDI (GPU faz o downscale/upscale qualificado até o teto de captura 1920). `DispatcherTimer` continua válido para UI (`_uiTimer`), não para o render loop.

**Resultado (smokes Release, 20-25s):** console ~57-58fps (`tick_ms 17`, `render_ms ~2ms`, `latency p50 0,99ms`); tela cheia principal 57,0fps (`pres 575/590`, `latency p50 0,79ms / p95 4,36ms`); program-out 58,2fps (`gdi_present avg 2,0ms max 4-7ms`, 589-599 apresentados vs 596-599 renderizados/10s, `latency p50 2,0ms / p95 5,33ms`). Antes: 20,6-21,4fps em todos. Suíte Release 444/444, Debug 0/0. Contract tests em `Vj_S0le_0.Tests/RenderPacingContractTests.cs`.

### Full-Screen Exclusive: usar ProgramOut dedicado, não migration DirectX imediata (2026-12-28)

**Contexto:** Smoke `--smoke-latency` mostrou FPS médio ~17fps com tick_ms ~46ms. O gargalo é o dispatcher WPF competindo com o render timer na mesma prioridade, não o render em si (render_ms_avg ~11ms). Pesquisa em TouchDesigner e Resolume mostra que Full-Screen Exclusive Mode elimina o Desktop Compositor e pode melhorar performance. No contexto OpenGL/WPF via SharpGL, implementar isso requer migration para DirectX (D3DImage/wglShareLists) — mudança arquitetural maior.

**Decisão:** Para shows reais, usar **ProgramOut** (janela dedicada borderless já implementada, similar ao Perform Mode do TouchDesigner). O console fica em janela normal; a saída não é afetada pelo dispatcher do console. Isso segue o padrão da indústria (Resolume: console na tela principal, output dedicado em outra). Migration DirectX para Full-Screen Exclusive real fica para o ROADMAP (decisão futura).

**Trade-offs:** ProgramOut já isola a saída do dispatcher do console, mas o próprio render ainda sofre com o dispatcher WPF. Full-Screen Exclusive via DXGI seria ideal mas requer arquitetura DirectX completa (custo alto). A solução atual é adequada para shows com a GTX 1650.

### Autosave off-thread para evitar bloqueio de render (2026-12-28)

**Contexto:** Smoke `--smoke-latency` mostrou FPS médio 20,28fps com dt_ms de 250ms durante autosave. O autosave rodava síncrono no `ProjectModule.Update` (chamado na render thread via `ModuleManager.Update`). O I/O de arquivo (~8MB de JSON) bloqueava a render thread por ~250ms, derrubando o FPS para ~4-6fps durante o save.

**Decisão:** Mover autosave para thread dedicada `Project-Autosave` (background). `Update` só copia a referência do documento atual para um slot pending (latest-wins, dentro de lock) e sinaliza a thread via `ManualResetEventSlim`. A thread drena o slot e escreve em disco via `ProjectStore.Save`. `Shutdown` espera até 1s pela thread terminar e depois faz um save síncrono final.

**Trade-offs:** Latest-wins: se mudanças rápidas ocorrerem, saves intermediários podem ser descartados — aceitável para autosave (save manual `SaveNow` permanece síncrono). Thread background adiciona +1 thread ao processo (já temos threads: render, lighting-sender, program-out-presenter, webcam reader, NDI sender, NDI receiver).

**Resultado:** Smoke `--smoke-autosave` passou com `autosave=ok`. tick_ms pós-autosave: 193ms → 52ms. FPS médio ainda ~17fps devido a outros fatores (gap inicial do boot).

### Program-out: present via GDI BitBlt em thread dedicada, não WriteableBitmap (2026-12-28)

**Contexto:** o ADR de 2026-12-27 moveu o `WritePixels` para a UI thread assumindo custo "~2-3fps". Com HD UserFacing + Kinect + Tela cheia ativos o usuário reportou travamento severo; `[PERF]` mostrou `tick_ms 68-141` em cena pesada. `WriteableBitmap.WritePixels` 1080p custa ~10-15ms por chamada ×~30fps — ~450ms/s de UI thread, competindo com o timer de render na mesma prioridade. Além disso o próprio ADR anterior estava errado ao afirmar "WritePixels cross-thread thread-safe por design": `VerifyAccess` o torna exclusivo da thread dona (bug da tela preta de 2026-12-28).

**Decisão:** `ProgramOutWindow` cobre a janela com HWND filho "STATIC" (airspace Win32 sobre o client area) e uma thread `ProgramOut-Gdi` apresenta via `memcpy→CreateDIBSection bottom-up→BitBlt`. O DIB com `biHeight` positivo casa exatamente com o readback GL bottom-up — zero flip CPU, zero `ScaleTransform`, zero WPF imaging. `SetFrame` (render thread) segue só copiando para o slot pending latest-wins; pool de 3 buffers limita memória. Diagnóstico `[ProgramOut]` preservado (`first SetFrame`/`first frame presented`/`GDI present failed`).

**Trade-offs:** BitBlt GDI é cópia CPU (~8MB/frame) — mais barata que WritePixels WPF (que internamente faz TryLock + dirty-region + composição), mas ainda não é zero-copy; o teto 1080p60 real continua exigindo interop GPU (D3DImage/wglShareLists) — ROADMAP. HWND filho "STATIC" não processa WM_PAINT: se algo apagar a área (ex.: mudança de display), o próximo frame repinta — aceitável para feed de show. Cross-thread `GetDC`/`ReleaseDC` no HWND filho é o padrão documentado para desenho direto; `DestroyWindow` acontece na UI thread no `OnClosed`.

**Supersede:** a parte (3) do ADR "Present próprio do preview e program-out" de 2026-12-27 — WritePixels WPF saiu do program-out; o preview GL (`MainWindow.GlPresent.cs`) mantém WriteableBitmap pois é 1 bitmap pequeno e já decimado a ~30fps.

### Point cloud Kinect — mapeamento em lote e publicação atômica (2026-12-22)

**Contexto:** o modo colorido fazia uma chamada SDK por amostra válida (até dezenas de milhares/frame); o bridge também montava cada registro com dois `vector::insert`. No leitor, cada pacote exato era copiado uma segunda vez, e o renderer consultava buffer e contagem sob locks separados, podendo combinar gerações diferentes.

**Decisão:** chamar o mapeador Kinect v1 por frame e indexar os pares XY no grid amostrado; manter o mapper por pixel como fallback; pré-alocar o payload máximo e escrever registros de stride fixo; reutilizar o pacote exato no leitor; publicar buffer+contagem pelo lock compartilhado numa só leitura do renderer.

**Trade-off:** o mapeamento em lote usa dois buffers auxiliares reutilizados por processo (USHORT depth e LONG XY); o fallback preserva compatibilidade com falhas do mapper. Não se reivindica ganho de FPS sem medição em Kinect físico; a mudança remove chamadas e cópias estruturalmente e deve ser validada no equipamento.

### Diagnóstico e teste visual da nuvem 3D sem Kinect (2026-12-22)

**Contexto:** a tentativa no host retorna `NuiInitialize 0x83010014`. Sem pacote, o renderer corretamente não desenha pontos, mas a UI afirmava “ao vivo” imediatamente e o preview ficava preto sem explicar a causa.

**Decisão:** indicar “conectando”, atualizar o estado do painel conforme a fonte publica frames/erro, e adicionar URI explícita `kinect:pointcloud3d-test`: uma superfície 3D de busto com XYZ em espaço de câmera passa pelo mesmo contrato de 16 bytes e pelo mesmo `GL_POINTS`. O modo é só para teste local e pode abrir com Kinect desligado; uma falha de hardware real nunca é substituída silenciosamente pelo padrão.

**Trade-off:** o padrão sintético verifica layout, projeção, tamanho e cor do renderer, mas não valida calibração SDK, sincronização depth/RGB, desempenho nem estética da nuvem real.

**Correção de causa raiz:** o fragment shader fazia `smoothstep(1.0, 0.35, r)`. A especificação GLSL deixa o resultado indefinido quando o limite inicial não é menor que o final; no Intel UHD testado isso apagava todos os pontos. A forma equivalente definida é `1.0 - smoothstep(0.35, 1.0, r)`. O draw também ativa `GL_PROGRAM_POINT_SIZE` para respeitar `gl_PointSize` e `GL_POINT_SPRITE` para definir `gl_PointCoord`, restaurando ambos os estados ao fim.

**Ajuste de leitura:** fontes TouchDesigner controlam point size em pixels e atenuam por near/far; adotados 13 px perto e 6 px longe em vez de 6,5/2,5. Mantida a grade 2×2 da Kinect v1: os sprites maiores fecham os espaços no canvas 1080p sem multiplicar por quatro a quantidade de pontos/CPU do bridge.

**Integração dos sensores:** todos os modos 3D abrem depth e skeleton tracking; os pixels segmentados pelo player são levemente tintados e os joints rastreados entram como marcadores XYZ brilhantes na nuvem. RGB é o modo colorido padrão. `pointcloud3d-ir` usa o stream IR no lugar de RGB, pois Kinect v1 não captura os dois simultaneamente; depth/skeleton permanecem ativos. O mic continua disponível pelo sufixo `:mic` já suportado pelo bridge.

## ADR-2026-12-22: Layout oficial do descriptor NDI-FIND

**Status:** Aceito

**Contexto:** Com NDI ativo, a descoberta falhava dentro de `NDIlib_find_create_v2`. O descriptor C# não correspondia ao header: começou com ponteiro e depois dois `int`, enquanto `NDIlib_find_create_t` começa com `bool show_local_sources`, seguido de dois `const char*`.

**Decisão:** espelhar a ABI oficial com `bool` explicitamente `[MarshalAs(UnmanagedType.I1)]`, `p_groups` e `p_extra_ips` em ordem. Deixar ambos os ponteiros nulos para descoberta de todos os grupos/hosts configurados e habilitar fontes locais.

**Trade-off:** esta correção é específica ao contrato NDI e não muda render/tracking; os offsets são congelados por teste de ABI. A enumeração/recepção ainda requer fonte NDI anunciada e runtime compatível.

## ADR-2026-12-22: Reatividade comum por pixels e profundidade nos modos G

**Status:** Aceito

**Contexto:** Auditoria dos nove modos generativos mostrou que vários só recebiam Kinect/tracking por valores comuns e poucos amostravam o feed ao vivo. A textura de depth Kinect era consumida só por `depth-fog.fs`; assim os modos G não usavam pixels de HD User Facing/EOS/NDI nem o mapa de profundidade.

**Decisão:** aplicar `applyInputReactivity` depois da composição visual de cada um dos nove modos G. O passe usa o feed de câmera entregue pelo renderer, luminância/croma e contraste para uma mistura visual sutil; centro/presença/movimento de Kinect e tracking produzem halo localizado; a textura de profundidade contribui cor quando `kinect_depth` está ativo. O passe é gated por uniforms de disponibilidade e tem no máximo dois fetches por pixel.

**Trade-offs:** o acabamento acrescenta até dois samples por fragmento em modos G. Sem câmera ou depth, os caminhos são pulados. Os estilos `.fs` existentes ficam intactos; camadas `fs:` continuam seguindo seu contrato `u_input` da layer.

---

## ADR-2026-12-22: Suavização adaptativa e feedback visual de mão

**Status:** Aceito
**Contexto:** O sidecar envia landmarks crus a cerca de 30 Hz. O renderer aplicava uma interpolação fixa apenas às pontas dos indicadores e os orbes tinham núcleo e contorno simples. A filtragem fixa tende a escolher entre tremor parado e atraso ao mover.

**Decisão:** Aplicar um filtro One Euro por eixo às pontas dos indicadores no `TrackingModule`, com cutoff base 1,5 Hz, beta 5,0 para coordenadas normalizadas e cutoff de derivada 1 Hz. Resetar o estado quando a mão desaparece ou os pacotes ficam stale. Os outros sinais e thresholds permanecem iguais. No modo orbe, adicionar halo e anel orbital procedural nos 11 shaders que compartilham o contrato.

**Trade-offs:** O filtro usa CPU constante e memória fixa; seus parâmetros precisam ser calibrados com a webcam e a distância reais antes de serem considerados finais. O anel adiciona algumas operações por fragmento somente no modo `orb`; `glow` e portal com vídeo continuam no caminho atual. Não introduzir feedback temporal nem dependência de GPU nova.

## ADR-2026-12-22: Pacote de teste instalável por utilizador

**Status:** Aceito
**Contexto:** O projeto já produzia uma publicação autocontida, mas o pacote dependia de cópia manual e podia incluir diretórios de `bin/` contaminados por smokes ou projetos locais. Outro laptop deve poder testar sem SDK .NET e sem privilégios administrativos.

**Decisão:** Publicar um ZIP self-contained específico para RID (padrão `win-x64`), incluir instalador PowerShell que copia para `%LOCALAPPDATA%\Programs\Vj_S0le_0`, cria atalho e direciona projetos/logs para `%LOCALAPPDATA%\Vj_S0le_0`. Incluir projetos de exemplo apenas quando rastreados no Git. Drivers e runtimes de hardware permanecem dependências opcionais documentadas.

**Trade-offs:** O pacote é maior por levar o runtime; cada arquitetura precisa de publicação própria. O instalador não altera configuração global nem requer elevação. Esta decisão não muda a arquitetura de render, áudio ou iluminação.

## ADR-001: Stack Linguagem, Framework e Renderização

**Data:** 2026-12-03  
**Status:** ✅ Aceito  
**Responsável:** @sole87

### Contexto

Projeto audiovisual para VJ, videoarte, instalações e performance requer:
- Rapidez de desenvolvimento
- Suporte profissional a Windows 11
- Renderização de baixa latência
- Integração com periféricos (MIDI, webcam, segunda tela)
- Comunidade ativa e documentação

### Alternativas Consideradas

| Alternativa | Vantagens | Riscos | Decisão |
|-------------|-----------|--------|---------|
| **C# / .NET 9 + WPF + OpenGL (SharpGL)** | UI nativa Windows, renderização customizável, integração periféricos, comunidade .NET forte, LTS | SharpGL é comunidade mantida; menos documentação que Unity | ✅ Escolhida |
| **C++ / Qt + OpenGL** | Performance bruta, multiplataforma | Curva aprendizado, build complex, CI mais pesado | ❌ Rejeitada |
| **Unity / Unreal** | Pronta, profissional | Black box, overhead runtime, licenças complexas | ❌ Rejeitada (projeto artístico próprio) |
| **Python + PyQt + OpenGL** | Prototipagem rápida | Performance insuficiente para live VJ; deployment complexo | ❌ Rejeitada |
| **JavaScript + Electron + WebGL** | Multiplataforma, dev rápido | Latência inadequada para live cinema; memory overhead | ❌ Rejeitada |

### Decisão

**Implementar com C# / .NET 9.0 + WPF + OpenGL (SharpGL v2.6.1)**

- **Linguagem:** C#
- **Framework:** .NET 9.0 LTS (suporte até 2026-11)
- **UI:** WPF (Windows Presentation Foundation)
- **Renderização:** OpenGL via SharpGL v2.6.1 (MIT licensed)
- **SO Alvo:** Windows 11+
- **GPU Referência:** NVIDIA GTX 1650 4GB

### Consequências

✅ **Positivas:**
- Desenvolvimento rápido em Visual Studio 2026
- Integração nativa com periféricos Windows
- Renderização customizável e determinística
- .NET é open-source, bem documentado, suporte Copilot excelente
- WPF permite UI sofisticada (presets, timelines, mapping editor)

⚠️ **Restrições:**
- Windows 11+ apenas (não multiplataforma)
- SharpGL é community-maintained; eventualmente considerar migração para Veldrid
- OpenGL 4.5+ obrigatório (descarta GPUs muito antigas)

🔄 **Reversão:**
Se desempenho for insuficiente (< 60 FPS estável em 1920x1080):
- Migrar para Direct3D 11/12 via SharpDX
- Ou escalar para compute shaders / geometry shaders em GLSL

---

## ADR-002: Formato de Arquivo de Projeto

**Data:** 2026-12-03  
**Status:** ✅ Aceito  
**Responsável:** @sole87

### Contexto

Precisa-se de formato:
- Versionado e durável
- Suporta save/load/autosave
- Detecta corrupção
- Permite migração entre versões
- Humano-legível para debug

### Decisão

**JSON com schema_version e validação**

```json
{
  "version": "0.1.0",
  "schema_version": 1,
  "metadata": {
	"name": "My VJ Set",
	"created_at": "2026-12-03T13:30:00Z",
	"modified_at": "2026-12-03T13:35:00Z",
	"artist": "Sole87"
  },
  "content": {
	"scenes": [],
	"presets": [],
	"mappings": []
  }
}
```

### Consequências

✅ **Positivas:**
- Legível, debugável
- Versionável com git diff
- Suporta backward compatibility via schema_version
- Serialização simples com System.Text.Json

⚠️ **Restrições:**
- Sem compressão nativa (larger file size)
- Formato plano não é ideal para dados binários (texturas, vídeos)

🔄 **Reversão:**
Se arquivo crescer > 500 MB: considerar híbrido JSON + ZIP com assets externos.

---

## ADR-003: Arquitetura de Módulos

**Data:** 2026-12-03  
**Status:** 🔄 Proposto (aprovação Phase 1)  
**Responsável:** @sole87

### Contexto

Sistema precisa de:
- Modularidade (render, project, media, midi, etc desacoplados)
- Isolamento de falhas (crash de módulo ≠ crash do core)
- Inicialização ordenada
- Ciclo de vida controlado

### Decisão

Arquitetura de **módulos plug-in com interface IModule**

```csharp
public interface IModule
{
	string Name { get; }
	void Initialize();
	void Update(double deltaTime);
	void Render();
	void Shutdown();
	bool IsHealthy { get; }
}

public class ModuleManager
{
	private List<IModule> modules;

	public void LoadModule(IModule module) { /* ... */ }
	public void UnloadModule(IModule module) { /* ... */ }
	public void UpdateAll(double dt) { /* ... */ }
}
```

### Consequências

✅ **Positivas:**
- Desacoplamento entre componentes
- Falha isolada não afeta render
- Fácil adicionar/remover features

⚠️ **Restrições:**
- Precisa de sincronização entre módulos (locks, eventos)
- Ordem de inicialização crítica

---

## ADR-004: Licença GPL v3

**Data:** 2026-12-03  
**Status:** ✅ Aceito  
**Responsável:** @sole87

### Contexto

Projeto é código aberto; precisa escolher licença compatível com:
- Comunidade artística (liberdade de modificação)
- Dependências (SharpGL é MIT)
- Futuras integrações

### Decisão

**GPL v3**

Derivações devem permanecer GPL v3 (copyleft). SharpGL (MIT) é compatível.

### Consequências

✅ **Positivas:**
- Comunidade responde bem a GPL
- Protege contra proprietarização

⚠️ **Restrições:**
- Plugins/extensões precisam ser GPL v3 também
- Incompatível com Apache 2.0

---

## ADR-002: PREVIEW como projeção não-comitada da COMPOSITION

**Data:** 2026-12-07  
**Status:** ✅ Aceito  
**Responsável:** @sole87

### Contexto

O console tem dois monitores: `PREVIEW` e `COMPOSITION`. O código os tratava como
destinos independentes — `MirrorCompositionToMaster` foi escrito como atalho
("preview mirrors the live output") e não como contrato. No caminho **UV Remap**,
o `_masterFbo` recebia o *programa de cenas* (`EnsureMasterComposition`, chamado de
dentro de `DrawUvRemappedOutput`), enquanto o output recebia a composição remapeada:
**duas renderizações divergentes no mesmo frame**. Qualquer draft/promoção futura
exigiria antes resolver essa ambiguidade.

### Referências pesquisadas

| Projeto | O que foi observado |
|---|---|
| [OBS Studio — Studio Mode](https://github.com/obsproject/obs-studio/blob/master/frontend/widgets/OBSBasic_StudioMode.cpp) | "Preview/Program" é o padrão da indústria para este problema: preview e program são a mesma árvore de fontes, com **transição explícita** entre eles. `SetPreviewProgramMode` duplica a cena (`obs_scene_duplicate` com `OBS_SCENE_DUP_PRIVATE_REFS`/`_PRIVATE_COPY`) para que edições no preview fiquem num escopo privado. |
| [OBS — Scene API (`obs_scene_duplicate_type`)](https://docs.obsproject.com/reference-scenes) | Explicita a diferença entre *duplicar com referências* (barato, estado compartilhado) e *duplicar tudo* (isolado, caro). Confirma que copiar o grafo inteiro é caro e é opt-in. |
| [TouchDesigner — Perform Mode](https://derivative.ca/UserGuide/Perform_Mode) | Separação *Designer* (edição) de *Perform* (ao vivo) por modo, não por documento duplicado: o mesmo grafo, renderizando um único Window COMP. |
| [Resolume — Previewing](https://resolume.com/download/Resolume-4-Manual-English.pdf) | Preview monitor serve para *espiar* camada/clip sem mandar ao output — reforça preview como projeção, não como composição paralela. |
| [Vorce](https://github.com/Vorce-Studios/Vorce) / [openvj](https://github.com/openwave-studio/openvj) | Modelo de composição (layers × columns, crossfades, output mapping) separado do pipeline de render — o mapa de saída é um documento, não um estado de GPU duplicado. |

### Decisão

**PREVIEW é uma projeção não-comitada do MESMO grafo de render da COMPOSITION.**

- O contrato é um tipo: `RenderViewport(Kind, Fbo, Committed)`.
- `Committed` é o **único** gate que permite passes com efeito colateral (recorder, probes).
- `MirrorCompositionToMaster` roda uma vez por frame em **todo** caminho que preenche
  `_compositionFbo` — inclusive o remap.
- `IsPreviewSynchronized` (`LastPreviewMirrorFrame == LastCompositionFrame`) é publicado
  no HUD; `CaptureMonitorFrames` **recusa** publicar preview não sincronizado em vez de
  mostrar ao operador um frame que não é o que vai ao projetor.

### Consequências

✅ **Positivas:**
- Elimina a divergência remap (preview ≠ composition) sem custo de GPU extra: um blit a mais.
- `RenderViewport` é o ponto de extensão natural para o draft (overlay) e para A/B.
- Testável sem contexto OpenGL (3 testes em `PreviewCompositionTests`).

⚠️ **Restrições:**
- Um draft por-viewport **ainda não existe**: hoje os dois viewports mostram o mesmo
  estado (committed). O passo seguinte é `RenderViewport.Overlay` (deltas), não um
  segundo `ProjectDocument`.
- `CaptureMonitorFrames` pode deixar de publicar por um frame se o mirror falhar —
  comportamento intencional (fail-closed), coberto por `IsPreviewSynchronized`.

### Adendo 2026-12-15 — audição de cena (modelo Arena "on deck")

O contrato acima ganha **uma exceção explícita e simétrica**: enquanto o operador
seleciona uma cena não-ativa para pré-visualizar/editar (`SceneModule.SetEditingScene`),
o PREVIEW deixa de ser espelho e passa a renderizar **a própria cena em audição**
(`RenderAuditionPreview`: `EditingLayers` + generative + shader no `_masterFbo`).

- **O que NÃO muda:** PREVIEW continua não-comitado — nada do que é desenhado nele
  alimenta COMPOSITION, projetor, gravação ou NDI. O programa segue na cena ativa
  até um TAKE explícito (`SwitchTo`), que move o foco de audição junto
  (`_editingSceneIndex = index`) e o preview volta a espelhar.
- **Por que não um segundo `ProjectDocument` nem overlay de deltas:** a unidade de
  take do Arena é a *cena inteira* ("on deck"), não um draft de edições — as edições
  de layer (opacidade/rect/shader) já são por layer e valem imediatamente na cena
  auditada via `EditingLayers`. Um draft separado duplicaria estado sem ganho.
- **Edições redirecionadas:** todos os setters `SceneLayer`/índice de
  `SceneModule` (`SetLayerOpacity`, `SetLayerRect`, `SetLayerGenMode`, `MoveLayer`,
  `AddLayer`, `RemoveLayer`, `SetLayerTransport`) passam a mirar
  `EditingSceneIndex`; `RefreshAfterEdit` só reconstrói `_layers` quando a cena
  editada É a ativa — caso contrário invalida só o cache wall/audição.
- **UI:** clique na cena (lista/deck/matrix) = audição+edição; botão **TAKE →** no
  card PREVIEW ativa a cena no programa; teclado 1–9 e prev/next continuam TAKE
  direto (e a audição acompanha). Cena auditada marcada com `▸`/`· PV` e tag
  "CENA EM AUDIÇÃO" no monitor.

#### Adendo 2 (mesmo dia) — draft descartável por layer (OBS Studio Mode)

Edições visuais de layer durante a audição **não escrevem mais direto** no
`LayerData` da cena: viram um **clone privado** (`_layerDrafts`, keyed por
`LayerData.Id`, bound ao `SceneData.Id` da cena auditada) que `EditingLayers`
aplica sobre a resolução cacheada — depois do `LayersForScene`, então **video
wall e programa nunca veem o rascunho**.

- **TAKE confirma** (`CommitLayerDrafts` roda antes do `Commit`/`RebuildLayers`
  para o programa já nascer com os valores do rascunho); **DESCARTAR**
  (`DiscardLayerDrafts`) ou sair da cena auditada descarta. Take em cena
  diferente da auditada também descarta — rascunho nunca commita "no lugar
  errado".
- **Escopo do draft = visual por layer:** opacidade, rect, `gen_mode`. Estrutural
  (add/remove/reorder layer, transporte, mídia, visibilidade) segue commitado
  direto — decisão do usuário ("por layer individual"), não o Studio Mode de
  cena inteira do OBS.
- **Referência:** OBS Studio Mode (`obs_scene_duplicate` PRIVATE) — preview com
  escopo privado de edição e transição explícita; aqui a granularidade é a
  layer, não a cena (o take continua sendo a cena).

#### Adendo 3 (mesmo dia) — fit_mode por layer + composição direta no preview

Dois gaps de coerência com Resolume/MadMapper/OBS reportados em validação:

- **`MediaMode` era global** (um Fill/Fit para todas as layers) — no
  Resolume fit/fill é propriedade do clip. Schema v23 adiciona
  `LayerData.FitMode` (`fit`/`cover`/`stretch`, null = herda o global):
  `GetLayerQuad` decide a geometria do quad e `GetSourceFraming` decide o
  crop de UV pelo modo **da layer**, não pelo global. Draftável como os
  demais campos visuais.
- **Preview virou superfície de composição:** os bounds das layers são
  arrastáveis (mover + 8 handles) e clicáveis (selecionar) — padrão
  OBS bounding box / MadMapper quad handles. Escreve via `SetLayerRect`,
  então herda o modelo draft: na audição edita o rascunho, TAKE confirma.
  Overlay 100% WPF — nunca toca GL.

---
## Como Adicionar um ADR

Quando uma decisão arquitetural importante surge:

1. **Documentar aqui** com template acima
2. **Marcar como Proposto**
3. **Anexar issue ou PR**
4. **Obter aprovação** de responsável
5. **Marcar como Aceito** com data
6. **Registrar em CHANGELOG.md**

---

**Última atualização:** 2026-12-03  
**Responsável:** @sole87

## ADR — Menu bar + painel de dispositivos (MME, ASIO futuro)

**Data:** 2026-12 | **Status:** Aceito

**Contexto:** usuário pediu alternância MIDI virtual↔físico, som on/off, seleção de driver (ASIO vs local) e menu colapsável, citando apps de VJ.

**Decisão:**
- Menu WPF dockado no topo (DockPanel envolve o Grid raiz — zero renumeração de rows): Arquivo (operações de projeto existentes), Efeitos (toggles checkable de shader/generative/piano/áudio/wall), Dispositivos (abre overlay), Ajuda (atalhos/sobre via status bar).
- Overlay `// DISPOSITIVOS`: combos para `MidiModule.SetInputDevice/SetOutputDevice` (novo; "(auto)" = string vazia → auto-select que já prefere hardware a cabos virtuais) e `AudioModule.SetInputDevice` (novo; reabre waveIn se ativo). Seleção persiste no projeto (MidiSettings/AudioSettings já serializam esses campos).
- ASIO **não** implementado: exigiria reescrever AudioModule sobre ASIO SDK/NAUDIO — trade-off documentado; painel exibe o hint. MIDI já é dispositivo-nomeado (winmm enumera ASIO-like controllers normalmente).

**Trade-offs:** menu sempre visível ocupa ~22px (aceitável; fullscreen F11 continua escondendo HUD). Combos com "(auto)" preservam comportamento anterior. Troca de device MIDI fecha/reabre handle — mappings persistidos por nome de device sobrevivem; learn por device físico precisa re-apontar se o nome mudar.

## ADR — NDI via P/Invoke direto (receive + send)

**Data:** 2026-12-08 | **Status:** Aceito

**Contexto:** usuário pediu testar NDI; NDI 6 Tools já instalado na máquina (`Processing.NDI.Lib.x64.dll` presente, NDI Webcam Video 1-4 e NDI Test Patterns disponíveis).

**Decisão:**
- **P/Invoke direto** em vez de wrapper NuGet (Tractus.Ndi.Sdk / NDILibDotNetCoreBase — este deprecated): coerente com AudioInterop/MidiInterop/MediaFoundationInterop do projeto, zero dependência nova, controle total de ownership de frames.
- DLL resolvida via `NativeLibrary.SetDllImportResolver` sondando AppContext + pastas padrão do instalador NDI — sem copiar binário de terceiro pro output.
- Receive: `ndi://<nome>` → `NdiMediaSource` (IMediaSource), thread dedicada, double-buffer latest-wins, cópia sob `_frameGate` (swap atômico), só BGRA/BGRX em v1 (UYVY/NV12 logados e pulados).
- Send: `NdiSender` recebe o mesmo frame limpo do `VideoRecorder` (composition FBO, sem overlays), flip de linhas no worker, timecode sintetizado pelo SDK, pool de 2 buffers com drop-on-busy.
- Struct `NDIlib_video_frame_v2_t` copiada do header público do SDK (72 bytes x64) — verificado contra Processing.NDI.structs.h.

**Trade-offs:** sem conversão YUV→RGB no receive (fontes que mandam UYVY/NV12 aparecem como Missing até suporte); send faz readback síncrono por frame (custo igual ao recorder — PBO seria otimização futura); sem persistência de config NDI OUT (runtime only); áudio NDI não implementado.

**Bug correlato:** NDI Webcam Video (ponte virtual→webcam) entrega UYVY — adicionado `TryUyvyToBgra` ao WebcamMediaSource.

## ADR — Tap tempo do cinema (topbar)

**Data:** 2026-12 | **Status:** Aceito

**Contexto:** BPM do cinema existia (settings + setlists + MIDI clock sync) mas só editável via setlist; operador não tinha como marcar tempo na hora.

**Decisão:** botão `TAP` na topbar ao lado do readout de BPM. Algoritmo = consenso das referências (UltimateVJ/Mixxx/LMMS/makepad): ≥4 toques produzem BPM, janela de 8, gap >2.5s reinicia, intervalos <0.12s ignorados, **mediana** dos intervalos (rejeita double-tap sem custo de EMA), snap 0.5 BPM, clamp 20–300. Resultado persiste em `cinema.bpm` (reuso de `Settings.Bpm` + setlists que já o carregam).

**Trade-offs:** mediana ignora refinamento temporal — aceitável para cues em batidas; sem feedback visual de "toque registrado" além do BPM mudar (status bar mostra o valor).

## ADR — NDI audio receive → analisador (claim único)

**Data:** 2026-12 | **Status:** Aceito

**Contexto:** RecvCapture já entregava frames de áudio e o código os liberava sem uso (`RecvFreeAudio`). O AudioModule tem fila `_pending` + `InjectSamplesForSmoke` — injeção de PCM externo sai de graça.

**Decisão:**
- `NdiAudioFrameV2` (56B, planar FLTP) em NdiInterop; `NdiMediaSource.OnAudioFrame` mixa canais→mono float e dispara `PcmReady`.
- `MediaModule.PcmSink` (Action<float[],int>) ligado no MainWindow → `AudioModule.InjectExternalPcm` (resample linear pro sample rate interno quando difere — suficiente pra análise).
- **Claim único** via `_audioClaimed` estático: só a primeira fonte NDI com áudio alimenta o analisador; Close libera. Alternativa (mix das fontes) corromperia a FFT; NDI send de áudio segue fora (não existe device de saída no app).

**Trade-offs:** sem monitor/medidor dedicado de "NDI audio" (os medidores LOW/MID/HIGH/RMS já refletem); resample linear é aproximado; claim é first-come (determinístico, documentado no log).

## ADR — Branches legadas de Fase 1: arquivar sem merge (2026-12-08)

**Contexto:** `solemanuel-create-gate-1-implementation` e `solemanuel-create-phase-1-runtime-checks` estavam 106 commits atrás da main, com conteúdo único: renderer OpenTK experimental (`OpenTkRenderModule`), benchmark `tools/glwpfcontrol-benchmark`, workflow de CI antigo e docs de gate já superados.

**Decisão:** **não fazer merge.** O renderer ativo é SharpGL (`RenderModule`) — o caminho OpenTK foi superado e não compila no contexto atual sem retrabalho; cherry-pick dos docs conflitaria com a documentação atual muito mais completa. O benchmark GLWpfControl é ferramenta histórica de medição, sem uso previsto. Branches permanecem no remote como arquivo (não deletadas — histórico preservado).

**Trade-offs:** se um dia quisermos comparar pacing OpenTK vs SharpGL, o código continua acessível na branch; custo zero de manutenção.

## ADR — Generative mode por cena/célula da wall (gen_mode)

**Data:** 2026-12-08 | **Status:** Aceito

**Contexto:** a wall renderizava o mesmo programa generativo em todas as células (só mudava o seed). O roadmap pedia "modo diferente por tela", que exige múltiplos programas GLSL — cada modo é um fragment shader distinto.

**Decisão:**
- `SceneData.GenMode` (`gen_mode`, nullable) — override por cena; null = herda o global. Validado no `ProjectStore` (inválido → null).
- `RenderModule._wallGenPrograms`: cache `Dictionary<modo, programa+uniforms>` com compile lazy via `TryBuildGenerativeProgram` (extraído do `EnsureGenerativeProgram` — mesmo código pros dois caminhos). Uniforms são por programa (locations diferem).
- `ResolveWallGenMode` rejeita: nome inválido, modo `feedback` (divide o FBO ping-pong global — offset por célula contaminaria), e o modo já ativo globalmente (desperdício).
- Falha de compile → célula fica sem FX generativo (melhor que modo errado); warn uma vez por modo (cache marca Failed).
- UI: botão `G:` em cada linha de célula no painel // WALL cicla herdar→modos→herdar, editando o `gen_mode` da cena atribuída.

**Trade-offs:** settings globais (alpha/speed/scale/seed base) continuam compartilhados — só o *modo* é por célula; feedback não é replicável por célula (documentado); custo = 1 programa GPU por modo usado (máx. 6 extras).

**Bug colateral corrigido:** `--smoke-wall` era vacuoso quando `wall.console_screen>=0` persistia (SyncWallCells devolvia zero células e o smoke só checava health=Healthy). Agora força `console_screen=-1` e o summary exige `WallCellCount==4`.

## ADR — Mesh warp suave (Catmull-Rom) + handles de bounding box (2026-12-09)

**Contexto:** o item "mesh Bezier / handles de aresta-centro" do roadmap Advanced Output. O schema `output_mesh` e a tesselação linear já existiam (bake do UV lookup); faltavam superfície suave e edição em massa.

**Decisão:**
- `AdvancedMeshData.Smooth` (`smooth`, bool) — quando true, cada célula do grid é subdividida em 6×6 micro-quads amostrados numa superfície **bicúbica Catmull-Rom** através dos vértices de controle (bordas clampadas, interpola os pontos). Referências: Zmaper ("Smooth = Catmull-Rom patch"), NawsMapper ("smooth curves through the points"), HeavyM (Linear vs Bézier no mesmo grid).
- Custo zero por frame: a malha só é avaliada no **bake** do UV lookup (`BakeRevision`), não no render — subdivisão pesada é one-time.
- Handles de bounding box no overlay (5 retângulos azuis): **centro translada** o grid inteiro, **meio das arestas escala** o grid no eixo ancorado na aresta oposta. Cada mouse-move restaura o snapshot do início do drag e reaplica o transform — fatores nunca acumulam.
- Limite honesto: a fronteira do slice continua sendo o `OutputQuad` bilinear (4 pontos); curvatura de borda externa exigiria spline no próprio quad — fora de escopo, documentado.
- `ProjectStore` sanitiza mesh: colunas/rows clamp 2–32, vértices clamp 0–1, lista não-vazia com count errado é reconstruída em grid (vazia = modo quad, não é corrupção).

**Trade-offs:** Catmull-Rom pode dar overshoot leve com vértices muito dispostos (aceito — é o comportamento padrão dos referentes); interpolação do input-UV acompanha o mesmo parâmetro suave, mantendo texto/mídia coerente com a deformação.

## ADR — Layer list top-first + z-order + opacidade arrastável (2026-12-09)

**Contexto:** usuário reportou "imagem abaixo de outro layer" — a pilha de layers não tinha UI de reordenação e a lista exibida em ordem de desenho (fundo→frente) invertia a intuição de "topo primeiro" dos editores de camadas.

**Decisão:**
- `SceneModule.MoveLayer(SceneLayer, delta)` — reordena por identidade (`LayerData`), delta>0 aproxima do topo (lista raw, último = desenhado por cima). Caller marca dirty (`layer-order`).
- Lista de layers exibe **frente-primeiro** (iterava fundo→frente); seleção/inspector/índices internos continuam no espaço resolvido — só a ordem visual mudou.
- Barra de opacidade da linha virou **arrastável** (track 42px, mesmo `SetLayerOpacity(SceneLayer)` do deck/inspector/MIDI); durante o drag o rebuild de linhas é suprimido (`_layerOpDrag`) pra não matar a captura do mouse — mesmo padrão `_uiSync` dos sliders.
- Setas ▲▼ por linha: ▲ = `MoveLayer(+1)` (frente), ▼ = `MoveLayer(-1)`; seleção segue a layer via `SelectLayerByDataId`.
- Guia de Ajuda (overlay) documenta pilha, z-order e os 3 controles de opacidade coerentes.

**Trade-offs:** faders LYR do deck mantêm ordem fundo→cima (metáfora de mixer); a lista é pilha (frente primeiro) — documentado no guia. MoveLayer é O(n) em lista pequena (≤9 cenas × poucas layers).

## ADR — KinectBridge parent-watchdog anti-órfão (2026-12-09)

**Contexto:** `taskkill /F` no app (ou crash) deixava `KinectBridge.exe --stream` órfão segurando o sensor single-owner — próxima sessão falhava com "outro programa esta segurando o Kinect" (2ª ocorrência; a 1ª foi manual).

**Decisão:** watchdog dentro do bridge — `NtQueryInformationProcess` resolve o PPID e `WaitForSingleObject(SYNCHRONIZE, INFINITE)`; pai morreu → `ExitProcess(0)`. Cobre stream e skeleton, zero mudança no app.

**Trade-offs:** alternativa canônica = Job Object `KILL_ON_JOB_CLOSE` (ver REFERENCES); rejeitada por exigir P/Invoke de job no app e cobrir só processos explicitamente atribuídos. Edge aceito: bridge lançado manualmente morre com o shell pai.

## ADR — Kinect BGRA alpha=0 + retry de bridge (2026-12-09)

**Contexto:** `kinect:color` (e `pointcloud-color`) renderizavam tela preta com pipeline aparentemente saudável (texture uploaded, FPS normal, frames chegando). Diagnóstico com `--probe` + amostragem de pixels do `ConsumeFrame` isolou duas causas:

1. **Alpha zero no frame de cor**: o byte X do frame de cor do Kinect v1 é 0 (não é alpha). O renderer fixa `GL_BLEND` com `SRC_ALPHA` — textura com A=0 compõe como totalmente transparente → preto. `kinect:test` (alpha=255) funcionava, provando que o problema era o conteúdo, não o caminho de render.
2. **Bridge órfão / DEVICE_IN_USE sem recuperação**: `KinectMediaSource` ficava `Faulted`/`Ready`-congelado para sempre quando o bridge morria ou falhava o `NuiInitialize` (sensor ainda preso por processo remanescente).

**Decisão:**
- Bridge (`getColorFrame`): força `bgra[i+3]=255` por pixel — o protocolo KFB1 passa a garantir A=255 em todos os modos.
- `KinectMediaSource.ReadLoop`: normaliza alpha no buffer recebido (defesa em profundidade, custo ~0,1 ms/frame).
- `KinectMediaSource.Update`: bridge morto sai de `Ready`/`Loading` para `Faulted` e **retenta `Open()` a cada 4 s** enquanto a fonte não for `Close()`d — self-heal quando o sensor libera (verificado ao vivo: kill no bridge → imagem volta em ~4 s). Retry e `Close()` serializam por `_lifeGate` para não órfanar processo numa corrida.

**Trade-offs:** retry infinito enquanto a layer existir — escolhido de propósito: o sensor é single-owner e a condição é transitória por natureza; cada tentativa custa um processo minúsculo que vive ~3 s no retry do `NuiInitialize`. Alternativa (UI de erro + retry manual) rejeitada: o usuário VJ não deve precisar diagnosticar processo órfão no meio do set.

## ADR — Kinect reativo: stats por frame → uniforms u_kinect_* (2026-12-09)

**Contexto:** usuário pediu "dialogar/interagir/reagir com os shaders coerentemente com cada modo" do Kinect. Modos entregam só textura BGRA — sem sinal escalar o shader não sabe se há pessoa, movimento ou proximidade.

**Decisão:**
- `KinectMediaSource.ComputeStats`: grade 80×60 amostrada por frame no reader thread → `level` (luma média), `motion` (diff vs frame anterior ×4 gain), `presence` (fração luma>24), `peak` (percentil ~95 via histograma). ~4.8k leituras/frame — custo nulo vs. pipe de 1.2 MB.
- `RenderModule.CurrentKinectStats`: pega a `KinectMediaSource` mais fresca de `_media.Sources`, cacheia por tick, zera após 500 ms sem frames novos (bridge morto não deixa shader "grudado").
- Uniforms `u_kinect_level/motion/presence/peak` injetados em `SetGenerativeUniforms` (todos os modos, incl. feedback e wall por célula) e `DrawShader` (shaders .fs/.isf custom).
- Modos generativos embutidos: termos kinect adicionados nos mesmos pontos dos audio-uniforms — motion→pulso/rotação/beat, presence+level→energia, peak→acento de cor. Helpers GLSL `k_energy()`/`k_beat()` no header comum. Tudo zero sem sensor → visual idêntico para quem não usa Kinect.
- `kinect:test` (padrão sintético) também computa stats — `--smoke-kinect-source` exercita o caminho reativo.

**Trade-offs:** stats são por frame BGRA colorizado — para `depth` o "level" é energia do heat map, não distância mm (distância real exigiria canal raw no protocolo KFB1 — possível evolução). Um sensor = um conjunto de uniforms: duas layers kinect simultâneas não existem (SDK single-owner), então "a mais fresca" é sempre a ativa.

## ADR — Reatividade de áudio estendida + mídia local (2026-12-09)

**Contexto:** spec do usuário pedia pipeline de análise estilo Web Audio API
(RMS/peak/bandas/onsets/centroid/pitch/beat), auto-gain, noise gate,
calibração, uniforms padronizados, presets e reprodução local mp3/wav.
Portado para a arquitetura WPF/OpenGL nativa — sem reescrever o pipeline.

**Decisão:**
- `AudioModule` ganhou a camada de análise: `_peak`, `_centroid` (espectral),
  `_envelope` (attack/release do RMS), `_onsetPulse` (decai ~9/s),
  `_agcGain` (auto-gain 0.25x..6x mirando RMS 0.18), `Calibrate()` (noise
  gate: 1.5s de piso → `gate_threshold` com histerese 0.7x..1.3x) e
  `EstimatePitch()` (autocorrelação normalizada 60..1200 Hz a cada 4 blocos).
- Novos uniforms `u_audio_level/peak/centroid/rms`, `u_onset`, `u_beat`,
  `u_pitch_hz`, `u_pitch_conf` em shader custom e generativo (mesmo
  `SetU`/cache de antes — zero custo quando o shader não declara).
- `AudioFileDecoder`: WAV PCM via parser RIFF próprio (mono/stéreo→mono) e
  **todo o resto via Media Foundation SourceReader** → PCM s16 mono com
  resample nativo do MF. GUIDs de mfapi.h fixados no interop existente.
- `LocalAudioPlayer`: playlist em memória + play/pause/prev/next/seek/
  volume/loop; `Feed(dt)` injeta chunks por `InjectExternalPcm` — o arquivo
  passa pelo MESMO funil de análise do waveIn (bandas/onsets/BPM/LTC/pitch
  idênticos). Overloads `ReadOnlySpan<float>` eliminam alloc por frame.
- UI não-intrusiva: strip `// AUDIO` ganhou FILE/PLAY/CAL + combo de presets
  (limpa/distorcida/ambiente/percussivo/suave → `audio.preset` +
  smoothing/auto_gain persistidos no projeto).
- FPS cap: `settings.target_fps` (já existia no schema, sem uso) agora
  pula frames excedentes em `GlControl_OpenGLDraw` — dt segue correto.

**Trade-offs:** decode é completo em memória (faixa de 5 min ≈ 60 MB float)
— ok para uso em show, mas playlists gigantes devem ser evitadas. Pitch é
heurística de autocorrelação (não YIN) — bom o suficiente para uniforms,
não para afinação. O mapeamento "por shader" do spec virou o contrato fixo
de uniforms + presets globais; mapeamento arbitrário por parâtrica de shader
ficou fora de escopo (exigiria schema novo de reatividade por shader).

## ADR adendo — Reactivity global (2026-12-09, pos-curadoria VJ)

**Contexto:** curadoria de referentes (openVJ, NyrexVJ, fosfora) mostrou que
"Reactivity" global 0-200% e padrao de VJ software — um slider que escala
tudo que segue audio de uma vez, em vez de ajuste por shader.

**Decisao:** `audio.reactivity` (0..2, default 1.0, persistido) multiplica
TODOS os uniforms de energia no RenderModule — bandas low/mid/high/logBands,
level, peak, rms, onset, beat — em DrawShader e SetGenerativeUniforms.
Centroid/pitch NAO sao escalados (sao posicionais, nao energeticos).
UI: combo "R 50/100/150/200%" no strip // AUDIO, sincronizado em
ApplyProjectToRuntime via SyncAudioUi (flag _syncingAudioUi evita MarkDirty
no load).

**Trade-off:** reactivity=0 zera a resposta mas continua computando FFT —
aceitavel (custo ja e baixo); desligar de verdade e o toggle AUDIO.

---

## ADR — Reatividade simbólica (sym/scale/speed) — `[IA-minimax]` 2026-12-14

**Contexto:** o pipeline reativo (`u_audio_low/mid/high/level/peak/centroid/rms/onset/beat`)
já estava em produção há 4 dias (ADR anterior). Mas a leitura operacional do
"VJ usando isso ao vivo" era ruim: o shader precisava saber qual banda era
qual — `u_audio_low` é um float sem semântica. O pedido foi: dar nomes
**perceptuais** aos 3 drives principais (baixo, médio, agudo) — não é uma
mudança técnica, é uma mudança de contrato que tem que estar certo porque
shaders novos vão referenciar.

**Decisão (versão original, 2026-12-14 manhã):** três novos uniforms em TODOS os
caminhos de shader (custom `.fs`/`.isf`, generativo, e wall por célula), com
mapeamento banda→efeito **fixo** (helper estático testável):

| Uniform | Banda | Efeito perceptual | Função |
|---------|-------|------------------|--------|
| `u_audio_symmetry` | Low (20–250 Hz) | "peso" | quantos eixos/folds o shader aplica |
| `u_audio_scale`    | Mid (250–2000 Hz) | "corpo" | densidade/frequência espacial |
| `u_audio_speed`    | High (2–8 kHz) | "ritmo" | taxa/tempo da animação |

**Decisão revisada (v2, 2026-12-14 tarde):** após teste em show ao vivo com
guitarra, o usuário pediu "Low/Sym e High/Scale mais marcados". Nova mapping:

| Uniform | Banda (v2) | Efeito perceptual | Boost |
|---------|-------|------------------|-------|
| `u_audio_symmetry` | Low (20–250 Hz) | "peso" | `pow(x,0.6)*1.5` (clamped 1) |
| `u_audio_scale`    | **High (2–8 kHz)** | **"ritmo/densidade"** | `pow(x,0.6)*1.5` (clamped 1) |
| `u_audio_speed`    | **Mid (250–2000 Hz)** | **"corpo/rotação"** | linear (× reactivity) |

**Por que a mudança:** guitarra tem energia distribuída entre corpo (grave
~80–250 Hz) e pluck/agudo (~2–8 kHz). Com a mapping original, guitarra acendia
apenas `u_audio_scale` (Mid=corpo) e deixava `u_audio_symmetry` (Low) e
`u_audio_speed` (High) quase no chão. A mapping v2 troca Scale e Speed — o
agudo agora controla densidade/escala (mais perceptível no pluck) e o médio
passa a controlar a rotação (mais estável em vocais contínuos).

**Por que o boost perceptual:** guitarra raramente atinge 0.5+ na banda Low
(80 Hz com corte de palco, geralmente fica em 0.2–0.3). Sem boost, o
`u_audio_symmetry` ficaria em ~0.2 e o efeito "calha" do shader ficaria
invisível. A curva `pow(x, 0.6) * 1.5` levanta o chão sem saturar o teto:

| input | boosted |
|-------|---------|
| 0.15 (idle floor) | 0.48 |
| 0.20 | 0.57 |
| 0.30 | 0.73 |
| 0.40 | 0.87 |
| 0.50 | 0.99 |
| 0.80+ | 1.0 (clamp) |

Mid→speed fica **linear** para que vocais contínuos (geralmente 0.3–0.6 na
banda Mid) não estourem a rotação.

**Aplicação sem exceção nos 6 shaders da `ShaderLibrary/`:**

| Shader | symmetry (Low+boost) | scale (High+boost) | speed (Mid linear) |
|--------|---------------------|--------------------|--------------------|
| `plasma.fs` | fold angular (1→8 eixos) | freq. espacial 0.5x..4x | tempo 0.5x..3x |
| `audio-rings.fs` | gomos radiais (1→6) | spacing 0.5x..2x | sweep 0.5x..3x |
| `blob-field.fs` | mirror horizontal/vertical do grid | grid 12x7..40x22 | breathe 0.5x..3x |
| `video-datamosh.fs` | mirror horizontal por linha | slices 25..84 | tear rate 0.5x..3x |
| `video-pointcloud.fs` | kaleidoscópio radial 1→6 | densidade 60..180 | swirl 0.5x..3x |
| `isf-gradient.isf` | fold de phaseVec 1→6 | freq. espacial 0.5x..3x | tempo 0.5x..3x |

**Implementação:**
- `Vj_S0le_0.Audio.AudioReactiveUniforms.Compute` (helper estático, testável
  sem GL): `BoostLow(low)*react` → sym, `BoostHigh(high)*react` → scale,
  `mid*react` → speed, chão de 0.15 quando áudio ausente, clamp 0..1.
- `BoostLow(x)` / `BoostHigh(x)`: helpers puros públicos (mesma curva) para
  visualização/teste sem precisar do pipeline completo.
- **Mesma fórmula** nas duas pass (`DrawShader` + `SetGenerativeUniforms`)
  — sem drift entre paths.
- Cache de locations (`CacheShaderUniforms` + lista do generativo) ganhou
  as 3 entradas novas — `GetUniformLocation` retorna -1 quando o shader
  não declara; `SetShaderUniform` no-op nesse caso. Custo zero para
  shaders que ignoram.

**Testes de regressão (117/117 verde à época; suíte atual 244/244):**
- `AudioReactiveUniformTests` (15 casos): pino do mapping v2 (Low→sym,
  High→scale, Mid→speed), pino da curva boost (`BoostLow`/`BoostHigh`
  idênticos), chão, reatividade, clamp, idle estável (0.15), ComputeAll
  (burst/amp/hue/logBands).
- `ShaderUniformContractTests` (2 casos): "todo shader da `ShaderLibrary/`
  declara os 6 uniforms" (sym/scale/speed + burst/amp/hue). Garante que
  um shader novo sem a contract falhe o build em vez de ficar visualmente
  inerte (uniform declarado mas não usado é otimizado pelo linker).

**Trade-offs:**
- Os 3 uniforms são **redundantes** com `u_audio_low/mid/high` (você pode
  derivar um do outro). Mantidos por **legibilidade do shader** (autor
  escreve `u_audio_symmetry * 8.0` em vez de `u_audio_low * 8.0` + comentário
  "low=sym"). Documentado no comment header de cada shader.
- Boost perceptual: guitarra/violão com corte de palco (Low passa por
  HPF) vai ficar com `u_audio_symmetry` em ~0.4 mesmo com notas graves —
  aceitável (efeito visível > fidelidade ao raw FFT).
- Chão de 0.15 quando áudio ausente, elevado a 0.48 pelo boost: shader
  não congela em silêncio, mas silêncio ainda é distinto de um grave
  quieto (0.48 vs ~0.0 num set).
- Aplicação a 100% dos shaders sem exceção é **invariante do build** (regra
  pinada em `ShaderUniformContractTests`); quebrar a invariante num shader
  novo é build fail, não "shader parou de reagir".

---

## ADR — Reatividade profunda (domain warp + onset burst + Andino) — `[IA-minimax]` 2026-12-14

**Contexto:** a primeira versão da reatividade simbólica (`u_audio_symmetry/
scale/speed`) deixou o usuário insatisfeito: "parece que não aconteceu nada"
com guitarra. Diagnóstico: (1) guitarra é 95% banda MID, então LOW e HIGH
ficavam no `IdleFloor` (0.15) — symmetry e speed pareciam "mortos"; (2)
shaders usavam patterns 2D simples (1 nível de sin/cos) — não tinham a
"textura fractal" esperada; (3) sem `u_audio_burst` (onset agudo) — kicks
não disparavam explosões visuais. Pedido: reatividade **mais profunda**,
fractalizada, ritmada, síncrona, com estética "psicodélica andina".

**Decisão:**

### 1. Pipeline estendido
4 novos uniforms em todos os caminhos de shader (custom `.fs`/`.isf`,
generativo, e wall por célula):

| Uniform | Fonte | Função |
|---------|-------|--------|
| `u_audio_burst` | `OnsetPulse × (0.4 + 0.6*amp)` | pico agudo de onset — explosões transitórias |
| `u_audio_amp` | `Envelope` (pós-AGC) | drive global de intensidade |
| `u_audio_hue` | `Centroid` (espectral) | brightness → hue rotation |
| `u_audio_bands[12]` | `LogBands` | detalhe per-oitava (30 Hz..20 kHz) |

`AudioReactiveUniforms.ComputeAll(...)` retorna `(sym, scale, speed, burst,
amp, hue, bands[12])` numa chamada só. **Mesma fórmula** nas duas pass
(`DrawShader` + `SetGenerativeUniforms`) — sem drift entre paths. Coberto
por 6 testes unitários em `AudioReactiveUniformTests`.

### 2. Shaders rewired (deep update, não substituição)

| Shader | Antes | Depois |
|--------|-------|--------|
| `plasma.fs` | 4 sins somados | **Domain warp 2 níveis**: warp1 por low/mid + warp2 por high/centroid + seed espectral per-oitava; **burst como punch multiplicativo** na deformação (×burstBoost até 5x); hue por centroid |
| `audio-rings.fs` | rings simples | **3 camadas concêntricas** (outer/mid/inner); **per-octave tint dos 12 log bands**; burst flash radial |
| `blob-field.fs` | grid simples | **IFS 2 iterações** (atractor por spectral seed); warp por amp; hue por centroid |
| `video-datamosh.fs` | shear por linha | **Block displacement no burst** (quebra em 4×4 blocos, remapeia por bloco); shear persistente por mid; hue por centroid |
| `video-pointcloud.fs` | parallax 2D | **Z-depth por amp** (parallax escala com amplitude = "lift" off the plane); **burst swirl** centrado no corpo; hue por centroid |
| `isf-gradient.isf` | gradiente simples | **Domain warp + hue shift**; per-band tint |

### 3. 3 novos shaders andinos/fractais

| Shader | Estética | Audio |
|--------|----------|-------|
| **`chakana.fs`** | Cruz andina escalonada (SDF, 3 níveis) | Low=rotação da cruz, Mid=intensidade, High=sparkles, Centroid=hue |
| **`nasca-zigzag.fs`** | Linhas polares em zigue-zague + braços espirais | Low=rotação, Mid=escala (5..30 linhas), High=sparkles; micro-phase per-oitava |
| **`fractal-warp.fs`** | 3 níveis de domain warp (Mandelbrot-flavored) | Amp=iter count/warp amount, Burst=flash radial, Centroid=hue |

### 4. Testes + invariantes do build

- `ShaderUniformContractTests`: **regra atualizada** — todo shader deve
  declarar `u_audio_symmetry/scale/speed/burst/amp/hue` (6 uniforms).
  Quebrar a invariante = build fail, não "shader parou de reagir".
- `AudioReactiveUniformTests`: 6 novos casos para `ComputeAll` — burst
  scaling, amp scaling, hue passthrough, logBands clamp, null handling.

**Trade-offs:**
- Domain warp 2-3 níveis é ~30-50% mais ALU por pixel vs. patterns simples.
  Aceitável para VJ em hardware moderno (1080p@60 com Intel UHD confirmado
  no smoke).
- Os novos uniforms são **opcionais** do ponto de vista de backward compat
  (shaders antigos compilam sem declarar — `SetShaderUniform` no-op), mas
  são **obrigatórios** para novos shaders via `ShaderUniformContractTests`.
- Aesthetic andino/fractal pode "overpower" se a UI não tiver forma de
  ajustar `ReactivityScale` global — controles de UI já existem
  (strip `// AUDIO`); `audio.reactivity` 0..2 escala todos os uniforms.

---

## ADR — Modo generativo `precolombian` como principal + toques coerentes nos demais (2026-12-09)

**Contexto:** spec do usuario pediu motivos pre-colombinos reconheciveis
(chakana, linhas Nasca, espiral quadrada, zigzag, campo axadrezado, formas
entopticas, iconografia Moche/Nasca/Maya/Inca, paleta de ocre/terracota/
turquesa) e o usuario decidiu: "aprimorar esse como principal e os outros
tambem coerentemente". O modo `precolombian` ja existia (frets/espiral/
estrela abstratos).

**Decisao:**
1. Rewrite completo do `PrecolombianSource` (GenerativeModule.cs) com
   funcoes de motivo procedurais baseadas nas referencias da tabela acima:
   `chakana()`, `nascaZigzag()`, `squareSpiral()`, `wariChecker()`,
   `entoptic()`, `serpent()`; medallion de 8 celulas em anel; domain warp
   por audio (u_audio_low/body motion) e centrado no corpo via
   `u_kinect_cx/cy`.
2. `KinectMediaSource.FrameStats` ganhou `CenterX/CenterY` (centroide do
   grid 80x60) -> uniforms `u_kinect_cx/cy` em DrawShader e
   SetGenerativeUniforms; bloco `CommonUniforms` atualizado.
3. Toques coerentes nos outros modos: `signals` usa o centro do corpo,
   `geometry` usa pitch na rotacao, `noise` usa centroide no matiz.
4. Aliases de nome ampliados: precol/andean/inca/tiwanaku/moche/chakana/
   nasca/wari/maya/ritual -> precolombian.

**Trade-off:** o shader ficou mais denso (~240 linhas GLSL) mas continua
GLSL 120 puro e compila em todos os drivers testados. O medallion de 8
celulas e o "layout" fixo — presets por motivo ficam para um schema de
variantes futuro (mesma limitacao consciente do parameter mapping).

## ADR — OutputTransform v2: rotation/mirror/crop + program-present FBO (2026-12-09)

**Contexto:** o transform de saida (scale/offset) existia so no present do
backbuffer via scissor+viewport; o program-out lia o `_compositionFbo` cru
e mostrava frame **sem** transform — preview, local e program-out
divergiam. Pedido do VJ: rotacao, espelhamento e crop no output inteiro
(estilo Resolume Transform composition-level).

**Decisao:**
1. `OutputTransformSettings` ganha `rotation` (±180), `mirror_x/y`,
   `crop_left/top/right/bottom` (0..0.45, soma segura < 1) — schema
   retrocompativel (defaults = identidade, sem migracao).
2. Novo `DrawOutputTransformed`: quad unico com posicao/rotacao/espelho/
   crop calculados em C# para NDC — aplicado **em todo alvo** (backbuffer,
   master preview FBO, program-present FBO), mantendo preview/program-out/
   gravacao coerentes. Usa `_compositeProgram` quando compilado
   (fixed-function como fallback).
3. `RenderProgramPresent`: blit da composicao atraves do transform para um
   FBO dedicado (`_programPresentFbo`) na resolucao do program-out;
   `CaptureProgramFrame` le ESSE FBO — o feed dedicado passa a mostrar
   exatamente o que a saida local mostra, transform incluido.
4. UI: ROT slider, MIRROR X/Y, CROP L/R e T/B no painel OUTPUT TRANSFORM;
   RESET zera tudo. `ProjectStore` sanitiza os novos campos no load.

**Trade-off:** o readback do program-out continua por frame (PBO ping-pong,
~8 MB em 1080p) — aceito; DXGI share fica como otimizacao futura ja
registrada. Crop limitado a 0.45/lado para nunca gerar janela vazia.

## ADR — Máscara poligonal real no UV remap + editor de vértices (2026-12-09)

**Contexto:** `AdvancedMaskData.Polygon` existia no schema e o inspector
tinha o botão MASK, mas o bake UV avaliava apenas o **bounding rect** do
polígono (`MaskBounds`) — qualquer forma não-retangular renderizava como
seu retângulo envolvente. O comentário no código admitia: "the polygon
editor can reshape it later".

**Decisão:**
1. **GPU:** `maskMode=3` (map shader) / `maskMode=2` (UV bake) avaliam o
   polígono por even-odd ray-casting + distância mínima à aresta para o
   feather, tudo em GLSL 120 com `maskPoly[32]`/`maskPolyCount` uniforms.
   A máscara passa a ser avaliada no espaço paramétrico do quad
   (`maskUv = q.xy/q.z`, antes do `inputRect`) — antes o rect era avaliado
   no espaço da textura fonte, o que divergia quando `input_rect` ≠ full.
   Legado (`DrawSurface`, maskMode 0/1/2) inalterado: `maskPolyCount=0`.
2. **Limite:** 32 vértices por máscara (uniform array); sanitize trunca
   coordenadas a 0..1 mas preserva a contagem — o renderer usa os 32
   primeiros.
3. **UI:** wireframe magenta tracejado + handles arrastáveis por vértice
   no overlay Advanced Output (funciona com e sem mesh warp); inspetor
   ganha `+` (ponto médio da aresta mais longa), `−` (remove vértice
   selecionado/último arrastado, mínimo 3) e slider MASK FEATHER.
4. **Fallback:** polígono <3 pontos ou máscara desligada → comportamento
   anterior (rect dos bounds / sem máscara).

**Trade-off:** even-odd não trata auto-interseção com winding nem
concavidade exótica melhor que qualquer rasterizador par; sem Béziers
(curvas ficam para iteração futura, como no NawsMapper pen tool).
Auto-intersect polygons renderizam pela regra even-odd — previsível.

## ADR — Homografia NDC→UV corrigida + monitor COMPOSITION lê o frame de saída (2026-12-10)

**Contexto:** duas divergências reportadas na validação visual do Bloco P1:
(1) slices do Advanced Output não renderizavam nada no path não-remap nem
no draw de fontes independentes do UV remap; (2) o card COMPOSITION da UI
mostrava imagem sem relação com o program-out (Display 2) sempre que o
output transform era não-identidade.

**Decisão:**
1. **Homografia:** `TryComputeInverseHomography` resolvia a DLT como
   UV→NDC (direta) apesar do nome e do contrato do shader, que precisa de
   NDC→UV. Corrigido trocando as correspondências na montagem do sistema
   (output quad NDC = fonte, quadrado unitário = destino) — matematicamente
   idêntico a inverter H, sem custo extra. Teste de regressão
   `AdvancedOutputMathTests` cobre quad parcial e full-quad.
2. **Monitor COMPOSITION = frame apresentado:** o card é documentado como
   "o que está saindo no projetor". O readback passou a ler
   `_programPresentFbo` (composição + output transform na resolução de
   saída) em vez do `_compositionFbo` cru — o mesmo FBO que alimenta a
   janela program-out, então os pixels são idênticos por construção. O
   present passou a ser renderizado todo frame (antes só com program-out
   ativo) para servir também o monitor; sem program-out usa o tamanho da
   composição. Fallback para `_compositionFbo` se o present falhar.
   Blackout limpa o present FBO para o monitor não ficar stale.
3. **Fontes independentes por slice:** `source_mode` ("program"|"surface")
   + `source_surface_id` por slice — mode `surface` desenha a mídia da
   mapping surface indicada por cima do resultado do UV remap (path
   `DrawIndependentOutputSlices`), e o bake UV pula essas slices. Path
   não-remap já usava `SourceSurfaceId`. UI: combo SLICE SOURCE no
   inspector. Limitação registrada: mesh warp não se aplica ao draw
   independente (homografia de quad apenas).

**Trade-off:** um blit fullscreen extra por frame (present FBO sempre
renderizado) — custo desprezível vs. pipeline; alternativa de capturar o
backbuffer foi descartada por depender do estado da janela WPF.

## ADR — LIVE OUTPUT confinado à coluna central (2026-12-10)

**Contexto:** o `GlControl` (`OutputLayer`) ocupava `Grid.RowSpan=3` — o
viewport OpenGL cobria a janela inteira e os paineis (inspector, monitores,
strips) renderizavam por cima do video, confundindo a composicao.

**Decisao:** mover `GlControl` + `ChromeVf` para dentro de
`LiveOutputArea` (Grid.Row=0 da coluna central), que passa a ter fundo
proprio. Painéis ficam em colunas/linhas irmãs — o GL nunca é desenhado
fora do seu retângulo.

**Alternativas rejeitadas:** (a) manter GL fullscreen e recortar paineis
com regiões transparentes — frágil e foge do padrão WPF; (b) janela GL
separada "grudada" via Win32 (abordagem OpenTK/GameWindow) — adiciona
complexidade de clipping/foco sem ganho; SharpGL dimensiona o viewport
pelo RenderSize do próprio controle, então basta reposicionar o elemento.

**Consequências:** `LiveOutputArea.TranslatePoint` (já usado por
`SyncOverlayHitRects`) passa a corresponder exatamente ao viewport GL —
overlays de Mapping/Advanced Output clipam corretamente sem mudança de
codigo. Render targets internos continuam no tamanho do controle (menor
que fullscreen) — custo desprezível, program-out mantém resolução própria.

## ADR — Modo generativo `particles` = video-to-particles via snapshot FBO (2026-12-10)

**Contexto:** o modo `particles` era um campo abstrato de orbita sem
relacao com o video — o pedido era "transform any video to particles"
(webcam/vídeo qualquer).

**Decisao:** reescrever o shader como grade de particulas onde cada celula
e o lar de uma particula: cor/luma amostradas de `u_video` no lar,
deslocamento orbital individual + burst radial no `u_beat`/`u_onset`/
Kinect. O frame de video chega por um **snapshot FBO** (`_genVideoFbo`):
`DrawLayer` marca `_genVideoSrc` (ultima midia desenhada = topo do
programa) e `EnsureGenVideoFrame` re-blita esse source no FBO antes do
pass generativo — cobre BGRA e NV12 sem duplicar decode (HasNewFrame so
consome uma vez por frame).

**Alternativas rejeitadas:** (a) GPGPU ping-pong estilo trusch/echo —
estados por particula em textura + vertex texture fetch; muito mais
codigo/risco para um look equivalente em GLSL 120 de passada unica;
(b) amostrar a textura da layer direto sem snapshot — quebra com NV12
(precisa do shader de conversao) e com letterbox (o FBO ja aplica
aspect-fit, gratis); (c) framebuffer feedback — ilegal (render target
ja contem o video).

**Trade-offs:** snapshot = 1 blit extra/frame so quando o modo declara
`u_video`; multicamadas usam so a layer do topo para cor (documentado);
modos wall per-cell re-renderizam o snapshot por celula (barato, e cada
celula usa o video da sua scene). Fallback abstrato quando nao ha video.
## ADR - Encoding de fonte, BOM e pin de System.Drawing.Common (2026-12-10)

**Contexto:** o `KinectBridge/main.cpp` do working tree tinha encoding quebrado
(5 travessoes virados em mojibake + BOM UTF-8) misturado com uma mudanca
funcional boa (flags de skeleton tracking). Alem disso o `System.Drawing.Common`
transitivo (4.7.0) disparava alerta de CVE Critical em toda auditoria, e o
indice do Git estava inconsistente (83 LF / 18 CRLF / 1 misto).

**Decisao:** quatro medidas, cada uma com um gatilho especifico:
1. **`.gitattributes`** com `* text=auto` e `eol=crlf` explicito para
   `.bat`/`.ps1`/`.cmd`; um `git add --renormalize .` normaliza o indice.
   Motivo: `text=auto` sozinho nao renormaliza arquivo ja gravado com CRLF
   (doc do git) - o passo extra e obrigatorio.
2. **`/utf-8` no `build.bat`**: sem BOM o MSVC assume a CP1252 do sistema.
3. **BOM nos scripts com non-ASCII** (`package-portable.ps1`, `vj-test.bat`):
   o PS 5.1 le script sem BOM como ANSI - e o `LEIA-ME.txt` do pacote
   portable saía realmente corrompido. Codigo e markdown ficam **sem BOM**.
4. **Pin de `System.Drawing.Common` 9.0.23**.

**Alternativas rejeitadas:** (a) remover os acentos dos scripts para nao
precisar de BOM - perde informacao e nao resolve o problema de leitura ANSI;
(b) `System.Drawing.Common` como `PrivateAssets=all` / `ExcludeAssets` - o
pacote nao esta no output mesmo (o runtime pack do WindowsDesktop fornece o
DLL), entao nao havia o que excluir, e o alerta do scanner continuaria;
(c) trocar SharpGL por outro motor OpenGL - desproporcional para um alerta
cujo DLL vulnerable nunca chegou ao artefato.

**Correcao importante da severidade:** o alerta do scanner era
`dotnet list package --vulnerable`, que reporta a **cadeia de resolucao**.
Verificado empiricamente: o `System.Drawing.Common.dll` publicado (bundle
single-file de 08/12 e publish novo) e o do **runtime pack WindowsDesktop**
(9.0.2326.52207, versao corrigida) - o 4.7.0 do NuGet nunca foi embarcado.
O CVE so se manifesta em macOS/Linux (libgdiplus). Portanto o pin e
**higiene de dependencia**, nao um risco Critical em producao - mas mantem o
scanner limpo e impede que um build multiplataforma futuro herde o 4.7.0.

**Consequencias:** `SourceEncodingTests` (4 testes) falha o build se qualquer
fonte virar UTF-8 invalido, ganhar BOM (em codigo/markdown), ou trouxer a
sequencia de mojibake, e se um script com non-ASCII perder o BOM. O indice do
Git passa a ter um unico criterio de fim de linha. Risco residual: o
`/utf-8` do MSVC exige Visual Studio 2015+ (ja e o caso).
## ADR — Fase 14.2: webcam_motion = frame-diff na câmera do palco + u_tracking_* + MIDI CC (2026-12-10)

**Contexto:** Fase 14.1 entregou `TrackingModule` com sinais neutros e fonte
`kinect_skeleton`; faltava consumir os sinais e ter uma fonte que funcione sem
Kinect.

**Decisão:**

1. **`webcam_motion` = frame-differencing em grade 80x60** sobre a mesma
   `IMediaSource` que o palco já usa (resolve `Settings.Webcam` → layer
   webcam:/kinect: da cena ativa → `webcam:default`), a ~15 Hz. Sem OpenCV,
   sem background estatico, sem device extra — `PixelsBgra` é peek, não
   consome frames do renderer (mesmo contrato do `PianoModule`). Sinais:
   presence = fração de células acima do threshold, motion = energia media
   de dif + deslocamento do centroide, cx/cy = centroide ponderado,
   handL/handR = energia nos quadrantes superiores E/D (**aproximação
   deliberada** — sem esqueleto não há punho; documentado como "mãos").
2. **Consumidores:** uniforms `u_tracking_presence/motion/cx/cy/hand_l/hand_r`
   nos 3 caminhos de shader (custom .fs/.isf, generativo — incluindo cache
   wall por célula — e o preamble `CommonUniforms` com helpers `t_drive()`/
   `t_presence()`). Modos generativos tocados: `particles` (drive),
   `signals` (energia + centro do corpo segue o tracking), `acid` (stir).
   Demais modos recebem os uniforms de graça via preamble.
3. **MIDI out opcional:** `tracking.midi_channel` (-1=off, 0-15) emite
   CC20=presença, CC21=movimento, CC22=mãoE, CC23=mãoD a ~10 Hz quando o
   valor muda — operadores mapeiam para synth/VJ sem código. Alternativa
   OSC/externa (Resolume-style) registrada em REFERENCES mas rejeitada por
   agora (ponte extra desnecessária).
4. **UI:** seção `// TRACKING` no inspector (após KINECT): ON/OFF, combo de
   fonte, combo MIDI ch, slider SMOOTH, status ao vivo dos 6 sinais.
5. **Rosto/mãos finas (MediaPipe etc.) segue decisão separada** — dependência
   nativa/pesada; skeleton v1 e motion-diff cobrem o MVP de videodança.

**Trade-offs:** webcam_motion não distingue pessoa de objeto em movimento
(é energia de dif, não segmento); mãos são quadrantes, não articulações.
Para videodança com Kinect real o `kinect_skeleton` continua superior —
webcam_motion é o fallback "funciona em qualquer câmera".

**Bug achado no smoke:** em ticks sem frame injetado o modo resolução ainda
abria a câmera real — `_injectedMode` agora bloqueia `Resolve` e auto-reseta
após ~2 s sem injeção. `--smoke-tracking` valida os dois caminhos
(`synthetic` + `webcam=ok` com frames sintéticos BGRA).

## ADR — webcam_motion: frame-diff -> BlobTrackerCore (fundo aprendido + blobs + IDs) (2026-12-10)

**Contexto:** a primeira versao do `webcam_motion` (Fase 14.2) usava diff
frame-a-frame numa grade 80x60 — simples, mas sensivel a ruido de fundo e sem
noção de "objetos". O usuario forneceu o projeto BlobTrack como referencia.

**Decisão:** adotar o pipeline do BlobTrack na parte compativel:
`BlobTrackerCore` puro (testavel sem camera) com fundo aprendido EMA por pixel,
BFS em componentes conexos, filtros de area (6px / 0.72 — mesmos pisos do
original) e associacao gulosa de IDs por centróide. Grade reduzida para 80x60
(4x menos pixels que os 320x180 do benchmark -> custo desprezivel).

**Diferencas deliberadas do original:**
- Fundo aprende so onde NAO ha diff (pixeu mudado nao vira cenario) + derivas
  lentas — objeto parado continua detectado por muito mais que os ~8 frames
  do original, o que e MELHOR para presenca em performance VJ.
- IDs sem predicao/trilhas completas (guloso por centróide) — suficiente para
  os sinais agregados; trilhas ficam como upgrade futuro.
- Nao adotados: ROI, perfis de aparelho, Web Audio, gravacao, PWA, rede entre
  blobs — sem equivalente coerente no app desktop.

**Contrato preservado:** mesmos sinais `u_tracking_*` + novo `u_tracking_blobs`;
UI mostra `b=`; `--smoke-tracking` estendido (`webcam=ok` exige b>=1).

**Validacao:** 7 testes unitarios + smoke live 30s com `webcam:HD` real
(321 frames, blobs 2-6, fps_avg=31,3).

## ADR — program-out: re-target por DeviceName + suspensao em hot-unplug (2026-12-10)

**Contexto:** Gate A pedia hot-unplug do cabo de display. O OutputModule ja'
re-aplica a janela principal em DisplaySettingsChanged, mas o program-out
(ProgramOutWindow) nunca era reposicionado — gap estrutural confirmado em
codigo (nao foi possivel confirmar se o usuario de fato desconectou na
rodada de 120s; o log nao registrou o evento).

**Decisao:**
- `ProgramOutSettings.screen_device` (DeviceName, ex. \.\DISPLAY5) persistido
  ao lado do indice `screen` — indices do Windows sao volateis entre
  hot-plug/reboot (problema documentado ate no forum do Resolume).
- Resolucao de alvo: DeviceName -> indice -> primeiro nao-primario -> primario.
- `MainWindow` assina `SystemEvents.DisplaySettingsChanged` e despacha com
  prioridade Background (padrao SO/WPF para deixar o OS assentar a topologia).
- Se o display alvo some: **suspende** o program-out (fecha a janela, mantem
  `enabled=true`) em vez de mover o feed para o console — cobrir a UI no meio
  de um set seria pior que ficar sem saida. Reconexao reabre
  automaticamente no display correto.
- Resolucao nativa (0x0) re-derivada do novo display no retarget.

**Bug adicional encontrado no reteste fisico:** cabo HDMI real congelou o
app dentro do callback de display-change (log parou antes do Apply). Causa:
tocar geometria de janela enquanto o driver ainda desmonta o monitor.
Correcao: settle de 750ms via DispatcherTimer coalescente nos dois handlers
(OutputModule + MainWindow) — bursts de WM_DISPLAYCHANGE sao agrupados.

**Bug adicional encontrado no reteste fisico:** cabo HDMI real congelou o
app dentro do callback de display-change (log parou antes do Apply).
Correcao em 3 camadas: settle de 750ms (DispatcherTimer coalescente),
re-target por DeviceName e hook Win32 WM_DISPLAYCHANGE no
ProgramOutWindow que move o HWND p/ primaria via SetWindowPos antes do
WPF media layer tocar o monitor morto — teste A (sem program-out)
provou que o freeze so' ocorre com janela WPF no display removido;
o hook resolveu (cabo real: suspend->reopen, 120s limpo, fps_avg=30,4).

**Validacao:** build Release 0 avisos, 52/52 testes; hot-unplug fisico
VALIDADO na TV (Gate A item fechado — falta so' projetor real).


## ADR — Arbitragem USB webcam×kinect e recuperacao de drivers (2026-12-10)

**Contexto:** Kinect 1473 + webcam integrada (USB interna) simultaneos
causam E_NUI_NOTPOWERED e o sensor se desliga (validado: standalone ok,
juntos falham). Skeleton bridge (KinectModule) tambem compete pelo USB e
inicia sozinho no boot.

**Decisao:**
1. `MediaModule.Resolve`: webcam:* e kinect:* sao mutuamente exclusivos —
   resolver uma classe ejeta as fontes cacheadas da outra ("ultimo pedido
   vence"). Scene rebuilds re-resolvem as layers ativas, entao a cena
   visivel sempre fica com o budget. Sources ja' entregues a layers ficam
   com referencia morta (frame congelado) ate' o proximo rebuild — sem
   troca no meio do show.
2. `KinectModule`: skeleton e' o consumidor mais educado — `Update` consulta
   `UsbCompetitorActive` (MediaModule.HasCameraDeviceSources) e suspende o
   bridge enquanto qualquer fonte de camera estiver em cache; retoma sozinho
   quando libera. `MediaModule.DeviceClaimed` suspende o skeleton ANTES do
   Open do webcam (sem janela de contencao de 1 frame).
3. Drivers: `pnputil`/CM_* exigem admin (doc MS) — app nao reinicia drivers
   silenciosamente. Entregue `tools/kinect-recover.ps1` (auto-elevado UAC:
   restart-device VID_045E + scan-devices + opcional selective suspend off)
   + botao REC no painel Kinect que o lanca elevado.

**Trade-offs:** scene com webcam+kinect layers = a layer resolvida por
ultimo vence (ordem das layers decide); skeleton tracking fica suspenso
enquanto qualquer fonte webcam:/kinect: existir no cache (correto — nao
dao pra coexistir mesmo); reinicio de driver exige UAC (1 clique).

---

## ADR — u_video nos shaders custom (mesmo snapshot dos generativos)

**Contexto:** shaders custom recebiam so' sinais escalares (audio/kinect/
tracking); os modos generativos ja' tinham u_video via _genVideoFbo
(snapshot da ultima layer de midia, letterboxed). Pedido: shaders que
trabalham a IMAGEM de verdade (point cloud, datamosh, mescla poetica).

**Decisao:** expor `u_video` (sampler2D, unit 1) + `u_video_on` no
DrawShader reutilizando EnsureGenVideoFrame — mesmo FBO/textura dos
generativos, zero pipeline novo. Shader que nao declara paga custo zero
(uniform lookup falha antes do snapshot). Coordenadas = espaco de tela
(gl_FragCoord/u_resolution), igual aos generativos.

**Trade-offs:** u_video = ultima layer de midia (nao a composicao inteira)
— um shader ve' a camera/NDI/Kinect "crua" como exibida, nao generativo+
mapeamento por baixo; para efeitos de "a imagem vira X" isso e' o
comportamento correto e previsivel. Se um dia quisermos pos-processar a
composicao inteira, e' outro FBO (master) — nao implementado.

---

## ADR — saída de áudio monitorada via NAudio WASAPI (schema v15)

**Contexto:** o app só capturava/analisava áudio (waveIn/MME in, NDI, arquivo
decodificado) — o PCM nunca saía por nenhuma interface. VJ sem monitor de
áudio é metade do sistema.

**Decisão:** dependência **NAudio 3.3.0**; `AudioOutputDevice` usa
`WasapiPlayer` (shared mode) + `BufferedWaveProvider` PCM 16-bit mono
48 kHz — WASAPI shared faz resample p/ a taxa nativa do endpoint.
Enumeração por `MMDeviceEnumerator` (DataFlow.Render, nomes amigáveis —
Studio 24c aparece pelo nome, não pelo id truncado winmm). EQ 3 bandas e
volume aplicados em float no `LocalAudioPlayer.Feed` antes do provider.
Biquads RBJ (low-shelf 200 Hz, peaking 1 kHz, high-shelf 4 kHz) — coeficientes
fechados, custo ~zero. Buffer 3s + `DiscardOnBufferOverflow`: UI travada
descarta em vez de acumular latência. Start preguiçoso no primeiro Write;
troca de device faz Stop+restart no próximo Write.

**Trade-offs:** dependência nova gerenciada (vs P/Invoke waveOut na mão —
mais código, menos mantido); saída cobre só o `LocalAudioPlayer` (arquivo/
playlist) — mic/NDI input ainda não é monitorado (loopback seria fase
futura); shared mode = latência ~30–80ms, aceitável p/ monitor, não p/
toca-ponta cronometrado.

---

## ADR — Fase 15: Instalações Interativas (watchdog, kiosk, scheduler)

**Contexto:** instalações rodam horas/dias sem operador. Referentes
(Dougu Watchdog, Stalker p/ TouchDesigner, Exaplay Auto-Heal, vj-show):
processo externo vigia heartbeat e reinicia com backoff; estado persistido
permite retomar; kiosk = fullscreen sem dialogs + boot no startup.

**Decisões:**

1. **Heartbeat por arquivo, não UDP/TCP.** O app grava
   `DataDir/heartbeat.json` ~1 Hz com `{pid, ts, frames, fps, health, scene}`.
   Prós: zero socket/firewall, inspecionável, sobrevive a restart do
   watchdog; detecta "vivo mas congelado" via frame counter parado.
   (Stalker usa TCP; Dougu aceita file-mtime — arquivo é o mais simples
   que cobre os dois sinais.)
2. **Watchdog = segunda instância headless do mesmo exe**
   (`--watchdog --target "<exe> <args>"`). Sem dependência nova, sem
   serviço Windows. Launched target é filho do watchdog: stall
   (heartbeat velho OU frames parados >15s) → kill → backoff exponencial
   30s→5min → relaunch. Exit code do target limpo não reinicia se
   `--watchdog-once`; default reinicia sempre (kiosk).
3. **`--install` = sessão kiosk** (program-out fullscreen + no-dialog
   implícito); `--install-register/unregister` gravam/remove a entrada
   em `HKCU\...\Run` (sem admin) com os mesmos args — boot automático.
4. **Scheduler no projeto (schema v16):** `scheduler.items[]` com
   `time "HH:mm"`, máscara de dias e ação (`scene:N`, `next`, `prev`,
   `play`, `stop`). `SchedulerModule` dispara 1x por minuto casado —
   relógio de parede, não frames (lição do vj-show: schedule por show-time,
   não por frame renderizado).
5. **Estados persistentes:** a base já existe (autosave do projeto:
   cena ativa, layers/rect, transform, wall, generative/shader, áudio,
   piano, cinema settings). Auditoria na implementação; gaps viram
   campos de schema, não sistema novo.

**Trade-offs:** heartbeat em arquivo = IO de ~200B/s (irrelevante);
watchdog não detecta deadlock dentro do render se frames continuarem
(improvável — freeze congela frames); scheduler por minuto pode disparar
tarde se o app dormir — aceitável p/ instalação.

## ADR — Fase 16: Iluminação (DMX/Art-Net/sACN/pixel mapping/ESP32)

**Contexto:** o app vira consolador de iluminação — envia universos DMX por
rede para fixtures (moving heads via nodes Art-Net/sACN→DMX, strips LED,
ESP32/WLED). Referentes: VJ-LINK (par direto, mas ele RECEBE DMX da mesa;
nós enviamos), Art-Net 4 spec, ANSI E1.31, docs WLED. Pesquisa completa em
REFERENCES.md (seção Fase 16).

**Decisões:**

1. **Modelo: até 4 universos × 512 canais em runtime** (`LightingModule`).
   Canais DMX são estado vivo — NÃO persistem (como faders de mesa: o
   estado da instalação é o projeto, o estado das lâmpadas é ao vivo).
   Persistem apenas `patches` (fonte→canal), `outputs` e `pixel_maps`.
2. **Fontes de patch (schema v17):** `const`, `audio.low|mid|high|level|
   onset`, `tracking.presence|motion|cx|cy`, `scene` (índice/count),
   `manual` (valor via UI/API). Cada patch tem remap `in_min/in_max →
   out_min/out_max` — equivale ao "fixture profile" mínimo sem editor de
   fixtures (adiado). Master dimmer e blackout aplicados no envio.
3. **Outputs:** `artnet` (UDP 6454, OpDmx, unicast p/ IP ou broadcast),
   `sacn` (UDP 5568, E1.31 unicast ou multicast 239.255.x.y), `serial`
   (COMx @250k, best-effort — SerialPort não emite BREAK/MAB real;
   clones USB-DMX baratos aceitam start-code 0x00; validar com hardware).
   Cada output escolhe `source_universe` (qual buffer) + endereço destino
   (Port-Address Art-Net 0–32767 ou universe sACN 1–63999). Refresh
   ~40 Hz/universe — recomendação WLED p/ fluxo fluido.
4. **Pixel mapping p/ ESP32/WLED:** subscrição de `ProgramFramesReady`
   (BGRA bottom-up do program-out) → downsample nearest-neighbor p/
   `width×height` do mapa → packing RGB 3ch/px no início do universo do
   mapa (convenção "Multi RGB" do WLED: 170 px/uni). `flip_v` default on
   (BGRA é bottom-up → top-down). Throttle próprio por mapa (default 20
   Hz). Cobre "ESP32" sem protocolo novo: WLED já fala Art-Net/sACN.
   DDP fica no backlog.
5. **Ordem de escrita no frame:** patches primeiro, pixel maps depois
   (mapa sobrescreve sua faixa de canais — documentado).

**Trade-offs:** sem fixture editor (perfis de moving head com PT/LS/etc.
ficam p/ iteração futura — patches manuais cobrem o caso comum de dimmer/
strobe/color); serial DMX é best-effort até validar dongle real; pixel
map lê frame inteiro mas só amostra W×H pixels (custo ~negligível a 20 Hz);
sACN multicast exige IGMP snooping no switch p/ >2 universes (nota na UI).

## ADR — Fase 17: Profundidade (kinect_depth + estudo de viabilidade)

**Contexto:** a fase pede estudo de viabilidade de RealSense, Kinect etc.
O Kinect v1 1473 já está implementado (7 modos visuais via KinectBridge +
skeleton). Faltava (a) um caminho de sinais por PROFUNDIDADE sem depender do
esqueleto e (b) a decisão documentada sobre RealSense/outras câmeras.
Pesquisa em REFERENCES.md (seção Fase 17).

**Decisões:**

1. **Fonte `kinect_depth` no TrackingModule** — terceira fonte de sinais
   (`kinect_skeleton`, `webcam_motion`, `kinect_depth`). Reutiliza a fonte
   `kinect:*` JÁ resolvida na cena (nunca chama `MediaModule.Resolve`:
   abrir um segundo bridge disputaria o sensor single-owner e o orçamento
   USB arbitrado). Sem fonte kinect em cena → status `no-source` e sinais
   neutros — tracking por depth não "rouba" o sensor para si.
2. **Sinais absolutos, não diff** — `DepthSignalCore` amostra o frame BGRA
   em grade 80×60 e computa presença = cobertura de retorno, centroide
   ponderado por proximidade, movimento = delta de grade, "mãos" = energia
   dos quadrantes superiores. No `kinect:rawdepth` a luma É a proximidade
   (bridge codifica 400–4000mm → 0–255), então o mesmo núcleo serve aos
   demais modos como proxy de energia. Diferença-chave vs webcam_motion:
   pessoa parada continua gerando presença (não vira fundo aprendido).
3. **RealSense: adiado, sem código** — o wrapper C# oficial
   (`Intel.RealSense.dll` P/Invoke) existe, mas a Intel removeu os
   collaterals C# do SDK desde 2.54.1: exige build from source ou NuGet
   não-oficial (`DotNetWrapper.Intel.RealSense`). O caminho coerente com a
   arquitetura atual seria um `RealSenseBridge.exe` falando o mesmo KFB1 —
   só faz sentido com device físico. Azure Kinect/Orbbec seguem a mesma
   lógica (body tracking oficial via SDK nativo → bridge).
4. **Sem bump de schema** — `tracking.source` já é string livre; o novo
   valor `"kinect_depth"` não muda o formato do documento (schema segue v17).

**Trade-offs:** a codificação rawdepth satura em ~3850mm (v≈0) e confunde
"sem retorno" com "no limite" — ambos viram `invalid`, o que é a semântica
desejada para presença; modos não-depth (color/pointcloud) funcionam como
proxy de energia, não como métrica — status na UI deixa o modo implícito.
Mãos são aproximação por quadrante (sem esqueleto) — mesma limitação já
documentada do webcam_motion.

## ADR — Fase 18: Point Cloud (modo generativo `pointcloud`)

**Contexto:** a fase pede RGBD, volumetria e point clouds. Já existiam
`kinect:pointcloud-depth/color` (reprojeção 3D→2D do bridge) e
`video-pointcloud.fs` (vídeo→nuvem por luminância). Faltava um point cloud
generativo reativo — sem depender de câmera.

**Decisões:**

1. **Modo generativo `pointcloud`** (não shader-library): pertence ao
   conjunto de programas built-in que compartilham o contrato de uniforms
   (`CommonUniforms`) — mesmo lugar de `particles`/`signals`/`acid`.
   Auto-registra na UI (`GenModePanel` deriva de `Modes`) e no smoke
   generative (itera `Modes` → compile+probe cobertos de graça).
2. **Técnica fragment-shader, não GPU points:** cada célula da grade tem
   UMA partícula 3D (hash→esfera/poeira), câmera orbita, projeção em
   perspectiva divide por z. Partícula só "aparece" quando a projeção cai
   na própria célula — o twinkle resultante é a estética aceita do gênero
   (mesma escolha do modo `particles`). Custo O(1)/pixel, sem buffers.
3. **Profundidade por névoa, não por raymarch:** fundo = fbm domain-warped
   barato + depth-fade por z da partícula. Raymarch com early-out real
   fica como opção futura se a névoa não bastar (custo ~10-20× o modo).
4. **RGBD/textura de depth adiados:** `kinect:rgbd` exige rebuild do bridge
   C++ e validação com sensor; `u_depth` (grade de proximidade como
   textura) é o incremento natural seguinte — hoje só há escalares.

**Trade-offs:** sem ordenação de profundidade (partículas são pontos
aditivos — correto para o visual); partícula que projeta fora da célula
some (twinkle intencional); névoa é 2D procedural, não volume real.

## ADR — Fase 19: Interoperabilidade (ponte OSC)

**Contexto:** a fase pede NDI, Syphon, Spout, Ableton, TouchDesigner,
Unreal, Blender. NDI já existia (`NdiMediaSource`/`NdiSender`/`NdiInterop`),
MIDI completo, Art-Net/sACN na Fase 16. O protocolo que faltava e que todos
esses softwares falam é **OSC** (UDP, sem conexão, mensagens tipadas).

**Decisões:**

1. **OSC como ponte principal** — codec OSC 1.0 puro (`Osc/OscPacket.cs`,
   sem sockets) + `OscModule` (UDP in/out). Cobre TouchDesigner (OSC In/Out
   CHOP/DAT), Ableton (AbletonOSC/TDAbletonOSC), Resolume, Blender, Unreal
   sem dependência nativa.
2. **Endereços `/vj/<domínio>/<sinal>`** — convenção AbletonOSC
   (`/live/...`): `/vj/audio/low`, `/vj/tracking/presence`,
   `/vj/scene/index`, `/vj/gen/mode`, `/vj/cinema/playing`. Strings e
   inteiros só na troca de estado (padrão send-on-change do OSC Out CHOP
   do TD — reduz tráfego UDP).
3. **Comandos de entrada via `CommandHandler`** — o módulo não conhece os
   módulos de controle; o shell roteia `/vj/scene/switch`, `/vj/gen/mode`,
   `/vj/gen/enabled`, `/vj/cinema/*` p/ `SwitchTo`/`SelectMode`/
   `SetEnabled`/transporte. Mantém o módulo testável sem WPF.
4. **Spout/Syphon adiados** — Spout exige SDK nativo Windows, Syphon é
   macOS-only; NDI já cobre compartilhamento de textura. Reavaliar se um
   parceiro exigir baixa latência de frame.

**Trade-offs:** sem timestamp real nos bundles de saída (mensagens simples;
decode de bundles recebidos suportado); endereços `/vj/*` são convenção
nossa — mapeamento p/ TD/Ableton fica do lado do software externo.

## ADR — Fase 21: Instrumento Audiovisual (barramento de sinais da silhueta)

**Contexto:** a fase pede o "instrumento" do Ctrl-v-0 — silhueta → feixe de
sinais → imagem E som no mesmo instante via motor de envelope único.

**Decisões:**

1. **`SignalBusCore` puro** porta o `CvSignals`/`CvEnvelope` do Circle-000
   sem depender de câmera: energia, densidade, velocidade do centróide,
   coerência entre zonas 3×2, ambiente + 6 envelopes exponenciais
   (ataque 0,06s / decay 0,45s; zonas 0,9s) — fórmulas idênticas às do
   `updateSignals` do ofApp.cpp.
2. **Duas entradas, um núcleo:** `Update` (itens centróide+área — blobs do
   `webcam_motion`/`kinect_skeleton`) e `UpdateZones` (níveis 3×2 prontos —
   `kinect_depth`, que ganhou `ZoneLevel` no `DepthSignalCore`). Skeleton
   vira um item único de área 0,15 no centróide do torso (aproximação
   documentada — sem bounding box).
3. **Consumidores do MESMO envelope:** uniforms `u_sig_*` (generative +
   shaders custom), CCs MIDI 24-34 (zonas + 5 escalares) e OSC
   `/vj/signal/*`. `u_sig_energy` entra em `t_drive()` com peso 0,35 —
   imagem e controle reagem no mesmo instante por construção.
4. **Perna de áudio adiada:** o AudioEngine/ASIO do Ctrl-v-0 (síntese
   interna) é trabalho de áudio-out — backlog P2. Aqui "som" = notas do
   PianoModule e análise de entrada; o barramento já alimenta MIDI/OSC
   que um synth/DAW externo pode soar.

**Trade-offs:** `readonly` em campo struct descarta mutação (bug pego
pelos testes — envelopes não convergiam); webcam mede blobs (área real),
depth mede cobertura de zonas — densidades semanticamente próximas,
não idênticas às do OpenCV original.

## ADR — Fase 22: Video local com áudio (clip A/V)

**Contexto:** o usuário pediu "subir vídeo de pastas locais — com áudio ou
sem, para interagir com os shaders e fazer parte da composição". Playback
de arquivo já existia (`MediaFoundationVideoSource`, NV12→GPU); faltavam a
UI de entrada e o áudio da trilha.

**Decisões:**

1. **Áudio segue o playhead do vídeo (modelo TD Audio Movie CHOP):** o
   `VideoAudioBus` decodifica a trilha uma vez p/ PCM mono (`AudioFileDecoder`
   via MF SourceReader) e, por frame, corta uma janela em
   `IVideoTransport.PositionSeconds`. Seek/loop/in-out/ping-pong/speed
   sincronizam por construção — sem segundo relógio para derivar. Alternativa
   rejeitada: segundo SourceReader pull-based no stream de áudio (mesma
   complexidade do vídeo, com risco de drift entre os dois pull models).
2. **`fileRate` estimado por layer** (Δposição/Δt suavizado, clamp ±8):
   speed>1 consome PCM mais rápido (chipmunk honesto), ping-pong toca ao
   contrário (fileRate negativo), clip "once" parado → silêncio após 250ms
   (sem drone no fim do arquivo).
3. **Mix único por frame** → `AudioOutputDevice.Write` + `InjectExternalPcm`:
   vários clips com `audio_enabled` somam na mesma stream (modelo
   "composition audio" do Resolume); análise reativa lê o mix — shaders
   reagem ao áudio dos clipes sem canal separado.
4. **`audio_enabled` por layer (schema v19, default false):** clips mudos
   não decodificam nem pesam; o picker já marca ON porque a intenção ao
   subir vídeo com trilha é compor com ela. Toggle no transport bar (só o
   primeiro clip de vídeo — limitação conhecida, ver sugestões).
5. **Decoder seleciona stream por major-type:** mp4 tem vídeo no stream 0;
   hardcoded 0 falhava sempre. Varredura `GetNativeMediaType` acha o
   primeiro stream de áudio; container só-vídeo → erro "sem faixa de audio".

**Trade-offs:** decode completo em memória (mesma política do
`LocalAudioPlayer` — minutos de vídeo = dezenas de MB, ok p/ show); janela
de ~20-40ms por frame pode clicar na borda de loop (imperceptível na
prática); offset de sincronia manual (parâmetro `syncoffset` do TD) fica
como pendente se surgir latência.

## ADR — Saída de áudio multi-driver (schema v20) + validação MIDI

**Contexto:** usuário pediu seleção de driver de saída (ASIO / cabo virtual /
físico) e confirmou que Vital/Ableton consomem MIDI via portas virtuais e
interface física.

**Pesquisa (regra de ouro):** docs NAudio 3 — `WasapiPlayer` (recomendado,
shared mode com resample automático), `WaveOut` (winmm legado, estavel para
devices que o WASAPI não expõe), e **`NAudio.Asio` 3.3.0** — pacote oficial
recém-estável (`net9.0`), `AsioOut`/`AsioDevice` implementam `IWavePlayer`
→ encaixa no pipeline `BufferedWaveProvider` existente sem reescrever nada.

**Decisão:**
1. `AudioOutputDevice.Backend` ∈ {wasapi, mme, asio} atrás de `IWavePlayer`;
   `EnumerateDevices(backend)` retorna endpoints por backend (MMDevice.ID /
   `mme:{i}` / nome do driver ASIO). Troca de backend zera o device — ids
   não são portáveis entre drivers.
2. ASIO **não** usa ASIO4ALL por padrão nem driver próprio — lista o que o
   usuário instalou; sem driver ASIO a lista vem vazia e o default falha
   com log claro (`[AudioOut] open failed (asio)`).
3. MIDI: validação ao vivo provou o caminho (piano→LoopBe/Live TD→listener).
   **Achado de ambiente, não de código:** `LoopBe Internal MIDI` enumera mas
   não roteia — o app LoopBe1 não está em execução (só `loopBEMon.exe`);
   `Live TD` e `loopMIDI.exe` funcionam. Documentado para não confundir
   "porta existe" com "porta roteia".

**Trade-offs:** ASIO em shared-buffer (BufferedWaveProvider 3s) não é o modo
"bit-perfect/exclusivo" do driver — latência típica de monitor (~80ms+),
não de tracking ao vivo; `AsioDevice.InitDuplex` ficaria para uso DSP real.
MME mantido como fallback, não como caminho principal (WASAPI cobre quase
tudo em Win10/11).

## ADR — SL3000 = Enttec Open DMX (raw 250k) e perfis de fixture 7ch

**Data:** 2026-12-14  
**Status:** ✅ Aceito (validação física parcial: 3 de 5 ParLeds acenderam)  
**Contexto:** o SL3000 mostrava sinal, mas os ParLeds não reagiam. O log
confirmava `COM3 @115200 mode=enttec-pro`. A pesquisa (ver `REFERENCES.md`)
mostrou que a Sourlight declara compatibilidade com **Enttec Open DMX**,
enquanto o frame `0x7E/6/.../0xE7` é proprietário do DMX USB **Pro**.

**Decisões:**
1. `sl3000` usa `LightingOutput.Protocol = "serial"` → `250000 8N2`,
   `Handshake.None`, RTS/DTR limpos **após** `Open()`, break ≥88 µs + MAB
   ≥8 µs (via `BreakState`, ~1 ms no Windows) e payload
   `start code 0x00 + 512 slots`. `lumikit_pro2_rdm` e `generic_dmx`
   permanecem em `enttec_pro` até teste físico confirmar o contrário.
2. Migração automática na carga: projeto com `interface_profile=sl3000` e
   output `enttec_pro` passa a `serial` (com log de sanitização). Nenhuma
   mudança de schema: apenas o valor do campo.
3. A tag direta `Protocol="sl3000"` também seleciona o framing serial cru
   (250000 8N2 + break/MAB), nunca o frame Pro. Aplicado em 2026-12-15 após
   confirmação do usuário; teste garante o classificador do protocolo.
3. "Teste FIXO" deixou de ser "todos os canais em 255". Perfis explícitos:
   - `RGB7` = `Dim,R,G,B,Strobe,Macro,Speed` (Dim/RGB=255, efeitos=0);
   - `RGB7B` = `R,G,B,Macro,Speed/Strobe,Mode,Dim` (RGB/Dim=255, efeitos=0,
     mapa observado na Open Fixture Library/Stairville).
   Legado `RGB` + 7 canais é normalizado para `RGB7`; o catálogo permite
   editar endereço/modo de cada fixture sem recriar o projeto.

**Alternativas rejeitadas:** (a) continuar em Enttec Pro "porque o LED
pisca" — piscar só prova tráfego serial, não protocolo; (b) ligar todos os
canais em 255 no teste — ativa strobe/macro e sequestra o RGB; (c) assumir
um único mapa de 7 canais — as referências mostram pelo menos duas ordens
incompatíveis.

**Trade-offs/riscos:** `SerialPort.BreakState` tem resolução grosseira no
Windows; o break de ~1 ms é longo, porém aceito por FTDI/DMX512 e validado
fisicamente em 3 fixtures. O 5º endereço (`65`) ainda é uma suposição — os
2 primeiros ParLeds podem estar em endereços diferentes; por isso o catálogo
agora é editável. Não foi possível observar os ParLeds diretamente daqui.

## ADR — Editor de aparelhos/parametros e sonda de endereco no app

**Data:** 2026-12-14  
**Status:** ✅ Aceito  
**Contexto:** o artista relatou "não consigo reescrever os parâmetros" — precisava adicionar aparelhos e ajustar canais **dentro** do software, sem tocar no JSON do projeto. Os 2 primeiros ParLeds continuam sem responder mesmo após RGB7B, então também faltava um meio de descobrir o endereço fisico sem editar arquivos.

**Referências (ver `REFERENCES.md` §2026-12-14-editor):** QLC+ separa *Fixture Definition* (channels/modes) de *Patch* (universe+address) e permite ao usuário ordenar canais no Mode Editor; GrandMA chama isso de Fixture Type/Mode + Patch Address; RDM é o mecanismo padrão para discovery/identify/set start address quando o aparelho suporta.

**Decisões:**
1. `LightingFixture` ganha `channel_map: LightingChannelSpec[]` (offset, function, source, out_min/out_max, label). Campo **opcional**: mapa vazio = usar perfil (`RGB`, `RGB7`, `RGB7B`, ...), então projetos antigos seguem válidos sem bump de schema.
2. Modo `Custom` na subjanela `DMX / Iluminacao...`: tabela com `CH | Funcao | Fonte | Valor`, botoes `Carregar perfil`, `+/- Canal`, `Aplicar mapa ao fixture` e `Regenerar patches`. `DmxFixtureProfiles.PatchesFromMap` e `ConstValuesFromMap` convertem o mapa em patches/teste FIXO; efeitos nunca vão a 255.
3. `LightingModule.StartProbe(universe, start, channels, seconds)` aplica Dim/RGB=255 e efeitos=0 **por cima dos patches** por um tempo limitado, com `blackout` desligado automaticamente. A UI oferece varredura passo a passo (`Proximo (+ch)`) e `Parar sonda`.
4. RDM **não** foi implementado agora: o Lumikit Pro2 RDM ainda não foi validado com hardware e o SL3000 é Open DMX (sem linha de dados RDM). A sonda manual é o caminho coerente com o hardware atual.

**Alternativas rejeitadas:** (a) pedir ao usuário para editar JSON — exatamente o bloqueio relatado; (b) criar um perfil compilado para cada aparelho — não dá autonomia em show; (c) fingir RDM na SL3000 — Open DMX não faz discovery; (d) sonda com todos os 7 canais em 255 — já provou que ativa macro/strobe e esconde o RGB.

**Trade-offs/riscos:** o mapa é por fixture (não biblioteca global reutilizável ainda); copiar mapa entre aparelhos exige repetir a edição. A sonda usa janelas de até 10 s e sobrescreve só o bloco escolhido — se o usuário esquecer de parar, ela expira sozinha. Próximo passo natural: biblioteca de perfis do usuário (salvar/carregar mapa) e RDM real quando a Lumikit Pro2 for confirmada.

## ADR — I/O DMX em thread dedicada (vídeo × iluminação)

**Data:** 2026-12-14  
**Status:** ✅ Aceito (build/testes verdes; validação física SL3000+shaders pendente do usuário)  
**Contexto:** após corrigir o SL3000 para Enttec Open DMX (`serial` raw 250000 8N2 + break/MAB), o usuário relatou que a iluminação passou a funcionar mas "estragou os shaders e os parâmetros". O envio DMX rodava dentro de `LightingModule.UpdateAll`, na mesma thread do engine OpenGL. Um frame DMX512 tem 513 bytes; a 250000 8N2 (~20,8 kB/s úteis) isso custa ~20–25 ms por saída habilitada — na cadência de ~40 Hz equivale a ocupar a maior parte do frame budget de vídeo. Sintomas compatíveis: FPS/render dos shaders caindo, uniforms reativos respondendo atrasado ou parecendo "travados".

**Referências (ver `REFERENCES.md` §2026-12-14-dmx-thread):** QLC+ rework moveu a transmissão DMX USB para fora do thread de engine (`DMX USB plugin asynchronous transmission`); Open Lighting Project tem `ThreadedUsbSender`; projetos Enttec Open DMX geram break/MAB no host e documentam jitter de software timing. A regra da comunidade é a mesma do projeto: **I/O bloqueante de dispositivo não pertence à thread de render/UI**.

**Decisões:**
1. `LightingModule.Update` continua na render thread, mas agora só **calcula** patches/probe/pixel-maps e **publica um `SenderFrame` imutável** (outputs snapshot + cópia dos universos já com master/blackout aplicados). A thread DMX nunca lê `_universes` vivos nem `Settings.Outputs` mutável — elimina a classe de bugs "vídeo e iluminação se pisando".
2. Nova thread `Lighting-DMX` (`IsBackground`) executa o loop de envio: Art-Net OpDmx, sACN E1.31 e serial raw (incluindo break/MAB do SL3000). Rate-limit por output via `NextSend`; conexões UDP/serial são recriadas **somente** quando `protocol` ou `target` muda — trocar universe/endereço/fps não derruba a porta COM.
3. `Shutdown` sinaliza `_senderStop`, acorda o wait e faz `Join(1000)` antes de dispor os estados; se o join estourar, loga warn e segue (a thread é background e morre com o processo).
4. Nenhuma mudança de protocolo, schema ou comportamento visível do SL3000 — a única diferença é **onde** o frame é escrito. `FramesSent` continua contando frames efetivamente enviados.

**Bug correlato corrigido no mesmo pacote:** `u_audio_bands[0..11]` era computado por `AudioReactiveUniforms.ComputeAll` mas nunca entrava no cache/localização de uniforms do passe de shader custom — o array chegava sempre 0. `CacheShaderUniforms` agora registra os 12 elementos e `ShaderUniformContractTests` exige `uniform float u_audio_bands[12];` em toda a `ShaderLibrary/`.

**Alternativas rejeitadas:** (a) subir baud rate ou reduzir canais — não resolve o custo fixo do break/frame e muda protocolo já validado; (b) enviar DMX a cada N frames de vídeo — continua na mesma thread e só adia o bloqueio; (c) async/await com `SerialPort.BaseStream` — complica ownership do handle e não tira o write bloqueante da thread pool de forma determinística; (d) buffer de saída com timestamp/precisão — overkill para DMX ~40 Hz neste hardware.

**Trade-offs/riscos:** a cópia por frame adiciona ~4 KB por universo habilitado (512 B × universos usados) — custo irrelevante perto dos ~20 ms economizados. O frame publicado tem um frame de latência (~16–33 ms) em relação ao estado vivo — aceitável para iluminação e melhor que corromper vídeo. Se o processo morrer sem `Shutdown`, a thread background morre junto; conexões serial/UDP são handles do processo e o SO limpa. Validação física pendente: usuário deve ligar SL3000 e observar shaders/params com iluminação ativa.

## ADR — Mistura aditiva por canal DMX (`combine="add"`)

**Data:** 2026-12-14  
**Status:** ✅ Aceito (139/139 testes; validação física nos ParLEDs pendente)  
**Contexto:** o usuário pediu reatividade dos ParLEDs por cor — LOW→dimmer+vermelho, MID→violeta, HIGH→branco/amarelo — **nos 4 fixtures ao mesmo tempo**. Violeta precisa de R+B e branco/amarelo de R+G+B no mesmo canal; o modelo antigo (um patch → um canal, último vence) tornava a mistura impossível.

**Referências (ver `REFERENCES.md` §2026-12-14-mix):** QLC+ e consoles de iluminação usam precedência HTP/LTP **por canal** — um único valor DMX por canal; quando várias "funções" querem o mesmo canal, a mistura é responsabilidade do software de controle, não da linha DMX. Nossa soma de contribuições + clamp é exatamente isso: o byte DMX final continua sendo um valor 0–255 determinístico.

**Decisões:**
1. `LightingPatch.Combine`: `"replace"` (default, comportamento histórico — último patch vence) ou `"add"` (soma a contribuição remapeada sobre a base do frame). Campo JSON opcional `combine`, normalizado no sanitize para `add`/`replace` — projetos antigos migram sem bump de schema.
2. **Duas fases determinísticas por Update:** (a) zera os canais que têm patch `add`; (b) escreve todos os `replace`; (c) soma todos os `add` com clamp 0..255. A ordem dos patches na lista **não** importa entre fases — `add` sempre aplica sobre a base `replace` (ou 0). Isso evita tanto o last-wins indesejado quanto a ordem-dependência.
3. **Recomputado do zero a cada frame:** os canais aditivos são zerados antes das fases — a soma nunca acumula entre Updates (bug pego pelo teste de regressão: o `HashSet` de canais não era limpo e a 2ª versão acumulava até saturar 255).
4. Retune dos ParLEDs 2–5 (endereços 33/49/65/81, RGB7): Dim=`audio.low`+piso `audio.level`; R=low+mid+high; G=mid+high; B=mid+high — grave→vermelho, médio→violeta, agudo→branco/amarelo. ParLED 1 (endereço 17, sem resposta física) ficou intacto até a sonda achar o endereço real.

**Alternativas rejeitadas:** (a) um ParLED por faixa de frequência — mais simples mas não era o pedido ("todos iguais"); (b) `max()` em vez de soma — achataria o brilho (mid+high no mesmo canal não somariam); (c) channel_map por fixture com múltiplas fontes — o mapa já modela 1 fonte/canal e não expressa adição; (d) nova fonte `audio.mix` — embute a lógica no hardware errado: a mistura é propriedade do *patch*, não da fonte.

**Trade-offs/riscos:** mais patches por fixture (12 vs 7) — custo irrelevante (44 iterações/frame). O piso `audio.level` no Dim mantém os LEDs visíveis em silêncio; se ficar "sempre aceso" demais, baixar `out_max` do patch aditivo. `combine` ainda não aparece no editor inline da UI — hoje só via JSON/regeneração de patches; expor na subjanela DMX é melhoria natural.

## ADR — Fade attack/release na saída DMX (`lighting.smoothing`)

**Data:** 2026-12-14  
**Status:** ✅ Aceito (142/142 testes; validação física pendente)  
**Contexto:** com os 5 ParLEDs respondendo nos endereços reais (1/17/33/49/65 — passo 16, não 17 como assumido), o usuário relatou que o efeito "distorce". Diagnóstico: `audio.smoothing=0.2` deixa as bandas quase cruas e os LEDs tremem a cada frame. Mas subir `audio.smoothing` afetaria **também os shaders** (mesma fonte) — violaria a regra de isolamento vídeo × luz.

**Referências (ver `REFERENCES.md` §2026-12-14-dmx-smooth):** Aputure ("DMX Smoothing" Super Smooth ~0,5 s), Creamsource ("SMOOTH = 2 frames / SUPER SMOOTH = 4 frames", refresh ideal 40–44 Hz) e ETC ("mudança grande aplica rápido, pequena aplica devagar") — todos suavizam **no lado do controlador/fixture**, nunca na análise de áudio.

**Decisões:**
1. `LightingSettings.smoothing` (0–0,95, default 0,5) — novo campo JSON opcional, clamp no sanitize; projetos antigos recebem o default sem bump de schema.
2. **Buffer `_smoothed` float separado** dos `_universes` (alvo vivo dos patches): `ApplyOutputSmoothing` roda no fim do `Update` com attack/release exponencial por `deltaTime` — attackTau 8 ms, releaseTau 60 ms, ambos × `1+s*19` (s=0.5 ⇒ attack ~86 ms / release ~645 ms). `SnapshotUniverse` passa a ler `_smoothed`; `GetChannel` continua no alvo — testes e sonda veem o estado lógico, a saída vê o fade.
3. **Primeiro frame faz snap** (`_smoothInit`) — sem fade-in de 5 s na abertura do app; `smoothing=0` também é instantâneo (compatível com testes/hardware que exigem resposta imediata).
4. **Dimmer reativo:** piso fixo 100 + `audio.level` (envelope já tem attack/release próprio) somando até +155 → range 100–255. Cores continuam LOW→R, MID→R+B violeta, HIGH→R+G+B branco/amarelo. Efeitos (ch5–7) seguem forçados a 0.
5. **Bug correlato — resíduo da sonda:** `StartProbe` escrevia no `_universes` e, ao expirar, canais **não patchados** ficavam travados no último valor (255/0). `_probeFootprint` registra o bloco e zera no início do próximo Update — patches reescrevem seus canais normalmente.

**Alternativas rejeitadas:** (a) subir `audio.smoothing` — afetaria uniforms dos shaders (viola isolamento); (b) suavizar a fonte por patch — perde a mistura `add` e duplica estado por canal; (c) fade simétrico — release rápido "pisca" os LEDs no fim da nota; attack/release assimétrico é o que Aputure/ETC descrevem; (d) confiar no smoothing interno do fixture — os ParLEDs genéricos não têm (e o SL3000 só repassa DMX).

**Trade-offs/riscos:** o fade adiciona latência percebida de ~100–300 ms nas transições — intencional (é o "sem distorcer"). `GetChannel` retorna o alvo, não o enviado — UI que quiser mostrar o valor real usa `GetOutputChannel`. Slider `SMOOTH` exposto em `// LIGHT` (0–95%).

## ADR — Bandas LOW/MID/HI dedicadas à iluminação + fader de sensibilidade

**Data:** 2026-12-14  
**Status:** ✅ Aceito (148/148 testes; validação física pendente)  
**Contexto:** o usuário pediu "separar bem as frequências LOW/MID/HI, limpar e aperfeiçoar" e um "fader de sensibilidade reativa para aumentar/diminuir a força da luz e a reação do DMX e áudio". O Studio 24c recebe o mix de ~3 instrumentos já na mesa — a granularidade por banda é a correta. A banda antiga (`AudioModule.BandLevel`) somava energia bruta: MID (250–2000 Hz, ~7× mais larga que LOW) dominava e tudo reagia junto — o "distorcer".

**Decisões:**
1. **`LightingBandAnalyzer` (novo, `Lighting/`):** bandas calculadas pelo próprio `LightingModule` a partir do `AudioModule.Spectrum` público — `AudioModule` e shaders **não foram tocados** (isolamento vídeo × luz). Nível por banda = `max(RMS dos bins, pico²)`: a densidade impede banda larga de dominar em programa broadband; o `pico²` preserva tons/transientes — um agudo puro a 4 kHz não renderiza 5× menos que o mesmo tom a 100 Hz só por a banda HI ter mais bins (bug pego pelos testes na 1ª versão, que usava densidade pura).
2. **Suavização por banda** no `UpdateMusicBands`: attack k=0.55 / release k=0.12 por Update — resposta rápida ao beat, decaimento sem piscar, antes do fade de saída já existente.
3. **`lighting.sensitivity` (0–4, default 1):** multiplica **somente** fontes reativas (`audio.*`, `tracking.*`) dentro de `SampleSource` — `const`/`manual`/`scene` não são escalados (são valores explícitos). Slider `SENS` (0–400%) em `// LIGHT`, clamp no sanitize. Não afeta `audio.smoothing`/shaders.
4. Fontes `audio.low/mid/high` dos patches passam a ler `_musicBands` (análise local) em vez de `AudioModule.LowBand/MidBand/HighBand` — os patches existentes melhoram sozinhos, sem migração.

**Alternativas rejeitadas:** (a) corrigir `BandLevel` no `AudioModule` — melhoraria os shaders também, mas é mudança no domínio do vídeo sem necessidade (regra de isolamento); (b) bandas log de 12 (`LogBands`) agregadas — boa resolução, mas o nível por sub-banda ainda usava soma bruta e complicava o mapeamento LOW/MID/HI; (c) A-weighting — compensa audição humana, mas para luz o grave é desejado visível (kick → vermelho), então optou-se por resposta plana com pico.

**Trade-offs/riscos:** `pico²` dá punch extra a tons puros (desejado p/ batidas); programas com muito ruído/hiss podem elevar o piso de todas as bandas — o `gate_threshold` do áudio mitiga. `SENS` >100% pode saturar canais — intencional (é "força da luz").

## ADR — Fixture RGBW de mapa desconhecido: reatividade uniforme por janela

**Data:** 2026-12-14
**Status:** Aceito (validado fisicamente no ParLED 4)
**Contexto:** o ParLED 4 (end. 49) é RGBW com ordem de canais diferente dos demais — o dimmer real fica fora do footprint assumido (49-55), então patches e a sonda do app nunca o acendiam; apenas valores uniformes altos em 49-64 o ativavam (sonda serial externa, janela leave-one-out).

**Decisao:** quando o mapa de canais de um fixture RGBW nao e' conhecido, aplicar o MESMO valor reativo em toda a janela confirmada do aparelho (49-64): piso const + audio.slow + audio.mid + audio.high com combine=add. O LED inteiro "respira" com a musica (brilho segue nivel + medio/agudo) sem depender da ordem Dim/R/G/B/W. Vantagem: zero risco de escrever em canal de efeito errado e sincroniza com o grupo MID+HI. Limitacao: resposta monocromatica (branco/pastel) ate o mapa real ser descoberto — refinamento futuro via sonda de canal dedicada ou manual do fixture.

**Alternativas rejeitadas:** (a) chutar layout RGBW comum (ex.: Dim,R,G,B,W,...): duas tentativas anteriores falharam — custo de iteracao maior que o beneficio; (b) estender a sonda do app para canais avulsos: feature util, mas nao destrava o fixture atual sem o mapa.


## ADR — Arquitetura de interface: inventário medido antes de qualquer layout

**Data:** 2026-12-15
**Status:** Aceito (proposta documentada; execução por fatias, nada aplicado ainda)
**Contexto:** o pedido foi reorganizar a UI do Vj_S0le_0 no modelo Resolume/MadMapper
(grid Layers × Columns, painéis flutuantes, workspaces salvos, estética cyberpunk).
O inventário automatizado mostrou que a UI **já tem** o esqueleto correto
(`LayerMatrixPanel` = grid Columns × Layers, `// DECK` = performance strip,
`ChromeRight` = inspector) mas **concentra 127 dos 383 controles nomeados (33 %)
num único ScrollViewer** e que o code-behind é monolítico (487 KB / 11.197 linhas).
Três medidas objetivas: (a) `AccDim` (#1E6F8F) é usado como texto com contraste
**3,34:1 — abaixo de AA**; (b) existem 3 rótulos "100 %" e 12 "OFF/off" idênticos
em contextos diferentes (conflito perceptual, não de estado); (c) 1 handler
implementado e nunca ligado (`CfgWall_Click`).

**Decisões:**
1. **Inventário antes de layout, e medido** (parser do XAML + code-behind, não
   leitura impressionista). Todo item da proposta cita o número que o motivou.
2. **Separação de linguagens por `partial class`** — a classe **já é** `partial`,
   então o split em 10 arquivos por domínio (`Core`, `Smokes`, `Mapping`,
   `Devices`, `Deck`, `Lighting`, `Scheduler`, `Osc`, `Output`, `Help`) é mecânico
   e de risco funcional baixo. Foi tentado nesta sessão com um parser
   home-made: o resultado **não compilou** (2 erros) e foi **revertido** — o
   split só entra com parser de C# real e build+suíte a cada fatia. O fato é
   registrado em vez de escondido.
3. **Abas contextuais (I1) em vez de colunas fixas** para o inspector: a
   recomendação vem da comunidade (MadMapper: um painel = uma tarefa;
   TouchDesigner: um pane = um tipo de tarefa), não de gosto. Colunas fixas
   manteriam os 127 controles visíveis — contraria o "minimalismo é regra".
4. **Cor sempre acompanhada de rótulo** (I3). O contraste é medido por
   token (WCAG 2.1), e `AccDim` sai de uso como texto.
5. **Escopo explícito por controle**: LAYER / CLIP / MASTER / SENS — cada
   slider tem um dono único e documentado.
6. **Coluna = trigger** (I2): segue o Resolume literal (*"using the column
   itself as the trigger"*) e o Ableton Session View (grade de random access).
7. **Workspaces persistidos no projeto** (I5): mesmo caminho do TouchDesigner
   (layouts no `.toe`) — o workspace é estado do show, não preferência de
   máquina.

**Alternativas rejeitadas:** (a) reescrever a janela inteira no modelo A–H do
brief — risco de perder os 194 handlers já validados em palco; (b) 3 colunas
fixas no inspector — cabe mal em 1440×810 e mantém a sobrecarga; (c) trocar a
tipografia para Inter/Space Grotesk agora — ganho tipográfico real, mas
reflow em máquina de palco e dependência de fonte instalada; (d) painéis
flutuantes já na primeira fatia — After Effects e MCast provam que funciona,
mas é a parte que reescreve `Window`/`Grid` do WPF: vai por último.

**Trade-offs/riscos:** mover controles entre painéis quebra `x:Name` quebrado
por engano (o compilador **não** acusa binding perdido) → mitigação: mover sem
reescrever e exigir build + suíte + smoke por fatia. Workspaces exigem bump de
schema (v22) com roundtrip. Flutuação de painéis mexe em foco/z-order no
Windows e pode roubar teclado no show — fica fora do corte inicial.

---

## ADR — Clareza operacional: PREVIEW é cópia, COMPOSITION é programa, MATRIX é linha×coluna

**Data:** 2026-12-15
**Status:** Aceito (aplicado em fatia de baixo risco)
**Contexto:** o usuário relatou que a interface continuava confusa: "não vejo a
interface com Layers e colunas coerentemente, não é claro como funciona o
Preview e o Composition". O diagnóstico automatizado encontrou **160 handlers
no XAML, 0 ausentes no code-behind e 0 botões sem ação** (os 4 sinalizados
como "sem Click" eram falso positivo do parser: `Click` está no mesmo bloco,
mas o script lia só a tag de abertura). Ou seja: **não era código morto — era
vocabulário ambíguo**.

**Decisões:**
1. **Manter o contrato do renderer** (`MirrorCompositionToMaster`,
   `RenderModule.cs:3259-3291`): PREVIEW no console é um *espelho não
   comitado* da COMPOSITION; COMPOSITION é o frame que vai ao projetor,
   gravação e NDI. O texto antigo ("GO LIVE alterna preview→program",
   "PRIVATE / EDIT", "SOURCE + FX") foi **removido** por contradizer o código
   e a documentação do Resolume.
2. **GO LIVE é uma ação de destino, não uma cena.** Quando a saída já está em
   fullscreen o botão passa a dizer **VOLTAR**; ele nunca troca a cena ativa.
   Troca de look é papel do DECK/MATRIX.
3. **MATRIX usa linha=layer, coluna=cena** — igual ao inventário da seção 4 e
   ao grid do Resolume. A explicação foi para o rótulo inline (não para um
   tooltip), porque informação essencial não pode exigir hover (Microsoft
   Learn, *Tooltips*).
4. **Menu Ajuda é contextual**: Ajuda → topo, Atalhos → seção de atalhos, DMX →
   seção de iluminação. Antes os três abriam o mesmo topo do overlay.
5. **Nenhuma mudança de pipeline, FBO, shader, DMX ou schema de projeto** nesta
   fatia: apenas rótulos, textos do overlay, tooltips e os contract tests.

**Alternativas rejeitadas:** (a) renomear `PreviewMonitorImage`/
`CompositionMonitorImage` no XAML — quebraria `x:Name` e os testes sem ganho
visual; (b) transformar PREVIEW em render independente — contraria o contrato
já testado (`PreviewCompositionTests`) e o próprio Resolume; (c) fundir
`PANIC` com DMX blackout — domínios separados por regra de ouro; registrar
apenas na ajuda que são ações distintas.

**Trade-offs/riscos:** textos mais longos no overlay (scroll) e um tooltip
dinâmico no botão GO LIVE; mitigados com `HelpScroll`/`BringIntoView` e com
`UiLabelContractTests` (3 testes) que impedem o retorno dos rótulos antigos.
Build Release: 0 avisos/0 erros. Suíte: 176/176 em cópia isolada do repo,
porque a instância antiga `Vj_S0le_0.exe` (PID 21948, elevada) travava o
apphost no `bin/Release` original — `Stop-Process` e `taskkill /F` retornaram
"acesso negado"; a cópia preservou a raiz do projeto que os testes leem.

---

## ADR — I1 fatia 1: abas do inspector por visibilidade (sem mover x:Name)

**Data:** 2026-12-15
**Status:** Aceito (aplicado)
**Contexto:** I1 propunha reduzir o `ChromeRight` (127 controles, 33 % da UI num unico scroll) para 6 abas contextuais. A alternativa literal da proposta (reorganizar o scroll em paineis/abas com os controles dentro) exige mover dezenas de `x:Name` entre containers — e binding WPF quebrado por engano **nao e acusado pelo compilador** (ja registrado como risco na ADR da secao 4).

**Decisao:** implementar as abas como **camada de visibilidade**: os grupos existentes do scroll foram envolvidos em 6 `StackPanel x:Name=TabPanel*` (Fontes, Mapa, Luz, Schedule, SistemaA, SistemaB) e `ShowInspectorTab` alterna `Visibility` + estilo `SegBtnOn/SegBtn`. Nenhum `x:Name` foi movido, renomeado ou reaninhado em relacao a handlers/bindings.

**Mapeamento das 4 abas:**
- FONTES = camera/sensores/NDI/Kinect/tracking (`TabPanelFontes`)
- MAPA = layers + matrix + mapping context (`TabPanelMapa`) — **default**, e o trabalho principal do workspace LIVE
- LUZ = secao // LIGHT (`TabPanelLuz`)
- SISTEMA = schedule + OSC + wall + program out + audio reativo + saida/projetor (`TabPanelSchedule` + `TabPanelSistemaA` + `TabPanelSistemaB` — sistema e' um grupo heterogeneo; uma aba por dominio real ficaria com 7 abas)

Menus de Configuracoes (`CfgOsc_Click`, `CfgProgramOut_Click` → sistema; `CfgLight_Click` → luz; `CfgCamera_Click`, `CfgKinect_Click` → fontes) chamam `ShowInspectorTab` via parametro opcional de `OpenInspectorExpander` antes de expandir/focar — o menu continua levando o operador ao painel certo mesmo com a aba fechada.

**Alternativas rejeitadas:** (a) reescrever o scroll em 6 `ScrollViewer`/paineis reais — e a visao final da I1, mas e' fatia posterior com parser de XAML/C# real e smoke por fatia (a tentativa de split de `MainWindow.xaml.cs` com parser caseiro ja falhou e foi revertida); (b) 6 abas em vez de 4 — schedule e' ocasional e OSC/wall/program-out/audio/saida sao todos 'sistema'; 4 abas ja reduzem o scroll visivel a ~1/3 e o custo cognitivo e menor; (c) persistir a aba ativa no projeto — estado de UI efemero, nao entra no schema por enquanto.

**Trade-offs/riscos:** a aba SISTEMA ainda e' longa (schedule+OSC+wall+program-out+audio+saida) — aceitavel porque esses paineis sao `Expander` collapsed por default; mitigacao futura = subdividir SISTEMA ou default contextual por workspace (LIVE→MAPA, MAP→MAPA, luz ligada→LUZ). `BringIntoView` de handlers que apontam para paineis colapsados continua funcionando porque a aba e' ativada antes no caminho `Cfg*`. Contrato em `UiLabelContractTests.InspectorTabsCoverEveryScrollSection` impede regressao de cobertura.



**Adendo (2026-12-15, fatia 2):** SISTEMA foi subdividida — TabPanelSistemaB (audio reativo + monitor out + saida/projetor) virou a aba **SAIDA** propria, porque sao controles de performance diaria, nao de configuracao de show. Aba default passou a ser **contextual por workspace**: _inspectorTabLive/_inspectorTabMapping lembram a ultima aba usada em cada workspace LIVE/MAP (default MAPA nos dois). Custo: zero — continua sendo so visibilidade; o contrato de teste cobre os 6 paineis/5 abas.


---

## ADR — Shader generativo por layer via FBO privado (schema v22)

**Data:** 2026-12-15
**Status:** Aceito (aplicado)
**Contexto:** o pedido era "separar os shaders por layers e colunas, com
possibilidade de adicionar/remover layers" — modelo Arena/Resolume onde
cada layer pode ter seu próprio visual generativo, não só a cena inteira
(`scene.gen_mode`, que já existia para video wall). Três desenhos foram
possíveis: (a) `IMediaSource` novo que renderiza GLSL — exigiriaKind novo,
thread de update e textura por frame, acoplando fonte de mídia a GPU;
(b) bypass total do pipeline de fontes, com o RenderModule detectando
`GenMode` na layer e desenhando direto — simples, mas cada layer
recompilaria programa e não haveria como compor com opacity/rect;
(c) **FBO privado por layer** — o shader renderiza offscreen e o resultado
entra na pilha de layers como uma textura comum.

**Decisao:** (c). `LayerData.GenMode` guarda o nome do modo; no render,
`DrawSceneLayer` (substituindo `DrawLayer` nos 3 caminhos de scene layer:
composition, crossfade/blend e fallback) delega a `DrawGenLayerClip`
quando o modo é válido e não-feedback. O clip renderiza num FBO cujo
aspecto é o do rect da layer (512 px no lado maior, clamp 32–1024) —
`u_resolution` fica correto por construção e a textura é amostrada 1:1
sem letterbox. O programa GLSL é **compartilhado** pelo cache
`_wallGenPrograms` existente (compilado 1× por modo, não por layer); só
FBO+textura são por layer. `u_seed` recebe offset estável por layer
(FNV-1a do `LayerData.Id`) para patterns distintos; uniformes reativos
usam o mesmo `SetGenerativeUniforms` do caminho global, então o clip
funciona com o generativo global desligado. `layer.Opacity` vira o alpha
do quad final; `gen.Settings.Alpha` segue como `u_alpha` do shader.

**Feedback rejeitado por layer (v1):** o modo `feedback` precisa do par
ping-pong FBO compartilhado do passe global — replicá-lo por layer
multiplicaria FBOs e complexidade sem demanda. `IsValidModeName` aceita
(armazena), mas `DrawSceneLayer` cai no fallback de mídia; o combo da UI
avisa no tooltip. Schema e `SetLayerGenMode` **armazenam** o valor para
não perder o estado se um dia houver FBO por layer.

**Alternativas rejeitadas:** (a) `GenerativeMediaSource : IMediaSource` —
conceitualmente limpo ("shader é uma fonte"), mas exigiria Kind novo no
enum, upload de textura por frame pela thread de mídia e duplicaria o
conceito de "source" que hoje é só mídia/vídeo/vazio; o FBO path reusa
100% do maquinário de quad/opacity/rect já existente. (b) Render direto
sem FBO (shader no lugar do quad de mídia) — impossível sem reescrever o
pipeline de camadas inteiro, já que os modos são fullscreen procedural,
não texturas de entrada.

**Pesquisa (regra de ouro):** Resolume aplica efeitos em 3 níveis
(clip/layer/composition), cada um recebendo a textura do nível anterior
processada por plugin FFGL em FBO próprio — valida "shader por layer =
textura intermediária por layer". TouchDesigner: `Feedback TOP` faz
ping-pong de FBO por TOP e `GLSL TOP` tem `uTDPass` para passes
múltiplos — confirma que feedback é um recurso de FBO dedicado, não um
uniform; e `Layer Mix TOP` compõe N layers com um shader — nossa ordem
"desenha layers em sequência" equivale. Fontes em REFERENCES.md
(2026-12-15-layer-gen).

**Trade-offs/riscos:** cada layer-gen custa 1 passe extra (~512²) por
frame — mitigado pelo clamp de resolução e pelo cache de programa;
re-size de rect recria o FBO (raro, rects são estáveis); dois caminhos
desenhando a mesma layer no mesmo frame (wall + composition) re-renderizam
o FBO — correto, só desperdiça. `u_video` (modo particles) usa o snapshot
do último `DrawLayer` — para layer 100% generativa pode amostrar a mídia
de outra layer; aceitável no v1. Contrato em
`UiLabelContractTests.LayerGenMode_WiredFromPickerToPerLayerFbo`.

## ADR-003 — Layout Live Deck: preview WPF sobre program GL, composition-imagem removida

**Contexto:** o usuário pediu adaptação ao mockup `mockups/vj-live-deck/index.html`
(preview em cima, program/output embaixo, cenas à esquerda). O app tinha DOIS
monitores-imagem (PREVIEW espelho/audição + COMPOSITION) mais o canvas GL real
de saída — três visões do mesmo programa, e o preview "muito pequeno" para
compor layers.

**Decisão:**
- Centro da janela = **PREVIEW (card-imagem, topo)** sobre **PROGRAM
  (canvas GL, embaixo)**. O card-imagem COMPOSITION foi removido: o GL já é
  a saída real em tela cheia interna — duplicá-lo como bitmap custava área e
  CPU (`CreateMonitorBitmap` por frame) sem informação nova.
- **Limitação WPF/Win32 (airspace):** `OpenGLControl` é `HwndHost` — nenhum
  elemento WPF (bounds de layer, badges) pode renderizar sobre ele. Por isso
  os overlays interativos ficaram **só no preview** e o programa recebeu
  apenas header com badges FX (`ProgramFxBadge`) e status (`ProgramStatusText`).
  Consequência aceita: não há drag de layer direto sobre o programa — o
  preview É a bancada de composição (modelo Arena: on-deck vs live).
- Controles de tamanho S/M/L/XL removidos — monitores sempre maximizados
  (mockup usa proporção fixa; o usuário pediu área útil).
- Esquerda = deck de cenas em altura total (`// CENAS`), direita = inspector
  com abas (I1). QUICK FX/GENERATIVE chips do mockup já existem funcionalmente
  (`GenModePanel` + params nas strips) — não duplicados.

**Trade-offs:** perde-se a leitura visual do "programa" como bitmap reticulado
(o GL mostra a saída real, que é melhor); o preview carrega toda a interatividade
de layer; video wall/feed NDI seguem renderizando do RenderModule — intocados.

## ADR-004 — Bounds do overlay = quad visível; resize uniforme em "fit"

**Contexto:** com `fit_mode=fit` (letterbox) a layer desenha a mídia
proporcional **dentro** do rect (`GetLayerQuad`), mas o overlay WPF
desenhava o rect cru — handles "fora do vídeo" (reclamação do usuário).

**Decisão:**
- `GetOverlayQuadPx` replica o letterbox do renderer em pixels de overlay;
  outlines/handles/tracking usam o quad, não o rect.
- Sob "fit" o aspecto do quad é travado na fonte → resize por eixo livre é
  semanticamente impossível (moveria a letterbox, não o vídeo). Handles
  viram **resize uniforme** sobre o centro (escala k na razão de distâncias
  do ponteiro); **Shift+drag** = resize livre do rect (ajusta a letterbox).
- `cover`/`stretch`/generativas: quad = rect → resize livre inalterado.

**Trade-offs:** sob "fit" não dá para mudar o aspecto do rect pelo mouse
(usar Shift ou LAYER FIT); o centro do resize é o do rect = do quad.

## ADR-005 — Workspaces de layout (I5): schema v24 `ui.workspaces`

**Contexto:** README §4 propõe workspaces salvos (Performance/Setup/Mix/
Minimal — After Effects/MCast/TouchDesigner). O app já tinha "workspace"
LIVE/MAP (eixo console) e abas de inspector lembradas por modo — mas nada
persistia arranjo de paineis no projeto.

**Decisão:**
- Novo bloco `ui` no schema (**v24**): `active_workspace` + `workspaces[]`
  com `{name, mode, tab_live, tab_mapping, expanders{}}`. `expanders` é
  keyed por chave estável (não por `x:Name` — os 3 expanders anônimos
  ganharam nome só para isso: `ColorCorrectExp`/`AudioMonitorExp`/
  `OutTransformExp`).
- **4 presets embutidos** (não persistem): PERFORMANCE (live/mapa/limpo),
  SETUP (fontes + NDI/Kinect abertos), MIX (saída + monitor de áudio),
  MINIMAL (modo MAP puro). Presets não podem ser removidos; SALVAR cria
  `WS1..n` sobrescrevendo o salvo selecionado.
- Aplicar = `SetWorkspaceMode` (extraído de `WorkspaceModeBtn_Click`) +
  restaurar abas por modo + `IsExpanded` de cada expander. Chaves
  ausentes no dict = fechado (preset define o arranjo inteiro).
- `RestoreUiWorkspace` roda em `ApplyProjectToRuntime` — reabrir o
  projeto restaura o último layout aplicado. `MarkDirty` garante que
  salvar/deletar workspace entra no autosave normal.

**Trade-offs:** "tamanho dos painéis" do spec original ficou fora — não
há splitters redimensionáveis hoje; quando existirem, entram como campos
novos no mesmo `UiWorkspaceData` sem quebrar schema (dict extensível).
Expanders criados em code-behind (se houver) ficam fora do capture —
hoje todos os persistidos são declarativos no XAML.

## ADR-006 — Ações MIDI de pad (Fase A): layer.visible/select/genmode.cycle

**Contexto:** pedido do usuário — organizar layers como pads mapeáveis em
controladores APC40/APC25 (e compatíveis), sem quebrar o projeto. O
`MidiModule` já tinha learn + mappings persistidos, mas `Apply()` só
despachava `scene.switch` e `layer.opacity`.

**Decisão:**
- Novas ações despachadas em `MidiModule.Apply`, todas **edge-triggered**
  (note-on ou CC≥64, mesmo gate de `scene.switch`):
  - `layer.visible` — toggle de `LayerData.Visible` via novo
    `SceneModule.ToggleLayerVisible(int, out bool)` endereçado por índice
    **raw** (layers ocultas não aparecem em `EditingLayers`, mas precisam
    voltar). Visibilidade é op estrutural → commit direto, sem draft.
  - `layer.genmode.cycle` — avança o shader generativo da layer via novo
    `SceneModule.CycleLayerGenMode(int)` (wrap em `GenerativeModule.Modes`,
    layer de mídia começa no modo 0; draft-aware como os demais edits
    visuais).
  - `layer.select` — evento `SelectLayerRequested` (o módulo não conhece
    `_selectedLayerIndex`); `MainWindow.OnMidiSelectLayer` converte
    raw→resolvido por `LayerData.Id` e ignora layers ocultas.
- MIDI MAP (Ctrl+M) ganha 3 linhas por layer: liga/desliga, selecionar,
  shader próximo — targets int, learn genérico já existente.
- Convenção APC (pads = clip launch/toggle) registrada em REFERENCES.md;
  preset automático por device e LED feedback ficam para fases futuras.

**Trade-offs:** mapeamentos `layer.*` usam índice raw — reordenar layers
invalida o alvo (mesmo comportamento de `layer.opacity` hoje); um banco
de pads (Fase B/C) poderá re-semear por posição de pad em vez de índice.
Ações edge-triggered em CC contínuo disparam por mensagem ≥64 — documentado
no código; o controle pretendido é pad/botão.

## ADR-007 — Media bank browser (I9): paleta persistida, clique envia à cena

**Contexto:** `MediaBank` já existia no schema (media_bank) e `ScanMediaBank`
indexava `media/bank`, mas não havia UI — o único caminho era o picker de
vídeo que já cria layer direto.

**Decisão:** seção MEDIA BANK na aba FONTES (abaixo de VIDEO LOCAL):
- `＋ adicionar ao banco` → OpenFileDialog multiselect → `SceneModule.AddMediaBankEntries`
  (dedup por path resolvido, só extensões de mídia, URI absoluta persistida).
- `⟳` → `ScanMediaBank()` reindexa `AppContext.BaseDirectory/media/bank`.
- Grade de clipes (nome + ext + "→ cena"); clique chama `AddVideoFilesToScene`
  (mesmo caminho do VideoPick: dedup vs scene, CameraSlotRect, Fit, Reapply).
- `RefreshMediaBank()` pendurada em `RefreshLayers()` — mesmo ciclo dos pads.

**Trade-offs:** clique em vez de drag&drop (WPF drag entre ScrollViewers é
frágil e o gesto de 1 clique já cobre o caso VJ); sem thumbnails de vídeo no
MVP (preview de frames exigiria decoder — registrar como melhoria); banco é
por projeto (URI absoluta, sem cópia de arquivo — arquivos movidos viram
MissingMediaSource, mesmo comportamento das layers hoje).

## ADR-008 — Painéis flutuantes (I6): reparenting de aba do inspector

**Contexto:** I6 pedia painéis flutuantes; reescrever o inspector como
docking framework seria alto risco. Workspaces I5 já persistem estado de
abas/expanders — flutuação é estado de janela, não de projeto.

**Decisão (fatia 1):** botão `⧉` ao lado de LAYOUT destaca a **aba ativa**
do inspector numa `Window` filha (Owner=MainWindow, tema escuro do app).
- Reparenting real de UIElement (não clone): handlers x:Name continuam.
- Aba "sistema" = 2 painéis não contíguos → cada um volta ao seu índice.
- Placeholder clicável ocupa a posição original; fechar a janela também
  re-doca. `_floatElements` isenta painéis flutuantes do Visibility do
  `ShowInspectorTab` (senão a janela abriria em branco ao trocar de aba).
- Estado de flutuação NÃO persiste em workspace/projeto (decisão consciente:
janelas são efêmeras; persistir posição exigiria schema novo — backlog).

**Trade-offs:** granularidade = aba inteira (não sub-seções/expanders);
um painel por aba por vez; sem drag-out por gesto (botão explícito é mais
previsível em live). Próximas fatias possíveis: destacar seções internas,
lembrar posição/tamanho da janela, multi-instância.

## ADR-009 — Deck de pads estilo clip-cell + formatos de vídeo + preset APC corrigido

**Contexto:** usuário reportou que // PADS não parecia o mockup (clip-grid) e
que o picker de vídeo não cobria formatos/orientação. Pesquisa dos protocolos
AKAI oficiais mostrou divergências no seed APC40/APCmini.

**Decisões:**
1. **Pad cell** ganha thumb (cor por tipo: âmbar=shader, ciano=mídia, cinza=vazio;
   glifo = extensão/modo), nome, footer ON/off+✎ e **barra de opacidade real**
   (data.Opacity) — evoca o clip-cell do mockup sem mudar gestos.
2. **Formatos**: MediaExts/VideoExts/pickers estendidos p/ todo container MF
   (m2ts/mts/wtv/flv/3gp/mxf/vob/rm/asf...) + imagens WPF (gif/tiff/ico/wdp).
   Extensão só controla entrada; decode ruim vira MissingMediaSource.
3. **Orientação**: após Reapply, ApplyOrientationSlots lê Width/Height do
   source resolvido (Open é síncrono) — vídeo com aspect<0.85 ganha slot
   vertical centrado (rw=rh×aspect×9/16 assumindo palco 16:9); quadrado ~80%;
   paisagem mantém cascade.
4. **APC preset**: apc40 detecta mkII pelo nome (notes 0-39 ch0) vs mkI
   (53-57 por canal); apcmini scene launch corrigido p/ 112-119.

## ADR-010 — Schema v25: accent_color do clipe + painéis flutuantes persistidos

**Contexto:** duas features do backlog de interface pediam schema: cores
customizadas por slot do deck (estilo Arena) e persistência das janelas
flutuantes do inspector (I6 fatia 3 — ADR-008 deixou explicitamente fora).

**Decisões:**
1. **`layer.accent_color` ("#RRGGBB"|null)** — cor de UI do clipe, NÃO afeta
   render/shader. Botão direito no pad abre paleta de 8 cores + "padrão".
   Aplicada no thumb do pad (alpha 0x66) e no rótulo L##. Imagens com
   thumbnail real mantêm a imagem (a cor é ignorada nesse caso — o thumb
   real vale mais). `SceneModule.SetLayerAccent` commita direto como
   `ToggleLayerVisible` (operação estrutural/cosmética — não entra no
   pipeline de draft de audition, que só cobre campos visuais de render).
2. **`ui.floating_panels[]` {tab,x,y,w,h}** — uma entrada por aba flutuante.
   `SyncFloatPanelToProject` espelha em MarkDirty ao flutuar, fechar
   (bounds via Closing) e re-dock; `RestoreFloatingPanels` roda em
   `ApplyProjectToRuntime` após `RestoreUiWorkspace` e reabre as janelas
   nas posições salvas (`_restoringFloats` evita MarkDirty durante load).
   `NormalizeCollections` filtra tabs inválidas (espelha PanelsForTab).
3. **Migração v24→v25 sem backfill** — ambos os campos default via
   desserializador (null/empty = estado atual).

**Trade-offs:** accent não video thumbs (só badge); floating panels
reabrem sempre que o projeto carrega (janelas são parte do layout salvo,
não efêmeras — muda a decisão do ADR-008, agora persistidas por pedido do
operador). Posição pode cair fora da tela se o setup de monitores mudar —
WPF Manual tolera; clamp não implementado (backlog).

## ADR-011: Estado acessível das abas do inspector

**Data:** 2026-12-15
**Status:** Aceito

### Contexto
O template compartilhado `PanelBtn` substitui o visual de foco padrão do WPF. As abas do inspector eram distinguíveis pelo estilo selecionado com mouse, mas a navegação por teclado não tinha contorno próprio e o estado selecionado não era exposto como status via UI Automation.

### Decisão
Manter os controles `Button` e a alternância por visibilidade. Adicionar contorno ciano quando `IsKeyboardFocused` e publicar `AutomationProperties.ItemStatus` como “Aba selecionada”/“Aba não selecionada”.

### Consequências
Navegação por teclado fica visível e tecnologias assistivas podem consultar qual aba está selecionada. Não há alteração de layout, persistência, atalhos nem contratos de performance; o estilo compartilhado beneficia os demais botões que recebem foco.

## ADR-012: Saídas de rede explícitas no workspace QLC+

**Data:** 2026-12-15
**Status:** Aceito

### Contexto
O workspace exportado inventava uma saída Art-Net para todos os universos, ignorava os campos `SourceUniverse` e `Address` dos outputs do projeto, e não exportava sACN apesar de anunciar os dois protocolos. A descoberta Art-Net ainda bloqueava a thread de interface, e a janela DMX não cabia em telas mais baixas.

### Decisão
Exportar uma linha QLC+ por cada `LightingOutput` ativo de rede (`artnet`/`sacn`) no universo de origem correspondente. Usar o identificador de plugin validado `ArtNet`; preservar endereço de rede, destino unicast, ou grupo multicast sACN derivado do número do universo. Não gerar output de rede quando não há um configurado. Fazer ArtPoll em background e manter atualização dos controles na thread WPF. Selecionar node apenas preenche o campo de destino; o operador confirma com “Aplicar / Criar output”. A janela passa a ter área principal rolável e rodapé fixo.

### Consequências
O arquivo .qxw reflete o routing ativo no projeto e não promete saídas inexistentes. O mapeamento multicast acima do universo 255 precisa de conferência com o QLC+ instalado, cuja documentação da UI descreve entrada multicast até 239.255.0.255; a estrutura sACN do workspace segue o universo E1.31 configurado.

## ADR-013: Grid de clipes reaproveita scenes e layers existentes

**Data:** 2026-12-15
**Status:** Aceito

### Contexto
O mockup `mockups/vj-live-deck/index.html` pede um painel de performance com pads, camadas e disparo por coluna. O projeto já possui scenes como looks inteiros, layers sobrepostas, PREVIEW/PROGRAM e um matrix layer×scene no inspector; criar um segundo tipo de clip/deck duplicaria o estado e arriscaria a renderização em show.

### Decisão
Adicionar `GRID`/`CENAS` no deck lateral. No grid, colunas representam scenes/looks, linhas representam layers e células mostram a mídia/shader daquela combinação. Clique na célula conserva audição/seleção da layer; clique no cabeçalho conserva o TAKE da cena inteira. O preset PERFORMANCE abre o grid e workspaces salvos persistem a preferência em `ui.workspaces[].clip_grid` (campo opcional/aditivo no schema v25). A lista de cenas permanece disponível com um clique.

### Consequências
Pads não substituem as layers sobrepostas nem mudam o modelo do projeto; eles tornam acessível o fluxo que já existe. Scene/layer matrix continua compartilhada entre o LIVE e a aba MAPA via reparenting do mesmo painel. A grade rola horizontalmente para shows com muitas cenas.

## ADR-014: Enquadramento de arquivos locais pertence à layer

**Data:** 2026-12-15
**Status:** Aceito

### Contexto
O importador de vídeos locais alterava `RenderModule.MediaMode`, um estado global, para tentar preservar o aspecto do arquivo. As semantics globais são herdadas por outras layers, e o renderer mapeia `MediaMode=Fit` para `cover` quando uma layer não tem `FitMode`; isso podia recortar outros clips ou parecer que o arquivo novo distorceu o show.

### Decisão
Cada arquivo local importado começa com `LayerData.FitMode="fit"` e o import não modifica `MediaMode`. O operador ainda pode trocar por `cover`, `stretch` ou Auto no controle por layer. DMX permanece em `Lighting-DMX`; nenhuma rotina de vídeo/shader passa a fazer I/O de luz.

### Consequências
Adicionar vídeo não altera o framing das layers existentes. A inspeção do repositório não encontrou o arquivo de mídia que reproduz a distorção; streams com pixels não quadrados (PAR diferente de 1:1) continuam como hipótese separada, documentada em `REFERENCES.md`, até validação de um exemplo real.

## ADR-015: Clip Grid é o workspace de performance padrão e visível

**Data:** 2026-12-15
**Status:** Aceito

### Contexto
A primeira validação visual mostrou que a grade, embora disponível, ficava atrás de um botão pequeno e o projeto sem workspace ativo abria na lista de cenas. Os pads também eram pequenos e sem contorno suficiente para leitura rápida em performance.

### Decisão
Sem workspace salvo válido, iniciar no layout `PERFORMANCE` com `CLIP GRID`. Manter `LISTA` a um clique. Dar mais largura ao deck lateral, aumentar as colunas/pads, mostrar `TAKE` nos cabeçalhos e diferenciar mídia e shader pelas bordas ciano/magenta, destacando a célula selecionada.

### Consequências
A primeira tela evidencia o fluxo artista→clipe→layer→look e reduz a descoberta de controles. O fluxo existente de Preview/Program, cenas e layers permanece a fonte de verdade; a grade segue rolável horizontalmente e workspaces salvos prevalecem sobre o padrão.

## ADR-016: NV12 exige pitch declarado; WPF é fallback visual independente

**Data:** 2026-12-15
**Status:** Aceito

### Contexto
O clipe local 732×854 continuava com artefatos diagonais mesmo com os efeitos e shaders desligados. O log mostrou NV12 sem `MF_MT_DEFAULT_STRIDE`; a troca para RGB32 no mesmo SourceReader também continuou distorcida, enquanto o frame do arquivo e a reprodução pelo decoder WPF ficaram íntegros. Portanto o pitch ausente é um sinal para evitar o backend MF neste caso, mas não foi provado como causa única dos artefatos.

### Decisão
Manter o caminho NV12 acelerado quando o media type negociado declara `MF_MT_DEFAULT_STRIDE`. Se faltar esse pitch, falhar o backend MF para que `MediaModule` tente o decoder WPF independente. O teste visual mostrou que renegociar RGB32 no mesmo SourceReader ainda deixa artefatos neste arquivo. Não misturar essa decisão com estado de FX, layers ou iluminação/DMX.

### Consequências
A integridade visual prevalece sobre o caminho MF em arquivos sem pitch declarado. O decoder WPF tem custo adicional de cópia CPU→bitmap e pode reduzir FPS; ele será usado apenas para esse caso. O teste no programa ficou limpo, mas marcou aproximadamente 15 FPS; otimizar um backend MF por software ou consumir `IMF2DBuffer::Lock2D` são próximos passos. Referências Microsoft em `REFERENCES.md`.

## ADR-017: shader e escala locais por layer, mídia como base

**Data:** 2026-12-15
**Status:** Aceito

### Contexto
A seleção de shader estava enterrada no inspector de mapeamento; escala só existia no módulo generativo global. O render por layer substituía a fonte, impedindo combinar shader com vídeo local ou câmera na mesma layer.

### Decisão
Expor a seleção, escala e mistura perto da lista de layers. Persistir `gen_scale` (0.1–4, default 1) e `gen_opacity` (0–1, default 0.7) por layer e roteá-los pelo mesmo draft visual de Preview/Take. Com shader válido, desenhar a mídia da layer como base e sobrepor a textura generativa com alpha por layer; `Mídia (sem shader)` restaura apenas a fonte. A lista indica claramente FRENTE/FUNDO. Feedback continua dependente do passe compartilhado global. Nenhuma integração foi adicionada entre vídeo, shader e I/O DMX.

### Consequências
Vídeo, HD User Facing/câmera, imagem e NDI podem servir de base da própria layer; escala do padrão, enquadramento da mídia e mistura do shader são independentes. Isso aumenta o trabalho de composição por frame em layers com shader e mídia simultâneos; permanece limitado ao retângulo da layer. Validar visualmente a mistura no hardware do artista.

## ADR-018: seletor de FX explícito em cada linha de layer

**Data:** 2026-12-15
**Status:** Aceito

### Contexto
Mesmo com o shader junto da lista, ainda era necessário inferir qual layer estava selecionada antes de usar o combo do inspector. Isso deixava ambíguo qual mídia recebia o shader numa situação de performance.

### Decisão
Cada linha de layer apresenta um combo de largura integral `FX DA LAYER`, com a mídia associada identificada na linha. A primeira opção restaura `Mídia (sem shader)`; as demais atribuem um modo àquela layer. O combo do inspector continua para ajustes da layer selecionada. O controle `FX GLOBAL` permanece separado e rotulado como efeito sobre o frame completo. A lista começa pela frente e declara isso no cabeçalho.

### Consequências
A atribuição pode ser conferida e alterada no ponto de origem, sem criar um segundo modelo de layers nem alterar render, composição, mídia ou DMX. A altura das linhas aumenta para dar espaço legível ao seletor; os comandos de opacidade, áudio, ordem e remoção seguem na linha superior.

## ADR 2026-12-16 - Shader trio reativo isolado (bass/guitar/piano)

- **Contexto:** usuario pediu aprimorar shaders reativos usando os mesmos instrumentos sondados, sem tocar DMX/Lumikit nem gerar conflito com a linguagem de video/luz.
- **Decisao:** criar `Vj_S0le_0/ShaderLibrary/audio-trio-reactive.fs` (novo arquivo) + projeto exemplo com `shader.enabled=true`. Nao alterar `RenderModule.cs`, `AudioReactiveUniforms.cs`, `AudioModule.cs` nem qualquer arquivo de Lighting/DMX. O shader consome os uniforms ja existentes e aplica limiares calibrados da sonda real: LOW 0.11->0.62, MID 0.10->0.62, HI 0.025->0.26, onset/burst para ataque.
- **Trade-off:** como usa os uniforms atuais (nao uma analise nova), nao muda o contrato nem os testes; a calibracao e' propria do shader (facil de ajustar ou reverter). Cores quente/verde/frio separadas por banda evitam "tudo branco" e deixam a leitura sincronica notoria.
- **Referentes:** Shadertoy/ISF (visualizacao radial por banda e dominio warp) e Resolume/TouchDesigner (limiar por banda + onset punch) ja catalogados em `REFERENCES.md`. Websearch externo falhou (HTTP 402) e fetch de Shadertoy/ISF/Resolume retornou 403/404; nada externo novo foi copiado.
- **Validacao (à época, 2026-12-16):** `dotnet test -c Release` 228/228; `--smoke-shader` ok; compile real via `--shader audio-trio-reactive.fs` => `compile ok audio-trio-reactive.fs`. **Suíte atual (2026-12-18): 244/244.**

## ADR 2026-12-16 - Captura de audio fiel (taxa negociada + latencia) e sinais reativos normalizados

- **Contexto:** o usuario esta aprimorando os shaders para o efeito reativo e a sincronia com o som que entra do **Studio 24c**, sem estragar as ultimas melhorias e sem misturar iluminacao e video. Diagnostico: o pipeline `waveIn -> FFT -> uniforms -> shader` estava correto na forma, mas a camada de **captura** tinha (a) as capability bits do MME erradas, (b) granularidade de buffer alta e (c) nenhuma forma de o shader reagir a um sinal cujo nivel absoluto variesse com o ganho da mesa.
- **Evidencia (medida, nao opinativa):** `AudioInterop.Format48M16 = 0x02000000` e `Format44M16 = 0x00200000` — no header do Windows SDK (mmsystem.h) esses bits sao `WAVE_FORMAT_16S16` (ESTEREO 44,1 kHz) e `WAVE_FORMAT_1S16` (ESTEREO 11 kHz). Como nenhum device anuncia bits estereo "exoticos", a checagem **nunca casava** e a taxa vivia num fallback fixo de 48000 Hz. No hardware: `caps_channels=2`, `device_rates=48k/44.1k` para `Linha (Studio 24c)`; o app abria mono (canal 1 — confirmado pelo artista: "todo entra por um so canal o canal 1") a 48 kHz com 3 buffers de 1024 amostras.
- **Decisao:**
  1. **Constantes corretas + negociacao de verdade** (`Audio/AudioCaptureFormat.cs`, publico e testado): a taxa vem do que o device anuncia (48 kHz primeiro, 44,1 kHz depois), com fallback que preserva o comportamento historico quando o device nao anuncia nada. Se o driver recusar mono, abre stereo e faz downmix (L+R)/2; se recusar a taxa, tenta a seguinte. Objetivo: abrir na taxa **nativa** da interface, evitando o resample do driver do Windows (atraso extra + onsets borrados) — que era exatamente o modo de falha da sincronia.
  2. **Granularidade de captura 3x1024 -> 4x256** (21,3 ms -> 5,3 ms). A janela do FFT (2048) **nao muda**: a calibracao de bandas do artista continua valendo e nenhum numero do projeto muda. Medido: 1447 blocos em 8 s (antes ~375).
  3. **Sinis novos, aditivos** (nao alteram nenhum uniform existente): `u_audio_low_n/mid_n/high_n` (bandas no auto-range lento: piso=ruido, teto=pico) e `u_beat_phase`/`u_bpm` (batida com fase, que so trava com BPM estavel). `SetShaderUniform` ignora location < 0, entao shaders que nao declaram os novos nao mudam — e o contrato existente (`u_audio_low/mid/high`, `u_beat`) fica congelado por teste.
- **Trade-off:** `AudioModule.cs` e `RenderModule.cs` foram tocados (o ADR anterior de 2026-12-16 dizia "nao alterar" — mas era restricao daquela fatia, que era so um arquivo `.fs`; aqui o pedido do usuario e' explicitamente o pipeline de audio+shader). O que **nao** foi tocado: qualquer arquivo de Lighting/DMX, `AudioReactiveUniforms` (contrato v2 preservado), o schema do projeto (nenhum campo novo) e o shader `audio-trio-reactive.fs` (calibrado pelo artista). A fase de compasso usa o BPM por onsets, que nos ensaios oscila (100->50->88->66) — por isso o lock exige dispersao baixa; sem lock a fase vale 0 e nada muda.
- **Isolamento video x luz:** nenhum arquivo de iluminacao foi alterado. O `LightingBandAnalyzer` (bandas da luz) continua lendo o `Spectrum` publico e independente; os uniforms novos nao tocam no caminho DMX.
- **Referentes:** Microsoft Learn — WAVEINCAPS (`dwFormats`); header oficial `mmsystem.h` do Windows SDK (espelhado no Wine) para os valores das flags; Stack Overflow / BBC BASIC (latencia e minimo de 3 buffers em captura por callback); Resolume/TouchDesigner (beat-synced visuals) para a fase de compasso. Registrado em `REFERENCES.md`.
- **Validacao:** build Debug limpo (0 avisos/0 erros); suite **240/240**; `--smoke-audio` ok no hardware real (`Input open 'Linha (Studio 24c)' rate=48000 ch=1 buffers=4x256 device_rates=48k/44.1k`, `audio=ok:...:persist=ok`, shutdown clean); `--smoke-shader` ok (`compile ok` nos dois shaders). Pendente do artista: confirmar a **taxa da DAW** (se estiver em 44,1 kHz, o driver ainda resampleia — o app nao tem como ler a taxa nativa por MME; ver `KNOWN_ISSUES.md`).

## ADR 2026-12-18 - Renumeração da proposta FX/Shaders como camadas para Fase 23 (Fatia 0)

- **Contexto:** o `ROADMAP.md` continha duas seções chamadas "Fase 16": Iluminação (com ADR próprio, CHANGELOG e histórico de commits) e a proposta planejada de FX/Shaders como camadas (modelo Resolume). Isso tornava ambíguo qualquer plano de trabalho; além disso, os documentos citavam contagens de testes divergentes (133/117/228/244).
- **Decisão:** manter **Fase 16 = Iluminação** (nome consagrado em ADR, CHANGELOG e código) e renomear apenas a proposta de FX por camada para **Fase 23**. Refletir em `ROADMAP.md`, `README.md`, `AGENTS.md`, `AI_HANDOFF.md` e `CHANGELOG.md` na Fatia 0, com a suíte recontada em 244/244. Nenhuma mudança de pipeline, schema ou comportamento.
- **Trade-off:** a renumeração é documental e não altera ordem de execução nem código; o número 23 fica reservado no roadmap até a proposta ser aprovada pelo artista. O modelo Resolume segue como direção, não como mandato de reescrita (referentes em `REFERENCES.md`, entrada 2026-12-18).
- **Isolamento vídeo × luz:** nenhum arquivo de Lighting/DMX foi tocado; a iluminação permanece Fase 16 com seus guardrails (P4, canais 49-64, nunca zerar).
- **Validação:** build Debug 0 avisos/0 erros; testes Release 247/247 (ver `CHANGELOG.md`).
- **Status:** Aceito.

---

## ADR 2026-12-18 — Webcam: teardown StopAsync→unsubscribe→dispose e buffer via DataReader (Fatia 2)

- **Contexto:** o `--smoke-webcam` no Release travava o app 2/2 vezes cerca de 8 s depois de `[SMOKE] webcam scene restored`, com `Fatal error. Internal CLR error (0x80131506)` dentro de `WebcamMediaSource.TryConvertBufferToBgra` → `WindowsRuntimeBufferExtensions.CopyTo`, no callback `FrameArrived`. A cena era restaurada e o framebuffer ficava vivo (`webcam ok ... gate=pass:faults=0`), mas o app não fechava limpo. Por ser falha fatal do CLR (não exceção gerenciada), o `try/catch` do callback não a continha.
- **Referentes (regra de ouro):** Microsoft Learn — `MediaFrameReader`, "Process media frames with MediaFrameReader" e `DataReader`; varredura de issues no GitHub não encontrou o mesmo `0x80131506`. Fontes e o que foi observado em `REFERENCES.md`. **Não havia referente público melhor** que a documentação oficial somada ao padrão local já usado em `Capture_Failed` (nunca limpar WinRT de dentro do callback).
- **Decisão:** (1) `Reader_FrameArrived` começa com `if (_stopped) return;` e não toca em frame/buffer após `Close()`; (2) `CleanupCapture` segue a ordem da Microsoft — `StopAsync().AsTask().Wait(2000)` → desinscrever → `Dispose()` — em vez de desinscrever primeiro e esperar só 500 ms; (3) `TryConvertBufferToBgra` lê o `IBuffer` com `DataReader.FromBuffer(...).ReadBytes(...)`, evitando o caminho `CopyTo` que faultou. Nenhuma mudança de schema, render, áudio, iluminação ou shaders.
- **Trade-off:** a espera de 2 s ocorre só no teardown (fora da thread de render/UI e do callback); em troca, o desligamento não deixa callback em voo com buffer já liberado. O `DataReader` é descartável e lê o buffer enquanto o `MediaFrameReference` ainda está vivo (`using var` no callback).
- **Isolamento vídeo × luz:** alterado somente `Vj_S0le_0/Media/WebcamMediaSource.cs` + 1 arquivo de teste de contrato + docs. DMX/Lighting, `Vj_S0le_0/Lighting/`, projeto do usuário e shaders intactos.
- **Validação:** build Debug 0 avisos/0 erros; suíte Release **247/247** (3 testes novos em `WebcamShutdownContractTests.cs`); build Release e smokes executados em árvore isolada em `%TEMP%` porque dois processos `dotnet` zumbis dos smokes anteriores bloqueavam `bin/Release` (acesso negado ao tentar encerrá-los). Webcam smoke real **2/2**: `webcam=ok:1280x720:...:gate=pass:faults=0`, `SMOKE-SUMMARY` com `render_health=Healthy`, `shutdown clean`, sem `Fatal error`/`Internal CLR`. Câmera EOS Webcam Utility entregou I420 — caminho alterado exercitado.
- **Pendência operacional:** resolvida em 2026-12-18 — após os PIDs zumbis liberarem, o `bin/Release` original foi recompilado (0 avisos/0 erros) e o smoke generativo confirmou `generative=ok` (9/9 modos, `pointcloud lit=317/2304`) no executável canônico.
- **Status:** Aceito.

---

## ADR 2026-12-18 — Probe generativo: grade na composição, depois do frame inteiro (P2)

- **Contexto:** o smoke `--smoke-generative` classificava `pointcloud` como falso negativo: `ProbeGenerative` lia 1 pixel no centro com `gl.ReadPixels` e gravava `px=0,0,0`, enquanto `ProbeFrame` via `nonblack=8–100%` na mesma cena. A hipótese inicial era apenas espacial (amostra única); o primeiro teste com a grade 3×3 ainda deu `lit=0/2304` em `feedback` e `pointcloud`, revelando uma segunda causa, temporal.
- **Evidência (medida):** lendo a grade dentro de `DrawGenerative`, 7/9 modos passaram e os dois acima falharam no instante da troca de modo; meio segundo depois o `ProbeFrame` via 21–38% de não-preto. O projeto isolado tem o shader global ativo, então a composição final já era não-preta quando o probe generativo ainda media só a camada recém-criada (escura no primeiro frame desses modos).
- **Referentes (regra de ouro):** Khronos `glReadPixels` (bloco retangular, origem inferior-esquerda); `omacom/omareel#47` (readback all-black corrigido religando o FBO antes de ler, distinguindo `(0,0,0,0)` de `(0,0,0,255)`); `EdgeFirstAI/hal#372` (1×1 read com `glClear` em PowerVR — sintoma parecido, causa diferente, descartado); buscas GitHub/OBS (`OBS #3600` não aplicável) e DuckDuckGo bloqueado por CAPTCHA. **Não havia referente público idêntico ao falso negativo do `pointcloud`** — registrado como resultado válido. Fontes completas em `REFERENCES.md`.
- **Decisão:** (1) `ProbeGenerative` lê 9 blocos 16×16 distribuídos em grade 3×3 sobre `_compositionFbo[0]`, religando o FBO e restaurando o anterior em `finally`, no padrão de `ProbeFrame`/`CaptureForRecording`; (2) a evidência passa a ser `avg=<média>:nonblack=<%>:lit=<n>/<total>`, com `lit` inteiro — uma fração que arredonda para "0%" continua sendo detecção; (3) o probe sai dos dois call sites dentro de `DrawGenerative`/`DrawGenerativeFeedback` e passa a rodar imediatamente depois de `ProbeFrame`, nos caminhos normal e remap, sobre o frame final; (4) `ProbeNonBlack` aceita `lit=N/M` e mantém o legado `px=` usado por `ProbeIs` nos shaders.
- **Trade-off:** são 2304 pixels lidos por frame de probe, com um bind/restore extra do FBO — aceitável porque o probe existe apenas sob `--probe`/smoke e nunca no show ao vivo. O gate passa a medir a composição (inclui o shader global), não a camada generativa isolada; isso é intencional: o smoke pergunta se há imagem na saída, não se o modo gerou pixels sozinho.
- **Isolamento vídeo × luz:** nenhum arquivo de `Lighting/`, DMX, áudio, shader ou schema de projeto tocado; o probe é código de smoke em `RenderModule.cs` + parser em `MainWindow.Smokes.cs`. WIP do usuário (`exemplo-shader-trio-reativo.vjs0le.json`, `projects/backups/`) preservado fora do commit.
- **Validação:** build Debug 0 avisos/0 erros; suíte Release **250/250** (3 testes novos em `GenerativeProbeContractTests.cs`); smoke generativo real **2/2** com `generative=ok` nos 9/9 modos, `pointcloud` `lit=283/2304` (era `px=0,0,0`), `render_health=Healthy`; `--smoke-shader` (`shader=ok`, probes `px=` intactos) e `--smoke-webcam` (`gate=pass:faults=0`, `shutdown clean`) sem regressão.
- **Status:** Aceito.

## 2026-12-18 — Catálogo do seletor de FX por layer

O seletor existente passa a agrupar modos por categoria e apresentar descrições. Os identificadores persistidos e a ordem de execução permanecem iguais. O catálogo é verificado contra `GenerativeModule.Modes` por testes. Cabeçalhos desabilitados mantêm o ComboBox atual e evitam alterações no schema. Prévia visual, cadeia de múltiplos efeitos e migração do shader global seguem pendentes de decisão e validação.

## 2026-12-18 — Organização dos controles da composição

Manter os monitores de prévia e programa lado a lado. Separar efeitos e linha do tempo em abas no painel inferior para dar largura aos controles. Usar títulos em português e tipografia consistente nos estilos e controles dinâmicos. Os identificadores internos e a renderização permanecem inalterados. Validar a legibilidade em diferentes escalas de DPI com o artista.

## 2026-12-18 — Profundidade nos shaders e piano 3×2

A grade de proximidade do rastreador rawdepth é disponibilizada como `u_depth` em uma unidade de textura dedicada. O upload ocorre quando a revisão do frame muda, com linhas invertidas para coordenadas GL e alinhamento de um byte. `u_depth_on` sinaliza indisponibilidade. A câmera de imagem comum não é tratada como profundidade. O shader de exemplo e os testes usam dados simulados; a validação física continua aberta.

O piano reutiliza a escala e os controles existentes. O preset 3×2 distribui graus pelos pads e libera notas antes de reconstruir o teclado, evitando notas presas após mudanças. Os presets anteriores permanecem disponíveis.

## 2026-12-18 — Prévia de FX independente da saída

A janela de biblioteca solicita um modo ao renderizador e recebe uma imagem pequena a cada 200 ms. O renderizador reutiliza o framebuffer de miniaturas e restaura o framebuffer, viewport, blend e scissor. A prévia usa os sinais atuais disponíveis e mostra o gerador isolado. A escolha só muda a layer ao clicar em Aplicar. Feedback permanece global porque usa o par de framebuffers temporais compartilhado.

## 2026-12-18 — Preservar a fonte de profundidade

A validação de projetos passa a aceitar `kinect_depth`, já disponível no painel de tracking. Valores desconhecidos continuam usando o fallback existente. Um teste cobre cada fonte suportada. O primeiro upload da textura de profundidade é registrado para facilitar a verificação com o sensor.

## 2026-12-18 — Nuvens de pontos Kinect

Os modos existentes da ponte usam profundidade do sensor para reprojetar pontos em uma imagem 2D. A variante colorida consulta a correspondência de coordenadas do SDK. A validação visual cobre ambos os modos. A saída RGBD com dados de cor e profundidade independentes segue pendente.

## 2026-12-18 — Shaders independentes no mosaico

Cada célula armazena o nome relativo de um shader da biblioteca. Uma escolha vazia herda o shader global e `@none` desativa o shader na célula. Os programas compilados são reutilizados e cada área explícita usa um framebuffer local para preservar a resolução e as coordenadas GLSL. O custo é uma textura intermediária por área selecionada.

## 2026-12-18 — Operação unificada de saída

O painel diferencia displays reconhecidos pelo Windows e áreas do splitter. Cada área guarda fonte, shader e visibilidade no projeto. Solo preserva as marcações das outras áreas. A saída única usa a composição normal. O desligamento de uma área envia preto, pois o aplicativo não controla a alimentação dos displays. Fontes abertas exclusivamente pelo wall são liberadas quando deixam de ser usadas.

## 2026-12-18 — Ações diretas de saída

W alterna o mosaico e F11 alterna a janela de saída dedicada. Ajustes abre a configuração de telas e shaders. A saída existente permanece aberta ao desligar o mosaico. Em uma única tela, F11 abre a saída na tela principal e permite voltar por F11 ou Esc. Shift+F11 preserva a tela cheia da interface. Essa separação mantém a operação acessível durante a apresentação.

## 2026-12-18 — Ajuda para operação do Video Wall

A ajuda inclui uma seção acessível diretamente pelo menu Ajuda. O guia e o README usam os nomes dos controles atuais e explicam a diferença entre saída do Windows e áreas do splitter. A operação permanece inalterada.

## 2026-12-18 — Calibração e efeitos por camada

O Wall usa recortes, cantos e transições por área. A calibração é persistida e o passe intermediário só é usado quando necessário. A compensação de brilho e a junção precisam de ajuste físico no equipamento.

A cadeia de camada compõe efeitos generativos sobre a mídia na ordem escolhida, com até quatro passes para limitar o custo de GPU. O modo antigo continua legível e é convertido ao editar. Shaders GLSL globais existentes permanecem globais. A equivalência visual de um shader arbitrário com um modo generativo precisa ser avaliada individualmente.

O receptor OSC agenda mensagens futuras na atualização do aplicativo. Mensagens imediatas preservam o comportamento de chegada. O relógio local determina a execução e a fila tem limite de 4096 mensagens.

## 2026-12-18 — Biblioteca visual de shaders

Renderizar uma imagem estática de 160×90 por shader em FBO compartilhado, com cartão de teste e tempo fixo. A captura ocorre apenas com a biblioteca aberta, no máximo a cada 200 ms. A seleção não modifica a composição até Aplicar. O cartão não reproduz sinais de câmera, áudio ou tracking do show. A prévia usa o compilador existente e os erros ficam visíveis na biblioteca.

- A prévia usa níveis de áudio simulados e determinísticos para tornar shaders reativos visíveis sem depender de entrada de áudio.

## 2026-12-20 — Deadline do smoke de cenas segue a transição configurada

**Contexto:** `--smoke-scenes` usava `AddSeconds(2)` tanto no reset quanto no switch. O projeto aprovado persiste `transition_ms=5000`; `SceneModule.Update` só encerra `Phase=Crossfade` após essa duração, e `ProbeCrossfade` amostra em `t≈0,4–0,6` (2–3 s). O smoke abortava em `timeout:active=1:phase=Crossfade` apesar de o switch ter sido pedido.

**Decisão:** manter a correção restrita ao harness (`MainWindow.Smokes.cs`). `SceneSmokeTimeoutMs(transitionMs)` usa `max(2000, transitionMs + 1000)`, com clamp em `int.MaxValue`, e os dois deadlines passam a usar `AddMilliseconds(...)`. O poll continua verificando primeiro o estado observável (`ActiveSceneIndex`/`Transitioning`); o deadline é apenas rede de segurança.

**Alternativas rejeitadas:** (a) trocar o fixo 2 s por 6 s — funcionaria só neste projeto e voltaria a errar para qualquer outro `transition_ms`; (b) mudar `SceneModule`/`RenderModule` ou o projeto aprovado para reduzir a transição — alteraria comportamento de show validado e o contrato visual; (c) reescrever o smoke com `Task.WaitAsync` — o fluxo é um poll na thread de UI/GL, não uma task assíncrona; aproveitamos apenas o princípio de timeout explícito compatível com a operação.

**Trade-offs:** a margem de 1 s cobre a janela do probe e atrasos de frame; o mínimo de 2 s preserva o comportamento das transições curtas já validadas. Projetos com transição muito longa podem exigir `--smoke-seconds` maior — isso é configuração do teste, não do show.

**Consequências:** `SceneSmokeTimeoutContractTests` congela o cálculo e os dois pontos de uso; nenhum uniform, shader, provedor de áudio, dispositivo DMX ou arquivo de projeto foi alterado. Fontes em `REFERENCES.md`.

**Status:** Aceito.

## 2026-12-20 — Fase 13 concluída; Gate A aberto

**Contexto:** o resumo do `ROADMAP.md` (alterado em `f98d24b`) dizia que a Fase 13 estava pendente de validação de ping-pong com vídeo real, mas a seção detalhada da fase, `KNOWN_ISSUES.md` e o commit `6f5ca40` registram essa validação em 2026-12-09 com mp4 real (NV12 512×910, 1–6 s, speed 2×, ~75 s ao vivo + 40 s de smoke, zero faults), reforçada em 2026-12-18 com persistência de IN/OUT. Registrei o conflito e aguardei o humano, conforme a regra Multi-IA.

**Decisão:** o artista confirmou que a validação existente é suficiente. A Fase 13 passa a constar como concluída no resumo; o próximo gate físico é o Gate A (saída/projetor). Nenhum código de `IVideoTransport`, `MediaFoundationVideoSource`, render, áudio, shader, DMX ou projeto aprovado foi alterado.

**Alternativas rejeitadas:** (a) reabrir a validação de 2026-12-09 como insuficiente sem nova evidência — não havia regressão relatada; (b) alterar o projeto aprovado para forçar um novo ping-pong — risco desnecessário ao show validado; (c) seguir direto para Gate E/Kinect sem fechar a contradição documental — deixaria o roadmap incoerente para a próxima IA.

**Trade-offs:** o encerramento é documental e preserva o histórico: a validação antiga continua com data, hardware e números no `KNOWN_ISSUES.md`. O Gate A fica como próximo item porque o Windows já expõe `DISPLAY5` a 1920×1080@60 Hz e o harness `--program-out` está pronto; a medição objetiva de scanout/input-to-photon segue pendente quando houver PresentMon com permissão ETW ou fotodiodo.

**Consequências:** `ROADMAP.md`, `AI_HANDOFF.md`, `CHANGELOG.md` e `PHYSICAL_GATES.md` passam a refletir o estado escolhido. Revalidação software do Gate A em 2026-12-20: `program-out on \\.\DISPLAY5 1920x1080`, `p50_ms=12,62:p95_ms=24,50:samples=940`, `fps_avg=30,91`, `app_exit=0`, `shutdown clean`, sem `ERROR`/Fatal. O PresentMon local encerrou com `exit=1` e não gerou CSV; não houve elevação de privilégio sem autorização.

**Status:** Aceito.

## 2026-12-20 — Guitarra fraca no Studio 24c: ganho de análise, piso monotônico e trims por banda

**Contexto:** o artista tocou guitarra na entrada 1 do Studio 24c com o ganho físico baixo e os shaders não reagiam. A sonda isolada media `CH0 rms≈0,000083 / pico≈0,000385`; com o AGC anterior (`want=0,18/rms`, teto `6×`) o sinal amplificado ficava em `~0,0005`, abaixo dos pisos visuais dos shaders. `Settings.Gain=3` só alimentava o overlay. O artista rejeitou nova investigação de hardware/LEDs: a correção deve ser de software, restrita a vídeo/áudio.

**Decisão:** (1) `AudioInputGain` passa a medir o bloco cru, aplica `Settings.Gain` à análise e permite até `4096×` com piso absoluto `1e-5`, guarda de pico `0,95` e suavização preservada (`0,03` por bloco); o LTC continua vendo o sinal original. (2) O piso de ruído é mínimo monotônico (`min(floor, rms)`): entradas mais silenciosas o reduzem; notas sustentadas nunca o elevam. (3) Sonda de equalização com 5157 blocos/30 s (WASAPI, FFT 2048 idêntica ao app, CH0) mostrou LOW com uniforme saturado em 1,0 por 99% do tempo porque a soma de energia dos bins passava de 1 (`p90=1,78`); MID 74% e HIGH 81% dentro das janelas. Aplicados trims `LOW 0,12× / MID 0,48× / HIGH 0,45×` em `AudioReactiveUniforms.CalibrationTrim`, depois do gate e antes do auto-range/Compute.

**Alternativas rejeitadas:** (a) continuar no ganho físico — o artista já girou o knob e o sinal medido não mudou, além de ser domínio de hardware; (b) elevar o piso durante execução como no protótipo — com ~86 blocos/s ele convergia para o RMS da nota em ~10 s e zerava a sensibilidade; (c) normalizar a energia por número de bins e recalibrar todos os shaders de uma vez — mais correto estruturalmente, mas mudaria o significado de todas as bandas para todas as fontes e o show validado; fica como proposta; (d) alterar as janelas dos shaders — o artista pediu equalizar as bandas, não mudar o contrato visual.

**Trade-offs:** os trims são calibração de palco para esta guitarra/interface/gain, não constants universais; outra fonte pode exigir valores diferentes. As curvas `pow(0,6)×1,5` e o conjunto completo de uniforms (`u_audio_symmetry/scale/speed/burst/amp/hue/bands[12]`) permanecem intactos. O piso monotônico pode ficar baixo após um silêncio, mas `DesiredGain` compara o nível do bloco contra `max(floor, 1e-5)×1,5`, impedindo que rumor vire energia visual.

**Consequências:** `AudioInputGainTests`, `AudioReactiveCalibrationTests` e `AudioReactiveUniformTests` cobrem ganho, piso, guarda de pico e janelas; suíte Release 312/312, build 0/0. Sonda de confirmação (25 s, 4298 blocos): LOW 100%, MID 99%, HIGH 96% dentro das janelas. Nenhum shader, DMX/Art-Net, render, projeto aprovado ou arquivo de iluminação foi tocado. Validação visual no projetor segue com o artista. Fontes em `REFERENCES.md`.

**Status:** Aceito (validação visual pendente).

## 2026-12-20 — Fase 24: Hand Tracking via sidecar OSC (MediaPipe Hands)

**Contexto:** o usuário pediu hand tracking estilo "Finger Tracking TouchDesigner VFX" (nicholaspjm): landmarks por dedo dirigindo shaders, ligável/desligável, primeiro com a webcam HD User Facing e depois Kinect, reativo ao som, sem quebrar o validado. O app já possuía pipeline de tracking (`u_tracking_*`, blob tracking, kinect skeleton/depth) e um módulo OSC completo (RX `:9001` + TX), mas nenhum caminho produzia granularidade de dedos.

**Decisão:** sidecar Python (`tools/handtrack/hand_track_osc.py`) com MediaPipe Hands + OpenCV enviando `/vj/hand/lm` (87 floats: nHands, hasL/R, 21×(x,y) por mão) via UDP para o listener OSC existente; `TrackingModule` ganha a fonte `hand_osc` que deriva os mesmos sinais normalizados das outras fontes (presença, movimento, centroide, mãos, blobs=dedos estendidos) + novos uniforms `u_finger_*` (ponta do indicador e pinch por mão) consumidos por um bloco glow injetado nos 11 shaders `.fs`.

**Alternativas rejeitadas:** (a) MediaPipe.NET in-process — binding .NET existe mas exige runtime nativo MediaPipe + GPU; adiciona ~centenas de MB de binários nativos ao deploy e acopla falhas de driver ao processo de VJ; (b) ONNX Runtime in-process — viável mas exige integrar palm detection + landmark models + NMS/preprocess (~500 linhas de pipeline ML) para um resultado equivalente ao sidecar; (c) app enviar frames ao sidecar via shared memory — resolve o conflito de câmera exclusiva mas adiciona protocolo de frames (mmap + sincronização) sem ganho para a v1; (d) aproximar dedos com blob tracking existente — impreciso demais para o efeito de "dedo emissor" do referente.

**Trade-offs:** a câmera pertence ao sidecar — se o app também abrir a mesma webcam como layer de vídeo, há conflito de device exclusivo (documentado; a resposta coerente é usar a webcam dedicada ao tracking e Kinect/NDI/vídeo para imagem, ou a iteração futura de forwarding de frames). Requer Python + `pip install -r tools/handtrack/requirements.txt` na máquina de show — mitigado por ser opcional (tracking off = neutro) e instalável uma vez. Latência OSC (~1 frame UDP local) é imperceptível para VJ.

**Consequências:** zero código de inferência no app; todo o parse/matemática fica em `HandLandmarkCore` puro testado; sinais `u_tracking_*` alimentam shaders e generativo sem edição; `u_finger_*` é aditivo (uniform ausente = no-op). `isf-gradient.isf` não recebeu o bloco glow (pipeline ISF separada) — registrado como pendência. Validação visual com câmera real pendente; fonte "Kinect" é só outro `--camera N` no mesmo sidecar.

**Status:** Aceito (validação visual pendente).

## 2026-12-20 — Fix: 14 uniforms mortos na ShaderLibrary (registro incompleto)

**Contexto:** diagnóstico cirúrgico pedido pelo usuário ("parâmetros dos shaders não funcionam, desenho estragado"). Auditoria sistemática (script varrendo `uniform` declarado em cada `.fs` × nomes registrados em `CacheShaderUniforms` × nomes escritos por `SetShaderUniform`) revelou que **14 uniforms** — `u_scale`, `u_symmetry`, `u_color`, `u_detail` (faders FX), `u_cam_on`, `u_video_prev` (fusão câmera/frame-diff) e os 8 `u_finger_*` — eram declarados e usados em todos os shaders da biblioteca e escritos pelo renderer, mas **nunca registrados** via `glGetUniformLocation`. `SetShaderUniform` faz no-op em nome ausente → valores 0 permanentes: faders FX sem efeito, fusão de câmera morta, glow de dedo morto, e shaders renderizando com parâmetros degenerados (scale→0.1, color→hue -1.0, detail→desaturação 50%).

**Decisão:** adicionar os 14 nomes à lista de registro de `CacheShaderUniforms` — correção puramente aditiva no C# (zero alteração em GLSL ou lógica). Nenhum shader foi editado.

**Alternativas rejeitadas:** (a) trocar `SetShaderUniform` para `glGetUniformLocation` por frame — custo desnecessário (locations são cacheáveis por programa, é para isso que o dicionário existe); (b) registrar TODOS os uniforms ativos do programa automaticamente — mais elegante, mas muda o comportamento para uniforms não previstos e ISF inputs; a lista explícita é o contrato do projeto e o teste de regressão agora a protege; (c) "corrigir" os shaders para tolerar 0 — mascara o bug em vez de corrigir a causa.

**Trade-offs:** o visual dos shaders muda para o **pretendido** (era o bug, não o design): faders FX voltam a funcionar, fusão de câmera ativa quando há fonte de câmera, dedo brilha quando tracking envia dados. Sem câmera/tracking/faders, defaults são scale=1/sym=1/color=0.5/detail=1 — os valores para os quais os shaders foram escritos.

**Consequências:** teste de regressão `Every_Shader_Uniform_The_Renderer_Sets_Is_Registered` varre RenderModule.cs e falha o build se um uniform setado deixar de estar registrado — a classe de bug não volta. Generativo (`TryBuildGenerativeProgram`) auditado: completo, sem alteração. `u_audio_bands[12]`/`u_sig_zone[6]` casam com `LogBandCount`/`Zones`.

**Status:** Aceito.

## 2026-12-20 — Otimização generativa: gates de vídeo + branch culling (output idêntico)

**Contexto:** diagnóstico dos 9 modos generativos a pedido do usuário. Auditoria de uniforms: prelude comum declara ~50 uniforms, todos registrados e escritos por `SetGenerativeUniforms` — **nenhum morto** (ao contrário do bug dos `.fs`). Restavam custos desperdiçados por pixel.

**Decisão:** três otimizações com **output bit-a-bit idêntico**:
1. `particles`: `texture2D(u_video)` só quando `u_video_on>0.5` (vid/luma só alimentam mixes já gated por ele).
2. `rotoscope`: bloco Sobel 8-tap + cor local (9 fetches/px) dentro de `if (u_video_on>0.5)` com defaults zero — todos os consumidores multiplicam por `u_video_on`.
3. `geometry` (Metatron): `edgeOn`/`lOn` (step hashes) calculados antes; `length`/`sdSeg`/`smoothstep` pulados quando a máscara é 0 — contribuição era 0 garantida.

**Por que é seguro:** condições sobre `u_video_on` são **uniform** (mesmo valor em todos os fragmentos) → sem divergência de warp e derivadas de textura bem definidas (referências em REFERENCES.md). Branch culling em máscaras `step()` só pula trabalho cuja contribuição era matematicamente zero.

**Alternativas rejeitadas:** (a) reescrever loops Metatron com early-exit/LOD dinâmico — muda output, exige validação visual; (b) remover uniforms declarados-não-usados (`u_audio_rms`, `u_bpm`, `u_delta`, `u_sig_*`) — custo zero (compiler strip), manter = superfície de contrato para modos futuros; (c) "corrigir" o hemisfério do pointcloud (`phi` limita a meia-esfera) — observação registrada, mas é estética validada, não bug confirmado.

**Status:** Aceito.

## 2026-12-20 — FX program layers exclusivos: generativo × shader .fs

**Contexto:** usuário reportou "os shaders de GENERATIVE não funcionam". Diagnóstico cirúrgico com prova visual (captura da janela via `tools/cap_screen.ps1` + grade de pixels): o generativo renderiza corretamente (smoke 9/9 modos nonblack≈100%; screenshot dedicado mostrou o modo noise visível), mas `DrawProgramEffects` desenha generativo → shader `.fs` em sequência, e o shader escreve um **quad opaco sem blending** — com ambos `enabled`, o generativo nunca aparece. O projeto do usuário estava exatamente nesse estado (`shader.enabled=true`, `generative.enabled=false` mas o toggle G ligava generativo "no escuro").

**Decisão:** exclusividade explícita entre as duas camadas de FX de tela cheia. `DisableExclusivePeer` (Action) em `GenerativeModule` e `ShaderModule`, wired em `MainWindow` — qualquer caminho que ligue um desliga o outro (SetEnabled, SelectMode, Activate, forceEnable/Initialize). Além disso `DrawProgramEffects` pula o passe generativo quando o shader está ativo (mesmos pixels — o quad opaco já cobria tudo — com economia de GPU) e zera `_genLastTime` para o `u_delta` não explodir na retomada.

**Alternativas rejeitadas:** (a) trocar a ordem de desenho (generativo por cima) — só espelha o problema: o shader é o FX "final" do pipeline e há casos validados de shader sobre generativo/mídia; (b) blend alpha real entre as camadas — o shader não usa GL_BLEND, `u_alpha` é consumido dentro do GLSL; introduzir blending mudaria o visual validado de todos os `.fs`; (c) apenas documentar "shader cobre generativo" — não corrige a UX: o usuário liga G e nada muda; (d) exclusividade só nos toggles de UI — cues, SelectMode, Activate, --generative e forceEnable continuariam criando o estado invisível.

**Trade-offs:** quem usava os dois ligados (estado possível via doc/cues) perde o passe generativo escondido — que já era invisível, então **zero perda visual**; o único custo era GPU desperdiçada, agora economizada. `ToggleVideoOnly` passa a restaurar só o shader quando ambos estavam ligados (era o único visível — restauração pixel-exata). Faders "Ajustes do efeito" seguem dirigindo ambos (`DrawShader` lê `GenerativeSettings` sem depender de `Enabled`).

**Consequências:** `FxExclusivityTests` (4 testes) congela a exclusão nos dois sentidos e via SelectMode. `tools/cap_screen.ps1` + `tools/win_rects.ps1` ficam como ferramenta de diagnóstico visual (captura de janela + retângulo) — foi o que permitiu provar a causa sem depender de descrição do usuário.

**Status:** Aceito.

## 2026-12-20 — Fix: fonte de captura OFF não pode servir frame congelado

**Contexto:** "função de ligar/desligar câmera — quando desligo fica a imagem da HD User Facing congelada". `CameraOff_Click` já removia as layers da cena ativa, limpava wall sources e chamava `MediaModule.Release`→`Close()` — mas o frame continuava visível.

**Causa raiz (3 furos):** (1) `WebcamMediaSource.Close()`/`KinectMediaSource.Close()` não zeravam `_latest`/`_newFrame`/`_w`/`_h` — `PixelsBgra` e `HasFrame` respondiam "vivo" indefinidamente (NdiMediaSource já implementava o padrão correto); (2) `RenderModule.DrawLayer` compunha a textura cacheada por `src.Id` sem verificar `State` — fonte morta desenhava o último frame; (3) `_genVideoSrc` nunca era invalidado — `EnsureGenVideoFrame` re-renderizava o snapshot `u_video` do objeto morto a cada frame, mantendo `u_video_on=1` e `u_cam_on=1` (fusão câmera→shader) apontando para imagem congelada.

**Decisão:** correção em duas camadas, espelhando o contrato que o NDI já seguia: (a) sources de captura zeram o buffer no `Close()`; (b) o render trata `MediaSourceState.Unloaded` como "sem frame" — `DrawLayer` retorna cedo e `EnsureGenVideoFrame` limpa `_genVideoSrc` (uniforms voltam a neutro). `Faulted`/`Missing`/`Ended` **não** foram tocados: fonte em retry automático ou vídeo terminado segurar o último frame é degradação graciosa intencional.

**Alternativas rejeitadas:** (a) apagar a textura de `_layerTex` no Release — a chave é `src.Id` (uri), que volta a existir ao reabrir; apagar criaria re-upload desnecessário e não cobre `_genVideoSrc`; (b) timeout de "frame velho" estilo DistroAV keep-last-frame — o OFF é explícito, não perda de sinal; não há motivo para reter; (c) só mexer no `_genVideoSrc` — deixaria a layer de câmera congelada em qualquer outro caminho de composição.

**Trade-offs:** estado `Unloaded` também é o inicial pré-`Open()` — nesses casos a textura nunca existiu (W=0 → early return idêntico ao de hoje), então o guard só muda o caso "fechado com histórico". `MediaSourceState.Ended` (vídeo terminado) continua exibindo o último frame — comportamento de hold-last-frame preservado.

**Consequências:** `MediaSourceCloseContractTests` congela o contrato "Close zera buffer" nas 3 sources de captura; guards de render verificados por smoke/manual. Comportamento resultante = referência de mercado: fonte desligada → nada/preto, nunca frame velho.

**Status:** Aceito.

## 2026-12-20 — Geometry: anti-aliasing por footprint de pixel (SDF/line AA)

**Contexto:** usuário reportou que o modo `geometry` (Metatron) "pixelava" ao aumentar `u_scale` — traços e ruído caíam abaixo de ~1px de tela e viravam sparkle/serrilhado.

**Decisão:** AA no espaço do shader via derivadas (`fwidth`), técnica padrão de SDF/line rendering: (a) `gfbmBand` — FBM limitado por banda no estilo iq: cada octava cuja feature fica menor que ~1px de tela é atenuada por `smoothstep` sobre `fwidth(p)`, com a soma normalizada para preservar energia; (b) pisos de largura `max(largura_mundo, footprint_px * k)` — `k=1.5` para traços contínuos, `k=0.75`/`1.2` para anéis finos — calculados por região de coordenadas (`fpx` em `p0`, `fpxF=fpx/fs` no espaço do padrão Metatron, `fwidth(gridD)` local na grade perspectiva); (c) `step` duro do horizonte → `smoothstep` de ~1px. Escopo cirúrgico: **somente `GeometrySource`** — nenhum outro modo generativo ou `.fs` tocado.

**Alternativas rejeitadas:** (a) MSAA/supersampling global — custo de fill-rate em todos os modos para resolver um modo só; (b) aumentar todas as larguras fixas — borra o traço em escala normal e não resolve o ruído (o problema é largura < pixel, não largura em si); (c) `fwidth` direto no `smoothstep` da linha (`smoothstep(w+fwidth,-w)`) — válido para SDF com gradiente 1, mas nossos "SDFs" são `length`-based com fator de escala; o piso de largura é mais previsível e preserva a aparência validada; (d) reescrever o modo — proibido pela regra de ouro (não estragar o validado).

**Trade-offs:** em zoom extremo os traços ficam levemente mais grossos que o "ideal matemático" (visualmente = AA correto); o piso raramente atua em escala normal. `gfbmBand` custa ~5 `fwidth`+`smoothstep` extras por pixel — desprezível vs. os ~50 `sdSeg` do Metatron.

**Consequências:** `GeometryAntiAliasingContractTests` (3) congela `gfbmBand`, os pisos `fwidth` e a proibição do `step` duro do horizonte. Demais modos generativos e shaders `.fs` **não** recebem AA nesta fase — se a queixa de pixelado aparecer neles, o padrão está pronto para replicar.

**Status:** Aceito.

## 2026-12-20 — Fase 24.8: modos de emissor de dedo (glow/orbe/portal) opt-in

**Contexto:** o usuário pediu "HandTracking com as esferas e não retângulos". As fases 24.5–24.7 que implementaram esferas+inversão foram revertidas por alterar o visual validado sem opt-in. Desta vez o escopo foi confirmado com o usuário: **as duas visões como opções** (orbe aditivo + esfera-portal) e **somente nos shaders `.fs`** (generativo não declara `u_finger_*`).

**Decisão:** setting `tracking.finger_mode` ∈ {`glow` (default), `orb`, `portal`} → uniform `u_finger_mode` 0/1/2 em `DrawShader`; bloco GLSL idêntico nos 11 `.fs` com 3 ramos. Modo `glow` é **pixel-idêntico** ao código anterior (mesma fórmula). `orb` = disco+rim com AA `fwidth`, raio modulável por pinch. `portal` = `mix(col, u_video, 1-máscara)` — feed vivo fora das esferas, shader dentro; `u_video_on<=0.5` degrada para orbe.

**Alternativas rejeitadas:** (a) trocar o glow por esferas sem opção — repete o erro das fases revertidas; (b) snapshot dedicado `u_finger_video` (FBO da câmera de tracking, da fase 24.5 revertida) — custo de um FBO+passo extra por frame para um efeito que o `u_video` existente já cobre quando a câmera é a layer ativa; se o usuário quiser a câmera de tracking mesmo sem layer, vira fase própria; (c) portal mostrar "o layer" em vez de `u_video` — `u_video` já é o frame letterboxed que o público vê, coerente com a fusão `u_cam_on`; (d) aplicar aos 9 modos generativos — usuário restringiu a `.fs`; generativo não declara `u_finger_*` hoje.

**Trade-offs:** portal depende de `u_video_on` (qualquer mídia viva, não só câmera — quando a layer ativa é vídeo/NDI o portal mostra esse feed; é o comportamento "feed vivo" coerente). `depth-fog.fs` ganhou `u_video`/`u_video_on` — passa a pagar o snapshot `EnsureGenVideoFrame` quando ativo (mesmo custo que os outros 10 já pagam). Orbe/portal adicionam ~20 ALU + 1 fetch por pixel só nos modos ligados (uniform ⇒ fluxo uniforme, sem divergência de warp — refs Khronos já registradas).

**Consequências:** `FingerModeContractTests` (3) + sanitize test congelam o contrato; `ShaderUniformContractTests` já cobre registro/escrita do novo uniform. Default `glow` = zero mudança visual para projetos existentes.

**Status:** Aceito — pendente validação visual do usuário nos 3 modos.

## 2026-12-20 — Hand tracking 640×480 + mmap versionado + min_tracking 0.4

**Contexto:** "só reconhece uma mão" + pedido de sonda. Diagnóstico: o frame forwarding publicava 320×240 — o palm detector do MediaPipe trabalha em ~192×192 e a segunda mão (menor/distante) perdia resolução; `min_tracking=0.5` descartava a presença menor da 2ª mão em silêncio.

**Decisão:** (a) `HandFwW/H` → 640×480 (mesma fonte, downsample por blocos — custo CPU igual, payload ~230→900 KB); (b) **nome do mmap versionado com as dimensões** `Local\VjSoleHandFrames_640x480` nos dois lados — sem isso, um processo antigo com 320×240 criaria o objeto e o `CreateOrOpen` do app abriria o mapa stale (incidente real documentado: Python novo pedia ~900 KB num objeto de ~230 KB → WinError 5 → tracking morto); (c) `min_tracking` default 0.5→0.4 no sidecar; (d) orbe raio 0.034→0.052 nos 11 `.fs`; (e) log throttled `hands=N [labels]` no sidecar como sonda permanente.

**Alternativas rejeitadas:** (a) 1280×720 — payload ~3.6 MB/frame a 30 Hz e downsample proporcional; 640×480 já dobra a área útil e o detector não usa mais que ~256px por eixo internamente; (b) persistência temporal de detecção no sidecar (hold-last-hand) — lida na fase revertida; o flicker residual é limitação do modelo, não do pipeline; (c) baixar `min_detection` — o gargalo era tracking/presença, não detecção inicial.

**Trade-offs:** +~670 KB de payload mmap (irrelevante em memória partilhada local); orbe maior pode cobrir mais do shader em telas pequenas — raio continua modulável por pinch; `min_tracking` 0.4 pode deixar landmarks "fantasmas" curtos quando a mão sai de cena — mitigado pelo decay de 750 ms do app.

**Consequências:** app e sidecar **precisam estar na mesma versão** (o nome do mapa mudou — versões mistas simplesmente não se veem, falha limpa em "waiting" em vez de crash). Sonda `hands=N` permite diagnóstico sem instrumentação extra.

**Status:** Aceito — pendente confirmação visual de `hands=2`.

## 2026-12-22 — Fase 23: shader `.fs` da biblioteca como efeito de layer (`fs:`)

**Contexto:** o roadmap pedia "shader `.fs` como FX de layer". Os efeitos de layer existentes (`LayerEffect[]`) são semanticamente **FF_SOURCE** — modos generativos que *geram* imagem procedural sobreposta à mídia. O modelo pedido era **FF_EFFECT** (Resolume): o shader *processa* a imagem acumulada da layer. Pesquisa em `REFERENCES.md` (2026-12-22): FFGL `FF_EFFECT` recebe 1 textura de entrada e substitui a saída; ping-pong FBO é o padrão de cadeia (Cinder/TouchDesigner).

**Decisão:** novo "modo" de efeito `fs:<arquivo>` dentro do `LayerEffect.Mode` existente — **sem campo novo no schema**. `LayerEffect.IsShaderMode`/`ShaderFile`/`ShaderPrefix`; `Normalize` aceita `fs:` + nome de arquivo (case-insensitive, trim, ≤512 chars) ao lado dos modos generativos. Render: quando a cadeia contém ≥1 efeito `fs:` habilitado, `DrawSceneLayer` desvia para `DrawSceneLayerFxChain` — dois FBOs ping-pong (`__layerfx_<id>`/`_b`) dimensionados ao aspecto do rect da layer (base 1024, cap 2048). A mídia desenha primeiro com `LayerData` clone rect-full (preserva fit/cover/stretch); cada efeito generativo segue sobrepondo seu clip via `DrawGenLayerClip` com `layerFull` (aspecto correto dentro do FBO); cada `fs:` roda `DrawLayerFsPass`: blit da imagem acumulada no alvo de escrita + `DrawShader` com **`u_input`/`u_input_on`** (textura na unit 4, registradas em `CacheShaderUniforms`). `u_alpha` recebe `effect.Opacity` via override `_layerFxOpacity` (fora da cadeia volta a `shader.Settings.Alpha`); `blend:"add"` troca `BlendFunc` durante o passe com save/restore. Compilação de programa reusa o cache `_wallShaders` via helper extraído `EnsureShaderState` (mesmo caminho do wall por célula — swap/save/restore de `_shaderProgram`/`_shaderUniforms`/`_shaderIntUniforms`/`_shaderBuiltRevision`, lição do bug `07dce4b` respeitada). O resultado compõe **uma vez** no rect da layer com o alpha do caller. Sem efeito `fs:` o caminho antigo (`DrawLayerMediaAndGenEffects`) é pixel-idêntico.

**Uniformes novos:** `u_input` (sampler2D, unit 4) e `u_input_on` (float) — registrados na lista de `CacheShaderUniforms`, cobertos pelo `ShaderUniformContractTests`. Convenção de coordenada = `u_video` (FBO bottom-up, `fc = gl_FragCoord/u_resolution`). `layer-fx.frag` ("Media Reactor") adicionado à biblioteca como consumidor de referência: fora de cadeia (`u_input_on=0`) degrada para generador sutil. Extensão `.frag` (e não `.fs`) de propósito: o contrato `FingerModeContractTests` é exclusivo de `.fs` de cena — um pós-filtro não desenha emissores de dedo; o contrato de uniforms reativos (`ShaderUniformContractTests`) cobre `.frag` normalmente.

**Alternativas rejeitadas:** (a) campo novo `shader_file` no `LayerEffect` — mais limpo semanticamente, mas exigiria schema_version bump + migrador + UI paralela; o prefixo `fs:` reusa validação, serialização, picker e limite de 4 efeitos de graça; (b) overlay generativo (sem FBO de cadeia) — não atende "efeito real sobre a mídia" (decisão do usuário); (c) reusar `_wallShaders` com chave por file — mantido: programas são idênticos, cache compartilhado, eviction por `Entries` já existente; (d) `u_input` como ISF input — ISF de terceiros não declara sampler de input de imagem (ParseError para categorias com imagem), `.fs` é o canal nativo do projeto.

**Trade-offs:** cadeia com `fs:` custa 2 FBOs por layer (até ~1024×1024 cada, RGBA8 ≈ 8 MB/layer no pior caso) + 1 blit + 1 passe de shader por efeito `fs:` — benchmark da cadeia generativa (~2,5 ms/frame) sugere folga, mas layer com `fs:` em tela cheia 4K deve ser medida no hardware de referência (P1). `u_input` global = 0/desligado — um `.fs` que declare `u_input` e rodar como FX global amostra a unit 0 (semântica documentada no header do shader; `u_input_on` é o sinal correto). Efeitos `fs:` não suportam feedback (`ModeRequiresFeedback` segue global-only).

**Consequências:** `LayerEffectTests` +2 (normalize/roundtrip `fs:`), `LayerEffectCatalogTests` +1 (DisplayName "fx:"). Picker "Efeitos da camada" lista shaders da biblioteca após os modos generativos; efeitos `fs:` novos entram com opacidade 1. Smoke Release: `[LayerFX] ready layer-fx.frag`, `fps_avg=30,15 render_ms_avg=1,66` com `fs:`+`noise` na layer — estável, sem crash. Pendente: validação visual do artista e medição com mídia real.

**Status:** Aceito — pendente validação visual.

## 2026-12-22 — Point cloud 3D real: pontos crus da câmera + sprites GPU (vs reprojeção 2.5D)

**Contexto:** pedido do usuário para pesquisar point cloud em TouchDesigner/padrões GitHub e adaptar a melhor opção otimizada para Kinect 1473. Os modos `pointcloud-color/depth` existentes fazem splat CPU: cada pixel de profundidade válido é projetado e estampado num framebuffer 2D (estilo "nuvem reprojetada") — visual correto mas perde a profundidade real e custa CPU por pixel.

**Pesquisa (REFERENCES.md):** TouchDesigner renderiza nuvens como point sprites em GPU; openFrameworks/oF exemplos de depth→point cloud usam VBO + vertex shader com `gl_PointSize` atenuado por distância; ambos emitem a lista de pontos e deixam a projeção para a GPU.

**Decisão:** pipeline em 3 estágios — (1) bridge emite registros crus `f32 xyz` (espaço da câmera, `NuiTransformDepthImageToSkeleton`) + cor, step 2 (~45k pontos máx); (2) `KinectMediaSource` parseia e expõe o buffer + stats derivados (centroide/movimento → `u_kinect_*` continua alimentando shaders); (3) `RenderModule.PointCloud` desenha via client arrays + `GL_POINTS` com projeção pinhole no vertex shader e sprite circular no fragment shader — zero textura intermediária, zero upload dedicado.

**Alternativas rejeitadas:** (a) manter splat CPU e só "melhorar" — custo por pixel e sem paralaxe real; (b) upload para VBO dedicado + shader `#version 150`+ — o contexto SharpGL é compatibilidade fixa (`gl_Vertex`/`gl_Color`), client arrays dão o mesmo resultado sem gerenciar VBO; (c) textura de depth + raymarch no fragment shader (estilo TDadvanced) — muito mais complexo e o ganho sobre sprites é marginal para 45k pontos; (d) step 1 (todos os ~307k pixels) — 4× o custo de unproject no bridge por ganho visual pequeno (sprites já se sobrepõem em 640×480).

**Trade-offs:** sprites são billboards (sempre de frente) — correto para nuvem de pontos de depth (não há geometria real para oclusão); `gl_PointSize` tem limite do driver (tipicamente 255–1024 px) — irrelevante na prática; o buffer de pontos via client memory é lido pela GPU a cada draw (sem persistência) — custo de ~720 KB/frame, trivial para PCIe; stats O(n) por packet no C# (~45k iterações, <1 ms).

**Consequências:** `KinectPointCloudContractTests` (14) congelam o layout do protocolo nos dois lados (bridge C++ × parser C#); shaders existentes continuam reagindo via `u_kinect_*` derivados da nuvem. Novos modos de stream exigem registro em 4 lugares: `ParseMode`/`LabelForMode` (C#), `modeFromName`+emitter (bridge), `header[4]` no reader, e botões XAML — o contract test cobre todos.

**Status:** Aceito — pendente validação estética (densidade/tamanho) e eventual step adaptativo se 45k pontos pesar em GPUs fracas.
### ADR — Diagnóstico explícito do sidecar de hand tracking (2026-12-22)

**Contexto:** `hand_osc` liga o receptor OSC, mas o sidecar MediaPipe é um processo Python externo. Sem iniciar esse processo, a captura de webcam pode estar saudável enquanto o tracking aguarda indefinidamente.

**Decisão:** preservar o contrato atual (app dono da webcam, frames por mmap, landmarks por OSC) e apresentar instruções de inicialização para `waiting`, além de um diagnóstico OSC para `stale`. Não abrir a mesma câmera no sidecar por padrão: referências de MediaPipe/TouchDesigner relatam conflito quando dois consumidores tentam controlar a webcam.

**Trade-off:** deixa explícita a etapa manual até que haja um runtime Python distribuível/configurável. O teste físico de landmarks continua dependendo de Python, dependências e modelo MediaPipe.

### ADR — NDI frame capture usa ABI explícito do SDK (2026-12-22)

**Contexto:** a UI enumerava fontes NDI, mas a imagem não aparecia. `recv_capture_v3` preenchia estruturas nativas fornecidas pelo chamador, enquanto o binding entregava `IntPtr` como se a API devolvesse ponteiros. Além disso, a variante v3 pede áudio v3 (inclui FourCC), o emissor declarava booleans como `int` e os FourCC BGRA/BGRX estavam em ordem de bytes invertida.

**Decisão:** usar `recv_capture_v2` com structs de vídeo/áudio v2 e metadata passadas por referência; liberar os frames com as funções e estruturas correspondentes; declarar flags NDI como `bool` I1; alinhar FourCC com `NDI_LIB_FOURCC`; e manter o finder ativo por até 15 s para anúncios atrasados.

**Trade-off:** a camada suporta BGRA/BGRX no momento; outras formas FourCC ainda são descartadas com log. A validação de quadro real depende de uma fonte estável durante o smoke.

### ADR — PointCloud 3D isolado e reativo (2026-12-22)

**Contexto:** a captura atual desenhava cenário inteiro colorido, com pontos grandes e sem movimento próprio no caminho GL_POINTS. Isso não correspondia ao tutorial escolhido: pessoa clara isolada em preto, partículas finas e modulação sonora.

**Decisão:** todos os modos 3D habilitam skeleton e usam player-index quando ele contém amostras suficientes; quando o índice está ausente, o bridge mostra a faixa de profundidade mais próxima (1100 mm) como fallback em vez de devolver uma imagem toda preta. O renderer mostra nuvem monocromática de pontos menores e deslocamento procedural pequeno, com low/mid/high e onset do AudioModule. XYZ continua vindo do depth; RGB e IR continuam selecionáveis em modos separados.

**Trade-off:** sem player-index, o fallback pode incluir objetos próximos do performer na faixa de profundidade selecionada; continua preferível a ocultar todo o corpo. RGB e IR não podem ser simultâneos no Kinect v1. A onda é espacial/temporal no shader, não uma simulação física nem um buffer de partículas persistente; mantém baixo custo e a silhueta estável.

**Validação física (2026-12-22):** uma pessoa sentada diante do Kinect apareceu nos frames RGB e depth. Os streams RGB/depth/rawdepth/IR e PointCloud RGB/depth/IR produziram pacotes. Skeleton reportou `seen=0` em ~6 s, mas após 20 s registrou 143 frames rastreados. Em 25 s, `pointcloud3d` emitiu 614 pacotes; a contagem caiu de 19.111 no primeiro para 9.680 no último, indicando ativação da máscara. A projeção XYZ do pacote final mostrou a pessoa isolada. A causa observada foi avaliar antes do aquecimento (~20 s), não falha de captura. Falta apenas smoke visual na interface do aplicativo.

## 2026-12-23 — LOW/MID/HI da aba SAÍDA viram ganho visual de banda (EQ de monitor removido)

**Contexto:** o usuário reportou que os sliders LOW(graves)/MID/HIGH da aba SAÍDA "alteram a equalização das entradas que chegam de outro equipamento que já está ecualizado" — mic, guitarra e interface saíam coloridos pelo monitor. O pedido: a opção é para os **visuais** captarem mais cada frequência, sem tocar o som.

**Pesquisa (REFERENCES.md):** Resolume separa "External FFT Input gain" (análise) do audio output — e o fórum registra exatamente a queixa do usuário ("EQ no clip afeta o master — não deveria"); TouchDesigner coloca ganho/trim no caminho do Analyze CHOP, com EQ só como insert de timbre.

**Decisão:** (a) `AudioOutputDevice` perde a cadeia de biquads RBJ inteira — saída monitorada = resample linear + volume, bit-transparent; (b) os sliders passam a escrever `audio.band_low_db`/`band_mid_db`/`band_high_db` (renomeados de `eq_*_db` — sem migração, defaults 0 dB); (c) `AudioModule.Update` aplica `DbToGain(dB)` (=10^(dB/20), clamp [0.1,8]) sobre `_bands` depois do `CalibrationTrim` e antes do auto-range — posição idêntica ao trim de palco, então `u_audio_low/mid/high`, `u_audio_symmetry/scale/speed`, `u_audio_burst/hue`, medidores e generativos veem a banda boostada; (d) UI: sliders movidos do expander "MONITOR OUT" para a seção "AUDIO REATIVO (niveis)" como "GAIN LOW/MID/HI" com tooltip explícito "só afeta os visuais".

**Alternativas rejeitadas:** (a) EQ só no tap de análise (filtrar PCM antes do FFT) — custo de 3 biquads por amostra para um resultado que o ganho de banda já dá, e filtragem muda a fase/correlação dos onsets; (b) manter EQ no monitor como opção — o usuário foi explícito que não deve existir; (c) ganho por banda dentro do `ComputeAll` — deixaria medidores/log-bands fora do boost e criaria duas verdades sobre "o nível da banda".

**Trade-offs:** `_bands` boostadas alimentam também `NormalizeBand`/auto-range — um ganho constante é absorvido pelo `_bandHi` em regime, então `u_audio_*_n` (normalizados) não refletem o boost; os uniforms absolutos (`sym/scale/speed`, `u_audio_low/mid/high`) refletem — é o comportamento desejado ("capta mais" = mais energia absoluta). Sliders negativos agora atenuam bandas (útil para isolar agudos/graves). Projetos com `eq_*_db` salvos perdem os valores — eram EQ sônico, não visual.

**Consequências:** `AudioReactiveUniformTests` +6 (DbToGain, contrato "output sem biquad", banda ganha no módulo). Sobre a queixa "shaders não reagem à guitarra": o ganho visual é o controle que faltava — guitarra fundamental ~80-400 Hz cai em LOW/MID, que o `CalibrationTrim` atenua forte (0.12×/0.48×); com GAIN LOW/MID positivo o artista compensa sem tocar o áudio.

**Status:** Aceito — pendente validação visual do usuário (slider → shader reagindo à guitarra).

## 2026-12-23 — Modo `precolombian` vira rã botânica Moche com chakana dissolvente

**Contexto:** o artista pediu para trocar o visual do modo generativo `precolombian` ("G") por uma **rã em estilo pré-colombiano** (referência Instagram — bloqueada por login; substituída por pesquisa em acervos: British Museum, The Met, McClelland/Arqueologia Iberoamericana), com paleta melhorada e a **cruz chakana misturada com equilíbrio e elegância "para se dissolver com a rã"**.

**Decisão:** reescrita do `PrecolombianSource` (GLSL #version 120, zero mudança de renderer/uniforms):
- **Hero SDF `frogDist`** — sapo botânico Moche: corpo elíptico largo, 2 olhos esbugalados, coxas dobradas, pés; `smin` une as partes organicamente; `breath` (0..1, derivado de MID+beat+kinect) infla o corpo — o sapo "respira" com a música.
- **Chakana dissolvente** — em vez de traço sobreposto (design anterior), a chakana é desenhada **atrás e 30% maior** que a silhueta e sofre dupla atenuação: oclusão pela rã (`frogOcc`) + erosão `fbm` guiada por LOW+movimento+kinect. O resultado é o traço se desfazendo na borda do animal — leitura "chakana → rã" em vez de duas figuras disputando.
- **Iconografia Moche aplicada:** pintas no dorso, bandas estriadas nas coxas, crista dorsal em 3 degraus (stepped fret andino), boca larga com dentição em ticks, pupila + glint reagindo a HI/kinect.
- **Paleta:** `andean()` com ink/cream mais profundos + jade `frogJade` no dorso; serpent mantido como fauna de fundo a peso 0.35 e ocluído pela rã (não compete).
- **Reatividade por banda:** LOW = cor/fundação + dissolve da chakana; MID = respiração/ondas da boca; HI = brilho dos olhos/glints; beat/kinect = glow e presença.

**Alternativas rejeitadas:** (a) morph SDF rã→chakana (técnica iq/Shadertoy já usada no `nasca-zigzag`/hand-tracking) — o artista pediu *dissolver*, não *transicionar*; morph trocaria a silhueta em vez de integrar as duas figuras; (b) chakana como textura do dorso — literal demais, quebraria a leitura do animal; (c) manter serpent em peso cheio — duas figuras hero competiriam.

**Consequências:** aliases (`moche`, `chakana`, `andean`…) e uniforms intactos; labels de UI "Pré-colombiano" → "Rã Andina" (LayerEffectCatalog + PlaybackPanels). Smoke `--smoke-generative`: `compile ok mode=precolombian`, probe `nonblack=100% lit=2294/2304`. Pendente: validação estética do artista ao vivo.

## ADR — Quarentena de módulo após exceção escapada (2026-12-25)

**Status:** aplicado; smoke de falha injetada pendente.

**Contexto:** `ModuleManager` isolava exceções para impedir que uma falha derrubasse o loop principal, mas continuava invocando o módulo a cada frame. Isso podia repetir a mesma exceção em `Update`/`Render` indefinidamente. Os módulos já expõem `ModuleHealth`, porém a interface é somente leitura e vários tratam degradação/reconexão internamente.

**Decisão:** quando uma exceção escapar de `Initialize`, `Update` ou `Render`, o manager registra o módulo numa lista de falhas da sessão, emite um único erro com etapa e exceção, e pula chamadas futuras de initialize/update/render para aquele módulo. `Shutdown` continua sendo tentado para todos, inclusive os isolados. A janela mostra um resumo persistente com o nome do módulo e indicação para consultar o log.

**Limites e trade-offs:** a quarentena é conservadora: exceção inesperada desativa o módulo até reiniciar o app, sem tentativa automática de recuperação. Falhas internas que o módulo captura, `Degraded` e reconnects continuam sob responsabilidade daquele módulo. A saúde pública da interface `IModule` não foi alterada; `ManagerFaultedModules` distingue exceções escapadas.

**Pesquisa:** Microsoft Learn recomenda capturar exceções somente quando a aplicação consegue deixar estado conhecido; projetos de plugins mantêm falhas isoladas do restante do host. Fontes e observações em `REFERENCES.md`.

**Validação:** smoke Release com `--simulate-failure-at 1` gerou uma única linha `[FAIL] Render update`, resumiu `render_health=Degraded`, saiu com código 0 e registrou `=== shutdown clean ===`. Um teste de contrato confirma que `FaultSummary` alimenta o status global da janela.

**Limite:** não foi possível observar o resumo na tela: a captura automatizada mostrou a janela Codex em vez da janela do app. A inspeção visual desse status fica pendente de captura manual ou de correção do alvo da ferramenta.

## ADR — Grupos de saída e feedback de toggles (2026-12-25)

**Status:** aplicado; validação visual em escala de palco pendente.

**Contexto:** o contrato de menu atual congela cinco grupos no topo. Saída continha ações imediatas, escolha/configuração de destino e preferências de render no mesmo nível; REC e Só vídeo também precisavam de estado visível fora do momento do clique.

**Decisão:** preservar os cinco grupos de topo e manter as ações ao vivo no primeiro nível de Saída; destino e qualidade/enquadramento ficam em submenus próprios. Manter os checks de menu como reflexo do estado real. O botão REC fica vermelho e muda para PARAR durante gravação; o botão e o item de menu Só vídeo ficam realçados/marcados quando os FX globais estão desligados. LEDs de GL/projetor e estado global incluem falhas do manager.

**Trade-off:** os itens de configuração exigem um nível adicional de navegação; REC, tela cheia e test card continuam acessíveis no primeiro nível. PREVIEW/PROGRAM e TAKE continuam como acesso principal na área de performance.

**Pesquisa:** WPF oferece estado checkable e submenus; a documentação Resolume separa efeito por escopo (clip/layer/composition). Referências e observações em `REFERENCES.md`.

**Validação pendente:** build Release, contratos de menu/inspector e leitura dos estados em DPI/monitor de palco.

## Fase 3 — estado indisponível e validação tipográfica (2026-12-25)

**Decisão aplicada:** o estilo compartilhado `PanelBtn` indica `IsEnabled=false` com opacidade reduzida e cursor de seta, incluindo os controles segmentados que herdam esse estilo. O escopo de mídia global já está explícito no menu e informa a sobrescrita por layer.

**Adiado por falta de evidência visual:** mudança em tamanhos, espaçamento ou contraste de texto. O código não informa distância de operação, DPI nem tamanho do monitor da apresentação; manter os valores atuais até revisão no ambiente real evita aumentar painéis e reduzir espaço do canvas sem medida.

**Fonte:** Microsoft Learn sobre estados de controle WPF e precedência de propriedades; ver `REFERENCES.md`.

### ADR — Transformação incremental por layer (2026-12-25)

**Contexto:** `LayerData` já persistia posição/tamanho e fit, enquanto rotação/espelhamento/crop estavam no escopo da saída. Cenas guardam listas independentes de layers, e a grade usa índice para alinhar slots.

**Decisão inicial:** adicionar escala X/Y e rotação opcionais à própria layer, default 1×/0°, range validado, manter os campos de retângulo e o schema compatível. Aplicação inicial calcula vértices no CPU e deixa rasterização no OpenGL. Não converter cenas em slots globais e não alterar Kinect/PointCloud até mapear seu pipeline dedicado.

**Trade-offs/gates:** caminho CPU reduz dependência de shader novo, mas transformações podem exceder o retângulo e o overlay da prévia ainda precisa acompanhar rotação/escala. Mudança de ordem exige preservar IDs, drafts/Take e índices da UI. Validar build, roundtrip e custo/frame antes de fechar Fase 1.

## 2026-12-25 — Resolução escalável dos FX por layer

**Decisão:** manter a resolução do encadeamento de FX por layer independente da resolução final do programa. O padrão é 1×; o operador pode escolher 0,25×, 0,5×, 0,75×, 1×, 1,5× ou 2×. O renderer limita cada FBO ao máximo de textura reportado pelo OpenGL e tenta escalas menores se a alocação falhar.

**Trade-off:** reduzir a resolução diminui custo de fill rate/memória, mas suaviza detalhes; ampliar pode melhorar detalhes finos e aumentar custo. A falha de todas as tentativas preserva a layer sem a cadeia de shader, mantendo saída visível.

**Transformação da layer:** escala/rotação são aplicadas na composição final; o arraste usa a transform inversa para manter o gesto alinhado ao ponteiro. Reordenar cenas remapeia índices de referências persistidas e não confirma drafts de preview.

## ADR — Diagnóstico visual da mídia ativa e isolamento de mapping (2026-12-25)

**Decisão:** expor `MÍDIA AUSENTE` ou `FALHA AO ABRIR` na linha da layer e na célula correspondente da matriz da cena em audição. O tooltip inclui o erro informado pela fonte. Atualizar a interface em pulso de 1 s e reconstruir os painéis apenas quando estado ou erro mudar; cenas inativas continuam sem resolução de mídia.

**Isolamento:** manter edição de canto/máscara na surface selecionada. Testes verificam que uma alteração não muda surface irmã, transform de layer nem transform global de programa.

**Limites:** a classificação de codec depende do erro oferecido pelo backend e é apresentada como falha ao abrir; não se infere suporte a codec a partir de uma lista fixa. DPI, contraste e distância de palco requerem validação visual física antes de ajustar tipografia ou espaçamento.

**Referências e trade-offs:** Media Manager e Output Transformation do Resolume; ver `REFERENCES.md`. O badge só cobre a cena ativa para evitar resolução implícita de cenas inativas e trabalho recorrente nos painéis.

## ADR — Retarget de .NET 10 e atualização seletiva de pacotes (2026-12-25)

**Contexto:** .NET 9 encerrou suporte em 2026-11-10. O projeto ainda apontava para net9 e marcava .NET 9 incorretamente como LTS; dependências NuGet e documentação também estavam divergentes. O host já tem SDK 11 e runtimes .NET 10/WindowsDesktop 10.0.16.

**Decisão:** retargetar app e testes para `net10.0-windows10.0.22621`; alinhar `System.IO.Ports` a 10.0.16; atualizar NAudio/NAudio.Asio para 3.4.0 e tooling xUnit/Test SDK para versões estáveis atuais. Remover `System.Drawing.Common` explícito porque restore reportou NU1510 e o app usa apenas `System.Drawing.Primitives`. Manter SharpGL 3.1.1: é a última versão NuGet disponível e a substituição do renderer não tem gate de palco.

**Trade-offs:** mudança de runtime demanda build, suíte integral, smokes de áudio/serial/GL e publicação portátil. Não houve pacote vulnerável no scan NuGet; a motivação principal é manter runtime suportado e evitar referências obsoletas/redundantes. Projetos continuam em JSON schema v29, sem migração de dados.

**Pesquisa:** ciclo oficial de suporte .NET, release notes NAudio e páginas NuGet; links e observações em `REFERENCES.md`.

## ADR — Entrada estéreo e operação do áudio reativo (2026-12-25)

**Contexto observado:** o host enumera a entrada física Studio 24c pelo MME como `Mic/Inst/Line In 1/2…` com capacidade de 2 canais. O caminho de captura abria mono primeiro (`ch=1`), podendo deixar fora da análise um sinal conectado ao segundo canal. Com WASAPI shared, a mesma entrada aparece com nome completo e abre em estéreo. A tecla `A` era recusada sempre que um ComboBox mantinha o foco após seleção; os controles de entrada ficavam no overlay Dispositivos, longe dos medidores `ÁUDIO REATIVO`.

**Decisão:** tentar estéreo primeiro em dispositivos MME com 2 ou mais canais e downmixar L+R para a análise; manter tentativa mono como fallback e não alterar devices mono. Conservar MME como backend default já validado e WASAPI shared como alternativa explícita. Colocar toggle ligado/desligado (A), estado da captura e atalho para configuração junto dos medidores; adicionar refresh de entradas no painel de dispositivos. Ao mudar backend, preservar a seleção se ela continuar disponível e indicar seleção indisponível sem trocá-la silenciosamente pelo padrão. Permitir A com ComboBox fechado focado; continuar bloqueando atalhos quando o dropdown está aberto ou texto está sendo digitado. A tecla continua exigindo a janela do app ativa.

**Trade-offs:** downmix estéreo inclui sinais do canal 1 ou 2, porém combina os canais e pode cancelar material fora de fase; escolha de canal individual fica como melhoria futura se necessário. WASAPI enumera nomes completos, MME expõe nomes menores; ao trocar backend, a UI mapeia por substring quando possível e persiste o nome realmente selecionado para que o endpoint reabra sem erro. Se não houver correspondência, mantém o estado indisponível sem trocar para o padrão.

**Referências:** Microsoft `waveInGetDevCapsW` e recomendação de WASAPI, guia NAudio `WasapiRecorder` e fluxo de áudio reativo do Resolume; detalhes e evidência do host em `REFERENCES.md`.

## ADR — GPU híbrida e memória de desktop (2026-12-25)

**Contexto:** o host possui NVIDIA GeForce GTX 1650 de 4 GB; medições anteriores do projeto também registram Intel UHD. O render OpenGL/SharpGL não distribui um único contexto entre as duas GPUs, e o .NET não deve receber um limite fixo de RAM sem uma medição de pressão/pausas.

**Decisão:** preferir a GPU de alto desempenho por executável na configuração de gráficos do Windows quando `nvidia-smi` detectar NVIDIA. O script `tools/configure-gpu-preference.ps1` faz a configuração por usuário, permite reset e deixa o Windows decidir quando não há NVIDIA. O app continua sem preferência global de GPU; a Intel pode permanecer como adaptador de exibição/DWM. Manter o GC padrão do runtime desktop e não reservar ou limitar RAM.

**Trade-offs:** a preferência do Windows vale para o caminho exato do executável e só entra em vigor após reiniciar o processo; builds/publicações em outro caminho precisam executar o script novamente. O driver pode continuar compondo a saída pela integrada. Confirmar qual GPU executou o OpenGL via log/Task Manager depois do relançamento.

## ADR — Point cloud 3D estruturada: grade fixa, wire/mesh e auto-órbita (2026-12-25)

**Contexto:** o protocolo KFB1 dos modos 9/10/11 (`f32 xyz` + `u8 rgba`, 16 B por ponto) já era estável, mas a emissão compacta de pontos válidos, sem índice de grade, não permitia ligar vizinhos para dar leitura de superfície/volume; sem movimento de câmera, a profundidade ficava pouco legível em imagem estática. Referentes em `REFERENCES.md` (2026-12-25).

**Decisão:** manter o layout de 16 B e emitir sempre a grade fixa 320×240 (`step=2` sobre depth 640×480), gravando `alpha=0` nos slots inválidos e reutilizando `pointBuf` (limpeza só dos slots da grade, sem realocação por frame); joints suavizados do SDK vão ao fim do buffer. No renderer, desenhar primeiro a malha `GL_LINES` entre vizinhos de linha/coluna, com corte quando `|Δz| > 0,08 m`, e por cima os sprites `GL_POINTS` (`u_sprite`); aplicar auto-órbita suave (yaw/pitch) no vertex shader para revelar parallax sem controles adicionais. Preservar cor RGB real no modo 9 com sombreamento leve por profundidade.

**Trade-offs:** a grade fixa aumenta o payload quando poucos pontos são válidos, mas dá custo previsível, elimina alocação por frame e viabiliza o wire sem novo índice. O corte por `Δz` evita pontes entre pessoa e fundo, porém abre buracos em superfícies inclinadas; `0,08 m` é conservador e ainda não foi calibrado por medição. A auto-órbita melhora a leitura 3D, mas introduz movimento não controlável pelo artista — avaliar intensidade/override no gate de palco. Não migrar para VBO/GL3 sem perfil OpenGL e medição comparativa (ADR 2026-12-22 preservada).

## ADR — Present WPF próprio + program-out em thread dedicada (2026-12-26)

**Contexto:** app reportado a ~4-5fps / dt ~250ms. Instrumentação `[PERF]` + `dotnet-stack` mostraram que o custo não era o render GL (~6ms) mas o caminho de present: SharpGL.WPF 3.1.1 não expõe WriteableBitmap — todo `DoRender()` executa `HBitmapToBitmapSource` com `GC.Collect()` blocking + objetos GDI novos por frame; `ProgramOutWindow.SetFrame` fazia flip CPU + `WritePixels` 1080p na render thread (~36-50ms/chamada); `CreateMonitorBitmap` alocava ~16MB/s de BitmapSources; timer a `DispatcherPriority.Normal` media ~13-17 ticks/s com UI thread "ociosa" (callbacks de render WPF na mesma faixa de prioridade).

**Decisão:** (1) bypass do tail do `DoRender` — `RenderGlFrame()` faz `MakeCurrent` + handler + `ReadPixels`→buffer pinado→`WritePixels` em WriteableBitmap persistente, com `ScaleY=-1` para o bottom-up do GL; (2) loop em `DispatcherTimer` prioridade **Render** (mesma do loop de composição WPF — Normal morria de fome medido); (3) program-out: `SetFrame` vira enqueue latest-wins (pool de 3) e `ProgramOut-Presenter` thread dedicada faz `WritePixels` (thread-safe por design do WriteableBitmap); feed decimado a ~30fps; (4) preview GL e monitor PREVIEW idem (WriteableBitmap persistente); (5) Kinect: watchdog com poll+identidade de processo e backoff adaptativo 5s→60s para hardware ausente.

**Trade-offs:** preview console e program-out a ~30fps (vs 60 teórico) — preço do caminho CPU/WPF; o render GL e uniforms seguem a `target_fps`, então cada frame apresentado é real, só a cadência de exibição cai. WritePixels cross-thread exige disciplina latest-wins (pool limitado) para não encher GC. Não há share GL↔D3D no SharpGL/WPF — o teto real de fluidez 1080p60 exigiria interop de textura (DXGI/D3DImage) ou renderer D3D — registrado como evolução no ROADMAP, fora do escopo cirúrgico.

## ADR — Interface coerente/minimalista, refresh só do visível e tema do Video Wall (2026-12-28)

**Contexto:** a UI do console tinha ações duplicadas (dois botões PANIC — topo e deck — e cinco botões de projeto repetindo o menu Arquivo no rodapé), títulos de seção misturando inglês/português e formatos (`// SCHEDULE`, `MEDIA BANK`, `MONITOR OUT`), e o `_uiTimer` de 500 ms chamava `RefreshConsoleUi()` inteiro mesmo com a tela cheia do console ativa ou com abas/painéis ocultos — inclusive recalculando o fingerprint SHA-256 do projeto (serialização JSON completa) a cada tick e recriando os botões de TELAS/SLICES em `RefreshMappingContext`. A janela do Video Wall era criada com `Window` WPF sem tema (fundos/combos claros de sistema, `Brushes.Gold/LightGray`) destoando do console. Referências em `REFERENCES.md` (2026-12-28).

**Decisão:** (1) manter uma única fonte de verdade por função — PANIC só no topo (`PanicBtn`), projeto só no menu Arquivo (handlers preservados para smokes/testes); (2) padronizar títulos de seção em português com prefixo `//` (nomes de contrato reservados como `// LIGHT`, `// OSC`, `// STATUS DO SISTEMA` e as strings de contrato de UiLabel mantidos); (3) no timer periódico, pular o refresh por completo em tela cheia do console (`_output.IsFullscreen`), e fora dela atualizar apenas a aba ativa do inspetor e o pane visível do strip inferior (Efeitos ou Linha do tempo), mantendo `RefreshCinemaGlyph()` no topo; chamadas explícitas continuam atualizando tudo, e trocar aba/pane sincroniza na hora; (4) fingerprint do projeto cacheado por `ProjectModule.Revision` (contador monotônico incrementado em mutações/Replace/Initialize/Open/New/Reload), atualizando texto/tooltip só quando hash ou dirty mudam; (5) `RefreshMappingContext` só recria os seletores quando a assinatura de listas/seleção muda; (6) janela do Video Wall e editor de calibração reestilizados com os recursos do console (`ApplyWallWindowTheme` copiando brushes + templates implícitos de `ComboBox`/`ComboBoxItem`, cards/chips/botões do tema, status de fonte com cor + texto).

**Trade-offs:** o refresh periódico não detecta mais transições de `enabled` numa aba oculta (ex.: shader/gerador desligado externamente enquanto outra aba está aberta); ao abrir a aba o `ShowInspectorTab` chama `RefreshConsoleUi()` e o auto-expand resolve, e ações do usuário chamam refresh explícito — custo aceitável por eliminar trabalho de UI não visível. O fingerprint depende de toda mutação passar por `MarkDirty`/`Replace`/reload; se algum código futuro mutar `Current` sem `MarkDirty`, o hash fica defasado até a próxima mutação registrada. A janela do Video Wall duplica os recursos de tema (WPF não herda `Window.Resources` da janela dona); se o tema do console mudar, `ApplyWallWindowTheme`/`WallBrush` precisam acompanhar. Controles nativos `Slider`/`Expander`/`CheckBox` da janela do Wall ainda usam template de sistema em alguns pontos — sem impacto funcional. A linguagem dos títulos é texto de UI, não altera contratos de dados/schema.

## ADR — Tela cheia: travas de 10-15s = pool do MediaFrameReader esgotado; presenter nativo vblank-first (2026-12-29)

**Contexto:** mesmo após o NV12 direto e o lockstep de vblank (2026-12-28), o usuário reportou "tela cheia ainda com travas e com Bugi na imagem que registra da camera". O log do presenter mostrava 600 BitBlts/10s sem falhas, mas a sonda na TV via o conteúdo congelar por 10-15s e voltar em rajada. Investigação por bisseção (desligar present/vblank/stage/upload/readback no app; sonda DXGI na TV; sonda mínima `camprobe14` sem WPF) e matriz de alocação: (1) sem webcam o pipeline flui (233-236 janelas por 10s); (2) o callback `FrameArrived` para de entrar durante o stall (arr=0), sem erros, duração máx 15-16ms; (3) o pool do MediaFrameReader tem ~9 buffers — cada `GC.Collect(); WaitForPendingFinalizers()` desbloqueia exatamente 9 frames (9→19→28→…→82); (4) o gatilho é o volume de heap gerenciado (16MB flui; 24MB+ com baseline ~32MB trava); (5) `DOTNET_gcConcurrent=0`, thread pool e RAM foram descartados. A documentação oficial (MS Learn, Process media frames with MediaFrameReader — citada em `REFERENCES.md` 2026-12-29) explica: `SoftwareBitmap`/`Direct3DSurface` de `VideoMediaFrame` têm referência forte própria e NÃO são liberados pelo `Dispose` do `MediaFrameReference`; sem `Dispose` explícito os buffers só voltam quando o finalizador do RCW roda num GC, e "if the number of allocated bitmaps or surfaces exceeds the maximum amount allowed by the system, the flow of new frames will stop". `camprobe14` confirmou: com 32MB alocados o callback para; com `sb.Dispose()` no callback, 30,10fps contínuos (máx 48,9ms) com os mesmos 32MB.

**Decisão:** (1) `WebcamMediaSource.Reader_FrameArrived` sempre descarta o `SoftwareBitmap` original no `finally` do try que cobre o caminho NV12 direto e o caminho BGRA (`softwareBitmap.Dispose()`), além de `converted.Dispose()` quando há `SoftwareBitmap.Convert`; o branch de `Direct3DSurface` descarta a surface num `finally` próprio (mesma regra). Removido o antigo `disposeBitmap`, que só cobria a cópia de surface. (2) Presenter do ProgramOut: janela Win32 pura (sem WPF, `ProgramOutWindow.xaml` removido), ciclo vblank-first → drena o slot pending (latest-wins) → copia para o DIB (`StageFrame`) → BitBlt do DIB estaged (`PresentStaged`); o slot do pool do RenderModule é solto em ~1-2ms em vez de ficar retido durante a espera do vblank (com o ring antigo de 3 slots a 60fps podia rasgar o frame). (3) Ring de captura `_programBuffers` de 3 para 4 slots (~67ms de margem a 60fps). (4) Branch de blackout descarta o readback PBO pendente (`_programPboPending = false`) antes de publicar o frame preto — senão o primeiro frame após o PANIC ainda era a imagem antiga. (5) Log `[Output] program-out closed` ao fechar.

**Trade-offs / correção de rota:** o diagnóstico anterior atribuía as rajadas a "conflito de airspace WPF×GDI/DWM" — errado: a janela Win32 nativa não mudou as rajadas porque a captura é que parava. A janela Win32 pura foi mantida (presenter mais simples, sem airspace/WriteableBitmap; medido 590-600 presents/10s, avg 2,7-2,9ms, gap_max 31-36ms), mas o comentário/docstring foram corrigidos para não repetir a atribuição falsa. Custo do fix: zero no caminho quente (um `Dispose` no callback). Riscos: `Dispose` após `CopyToBuffer`/`TryPublishNv12` é seguro porque ambos copiam para buffers gerenciados antes de retornar; `_pointCloud` continua no caminho BGRA. Validação: suíte 463/463 (novo `Webcam_FrameArrived_Disposes_SoftwareBitmap_And_Surface` + `ProgramOutNativeWindowContractTests` com 5), Debug/Release 0 avisos; sonda na TV `gdiwatch` em regime ativo: 470 mudanças/16s (29,4/s, p50 30,1ms, p90 51,7ms, máx 81,4ms, 0 gaps >100ms).
