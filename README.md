# Vj_S0le

Repositorio do projeto **Vj_S0le_0** - plataforma audiovisual modular para VJ/performance/instalacao.

- **Fase de trabalho atual:** Fase 1 — Motor Basico, Gate 1 aberto; Gate 0 aprovado apos CI. Em 2026-12-04, SharpGL/FBO a 1920×1080 mediu 33,89–33,91 FPS na Intel UHD e 49,89 na GTX 1650. GLWpfControl passou em duas rodadas Intel (59,12–60,72), mas das tres rodadas GTX uma passou (58,32–61,36) e duas falharam (55,76–64,25 e 57,39–62,67). Na ultima falha, os buckets baixos/altos formaram pares com medias proximas de 60 FPS em ~2 s, sugerindo contribuicao das fronteiras de amostragem; intervalos de callback chegaram a 73,181 ms, sem prova de apresentacao fisica uniforme. Manter SharpGL como padrao e GLWpf experimental; nao fechar Gate 1. Evidencias em `Vj_S0le_0/PHASE1_PLAN.md`. Fase 2 aguarda Gate 1 e ainda tem roundtrip de UI/manual e autosave pendentes.
- **Camera (2026-12-04):** `HD User Facing` e `EOS Webcam Utility` capturaram 1280×720 e enviaram textura ao renderer; primeiros frames em 722 ms e 488 ms. Os smokes curtos nao medem latencia ponta-a-ponta nem aprovam Gate 1; detalhes em [`Vj_S0le_0/README.md`](./Vj_S0le_0/README.md).
- **Codigo e docs:** [`Vj_S0le_0/`](./Vj_S0le_0/)
- **Roteiro:** [`Vj_S0le_0/ROADMAP.md`](./Vj_S0le_0/ROADMAP.md)

## Validacao rapida

```powershell
dotnet build Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release
powershell -ExecutionPolicy Bypass -File tools/smoke-phase1.ps1 -Iterations 3 -SmokeSeconds 5 -Configuration Release
powershell -ExecutionPolicy Bypass -File tools/phase2-project-tests.ps1 -Configuration Release
```
