# PHASE 1 — MOTOR BÁSICO — PLAN

**Data Início:** 2026-12-04 (planejado)  
**Status:** Implementada; Gate 1 aberto. Em 2026-12-04, o GLWpfControl integrado passou nos buckets de duas rodadas Intel (59,12–60,67 e 59,13–60,72), mas falhou na GTX no smoke instrumentado mais recente (57,39–62,67); entre tres rodadas GTX, duas falharam e uma passou. Os callbacks tiveram intervalos irregulares; nao houve captura de frames apresentados nesta continuacao. SharpGL/FBO segue muito abaixo do alvo: Intel 33,89–33,91 FPS e GTX 49,89 FPS no run instrumentado. A preferencia temporaria foi limitada ao executavel de teste e restaurada ao estado ausente. Nao trocar o padrao nem fechar o Gate.

---

## 📋 Objetivo

Implementar **janela WPF com OpenGL viewport e Main Loop estável a 60 FPS**, estabelecendo a base para todas as próximas fases.

**Gate de Fase 1:**
- [x] RenderControl abre sem erro (smoke local)
- [ ] Loop roda a 60±2 FPS por 1 minuto em 1920×1080 no caminho padrao (SharpGL: Intel UHD 37,79 FPS historicos e 33,89–33,91 nas duas repeticoes recentes; GTX historica 57,36–59,66 e 49,89 no ultimo run, com buckets 35,46–62,92). No GLWpfControl integrado, duas rodadas Intel passaram nos buckets (59,12–60,67 e 59,13–60,72), mas callbacks tiveram caudas longas; na GTX, uma rodada passou (58,32–61,36) e duas falharam (55,76–64,25 e 57,39–62,67). O FBO continua padrao e falha; nao promover o alternativo ainda.
- [x] FPS log válido (smokes de 60 s e 90 s)
- [x] Falha simulada não derruba core
- [x] Threads/handles observados por 90 s; contagens estaveis apos inicializacao
- [x] AI_HANDOFF.md atualizado

**Evidencia local (2026-12-03):** Build Release sem avisos/erros. A implementacao usa `DispatcherTimer` (prioridade Render, intervalo de 1 ms) e acumulador de fase para limitar `DoRender()` a 60 Hz. Em 1280×720, smoke de 60 s em Intel UHD / OpenGL 4.6.0: media 59,96 FPS, 59 amostras entre 58,12 e 61,75. No FBO acelerado, smoke de 60,7 s com viewport confirmado em 1920×1080: media 37,79 FPS, faixa 33,97–43,10 em 59 amostras; `DoRender()` levou em media 12,39 ms (maximo 53,92 ms). O processo encerrou com `shutdown clean`; o renderer foi Intel UHD / OpenGL 4.6.0. O alvo nao foi atingido.

**Benchmark GTX 1650 (2026-12-03):** Preferencia de GPU do Windows configurada temporariamente para alto desempenho no executavel de teste e restaurada ao final. Tres smokes de ~60 s com viewport confirmado em 1920×1080 usaram OpenGL 4.6.0 / NVIDIA 621.14 / GTX 1650: medias de 59,66, 59,66 e 57,36 FPS; faixa combinada de amostras 47,25–64,17, portanto o gate continua falhando. No smoke instrumentado, o callback `OpenGLDraw` levou em media 0,04 ms (maximo 9,74 ms), contra `DoRender()` em 9,26 ms de media (maximo 56,64 ms), indicando que a maior parte do custo/variacao ocorre fora do callback da aplicacao, no provider/apresentacao. Todas as execucoes terminaram com `shutdown clean`. O uso da GTX variou entre 17–25% durante as leituras e havia atividade de desktop; nao foi uma medicao de GPU completamente ociosa.

**Experimento de pacing (revertido):** Descartar a fase acumulada com `% 1.0` apos atrasos reduziu o smoke GTX de 60,9 s para 52,03 FPS (42,92–56,30), com `DoRender()` medio de 8,17 ms e maximo de 61,89 ms. O comportamento foi revertido; o codigo atual preserva o acumulador anterior.

