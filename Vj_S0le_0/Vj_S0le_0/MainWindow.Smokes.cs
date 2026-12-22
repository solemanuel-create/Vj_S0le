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
/// I7 fatia 20 — SMOKES: toda a infra de testes --smoke-* (output, scene, midi, piano, audio, shader, generative, cinema, videoart, wall, mapping, webcam, kinect, tracking, media, autosave, resource usage, summary). Extraido de MainWindow.xaml.cs sem mudanca de logica
/// (partial class — I7).
/// </summary>
public partial class MainWindow
{
    private void RunOutputSmoke()
    {
        _smokeOutputDone = true;
        if (_output == null) { _smokeOutputStatus = "no-output-module"; return; }
        try
        {
            var screens = Forms.Screen.AllScreens;
            var parts = new System.Collections.Generic.List<string>();

            _output.Apply(0, fullscreen: false);
            parts.Add($"preview={_output.CurrentBounds}");

            if (screens.Length > 1)
            {
                _output.Apply(1, fullscreen: true);
                parts.Add($"second={_output.CurrentScreen}:{_output.CurrentBounds}");
                if (_output.Health != ModuleHealth.Healthy)
                {
                    _smokeOutputStatus = "second-faulted:" + _output.LastError;
                    _logger?.Warn($"[SMOKE] output second screen failed: {_output.LastError}");
                    return;
                }
            }

            // Unplug simulation: request a screen that does not exist.
            _output.Apply(screens.Length + 3, fullscreen: true);
            if (!_output.TargetMissing)
            {
                _smokeOutputStatus = "missing-not-detected";
                _logger?.Warn("[SMOKE] output missing screen was not detected");
                return;
            }
            parts.Add($"fallback={_output.CurrentScreen}");

            _output.Apply(0, fullscreen: false);
            _smokeOutputStatus = $"ok:screens={screens.Length}:{string.Join(';', parts)}";
            _logger?.Info($"[SMOKE] output ok screens={screens.Length} {string.Join(' ', parts)}");
        }
        catch (Exception ex)
        {
            _smokeOutputStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] output smoke failed", ex);
        }
    }

    /// <summary>
    /// Deadline do smoke de cenas. Uma transição configurada no projeto pode
    /// durar mais que os 2 s do harness antigo; o probe de crossfade só é
    /// capturado em t≈0,4–0,6, então um deadline fixo abortava antes da amostra.
    /// </summary>
    private static int SceneSmokeTimeoutMs(int transitionMs)
    {
        const int minTimeoutMs = 2000;
        const int marginMs = 1000;
        var withMargin = transitionMs <= 0 ? minTimeoutMs : (long)transitionMs + marginMs;
        return (int)Math.Min(Math.Max(withMargin, minTimeoutMs), int.MaxValue);
    }

    private void RunSceneSmoke()
    {
        _smokeScenesDone = true;
        try
        {
            if (_scenes == null || _project == null)
            {
                _smokeScenesStatus = "no-scene-module";
                return;
            }

            EnsureSmokeSceneAssets(out var png, out var jpg);

            var doc = _project.Current;
            _scenes.EnsureScenes(2);
            if (doc.Scenes[0].Layers.Count == 0)
                doc.Scenes[0].Layers.Add(new LayerData { Name = "Layer A", MediaUri = png, Opacity = 1 });
            else
                doc.Scenes[0].Layers[0].MediaUri = png;
            if (doc.Scenes[1].Layers.Count == 0)
                doc.Scenes[1].Layers.Add(new LayerData { Name = "Layer B", MediaUri = jpg, Opacity = 1 });
            else
                doc.Scenes[1].Layers[0].MediaUri = jpg;

            var bankDir = Path.Combine(AppContext.BaseDirectory, "media", "bank");
            Directory.CreateDirectory(bankDir);
            File.Copy(png, Path.Combine(bankDir, "bank-a.png"), overwrite: true);
            _scenes.ScanMediaBank(bankDir);

            _scenesSmokeDeadline = DateTimeOffset.UtcNow.AddMilliseconds(SceneSmokeTimeoutMs(_scenes.TransitionMs));
            _smokeScenesStatus = "pending";
            if (_scenes.ActiveSceneIndex != 0)
            {
                // A previous run left an active scene persisted; reset first so
                // the measured switch always starts from scene 0.
                _scenesSmokeStage = 1;
                _logger?.Info($"[SMOKE] scenes: reset active {_scenes.ActiveSceneIndex}->0");
                _scenes.SwitchTo(0);
            }
            else
            {
                StartSceneSwitchSmoke();
            }
        }
        catch (Exception ex)
        {
            _smokeScenesStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] scenes smoke failed", ex);
        }
    }

    private void StartSceneSwitchSmoke()
    {
        _scenesSmokeStage = 2;
        _scenesSmokeDeadline = DateTimeOffset.UtcNow.AddMilliseconds(SceneSmokeTimeoutMs(_scenes?.TransitionMs ?? 0));
        _smokeScenesStatus = "pending";
        _render?.ResetCrossfadeProbe();
        _scenes?.SwitchTo(1);
        _logger?.Info("[SMOKE] scenes: switch requested 0->1");
    }

    private void PollSceneSmoke()
    {
        if (_scenesSmokeStage <= 0) return;
        if (_scenes == null || _project == null)
        {
            _scenesSmokeStage = 0;
            return;
        }

        try
        {
            if (_scenesSmokeStage == 1)
            {
                if (_scenes.ActiveSceneIndex == 0 && !_scenes.Transitioning)
                {
                    StartSceneSwitchSmoke();
                }
                else if (DateTimeOffset.UtcNow >= _scenesSmokeDeadline)
                {
                    _smokeScenesStatus = $"timeout:reset:active={_scenes.ActiveSceneIndex}";
                    _scenesSmokeStage = 0;
                    _logger?.Warn($"[SMOKE] scenes {_smokeScenesStatus}");
                }
                return;
            }

            if (_scenesSmokeStage == 2)
            {
                if (_scenes.ActiveSceneIndex == 1 && !_scenes.Transitioning)
                {
                    var switchMs = _scenes.LastSwitchMs;
                    var layers = _project.Current.Scenes[1].Layers;
                    var presetCaptured = _scenes.CapturePreset("smoke-preset") && layers.Count > 0;
                    var presetRestored = false;
                    if (presetCaptured)
                    {
                        var before = layers[0].Opacity;
                        layers[0].Opacity = 0.25;
                        presetRestored = _scenes.ApplyPreset("smoke-preset") && Math.Abs(layers[0].Opacity - before) < 0.001;
                    }
                    var bank = _project.Current.MediaBank.Count;
                    var probe = _render?.LastCrossfadeProbe ?? "na";
                    _smokeScenesStatus = $"ok:scenes={_project.Current.Scenes.Count}:switch_ms={switchMs:F1}:preset={(presetCaptured && presetRestored ? "ok" : "fail")}:bank={bank}:crossfade={probe}";
                    _smokeScenesDone = true;
                    _scenesSmokeStage = 0;
                    _logger?.Info($"[SMOKE] scenes {_smokeScenesStatus}");
                }
                else if (DateTimeOffset.UtcNow >= _scenesSmokeDeadline)
                {
                    _smokeScenesStatus = $"timeout:active={_scenes.ActiveSceneIndex}:phase={_scenes.Phase}";
                    _scenesSmokeStage = 0;
                    _logger?.Warn($"[SMOKE] scenes {_smokeScenesStatus}");
                }
            }
        }
        catch (Exception ex)
        {
            _smokeScenesStatus = "error:" + ex.GetType().Name;
            _scenesSmokeStage = 0;
            _logger?.Error("[SMOKE] scenes poll failed", ex);
        }
    }

    /// <summary>
    /// MIDI smoke: persists two mappings, validates scene switch + fader
    /// through the same queue the winmm callback feeds, captures a learn
    /// mapping, sends on the output device when one exists, then cleans up.
    /// Physical keys/pads are still a hardware gate.
    /// </summary>
    private void RunMidiSmoke()
    {
        if (_midi == null || _scenes == null || _project == null)
        {
            _smokeMidiDone = true;
            _smokeMidiStatus = "no-midi-module";
            return;
        }

        try
        {
            EnsureSmokeSceneAssets(out var png, out var jpg);
            var doc = _project.Current;
            _scenes.EnsureScenes(2);
            if (doc.Scenes[0].Layers.Count == 0)
                doc.Scenes[0].Layers.Add(new LayerData { Name = "Layer A", MediaUri = png, Opacity = 1 });
            else
                doc.Scenes[0].Layers[0].MediaUri = png;
            if (doc.Scenes[1].Layers.Count == 0)
                doc.Scenes[1].Layers.Add(new LayerData { Name = "Layer B", MediaUri = jpg, Opacity = 1 });
            else
                doc.Scenes[1].Layers[0].MediaUri = jpg;

            _scenes.SwitchTo(0);
            _midiSmokeOpacity0 = doc.Scenes[0].Layers[0].Opacity;
            _midiSmokeOpacity1 = doc.Scenes[1].Layers[0].Opacity;

            _midiSmokeMappingIds.Clear();
            var sceneMap = new MidiMappingData
            {
                Control = "note", Number = 60, Channel = 0, Action = "scene.switch", Target = "1"
            };
            var faderMap = new MidiMappingData
            {
                Control = "cc", Number = 7, Channel = 0, Action = "layer.opacity", Target = "0"
            };
            doc.Midi.Mappings.Add(sceneMap);
            doc.Midi.Mappings.Add(faderMap);
            _midiSmokeMappingIds.Add(sceneMap.Id);
            _midiSmokeMappingIds.Add(faderMap.Id);

            _project.MarkDirty("midi-smoke");
            _project.SaveNow("midi-smoke");
            _project.Reload();

            _midiSmokeDispatchedStart = _midi.DispatchedCount;
            _midi.InjectForSmoke(0x90, 60, 100); // note-on 60 -> scene 1
            _midi.InjectForSmoke(0xB0, 7, 64);   // CC7 -> layer opacity 64/127

            _midiSmokeStage = 1;
            _midiSmokeDeadline = DateTimeOffset.UtcNow.AddSeconds(3);
            _smokeMidiStatus = "pending";
            _logger?.Info($"[SMOKE] midi: mappings persisted and injected in={_midi.InputDevices.Count} out={_midi.OutputDevices.Count}");
        }
        catch (Exception ex)
        {
            _smokeMidiDone = true;
            _smokeMidiStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] midi smoke failed", ex);
        }
    }

    private void PollMidiSmoke()
    {
        if (_midiSmokeStage <= 0 || _midi == null || _scenes == null || _project == null) return;

        try
        {
            var dispatched = _midi.DispatchedCount - _midiSmokeDispatchedStart;

            if (_midiSmokeStage == 1)
            {
                if (dispatched < 2)
                {
                    if (DateTimeOffset.UtcNow >= _midiSmokeDeadline)
                    {
                        _smokeMidiStatus = $"timeout:dispatch:{dispatched}";
                        _smokeMidiDone = true;
                        _midiSmokeStage = 0;
                        _logger?.Warn($"[SMOKE] midi {_smokeMidiStatus}");
                    }
                    return;
                }

                var doc = _project.Current;
                var persisted = doc.Midi.Mappings.Count(m => _midiSmokeMappingIds.Contains(m.Id));
                var sceneOk = _scenes.ActiveSceneIndex == 1;
                var faderOk = doc.Scenes.Count > 1 && doc.Scenes[1].Layers.Count > 0
                    && Math.Abs(doc.Scenes[1].Layers[0].Opacity - 64 / 127.0) < 0.01;

                _midiSmokeLearnStart = _midi.DispatchedCount;
                _midi.ArmLearnLayerOpacity(0);
                _midi.InjectForSmoke(0xB0, 74, 100);
                _midiSmokeStage = 2;
                _midiSmokeDeadline = DateTimeOffset.UtcNow.AddSeconds(2);
                _logger?.Info($"[SMOKE] midi: dispatch ok persisted={persisted} scene={sceneOk} fader={faderOk}; learn armed");
                return;
            }

            if (_midiSmokeStage == 2)
            {
                var learned = _midi.Settings.Mappings.FirstOrDefault(
                    m => m.Control == "cc" && m.Number == 74 && m.Action == "layer.opacity");
                if (_midi.DispatchedCount - _midiSmokeLearnStart < 1 || learned == null)
                {
                    if (DateTimeOffset.UtcNow >= _midiSmokeDeadline)
                    {
                        _smokeMidiStatus = "timeout:learn";
                        _smokeMidiDone = true;
                        _midiSmokeStage = 0;
                        _logger?.Warn($"[SMOKE] midi {_smokeMidiStatus}");
                    }
                    return;
                }

                // MIDI MAP path: generic parameter learn through ArmLearnParameter.
                // APC presets seed scene.switch->0 (scene button 82); clear them so
                // RemoveMappingsFor below removes exactly the learned mapping.
                _midi.RemoveMappingsFor("scene.switch", 0);
                _midiSmokeLearnStart = _midi.DispatchedCount;
                _midi.ArmLearnParameter("scene.switch", 0, "smoke param");
                _midi.InjectForSmoke(0xB0, 75, 100);
                _midiSmokeStage = 3;
                _midiSmokeDeadline = DateTimeOffset.UtcNow.AddSeconds(2);
                _logger?.Info("[SMOKE] midi: legacy learn ok; parameter learn armed");
                return;
            }

            if (_midiSmokeStage == 3)
            {
                var paramMap = _midi.Settings.Mappings.FirstOrDefault(
                    m => m.Control == "cc" && m.Number == 75 && m.Action == "scene.switch" && m.Target == "0");
                if (_midi.DispatchedCount - _midiSmokeLearnStart < 1 || paramMap == null)
                {
                    if (DateTimeOffset.UtcNow >= _midiSmokeDeadline)
                    {
                        _smokeMidiStatus = "timeout:param";
                        _smokeMidiDone = true;
                        _midiSmokeStage = 0;
                        _logger?.Warn($"[SMOKE] midi {_smokeMidiStatus}");
                    }
                    return;
                }

                var removedParam = _midi.RemoveMappingsFor("scene.switch", 0);
                var doc = _project.Current;
                var persisted = doc.Midi.Mappings.Count(m => _midiSmokeMappingIds.Contains(m.Id));
                var sceneOk = _scenes.ActiveSceneIndex == 1;
                var faderOk = doc.Scenes.Count > 1 && doc.Scenes[1].Layers.Count > 0
                    && Math.Abs(doc.Scenes[1].Layers[0].Opacity - 64 / 127.0) < 0.01;

                string send = "na";
                if (_midi.OutputOpen) send = _midi.SendControlChange(0, 20, 64) ? "ok" : "fail";

                var nameOk = MidiModule.NoteNameForDevice("Akai APC40", 53, 1) == "clip 1 track 1"
                    && MidiModule.NoteNameForDevice("Akai APC40", 82, 1) == "scene 1"
                    && MidiModule.NoteNameForDevice("APC Key 25", 0, 1) == "pad r1c1"
                    && MidiModule.NoteNameForDevice("APC Key 25", 39, 1) == "pad r5c8";

                var ok = persisted == 2 && sceneOk && faderOk && removedParam == 1 && send != "fail" && nameOk;
                _smokeMidiStatus = $"{(ok ? "ok" : "fail")}:in={_midi.InputDevices.Count}:out={_midi.OutputDevices.Count}"
                    + $":maps=2:persist={(persisted == 2 ? "ok" : "fail")}:scene={(sceneOk ? "ok" : "fail")}"
                    + $":fader={(faderOk ? "ok" : "fail")}:learn=ok:map={(removedParam == 1 ? "ok" : "fail")}"
                    + $":name={(nameOk ? "ok" : "fail")}:send={send}:lat_ms={_midi.AverageDispatchLatencyMs:F3}";

                // Cleanup: drop the smoke mappings and restore opacities.
                doc.Midi.Mappings.RemoveAll(m => _midiSmokeMappingIds.Contains(m.Id)
                    || (m.Control == "cc" && m.Number == 74));
                if (doc.Scenes[0].Layers.Count > 0) doc.Scenes[0].Layers[0].Opacity = _midiSmokeOpacity0;
                if (doc.Scenes[1].Layers.Count > 0) doc.Scenes[1].Layers[0].Opacity = _midiSmokeOpacity1;
                _scenes.SwitchTo(0);
                _scenes.SetLayerOpacity(0, _midiSmokeOpacity0);
                _project.MarkDirty("midi-smoke-cleanup");
                _project.SaveNow("midi-smoke-cleanup");

                _smokeMidiDone = true;
                _midiSmokeStage = 0;
                _logger?.Info($"[SMOKE] midi {_smokeMidiStatus}");
            }
        }
        catch (Exception ex)
        {
            _smokeMidiStatus = "error:" + ex.GetType().Name;
            _smokeMidiDone = true;
            _midiSmokeStage = 0;
            _logger?.Error("[SMOKE] midi poll failed", ex);
        }
    }

    /// <summary>
    /// Piano smoke: synthetic frames (black then one bright bottom-left cell)
    /// prove frame differencing, note on/off, decay, all-notes-off and
    /// persistence without a camera. Physical camera/synth remain the gate.
    /// </summary>
    private void RunPianoSmoke()
    {
        _smokePianoDone = true;
        if (_piano == null || _project == null || _midi == null)
        {
            _smokePianoStatus = "no-piano-module";
            return;
        }

        try
        {
            var doc = _project.Current;
            var oldJson = System.Text.Json.JsonSerializer.Serialize(doc.Piano, ProjectDocument.JsonOptions);

            var s = doc.Piano;
            s.GridX = 8;
            s.GridY = 6;
            s.RootNote = 36;
            s.Scale = "pentatonic";
            s.Threshold = 0.02;
            s.Decay = 0.5;
            s.VelocityMult = 20;
            s.Channel = 0;
            s.FlipHorizontal = false;

            _piano.EnableForSmoke();

            var black = new byte[64 * 48 * 4];
            var white = new byte[64 * 48 * 4];
            for (var y = 40; y < 48; y++)
            {
                for (var x = 0; x < 8; x++)
                {
                    var i = (y * 64 + x) * 4;
                    white[i] = white[i + 1] = white[i + 2] = white[i + 3] = 255;
                }
            }

            const double step = 0.1;
            _piano.InjectFrameForSmoke(black, 64, 48);
            _piano.Update(step);

            var onBefore = _piano.NoteOnCount;
            _piano.InjectFrameForSmoke(white, 64, 48);
            _piano.Update(step);

            var noteOn = _piano.NoteOnCount - onBefore >= 1
                && _piano.PadOn.Length > 0 && _piano.PadOn[0]
                && _piano.PadNotes[0] == 36;

            var ticks = 0;
            while (ticks < 12 && _piano.PadOn[0])
            {
                _piano.Update(step);
                ticks++;
            }
            var noteOff = !_piano.PadOn[0] && _piano.NoteOffCount > 0;

            _piano.InjectFrameForSmoke(black, 64, 48);
            _piano.Update(step);
            _piano.InjectFrameForSmoke(white, 64, 48);
            _piano.Update(step);
            var retrigger = _piano.ActiveNoteCount > 0;

            _piano.DisableForSmoke();
            var allOff = _piano.ActiveNoteCount == 0;

            s.Scale = "major";
            _project.SaveNow("piano-smoke");
            _project.Reload();
            var persistedDoc = _project.Current;
            var persisted = string.Equals(persistedDoc.Piano.Scale, "major", StringComparison.OrdinalIgnoreCase)
                && persistedDoc.Piano.GridX == 8
                && persistedDoc.Piano.RootNote == 36
                && !persistedDoc.Piano.Enabled;

            var restored = System.Text.Json.JsonSerializer.Deserialize<PianoSettings>(
                oldJson, ProjectDocument.JsonOptions) ?? new PianoSettings();
            _project.Current.Piano = restored;
            _project.SaveNow("piano-smoke-restore");

            var send = !_midi.OutputOpen ? "off" : _piano.SendFailures == 0 ? "ok" : "fail";
            var ok = noteOn && noteOff && retrigger && allOff && persisted && send != "fail";
            _smokePianoStatus = $"{(ok ? "ok" : "fail")}:grid=8x6:scale=pentatonic:note=36"
                + $":on={(noteOn ? "ok" : "fail")}:off={(noteOff ? "ok" : "fail")}"
                + $":retrigger={(retrigger ? "ok" : "fail")}:alloff={(allOff ? "ok" : "fail")}"
                + $":persist={(persisted ? "ok" : "fail")}:send={send}"
                + $":on_count={_piano.NoteOnCount}:off_count={_piano.NoteOffCount}:decay_ticks={ticks}";
            _logger?.Info($"[SMOKE] piano {_smokePianoStatus}");
        }
        catch (Exception ex)
        {
            _smokePianoStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] piano failed", ex);
        }
    }

    private void RunAudioSmoke()
    {
        _smokeAudioDone = true;
        if (_audio == null || _project == null)
        {
            _smokeAudioStatus = "no-audio-module";
            return;
        }

        try
        {
            var doc = _project.Current;
            var oldJson = System.Text.Json.JsonSerializer.Serialize(doc.Audio, ProjectDocument.JsonOptions);

            var s = doc.Audio;
            var enabledBefore = s.Enabled;
            s.FftSize = 2048;
            s.Gain = 1.0;
            s.Smoothing = 0.0;
            s.ShowOverlay = true;

            _audio.EnableForSmoke();

            // 120 BPM: 24 000 samples per beat at 48 kHz. Each beat has a
            // 100 ms 80 Hz burst; even beats add a 40 ms 3 kHz accent.
            const int rate = 48000;
            const int beatSamples = rate / 2;
            const int chunk = 2400;
            var buffer = new float[chunk];
            var beats = 8;
            for (var beat = 0; beat < beats; beat++)
            {
                for (var offset = 0; offset < beatSamples; offset += chunk)
                {
                    Array.Clear(buffer, 0, chunk);
                    for (var i = 0; i < chunk; i++)
                    {
                        var pos = offset + i;
                        if (pos < 4800)
                        {
                            var env = Math.Min(1.0, Math.Min(pos / 480.0, (4800 - pos) / 480.0));
                            buffer[i] += (float)(0.5 * env * Math.Sin(2 * Math.PI * 80.0 * pos / rate));
                            if (beat % 2 == 0 && pos < 1920)
                            {
                                var env2 = Math.Min(1.0, Math.Min(pos / 240.0, (1920 - pos) / 240.0));
                                buffer[i] += (float)(0.3 * env2 * Math.Sin(2 * Math.PI * 3000.0 * pos / rate));
                            }
                        }
                    }
                    _audio.InjectSamplesForSmoke(buffer);
                    _audio.Update(chunk / (double)rate);
                }
            }

            var onsets = _audio.OnsetCount;
            var bpm = _audio.Bpm;
            var beatOk = onsets >= 6 && onsets <= 12 && bpm >= 100 && bpm <= 140;

            // End on a continuous 200 ms bass tone so the last FFT window is 80 Hz only.
            var tailLength = 4 * chunk;
            var tailPos = 0;
            for (var c = 0; c < 4; c++)
            {
                for (var i = 0; i < chunk; i++)
                {
                    var pos = tailPos++;
                    var env = Math.Min(1.0, Math.Min(pos / 480.0, (tailLength - pos) / 480.0));
                    buffer[i] = (float)(0.5 * Math.Max(0, env) * Math.Sin(2 * Math.PI * 80.0 * pos / rate));
                }
                _audio.InjectSamplesForSmoke(buffer);
                _audio.Update(chunk / (double)rate);
            }

            var low = _audio.LowBand;
            var mid = _audio.MidBand;
            var high = _audio.HighBand;
            var rms = _audio.Rms;
            var devState = _audio.SourceState;
            var bandsOk = low > 0.05 && low > high * 5 && rms > 0.05;
            var spectrumOk = _audio.Spectrum.Length == 1024 && low > 0;

            _audio.DisableForSmoke();

            s.Gain = 2.5;
            s.ShowOverlay = false;
            _project.SaveNow("audio-smoke");
            _project.Reload();
            var reloaded = _project.Current;
            var persisted = Math.Abs(reloaded.Audio.Gain - 2.5) < 1e-9
                && !reloaded.Audio.ShowOverlay
                && reloaded.Audio.FftSize == 2048
                && reloaded.Audio.Enabled == enabledBefore
                && reloaded.SchemaVersion == ProjectDocument.CurrentSchemaVersion;

            var restored = System.Text.Json.JsonSerializer.Deserialize<AudioSettings>(
                oldJson, ProjectDocument.JsonOptions) ?? new AudioSettings();
            _project.Current.Audio = restored;
            _project.SaveNow("audio-smoke-restore");

            var ok = beatOk && bandsOk && spectrumOk && persisted;
            _smokeAudioStatus = $"{(ok ? "ok" : "fail")}:rate={_audio.SampleRate}"
                + $":fft={_audio.FftSize}:onsets={onsets}:bpm={bpm:F1}"
                + $":low={low:F3}:mid={mid:F3}:high={high:F3}:rms={rms:F3}"
                + $":persist={(persisted ? "ok" : "fail")}:dev={devState}";
            _logger?.Info($"[SMOKE] audio {_smokeAudioStatus}");
        }
        catch (Exception ex)
        {
            _smokeAudioStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] audio failed", ex);
        }
    }

    private string PrepareShaderSmokeDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "vj-shader-smoke");
        if (System.IO.Directory.Exists(dir)) System.IO.Directory.Delete(dir, true);
        System.IO.Directory.CreateDirectory(dir);

        File.WriteAllText(Path.Combine(dir, "smoke-pass.fs"),
@"uniform float u_time;
uniform vec2 u_resolution;
uniform float u_alpha;
uniform float u_audio_low;
uniform float u_audio_mid;
uniform float u_audio_high;
void main()
{
    vec2 uv = gl_FragCoord.xy / u_resolution;
    vec3 c = vec3(0.2, 0.8, 0.4)
        + vec3(uv.x * 0.0 + u_time * 0.0 + u_audio_low * 0.0
        + u_audio_mid * 0.0 + u_audio_high * 0.0);
    gl_FragColor = vec4(c, u_alpha);
}");

        File.WriteAllText(Path.Combine(dir, "smoke-fail.fs"),
@"uniform float u_time;
void main()
{
    gl_FragColor = vec4(1.0, 0.0, 0.0;
}");

        File.WriteAllText(Path.Combine(dir, "smoke-isf.isf"),
@"/*{
    ""DESCRIPTION"": ""Smoke ISF"",
    ""CATEGORY"": ""Generator"",
    ""INPUTS"": [
        { ""NAME"": ""speed"", ""TYPE"": ""float"", ""DEFAULT"": 1.0, ""MIN"": 0.0, ""MAX"": 4.0 }
    ]
}*/
void main()
{
    vec2 uv = gl_FragCoord.xy / RENDERSIZE;
    gl_FragColor = vec4(0.1, 0.2, 0.9 + 0.0 * speed * TIME + 0.0 * uv.x, u_alpha);
}");

        // Shadertoy-style aliases: the probe is white only if the renderer really
        // pushed values into iResolution, iTime and iFrame (unset -> black).
        var pack = Path.Combine(dir, "pack");
        System.IO.Directory.CreateDirectory(pack);
        File.WriteAllText(Path.Combine(pack, "alias.fs"),
@"uniform vec2 iResolution;
uniform float iTime;
uniform float iFrame;
uniform float u_delta;
void main()
{
    float r = step(100.0, iResolution.x);
    float g = step(0.001, iTime) * step(0.001, u_delta);
    float b = step(0.5, iFrame);
    gl_FragColor = vec4(r, g, b, 1.0);
}");

        _logger?.Info($"[Shader] smoke dir {dir}");
        return dir;
    }

    private void RunShaderSmoke()
    {
        if (_shader == null || _project == null || _render == null)
        {
            _smokeShaderStatus = "no-shader-module";
            _smokeShaderDone = true;
            return;
        }

        try
        {
            _shaderSmokeOldJson = System.Text.Json.JsonSerializer.Serialize(
                _project.Current.Shader, ProjectDocument.JsonOptions);
            _shaderSmokeLibOk = _shader.Entries.Count >= 4
                && _shader.Entries.Any(e => e.FileName.Contains('/'));

            if (!_shader.SelectByFile("smoke-pass.fs"))
            {
                _smokeShaderStatus = "fail:missing-pass";
                _smokeShaderDone = true;
                return;
            }
            _render.ResetShaderProbe();
            _shaderSmokeStage = 1;
            _shaderSmokeDeadline = DateTimeOffset.Now.AddSeconds(2);
            _logger?.Info($"[SMOKE] shader stage=pass lib={_shader.Entries.Count}");
        }
        catch (Exception ex)
        {
            _smokeShaderStatus = "error:" + ex.GetType().Name;
            _smokeShaderDone = true;
            _logger?.Error("[SMOKE] shader failed", ex);
        }
    }

    private void PollShaderSmoke()
    {
        if (_smokeShaderDone || _shaderSmokeStage == 0 || _shader == null || _project == null || _render == null)
            return;
        if (DateTimeOffset.Now < _shaderSmokeDeadline) return;

        try
        {
            switch (_shaderSmokeStage)
            {
                case 1:
                    _shaderSmokeProbe = _render.LastShaderProbe ?? "na";
                    _shaderSmokePassOk = _shader.ActiveCompiled
                        && ProbeIs(_shaderSmokeProbe, 51, 204, 102);
                    _shader.SelectByFile("smoke-isf.isf");
                    _render.ResetShaderProbe();
                    _shaderSmokeStage = 2;
                    _shaderSmokeDeadline = DateTimeOffset.Now.AddSeconds(2);
                    _logger?.Info($"[SMOKE] shader stage=isf probe={_shaderSmokeProbe} compiled={_shader.ActiveCompiled}");
                    break;

                case 2:
                    _shaderSmokeIsfProbe = _render.LastShaderProbe ?? "na";
                    _shaderSmokeIsfOk = _shader.ActiveCompiled
                        && ProbeIs(_shaderSmokeIsfProbe, 26, 51, 230);
                    _shader.SelectByFile("pack/alias.fs");
                    _render.ResetShaderProbe();
                    _shaderSmokeStage = 3;
                    _shaderSmokeDeadline = DateTimeOffset.Now.AddSeconds(2);
                    _logger?.Info($"[SMOKE] shader stage=alias isf_probe={_shaderSmokeIsfProbe} compiled={_shader.ActiveCompiled}");
                    break;

                case 3:
                    _shaderSmokeAliasProbe = _render.LastShaderProbe ?? "na";
                    _shaderSmokeAliasOk = _shader.ActiveCompiled
                        && ProbeIs(_shaderSmokeAliasProbe, 255, 255, 255);
                    // Hot reload: swap the file under the active shader and let the
                    // ~1 s library poll pick it up without restarting.
                    _shader.SelectByFile("smoke-pass.fs");
                    _render.ResetShaderProbe(_shader.Revision + 1);
                    File.WriteAllText(Path.Combine(_shader.Directory, "smoke-pass.fs"),
@"uniform float u_alpha;
void main()
{
    gl_FragColor = vec4(0.9, 0.2, 0.1, u_alpha);
}");
                    _shaderSmokeStage = 4;
                    _shaderSmokeDeadline = DateTimeOffset.Now.AddSeconds(4);
                    _logger?.Info($"[SMOKE] shader stage=hot alias_probe={_shaderSmokeAliasProbe} revision={_shader.Revision}");
                    break;

                case 4:
                    _shaderSmokeHotProbe = _render.LastShaderProbe ?? "na";
                    _shaderSmokeHotOk = _shader.ActiveCompiled
                        && ProbeIs(_shaderSmokeHotProbe, 230, 51, 26);
                    _shader.SelectByFile("smoke-fail.fs");
                    _shaderSmokeStage = 5;
                    _shaderSmokeDeadline = DateTimeOffset.Now.AddSeconds(2);
                    _logger?.Info($"[SMOKE] shader stage=fail hot_probe={_shaderSmokeHotProbe} compiled={_shader.ActiveCompiled} revision={_shader.Revision}");
                    break;

                case 5:
                    _shaderSmokeFailOk = !_shader.ActiveCompiled
                        && !string.IsNullOrEmpty(_shader.ActiveLog);

                    var s = _project.Current.Shader;
                    s.Alpha = 0.333;
                    _shader.SetEnabled(false);
                    _project.SaveNow("shader-smoke");
                    _project.Reload();
                    var reloaded = _project.Current;
                    _shaderSmokePersistOk = reloaded.SchemaVersion == ProjectDocument.CurrentSchemaVersion
                        && Math.Abs(reloaded.Shader.Alpha - 0.333) < 1e-9
                        && !reloaded.Shader.Enabled;

                    var restored = System.Text.Json.JsonSerializer.Deserialize<ShaderSettings>(
                        _shaderSmokeOldJson, ProjectDocument.JsonOptions) ?? new ShaderSettings();
                    _project.Current.Shader = restored;
                    _project.SaveNow("shader-smoke-restore");

                    var ok = _shaderSmokeLibOk && _shaderSmokePassOk && _shaderSmokeIsfOk
                        && _shaderSmokeAliasOk && _shaderSmokeHotOk
                        && _shaderSmokeFailOk && _shaderSmokePersistOk;
                    _smokeShaderStatus = $"{(ok ? "ok" : "fail")}:lib={_shader.Entries.Count}"
                        + $":pass={(_shaderSmokePassOk ? "ok" : "fail")}:probe={_shaderSmokeProbe}"
                        + $":isf={(_shaderSmokeIsfOk ? "ok" : "fail")}:isf_probe={_shaderSmokeIsfProbe}"
                        + $":alias={(_shaderSmokeAliasOk ? "ok" : "fail")}:alias_probe={_shaderSmokeAliasProbe}"
                        + $":hot={(_shaderSmokeHotOk ? "ok" : "fail")}:hot_probe={_shaderSmokeHotProbe}"
                        + $":fail={(_shaderSmokeFailOk ? "ok" : "fail")}"
                        + $":persist={(_shaderSmokePersistOk ? "ok" : "fail")}"
                        + $":log={(_shader.ActiveLog.Length > 60 ? _shader.ActiveLog.Substring(0, 60) : _shader.ActiveLog).Replace('\n', ' ')}";
                    _logger?.Info($"[SMOKE] shader {_smokeShaderStatus}");
                    _smokeShaderDone = true;
                    break;
            }
        }
        catch (Exception ex)
        {
            _smokeShaderStatus = "error:" + ex.GetType().Name;
            _smokeShaderDone = true;
            _logger?.Error("[SMOKE] shader failed", ex);
        }
    }

    private static bool ProbeIs(string probe, int r, int g, int b)
    {
        if (!probe.StartsWith("px=", StringComparison.Ordinal)) return false;
        var parts = probe.Substring(3).Split(',');
        if (parts.Length < 3) return false;
        return int.TryParse(parts[0], out var pr)
            && int.TryParse(parts[1], out var pg)
            && int.TryParse(parts[2], out var pb)
            && Math.Abs(pr - r) <= 8 && Math.Abs(pg - g) <= 8 && Math.Abs(pb - b) <= 8;
    }

    private int _genSmokeStage;
    private DateTimeOffset _genSmokeDeadline;
    private readonly System.Collections.Generic.List<string> _genSmokeProbes = new();
    private readonly System.Collections.Generic.List<bool> _genSmokeCompiled = new();

    private void PollGenerativeSmoke(int elapsed)
    {
        if (_generative == null || _project == null || _render == null) return;
        if (_genSmokeStage == 0)
        {
            if (elapsed < 3) return;
            _generative.SelectMode("noise");
            _render.ResetGenerativeProbe();
            _genSmokeStage = 1;
            _genSmokeDeadline = DateTimeOffset.Now.AddSeconds(2);
            return;
        }
        if (DateTimeOffset.Now < _genSmokeDeadline) return;

        _genSmokeProbes.Add(_render.LastGenerativeProbe ?? "na");
        _genSmokeCompiled.Add(_generative.ActiveCompiled);
        var modes = GenerativeModule.Modes;
        if (_genSmokeStage < modes.Length)
        {
            _generative.SelectMode(modes[_genSmokeStage]);
            _render.ResetGenerativeProbe();
            _genSmokeStage++;
            _genSmokeDeadline = DateTimeOffset.Now.AddSeconds(2);
            return;
        }

        var ok = _genSmokeCompiled.Count == modes.Length
            && _genSmokeCompiled.All(c => c)
            && _genSmokeProbes.All(ProbeNonBlack);

        // Persist check: schema v8 must round-trip the generative block.
        var g = _project.Current.Generative;
        g.Mode = "feedback";
        g.Speed = 1.5;
        g.Alpha = 0.8;
        _project.SaveNow("generative-smoke");
        _project.Reload();
        var reloaded = _project.Current;
        var persisted = reloaded.SchemaVersion == ProjectDocument.CurrentSchemaVersion
            && reloaded.Generative.Mode == "feedback"
            && Math.Abs(reloaded.Generative.Speed - 1.5) < 1e-9
            && Math.Abs(reloaded.Generative.Alpha - 0.8) < 1e-9;

        _generative.SetEnabled(false);
        _project.SaveNow("generative-smoke-off");

        _smokeGenerativeStatus = $"{(ok && persisted ? "ok" : "fail")}:modes={string.Join(',', modes)}"
            + $":probes={string.Join('|', _genSmokeProbes)}:persist={(persisted ? "ok" : "fail")}";
        _logger?.Info($"[SMOKE] generative {_smokeGenerativeStatus}");
        _smokeGenerativeDone = true;
    }

    private bool _cinemaSmokeStarted;

    private void PollCinemaSmoke(int elapsed)
    {
        if (_cinema == null || _project == null || _scenes == null) return;

        if (!_cinemaSmokeStarted)
        {
            if (elapsed < 3) return;
            _cinemaSmokeStarted = true;
            _cinemaSmokeOldJson = System.Text.Json.JsonSerializer.Serialize(
                _project.Current.Cinema, ProjectDocument.JsonOptions);
            try
            {
                _scenes.EnsureScenes(2);
                var c = _project.Current.Cinema;
                c.Cues.Clear();
                c.Position = 0;
                c.Playing = false;
                c.Loop = false;
                c.Bpm = 0;
                _cinema.AddCue(1.0, "scene.switch", "1");
                _cinema.AddCue(2.0, "generative.mode", "particles");
                _cinema.AddCue(3.0, "scene.switch", "0");
                _cinema.AddCue(3.5, "generative.mode", "off");
                _cinema.Play();
                _logger?.Info("[SMOKE] cinema stage=play cues=4");
            }
            catch (Exception ex)
            {
                _smokeCinemaStatus = "error:" + ex.GetType().Name;
                _smokeCinemaDone = true;
                _logger?.Error("[SMOKE] cinema failed", ex);
            }
            return;
        }

        if (elapsed < 9) return;

        try
        {
            var firedOk = _cinema.FiredCount >= 3
                && _cinema.LastFired != null
                && _scenes.ActiveSceneIndex == 0; // cue 3 voltou para a cena 0
            var genOk = _generative != null && !_generative.Enabled; // cue 4 desligou
            var posOk = _cinema.Position > 3.0;

            // Persist check: cues + transport round-trip through schema v9.
            _project.SaveNow("cinema-smoke");
            _project.Reload();
            var reloaded = _project.Current;
            var persisted = reloaded.SchemaVersion == ProjectDocument.CurrentSchemaVersion
                && reloaded.Cinema.Cues.Count == 4
                && reloaded.Cinema.Cues.Any(c => c.Action == "generative.mode" && c.Target == "particles")
                && reloaded.Cinema.Cues.Any(c => c.Action == "scene.switch" && c.Target == "1");

            // Phase 12 coverage: setlist swap, speed clamp and MIDI-clock advance.
            var setlistOk = false;
            var speedOk = false;
            var clockOk = false;
            var autoNextOk = false;
            var ltcOk = false;
            try
            {
                var live = _project.Current.Cinema;
                live.Setlists.Clear();
                live.ActiveSetlist = "";
                live.Speed = 1.0;
                live.ClockSync = false;
                _cinema.SaveSetlist("smoke-song");
                live.Cues.Clear();
                _cinema.AddCue(9.9, "scene.switch", "0");
                setlistOk = live.Setlists.Count == 1
                    && _cinema.LoadSetlist("smoke-song")
                    && live.Cues.Count == 4
                    && live.Position == 0;
                _cinema.SetSpeed(2.0);
                _cinema.SetSpeed(99);
                speedOk = Math.Abs(live.Speed - 4.0) < 0.001;
                live.Enabled = true;
                live.Playing = true;
                live.ClockSync = true;
                live.Position = 0;
                for (var i = 0; i < 8; i++)
                {
                    _cinema.OnMidiClock();
                    System.Threading.Thread.Sleep(25); // realistic 40ms pulse spacing
                }
                clockOk = live.Position > 0.05;
                live.ClockSync = false;
                live.Playing = false;
                live.Enabled = false;

                // Auto-next: end of timeline with an active setlist must load
                // the next one and keep playing (QLab playlist semantics).
                try
                {
                    live.AutoNext = true;
                    _cinema.SaveSetlist("smoke-song-2");
                    _cinema.LoadSetlist("smoke-song");
                    live.Position = _cinema.Duration - 0.02;
                    live.Playing = true;
                    live.Enabled = true;
                    _cinema.Update(0.1);
                    autoNextOk = string.Equals(live.ActiveSetlist, "smoke-song-2", StringComparison.OrdinalIgnoreCase)
                        && live.Position == 0
                        && live.Playing;
                    live.AutoNext = false;
                    live.Playing = false;
                    live.Enabled = false;
                }
                catch { }

                // LTC end-to-end: synthetic SMPTE audio -> AudioModule decoder
                // -> LtcFrameReady -> CinemaModule.OnLtc -> playhead snap.
                try
                {
                    if (_audio != null)
                    {
                        _audio.EnableForSmoke();
                        // 30 frames from ff=0 keeps every BCD digit valid
                        // (tens-of-frames is only 2 bits — no carry logic).
                        var pcm = Vj_S0le_0.Audio.LtcEncoder.Render(
                            _audio.SampleRate, 30, 0, 0, 30, 0, 30);
                        var chunk = 8192;
                        for (var off = 0; off + chunk <= pcm.Length; off += chunk)
                        {
                            var part = new float[chunk];
                            Array.Copy(pcm, off, part, 0, chunk);
                            _audio.InjectSamplesForSmoke(part);
                            _audio.Update(chunk / (double)_audio.SampleRate);
                        }
                        live.LtcSync = true;
                        live.LtcFps = 30;
                        var lastLtc = _audio.LastLtc;
                        if (lastLtc != null) _cinema.OnLtc(lastLtc);
                        ltcOk = lastLtc != null
                            && lastLtc.TimelineSeconds > 30.0 && lastLtc.TimelineSeconds < 31.0
                            && _cinema.LastLtcSeconds > 29.5
                            && Math.Abs(live.Position - Math.Min(lastLtc.TimelineSeconds, _cinema.Duration)) < 0.01;
                        live.LtcSync = false;
                        _audio.DisableForSmoke();
                    }
                }
                catch { }
            }
            catch { }

            var restored = System.Text.Json.JsonSerializer.Deserialize<CinemaSettings>(
                _cinemaSmokeOldJson, ProjectDocument.JsonOptions) ?? new CinemaSettings();
            _project.Current.Cinema = restored;
            _project.SaveNow("cinema-smoke-restore");
            _cinema.Stop();

            var ok = firedOk && genOk && posOk && persisted && setlistOk && speedOk && clockOk && autoNextOk && ltcOk;
            _smokeCinemaStatus = $"{(ok ? "ok" : "fail")}:pos={_cinema.Position:F1}s"
                + $":fired={_cinema.FiredCount}:last={_cinema.LastFired}"
                + $":scene={_scenes.ActiveSceneIndex}:gen={(_generative?.Enabled == true)}"
                + $":persist={(persisted ? "ok" : "fail")}"
                + $":setlist={(setlistOk ? "ok" : "fail")}:speed={(speedOk ? "ok" : "fail")}:clock={(clockOk ? "ok" : "fail")}"
                + $":autonext={(autoNextOk ? "ok" : "fail")}:ltc={(ltcOk ? "ok" : "fail")}";
            _logger?.Info($"[SMOKE] cinema {_smokeCinemaStatus}");
        }
        catch (Exception ex)
        {
            _smokeCinemaStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] cinema failed", ex);
        }
        _smokeCinemaDone = true;
    }

    private void PollVideoArtSmoke(int elapsed)
    {
        if (_media == null || _project == null || _scenes == null) return;

        if (!_videoArtSmokeStarted)
        {
            if (elapsed < 3) return;
            _videoArtSmokeStarted = true;
            var video = FindSmokeVideo();
            if (video == null)
            {
                _smokeVideoArtStatus = "no-sample";
                _smokeVideoArtDone = true;
                _logger?.Warn("[SMOKE] videoart: no local mp4 sample found");
                return;
            }
            try
            {
                _videoArtSmokeOldJson = System.Text.Json.JsonSerializer.Serialize(
                    _project.Current.Scenes, ProjectDocument.JsonOptions);

                _scenes.EnsureScenes(2);
                var active = _scenes.ActiveSceneIndex;
                _videoArtSmokeScene = active;
                var scene = _project.Current.Scenes[active];
                scene.Layers.Clear();
                var layer = new LayerData
                {
                    Name = "videoart-smoke",
                    MediaUri = video,
                    Opacity = 1.0,
                    Visible = true,
                    Loop = "pingpong",
                    InPoint = 0.0,
                    OutPoint = 2.0,
                    Speed = 1.0
                };
                scene.Layers.Add(layer);
                // Rebuild the active scene in place (no crossfade) to isolate
                // whether NV12-in-scene crashes outside transitions.
                _scenes.SetLayerOpacity(0, 1.0);
                _videoArtMinPos = double.MaxValue;
                _videoArtMaxPos = 0;
                _videoArtSawReverse = false;
                _videoArtPrevPos = -1;
                _logger?.Info($"[SMOKE] videoart stage=pingpong in=0 out=2 uri={Path.GetFileName(video)}");
            }
            catch (Exception ex)
            {
                _smokeVideoArtStatus = "error:" + ex.GetType().Name;
                _smokeVideoArtDone = true;
                _logger?.Error("[SMOKE] videoart failed", ex);
            }
            return;
        }

        // Track position bounds and direction reversals while the clip runs.
        var transport = _scenes.Layers
            .Select(l => l.Source)
            .OfType<IVideoTransport>()
            .FirstOrDefault();
        if (transport != null)
        {
            var pos = transport.PositionSeconds;
            if (pos > 0)
            {
                if (pos < _videoArtMinPos) _videoArtMinPos = pos;
                if (pos > _videoArtMaxPos) _videoArtMaxPos = pos;
                if (_videoArtPrevPos >= 0 && pos < _videoArtPrevPos - 0.15) _videoArtSawReverse = true;
                _videoArtPrevPos = pos;
            }
        }

        if (elapsed < 12) return;

        try
        {
            var scenesJson = System.Text.Json.JsonSerializer.Serialize(
                _project.Current.Scenes, ProjectDocument.JsonOptions);
            var si = _videoArtSmokeScene >= 0 ? _videoArtSmokeScene : 0;
            var persisted = _project.Current.Scenes[si].Layers.Any(l => l.Loop == "pingpong" && l.OutPoint == 2.0);
            _project.SaveNow("videoart-smoke");
            _project.Reload();
            persisted = persisted && _project.Current.Scenes[si].Layers.Any(l => l.Loop == "pingpong" && l.OutPoint == 2.0);

            var old = System.Text.Json.JsonSerializer.Deserialize<List<SceneData>>(
                _videoArtSmokeOldJson, ProjectDocument.JsonOptions);
            if (old != null) _project.Current.Scenes = old;
            _project.SaveNow("videoart-smoke-restore");

            if (transport == null)
            {
                _smokeVideoArtStatus = "fail:no-transport";
                _smokeVideoArtDone = true;
                _logger?.Info("[SMOKE] videoart fail:no-transport");
                return;
            }
            var minPos = _videoArtMinPos == double.MaxValue ? 0 : _videoArtMinPos;
            var regionOk = _videoArtSawReverse
                && _videoArtMaxPos <= 2.6
                && minPos <= 1.2;
            var ok = persisted && regionOk;
            _smokeVideoArtStatus = $"{(ok ? "ok" : "fail")}:pos={minPos:F1}..{_videoArtMaxPos:F1}s"
                + $":reverse={_videoArtSawReverse}:persist={(persisted ? "ok" : "fail")}";
            _logger?.Info($"[SMOKE] videoart {_smokeVideoArtStatus}");
        }
        catch (Exception ex)
        {
            _smokeVideoArtStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] videoart failed", ex);
        }
        _smokeVideoArtDone = true;
    }

    /// <summary>
    /// Wall smoke: forces quadrant mode (4 cells, 2 scenes) for a few seconds,
    /// verifies the renderer stays healthy, then restores wall settings.
    /// Deterministic on any screen count.
    /// </summary>
    private void PollWallSmoke(int elapsed)
    {
        if (_project == null || _render == null) { _smokeWallDone = true; return; }

        if (_smokeWallOldJson == null)
        {
            _smokeWallOldJson = System.Text.Json.JsonSerializer.Serialize(
                _project.Current.Wall, ProjectDocument.JsonOptions);
            var wall = _project.Current.Wall;
            wall.Enabled = true;
            wall.Quadrants = true;
            wall.ConsoleScreen = -1; // cells mode: console_screen>=0 yields zero cells
            wall.Scenes = new List<int> { 0, 1, 0, 1 };
            _scenes?.EnsureScenes(2);
            _scenes?.InvalidateWallCache();
            // Exercise the per-cell gen_mode path: scene 1 overrides to
            // 'geometry' while the global mode stays 'noise'.
            _project.Current.Scenes[1].GenMode = "geometry";
            _generative?.SetEnabled(true, markDirty: false);
            _project.MarkDirty("wall-smoke");
            _logger?.Info($"[SMOKE] wall stage=quads scenes=2 cells=4 gen=on scene1=geometry " +
                          $"dbg genmode1='{_scenes?.GenModeForScene(1)}' count={_project.Current.Scenes.Count}");
        }

        // Second stage: mirror on — every cell must follow the active scene.
        if (elapsed >= 4 && !_smokeWallMirrorSet)
        {
            _smokeWallMirrorSet = true;
            _project.Current.Wall.Mirror = true;
            _project.MarkDirty("wall-smoke-mirror");
            _logger?.Info("[SMOKE] wall stage=mirror on");
        }

        if (elapsed < 12) return;

        var health = _render.Health;
        var cellsNow = _render.WallCellCount;
        var ok = health == ModuleHealth.Healthy && cellsNow == 4;
        _smokeWallStatus = $"{(ok ? "ok" : "fail")}:cells={cellsNow}:mirror={(_smokeWallMirrorSet ? "on" : "off")}:health={health}";
        try
        {
            var old = System.Text.Json.JsonSerializer.Deserialize<WallSettings>(
                _smokeWallOldJson, ProjectDocument.JsonOptions) ?? new WallSettings();
            _project.Current.Wall = old;
            _scenes?.InvalidateWallCache();
            _project.SaveNow("wall-smoke-restore");
        }
        catch (Exception ex)
        {
            _logger?.Warn($"[SMOKE] wall restore failed: {ex.Message}");
        }
        _smokeWallDone = true;
        _logger?.Info($"[SMOKE] wall {_smokeWallStatus}");
    }

    private static bool ProbeNonBlack(string probe)
    {
        // Legacy single-pixel probes (kept so old logs/contracts stay readable).
        if (probe.StartsWith("px=", StringComparison.Ordinal))
        {
            var parts = probe.Substring(3).Split(',');
            if (parts.Length < 3) return false;
            return int.TryParse(parts[0], out var r)
                && int.TryParse(parts[1], out var g)
                && int.TryParse(parts[2], out var b)
                && r + g + b > 15;
        }

        // New grid probe: lit is an integer count of non-black samples out of
        // all samples, so a tiny fraction rounded to "0%" is still a hit.
        foreach (var field in probe.Split(':'))
        {
            if (!field.StartsWith("lit=", StringComparison.Ordinal)) continue;
            var ratio = field.Substring(4).Split('/');
            return ratio.Length == 2
                && int.TryParse(ratio[0], out var lit)
                && int.TryParse(ratio[1], out var total)
                && total > 0 && lit > 0;
        }
        return false;
    }

    private void RunMappingSmoke()
    {
        if (_mapping == null)
        {
            _smokeMappingDone = true;
            _smokeMappingStatus = "no-mapping-module";
            return;
        }
        try
        {
            // Stage 1: one full-frame surface so the center probe must read the
            // solid red asset through the homography.
            EnsureSmokeSceneAssets(out var png, out _);
            _mapping.ClearSurfaces();
            _mapping.AddSurface("Smoke Full", png, SurfaceCorner.UnitSquare());
            _render?.ResetMappingProbe();
            _mappingSmokeStage = 1;
            _mappingSmokeDeadline = DateTimeOffset.UtcNow.AddSeconds(3);
            _smokeMappingStatus = "pending";
            _logger?.Info("[SMOKE] mapping: probe stage (1 full-frame surface)");
        }
        catch (Exception ex)
        {
            _smokeMappingDone = true;
            _smokeMappingStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] mapping smoke failed", ex);
        }
    }

    private void PollMappingSmoke()
    {
        if (_mappingSmokeStage == 0 || _mapping == null || _project == null) return;
        try
        {
            if (_mappingSmokeStage == 1)
            {
                var probe = _render?.LastMappingProbe;
                if (probe != null)
                {
                    _mappingSmokeProbe = probe;
                    StartMappingFpsStage();
                }
                else if (DateTimeOffset.UtcNow >= _mappingSmokeDeadline)
                {
                    _smokeMappingStatus = "timeout:probe";
                    _mappingSmokeStage = 0;
                    _smokeMappingDone = true;
                    _logger?.Warn("[SMOKE] mapping probe timeout");
                }
                return;
            }

            if (_mappingSmokeStage == 2)
            {
                if (DateTimeOffset.UtcNow < _mappingSmokeDeadline) return;

                var seconds = (DateTimeOffset.UtcNow - _mappingSmokeStart).TotalSeconds;
                var fps8 = seconds > 0 ? (_frameCount - _mappingSmokeStartFrames) / seconds : 0;

                // Save/reload must reproduce the same corners (schema v3).
                var expected = _mapping.Surfaces.ToList();
                _project.SaveNow("mapping-smoke");
                _project.Reload();
                _mapping.Rebuild();
                var actual = _mapping.Surfaces;
                var persist = expected.Count == actual.Count;
                for (var i = 0; i < actual.Count && persist; i++)
                    persist = actual[i].CornersEqual(expected[i]);

                _smokeMappingStatus =
                    $"ok:surfaces={actual.Count}:persist={(persist ? "ok" : "fail")}:probe={_mappingSmokeProbe}:fps8={fps8:F1}";
                _logger?.Info($"[SMOKE] mapping {_smokeMappingStatus}");

                // Do not leave the smoke surfaces behind for the next run.
                _mapping.ClearSurfaces();
                _mappingSmokeStage = 0;

                // Stage 3: the same shader must accept an NV12 video surface.
                var video = _mediaFile ?? FindSmokeVideo();
                if (video != null && _media != null)
                {
                    _mapping.AddSurface("Smoke NV12", video, SurfaceCorner.UnitSquare());
                    _mappingProbeReset = false;
                    _mappingSmokeStage = 3;
                    _mappingSmokeDeadline = DateTimeOffset.UtcNow.AddSeconds(6);
                    _logger?.Info($"[SMOKE] mapping: nv12 surface stage uri={video}");
                }
                else
                {
                    _smokeMappingStatus += ":nv12=na";
                    _smokeMappingDone = true;
                    _project.SaveNow("mapping-smoke-cleanup");
                    _logger?.Info($"[SMOKE] mapping {_smokeMappingStatus}");
                }
                return;
            }

            if (_mappingSmokeStage == 3)
            {
                if (!_mappingProbeReset)
                {
                    var source = _mapping.Layers.FirstOrDefault()?.Source;
                    if (source != null && source.Width > 0 && source.Height > 0 && source.HasFrame)
                    {
                        _render?.ResetMappingProbe();
                        _mappingProbeReset = true;
                        _mappingSmokeDeadline = DateTimeOffset.UtcNow.AddSeconds(4);
                    }
                    else if (DateTimeOffset.UtcNow >= _mappingSmokeDeadline)
                    {
                        _smokeMappingStatus += $":nv12=timeout:{source?.State}";
                        _mappingSmokeStage = 0;
                        _smokeMappingDone = true;
                        _mapping.ClearSurfaces();
                        _project.SaveNow("mapping-smoke-cleanup");
                        _logger?.Warn($"[SMOKE] mapping {_smokeMappingStatus}");
                    }
                    return;
                }

                var probe = _render?.LastMappingProbe;
                if (probe == null && DateTimeOffset.UtcNow < _mappingSmokeDeadline) return;

                _smokeMappingStatus += $":nv12={probe ?? "timeout"}";
                _mappingSmokeStage = 0;
                _smokeMappingDone = true;
                _mapping.ClearSurfaces();
                _project.SaveNow("mapping-smoke-cleanup");
                _logger?.Info($"[SMOKE] mapping {_smokeMappingStatus}");
            }
        }
        catch (Exception ex)
        {
            _smokeMappingStatus = "error:" + ex.GetType().Name;
            _mappingSmokeStage = 0;
            _smokeMappingDone = true;
            _logger?.Error("[SMOKE] mapping poll failed", ex);
        }
    }

    private void StartMappingFpsStage()
    {
        if (_mapping == null) return;
        _mapping.ClearSurfaces();
        EnsureSmokeSceneAssets(out var png, out _);
        for (var row = 0; row < 2; row++)
        {
            for (var col = 0; col < 4; col++)
            {
                var x0 = 0.01 + col * 0.245;
                var y0 = 0.02 + row * 0.48;
                _mapping.AddSurface($"Smoke {row * 4 + col + 1}", png,
                    SurfaceCorner.Inset(x0, y0, x0 + 0.235, y0 + 0.46));
            }
        }
        _mappingSmokeStartFrames = _frameCount;
        _mappingSmokeStart = DateTimeOffset.UtcNow;
        _mappingSmokeDeadline = _mappingSmokeStart.AddSeconds(4);
        _mappingSmokeStage = 2;
        _logger?.Info("[SMOKE] mapping: fps stage (8 surfaces)");
    }

    private static string? FindSmokeVideo()    {
        var candidates = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "blobtrack-invert-20261120-234909.mp4"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "rotroscop-20261129-180714.mp4"),
        };
        foreach (var c in candidates) if (File.Exists(c)) return c;
        var downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        if (Directory.Exists(downloads))
        {
            var f = Directory.EnumerateFiles(downloads, "*.mp4").FirstOrDefault();
            if (f != null) return f;
        }
        return null;
    }

    // The probe reports "nonblack=46%". A real camera scene never fills a
    // block completely: clothes and shadow leave part of it dark, so demanding
    // 100% reported a working feed as black. Anything unparseable counts as
    // "not measured" and must never pass as an image.
    private static double ParseNonBlack(string? probe)
    {
        if (probe == null) return 0;
        var i = probe.IndexOf("nonblack=", StringComparison.Ordinal);
        if (i < 0) return 0;
        var span = probe.Substring(i + "nonblack=".Length);
        var end = span.IndexOf(':');
        if (end >= 0) span = span.Substring(0, end);
        return double.TryParse(span.TrimEnd('%'),
            System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var v)
            ? v / 100.0
            : 0;
    }

    // --webcam names a device, but naming a device does not put it on screen:
    // the renderer draws the compiled scene, and the default scene holds a
    // shader. Passing --webcam used to open the camera and still show the
    // shader, which reads as "the camera is broken". So a camera given on the
    // command line is staged as a layer, the same path a saved cue takes.
    private bool StageWebcamOnLaunch => _webcamUriFromArgs && !_smokeWebcam;

    private void StageWebcamIntoScene()
    {
        if (_project == null || _scenes == null || _media == null) return;
        try
        {
            _scenes.EnsureScenes(1);
            var scene = _project.Current.Scenes[_scenes.ActiveSceneIndex];
            if (scene.Layers.Count == 1 &&
                string.Equals(scene.Layers[0].MediaUri, _webcamUri, StringComparison.OrdinalIgnoreCase))
                return;
            scene.Layers.Clear();
            scene.Layers.Add(new LayerData
            {
                Name = "webcam",
                MediaUri = _webcamUri,
                Opacity = 1.0,
                Visible = true,
                Loop = "loop",
                Speed = 1.0
            });
            // Reapply compiles the document into what the renderer draws.
            _scenes.Reapply();
            if (_render != null)
                _render.MediaMode = Vj_S0le_0.Render.MediaFillMode.Fit;
            _logger?.Info($"[Webcam] staged '{_webcamUri}' on scene '{scene.Name}' " +
                          $"(compiled layers={_scenes.Layers.Count}, MediaMode=Fit)");
        }
        catch (Exception ex)
        {
            _logger?.Warn($"[Webcam] staging failed: {ex.Message}");
        }
    }

    private void RunWebcamSmoke()
    {
        _smokeWebcamDone = true;
        if (_media == null)
        {
            _smokeWebcamStatus = "no-media-module";
            return;
        }
        try
        {
            // Never block the UI thread here: the render loop is what advances
            // MediaCapture. The smoke timer polls PollWebcamSmoke() every tick.
            _smokeWebcamSource = _media.Resolve(_webcamUri);

            // Opening the camera proves the driver works, nothing more. To verify
            // that an image actually reaches the screen, put the camera on a layer
            // of the active scene (same path a real cue uses) and probe the
            // framebuffer afterwards.
            try
            {
                _smokeWebcamOldScenes = System.Text.Json.JsonSerializer.Serialize(
                    _project!.Current.Scenes, ProjectDocument.JsonOptions);
                _scenes!.EnsureScenes(1);
                var scene = _project.Current.Scenes[_scenes.ActiveSceneIndex];
                scene.Layers.Clear();
                scene.Layers.Add(new LayerData
                {
                    Name = "webcam-smoke",
                    MediaUri = _webcamUri,
                    Opacity = 1.0,
                    Visible = true,
                    Loop = "loop",
                    Speed = 1.0
                });
                // The renderer draws SceneModule.Layers, not the document. Editing
                // the document alone changes nothing on screen (a probe would then
                // read an empty composition and look "fine"). Reapply compiles the
                // scene before we claim the image is on the output.
                _scenes.Reapply();
                var staged = _scenes.Layers.Count;
                // The operator reported the camera picture looking stretched
                // off-center; Fit keeps the source aspect and crops the overflow.
                if (_render != null && _render.MediaMode == Vj_S0le_0.Render.MediaFillMode.Fill)
                {
                    _smokeMediaModeOld = _render.MediaMode;
                    _render.MediaMode = Vj_S0le_0.Render.MediaFillMode.Fit;
                    _logger?.Info("[SMOKE] webcam staged with MediaMode=Fit (aspect honoured)");
                }
                _smokeWebcamStageShow = true;
                _logger?.Info($"[SMOKE] webcam staged on layer 0 of scene '{scene.Name}' (compiled layers={staged})");
                if (staged == 0)
                    _logger?.Warn("[SMOKE] webcam staging compiled to zero layers: the image cannot reach the output");
            }
            catch (Exception ex)
            {
                _logger?.Warn($"[SMOKE] webcam staging failed: {ex.Message}");
            }

            _smokeWebcamDeadline = DateTimeOffset.UtcNow.AddSeconds(10);
            PollWebcamSmoke();
        }
        catch (Exception ex)
        {
            _smokeWebcamStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] webcam smoke failed", ex);
        }
    }

    /// <summary>
    /// Reports what the Kinect actually delivers: connection, skeleton frames
    /// received and joints tracked. "Connected" alone proves nothing — a sensor
    /// with no one in front of it still connects, and that is exactly the state
    /// that fools an operator.
    /// </summary>
    private void RunKinectSmoke()
    {
        _smokeKinectDone = true;
        var k = _kinect;
        if (k == null)
        {
            _smokeKinectStatus = "no-module";
            return;
        }
        try
        {
            var since = k.SecondsSinceSkeleton;
            _smokeKinectStatus = k.IsConnected
                ? $"ok:bridge=live:frames={k.SkeletonFrames}:joints={k.TrackedJoints}" +
                  $":since_s={(since < 0 ? "none" : since.ToString("F1"))}" +
                  (k.SkeletonFrames == 0 ? ":NO-BODY(ninguem em frente ao sensor)" : "")
                : $"unavailable:{(k.LastError ?? "unknown")}";
            _logger?.Info($"[SMOKE] kinect {_smokeKinectStatus}");
        }
        catch (Exception ex)
        {
            _smokeKinectStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] kinect failed", ex);
        }
    }

    private void RunTrackingSmoke()
    {
        _smokeTrackingDone = true;
        var t = _tracking;
        if (t == null)
        {
            _smokeTrackingStatus = "no-module";
            return;
        }
        try
        {
            var wasEnabled = t.Enabled;
            var oldSource = t.Settings.Source;
            var oldSmoothing = t.Settings.Smoothing;
            t.InjectSyntheticForSmoke();
            // allow smoothing to settle deterministically
            for (int i = 0; i < 4; i++) t.Update(1.0 / 30.0);
            var ok = t.Enabled
                && t.Presence > 0.5f
                && t.HandRightUp > 0.5f
                && t.HandLeftUp < 0.5f
                && t.CenterX > 0.3f && t.CenterX < 0.7f
                && t.Status == "synthetic";
            _smokeTrackingStatus = (ok ? "ok" : "fail")
                + $":presence={t.Presence:F2}:motion={t.Motion:F2}:cx={t.CenterX:F2}:cy={t.CenterY:F2}"
                + $":handL={t.HandLeftUp:F2}:handR={t.HandRightUp:F2}:status={t.Status}";

            // webcam_motion: frame-diff path without a camera — inject two
            // synthetic BGRA frames (static, then a bright block on the right)
            // and verify motion/presence/centroid respond.
            var wc = SmokeWebcamMotion(t);
            _smokeTrackingStatus += $":webcam={(wc ? "ok" : "fail")}";
            // kinect_depth: absolute proximity signals — inject frames and
            // verify presence holds even with a STATIC subject (the whole
            // point vs. the diff-based webcam path), no hardware needed.
            var kd = SmokeKinectDepth(t);
            _smokeTrackingStatus += $":kinectdepth={(kd ? "ok" : "fail")}";
            // restore neutral/off (no side effects)
            t.Settings.Enabled = wasEnabled;
            t.Settings.Source = oldSource;
            t.Settings.Smoothing = oldSmoothing;
            if (!wasEnabled)
            {
                t.Settings.Enabled = false;
                t.Update(0);
            }
            _logger?.Info($"[SMOKE] tracking {_smokeTrackingStatus}");
        }
        catch (Exception ex)
        {
            _smokeTrackingStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] tracking failed", ex);
        }
    }

    /// <summary>
    /// Smoke do caminho webcam_motion sem câmera: injeta dois frames BGRA
    /// (campo escuro → campo escuro + bloco claro à direita) e confere se
    /// presença/movimento/centroide respondem. Determinístico: smoothing=0.
    /// </summary>
    private bool SmokeWebcamMotion(Vj_S0le_0.Tracking.TrackingModule t)
    {
        const int w = 160, h = 120;
        var frameA = new byte[w * h * 4];
        var frameB = new byte[w * h * 4];
        for (int i = 0; i < w * h; i++)
        {
            frameA[i * 4 + 0] = 30; frameA[i * 4 + 1] = 30; frameA[i * 4 + 2] = 30; frameA[i * 4 + 3] = 255;
            frameB[i * 4 + 0] = 30; frameB[i * 4 + 1] = 30; frameB[i * 4 + 2] = 30; frameB[i * 4 + 3] = 255;
        }
        // bloco claro na metade direita (quadrante superior direito inclusos)
        for (int y = 0; y < h / 2; y++)
            for (int x = w / 2; x < w; x++)
            {
                int i = (y * w + x) * 4;
                frameB[i + 0] = 220; frameB[i + 1] = 220; frameB[i + 2] = 220;
            }
        // Variante com bloco mais claro: alternar B/C gera diff no MESMO
        // lugar a cada tick (o fundo não aprende pixels mudados) — assim o
        // barramento recebe vários updates e os envelopes convergem.
        var frameC = (byte[])frameB.Clone();
        for (int y = 0; y < h / 2; y++)
            for (int x = w / 2; x < w; x++)
            {
                int i = (y * w + x) * 4;
                frameC[i + 0] = 250; frameC[i + 1] = 250; frameC[i + 2] = 250;
            }

        var oldSource = t.Settings.Source;
        var oldSmoothing = t.Settings.Smoothing;
        try
        {
            t.Settings.Source = "webcam_motion";
            t.Settings.Smoothing = 0.0;
            t.RetargetCamera(null);

            t.InjectFrameForSmoke(frameA, w, h);
            for (int i = 0; i < 3; i++) t.Update(1.0 / 30.0); // establish prev frame
            // Alterna B/C (bloco 220↔250): cada tick de 15Hz consome um frame
            // e gera diff no mesmo lugar — o barramento (Fase 21) precisa de
            // vários updates para os envelopes de ataque convergirem.
            for (int i = 0; i < 10; i++)
            {
                t.InjectFrameForSmoke(i % 2 == 0 ? frameB : frameC, w, h);
                t.Update(1.0 / 30.0);
                t.Update(1.0 / 30.0);
            }

            var ok = t.Motion > 0.05f
                && t.Presence > 0.05f
                && t.CenterX > 0.55f   // bloco à direita puxa o centroide
                && t.HandRightUp > 0.01f // quadrante superior direito aceso
                && t.BlobCount >= 1;    // núcleo de blobs detecta o bloco
            // Fase 21 — barramento: energia sobe e as zonas direitas (1,2)
            // da grade 3×2 acendem com o bloco injetado.
            var bus = t.Bus;
            var busOk = bus.EnergyE.Value > 0.2f
                && (bus.ZoneE[1].Value + bus.ZoneE[2].Value) > 0.2f
                && bus.AmbientE.Value > 0f;
            ok = ok && busOk;
            _logger?.Info($"[SMOKE] tracking webcam p={t.Presence:F2} m={t.Motion:F2} cx={t.CenterX:F2} hR={t.HandRightUp:F2} b={t.BlobCount} sig e={bus.EnergyE.Value:F2} z=[{string.Join(',', bus.ZoneE.Select(z => z.Value.ToString("F2")))}] status={t.Status}");
            return ok;
        }
        catch (Exception ex)
        {
            _logger?.Error("[SMOKE] tracking webcam failed", ex);
            return false;
        }
        finally
        {
            t.Settings.Source = oldSource;
            t.Settings.Smoothing = oldSmoothing;
        }
    }

    /// <summary>
    /// Smoke do caminho kinect_depth sem hardware: injeta frames BGRA
    /// (rawdepth-like: campo escuro + bloco claro à direita) e confere os
    /// sinais absolutos — presença se mantém com o sujeito PARADO (sem diff),
    /// centroide puxa para o bloco e status = kinect_depth:tracking.
    /// </summary>
    private bool SmokeKinectDepth(Vj_S0le_0.Tracking.TrackingModule t)
    {
        const int w = 160, h = 120;
        var frameA = new byte[w * h * 4];
        var frameB = new byte[w * h * 4];
        for (int i = 0; i < w * h; i++)
        {
            frameA[i * 4 + 0] = 20; frameA[i * 4 + 1] = 20; frameA[i * 4 + 2] = 20; frameA[i * 4 + 3] = 255;
            frameB[i * 4 + 0] = 20; frameB[i * 4 + 1] = 20; frameB[i * 4 + 2] = 20; frameB[i * 4 + 3] = 255;
        }
        for (int y = 0; y < h / 2; y++)
            for (int x = w / 2; x < w; x++)
            {
                int i = (y * w + x) * 4;
                frameB[i + 0] = 240; frameB[i + 1] = 240; frameB[i + 2] = 240;
            }

        var oldSource = t.Settings.Source;
        var oldSmoothing = t.Settings.Smoothing;
        try
        {
            t.Settings.Source = "kinect_depth";
            t.Settings.Smoothing = 0.0;
            t.RetargetCamera(null);

            t.InjectFrameForSmoke(frameA, w, h);
            for (int i = 0; i < 3; i++) { t.InjectFrameForSmoke(frameA, w, h); t.Update(0.1); }
            // sujeito PARADO por vários frames: presença absoluta deve
            // persistir (no webcam_motion o diff tenderia a zero conforme o
            // fundo aprende). Re-injeta a cada tick — o core só processa
            // quando há frame novo.
            for (int i = 0; i < 10; i++) { t.InjectFrameForSmoke(frameB, w, h); t.Update(0.1); }

            var ok = t.Presence > 0.05f
                && t.CenterX > 0.55f
                && t.HandRightUp > 0.01f
                && t.Status == "kinect_depth:tracking";
            _logger?.Info($"[SMOKE] tracking kinect_depth p={t.Presence:F2} m={t.Motion:F2} cx={t.CenterX:F2} hR={t.HandRightUp:F2} status={t.Status}");
            return ok;
        }
        catch (Exception ex)
        {
            _logger?.Error("[SMOKE] tracking kinect_depth failed", ex);
            return false;
        }
        finally
        {
            t.Settings.Source = oldSource;
            t.Settings.Smoothing = oldSmoothing;
        }
    }

    private void PollWebcamSmoke()
    {
        var src = _smokeWebcamSource;
        if (src == null) return;
        try
        {
            // Nothing else consumes the camera during a smoke run, so drain frames
            // here: this is exactly the render-loop path (capture -> consume). The
            // gate is about how long the operator waits, not that frames exist.
            if (src.State == Vj_S0le_0.Media.MediaSourceState.Ready && src.HasNewFrame)
                src.ConsumeFrame();

            if (src.State == Vj_S0le_0.Media.MediaSourceState.Ready && src.Width > 0 && src.Height > 0 && src.HasFrame)
            {
                var (p50, p95, samples) = src is Vj_S0le_0.Media.WebcamMediaSource cam
                    ? cam.GetConsumeLatencyStats()
                    : (0d, 0d, 0);
                _smokeWebcamSamples = samples;
                _smokeWebcamP50 = p50;
                _smokeWebcamP95 = p95;
                if (samples < 20 && DateTimeOffset.UtcNow < _smokeWebcamDeadline)
                    return;

                _smokeWebcamStatus = samples == 0
                    ? $"ok:{src.Width}x{src.Height}:lat=na"
                    : $"ok:{src.Width}x{src.Height}:p50_ms={p50:F1}:p95_ms={p95:F1}:n={samples}"
                         + $":gate={(p95 < 100 ? "pass" : "fail")}";
                // Physical disconnect/reconnect evidence: the operator can unplug
                // the camera mid-run; these counters say whether we survived it.
                if (src is Vj_S0le_0.Media.WebcamMediaSource camStats)
                    _smokeWebcamStatus += $":faults={camStats.FaultCount}:recoveries={camStats.RecoveryCount}" +
                                          $":downtime_s={camStats.DowntimeSeconds:F1}";
                _logger?.Info($"[SMOKE] webcam {_smokeWebcamStatus}");
                // Ask the renderer for a center pixel of the composition; the
                // answer arrives on a later tick (see the framed probe below).
                _render?.RequestFrameProbe();
                _smokeWebcamSource = null;
                return;
            }
            if (src.State == Vj_S0le_0.Media.MediaSourceState.Faulted || src.State == Vj_S0le_0.Media.MediaSourceState.Missing)
            {
                _smokeWebcamStatus = $"unavailable:{src.State}:{src.LastError}";
                _logger?.Warn($"[SMOKE] webcam unavailable {src.State} {src.LastError}");
                _smokeWebcamSource = null;
                return;
            }
            if (DateTimeOffset.UtcNow >= _smokeWebcamDeadline)
            {
                // Distinguish "nothing ever arrived" from "the ok: result was
                // already recorded and this stale timer kept ticking": a timeout
                // must never overwrite a measured success.
                if (_smokeWebcamStatus != null && _smokeWebcamStatus.StartsWith("ok:", StringComparison.Ordinal))
                {
                    _smokeWebcamSource = null;
                    return;
                }
                _smokeWebcamStatus = $"timeout:{src.State}";
                _logger?.Warn($"[SMOKE] webcam timeout state={src.State} err={src.LastError}");
                _smokeWebcamSource = null;
            }
        }
        catch (Exception ex)
        {
            _smokeWebcamStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] webcam smoke failed", ex);
            _smokeWebcamSource = null;
        }
    }

    private void RunMediaSmoke()
    {
        _smokeMediaDone = true;
        if (_media == null)
        {
            _smokeMediaStatus = "no-media-module";
            _logger?.Error("[SMOKE] media: module missing");
            return;
        }
        try
        {
            var baseDir = Path.Combine(AppContext.BaseDirectory, "media");
            Directory.CreateDirectory(baseDir);

            var missing = _media.Resolve(Path.Combine(baseDir, "missing.png"));
            _smokeMediaMissingOk = missing.State == Vj_S0le_0.Media.MediaSourceState.Missing;

            var pngPath = Path.Combine(baseDir, "smoke-test.png");
            CreateSmokePng(pngPath, 64, 64);
            var png = _media.Resolve(pngPath);
            _smokeMediaPngOk = png.State == Vj_S0le_0.Media.MediaSourceState.Ready && png.PixelsBgra != null;

            var jpgPath = Path.Combine(baseDir, "smoke-test.jpg");
            CreateSmokeJpeg(jpgPath, 64, 64);
            var jpg = _media.Resolve(jpgPath);
            _smokeMediaJpgOk = jpg.State == Vj_S0le_0.Media.MediaSourceState.Ready && jpg.PixelsBgra != null;

            // 4K gate: generated here so it never depends on a sample being
            // present on the machine. Catches texture-size limits and the
            // 3840*2160*4 = 31 MB copy path, which 64x64 assets cannot.
            var uhdPath = Path.Combine(baseDir, "smoke-uhd.png");
            try
            {
                CreateSmokePng(uhdPath, 3840, 2160);
                var uhd = _media.Resolve(uhdPath);
                _smokeMediaUhdOk = uhd.State == Vj_S0le_0.Media.MediaSourceState.Ready &&
                                   uhd.PixelsBgra != null && uhd.Width == 3840 && uhd.Height == 2160;
                if (!_smokeMediaUhdOk)
                    _logger?.Warn($"[SMOKE] uhd: state={uhd.State} {uhd.Width}x{uhd.Height} err={uhd.LastError}");
            }
            catch (Exception ex)
            {
                _smokeMediaUhdOk = false;
                _logger?.Warn($"[SMOKE] uhd probe failed: {ex.Message}");
            }

            // Video and WebM need the render loop to pump frames, so check them
            // from the smoke timer instead of blocking the UI thread here.
            var mp4 = _mediaFile ?? FindSmokeVideo();
            _smokeMediaMp4 = mp4 == null ? "no-sample" : "pending";
            _smokeMediaVideo = mp4 == null ? null : _media.Resolve(mp4);

            var webmPath = Path.Combine(baseDir, "sample.webm");
            _smokeMediaWebm = "n/a";
            _smokeMediaWebmSource = null;
            if (File.Exists(webmPath))
            {
                _smokeMediaWebm = "pending";
                _smokeMediaWebmSource = _media.Resolve(webmPath);
            }

            _smokeMediaDeadline = DateTimeOffset.UtcNow.AddSeconds(12);
            PollMediaSmoke();
        }
        catch (Exception ex)
        {
            _smokeMediaStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] media smoke failed", ex);
        }
    }

    private void PollMediaSmoke()
    {
        if (_smokeMediaVideo == null && _smokeMediaWebmSource == null) return;
        try
        {
            if (_smokeMediaVideo != null && _smokeMediaMp4 == "pending")
            {
                _smokeMediaMp4 = EvaluateVideoSource(_smokeMediaVideo);
                if (_smokeMediaMp4 != "pending") _smokeMediaVideo = null;
            }
            if (_smokeMediaWebmSource != null && _smokeMediaWebm == "pending")
            {
                _smokeMediaWebm = EvaluateVideoSource(_smokeMediaWebmSource);
                if (_smokeMediaWebm != "pending") _smokeMediaWebmSource = null;
            }

            if (_smokeMediaMp4 == "pending" || _smokeMediaWebm == "pending")
            {
                if (DateTimeOffset.UtcNow < _smokeMediaDeadline) return;
                if (_smokeMediaMp4 == "pending") _smokeMediaMp4 = "timeout";
                if (_smokeMediaWebm == "pending") _smokeMediaWebm = "timeout";
            }

            var ok = _smokeMediaMissingOk && _smokeMediaPngOk && _smokeMediaJpgOk && _smokeMediaUhdOk &&
                     (_smokeMediaMp4 == "ok" || _smokeMediaMp4 == "no-sample");
            var detail = $"png={_smokeMediaPngOk} jpg={_smokeMediaJpgOk} uhd={_smokeMediaUhdOk} " +
                         $"mp4={_smokeMediaMp4} webm={_smokeMediaWebm} missing={_smokeMediaMissingOk}";
            _smokeMediaStatus = ok ? $"ok {detail}" : $"fail {detail}";
            _logger?.Info($"[SMOKE] media {_smokeMediaStatus}");
        }
        catch (Exception ex)
        {
            _smokeMediaStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] media smoke failed", ex);
            _smokeMediaVideo = null;
            _smokeMediaWebmSource = null;
        }
    }

    private static string EvaluateVideoSource(Vj_S0le_0.Media.IMediaSource src)
    {
        if (src.State == Vj_S0le_0.Media.MediaSourceState.Ready && src.HasFrame) return "ok";
        if (src.State == Vj_S0le_0.Media.MediaSourceState.Faulted || src.State == Vj_S0le_0.Media.MediaSourceState.Missing)
            return src.State.ToString();
        return "pending";
    }

    /// <summary>
    /// Solid red (scene 0) and blue (scene 1) assets: the crossfade probe can
    /// validate the mix by reading the center pixel mid-transition.
    /// </summary>
    private static void EnsureSmokeSceneAssets(out string png, out string jpg)
    {
        var baseDir = Path.Combine(AppContext.BaseDirectory, "media");
        Directory.CreateDirectory(baseDir);
        png = Path.Combine(baseDir, "scene-a.png");
        jpg = Path.Combine(baseDir, "scene-b.jpg");
        CreateSolidPng(png, 320, 180, 0, 0, 255);
        CreateSolidJpeg(jpg, 320, 180, 255, 0, 0);
    }

    private static void CreateSmokePng(string path, int w, int h) => CreateSmokeImage(path, w, h, new System.Windows.Media.Imaging.PngBitmapEncoder());

    private static void CreateSmokeJpeg(string path, int w, int h) => CreateSmokeImage(path, w, h, new System.Windows.Media.Imaging.JpegBitmapEncoder { QualityLevel = 90 });

    private static void CreateSolidPng(string path, int w, int h, byte b, byte g, byte r) =>
        CreateSolidImage(path, w, h, b, g, r, new System.Windows.Media.Imaging.PngBitmapEncoder());

    private static void CreateSolidJpeg(string path, int w, int h, byte b, byte g, byte r) =>
        CreateSolidImage(path, w, h, b, g, r, new System.Windows.Media.Imaging.JpegBitmapEncoder { QualityLevel = 90 });

    private static void CreateSolidImage(string path, int w, int h, byte b, byte g, byte r, System.Windows.Media.Imaging.BitmapEncoder enc)
    {
        var pixels = new byte[w * h * 4];
        for (var i = 0; i < pixels.Length; i += 4)
        {
            pixels[i + 0] = b;
            pixels[i + 1] = g;
            pixels[i + 2] = r;
            pixels[i + 3] = 255;
        }
        var bmp = System.Windows.Media.Imaging.BitmapSource.Create(w, h, 96, 96,
            System.Windows.Media.PixelFormats.Bgra32, null, pixels, w * 4);
        enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
        using var fs = File.Create(path);
        enc.Save(fs);
    }

    private static void CreateSmokeImage(string path, int w, int h, System.Windows.Media.Imaging.BitmapEncoder enc)
    {
        var pixels = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            var i = (y * w + x) * 4;
            pixels[i + 0] = (byte)(x * 4);     // B
            pixels[i + 1] = (byte)(y * 4);     // G
            pixels[i + 2] = 80;                // R
            pixels[i + 3] = 255;               // A
        }
        var bmp = System.Windows.Media.Imaging.BitmapSource.Create(w, h, 96, 96,
            System.Windows.Media.PixelFormats.Bgra32, null, pixels, w * 4);
        enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
        using var fs = File.Create(path);
        enc.Save(fs);
    }

    private async void RunAutosaveSmoke()
    {
        _smokeAutosaveDone = true;
        if (_project == null)
        {
            _smokeAutosaveStatus = "no-project-module";
            _logger?.Error("[SMOKE] autosave: project module missing");
            return;
        }

        try
        {
            var marker = $"autosave_{DateTimeOffset.UtcNow:yyyyMMddHHmmssfff}";
            _project.Current.Metadata["autosave_marker"] = marker;
            _project.MarkDirty("smoke-autosave");
            var deadline = DateTimeOffset.UtcNow.AddSeconds(45);
            while (DateTimeOffset.UtcNow < deadline)
            {
                await Task.Delay(250).ConfigureAwait(false);
                _project.Update(0);
                var onDisk = File.ReadAllText(_project.ProjectPath);
                if (onDisk.Contains(marker, StringComparison.Ordinal))
                {
                    _smokeAutosaveStatus = "ok";
                    _logger?.Info($"[SMOKE] autosave ok marker={marker}");
                    return;
                }
            }
            _smokeAutosaveStatus = "timeout";
            _logger?.Error($"[SMOKE] autosave timeout marker={marker}");
        }
        catch (Exception ex)
        {
            _smokeAutosaveStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] autosave failed", ex);
        }
    }

    private void SampleResourceUsage()
    {
        try
        {
            using var proc = System.Diagnostics.Process.GetCurrentProcess();
            proc.Refresh();
            var handles = proc.HandleCount;
            var threads = proc.Threads.Count;
            _resourceSamples++;
            if (_handleFirst < 0) _handleFirst = handles;
            if (_threadFirst < 0) _threadFirst = threads;
            _handleLast = handles;
            _threadLast = threads;
            if (handles < _handleMin) _handleMin = handles;
            if (handles > _handleMax) _handleMax = handles;
            if (threads < _threadMin) _threadMin = threads;
            if (threads > _threadMax) _threadMax = threads;
        }
        catch
        {
            // resource sampling is diagnostic only; never fail the render loop
        }
    }

    private void LogSmokeSummary()
    {
        if (_smokeSummaryLogged) return;
        _smokeSummaryLogged = true;
        var elapsed = (DateTimeOffset.Now - _startedAt).TotalSeconds;
        var avg = _fpsSamples > 0 ? _fpsSum / _fpsSamples : 0;
        var min = _fpsSamples > 0 ? _fpsMin : 0;
        var max = _fpsSamples > 0 ? _fpsMax : 0;
        var renderMsAvg = _renderMsCount > 0 ? _renderMsSum / _renderMsCount : 0;
        var renderMsMax = _renderMsCount > 0 ? _renderMsMax : 0;
        if (_smokeLatency && _render != null)
        {
            var (p50, p95, samples) = _render.GetLatencyStats();
            _smokeLatencyStatus = samples > 0 ? $"p50_ms={p50:F2}:p95_ms={p95:F2}:samples={samples}" : "no-samples";
            _logger?.Info($"[SMOKE] gpu pipeline latency {_smokeLatencyStatus} (submit->glFinish, excludes present/scanout)");
        }
        _logger?.Info($"[SMOKE] resources samples={_resourceSamples} handles first={_handleFirst} last={_handleLast} min={_handleMin} max={_handleMax} delta={_handleLast - _handleFirst} threads first={_threadFirst} last={_threadLast} min={_threadMin} max={_threadMax}");
        _logger?.Info($"[SMOKE-SUMMARY] elapsed_s={elapsed:F1} frames={_frameCount} fps_avg={avg:F2} fps_min={min:F2} fps_max={max:F2} render_ms_avg={renderMsAvg:F2} render_ms_max={renderMsMax:F2} samples={_fpsSamples} handles={_handleLast}:{_handleFirst}:{_handleLast - _handleFirst} threads={_threadLast}:{_threadFirst} render_health={_render?.Health} project_health={_project?.Health} project_roundtrip={_smokeProjectStatus ?? "na"} record={_smokeRecordStatus ?? "na"} autosave={_smokeAutosaveStatus ?? "na"} media={_smokeMediaStatus ?? "na"} webcam={_smokeWebcamStatus ?? "na"} video={_smokeVideoStatus ?? "na"} output={_smokeOutputStatus ?? "na"} latency={_smokeLatencyStatus ?? "na"} scenes={_smokeScenesStatus ?? "na"} mapping={_smokeMappingStatus ?? "na"} midi={_smokeMidiStatus ?? "na"} audio={_smokeAudioStatus ?? "na"} shader={_smokeShaderStatus ?? "na"} generative={_smokeGenerativeStatus ?? "na"} cinema={_smokeCinemaStatus ?? "na"} videoart={_smokeVideoArtStatus ?? "na"} wall={_smokeWallStatus ?? "na"} piano={_smokePianoStatus ?? "na"} tracking={_smokeTrackingStatus ?? "na"} gl={_render?.GlVersion}");
    }

    private void SmokeTimer_Tick(object? sender, EventArgs e)
    {
        if (!_initialized) return;
        var elapsed = (int)(DateTimeOffset.Now - _startedAt).TotalSeconds;

        TickCliRecord();

        if (!_failureSimulated && _simulateFailureAt >= 0 && elapsed >= _simulateFailureAt)
        {
            _failureSimulated = true;
            if (_render != null) _render.SimulateFailure = true;
            _logger?.Warn($"[SMOKE] simulated failure triggered at {elapsed}s");
        }

        // Freeze real da UI thread (Fase 15 — stress do watchdog): bloqueia
        // o dispatcher como o decode de MP3 gigante fez no soak — heartbeat
        // e frames param, e o watchdog externo deve detectar stall e matar.
        if (_freezeAtSeconds > 0 && !_freezeDone && elapsed >= _freezeAtSeconds)
        {
            _freezeDone = true;
            _logger?.Error($"[SMOKE] FREEZE simulado aos {elapsed}s — UI thread bloqueada de proposito");
            while (true) System.Threading.Thread.Sleep(60000);
        }

        // Record first when both smokes are on: the project roundtrip restores
        // the operator document, and the recording should capture the visible
        // media, not the smoke's temporary blank state.
        if (_smokeRecord && !_smokeRecordDone) TickRecordSmoke(elapsed);

        if (_smokeProjectRoundtrip && !_smokeProjectRoundtripDone && elapsed >= 2
            && (!_smokeRecord || _smokeRecordDone))
        {
            RunProjectSmokeRoundtrip();
        }

        if (_smokeAutosave && !_smokeAutosaveDone && elapsed >= 2)
        {
            RunAutosaveSmoke();
        }

        if (_smokeMedia && !_smokeMediaDone && elapsed >= 2)
        {
            RunMediaSmoke();
        }

        if (StageWebcamOnLaunch && !_smokeWebcam && !_webcamStaged && elapsed >= 2)
        {
            _webcamStaged = true;
            StageWebcamIntoScene();
        }

        if (!string.IsNullOrWhiteSpace(_startupKinectMode) && _project != null && _scenes != null)
        {
            var mode = _startupKinectMode!;
            _startupKinectMode = null;
            AddKinectLayer(mode);
        }

        if (_smokeWebcam && !_smokeWebcamDone && elapsed >= 2)
        {
            RunWebcamSmoke();
        }

        if (_smokeKinect && !_smokeKinectDone && elapsed >= 3)
        {
            RunKinectSmoke();
        }

        if (_smokeTracking && !_smokeTrackingDone && elapsed >= 2)
        {
            RunTrackingSmoke();
        }

        if (_smokeKinectSource && !_smokeKinectSourceDone && elapsed >= 2)
        {
            _smokeKinectSourceDone = true;
            try
            {
                AddKinectLayer("test");
                _smokeKinectStatus = "kinect-source=test";
                _logger?.Info("[SMOKE] kinect-source synthetic layer added");
            }
            catch (Exception ex)
            {
                _smokeKinectStatus = "kinect-source-error:" + ex.Message;
                _logger?.Warn("[SMOKE] kinect-source failed: " + ex.Message);
            }
        }

        // Second phase: the camera opened and is staged on a layer, now check the
        // image really lands on screen before restoring the scene.
        if (_smokeWebcamStageShow && elapsed >= 5)
        {
            // Two reads ~1s apart. A still image cannot move: only a live
            // camera produces a different block on the second read. This is the
            // difference between "something drew" and "the camera is on screen".
            if (_smokeWebcamProbeOne == null)
            {
                _render?.RequestFrameProbe();
                _smokeWebcamProbeOne = _render?.LastFrameProbe;
                if (_smokeWebcamProbeOne != null)
                    _logger?.Info($"[SMOKE] webcam probe #1 {_smokeWebcamProbeOne}");
            }
            else if (elapsed >= 6.5)
            {
                _render?.RequestFrameProbe();
                var two = _render?.LastFrameProbe;
                if (two != null && !ReferenceEquals(two, _smokeWebcamProbeOne))
                {
                    _smokeWebcamPixelProbe = $"probe1=[{_smokeWebcamProbeOne}] probe2=[{two}]";
                    var changed = _smokeWebcamProbeOne != two;
                    // A real camera scene is never 100% lit: clothes, shadow and
                    // background leave part of a 16x16 block dark. Requiring
                    // "nonblack=100" reported a working feed as black. What
                    // separates "image on screen" from "nothing drew" is a
                    // measurable amount of light that also changes between reads.
                    var sawImage = ParseNonBlack(_smokeWebcamProbeOne) >= 0.15;
                    _smokeWebcamStatus = $"{_smokeWebcamStatus}:img={(changed ? "live" : "static")}:probe1=[{_smokeWebcamProbeOne}]:probe2=[{two}]";
                    _logger?.Info($"[SMOKE] webcam framebuffer {_smokeWebcamStatus.Split(":img=").Last()}");
                    if (!changed)
                        _logger?.Warn("[SMOKE] webcam output did not change between reads: not a live image");
                    if (!sawImage)
                        _logger?.Warn("[SMOKE] webcam center block is black: image did not reach the output");
                    _smokeWebcamStageShow = false;
                    RestoreWebcamScene();
                }
            }
        }

        if (_smokeVideo && !_smokeVideoDone && elapsed >= 2)
        {
            RunVideoSmoke();
        }

        if (_smokeOutput && !_smokeOutputDone && elapsed >= 2)
        {
            RunOutputSmoke();
        }

        if (_smokeScenes && !_smokeScenesDone && elapsed >= 3)
        {
            RunSceneSmoke();
        }
        PollSceneSmoke();

        if (_smokeMapping && !_smokeMappingDone && _mappingSmokeStage == 0 && elapsed >= 3)
        {
            RunMappingSmoke();
        }
        PollMappingSmoke();

        if (_smokeMidi && !_smokeMidiDone && _midiSmokeStage == 0 && elapsed >= 3)
        {
            RunMidiSmoke();
        }
        PollMidiSmoke();

        if (_smokePiano && !_smokePianoDone && elapsed >= 3)
        {
            RunPianoSmoke();
        }

        if (_smokeAudio && !_smokeAudioDone && elapsed >= 3)
        {
            RunAudioSmoke();
        }

        if (_smokeShader && !_smokeShaderDone)
        {
            if (_shaderSmokeStage == 0 && elapsed >= 3) RunShaderSmoke();
            else PollShaderSmoke();
        }

        if (_smokeGenerative && !_smokeGenerativeDone)
        {
            PollGenerativeSmoke(elapsed);
        }

        if (_smokeCinema && !_smokeCinemaDone)
        {
            PollCinemaSmoke(elapsed);
        }

        if (_smokeVideoArt && !_smokeVideoArtDone)
        {
            PollVideoArtSmoke(elapsed);
        }

        if (_smokeWall && !_smokeWallDone)
        {
            PollWallSmoke(elapsed);
        }

        // Long-run soak: keep cycling scenes so transitions stay under load.
        if (_soakSwitchSeconds > 0 && _scenes != null && elapsed >= _nextSoakSwitch)
        {
            _nextSoakSwitch = elapsed + _soakSwitchSeconds;
            var count = _project?.Current.Scenes.Count ?? 0;
            if (count > 1)
            {
                var target = (_scenes.ActiveSceneIndex + 1) % count;
                _logger?.Info($"[SMOKE] soak switch -> {target} at {elapsed}s");
                _scenes.SwitchTo(target);
            }
        }

        // Finish deferred media smoke checks without blocking the render loop.
        PollVideoSmoke();
        PollWebcamSmoke();
        PollMediaSmoke();

        if (_smokeSeconds > 0 && elapsed >= _smokeSeconds)
        {
            _logger?.Info($"[SMOKE] reached {elapsed}s; finishing smoke run");
            LogSmokeSummary();
            _smokeTimer.Stop();
            if (_smokeExit)
            {
                Close();
            }
        }
    }

    /// <summary>
    /// Phase 2 gate: "create -> save -> close -> open = identical state".
    /// Two paths, both compared by state fingerprint:
    /// 1) deep: every persisted section is mutated, saved and reopened by a
    ///    brand-new store (the same thing a new process reading the file does);
    /// 2) UI: the real slider handler dirties the project, then the Salvar and
    ///    Abrir button handlers save/reopen it.
    /// The original document is restored (and saved) at the end.
    /// </summary>
    private void RunProjectSmokeRoundtrip()
    {
        _smokeProjectRoundtripDone = true;
        if (_project == null)
        {
            _smokeProjectStatus = "no-project-module";
            _logger?.Error("[SMOKE] project roundtrip: project module missing");
            return;
        }

        ProjectDocument? original = null;
        var threads0 = System.Diagnostics.Process.GetCurrentProcess().Threads.Count;
        try
        {
            original = _project.Current.Clone();
            var stamp = DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss");
            var doc = _project.Current;

            // 1 settings + 2 scenes/layers
            doc.Name = $"Smoke_{stamp}";
            var scene = new SceneData { Name = $"Smoke scene {stamp}" };
            scene.Layers.Add(new LayerData
            {
                Name = "smoke-fg",
                MediaUri = "smoke-fg.png",
                Opacity = 0.42,
                Loop = "pingpong",
                InPoint = 0.5,
                OutPoint = 2.5,
                Speed = 1.5
            });
            scene.Layers.Add(new LayerData { Name = "smoke-bg", MediaUri = "smoke-bg.png", Opacity = 0.75, Visible = false });
            doc.Scenes.Add(scene);
            doc.Settings.ActiveScene = doc.Scenes.Count - 1;

            // 3 presets
            var preset = new PresetData { Name = $"Smoke preset {stamp}", SceneId = scene.Id };
            preset.Layers.Add(new PresetLayerData { LayerId = scene.Layers[0].Id, Opacity = 0.33, Visible = true });
            doc.Presets.Add(preset);

            // 4 surfaces
            doc.Surfaces.Add(new SurfaceData
            {
                Name = "smoke-surface",
                MediaUri = "smoke-surface.png",
                Opacity = 0.9,
                Corners = SurfaceCorner.Inset(0.1, 0.2, 0.9, 0.8),
                MaskMode = "feather",
                MaskFeather = 0.11
            });

            // 5 midi
            doc.Midi.InputDevice = "smoke-midi-in";
            doc.Midi.Mappings.Add(new MidiMappingData { Control = "cc", Number = 77, Channel = 3, Action = "layer.opacity", Target = "0" });

            // 6 piano
            doc.Piano.Enabled = true;
            doc.Piano.GridX = 5;
            doc.Piano.RootNote = 48;
            doc.Piano.Decay = 0.3;

            // 7 audio
            doc.Audio.Enabled = true;
            doc.Audio.InputDevice = "smoke-audio";
            doc.Audio.Gain = 1.7;
            doc.Audio.FftSize = 1024;

            // 8 shader
            doc.Shader.Enabled = true;
            doc.Shader.File = "smoke.frag";
            doc.Shader.Alpha = 0.6;

            // 9 generative
            doc.Generative.Enabled = true;
            doc.Generative.Mode = "feedback";
            doc.Generative.Speed = 2.5;
            doc.Generative.Seed = 4242;

            // 10 cinema
            doc.Cinema.Enabled = true;
            doc.Cinema.Position = 12.5;
            doc.Cinema.Bpm = 128;
            doc.Cinema.Cues.Add(new CinemaCueData { Time = 2, Action = "layer.opacity", Target = "0", Value = 0.25, Lead = 0.1 });

            // 11 wall
            doc.Wall.Screens = new System.Collections.Generic.List<int> { 0, 1 };
            doc.Wall.Scenes = new System.Collections.Generic.List<int> { 1, 0 };
            doc.Wall.ConsoleScreen = 0;

            // 12 output transform
            doc.OutputTransform.Scale = 0.87;
            doc.OutputTransform.OffsetX = 0.11;
            doc.OutputTransform.OffsetY = -0.07;

            // 13 advanced output
            doc.AdvancedOutput.Enabled = true;
            doc.AdvancedOutput.EditorMode = "input";
            doc.AdvancedOutput.TestCard = true;
            var screen = new AdvancedScreenData { Name = "smoke-out", Width = 1280, Height = 720 };
            screen.Slices.Add(new AdvancedSliceData
            {
                Name = "smoke-slice",
                Opacity = 0.66,
                SourceSurfaceId = "smoke-surface",
                InputRect = new AdvancedRect { X = 0.1, Y = 0.2, Width = 0.6, Height = 0.5 }
            });
            doc.AdvancedOutput.Screens.Add(screen);

            // 14 media bank + 15 metadata
            doc.MediaBank.Add(new MediaBankEntry { Uri = "smoke-bank.png", Name = "smoke-bank" });
            doc.Metadata["smoke_roundtrip"] = stamp;

            // Deep path: save, reopen with a fresh store (new process equivalent), compare.
            var deep = _project.VerifyRoundTrip("smoke-roundtrip-deep");
            _logger?.Info($"[SMOKE] project roundtrip deep={(deep.Ok ? "ok" : "mismatch")} expected={deep.ExpectedFingerprint} actual={deep.ActualFingerprint} sections=15 path={deep.Path}");
            _logger?.Debug($"[SMOKE] threads after deep: {threads0} -> {System.Diagnostics.Process.GetCurrentProcess().Threads.Count}");

            // UI path: the same handlers a person triggers with the mouse.
            OutScaleSlider_ValueChanged(OutScaleSlider, new RoutedPropertyChangedEventArgs<double>(0.87, 0.93));
            var uiBefore = _project.Current.Fingerprint();
            SaveProjectBtn_Click(this, new RoutedEventArgs());
            ReopenProjectBtn_Click(this, new RoutedEventArgs());
            var uiAfter = _project.Current.Fingerprint();
            var uiOk = string.Equals(uiBefore, uiAfter, StringComparison.Ordinal);
            _logger?.Info($"[SMOKE] project roundtrip ui={(uiOk ? "ok" : "mismatch")} before={uiBefore} after={uiAfter} (slider->Salvar->Abrir)");
            _logger?.Debug($"[SMOKE] threads after ui: {threads0} -> {System.Diagnostics.Process.GetCurrentProcess().Threads.Count}");

            // Restore the document the user had before the smoke.
            _project.Replace(original, "smoke-roundtrip-restore");
            _project.SaveNow("smoke-roundtrip-restore");
            var reopened = new ProjectStore(_logger!).Load(_project.ProjectPath);
            var restoreOk = reopened.StateEquals(original);
            _logger?.Info($"[SMOKE] project roundtrip restore={(restoreOk ? "ok" : "mismatch")} fp={reopened.Fingerprint()}");
            _logger?.Debug($"[SMOKE] threads after restore: {threads0} -> {System.Diagnostics.Process.GetCurrentProcess().Threads.Count}");

            var ok = deep.Ok && uiOk && restoreOk;
            _smokeProjectStatus = ok
                ? $"ok:fp={reopened.Fingerprint()}:sections=15:ui=ok"
                : $"mismatch:deep={deep.ExpectedFingerprint}/{deep.ActualFingerprint}:ui={uiBefore}/{uiAfter}:restore={restoreOk}";
            _logger?.Info($"[SMOKE] project roundtrip {_smokeProjectStatus} path={_project.ProjectPath}");
        }
        catch (Exception ex)
        {
            _smokeProjectStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] project roundtrip failed", ex);
            if (original != null)
            {
                try
                {
                    _project.Replace(original, "smoke-roundtrip-restore-error");
                    _project.SaveNow("smoke-roundtrip-restore-error");
                }
                catch (Exception restoreEx)
                {
                    _logger?.Error("[SMOKE] project roundtrip restore failed", restoreEx);
                }
            }
        }
    }


    private void RunVideoSmoke()
    {
        _smokeVideoDone = true;
        if (_media == null) { _smokeVideoStatus = "no-media-module"; return; }
        try
        {
            var video = _mediaFile ?? FindSmokeVideo();
            if (video == null)
            {
                _smokeVideoStatus = "no-sample";
                _logger?.Warn("[SMOKE] video: no local mp4/webm sample found");
                return;
            }
            // Never block the UI thread: the render loop feeds Media Foundation.
            _smokeVideoSource = _media.Resolve(video);
            _smokeVideoDeadline = DateTimeOffset.UtcNow.AddSeconds(12);
            PollVideoSmoke();
        }
        catch (Exception ex)
        {
            _smokeVideoStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] video smoke failed", ex);
        }
    }

    private void PollVideoSmoke()
    {
        var src = _smokeVideoSource;
        if (src == null) return;
        try
        {
            if (src.State == Vj_S0le_0.Media.MediaSourceState.Ready && src.HasFrame)
            {
                var backend = src.GetType().Name;
                _smokeVideoStatus = $"ok:{src.Width}x{src.Height}:{backend}";
                _logger?.Info($"[SMOKE] video ok {src.Width}x{src.Height} backend={backend} uri={src.Uri}");
                _smokeVideoSource = null;
                return;
            }
            if (src.State == Vj_S0le_0.Media.MediaSourceState.Faulted || src.State == Vj_S0le_0.Media.MediaSourceState.Missing)
            {
                _smokeVideoStatus = $"unavailable:{src.State}:{src.LastError}";
                _logger?.Warn($"[SMOKE] video unavailable {src.State} {src.LastError}");
                _smokeVideoSource = null;
                return;
            }
            if (DateTimeOffset.UtcNow >= _smokeVideoDeadline)
            {
                _smokeVideoStatus = $"timeout:{src.State}:{src.LastError}";
                _logger?.Warn($"[SMOKE] video timeout state={src.State} err={src.LastError}");
                _smokeVideoSource = null;
            }
        }
        catch (Exception ex)
        {
            _smokeVideoStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] video smoke failed", ex);
            _smokeVideoSource = null;
        }
    }

}
