# Vj_S0le

Repositorio do projeto **Vj_S0le_0** - plataforma audiovisual modular para VJ/performance/instalacao.

- **Fase atual:** Fases 0–22 em software (schema v20). Destaques recentes: Fase 21 — barramento de sinais da silhueta (`SignalBusCore` → uniforms/MIDI CC20-34/OSC `/vj/signal/*`); Fase 22 — vídeo local com áudio na composição (`VideoAudioBus`, toggle "A" por layer); Fase 19 — ponte OSC `/vj/*` bidirecional; áudio monitorado multi-driver (WASAPI/MME/**ASIO** via NAudio.Asio); piano por câmera → MIDI OUT validado ao vivo (1.588 note on/off via cabo virtual). Fases 15–16 concluídas com gates físicos (kiosk `--install`, iluminação DMX/Art-Net/sACN). UI reorganizada em 4 rodadas (seções secundárias colapsáveis, lista de layers no topo, fontes secundárias sob demanda). **Validações ao vivo pendentes:** EOS Webcam Utility, Kinect (`kinect_depth`/`skeleton`), vídeo local com áudio, ASIO nativo da interface.
- **Codigo e docs:** [`Vj_S0le_0/`](./Vj_S0le_0/)
- **Roteiro:** [`Vj_S0le_0/ROADMAP.md`](./Vj_S0le_0/ROADMAP.md)

## Validacao rapida

```powershell
dotnet build Vj_S0le_0/Vj_S0le_0/Vj_S0le_0.csproj -c Release
powershell -ExecutionPolicy Bypass -File tools/smoke-phase1.ps1 -Iterations 3 -SmokeSeconds 5 -Configuration Release
powershell -ExecutionPolicy Bypass -File tools/phase2-project-tests.ps1 -Configuration Release
```
