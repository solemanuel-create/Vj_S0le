using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Button = System.Windows.Controls.Button;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using FontFamily = System.Windows.Media.FontFamily;
using Orientation = System.Windows.Controls.Orientation;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using SharpGL.WPF;
using Vj_S0le_0.Audio;
using Vj_S0le_0.Cinema;
using Vj_S0le_0.Core;
using Vj_S0le_0.Generative;
using Vj_S0le_0.Mapping;
using Vj_S0le_0.Media;
using Vj_S0le_0.Midi;
using Vj_S0le_0.Output;
using Vj_S0le_0.Piano;
using Vj_S0le_0.Project;
using Vj_S0le_0.Render;
using Vj_S0le_0.Scenes;
using Vj_S0le_0.Shaders;
using Forms = System.Windows.Forms;

namespace Vj_S0le_0;

/// <summary>
/// I7 fatia 23 — GL draw: GlControl_OpenGLDraw (render principal) + Resized. Extraido de MainWindow.xaml.cs sem mudanca de logica
/// (partial class — I7).
/// </summary>
public partial class MainWindow
{
    private long _lastFrameTimestamp = -1;
    private double _updateMsSum;
    private long _updateMsCount;
    private double _perfRenderMsSum;
    private long _perfRenderMsCount;
    private double _perfRenderMsMax;
    private double _doRenderMsSum;
    private long _doRenderMsCount;
    private double _tickGapSum;
    private long _tickGapCount;
    private long _lastTickMs;
    private DateTimeOffset _perfLogAt = DateTimeOffset.MinValue;

