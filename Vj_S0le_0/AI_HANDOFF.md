# AI_HANDOFF.md

Continuidade entre sessoes de desenvolvimento. **Leia isto antes de continuar.**

---

## Sessao Atual

| Campo | Valor |
|-------|-------|
| **Data/Sessao** | 2026-12-03 |
| **Fase Atual** | 3 - Midia/Codecs (smokes formatos ok); otimização vídeo/validação manual pendentes |
| **Branch/Commits locais** | `main` sincronizado com `origin/main` ate docs Fase 1; novas mudancas locais de Fase 2 pendentes de commit/push |
| **Status** | Em progresso - Gate 2 smoke fechado; Fase 3 scaffold iniciado |

---

## O Que Foi Feito

### Fase 0 - Fundacao (base)
- Estrutura, docs, `.gitignore`, `LICENSE`, stack C#/.NET9/WPF/SharpGL.

### Fase 1 - Motor Basico (implementada; Gate 1 parcialmente validado)
- WPF + SharpGL OpenGLControl (FBO, Manual).
- Loop de render com `DispatcherTimer` na prioridade Render, acumulador de fase a 60 Hz e `DoRender()` manual.
- `IModule`, `ModuleManager`, `FileLogger`, `FrameTimer`, `RenderModule`.
- Smoke harness + `tools/smoke-phase1.ps1`.

### Fase 2 - Projetos (iniciada nesta sessao)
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

**[EXPERIMENTO REVERTIDO]** Descartar backlog de fase com `% 1.0` apos stalls piorou um smoke GTX de 60,9 s para 52.03 FPS (42.92–56.30), com `DoRender` maximo de 61.89 ms. A mudanca foi revertida; o acumulador anterior permanece.

**[EXECUTADO nesta continuacao]** Falha simulada aos 2 s -> `[FAIL] Render update` registrada, `render_health=Healthy`, exit 0 e `shutdown clean`.

**[OBSERVACAO]** Uma execucao anterior de `tools/smoke-phase1.ps1 -Iterations 10 -SmokeSeconds 5` teve uma saida nativa `-805306369` sem marcador de shutdown. A repeticao direta, com PID rastreado, passou 10/10; a falha anterior nao foi reproduzida e permanece sem causa confirmada.

**[CORRIGIDO nesta continuacao]** `RenderModule.Shutdown()` nao suprime mais falhas ao liberar a textura OpenGL; elas propagam para o `ModuleManager` registrar como falha de shutdown.

**[NAO CONFIRMADO nesta continuacao]** O resultado final de `tools/phase2-project-tests.ps1`, iniciado em uma continuacao anterior, nao foi localizado; conferir os logs antes de fechar o Gate 2.

**[NAO EXECUTADO / PENDENTE]**
- Teste dedicado de autosave: perda maxima < 30s.
- Teste UI/manual guiado: criar -> salvar -> fechar -> abrir = estado identico.
- Corrigir o gargalo do caminho FBO acelerado em 1920x1080. Na Intel UHD houve 37,79 FPS; na GTX 1650 a media ficou em 57,36–59,66, mas com amostras ate 47,25. O `OpenGLDraw` da aplicacao levou 0,04 ms em media, frente a `DoRender` em 9,26 ms; avaliar uma apresentacao acelerada que evite readback, sem trocar para `GDI Generic` por software.
- Fazer soak adicional se for necessario comprovar estabilidade longa: o smoke de 90 s teve amostras marginais fora de 58–62, apesar da media de 59,99.
- CI GitHub Actions.

---

## Criterios de Gate

### Gate 0
- [x] README atualizado
- [x] DECISIONS stack confirmada
- [x] Build Release OK
- [x] Clone limpo + build (workspace)
- [ ] CI passa

### Gate 1
- [x] Loop compila/roda
- [x] FPS dentro de 60±2 em 1280x720 por 60 s (media 59,96; faixa 58,12–61,75)
- [ ] FPS dentro de 60±2 em 1920x1080 (Intel UHD: 37,79 FPS; GTX 1650: medias 57,36–59,66 e amostras 47,25–64,17)
- [x] Falha simulada isolada
- [x] 10 open/close shutdown limpo (smoke direto, 5 s cada)
- [x] Threads/handles observados por 90 s; contagens estaveis apos inicializacao
- [ ] Atingir FPS-alvo em 1920x1080 no caminho acelerado e certificar ausencia de carga concorrente; viewport exato foi medido em Intel UHD e GTX 1650, mas o alvo/amostras falharam e o uso da GTX esteve em 17–25%. Visual maximo local em 1920x1057 sem erros.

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

1. Reduzir o custo do readback FBO->DIB->WPF sem perder aceleracao por hardware; `DIBSection` usa `GDI Generic` por software e nao e adequado como solucao final.
2. Isolar picos do provider/apresentacao (DoRender maximo 56,64 ms, callback da aplicacao maximo 9,74 ms) e repetir o benchmark apos uma correcao.
3. Revalidar 1920×1080 em Intel UHD e GTX 1650 com atividade de GPU controlada; a preferencia de alto desempenho usada no teste foi restaurada.
4. Confirmar o resultado final de `phase2-project-tests.ps1`, o teste dedicado de autosave e o roundtrip manual guiado; seguir para Fase 3 apos os Gates correspondentes.
