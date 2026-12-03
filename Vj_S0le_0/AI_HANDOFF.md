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

**[EXECUTADO nesta continuacao]** Falha simulada aos 2 s -> `[FAIL] Render update` registrada, `render_health=Healthy`, exit 0 e `shutdown clean`.

**[OBSERVACAO]** Uma execucao anterior de `tools/smoke-phase1.ps1 -Iterations 10 -SmokeSeconds 5` teve uma saida nativa `-805306369` sem marcador de shutdown. A repeticao direta, com PID rastreado, passou 10/10; a falha anterior nao foi reproduzida e permanece sem causa confirmada.

**[CORRIGIDO nesta continuacao]** `RenderModule.Shutdown()` nao suprime mais falhas ao liberar a textura OpenGL; elas propagam para o `ModuleManager` registrar como falha de shutdown.

**[NAO CONFIRMADO nesta continuacao]** O resultado final de `tools/phase2-project-tests.ps1`, iniciado em uma continuacao anterior, nao foi localizado; conferir os logs antes de fechar o Gate 2.

**[NAO EXECUTADO / PENDENTE]**
- Teste dedicado de autosave: perda maxima < 30s.
- Teste UI/manual guiado: criar -> salvar -> fechar -> abrir = estado identico.
- Corrigir o gargalo do caminho FBO acelerado em 1920x1080 (37,79 FPS; `DoRender` medio 12,39 ms). O provider faz readback sincronico via `gl.ReadPixels` e copia para DIB/WPF; avaliar uma apresentacao acelerada que evite readback, sem trocar para `GDI Generic` por software.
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
- [ ] FPS dentro de 60±2 em 1920x1080 (FBO acelerado: 37,79 FPS de media, faixa 33,97–43,10)
- [x] Falha simulada isolada
- [x] 10 open/close shutdown limpo (smoke direto, 5 s cada)
- [x] Threads/handles observados por 90 s; contagens estaveis apos inicializacao
- [ ] Atingir FPS-alvo em 1920x1080 no caminho acelerado e certificar ausencia de carga concorrente; viewport exato foi medido em Intel UHD a 37,79 FPS, com dois processos antigos ainda presentes. Visual maximo local em 1920x1057 sem erros.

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

1. Reduzir o custo do readback FBO->DIB->WPF sem perder aceleracao por hardware; o provider `DIBSection` chega perto da meta, mas usa `GDI Generic` por software e nao e adequado como solucao final.
2. Repetir o benchmark de 60 s em 1920×1080 depois da correcao; o teste exato atual usa Intel UHD / OpenGL 4.6.0. Dois processos antigos permaneceram vivos, sem janelas e com working set abaixo de 0,5 MB; esta execucao nao certifica ausencia absoluta de concorrencia.
3. Validar resolucao exata/visual na maquina alvo; a configuracao inicial local segue 1280×720.
3. Confirmar o resultado final de `phase2-project-tests.ps1`, o teste dedicado de autosave e o roundtrip manual guiado.
4. Continuar a Fase 3 apos os Gates correspondentes.
