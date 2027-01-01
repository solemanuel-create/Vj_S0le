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
/// SMOKES — cinema (LTC/MTC/clock), video art e Video Wall.
/// </summary>
public partial class MainWindow
{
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

}
