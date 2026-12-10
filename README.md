# Vj_S0le

Repositorio do projeto **Vj_S0le_0** - plataforma audiovisual modular para VJ/performance/instalacao.

- **Fase atual:** Fases 0–14 concluídas (software + gates físicos validados: projetor/mapping, MIDI, piano, áudio, shaders, tracking `webcam_motion`/`kinect_skeleton`, soak de 1h aprovado). Fase 15 (Instalações Interativas — heartbeat, watchdog, kiosk `--install`, scheduler; schema v16) **concluída**: stress-test do watchdog com freeze real validado e gate físico de boot aprovado (`--install-register` + reboot → app subiu em kiosk no program-out). Gates externos pendentes: medição de latência (Gate A) e Video Wall 2x2 (Gate E).
- **Codigo e docs:** [`Vj_S0le_0/`](./Vj_S0le_0/)
- **Roteiro:** [`Vj_S0le_0/ROADMAP.md`](./Vj_S0le_0/ROADMAP.md)

## Validacao rapida

```powershell
dotnet build Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release
powershell -ExecutionPolicy Bypass -File tools/smoke-phase1.ps1 -Iterations 3 -SmokeSeconds 5 -Configuration Release
powershell -ExecutionPolicy Bypass -File tools/phase2-project-tests.ps1 -Configuration Release
```
