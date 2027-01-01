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
/// <summary>
/// SMOKES — áudio/MIDI/piano (--smoke-audio, --smoke-midi, --smoke-piano).
/// </summary>
public partial class MainWindow
{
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

}
