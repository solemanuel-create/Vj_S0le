# Vj_S0le_0 — Console UI (conceito)

Mockup da interface de performance do Vj_S0le_0. Estética: instrumento dark-room,
futurista/terminal com cores frias (ciano gelo `#45c8f0` como único acento vivo).

**Regra de produto (AGENTS.md):** propósito antes da aparência — a UI serve a
performance ao vivo e evolui de forma adaptável sem bloquear o roadmap.

## Mapeamento UI → arquitetura real

Cada região do mockup corresponde a módulos reais do projeto. Quando a UI for
implementada em WPF, estes são os pontos de integração:

| Região do mockup | Módulo/fonte real | Notas de coerência |
|---|---|---|
| Top bar — transporte (play/pause/stop/GO) | `Cinema/CinemaModule.cs` (`TogglePlay`, `FireNextCue`, `Seek`), teclas `C`/`N` em `MainWindow.xaml.cs` | Play/pause reflete `CinemaModule.Playing`; GO dispara próximo cue |
| Timecode + BPM | `CinemaModule` (`position`, `bpm`) + `Audio/AudioModule.cs` (BPM detectado) | Dois modos de tempo já existem no schema v9 |
| Medidores master L/R + LOW/MID/HIGH | `Audio/AudioModule.cs` (`LowBand`/`MidBand`/`HighBand`, level) | Barras segmentadas espelham as bandas reais |
| FPS / saúde dos módulos | `ModuleManager` (`Health` por módulo) + contador de frames do smoke | HUD atual já lista saúde; topbar resume |
| PANIC | A implementar: shutdown seguro de módulos (`ModuleManager.ShutdownAll`) + `Scenes`/`Output` reset | Conceito novo — registrar no roadmap antes de implementar |
| Deck de cenas (esquerda) | `Scenes/SceneModule.cs` (`Scenes`, `ActiveSceneIndex`, `Transitioning`, `Layers`) | Cards = `SceneData`; linha de crossfade = progresso do transition |
| Program monitor | `Render/RenderModule.cs` (`ViewportWidth/Height`, `LastUploadMs`, `LastError`) | Preview real já existe via GLControl |
| Strip de transporte de vídeo | `Media/IVideoTransport.cs` (`Loop`, `InPoint`, `OutPoint`, `Speed`, `PositionSeconds`) via `SceneModule.ApplyTransport` | Controles mapeiam 1:1 para `LayerData.loop/in_point/out_point/speed` (schema v10) |
| Modos generativos (NOISE…PRECOL) | `Generative/GenerativeModule.cs` (`Modes`, `Cycle()` tecla `G`, `Settings.Seed/Scale/Speed/Trail`) | 5 pills = 5 modos reais; knobs = `GenerativeSettings` |
| Timeline de cues | `Cinema/CinemaModule.cs` (`Cues`, `lead`, ações `scene.switch`/`layer.opacity`/`generative.mode`) | Marcadores diamante = `CinemaCue`; playhead = `position` |
| Lista de layers | `SceneModule.Layers` (`SceneLayer.Source`, `Opacity`, `Data`) | Chip GEN/MAP/MED = tipo da `IMediaSource` |
| Audio reactive / MIDI / log | `Audio/AudioModule`, `MIDI/MidiModule` (`MapCount`), `_logger` tail | Status-line colapsada = HUD atual resumido |

## O que é só conceito (não implementar literal)

- Medidores e waveform do monitor são ilustrativos — o app real não tem waveform
  de áudio visível (só bandas). Decidir na implementação se vale adicionar.
- Viewfinder ticks `+` e HUD `OUT·AUX1` são decoração de HUD — baratos de fazer
  em WPF (Canvas/TextBlock), manter se não atrapalhar.
- Teclas `[G]`/`[C]`/`[N]` já existem; hints na UI devem refletir o mapa real de
  `MainWindow` para não prometer atalhos inexistentes.

## Critérios para a implementação WPF futura

1. **Propósito primeiro**: cada controle novo precisa de um módulo real por trás
   (regra do AGENTS.md). Nada de botão decorativo.
2. **Adaptável**: painéis devem ser colapsáveis/ dockáveis como no Resolume —
   começar com layout fixo de 3 colunas e permitir esconder inspector/log.
3. **Escuro por padrão**: paleta cold já definida (`#07090c`/`#0e1218`/`#141a22`,
   acento `#45c8f0`) — traduzir para `SolidColorBrush`/recursos WPF.
4. **Performance**: meters e timecode atualizam via `CompositionTarget.Rendering`
   ou timer ~30Hz, nunca por frame de render GL.
5. **Fase sugerida**: tratar como Fase de UX dedicada no ROADMAP (após gates de
   hardware), começando por tema + topbar + deck de cenas; inspector e cinema
   depois.

## Como ver

Abrir `index.html` no navegador (autocontido, sem build).
