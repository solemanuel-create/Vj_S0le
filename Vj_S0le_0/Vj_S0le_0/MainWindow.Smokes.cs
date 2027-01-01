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

}