    private void GlControl_OpenGLDraw(object sender, OpenGLRoutedEventArgs args)
    {
        if (!_initialized || _modules == null) return;

        // FPS cap (settings.target_fps): pula frames excedentes — o timer
        // mede tempo real, entao dt/análise seguem corretos no frame que roda.
        // Quando o pacer esta em lockstep com o vblank da saida (Tela cheia/
        // ProgramOut), a cadencia ja e' limitada pelo refresh: o cap nao pode
        // descartar esse tick (16,6ms real do vblank contra 16,17ms minimo).
        var targetFps = _project?.Current.Settings.TargetFps ?? 0;
        if (targetFps > 0 && !(_renderPacer?.SyncedToVBlank ?? false))
        {
            var now = System.Diagnostics.Stopwatch.GetTimestamp();
            var minInterval = 1000.0 / targetFps;
            // Timestamp de alta resolucao (QPC): TickCount64 e' quantizado
            // no tick do sistema (~15,6ms aqui) e descartava metade dos
            // frames a 60fps. 0,5ms de tolerancia absorve o jitter do pacer.
            if (_lastFrameTimestamp >= 0
                && (now - _lastFrameTimestamp) * 1000.0 / System.Diagnostics.Stopwatch.Frequency < minInterval - 0.5) return;
            _lastFrameTimestamp = now;
        }

        var report = _timer.Tick();
        var dt = _timer.DeltaTime;
        _frameCount++;

        SyncWallCells();
        SyncKinectVisualState();
        FeedLtcDemo(dt);
        FeedLocalAudio(dt);
        var updateSw = System.Diagnostics.Stopwatch.StartNew();
        _modules.UpdateAll(dt);
        updateSw.Stop();
        _updateMsSum += updateSw.Elapsed.TotalMilliseconds;
        _updateMsCount++;
        var renderSw = System.Diagnostics.Stopwatch.StartNew();
        _modules.RenderAll();
        renderSw.Stop();
        UpdateAudioMeters();
        _renderMsSum += renderSw.Elapsed.TotalMilliseconds;
        _renderMsCount++;
        if (renderSw.Elapsed.TotalMilliseconds > _renderMsMax) _renderMsMax = renderSw.Elapsed.TotalMilliseconds;
        _perfRenderMsSum += renderSw.Elapsed.TotalMilliseconds;
        _perfRenderMsCount++;
        if (renderSw.Elapsed.TotalMilliseconds > _perfRenderMsMax) _perfRenderMsMax = renderSw.Elapsed.TotalMilliseconds;

        if (report)
        {
            _lastFpsLog = _timer.Fps;
            _fpsSamples++;
            _fpsSum += _lastFpsLog;
            if (_lastFpsLog < _fpsMin) _fpsMin = _lastFpsLog;
            if (_lastFpsLog > _fpsMax) _fpsMax = _lastFpsLog;

            SampleResourceUsage();

            Dispatcher.BeginInvoke(() =>
            {
                FpsText.Text = $"FPS: {_lastFpsLog:F1}";
                FrameText.Text = $"dt: {dt * 1000.0:F2} ms | frames: {_frameCount}";
                var elapsed = (int)(DateTimeOffset.Now - _startedAt).TotalSeconds;
                var smoke = _smokeSeconds > 0 ? $" | smoke {elapsed}/{_smokeSeconds}s" : "";
                var proj = _project != null ? $" | proj {(_project.IsDirty ? "dirty" : "saved")}" : "";
                var rec = _recorder is { IsRecording: true } recording ? $" | REC {recording.Seconds:F0}s" : "";
                StatusText.Text = (_modules?.FaultSummary
                    ?? (_render?.Health == ModuleHealth.Healthy ? "Status: rodando" : $"Status: {_render?.Health} {_render?.LastError}")) + rec + smoke + proj;
                // Transport strip: aparece/some conforme ha clip de video na
                // cena ativa (RefreshTransport nao e' chamado a cada frame).
                var hasVt = FindVideoLayer() != null;
                if (hasVt != _vtStripVisible) RefreshTransport();
                RefreshActiveMediaStatusIfChanged();
                if (MidiText != null)
                {
                    var learn = _midi is { Learn: not MidiLearnTarget.None } ? " | LEARN" : "";
                    var last = string.IsNullOrEmpty(_midi?.LastMessageText) ? "-" : _midi.LastMessageText;
                    MidiText.Text = _midi != null
                        ? $"MIDI: in {_midi.InputDevices.Count} out {_midi.OutputDevices.Count} | rx {_midi.ReceivedCount}"
                          + $" | out {(_midi.OutputOpen ? "'" + _midi.OutputDeviceName + "'" : "OFF")}"
                          + $" | last {last} | {_midi.AverageDispatchLatencyMs:F2} ms | maps {_midi.Settings.Mappings.Count}{learn}"
                        : "MIDI: --";
                }
                if (PianoText != null)
                {
                    var p = _piano;
                    // Tick GL roda todo frame — a expansão é só na transição
                    // off→on (AutoExpandSectionOnce), senão o usuário não
                    // consegue recolher a seção com o piano ligado.
                    AutoExpandSectionOnce(PianoSectionExp, p?.Enabled == true, "piano");
                    if (p == null)
                        PianoText.Text = "PIANO: --";
                    else if (!p.Enabled)
                        PianoText.Text = "PIANO: off (P liga)";
                    else
                    {
                        var eventText = string.IsNullOrEmpty(p.LastEvent) ? "" : $" | {p.LastEvent}";
                        var active = p.ActiveNoteCount > 0 ? $" | ativos {p.ActiveNoteCount}" : "";
                        PianoText.Text = $"PIANO: on {p.GridX}x{p.GridY} {p.ScaleName} root {p.Settings.RootNote}"
                            + $" ch{p.Settings.Channel + 1} | {p.SourceState} cam {p.SourceUri} | on {p.NoteOnCount} off {p.NoteOffCount}"
                            + active + eventText;
                        if (PianoThresholdSlider != null)
                        {
                            _uiSync = true;
                            var thr = Math.Clamp(p.Settings.Threshold, 0.002, 0.15);
                            PianoThresholdSlider.Value = Math.Log(thr / 0.002) / Math.Log(75.0);
                            if (PianoThresholdText != null) PianoThresholdText.Text = $"{thr:F3}";
                            if (PianoDecaySlider != null)
                            {
                                PianoDecaySlider.Value = Math.Clamp(p.Settings.Decay, 0, 0.95);
                                if (PianoDecayText != null) PianoDecayText.Text = $"{p.Settings.Decay:F2}";
                            }
                            if (PianoVelocitySlider != null)
                            {
                                PianoVelocitySlider.Value = Math.Clamp(p.Settings.VelocityMult, 1, 100);
                                if (PianoVelocityText != null) PianoVelocityText.Text = $"{p.Settings.VelocityMult:F0}";
                            }
                            if (PianoRootSlider != null)
                            {
                                PianoRootSlider.Value = Math.Clamp(p.Settings.RootNote, 0, 96);
                                if (PianoRootText != null) PianoRootText.Text = $"{p.Settings.RootNote} {PianoNoteName(p.Settings.RootNote)}";
                            }
                            _uiSync = false;
                        }
                    }
                    if (p != null)
                    {
                        if (PianoGridText != null) PianoGridText.Text = $"{p.Settings.GridX}x{p.Settings.GridY}";
                        if (PianoScaleBtn != null) PianoScaleBtn.Content = $"ESCALA: {p.Settings.Scale}";
                    }
                }
                if (AudioText != null)
                {
                    var a = _audio;
                    if (a == null)
                        AudioText.Text = "AUDIO: --";
                    else if (!a.Active)
                        AudioText.Text = "AUDIO: off (A liga)";
                    else
                    {
                        var bpmText = a.Bpm > 0 ? $"{a.Bpm:F0} BPM" : "-- BPM";
                        // "lock" = fase de compasso travada (BPM confiavel):
                        // o numero e a posicao dentro do compasso (0..1).
                        var lockText = a.BpmConfidence >= 0.6f ? $" lock{a.BeatPhase:F2}" : "";
                        AudioText.Text = $"AUDIO: on {a.SampleRate} Hz fft {a.FftSize} ch{a.CaptureChannels} | {a.DeviceState}"
                            + $" | rms {a.Rms:F3} low {a.LowBand:F2} mid {a.MidBand:F2} high {a.HighBand:F2}"
                            + $" | onsets {a.OnsetCount} {bpmText}{lockText}";
                    }
                }
                if (ShaderText != null)
                {
                    var s = _shader;
                    if (s == null)
                        ShaderText.Text = "SHADER: --";
                    else if (!s.Enabled || s.Active == null)
                        ShaderText.Text = $"SHADER: off (S liga) | lib {s.Entries.Count}";
                    else
                    {
                        var state = s.ActiveCompiled ? "ok"
                            : s.ActiveLog.Length > 0 ? "erro" : "compilando";
                        ShaderText.Text = $"SHADER: {s.ActiveFile} ({(s.Active.IsIsf ? "ISF" : "GLSL")})"
                            + $" | {state} | lib {s.Entries.Count} | alpha {s.Settings.Alpha:F2}";
                    }
                }
                if (GenerativeText != null)
                {
                    var g = _generative;
                    // Mesma condição do RefreshGenerativePanel: os sliders
                    // valem para generativo E shader — colapsar aqui a cada
                    // tick fazia a faixa "Ajustes do efeito" abrir/fechar
                    // sozinha quando só o shader estava ligado.
                    if (GenParamsBox != null && g != null)
                        GenParamsBox.Visibility = (g.Enabled || _shader?.Enabled == true)
                            ? Visibility.Visible : Visibility.Collapsed;
                    if (g == null)
                        GenerativeText.Text = "GENERATIVE: --";
                    else if (!g.Enabled)
                        GenerativeText.Text = "GENERATIVE: off (G liga)";
                    else
                    {
                        var state = g.ActiveCompiled ? "ok" : g.ActiveLog.Length > 0 ? "erro" : "compilando";
                        GenerativeText.Text = $"GENERATIVE: {g.Mode}{(g.RequiresFeedback ? " (feedback)" : "")}"
                            + $" | {state} | alpha {g.Settings.Alpha:F2} | speed {g.Settings.Speed:F2}";
                    }
                }
                if (CinemaText != null)
                {
                    var c = _cinema;
                    if (c == null)
                        CinemaText.Text = "CINEMA: --";
                    else if (c.Settings.Cues.Count == 0)
                        CinemaText.Text = "CINEMA: sem cues (C play/pause, N = GO)";
                    else
                    {
                        var next = c.NextCue();
                        var nextText = next != null ? $"prox {next.Action}:{next.Target}@{CinemaModule.FireTime(next):F1}s" : "fim";
                        var setName = string.IsNullOrWhiteSpace(c.Settings.ActiveSetlist) ? "live" : c.Settings.ActiveSetlist;
                        CinemaText.Text = $"CINEMA: {(c.Playing ? "play" : c.Settings.Enabled ? "pause" : "off")}"
                            + $" @{c.Position:F1}/{c.Duration:F1}s | {setName} {c.Settings.Speed:0.##}x{(c.Settings.ClockSync ? " CLK" : "")}"
                            + $" | cues {c.Settings.Cues.Count} fired {c.FiredCount}"
                            + $" | {nextText}";
                    }
                }
            });
            var prof = "";
            if (_media?.PrimarySource is MediaFoundationVideoSource mf)
                prof = $" mf_ms {mf.LastReadMs:F2}/{mf.LastCopyMs:F2}";
            if (_render != null) _render.LayerFxResolutionScale = _project?.Current.Shader.LayerFxResolutionScale ?? 1.0;
        if (_render != null) prof += $" up_ms {_render.LastUploadMs:F2}";
            _logger?.Debug($"FPS {_lastFpsLog:F1} dt_ms {(dt * 1000.0):F2} frames {_frameCount} health {_render?.Health} proj {_project?.Health}/{_project?.IsDirty}{prof}");
            // Heartbeat p/ watchdog de instalacao (Fase 15): ~1 Hz, custo
            // desprezivel, nunca derruba o show se o IO falhar.
            Install.Heartbeat.Tick(DataDir, _frameCount, _lastFpsLog,
                _render?.Health.ToString() ?? "na",
                _project?.Current.Settings.ActiveScene ?? 0);
            if (_probeArg)
            {
                var now = DateTimeOffset.UtcNow;
                if (now >= _probeNextAt)
                {
                    _probeNextAt = now.AddSeconds(2);
                    _render?.RequestFrameProbe();
                    var probe = _render?.LastFrameProbe;
                    if (probe != null)
                        _logger?.Info($"[PROBE] {probe}");
                }
            }
        }
    }

    private void GlControl_Resized(object sender, OpenGLRoutedEventArgs args) { }

}
