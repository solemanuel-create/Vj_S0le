# Vj_S0le

Repositorio do projeto **Vj_S0le_0** - plataforma audiovisual modular para VJ/performance/instalacao.

- **Fase de trabalho atual:** Fase 1 — Motor Basico, Gate 1 aberto; Gate 0 aprovado apos o Windows CI passar no [run 47332116128](https://github.com/solemanuel-create/Vj_S0le/actions/runs/47332116128). A Fase 2 tambem tem roundtrip de UI/manual e validacao de autosave pendentes. O codigo da Fase 3 esta em andamento, mas a progressao formal depende do Gate 1. Consulte o roteiro para evidencias e proximos testes.
- **Camera (2026-12-04):** `HD User Facing` e `EOS Webcam Utility` capturaram 1280×720 e enviaram textura ao renderer; primeiros frames em 722 ms e 488 ms. Os smokes curtos nao medem latencia ponta-a-ponta nem aprovam Gate 1; detalhes em [`Vj_S0le_0/README.md`](./Vj_S0le_0/README.md).
- **Codigo e docs:** [`Vj_S0le_0/`](./Vj_S0le_0/)
- **Roteiro:** [`Vj_S0le_0/ROADMAP.md`](./Vj_S0le_0/ROADMAP.md)

## Validacao rapida

```powershell
dotnet build Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release
powershell -ExecutionPolicy Bypass -File tools/smoke-phase1.ps1 -Iterations 3 -SmokeSeconds 5 -Configuration Release
powershell -ExecutionPolicy Bypass -File tools/phase2-project-tests.ps1 -Configuration Release
```