**Perfil do caminho de apresentacao:** O codigo SharpGL 3.1.1 do provider FBO chama `gl.ReadPixels` para copiar o framebuffer a um DIBSection; `OpenGLControl.DoRender()` converte/apresenta essa imagem no WPF. A alternativa `DIBSection` foi testada duas vezes em 1920×1057 (57,12 FPS e 59,97 FPS), mas reporta `GDI Generic` / OpenGL 1.1.0, ou seja, renderer por software; foi descartada como substituto para o caminho acelerado. Tambem foi tentado configurar `UseWriteableBitmapForRendering` no XAML, mas a DLL instalada nao expoe essa propriedade ao XAML (erro MC3072), e a tentativa foi revertida. O XAML final continua em `RenderContextType=FBO`. Referencias: [FBORenderContextProvider](https://github.com/dwmkerr/sharpgl/blob/v3.1.1/source/SharpGL/Core/SharpGL/RenderContextProviders/FBORenderContextProvider.cs) e [OpenGLControl](https://github.com/dwmkerr/sharpgl/blob/v3.1.1/source/SharpGL/Core/SharpGL.WPF/OpenGLControl.xaml.cs).

**Instrumentacao da repetibilidade (2026-12-04):** O smoke da aplicacao agora registra intervalos entre os inicios consecutivos de `RenderModulesFrame` (`min`, `p50`, `p95`, `p99`, `max`) e contagens de intervalos abaixo de 16,13 ms, acima de 17,24 ms e acima de 33,33 ms. Smokes curtos confirmaram formato e shutdown. As rodadas de 60 s a seguir mostram que buckets perto de 60 nao descrevem a distribuicao dos intervalos do callback; a metrica nao mede frames fisicamente apresentados nem distingue scheduler, composicao WPF ou GPU. Nao ha correcao local segura para o readback FBO: a API WPF SharpGL nao expoe injecao de provider, e substituir o controle ou adicionar PBO implica controle customizado/fork e validacao de composicao. O backend GLWpfControl existente segue experimental, sem promocao do default.

**Runs instrumentados de 60 s em Intel UHD (2026-12-04):** Sem mudar preferencias graficas, dois smokes sequenciais em 1920×1080 selecionaram Intel UHD / driver 32.0.101.7088; cliente e viewport confirmados, ambos exit 0 e `shutdown clean`. O monitor de carga foi amostrado a cada ~2,38 s por WMI; havia atividade substancial de CPU/GPU e os PIDs preexistentes 7268 e 9912 foram preservados (CPU nao disponivel para eles), portanto nao certificar ausencia de carga externa. Para SharpGL (PID 4500; log `%TEMP%\Vj_S0le_0-Gate1-frame-telemetry-20261204\logs\session-20261204-094247.log`): 60,8 s, 59 buckets, media 33,91 FPS e faixa 31,97–36,49; 2.058 intervalos, min 16,370 ms, p50 30,428, p95 36,271, p99 38,236, max 47,052; `DoRender` 13,95 ms medio / 28,30 max. CPU total amostrada 30,6% media / 43% max; uso 3D do processo na Intel (LUID `0x00000000_0x00013ABF`) 30,4% medio / 36% max; GTX (LUID `0x00000000_0x00013EED`) zero nas amostras. Para GLWpfControl (PID 26872; log `...\session-20261204-094350.log`): 61,0 s, 60 buckets, media 59,99 e faixa 59,13–60,72 (todos os buckets dentro do criterio); 3.654 intervalos, min 4,075 ms, p50 14,122, p95 26,106, p99 27,677, max 53,520; 2 intervalos acima de 33,33 ms. CPU total amostrada 35,6% media / 59% max; GPU 3D do processo na Intel 45,2% medio / 50% max; GTX zero. Cada coleta tem 26–27 amostras (cadencia efetiva 2,38 s), nao e telemetria continua nem atesta carga totalmente controlada. CSVs de carga: `%TEMP%\Vj_S0le_0-Gate1-frame-telemetry-20261204\load-sharpgl-4500.csv` e `load-glwpf-26872.csv`. A rodada GLWpf satisfaz uma execucao de 60 s na Intel, nao a repetibilidade entre GPUs; a GTX nao foi selecionada sem alteracao nao autorizada da preferencia. Sem captura visual nesta rodada.

**Runs instrumentados de 60 s na GTX 1650 (2026-12-04):** Com autorizacao explicita, `GpuPreference=2` foi aplicada somente ao executavel temporario `%TEMP%\Vj_S0le_0-Gate1-frame-telemetry-20261204\Vj_S0le_0.exe` e restaurada ao estado ausente, verificado apos os testes. Ambos os processos selecionaram NVIDIA GTX 1650 / driver 621.14, viewport/cliente 1920×1080, exit 0 e `shutdown clean`; PIDs SharpGL 34432 e GLWpfControl 34260. PID preexistentes 7268/9912 permaneceram ativos e intactos. SharpGL (log `%TEMP%\Vj_S0le_0-Gate1-frame-telemetry-20261204\logs\session-20261204-101649.log`): 60,8 s, 59 buckets, media 49,89 FPS, faixa 35,46–62,92; 3.020 intervalos, p50 16,737 ms, p95 32,781, p99 35,950, max 42,587; `DoRender` 10,14 ms medio / 25,28 max. GLWpfControl (log `...\session-20261204-101753.log`): 60,0 s, 59 buckets, media 59,96 FPS, faixa 57,39–62,67 (falha no limite 58–62); 3.595 intervalos, p50 14,165 ms, p95 28,072, p99 29,091, max 73,181; 3 intervalos acima de 33,33 ms. Carga WMI esparsa (~2,55 s SharpGL, max gap 5,13 s; ~2,42 s GLWpf): CPU total media/max 47,9%/72% e 48,9%/83%; processo 3D no LUID NVIDIA `0x00000000_0x00013EED` media/max 20,8%/38% (24 valores validos) e 27,2%/39% (25 validos); Intel LUID `0x00000000_0x00013ABF` permaneceu em 0%. Sem captura visual nesta rodada; telemetria nao atesta carga totalmente controlada. CSVs: `%TEMP%\Vj_S0le_0-Gate1-frame-telemetry-20261204\gtx-verified-load-sharpgl-34432.csv` e `gtx-verified-load-glwpf-34260.csv`. GLWpf falhou esta repeticao GTX; Gate 1 segue aberto.

**Analise do jitter dos buckets GLWpf (2026-12-04):** O codigo `FrameTimer.Tick()` fecha o sample quando o acumulador alcanca 1 s e zera `_accum`, em vez de manter um relogio de buckets fixos. No log GTX com falha, os 59 reports ocorreram em intervalos de parede de 1,000–1,026 s (media 1,012 s). As quatro leituras fora de 58–62 vieram em dois pares adjacentes: 58 frames/1,011 s (57,4 FPS arredondados) seguido de 63/1,005 s (62,7), combinados 121/2,016 s = 60,03 FPS; e 58/1,009 s (57,5) seguido de 63/1,012 s (62,3), combinados 121/2,021 s = 59,88 FPS. Isso evidencia aliasing de fronteira/relatorio como contribuicao importante para os outliers por bucket, nao uma queda sustentada da media. Nao prova que a temporizacao seja uniforme: o callback GLWpf foi chamado 4.499 vezes em 60 s (~75/s), enquanto 3.596 frames (~59,9/s) passaram pelo pacing; os intervalos entre inicios de frame tiveram p95 28,072 ms, max 73,181 ms e tres acima de 33,33 ms. Esses sao inicios de callbacks logicos, nao apresentacao fisica. Portanto, o sampler contribui para os buckets anormais, mas os logs nao isolam a causa dos intervalos longos. O criterio documentado de cada amostra 58–62 permanece inalterado e esta rodada continua falhando. Nao ha correcao de pacing justificada por esta evidencia; para separar melhor no futuro, adicionar buckets fixos de parede como diagnostico paralelo, sem substituir o criterio existente.

**Smokes sequenciais GLWpfControl na aplicacao real (2026-12-04):** todos usaram `--renderer=glwpf --smoke-size=1920x1080 --smoke-seconds=60 --smoke-exit --no-dialog`; os logs confirmam viewport/cliente de 1920×1080 e `shutdown clean`. Intel UHD / OpenGL 4.5.0, driver 32.0.101.7088: 60,0 s, media 59,99 FPS, 59 amostras entre 59,12 e 60,67 (log `Vj_S0le_0/Vj_S0le_0/bin/Release/net9.0-windows10.0.22621/logs/session-20261204-091902.log`). GTX 1650 / NVIDIA 621.14: primeira execucao 61,0 s, media 59,99, 60 amostras entre 55,76 e 64,25 (`session-20261204-092030.log`); repeticao 60,0 s, media 60,00, 59 amostras entre 58,32 e 61,36 (`session-20261204-092202.log`). Todas encerraram com exit 0 e `shutdown clean`. A preferencia Windows de alto desempenho foi aplicada somente ao executavel deste worktree durante cada teste e restaurada ao estado anterior (ausente). Os dois processos preexistentes `Vj_S0le_0` (PIDs 7268 e 9912) permaneceram intactos, sem janela e com working set de cerca de 0,21 MB; nao foi possivel ler CPU, portanto a ausencia total de carga externa nao esta certificada. Uma das duas rodadas GTX falhou a faixa 58–62; Gate 1 permanece aberto.

### Pesquisa externa do gargalo FBO (2026-12-03)

- **SharpGL 3.1.1:** O codigo upstream confirma que `FBORenderContextProvider.Blit` faz `gl.ReadPixels` direto para `DIBSection.Bits` e depois `BitBlt`. `OpenGLControl.DoRender` converte o HBITMAP para `BitmapSource`, aplica `FormatConvertedBitmap` para RGB24 e atualiza `image.Source` a cada frame. O provider `NativeWindow` troca buffers sem esse readback, mas exige um HWND; o `OpenGLControl` WPF cria o contexto com parametro nulo, entao nao e uma troca configuravel por XAML. Fontes: [FBORenderContextProvider.cs](https://github.com/dwmkerr/sharpgl/blob/v3.1.1/source/SharpGL/Core/SharpGL/RenderContextProviders/FBORenderContextProvider.cs), [OpenGLControl.xaml.cs](https://github.com/dwmkerr/sharpgl/blob/v3.1.1/source/SharpGL/Core/SharpGL.WPF/OpenGLControl.xaml.cs), [NativeWindowRenderContextProvider.cs](https://github.com/dwmkerr/sharpgl/blob/v3.1.1/source/SharpGL/Core/SharpGL/RenderContextProviders/NativeWindowRenderContextProvider.cs).
- **Limite de extensibilidade:** `OpenGL.Create` escolhe o provider por `RenderContextType`, `RenderContextProvider` e somente leitura, e o `OpenGLControl` mantem seu objeto `OpenGL` privado. O controle WPF nao oferece um ponto publico para injetar um provider PBO; isso exigiria um controle customizado/fork do SharpGL. Fonte: [OpenGL.cs](https://github.com/dwmkerr/sharpgl/blob/v3.1.1/source/SharpGL/Core/SharpGL/OpenGL.cs).
- **Readback assincrono:** A especificacao Khronos `ARB_pixel_buffer_object` descreve `GL_PIXEL_PACK_BUFFER` e como varios PBOs podem permitir que readbacks ocorram em paralelo com o processamento da CPU. Isso e uma hipotese para prototipo com buffer circular e latencia medida; nao elimina a transferencia final para a imagem WPF. Fontes: [ARB_pixel_buffer_object](https://registry.khronos.org/OpenGL/extensions/ARB/ARB_pixel_buffer_object.txt) e [glReadPixels reference](https://registry.khronos.org/OpenGL-Refpages/gl4/html/glReadPixels.xhtml).
- **Alternativa WPF/OpenGL:** [OpenTK.GLWpfControl](https://github.com/opentk/GLWpfControl) usa `WGL_NV_DX_interop` para compartilhar recursos e afirma suportar composicao WPF em camadas. O [issue #149](https://github.com/opentk/GLWpfControl/issues/149) relata falhas da extensao e de depth/stencil em drivers Intel Xe; o [issue #63](https://github.com/opentk/GLWpfControl/issues/63) relata limite de 60 FPS, com suspeita do caminho `D3DImage`/thread de render do WPF. Sao sinais de risco, nao prova de falha nas GPUs alvo deste projeto.
- **Prototipo local (2026-12-03):** O harness `tools/glwpfcontrol-benchmark` usa OpenTK.GLWpfControl 4.3.6/OpenTK 4.9.4. O baseline inicial sem pacing mediu 66,44 FPS na Intel (58,53–72,04) e 81,77 na GTX 1650 (74,76–89,43); paced, com textura estatica e overlay, ficou em 59,99 FPS na Intel (59,15–60,84) e 60,00 na GTX (58,83–60,91) por 60 s. Depois a aplicacao ganhou um caminho opt-in `--renderer=glwpf`, mantendo SharpGL como padrao. Esse caminho usa `OpenTkRenderModule` dentro da `MainWindow` real, junto com os modulos `Project`, `Media` e `ModuleManager` existentes; o renderer OpenTK porta textura BGRA, quad com aspect-fit e ciclo de vida do `RenderModule`. Build Release: 0 avisos/erros. Smoke funcional de 8 s em 1920x1080: 59,93 FPS (59,29–60,58), falha simulada isolada e `shutdown clean`; smoke media validou PNG/JPG/MP4, mas executa trabalho sincronamente e nao serve para medir FPS. Smoke de 5 s no caminho SharpGL padrao, tambem a 1920x1080, mediu 35,14 FPS (33,61–37,10), sem regressao de selecao do renderer.

**Runs do caminho opt-in GLWpfControl na aplicacao real (2026-12-03):** sem `--smoke-media`, `--renderer=glwpf --smoke-size=1920x1080 --smoke-seconds=60 --smoke-exit --no-dialog` mediu na Intel UHD / driver 32.0.101.7088 media 59,99 FPS (59,28–60,69) por 60 s; viewport e cliente confirmados em 1920x1080, exit 0 e `shutdown clean`. Na GTX 1650 / NVIDIA 621.14, primeira rodada teve media 59,99 mas faixa 57,67–62,25; a repeticao teve 59,99 e faixa 59,20–60,80. A primeira rodada falhou o limite de amostras 58–62, a repeticao passou. `nvidia-smi` estava em 0% antes das duas execucoes GTX, chegando a 15% e 35% depois; sem telemetria de CPU/atividade durante o teste nao certifica ausencia de carga concorrente. A preferencia temporaria Windows de alto desempenho para o executavel foi restaurada. A contagem e do loop da aplicacao, nao captura independente de frames apresentados; falta verificacao visual e repeticoes controladas antes de usar como Gate.

**Execucao com carga concorrente controlada (2026-12-03):** um harness GLWpfControl fullscreen 1920x1080 (`--seconds 75`) iniciou 5 s antes da aplicacao real, tambem fullscreen 1920x1080; ambos selecionaram Intel UHD / driver 32.0.101.7088 e mantiveram loops de render simultaneos. A aplicacao rodou 60,7 s: media 59,96 FPS, 60 buckets de 1 s entre 55,91 e 64,50; viewport/cliente 1920x1080, `render_health=Healthy`, exit 0 e `shutdown clean`. O harness completou 75 s a 60,00 FPS em media, buckets 56,57–63,27 e exit 0. CPU total observada: media 29,6%, pico 47%. `nvidia-smi` mede a GTX 1650, nao a Intel ativa: registrou media ~0,06%, pico 2%, portanto nao e telemetria de carga da GPU usada. As janelas fullscreen se sobrepuseram; os callbacks foram medidos, mas composicao visual e uso da GPU Intel nao foram confirmados. O teste nao satisfaz o limite de todos os buckets 58–62 e nao aprova o Gate; dois processos preexistentes foram deixados intactos.

**Carga concorrente em duas telas (2026-12-03):** aplicacao real em 1920×1080 na secundaria (`x=-1920,y=0`) e harness em 1920×1080 na principal (`x=0,y=0`), sem sobreposicao. Ambos reportaram Intel UHD / driver 32.0.101.7088. Aplicacao: media 42,60 FPS, buckets 33,95–51,87; harness: media 59,38, buckets 53,29–70,44. As duas execucoes encerraram com codigo 0; a aplicacao registrou `shutdown clean`. `nvidia-smi` mede apenas a GTX, nao a Intel; nao foi guardada amostra WMI de GPU alinhada a esta execucao, portanto nao atribuir a queda a um adaptador especifico. A execucao falha o criterio de estabilidade e nao aprova o Gate.

**Smoke isolado na segunda tela (2026-12-03):** `--renderer=glwpf --smoke-size=1920x1080 --smoke-position=-1920,0 --smoke-seconds=60 --smoke-exit --no-dialog`; janela/viewport confirmados em 1920×1080, OpenGL 4.5.0 / Intel UHD / driver 32.0.101.7088. Em 60,0 s: media 59,99 FPS, 59 amostras de 1 s entre 55,55 e 64,64; exit 0 e `shutdown clean`. A verificacao visual confirmou a imagem no viewport, overlay de estado/FPS e controles visiveis na tela secundaria. O sampler externo cobriu 20:56:10–20:57:29, extrapolando o fim do teste; por isso seu CPU medio de 32,8%/pico 64% nao e atribuivel so ao smoke. Os contadores 3D do processo apareceram em dois LUIDs; consulta DXGI nesta continuacao mapeou `0x00000000_0x00013ABF` a Intel UHD e `0x00000000_0x00013EED` a NVIDIA GTX 1650. Nas 16 amostras de cada adaptador: Intel media 26,4% / max 30%; GTX media 20,9% / max 48%. Isso comprova atividade nos dois adaptadores, mas nao separa renderizacao OpenGL de composicao/interoperabilidade WPF. A media atende ao alvo, mas os buckets excedem 58–62; nao e aprovado como rodada estavel nem como teste certificado sem carga.

**Carga concorrente cruzada GTX + Intel (2026-12-03):** a MainWindow real executou `--renderer=glwpf` em 1920×1080 na tela secundaria, com a preferencia Windows de alto desempenho aplicada somente ao executavel isolado de teste. O log confirmou OpenGL 4.6.0 / NVIDIA 621.14 / `NVIDIA GeForce GTX 1650/PCIe/SSE2`, 60,7 s, 3.653 frames, media 59,99 FPS e 60 amostras de 1 s entre 59,17 e 60,73; todas ficaram em 58–62. A captura visual confirmou cena, overlay e controles, e o processo registrou `shutdown clean`. Durante cerca de 58 s, o harness ficou na tela principal em 1920×1080 usando Intel UHD; mediu 75 s, media 60,00 FPS, mas buckets de 55,43–64,20, portanto a carga concorrente nao foi igualmente estavel no harness. Os arquivos sao `%TEMP%\Vj_S0le_0-Gate1-GTX-20261203\app\logs\session-20261203-210736.log` e `tools/glwpfcontrol-benchmark/bin/Release/net9.0-windows10.0.22621/benchmark-20261204-000834.log`. A preferencia anterior do executavel era ausente e foi restaurada para ausente. O sampler de GPU Engine por processo falhou com amostra de contador invalida; nao registrar percentuais de uso GPU para esta rodada. `nvidia-smi` 621.14 reportou CUDA UMD 13.5 e `nvcc --version` CUDA Toolkit 13.4.92; este renderer usa OpenGL, nao CUDA, entao CUDA nao altera nem acelera este teste. O resultado comprova uma rodada GTX positiva sob carga, nao aprova o Gate: o SharpGL padrao continua abaixo da meta, e faltam repeticoes comparaveis sem carga e na Intel.

### Pesquisa de desempenho CUDA / GTX 1650 (2026-12-03)

- Consulta local `nvidia-smi --query-gpu=name,compute_cap,memory.total,driver_version --format=csv,noheader`: GTX 1650, compute capability 7.5, 4096 MiB, driver 621.14. O driver anuncia CUDA UMD 13.5; `nvcc --version` identifica Toolkit 13.4.92.
- O codigo do projeto usa OpenGL via SharpGL/OpenTK; nao ha kernels nem dependencias CUDA. Portanto, estes dados confirmam que a GPU e elegivel para computacao CUDA, mas nao demonstram throughput nem aceleram o renderer atual. `nvbandwidth`, `deviceQuery` e `bandwidthTest` nao estao instalados e nenhum kernel foi medido.
- Para um futuro efeito CUDA, NVIDIA documenta interoperabilidade com OpenGL por registro e map/unmap de buffers/texturas. O custo de registro e a sincronizacao entre CUDA e OpenGL exigem medicao ponta-a-ponta (kernel, interop e apresentacao); benchmark de largura de banda isolado nao representa FPS do app.
- `bandwidthTest` foi removido do CUDA Samples 12.9 por estar desatualizado; o projeto aponta `nvbandwidth` para medir largura de banda. O sample `simpleGL` demonstra CUDA alterando um VBO e OpenGL desenhando-o. Fontes: [CUDA GPUs/Compute Capability](https://developer.nvidia.com/cuda-gpus), [CUDA Compute Capabilities](https://docs.nvidia.com/cuda/cuda-programming-guide/05-appendices/compute-capabilities.html), [CUDA/OpenGL interop](https://docs.nvidia.com/cuda/cuda-programming-guide/04-special-topics/graphics-interop.html), [CUDA Samples Utilities](https://github.com/NVIDIA/cuda-samples/blob/master/cpp/1_Utilities/README.md), [`simpleGL`](https://github.com/NVIDIA/cuda-samples/tree/master/cpp/5_Domain_Specific/simpleGL), [nvbandwidth](https://github.com/NVIDIA/nvbandwidth).
- **Proximo experimento relevante para Gate 1:** repetir `--renderer=glwpf` com 60 s de carga isolada na Intel e GTX e manter SharpGL como baseline. Nao iniciar um benchmark CUDA sem um kernel/efeito que corresponda a uma necessidade real do pipeline de midia.

- **Composicao WPF:** A documentacao Microsoft alerta que copia de superficie e flush podem ser custosos no `D3DImage`, e que exibicao entre adaptadores pode penalizar desempenho. Portanto, `D3DImage` nao e uma correcao direta garantida para o readback OpenGL. Fonte: [WPF and Direct3D9 interoperation](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/wpf-and-direct3d9-interoperation) e [performance considerations](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/performance-considerations-for-direct3d9-and-wpf-interoperability).
- **Decisao para o roteiro (2026-12-03):** Naquela data, o modo opt-in da `MainWindow` real passou uma rodada GTX dentro de 58–62 FPS sob carga concorrente, mas faltava confirmacao equivalente na Intel. Os smokes de 2026-12-04 atualizaram a evidencia: Intel passou uma rodada, enquanto uma de duas repeticoes GTX teve outliers. O caminho SharpGL continua padrao e falha o alvo em 1920×1080; nao aprovar Gate 1 nem trocar o padrao sem repetibilidade. Se o GLWpfControl se mostrar adequado, revisar ADR-001 antes de promove-lo; se nao, estimar separadamente um controle SharpGL customizado com PBO. O issue SharpGL [#192](https://github.com/dwmkerr/sharpgl/issues/192) discute acesso a APIs de framebuffer, mas nao documenta uma solucao de desempenho para este caminho.

Uma tentativa anterior de remover clear de depth/stencil nao melhorou (37,58 FPS, 33,63–60,76) e foi revertida. Dois processos preexistentes permaneceram sem janelas e sem CPU/working set relevantes; nao foram encerrados. Em soak de 90 s a 1280×720, threads/handles/working set estabilizaram apos inicializacao (16–21 threads, 693–697 handles, 212,3–218,9 MB). Smokes curtos terminaram limpos, e a falha simulada foi isolada.

**Validacao visual local:** OpenGL, overlay de FPS/status e controles aparecem corretamente em janela 1280×720 e maximizados em area de conteudo 1920×1057. Para medir a resolucao pedida, a janela foi executada sem moldura e o `GetClientRect` confirmou viewport de 1920×1080. A inicializacao padrao continua 1280×720; em resolucao nativa o caminho acelerado FBO nao atende 60 FPS.

---

## 🛠️ Tarefas Detalhadas

### Tarefa 1.1: Projeto WPF + App Shell

**Deliverable:**
- `App.xaml` — Recursos, estilos, tema escuro
- `App.xaml.cs` — Inicialização, error handling
- `MainWindow.xaml` — Layout com SharpGL.WPF RenderControl
- `MainWindow.xaml.cs` — Code-behind, eventos

**Código esperado:**

```xaml
<!-- MainWindow.xaml -->
<Window>
	<Grid Background="#1E1E1E">
		<glWpf:OpenGLControl x:Name="OpenGLControl"
							Background="#000000"
							MouseDown="OpenGLControl_MouseDown"
							Render="OpenGLControl_Render"/>
		<TextBlock x:Name="FpsText" 
				  Foreground="Lime" 
				  FontSize="12"
				  Margin="10,10,0,0"/>
	</Grid>
</Window>
```

**Critério:**
- Janela abre 1920x1080
- RenderControl renderiza sem erro
- Fundo preto (OpenGL clear)
- FPS text visível no canto

**Tempo estimado:** 2–3 horas

---

### Tarefa 1.2: Main Loop & Frame Timing

**Deliverable:**
- `MainLoop.cs` — Orchestrador de updates
- `FrameTimer.cs` — Cálculo de deltaTime e FPS
- `DispatcherTimer` com prioridade Render, `Stopwatch` e acumulador de fase para limitar o render manual a 60 Hz

**Pseudocódigo:**

```csharp
private void OnRenderTimerTick(object? sender, EventArgs e)
{
	var now = Stopwatch.GetTimestamp();
	if (_previousRenderingTimestamp == 0)
	{
		_previousRenderingTimestamp = now;
		return;
	}

	var elapsed = (now - _previousRenderingTimestamp) / (double)Stopwatch.Frequency;
	_previousRenderingTimestamp = now;
	_renderPhase += elapsed * 60.0;
	if (_renderPhase < 1.0) return;
	_renderPhase -= 1.0;
	GlControl.DoRender();
}
```

**Critério:**
- Amostras de FPS entre 58 e 62 durante 60 segundos
- deltaTime consistente (±5% variance)
- Logging preciso

**Tempo estimado:** 3–4 horas

---

### Tarefa 1.3: IModule Interface & ModuleManager

**Deliverable:**
- `IModule.cs` — Contrato de módulo
- `ModuleManager.cs` — Orquestração de lifecycle
- `CoreModule.cs` — Implementação base

**Interface:**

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
	private List<IModule> modules = new();

	public void AddModule(IModule module) { modules.Add(module); }
	public void RemoveModule(IModule module) { modules.Remove(module); }

	public void InitializeAll()
	{
		foreach (var m in modules)
		{
			try { m.Initialize(); }
			catch (Exception ex) 
			{ 
				Logger.Error($"Module {m.Name} init failed", ex);
				// Module desabilitado, core continua
			}
		}
	}

	public void UpdateAll(double dt)
	{
		foreach (var m in modules)
		{
			if (!m.IsHealthy) continue;
			try { m.Update(dt); }
			catch (Exception ex) 
			{ 
				Logger.Error($"Module {m.Name} update failed", ex);
				// Log, não crash
			}
		}
	}

	public void RenderAll()
	{
		foreach (var m in modules)
		{
			if (!m.IsHealthy) continue;
			try { m.Render(); }
			catch (Exception ex) 
			{ 
				Logger.Error($"Module {m.Name} render failed", ex);
				// Skip frame, continue
			}
		}
	}
}
```

**Critério:**
- Módulo criado e registrado
- Lifecycle chamado corretamente
- Exception em módulo não afeta core

**Tempo estimado:** 2–3 horas

---

### Tarefa 1.4: OpenGL Viewport & Clear

**Deliverable:**
- `RenderModule.cs` — Inicializa OpenGL, gerencia contexto
- Viewport setup (1920x1080)
- Clear buffer a cada frame

**Pseudocódigo:**

```csharp
public class RenderModule : IModule
{
	public string Name => "RenderModule";

	public void Initialize()
	{
		GL.ClearColor(0f, 0f, 0f, 1f);
		GL.Enable(OpenGL.GL_DEPTH_TEST);
		Logger.Info($"OpenGL {GL.GetString(OpenGL.GL_VERSION)}");
	}

	public void Render()
	{
		GL.Clear(OpenGL.GL_COLOR_BUFFER_BIT | OpenGL.GL_DEPTH_BUFFER_BIT);
		// Render commands
	}
}
```

**Critério:**
- OpenGL version >= 4.5
- Viewport renderiza sem erro
- Fundo preto claro

**Tempo estimado:** 1–2 horas

---

### Tarefa 1.5: FPS Counter & Logging

**Deliverable:**
- `Logger.cs` — Sistema de logging (console + arquivo)
- FPS display no canto da janela
- Performance log em `logs/performance.log`

**Formato log:**

```
2026-12-04T13:30:00.123Z [INFO] [RenderModule] OpenGL Version: 4.6
2026-12-04T13:30:00.145Z [DEBUG] Frame: 60.1 FPS, dt=16.65ms
2026-12-04T13:30:00.161Z [DEBUG] Frame: 59.9 FPS, dt=16.68ms
```

**Critério:**
- Log válido por 60 segundos
- FPS visualizado na tela
- Sem erros em loggings

**Tempo estimado:** 2–3 horas

---

### Tarefa 1.6: Isolamento de Falhas & Encerramento Limpo

**Deliverable:**
- `ErrorHandler.cs` — Tratamento global de exceptions
- Teste de falha simulada
- Verificação de vazamento de threads/handles

**Teste Simulado:**

```csharp
// Em Update(), simular erro
if (simulateModuleFailure)
{
	throw new Exception("Simulated module failure");
}
// Core deve continuar, não crash
```

**Verificação de Vazamento:**

```bash
# Process Explorer (SysInternals)
# Abrir app, notar threads/handles
# Fechar 10x
# Verificar se volta para baseline
```

**Critério:**
- 10 open/close cycles
- Threads/handles retornam para baseline
- No dangling resources
- Error tratado gracefully

**Tempo estimado:** 3–4 horas

---

## 📊 Arquitetura esperada

```
Vj_S0le_0/
├─ App.xaml
├─ App.xaml.cs
├─ MainWindow.xaml
├─ MainWindow.xaml.cs
├─ Core/
│  ├─ IModule.cs
│  ├─ ModuleManager.cs
│  ├─ CoreModule.cs
│  ├─ Logger.cs
│  ├─ ErrorHandler.cs
│  └─ FrameTimer.cs
├─ Render/
│  └─ RenderModule.cs
├─ logs/
│  └─ (logs gerados em runtime)
└─ obj/, bin/ (build artifacts)
```

---

## ✅ Critério de Pronto Phase 1

| Item | Status | Verificação |
|------|--------|-------------|
| **Janela abre** | [ ] | XAML inicia 1280x720; viewport/HUD verificados em 1920x1080 nas telas secundaria Intel e GTX; FPS do caminho padrao em tamanho nativo falha |
| **OpenGL inicia** | [x] | Log: OpenGL 4.6.0 Intel UHD e NVIDIA GTX 1650 |
| **Loop roda** | [ ] | 1280x720 passou (59,96); em 1920x1080, SharpGL ficou em 33,89–33,91 FPS Intel e 49,89 FPS GTX no ultimo smoke. GLWpfControl passou nos buckets em duas rodadas Intel (59,12–60,67 e 59,13–60,72); na GTX, uma repeticao passou (58,32–61,36) e duas falharam (55,76–64,25 e 57,39–62,67), apesar da media recente de 59,96. Callbacks tiveram intervalos irregulares; o renderer padrao continua falhando e o alternativo nao e repetivel nas duas GPUs |
| **FPS log válido** | [x] | Smoke adicional de 90 s: media 59,99; faixa 57,98–62,40 |
| **Falha simulada** | [x] | Erro do modulo registrado; render recupera e core continua |
| **No vazamento** | [x] | Amostragem externa por 90 s: contagens estaveis apos inicializacao |
| **Build Release** | [x] | `dotnet build -c Release` sem erros/avisos |

---

## 🚀 Próximos Passos Após Phase 1

- **Phase 2 — Projetos:** Save/Load JSON
- **Phase 3 — Sistema Visual:** Mídia, webcam
- **Phase 4 — Saídas:** Segunda tela
- Continuação até **Phase 7 — MIDI** (MVP completo)

---

## 📚 Referências Técnicas

| Referência | Link |
|-----------|------|
| **WPF Rendering** | https://learn.microsoft.com/en-us/dotnet/desktop/wpf/graphics-multimedia/ |
| **SharpGL** | https://github.com/dwmkerr/sharpgl |
| **OpenGL 4.5 Spec** | https://www.khronos.org/opengl/specs/gl/glspec45.core.pdf |
| **Learn OpenGL** | https://learnopengl.com |

---

## ⏱️ Estimativa Total

| Tarefa | Horas | Acumulado |
|--------|-------|-----------|
| 1.1 WPF Shell | 3 | 3 |
| 1.2 Main Loop | 3 | 6 |
| 1.3 IModule | 2 | 8 |
| 1.4 OpenGL | 1 | 9 |
| 1.5 Logging | 2 | 11 |
| 1.6 Error Handling | 3 | 14 |
| **Total** | | **14 horas** |

**Realista:** 15–18 horas (com debugging, testes, ajustes)

---

## 🔄 Fluxo Git Phase 1

```bash
# 1. Criar branch de feature
git checkout -b feature/phase-1-motor-basico

# 2. Implementar tarefas 1.1 — 1.6
# (commit a cada tarefa completa)

git commit -m "🚀 Phase 1.1: WPF Shell + MainWindow
- App.xaml, App.xaml.cs
- MainWindow.xaml, MainWindow.xaml.cs
- SharpGL.WPF RenderControl
[ESCRITO] Build, não testado em runtime"

git commit -m "🚀 Phase 1.2: Main Loop + Frame Timing
- MainLoop.cs, FrameTimer.cs
- DispatcherTimer + 60 Hz phase accumulator
- 60 FPS target
[PENDENTE] Amostras de 1 s dentro de 60±2 FPS por 60+ segundos"

# ... (commits por tarefa)

# 3. Push branch
git push -u origin feature/phase-1-motor-basico

# 4. Criar PR no GitHub
# (PR description com checklist de Gate 1)

# 5. Review + Merge
git checkout main
git pull
```

---

**Próximo:** Melhorar a repetibilidade do backend selecionado e planejar como substituir/corrigir FBO antes de fechar Gate 1. Os smokes GTX desta continuacao usaram autorizacao especifica para o executavel temporario, com preferencia restaurada; qualquer nova mudanca requer autorizacao propria. Manter o FBO padrao (apesar de falhar) e GLWpfControl experimental ate criterio de repetibilidade, carga e validacao visual serem satisfeitos. Uma correcao de FBO exigiria controle SharpGL customizado/fork; nao ha ajuste pequeno validado.

---

*Plano criado: 2026-12-03*  
*Status: Implementada; Gate 1 permanece aberto para desempenho padrao e repetibilidade em 1920×1080*
