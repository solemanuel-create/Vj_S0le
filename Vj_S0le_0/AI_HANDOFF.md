# AI_HANDOFF.md

Continuidade entre sessoes de desenvolvimento. **Leia isto antes de continuar.**

---

## Sessao Atual

| Campo | Valor |
|-------|-------|
| **Data/Sessao** | 2026-12-03 |
| **Fase Atual** | 1 - Motor Basico (smoke local concluido; validacao final em maquina alvo pendente) |
| **Branch/Commits locais** | `main` ahead of `origin/main` (commits de Fase 1 prontos para push) |
| **Status** | Em progresso controlado - pronto para Fase 2 apos validacao final de Gate 1 |

---

## O Que Foi Feito

### Fase 0 - Fundacao (base)
- Estrutura de repositorio e docs base criadas.
- Stack definida: C# / .NET 9.0 / WPF / SharpGL / Windows 11 / GPL v3.
- Higiene de repo aplicada: `.gitignore`, `LICENSE` GPL-3.0, remocao de `bin/obj` e artefatos do index.
- `.csproj` migrado para `Microsoft.NET.Sdk` com `UseWPF`; SharpGL/SharpGL.WPF fixados em `3.1.1`.

### Fase 1 - Motor Basico
- `App.xaml/.cs` com handlers globais de excecao.
- `MainWindow.xaml/.cs` com `SharpGL.WPF.OpenGLControl` (FBO, `RenderTrigger=Manual`).
- Loop de render por `CompositionTarget.Rendering -> GlControl.DoRender()` (corrigiu gargalo do `DispatcherTimer` interno do SharpGL).
- `Core/`: `IModule`, `ModuleManager`, `FileLogger`, `FrameTimer`.
- `Render/RenderModule.cs`: init GL, clear, viewport, log de versao/renderer, falha simulada recuperavel.
- Smoke harness por args: `--smoke-seconds`, `--simulate-failure-at`, `--smoke-exit`, `--no-dialog`.
- `tools/smoke-phase1.ps1` para testes periodicos open/close.

---

## Evidencias de Verificacao

**[EXECUTADO]** `dotnet build Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release` -> 0 erros, 0 avisos.

**[EXECUTADO]** Smoke 70s + falha simulada aos 10s (2026-12-03, Intel UHD, OpenGL 4.6.0, Build 32.0.101.7088):
- `[SMOKE-SUMMARY] elapsed_s=70,2 frames=6957 fps_avg=98,85 fps_min=74,00 fps_max=110,83 samples=70 render_health=Healthy`
- Falha simulada isolada (`[FAIL] Render update ... Simulated render module failure`), app continuou.
- `shutdown clean`.

**[EXECUTADO]** Teste periodico 10x open/close, 5s cada (`tools/smoke-phase1.ps1`): **ALL OK**, 10/10 `exit=0 clean=True`, fps_avg ~85-99.

**[NAO EXECUTADO / PENDENTE]**
- Validacao de vazamento de handles/threads com monitoramento externo (Process Explorer/PerfMon) na maquina alvo.
- Validacao visual/manual em GPU alvo do projeto (GTX 1650) e teste de 1 min com janela visivel/interacao.
- CI GitHub Actions.

---

## Criterios de Gate

### Gate 0
- [x] README.md atualizado
- [x] DECISIONS.md com stack confirmada
- [x] Build Release compila sem erro
- [x] Clone limpo + build validado no workspace
- [ ] CI passa primeira vez

### Gate 1
- [x] Loop compila e roda
- [x] FPS log valido por 70s (smoke)
- [x] Falha simulada nao derruba core
- [x] 10 ciclos open/close com shutdown limpo (smoke automatizado)
- [ ] Validacao de vazamento handles/threads em monitoramento externo
- [ ] Validacao visual/manual em maquina alvo
- [x] AI_HANDOFF.md atualizado

---

## Decisoes / Observacoes

- SharpGL.WPF 3.1.1 usa `DispatcherTimer` em `RenderTrigger=TimerBased`; isso limitou FPS (~39). **Decisao:** `RenderTrigger=Manual` + `CompositionTarget.Rendering`.
- O smoke atual mede FPS por amostras de 1s; em maquina mais fraca pode variar. Gate alvo permanece 60 FPS estavel.
- `tools/smoke-last.txt` e artefato local, ignorado por git.

---

## Como Compilar / Testar

```powershell
cd "C:\Users\sole8\OneDrive\Documentos\Projeto Padrão\Vj_S0le"
dotnet build Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release
powershell -ExecutionPolicy Bypass -File tools/smoke-phase1.ps1 -Iterations 10 -SmokeSeconds 5 -Configuration Release
dotnet run --project Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release -- --smoke-seconds 70 --simulate-failure-at 10 --smoke-exit --no-dialog
```

---

## Proximo Passo

1. Fazer push dos commits locais para `origin/main` (apos revisao).
2. Rodar validacao manual/visual na maquina alvo e registrar handles/threads.
3. Iniciar **Fase 2 - Projetos**: schema JSON, save/load, autosave, backup rotativo, deteccao de corrupcao.
