# Vj_S0le

Repositório do projeto **Vj_S0le_0** — plataforma audiovisual modular para VJ/performance/instalação, video mapping, iluminação DMX e tempo real em Windows 11.

**Status em 2026-12-26:** Fases 0–24 implementadas no software (schema de projeto **v29**), stack **.NET 10 LTS** (`net10.0-windows10.0.22621`), SDK `11.0.100` pinado em `global.json`. Verificação desta revisão: `KinectBridge\build.bat` compilado, build Release **0 avisos / 0 erros**, suíte **423/423** testes, `git diff --check` limpo. HEAD `fb1711a`; documentação e scripts de setup alinhados ao TFM net10.

## Novidades recentes
- **Point cloud 3D estruturada (`1498374`):** grade fixa 320×240 no `KinectBridge`, malha/wire `GL_LINES` com corte em salto de profundidade (`0,08 m`), sprites `GL_POINTS` e cor RGB real no modo `pointcloud3d`. Validada com Kinect 1473 real (`D:\Kinect\capturas\pointcloud3d_0*.png`); FPS/latência/parallax ao vivo seguem como gate.
- **Fase 24 — Hand Tracking (`hand: osc`):** sidecar Python `tools/handtrack/hand_track_osc.py` (MediaPipe Hands + OpenCV) envia landmarks por OSC `/vj/hand/lm` via `MemoryMappedFile`; dedos emissores `glow`/`orb`/`portal` com filtro One Euro.
- **Áudio e iluminação:** captura multi-driver (WASAPI/MME/**ASIO** via NAudio.Asio), Studio 24c preservada como interface principal (48 kHz), reatividade S/G a sensores/câmera e DMX/Art-Net/sACN isolado do vídeo (5 ParLEDs Lumikit Pro2 RDM).
- **Palco:** Video Wall 2×2 (`W`/`F11`), cadeia de efeitos por layer, biblioteca de shaders, vídeo local com áudio e sincronismo, console UI em grade de clipes e painéis flutuantes persistentes.

**Gates externos em aberto** (hardware/palco, não resolvíveis por código): FPS/latência/parallax do point cloud com pessoa em movimento, legibilidade DPI/distância no monitor de palco, adapter/vendor OpenGL na GTX 1650, sinal controlado nas entradas 1/2 da Studio 24c e instalação limpa .NET 10 no computador de palco. Detalhes em [`Vj_S0le_0/ROADMAP.md`](./Vj_S0le_0/ROADMAP.md) e [`Vj_S0le_0/PHYSICAL_GATES.md`](./Vj_S0le_0/PHYSICAL_GATES.md).

## Estrutura
| Caminho | Conteúdo |
|---|---|
| `Vj_S0le_0/Vj_S0le_0/` | aplicação WPF/C# (módulos, shaders, exemplos `.vjs0le.json`) |
| `Vj_S0le_0/Vj_S0le_0.Tests/` | suíte xUnit (423 testes) |
| `Vj_S0le_0/KinectBridge/` | ponte nativa C++ (SDK Kinect v1.8); `build.bat` gera `KinectBridge.exe` |
| `Vj_S0le_0/tools/` | setup portátil, preferência de GPU, gate A de latência e sidecar de mãos |
| `Vj_S0le_0/docs/archive/`, `mockups/` | histórico de fases e mockups de referência |
| `tools/` | harnesses de smoke e sinais WAV de teste |
| `.github/workflows/ci.yml`, `global.json` | CI Windows e pin do SDK |

## Build, setup e validação rápida
Execute a partir da raiz do repositório (`D:\Users\sole8\Documents\GitHub\Vj_S0le`), com o app fechado:

```powershell
cd Vj_S0le_0\KinectBridge
cmd /c build.bat                 # gera KinectBridge.exe (necessário ao Kinect)
cd ..\..

dotnet build Vj_S0le_0/Vj_S0le_0.slnx -c Release -nologo
dotnet test Vj_S0le_0/Vj_S0le_0.Tests/Vj_S0le_0.Tests.csproj -c Release -nologo
powershell -ExecutionPolicy Bypass -File tools/smoke-phase1.ps1 -Iterations 3 -SmokeSeconds 5 -Configuration Release
```

**Pacote portátil do show** (autocontido, sem admin): `powershell -ExecutionPolicy Bypass -File Vj_S0le_0/tools/package-portable.ps1 -Configuration Release` gera `Vj_S0le_0/dist/VjS0le-win-x64.zip` com runtime .NET, shaders, projetos rastreados e `install-portable.ps1`. O script `tools/phase2-project-tests.ps1` exige `-ProjectPath` apontando para um projeto salvo existente.

## Documentação e regra de ouro
[`Vj_S0le_0/README.md`](./Vj_S0le_0/README.md) (guia completo) · [`ROADMAP.md`](./Vj_S0le_0/ROADMAP.md) · [`AI_HANDOFF.md`](./Vj_S0le_0/AI_HANDOFF.md) · [`DECISIONS.md`](./Vj_S0le_0/DECISIONS.md) · [`REFERENCES.md`](./Vj_S0le_0/REFERENCES.md) · [`CHANGELOG.md`](./Vj_S0le_0/CHANGELOG.md) · [`QUICKSTART.md`](./Vj_S0le_0/QUICKSTART.md)

Nunca estragar o Projeto: antes de decisões de arquitetura, UX, protocolos ou performance, consultar comunidades VJ/creative coding e registrar fonte, licença e decisão em `REFERENCES.md`/`DECISIONS.md`. Sem mudanças de driver, runtime ou segurança no dia de show; sem commit/push sem solicitação explícita.
