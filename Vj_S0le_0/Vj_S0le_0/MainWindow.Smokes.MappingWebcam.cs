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
/// SMOKES — mapping (superfícies/contexto/FPS) e webcam (HD User Facing e afins).
/// </summary>
public partial class MainWindow
{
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

}
