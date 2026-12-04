# Vj_S0le_0

**Plataforma audiovisual modular profissional para VJ, videoarte, videodanca, performance, instalacoes interativas, iluminacao cenica, Video Mapping e cinema ao vivo.**

**Fase de trabalho atual:** Fase 1 — Motor Basico; Gate 1 aberto. Gate 0 foi aprovado apos o Windows CI passar no [run 47332116128](https://github.com/solemanuel-create/Vj_S0le/actions/runs/47332116128). Em 2026-12-04, SharpGL/FBO a 1920×1080 mediu 33,89–33,91 FPS na Intel UHD e 49,89 na GTX 1650. O GLWpfControl passou em duas rodadas Intel (59,12–60,72), mas das tres rodadas GTX uma passou (58,32–61,36) e duas falharam (55,76–64,25 e 57,39–62,67). Na ultima falha, os quatro buckets fora do limite formaram dois pares baixo/alto, com medias de ~60,03 e ~59,88 FPS combinados em cerca de 2 s; as janelas variaveis de amostragem contribuem para a oscilacao, mas intervalos entre callbacks chegaram a 73,181 ms, sem prova de apresentacao fisica uniforme. A preferencia temporaria do Windows foi restaurada ao estado ausente. Manter o FBO como padrao e GLWpfControl experimental; nao fechar Gate 1. Evidencias, limitacoes e logs em `PHASE1_PLAN.md`.
**Stack:** C# / .NET 9.0 / WPF / SharpGL 3.1.1 / OpenGL 4.5+ / Windows 11 / GPL-3.0.

## Estado por fase (roteiro)

| Fase | Nome | Status | Evidencia |
|---|---|---:|---|
| 0 | Fundacao | Concluida; Gate 0 aprovado | Windows CI passou no [run 47332116128](https://github.com/solemanuel-create/Vj_S0le/actions/runs/47332116128); riscos iniciais consolidados |
| 1 | Motor Basico | Gate 1 parcialmente validado | SharpGL/FBO: 33,89–33,91 FPS Intel e 49,89 GTX; GLWpfControl passou em duas rodadas Intel e uma de tres GTX, com duas falhas. Aliasing dos buckets contribui, mas callback gaps e apresentacao fisica permanecem sem explicacao/comprovacao |
| 2 | Projetos | Implementada parcialmente; Gate 2 aberto | Persistencia/autosave/recovery e smokes prontos; roundtrip UI/manual ainda pendente, progressao formal aguarda Gate 1 |
| 3 | Midia/Codecs | Em andamento | MediaModule scaffold, fallback placeholder para midia ausente, smoke --smoke-media |
| 4-7 | MVP restante | Pendente | Saidas, cenas/presets, mapping, MIDI |

## Regra de acompanhamento de fases

- Toda atualizacao de progresso deve informar explicitamente a fase atual e o estado do Gate que a bloqueia ou libera.
- Marcar uma fase como **Concluida** somente quando todos os criterios e Gates daquela fase tiverem evidencia verificavel; refletir a conclusao nesta tabela, no plano da fase e em `AI_HANDOFF.md`.
- Nao avancar formalmente nem marcar fases seguintes como concluidas enquanto um Gate anterior estiver aberto. A Fase 0 e o Gate 0 estao concluidos; Fase 2 tem implementacao, mas Gate 2 segue aberto e a progressao formal aguarda Gate 1. Pode haver codigo de fases seguintes, mas o foco atual continua Fase 1, Gate 1 aberto.

## Fase 1 - base estavel

- Janela WPF com viewport OpenGL via `SharpGL.WPF.OpenGLControl` (`RenderContextType=FBO`, `RenderTrigger=Manual`).
- Loop de render padrao SharpGL usa `DispatcherTimer` e acumulador de fase a 60 Hz. O modo experimental `--renderer=glwpf` usa a `MainWindow`, `ModuleManager`, `MediaModule` e `ProjectModule` reais com `OpenTkRenderModule`; o default continua SharpGL. As rodadas instrumentadas de 2026-12-04 mostram que o FBO falha em Intel e GTX; GLWpf passou duas rodadas Intel, mas apenas uma de tres GTX. Os buckets baixos/altos adjacentes se equilibram em ~2 s, consistente com contribuicao das fronteiras variaveis de amostragem; a telemetria de callbacks ainda mostra gaps longos e nao mede frames apresentados. Gate 1 permanece aberto; detalhes e ressalvas estao em `PHASE1_PLAN.md`.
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

## Fase 3 - Midia/Codecs (em andamento; progressao formal bloqueada pelos Gates anteriores)

- `MediaModule`/`IMediaSource` registrados no `ModuleManager`; imagens, video e webcam usam fontes dedicadas.
- `WebcamMediaSource` usa `MediaCapture`/`FrameReader`; os smokes existentes suportam `webcam:default`. Para testar cameras especificas sem alterar a camera padrao do Windows, use `--smoke-webcam-device "HD User Facing"` ou `--smoke-webcam-device "EOS Webcam Utility"`.
- Em 2026-12-04, `HD User Facing` e `EOS Webcam Utility` capturaram 1280x720, enviaram textura ao renderer e encerraram limpo; primeiro frame em 722 ms e 488 ms, respectivamente. Nos smokes de 20 s, a media foi 58,22 FPS (54,87–61,98) na integrada e 53,34 FPS (48,53–57,99) na EOS, em janela de 1264x681. Sao testes funcionais, nao evidencia para Gate 1 nem medidas de latencia ponta-a-ponta; havia outros processos do app ativos.
- Ainda falta medir latencia camera->tela, testar desconexao/reconexao e validar desempenho de midia em condicoes controladas.
- O smoke `--smoke-media` valida imagens, fallback e video local quando ha amostra disponivel. WebM depende dos codecs instalados.
- Kinect nao e necessario para validar entrada de webcam RGB; a avaliacao de profundidade/RGB-D esta prevista para a Fase 16.

## Testes periodicos

```powershell
# Fase 1: 10 ciclos open/close
powershell -ExecutionPolicy Bypass -File tools/smoke-phase1.ps1 -Iterations 10 -SmokeSeconds 5 -Configuration Release

# Prototipo experimental de apresentacao WPF/OpenGL (nao e evidencia de Gate)
# Usa MediaModule/ModuleManager da aplicacao e um port OpenTK do RenderModule
# Resultados e limitacoes atuais descritos em PHASE1_PLAN.md
dotnet run --project tools\glwpfcontrol-benchmark\glwpfcontrol-benchmark.csproj -c Release -- --seconds 60

# MainWindow real com backend alternativo opt-in; SharpGL continua como padrao
dotnet run --project Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release -- --renderer=glwpf --smoke-size=1920x1080 --smoke-seconds=60 --smoke-exit --no-dialog

# Exemplo para monitor secundario com origem virtual em x=-1920, y=0 (viewport registrado no log)
dotnet run --project Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release -- --renderer=glwpf --smoke-size=1920x1080 --smoke-position=-1920,0 --smoke-seconds=60 --smoke-exit --no-dialog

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

## Regra de pesquisa periodica

- Revisar documentacao oficial, codigo upstream, issues/discussoes GitHub e projetos/comunidades similares no inicio de cada fase, quando um Gate bloquear o roteiro, antes de uma decisao de arquitetura e pelo menos uma vez por mes enquanto o projeto estiver ativo.
- Priorizar fontes da versao e plataforma em uso; separar claramente fatos de codigo/documentacao, relatos de issues e resultados medidos localmente.
- Registrar data, links, conclusoes, incertezas e proximo experimento no plano da fase e em `AI_HANDOFF.md`. Pesquisa externa orienta hipoteses, mas nao substitui testes locais nem aprova Gates.

## Pesquisa de desempenho CUDA / GTX 1650 (2026-12-03)

- **Hardware e software locais:** `nvidia-smi --query-gpu=name,compute_cap,memory.total,driver_version` reportou `NVIDIA GeForce GTX 1650`, compute capability **7.5**, **4096 MiB** e driver **621.14**. O driver anuncia CUDA UMD **13.5**; `nvcc --version` reporta CUDA Toolkit **13.4.92**. Isto confirma capacidade e ferramentas presentes, nao mede throughput de kernels.
- **Aplicabilidade ao projeto:** o renderer existente usa OpenGL (SharpGL ou OpenTK.GLWpfControl); nao ha dependencia, kernel ou caminho CUDA no codigo atual. Instalar CUDA ou ter CC 7.5 nao acelera automaticamente o render OpenGL/FPS. Nenhum benchmark de kernel CUDA foi executado; `nvbandwidth`, `deviceQuery` e `bandwidthTest` nao estao instalados.
- **Conclusao de desempenho:** CUDA pode ser util para efeitos de imagem/video realmente limitados por computacao, mas e uma investigacao separada do Gate 1 atual. Para interoperar com OpenGL, CUDA precisa registrar e mapear os recursos, executar o kernel e desmapear antes de o OpenGL voltar a usa-los; custos de sincronizacao e movimentacao podem eliminar o ganho. Qualquer prototipo deve medir o tempo ponta-a-ponta (kernel + interop + apresentacao) contra o caminho OpenGL atual, nao apenas FPS do loop ou uso percentual da GPU.
- **Experimento futuro, se surgir um efeito CUDA concreto:** usar `deviceQuery` para inventariar o dispositivo e `nvbandwidth` para medir largura de banda bruta; depois medir o efeito real e a interoperabilidade no mesmo frame. `bandwidthTest` foi removido do CUDA Samples 12.9 por estar desatualizado; o repositorio recomenda `nvbandwidth`.
- **Fontes:** [NVIDIA CUDA GPUs / Compute Capability](https://developer.nvidia.com/cuda-gpus), [CUDA Compute Capabilities](https://docs.nvidia.com/cuda/cuda-programming-guide/05-appendices/compute-capabilities.html), [CUDA/OpenGL Graphics Interoperability](https://docs.nvidia.com/cuda/cuda-programming-guide/04-special-topics/graphics-interop.html), [CUDA Samples Utilities](https://github.com/NVIDIA/cuda-samples/blob/master/cpp/1_Utilities/README.md), [CUDA Samples `simpleGL`](https://github.com/NVIDIA/cuda-samples/tree/master/cpp/5_Domain_Specific/simpleGL), [NVIDIA nvbandwidth](https://github.com/NVIDIA/nvbandwidth).

## Documentacao

- [ROADMAP.md](./ROADMAP.md) - fases e gates
- [PHASE1_PLAN.md](./PHASE1_PLAN.md) - plano Fase 1
- [ARCHITECTURE.md](./ARCHITECTURE.md) - arquitetura/modulos
- [DECISIONS.md](./DECISIONS.md) - ADRs
- [AI_HANDOFF.md](./AI_HANDOFF.md) - continuidade entre sessoes
- [CHANGELOG.md](./CHANGELOG.md) - historico
