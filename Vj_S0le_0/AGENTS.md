# Regras do projeto

## 🥇 Regra de ouro: pesquisa de referentes nas comunidades (periódica)

**Toda decisão técnica não trivial — e obrigatoriamente todo bug/crash —
começa por pesquisar referentes nas comunidades VJ e no GitHub ANTES de
implementar.** Isso não é opcional nem "quando dá tempo": é o método de
trabalho do projeto.

**Gatilhos (o que obriga a varredura):**

1. **Erro / crash / comportamento inesperado** — qualquer exceção, divergência
   visual, regressão ou resultado "estranho". Antes de tentar a primeira
   correção, buscar como os projetos de referência resolvem o mesmo problema.
2. **Decisão de design não trivial** — nova estrutura de dados, mudança de
   pipeline, escolha de algoritmo/API.
3. **Periodicamente** — a cada fase concluída do `ROADMAP.md` e pelo menos uma
   vez por ciclo de desenvolvimento, mesmo sem bug, para captar o que a
   comunidade passou a fazer.

**Onde pesquisar (em ordem):**

1. Web geral e documentação oficial (Microsoft Learn, docs de drivers/APIs).
2. GitHub — issues e código de projetos similares (VJ software, OpenGL/GLSL,
   Media Foundation, WPF). Inclui os pares diretos do projeto: Vorce,
   openvj, OpenFrameworks, Cinder, OBS Studio, TouchDesigner, Resolume.
3. Comunidades VJ (Resolume forum, VJ forum, VDJS, MIT/AV communities).
4. Comunidades de desenvolvedores visuais (ShaderToy, ISF, TouchDesigner,
   openFrameworks, Discord/fóruns de VJ).

**O que fazer com o que foi encontrado:**

- Aplicar **somente** o que for coerente com a arquitetura existente — uma
  referência não é um mandato para reescrever o projeto.
- Registrar **sempre** as fontes consultadas em `REFERENCES.md` (com o link e
  *o que* foi observado nele, não só o nome).
- Registrar a decisão e os trade-offs em `DECISIONS.md` (ADR) e refletir o
  efeito em `ROADMAP.md`.
- Se a pesquisa não trouxe nada aplicável, dizer isso explicitamente — "pesquisei
  e não havia nada melhor" é um resultado válido e protege a decisão.

