# Vj_S0le

Repositorio do projeto **Vj_S0le_0** - plataforma audiovisual modular para VJ/performance/instalacao.

- **Fase de trabalho atual:** Fase 1 — Motor Basico, Gate 1 aberto; Gate 0 aprovado apos CI. Em 2026-12-04, o GLWpfControl na aplicacao passou na Intel UHD (59,12–60,67 FPS) e em uma de duas execucoes GTX (58,32–61,36); outra execucao GTX teve outliers (55,76–64,25). O FBO padrao continua abaixo da meta; detalhes e logs em `Vj_S0le_0/PHASE1_PLAN.md`. Fase 2 aguarda Gate 1 e ainda tem roundtrip de UI/manual e autosave pendentes.
- **Camera (2026-12-04):** `HD User Facing` e `EOS Webcam Utility` capturaram 1280×720 e enviaram textura ao renderer; primeiros frames em 722 ms e 488 ms. Os smokes curtos nao medem latencia ponta-a-ponta nem aprovam Gate 1; detalhes em [`Vj_S0le_0/README.md`](./Vj_S0le_0/README.md).
- **Codigo e docs:** [`Vj_S0le_0/`](./Vj_S0le_0/)
- **Roteiro:** [`Vj_S0le_0/ROADMAP.md`](./Vj_S0le_0/ROADMAP.md)

## Validacao rapida

```powershell
dotnet build Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release
powershell -ExecutionPolicy Bypass -File tools/smoke-phase1.ps1 -Iterations 3 -SmokeSeconds 5 -Configuration Release
powershell -ExecutionPolicy Bypass -File tools/phase2-project-tests.ps1 -Configuration Release
```
