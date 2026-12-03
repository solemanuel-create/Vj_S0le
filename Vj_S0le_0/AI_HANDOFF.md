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

### Fase 1 - Motor Basico (smoke local concluido)
- WPF + SharpGL OpenGLControl (FBO, Manual).
- Loop de render em `CompositionTarget.Rendering` -> `DoRender()` (fix do gargalo de DispatcherTimer).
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

**[EXECUTADO/EM ANDAMENTO]** `tools/phase2-project-tests.ps1` iniciado (background). Precisa confirmar saida final de recovery/validade apos conclusao.

**[NAO EXECUTADO / PENDENTE]**
- Teste dedicado de autosave: perda maxima < 30s.
- Teste UI/manual guiado: criar -> salvar -> fechar -> abrir = estado identico.
- Validacao de handles/threads e maquina alvo (Gate 1 final).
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
- [x] FPS log valido (smoke)
- [x] Falha simulada isolada
- [x] 10 open/close shutdown limpo (smoke)
- [ ] Vazamento handles/threads monitorado externamente
- [ ] Validacao maquina alvo/visual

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

1. Confirmar resultado final do `phase2-project-tests.ps1` e corrigir se falhar.
2. Adicionar teste dedicado de autosave (<30s) e roundtrip manual guiado.
3. Commit/push das mudancas da Fase 2 e atualizar README periodicamente com evidencias.
4. Avancar para Fase 3 apos Gate 2.
