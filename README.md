# Vj_S0le

Repositorio do projeto **Vj_S0le_0** - plataforma audiovisual modular para VJ/performance/instalacao.

- **Fase atual:** Fase 8 (Webcam Piano) em validacao fisica; Fases 1-7 validadas por smoke local (Gates 3/4/6/8 dependem de hardware fisico).
- **Codigo e docs:** [`Vj_S0le_0/`](./Vj_S0le_0/)
- **Roteiro:** [`Vj_S0le_0/ROADMAP.md`](./Vj_S0le_0/ROADMAP.md)

## Validacao rapida

```powershell
dotnet build Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release
powershell -ExecutionPolicy Bypass -File tools/smoke-phase1.ps1 -Iterations 3 -SmokeSeconds 5 -Configuration Release
powershell -ExecutionPolicy Bypass -File tools/phase2-project-tests.ps1 -Configuration Release
```
