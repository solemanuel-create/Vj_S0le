# AI_HANDOFF.md

Continuidade entre sessoes de desenvolvimento. **Leia isto antes de continuar.**

---

## Sessao Atual

| Campo | Valor |
|-------|-------|
| **Data/Sessao** | 2026-12-04 |
| **Fase Atual** | Fase 1 — Motor Basico, Gate 1 aberto; Fase 0/Gate 0 concluidos |
| **Branch** | `solemanuel-create-gate-1-implementation` |
| **Status** | Windows CI passou com setup-dotnet v6 no [run 47332746096](https://github.com/solemanuel-create/Vj_S0le/actions/runs/47332746096). Gate 1 permanece aberto: SharpGL/FBO ficou em 33,9 FPS Intel e 49,89 GTX; GLWpf passou buckets em duas runs Intel, mas falhou na GTX no smoke instrumentado mais recente (57,39–62,67). Preferencia temporaria foi restaurada ao estado ausente |

## Regras de acompanhamento

- Informar a fase atual e o estado do Gate em cada atualizacao de progresso.
- Marcar fases como **Concluidas** somente quando todos os criterios e Gates tiverem evidencia verificavel; atualizar a tabela do README, o plano da fase e este handoff.
- Fase atual de trabalho: Fase 1 — Motor Basico, Gate 1 aberto. Fase 0/Gate 0 foram concluidos; Fase 2 tambem tem roundtrip UI/manual pendente. Codigo de fases seguintes pode existir, mas nao declarar conclusao nem avancar formalmente enquanto o Gate 1 estiver aberto.
- CI (2026-12-04): workflow Windows/.NET 9 passou no [run inicial 47332116128](https://github.com/solemanuel-create/Vj_S0le/actions/runs/47332116128) e novamente com `actions/setup-dotnet@v6` no [run 47332561035](https://github.com/solemanuel-create/Vj_S0le/actions/runs/47332561035), ambos com restore e build Release. O segundo run nao teve aviso de deprecacao do Node 20. Fontes: [GitHub: Building and testing .NET](https://docs.github.com/en/actions/tutorials/build-and-test-code/net) e [Microsoft .NET support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core).
- O projeto ainda tem target `net9.0-windows10.0.22621`; .NET 9 saiu de suporte em 2026-11-10. Migrar para .NET 10 LTS antes do release; o workflow atual usa SDK 9 para corresponder ao target existente.

---

## O Que Foi Feito

### Fase 0 - Fundacao (concluida; Gate 0 aprovado)
- Estrutura, docs, `.gitignore`, `LICENSE`, stack C#/.NET9/WPF/SharpGL.

### Fase 1 - Motor Basico (implementada; Gate 1 parcialmente validado)
- WPF + SharpGL OpenGLControl (FBO, Manual).
- Loop de render com `DispatcherTimer` na prioridade Render, acumulador de fase a 60 Hz e `DoRender()` manual.
- `IModule`, `ModuleManager`, `FileLogger`, `FrameTimer`, `RenderModule`.
- Smoke harness + `tools/smoke-phase1.ps1`.

### Fase 2 - Projetos (implementada parcialmente; Gate 2 com roundtrip UI/manual pendente)
- `Project/ProjectDocument.cs`: schema JSON `schema_version=1`, settings/scenes/metadata, `System.Text.Json`.
- `Project/ProjectStore.cs`: save/load com escrita atomica, validacao, backup rotativo (5), recovery por backup, migracao vN->current (hook).
- `Project/ProjectModule.cs`: modulo IModule com autosave 30s, dirty/debounce, save no shutdown, API `SaveNow/Reload/MarkDirty`.
- `MainWindow` integra ProjectModule, botoes Marcar/Salvar projeto, smoke arg `--smoke-project-roundtrip`.
- `tools/phase2-project-tests.ps1`: roundtrip + corrupcao/recovery.

---

## Evidencias de Verificacao

**[EXECUTADO]** `dotnet build Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release` -> 0 erros, 0 avisos.

**[EXECUTADO]** Smoke Fase 1/2 app: `--smoke-seconds 8 --smoke-project-roundtrip --smoke-exit --no-dialog`  
- `project roundtrip ok`, `project_health=Healthy`, `render_health=Healthy`, `shutdown clean`.

**[EXECUTADO]** `tools/smoke-phase1.ps1 -Iterations 3 -SmokeSeconds 5 -Configuration Release` -> **ALL OK**.

**[EXECUTADO nesta continuacao]** Build Release -> **0 erros, 0 avisos**. Smoke direto com falha simulada aos 2 s -> log `[FAIL] Render update`, processo exit 0, `render_health=Healthy` e `shutdown clean`.

**[EXECUTADO nesta continuacao]** Smoke de 60 s em 1280×720 -> `fps_avg=59.96`, min `58.12`, max `61.75` em 59 amostras. Soak de 90 s em 1280×720 -> `fps_avg=59.99`, faixa `57.98–62.40`. Em 90 s, contagens OS estabilizaram de 5 a 90 s: 16–21 threads, 693–697 handles, 212,3–218,9 MB; exit 0 e `shutdown clean`. Smoke FBO acelerado em viewport confirmado de 1920×1080 (janela sem moldura, tela 1920×1080) -> `fps_avg=37.79`, min `33.97`, max `43.10`, 59 amostras, `render_call_avg_ms=12.39`, max `53.92`; Intel UHD / OpenGL 4.6.0, exit 0 e `shutdown clean`. A alternativa `DIBSection` foi medida duas vezes: 57.12 FPS (41.74–64.33) e 59.97 FPS (56.80–63.21), mas usa `GDI Generic` / OpenGL 1.1.0 por software, portanto nao substitui o provider FBO acelerado. O source SharpGL 3.1.1 confirma `gl.ReadPixels` do FBO para DIBSection antes da apresentacao WPF; uma tentativa de remover clear depth/stencil nao melhorou (37.58 FPS) e foi revertida. `UseWriteableBitmapForRendering` nao pode ser configurada por XAML com a DLL instalada (MC3072); a tentativa foi revertida. Dois processos preexistentes ficaram sem janelas e com working set abaixo de 0,5 MB; valores de CPU nao foram obtidos nesta verificacao, e eles nao foram encerrados.

**[EXECUTADO nesta continuacao]** GTX 1650 testada em viewport 1920×1080, com preferencia Windows de alto desempenho aplicada temporariamente ao executavel de smoke e restaurada em seguida. Tres smokes de ~60 s no FBO usaram OpenGL 4.6.0 NVIDIA 621.14 / `NVIDIA GeForce GTX 1650/PCIe/SSE2`: medias 59.66, 59.66 e 57.36 FPS; min/max combinados 47.25–64.17, portanto Gate 1 segue aberto. No ultimo teste, `draw_callback_avg_ms=0.04`, max `9.74`, enquanto `render_call_avg_ms=9.26`, max `56.64`; a maior parte do custo fica fora do callback de desenho da aplicacao, compatível com readback/apresentacao SharpGL/WPF. Os tres processos terminaram com `shutdown clean`. `nvidia-smi` mostrou 17–25% de uso da GTX e 266–440 MiB de memoria durante as verificacoes; nao foi possivel certificar a GPU totalmente ociosa.

**[EXECUTADO nesta continuacao]** Harness isolado OpenTK.GLWpfControl atualizado para desenhar uma textura BGRA estatica de 320×180 em quad fullscreen, com overlay WPF e pacing de 60 Hz. Build Release: 0 avisos/erros; smoke final de 5 s na Intel UHD: 59.90 FPS (58.90–60.97). Runs de 60 s em viewport confirmado de 1920×1080: Intel UHD / OpenGL 4.5.0, media 59.99 FPS e buckets 59.15–60.84; GTX 1650 / NVIDIA 621.14, media 60.00 FPS e buckets 58.83–60.91; ambos exit 0. A preferencia de alto desempenho do executavel foi restaurada. Estes sao callbacks de render do harness, nao validacao da aplicacao nem de apresentacao efetiva. `nvidia-smi` indicou 29% de uso antes do run GTX e os processos preexistentes nao foram encerrados, portanto a ausencia de carga concorrente nao esta certificada.

**[EXECUTADO nesta continuacao]** O harness agora referencia a aplicacao para reutilizar `MediaModule`, `ImageMediaSource`, `ModuleManager` e `FrameTimer`; `OpenTkRenderModule` e um port isolado das operacoes de textura/aspect-fit do renderer. Nao instancia a `MainWindow` de producao nem o `RenderModule` SharpGL. Build Release passou com 0 avisos/erros; smoke Intel de 5 s: 59.97 FPS (59.66–60.22). Quatro runs de 60 s em 1920×1080: Intel media 60.00 nos dois, ranges 44.91–67.65 e 59.25–60.72; GTX media 59.99, ranges 57.95–61.86 e 58.90–61.32. As repeticoes ficaram dentro de 58–62, mas os primeiros outliers nao se repetiram; nao concluir estabilidade de producao. Testes terminaram exit 0; a preferencia por GPU de alto desempenho foi restaurada. `nvidia-smi` registrou 0% antes e 12–15% depois dos runs GTX; isso nao certifica ausencia de carga durante a medicao.

**[EXECUTADO nesta continuacao]** Integrado `OpenTkRenderModule` como caminho opt-in da `MainWindow` via `--renderer=glwpf`; SharpGL permanece padrao. Novo `--smoke-size=1920x1080` usa janela sem moldura e registra `GetClientRect` e viewport. Build Release passou com 0 avisos/erros. Smoke GLWpf de 8 s em 1920x1080 teve 59.93 FPS (59.29–60.58), simulou falha de render isolada (`render_health=Healthy`) e encerrou limpo. Smoke de midia confirmou PNG/JPG/MP4, mas bloqueia sincronamente o dispatcher e nao foi usado para FPS. Smoke SharpGL padrao de 5 s a 1920x1080 teve 35.14 FPS (33.61–37.10). Smokes opt-in de 60 s: Intel 59.99 (59.28–60.69); GTX primeira rodada 59.99 (57.67–62.25), repeticao 59.99 (59.20–60.80); cliente/viewport 1920x1080 e shutdown limpo. Uma rodada GTX falhou as amostras 58–62; as demais passaram. GPU estava 0% antes das duas rodadas GTX e 15–35% depois, sem medicao durante; ausencia de carga concorrente nao certificada. Preferencia por GPU de alto desempenho restaurada.

**[EXECUTADO nesta continuacao — carga concorrente]** Harness GLWpfControl fullscreen 1920x1080 (`--seconds 75`) iniciou 5 s antes da MainWindow real, tambem fullscreen 1920x1080; ambos renderizaram na Intel UHD / driver 32.0.101.7088. MainWindow: 60,7 s, media 59,96 FPS, 60 buckets de 1 s entre 55,91 e 64,50; viewport/cliente 1920x1080, `render_health=Healthy`, exit 0, `shutdown clean`. Harness: 75 s, media 60,00 FPS, buckets 56,57–63,27, exit 0. CPU total media 29,6%, pico 47%. `nvidia-smi` observou apenas a GTX 1650 (media ~0,06%, max 2%); nao mede a GPU Intel que os dois processos usaram. As janelas se sobrepuseram e nao houve captura visual; nao se pode afirmar carga GPU Intel/composicao efetiva. Gate segue aberto por buckets fora de 58–62 e falta da rodada GTX controlada. Os dois processos `Vj_S0le_0` que ja estavam ativos antes do teste nao foram encerrados.

**[EXECUTADO nesta continuacao — telas separadas]** Carga concorrente sem sobreposicao: MainWindow real em 1920×1080 na secundaria (`x=-1920,y=0`) e harness em 1920×1080 na principal (`x=0,y=0`), ambos Intel UHD / driver 32.0.101.7088. MainWindow: media 42,60 FPS, buckets 33,95–51,87; harness: media 59,38, buckets 53,29–70,44. Ambos encerraram com exit 0; MainWindow `shutdown clean`. Apos isso, smoke isolado na secundaria: 60,0 s, viewport/cliente 1920×1080, media 59,99 FPS, buckets 55,55–64,64, OpenGL 4.5.0 / Intel UHD, exit 0 e `shutdown clean`. Verificacao visual confirmou viewport, overlay e controles na segunda tela. O sampler externo excedeu a janela do smoke (CPU medio 32,8%, max 64%, nao atribuivel apenas ao app). Consulta DXGI mapeou os contadores 3D do processo: LUID `0x00000000_0x00013ABF` = Intel UHD e `0x00000000_0x00013EED` = GTX 1650; 16 amostras/adaptador deram medias de 26,4% (max 30%) e 20,9% (max 48%), respectivamente. Isso confirma atividade nos dois adaptadores, mas nao identifica quanto corresponde ao render OpenGL versus composicao/interoperabilidade. O smoke teve media perto de 60, mas nao estabilidade em 58–62; Gate 1 continua aberto.

**[EXECUTADO nesta continuacao — carga concorrente GTX + Intel]** MainWindow real em `--renderer=glwpf`, 1920×1080 na secundaria, com preferencia Windows de alto desempenho aplicada temporariamente apenas ao executavel isolado. OpenGL 4.6.0 / NVIDIA 621.14 / GTX 1650 confirmado no log; 60,7 s, 3.653 frames, media 59,99 FPS e 60 buckets de 1 s entre 59,17 e 60,73. A captura confirmou cena, overlay e controles; `shutdown clean`. Harness 1920×1080 na tela principal usando Intel UHD mediu 75 s, media 60,00 FPS, buckets 55,43–64,20; sobreposicao com o smoke da aplicacao por aproximadamente 58 s. Preferencia original ausente restaurada para ausente. Log da aplicacao: `%TEMP%\Vj_S0le_0-Gate1-GTX-20261203\app\logs\session-20261203-210736.log`; harness: `tools/glwpfcontrol-benchmark/bin/Release/net9.0-windows10.0.22621/benchmark-20261204-000834.log`. A coleta de GPU Engine por PID falhou por amostra invalida; nao ha percentuais de GPU confiaveis para esta rodada. CUDA Toolkit 13.4.92 e CUDA UMD 13.5 estao disponiveis, mas o renderer usa OpenGL e nao CUDA; CUDA nao ajuda este caminho de renderizacao atualmente. Resultado positivo para a aplicacao GTX sob carga, insuficiente para fechar Gate 1: o harness Intel teve outliers, SharpGL continua padrao e faltam repeticoes isoladas/Intel.

**[PESQUISA CUDA / GTX 1650 — 2026-12-03]** Consulta local `nvidia-smi --query-gpu=name,compute_cap,memory.total,driver_version --format=csv,noheader` confirmou GTX 1650, CC 7.5, 4096 MiB e driver 621.14; UMD reporta CUDA 13.5 e `nvcc --version` CUDA Toolkit 13.4.92. `nvbandwidth`, `deviceQuery` e `bandwidthTest` nao estao instalados, e nao foi executado kernel CUDA; nao ha resultado local de throughput. A pesquisa NVIDIA indica que CUDA/OpenGL interop exige registrar/mapear recursos e sincronizar o acesso; `bandwidthTest` foi removido do CUDA Samples 12.9 e o repositorio recomenda `nvbandwidth`, enquanto `simpleGL` e um exemplo de interop. Como o projeto atual nao tem dependencia nem kernel CUDA, isso nao acelera automaticamente o renderer OpenGL; priorizar Gate 1 e so prototipar CUDA para um efeito de midia concreto, medindo kernel + interop + apresentacao. Fontes estao listadas na secao CUDA do README e no plano da Fase 1.

**[EXPERIMENTO REVERTIDO]** Descartar backlog de fase com `% 1.0` apos stalls piorou um smoke GTX de 60,9 s para 52.03 FPS (42.92–56.30), com `DoRender` maximo de 61.89 ms. A mudanca foi revertida; o acumulador anterior permanece.

**[EXECUTADO nesta continuacao]** Falha simulada aos 2 s -> `[FAIL] Render update` registrada, `render_health=Healthy`, exit 0 e `shutdown clean`.

**[OBSERVACAO]** Uma execucao anterior de `tools/smoke-phase1.ps1 -Iterations 10 -SmokeSeconds 5` teve uma saida nativa `-805306369` sem marcador de shutdown. A repeticao direta, com PID rastreado, passou 10/10; a falha anterior nao foi reproduzida e permanece sem causa confirmada.

**[CORRIGIDO nesta continuacao]** `RenderModule.Shutdown()` nao suprime mais falhas ao liberar a textura OpenGL; elas propagam para o `ModuleManager` registrar como falha de shutdown.

**[NAO CONFIRMADO nesta continuacao]** O resultado final de `tools/phase2-project-tests.ps1`, iniciado em uma continuacao anterior, nao foi localizado; conferir os logs antes de fechar o Gate 2.

**[NAO EXECUTADO / PENDENTE]**
- Teste dedicado de autosave: perda maxima < 30s.
- Teste UI/manual guiado: criar -> salvar -> fechar -> abrir = estado identico.
- O gargalo do caminho FBO acelerado SharpGL continua sem correcao local segura: na Intel UHD dois runs de 60 s ficaram em ~33,9 FPS; na GTX o run instrumentado ficou em 49,89 FPS (buckets 35,46–62,92). Provider customizado/PBO exigiria controle SharpGL forkado. GLWpfControl nao foi promovido.
- Das duas runs GTX anteriores, uma passou e uma falhou; a rodada instrumentada mais recente tambem falhou (57,39–62,67). Repeticoes adicionais requerem nova autorizacao para preferencia temporaria por app; sempre restaurar ao estado anterior, que foi verificado como ausente.
- A instrumentacao do smoke registra agora percentis e cauda dos intervalos entre inicios de callbacks de frame. Isso mede temporizacao do loop, nao apresentacao fisica; usar em repeticoes comparaveis sem afirmar que distingue scheduler, compositor ou GPU.
- Fazer soak adicional se for necessario comprovar estabilidade longa: o smoke de 90 s teve amostras marginais fora de 58–62, apesar da media de 59,99.
- CI GitHub Actions.
- Migrar do .NET 9 para .NET 10 LTS antes do release; a política Microsoft registra fim de suporte do .NET 9 em 2026-11-10: https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core.

---

## Diagnostico de camera (2026-12-04)

- Build Release isolado em `%TEMP%`: 0 avisos/erros. Smoke de 8 s: `project_roundtrip=ok`, render e projeto saudaveis, `shutdown clean`; amostras de FPS variaram de 56,99 a 61,98, portanto este smoke curto nao e evidencia para Gate 1.
- `Get-PnpDevice -Class Camera -PresentOnly` encontrou `HD User Facing` e `EOS Webcam Utility`, ambos `OK`; nenhum dispositivo Kinect apareceu na busca por nome. Inventario PnP confirma presenca, nao acesso a frames.
- `WebcamMediaSource` agora aceita `webcam:<nome ou device ID>` e `--smoke-webcam-device` seleciona um dispositivo sem trocar a camera padrao do Windows. O smoke espera frames assincronamente para nao bloquear o dispatcher e registra resolucao/tempo ate o primeiro frame.
- Captura real da integrada: `HD User Facing`, 1280x720, textura webcam enviada ao renderer, primeiro frame em 722 ms, exit 0 e `shutdown clean`. O smoke de 20 s teve media 58,22 FPS (54,87–61,98) em viewport 1264x681.
- Captura real da EOS: `EOS Webcam Utility`, 1280x720, textura enviada ao renderer, primeiro frame em 488 ms, exit 0 e `shutdown clean`. O smoke de 20 s teve media 53,34 FPS (48,53–57,99), tambem em viewport 1264x681. Os processos preexistentes `Vj_S0le_0` continuaram ativos durante os testes; estes resultados sao funcionais, nao isolados, e nao medem latencia ponta-a-ponta nem satisfazem Gate 1.
- A medicao de latencia camera->tela, o teste de desconexao/reconexao e o desempenho de midia seguem pendentes. Kinect nao foi encontrado e permanece para a Fase 16.

## Repeticao de Gate 1 (2026-12-04)

- Aplicacao real com `--renderer=glwpf --smoke-size=1920x1080 --smoke-seconds=60 --smoke-exit --no-dialog`; logs confirmam viewport/cliente de 1920×1080 e shutdown limpo.
- Intel UHD / OpenGL 4.5.0, driver 32.0.101.7088: media 59,99 FPS; 59 amostras entre 59,12 e 60,67. Log: `Vj_S0le_0/Vj_S0le_0/bin/Release/net9.0-windows10.0.22621/logs/session-20261204-091902.log`.
- GTX 1650 / NVIDIA 621.14: primeira execucao media 59,99, faixa 55,76–64,25 (log `session-20261204-092030.log`); repeticao media 60,00, faixa 58,32–61,36 (log `session-20261204-092202.log`). Uma das duas falhou o limite de cada amostra entre 58 e 62.
- Smokes foram sequenciais, nao simultaneos. Preferencia de GPU de alto desempenho foi aplicada somente ao executavel deste worktree nos testes GTX e restaurada ao estado anterior (ausente). Os PIDs preexistentes 7268 e 9912 foram preservados; estavam sem janela, com ~0,21 MB de working set, mas a leitura de CPU estava indisponivel, portanto nao certificar ausencia total de carga.
- Gate 1 continua aberto: SharpGL/FBO permanece padrao e falha a meta; o caminho alternativo ainda precisa de repetibilidade e decisao arquitetural.

## Instrumentacao de intervalos de frame (2026-12-04)

- Build Release passou com 0 avisos/erros. Smokes de 5 s foram publicados sob `%TEMP%\Vj_S0le_0-Gate1-frame-telemetry-20261204`, sem alterar preferencias de GPU; SharpGL e GLWpfControl encerraram exit 0 com viewport 1920×1080 e `shutdown clean`.
- SharpGL: media 34,17 FPS, buckets 32,80–35,39; 166 intervalos entre callbacks, p50 30,584 ms, p95 35,877 ms, p99 38,454 ms e maximo 39,863 ms. GLWpfControl: media 59,86 FPS, buckets 59,66–60,20; 293 intervalos, min 7,350 ms, p50 14,063 ms, p95 27,543 ms, p99 28,296 ms e maximo 28,966 ms; 97 intervalos acima de 17,24 ms e 194 abaixo de 16,13 ms.
- Isso confirma que buckets/medias proximos de 60 podem ocultar intervalos irregulares entre callbacks, mas o smoke e curto e nao foi executado na condicao de teste da GTX. A metrica registra inicios de callbacks de render, nao frames apresentados de forma independente, e nao identifica se scheduler, composicao WPF ou GPU causaram os intervalos.
- Nenhuma correcao local segura do provider FBO foi encontrada: o controle SharpGL nao expoe injecao de provider; PBO exigiria controle customizado/fork. Manter SharpGL como padrao e GLWpfControl experimental ate validacao suficiente.

## Repeticao instrumentada de 60 s em Intel (2026-12-04)

- Sem alterar preferencia de GPU, smokes a 1920×1080 selecionaram OpenGL Intel UHD / driver 32.0.101.7088, cliente e viewport confirmados, exit 0 e `shutdown clean`. O primeiro par sem coleta simultanea de carga foi executado por PIDs SharpGL 29532 e GLWpf 23688; o par com amostragem de carga foi SharpGL PID 4500 e GLWpf PID 26872. Todos terminaram normalmente. PIDs preexistentes 7268 e 9912 foram preservados.
- SharpGL log `%TEMP%\Vj_S0le_0-Gate1-frame-telemetry-20261204\logs\session-20261204-094247.log`: 60,8 s, 59 buckets, media 33,91 FPS, faixa 31,97–36,49; 2.058 intervalos, p50 30,428 ms, p95 36,271, p99 38,236, max 47,052; DoRender media 13,95 ms/max 28,30. GLWpf log `...\session-20261204-094350.log`: 61,0 s, 60 buckets, media 59,99 FPS, faixa 59,13–60,72 (todos passam); 3.654 intervalos, p50 14,122 ms, p95 26,106, p99 27,677, max 53,520; dois intervalos excederam 33,33 ms.
- Carga amostrada por WMI em 26–27 pontos por run, cadencia media 2,38 s: CPU total 30,6% medio/max 43% no SharpGL e 35,6%/59% no GLWpf. GPU Engine 3D por PID: Intel LUID `0x00000000_0x00013ABF` medio/max 30,4%/36% e 45,2%/50%, respectivamente; NVIDIA LUID `0x00000000_0x00013EED` ficou em 0% nas amostras. As amostras sao esparsas, nao provam ambiente ocioso e nao substituem medicao de frames apresentados. CSVs: `%TEMP%\Vj_S0le_0-Gate1-frame-telemetry-20261204\load-sharpgl-4500.csv` e `load-glwpf-26872.csv`.
- Conclusao: GLWpf passou esta repeticao de 60 s na Intel sob carga observada, mas os intervalos entre callbacks seguem irregulares. Esta rodada, isoladamente, nao aprova o Gate; resultados GTX atualizados estao na secao seguinte. Sem verificacao visual nesta rodada.

## Repeticao instrumentada de 60 s na GTX 1650 (2026-12-04)

- Preferencia `GpuPreference=2` aplicada somente a `%TEMP%\Vj_S0le_0-Gate1-frame-telemetry-20261204\Vj_S0le_0.exe`, sob autorizacao direta para estes dois smokes, e restaurada a ausente em `finally`; leitura posterior confirmou valor ausente. Nenhuma outra preferencia foi alterada. PIDs SharpGL 34432 e GLWpf 34260; ambos exit 0 e `shutdown clean`; preexistentes 7268/9912 preservados.
- NVIDIA GTX 1650 / driver 621.14, viewport e cliente 1920×1080. SharpGL log `%TEMP%\Vj_S0le_0-Gate1-frame-telemetry-20261204\logs\session-20261204-101649.log`: 60,8 s, 59 buckets, media 49,89 FPS, faixa 35,46–62,92; 3.020 intervalos, p50 16,737 ms, p95 32,781, p99 35,950, max 42,587; `DoRender` media 10,14 ms/max 25,28. GLWpfControl log `...\session-20261204-101753.log`: 60,0 s, 59 buckets, media 59,96 FPS, faixa 57,39–62,67 (falhou 58–62); 3.595 intervalos, p50 14,165 ms, p95 28,072, p99 29,091, max 73,181; 3 intervalos >33,33 ms.
- Carga WMI esparsa: 25 amostras SharpGL (periodo medio 2,55 s, maximo 5,13 s), 26 GLWpf (2,42 s); CPU total media/max 47,9%/72% e 48,9%/83%. GPU Engine 3D do processo no LUID NVIDIA `0x00000000_0x00013EED`: SharpGL 20,8% medio/38% max em 24 valores validos; GLWpf 27,2%/39% em 25 valores; Intel LUID `0x00000000_0x00013ABF` ficou em 0%. As amostras nao certificam carga ociosa nem frames efetivamente apresentados. CSVs: `%TEMP%\Vj_S0le_0-Gate1-frame-telemetry-20261204\gtx-verified-load-sharpgl-34432.csv` e `gtx-verified-load-glwpf-34260.csv`.
- Conclusao: FBO falha claramente; GLWpf obteve media perto de 60, mas dois buckets sairam de 58–62. Gate 1 segue aberto; nova rodada GTX requer nova autorizacao para a preferencia temporaria.
- Analise de buckets: `FrameTimer.Tick()` fecha o sample apos atingir 1 s e zera o acumulador, sem relogio fixo. No log GLWpf GTX os reports duraram 1,000–1,026 s (media 1,012). Os quatro valores fora de 58–62 foram pares 58 frames/1,011 s (57,4 arredondados) + 63/1,005 s (62,7), combinados 60,03 FPS, e 58/1,009 s (57,5) + 63/1,012 s (62,3), combinados 59,88 FPS. Isso mostra que fronteiras de sample contribuem aos outliers, sem provar temporizacao de frame uniforme. O controle recebeu 4.499 callbacks (~75/s) e processou 3.596 frames (~59,9/s); intervalos p95 28,072 ms, max 73,181 ms, tres >33,33 ms. Nao ha base para alterar pacing ainda; manter criterio 58–62 e Gate aberto. Diagnostico futuro: comparar com buckets fixos de parede como metrica adicional, sem substituir a atual.

## Criterios de Gate

### Gate 0
- [x] README atualizado
- [x] DECISIONS stack confirmada
- [x] Build Release OK
- [x] Clone limpo + build (workspace)
- [x] CI passa ([run 47332116128](https://github.com/solemanuel-create/Vj_S0le/actions/runs/47332116128))

### Gate 1
- [x] Loop compila/roda
- [x] FPS dentro de 60±2 em 1280x720 por 60 s (media 59,96; faixa 58,12–61,75)
- [ ] FPS dentro de 60±2 em 1920x1080 no renderer padrao (FBO Intel UHD: 37,79 historicos e 33,89–33,91 nos dois runs recentes; GTX 49,89 no ultimo, buckets 35,46–62,92). GLWpfControl passou nos buckets de duas rodadas Intel (59,12–60,67 e 59,13–60,72), mas callbacks tiveram caudas longas; na GTX uma repeticao passou (58,32–61,36) e duas falharam (55,76–64,25 e 57,39–62,67).
- [x] Falha simulada isolada
- [x] 10 open/close shutdown limpo (smoke direto, 5 s cada)
- [x] Threads/handles observados por 90 s; contagens estaveis apos inicializacao
- [ ] Atingir FPS-alvo em 1920x1080 no caminho padrao e demonstrar repetibilidade. SharpGL/FBO falha na Intel e GTX; GLWpfControl passou os buckets em duas rodadas Intel, mas falhou em duas de tres rodadas GTX, e os intervalos entre callbacks permanecem irregulares.

### Gate 2
- [x] JSON parse/serialize valido
- [x] Recovery de corrupcao por backup
- [x] Backup rotativo
- [x] Schema versionado
- [ ] Roundtrip UI/manual completo
- [ ] Autosave < 30s comprovado

---

## Decisoes / Observacoes

- Persistencia usa JSON + escrita atomica; backups locais em `projects/backups`.
- Autosave roda no `Update()` do ProjectModule (30s, dirty, debounce 1s).
- Referentes de comunidade foram adicionados ao README (Vorce, awesome-vjing, hydra, ossia score, OpenVJ) como pesquisa, sem acoplamento.
- Pesquisa periodica: no inicio de cada fase, em Gate bloqueado, antes de decisao de arquitetura e ao menos mensalmente enquanto ativo, revisar docs oficiais, upstream, issues/discussoes GitHub e projetos similares. Registrar links, evidencias e incertezas no README/plano da fase; ver a regra no README. A pesquisa do Gate 1 confirmou o readback FBO->DIB->WPF no SharpGL 3.1.1; Khronos PBO e OpenTK.GLWpfControl sao hipoteses, nao solucoes validadas.

---

## Como Compilar / Testar

```powershell
cd "C:\Users\sole8\OneDrive\Documentos\Projeto Padrão\Vj_S0le"
dotnet build Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release
powershell -ExecutionPolicy Bypass -File tools/smoke-phase1.ps1 -Iterations 3 -SmokeSeconds 5 -Configuration Release
powershell -ExecutionPolicy Bypass -File tools/phase2-project-tests.ps1 -Configuration Release
dotnet run --project Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release -- --smoke-seconds 8 --smoke-project-roundtrip --smoke-exit --no-dialog
```

---

## Proximo Passo

1. Avaliar o desenho de uma correcao do FBO (controle SharpGL customizado/fork) ou novos backends; os runs instrumentados demonstram que o caminho padrao falha em ambas as GPUs.
2. Nao promover GLWpfControl: duas runs Intel passaram buckets, mas duas de tres runs GTX falharam; ha evidencias de aliasing dos buckets e de intervalos callback longos. Qualquer nova rodada GTX exige nova autorizacao explicita para preferencia temporaria e restauracao exata (ausente).
3. Revisar ADR-001/ADR-005 somente depois de uma alternativa com repetibilidade documentada. CUDA esta instalado (GTX 1650 CC 7.5), mas nao ha kernel no projeto nem evidencia de ganho para o caminho OpenGL.
4. Manter Gate 1 aberto ate o caminho aprovado atender 60±2 FPS por 60 s em Intel UHD e GTX 1650, com viewport exato, verificacao visual e condicoes de carga documentadas.
5. Confirmar o resultado final de `phase2-project-tests.ps1`, o teste dedicado de autosave e o roundtrip manual guiado; seguir para Fase 3 apos os Gates correspondentes.