**Anti-padrão:** corrigir por tentativa e erro (chutar valores, "vamos ver se
resolve") sem consultar referentes. Se a correção funciona mas não se sabe *por
que* a comunidade não faz assim, a correção ainda não está pronta.

## 🥇 Regra de ouro — desempenho da Tela Cheia (a saída para o público)

**A Tela Cheia (Program Out / saída dedicada F11 / Video Wall 2×2) é o que o
público vê. Toda atualização — feature, UI, captura de câmera, shader, áudio,
tracking, iluminação, projeto ou refactor — tem que ser pensada para a Tela
Cheia continuar fluida, no ritmo do refresh da saída, sem travas, sem rasgos e
sem imagem errada, para entregar a melhor experiência ao público.** Desempenho
da Tela Cheia vem antes de conveniência de implementação e antes de aparência
do console.

Regras práticas (aprendidas em incidentes reais — ver `DECISIONS.md`):

- **Orçamento por frame:** a render thread e o presenter rodam a 60 Hz de
  saída (~16,7 ms/frame). Nada bloqueante no caminho render → captura →
  present: sem `Task.Wait()`/`GetResult()` de I/O, sem `GC.Collect()`, sem
  `lock` disputado, sem `Dispatcher.Invoke` síncrono da render thread para a
  UI.
- **Captura de câmera (`MediaFrameReader`/`VideoMediaFrame`):** o
  `SoftwareBitmap` e o `Direct3DSurface` têm referência forte própria e **não**
  são liberados pelo `Dispose` do `MediaFrameReference` — sempre `Dispose()`
  explícito dentro do callback (senão o pool esgota, o `FrameArrived` para e a
  Tela Cheia congela em rajadas; ver `Media/WebcamMediaSource.cs`). O callback
  só copia o mínimo para buffers próprios e publica — nunca espera o renderer.
- **ProgramOut:** janela Win32 pura (fora da composição WPF); presenter
  `ProgramOut-Gdi` acorda no vblank da saída física (`IDXGIOutput::WaitForVBlank`),
  drena latest-wins, copia para o DIB e faz BitBlt 1:1 **sem segurar buffer do
  pool durante a espera do vblank**; ring de captura com folga (4 slots) e
  blackout que descarta o PBO pendente.
- **Custo gerenciado no caminho quente importa:** alocações grandes e
  frequentes (ex.: buffers de 8 MB no ring) adiam GCs e já foram gatilho
  indireto de stall na captura — reutilize buffers/pool e prove com sonda, não
  com chute.
- **Nada de trabalho pesado na render/UI thread:** I/O de iluminação fica na
  thread `Lighting-DMX` (regra vídeo × luz abaixo); decode de áudio, autosave
  e fingerprint de projeto são off-thread; o timer de UI não repinta em tela
  cheia.
- **Toda entrega que toque saída, captura ou câmera precisa provar:** build
  Release 0 avisos + suíte verde + smoke Release com a saída real
  (`--program-out --out-screen=1 --smoke-seconds 26`, e `--fullscreen` quando
  aplicável) conferindo no log `[ProgramOut] gdi_present ... gap_max` (alvo
  < ~50 ms) e `[PERF] frames ~600/10s tick_ms ~17`, mais sonda na saída física
  (`gdiwatch`/`dupprobe` em `%TEMP%\vjtest`) mostrando conteúdo contínuo na
  taxa da fonte, sem gaps de segundos. Se não for possível medir em tela cheia,
  dizer explicitamente o que ficou pendente de validação física.
- **Regressão na Tela Cheia = prioridade máxima:** congelamento, rajada, frame
  rasgado ou imagem errada na saída interrompem tudo e seguem o método da
  regra de ouro de pesquisa (referentes → sonda mínima → hipóteses
  descartadas → fix na causa raiz → teste de regressão).

## 🥇 Regra de ouro — Multi-IA

Este projeto pode ser trabalhado por mais de uma IA/agente. Regras de
convivência:

- **Antes de editar:** ler `README.md` + `ROADMAP.md` + `CHANGELOG.md` e
  checar `git log`/`git status` — nunca trabalhar sobre estado obsoleto.
- **Nunca contradizer** o roteiro ou o trabalho de outra IA. Se uma
  contradição for inevitável, justificar tecnicamente e **registrar o
  motivo** (em `DECISIONS.md` e/ou no commit).
- **Toda mudança** → atualizar `CHANGELOG.md` e commitar com prefixo
  `[IA-nome]` (ex.: `[IA-devin]`, `[IA-outro]`).
- **Sempre propor** melhorias, otimizações e aprimoramentos — registrar
  propostas na seção `## 💡 Sugestões` do `AI_HANDOFF.md`, mesmo as que
  não forem implementadas agora.
- **Dúvida = perguntar.** Não presumir decisões de produto/arquitetura.
- **Conflito = registrar** na seção `## ⚔️ Conflitos` do `AI_HANDOFF.md`
  e **aguardar o humano** antes de prosseguir.

## 🥇 Regra de ouro — vídeo × iluminação isolados

**A "linguagem do vídeo" (shaders/render/FBOs/uniforms) e a "linguagem da
luz" (DMX/Art-Net/sACN/fixtures) são domínios separados que se tocam em
apenas um ponto: os sinais de entrada (áudio, tracking, cena).** Um lado
nunca pode degradar o outro.

Regras práticas:

- **I/O bloqueante de iluminação nunca roda na thread de render/UI.**
  Serial/UDP DMX fica na thread dedicada `Lighting-DMX`; a render thread só
  publica um frame imutável (`SenderFrame`). (Incidente real: SL3000 raw
  250000 8N2 custava ~20 ms/frame dentro de `UpdateAll` e "estragava" os
  shaders — ADR em `DECISIONS.md`.)
- **A thread DMX nunca lê buffers vivos do vídeo** (`_universes`,
  `Settings.Outputs`, texturas, FBOs) — só a cópia publicada. E o vídeo
  nunca espera I/O de iluminação.
- **Sinais compartilhados são somente-leitura:** áudio/tracking alimentam
  os dois lados, mas nenhum módulo escreve no estado do outro.
- **Bugfix em um domínio não altera o comportamento do outro** sem ADR em
  `DECISIONS.md` justificando. Suspeita de conflito = reproduzir os dois
  lados separadamente antes do teste combinado.
- **Shaders são GLSL estrito:** sem função aninhada, sem extensões fora do
  alvo do driver — o contract test varre a `ShaderLibrary/` atrás disso.

## Verificação

- Build: `dotnet build Vj_S0le_0/Vj_S0le_0.csproj -c Debug`
- Smokes: `Vj_S0le_0.exe --smoke-<nome> --smoke-seconds N --smoke-exit`
  (ver `MainWindow.xaml.cs` ParseArgs para a lista completa)
- Nunca commitar com `TEMP-DEBUG` ou flags de debug temporárias no código.
- Testes: `dotnet test Vj_S0le_0.Tests/Vj_S0le_0.Tests.csproj -c Release`.
  Atualmente 506 testes em `net10.0-windows` (confirmado em 2026-12-29; o número cresce a cada fatia — confirmar sempre com o comando acima);
  adicionar um teste de regressão para cada bug corrigido.
- Encoding: fontes em UTF-8 **sem BOM**; scripts `.ps1`/`.bat` com caractere
  não-ASCII precisam de BOM (o PowerShell 5.1 lê sem BOM pela codepage ANSI).
  `SourceEncodingTests` falha o build se isso for violado.
- Antes de commitar: build Release sem avisos + suíte verde. Push periódico
  (ver `README.md` → "CI e politica de publicacao").

## Princípio de produto

Sempre priorizar o propósito do software antes da aparência: a interface deve servir a função (performance ao vivo, legibilidade sob pressão, coerência com os módulos) e ser adaptável — evolução visual nunca pode bloquear o roteiro funcional.
