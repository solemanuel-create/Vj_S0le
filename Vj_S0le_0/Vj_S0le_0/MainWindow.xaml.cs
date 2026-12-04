using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using OpenTK.Windowing.Common;
using OpenTK.Wpf;
using SharpGL.WPF;
using Vj_S0le_0.Core;
using Vj_S0le_0.Media;
using Vj_S0le_0.Project;
using Vj_S0le_0.Render;

namespace Vj_S0le_0;

public partial class MainWindow : Window
{
    private FileLogger? _logger;
    private ModuleManager? _modules;
    private IRenderModule? _render;
    private ProjectModule? _project;
    private MediaModule? _media;
    private readonly FrameTimer _timer = new(1.0);
    private readonly DispatcherTimer _smokeTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly DispatcherTimer _renderTimer = new(DispatcherPriority.Render)
    {
        Interval = TimeSpan.FromMilliseconds(1)
    };
    private bool _initialized;
    private bool _renderLoopActive;
    private bool _useOpenTk;
    private long _previousRenderingTimestamp;
    private long _lastFrameStartTimestamp;
    private double _renderPhase;
    private long _frameCount;
    private double _lastFpsLog;
    private DateTimeOffset _startedAt;
    private long _renderTimerTickCount;
    private long _renderCallbackCount;
    private long _renderCallDurationTicks;
    private long _maxRenderCallDurationTicks;
    private long _renderCallCount;
    private long _drawCallbackDurationTicks;
    private long _maxDrawCallbackDurationTicks;
    private long _drawCallbackCount;
    private int _smokeSeconds;
    private int _smokeWidth;
    private int _smokeHeight;
    private int _smokeLeft;
    private int _smokeTop;
    private bool _smokePositionSet;
    private int _simulateFailureAt = -1;
    private bool _smokeExit;
    private bool _failureSimulated;
    private double _fpsMin = double.MaxValue;
    private double _fpsMax = double.MinValue;
    private double _fpsSum;
    private int _fpsSamples;
    private readonly List<double> _frameIntervalsMs = new();
    private bool _smokeSummaryLogged;
    private bool _smokeProjectRoundtrip;
    private bool _smokeProjectRoundtripDone;
    private bool _smokeAutosave;
    private bool _smokeAutosaveDone;
    private bool _smokeMedia;
    private bool _smokeMediaDone;
    private bool _smokeWebcam;
    private bool _smokeWebcamDone;
    private string _smokeWebcamDevice = "default";
    private bool _smokeVideo;
    private bool _smokeVideoDone;
    private string? _smokeProjectStatus;
    private string? _smokeAutosaveStatus;
    private string? _smokeMediaStatus;
    private string? _smokeWebcamStatus;
    private string? _smokeVideoStatus;

    public MainWindow()
    {
        InitializeComponent();
        ParseArgs(App.StartupArgs);
        if (_smokeWidth > 0 && _smokeHeight > 0)
        {
            Width = _smokeWidth;
            Height = _smokeHeight;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = _smokePositionSet
                ? WindowStartupLocation.Manual
                : WindowStartupLocation.CenterScreen;
            if (_smokePositionSet)
            {
                Left = _smokeLeft;
                Top = _smokeTop;
            }
        }
        GlControl.Visibility = _useOpenTk ? Visibility.Collapsed : Visibility.Visible;
        OpenTkControl.Visibility = _useOpenTk ? Visibility.Visible : Visibility.Collapsed;
        if (_useOpenTk)
        {
            OpenTkControl.Start(new GLWpfControlSettings
            {
                MajorVersion = 4,
                MinorVersion = 5,
                Profile = ContextProfile.Compatability
            });
        }
    }

    private void ParseArgs(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            var a = args[i];
            if (a.Equals("--renderer", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                _useOpenTk = args[++i].Equals("glwpf", StringComparison.OrdinalIgnoreCase);
            else if (a.StartsWith("--renderer=", StringComparison.OrdinalIgnoreCase))
                _useOpenTk = a.Split('=', 2)[1].Equals("glwpf", StringComparison.OrdinalIgnoreCase);
            else if (a.Equals("--smoke-size", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                TryParseSmokeSize(args[++i]);
            else if (a.StartsWith("--smoke-size=", StringComparison.OrdinalIgnoreCase))
                TryParseSmokeSize(a.Split('=', 2)[1]);
            else if (a.Equals("--smoke-position", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                TryParseSmokePosition(args[++i]);
            else if (a.StartsWith("--smoke-position=", StringComparison.OrdinalIgnoreCase))
                TryParseSmokePosition(a.Split('=', 2)[1]);
            else if (a.Equals("--smoke-seconds", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                int.TryParse(args[++i], NumberStyles.Integer, CultureInfo.InvariantCulture, out _smokeSeconds);
            else if (a.StartsWith("--smoke-seconds=", StringComparison.OrdinalIgnoreCase))
                int.TryParse(a.Split('=', 2)[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out _smokeSeconds);
            else if (a.Equals("--simulate-failure-at", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                int.TryParse(args[++i], NumberStyles.Integer, CultureInfo.InvariantCulture, out _simulateFailureAt);
            else if (a.StartsWith("--simulate-failure-at=", StringComparison.OrdinalIgnoreCase))
                int.TryParse(a.Split('=', 2)[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out _simulateFailureAt);
            else if (a.Equals("--smoke-exit", StringComparison.OrdinalIgnoreCase))
                _smokeExit = true;
            else if (a.Equals("--smoke-project-roundtrip", StringComparison.OrdinalIgnoreCase))
                _smokeProjectRoundtrip = true;
            else if (a.Equals("--smoke-autosave", StringComparison.OrdinalIgnoreCase))
                _smokeAutosave = true;
            else if (a.Equals("--smoke-media", StringComparison.OrdinalIgnoreCase))
                _smokeMedia = true;
            else if (a.Equals("--smoke-webcam-device", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                _smokeWebcam = true;
                _smokeWebcamDevice = args[++i];
            }
            else if (a.StartsWith("--smoke-webcam-device=", StringComparison.OrdinalIgnoreCase))
            {
                _smokeWebcam = true;
                _smokeWebcamDevice = a.Split('=', 2)[1];
            }
            else if (a.Equals("--smoke-webcam", StringComparison.OrdinalIgnoreCase))
                _smokeWebcam = true;
            else if (a.Equals("--smoke-video", StringComparison.OrdinalIgnoreCase))
                _smokeVideo = true;
            else if (a.Equals("--no-dialog", StringComparison.OrdinalIgnoreCase))
            { /* handled in App */ }
        }
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        var logDir = Path.Combine(AppContext.BaseDirectory, "logs");
        _logger = new FileLogger(logDir);
        _startedAt = DateTimeOffset.Now;
        _logger.Info("=== Vj_S0le_0 Phase 3 startup ===");
        _logger.Info($"OS: {Environment.OSVersion}");
        _logger.Info($".NET: {Environment.Version}");
        _logger.Info($"Args: {string.Join(' ', App.StartupArgs)}");
        _logger.Info($"RendererBackend={(_useOpenTk ? "OpenTK.GLWpfControl" : "SharpGL.WPF")}");
        _logger.Info($"SmokeSeconds={_smokeSeconds} SimulateFailureAt={_simulateFailureAt} SmokeExit={_smokeExit} ProjectRoundtrip={_smokeProjectRoundtrip} Autosave={_smokeAutosave}");

        _modules = new ModuleManager(_logger);
        _project = new ProjectModule(_logger);
        _media = new MediaModule(_logger);
        _render = _useOpenTk
            ? new OpenTkRenderModule(OpenTkControl, _logger)
            : new RenderModule(GlControl, _logger);
        _render.SetMediaModule(_media);
        _modules.Add(_project);
        _modules.Add(_media);
        _modules.Add(_render);

        _smokeTimer.Tick += SmokeTimer_Tick;
        _smokeTimer.Start();

        if (!_useOpenTk)
            TryInitialize();
    }

    private void SmokeTimer_Tick(object? sender, EventArgs e)
    {
        if (!_initialized) return;
        var elapsed = (int)(DateTimeOffset.Now - _startedAt).TotalSeconds;

        if (!_failureSimulated && _simulateFailureAt >= 0 && elapsed >= _simulateFailureAt)
        {
            _failureSimulated = true;
            if (_render != null) _render.SimulateFailure = true;
            _logger?.Warn($"[SMOKE] simulated failure triggered at {elapsed}s");
        }

        if (_smokeProjectRoundtrip && !_smokeProjectRoundtripDone && elapsed >= 2)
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

        if (_smokeWebcam && !_smokeWebcamDone && elapsed >= 2)
        {
            RunWebcamSmoke();
        }

        if (_smokeVideo && !_smokeVideoDone && elapsed >= 2)
        {
            RunVideoSmoke();
        }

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

    private void RunProjectSmokeRoundtrip()
    {
        _smokeProjectRoundtripDone = true;
        if (_project == null)
        {
            _smokeProjectStatus = "no-project-module";
            _logger?.Error("[SMOKE] project roundtrip: project module missing");
            return;
        }

        try
        {
            var name = $"Smoke_{DateTimeOffset.UtcNow:yyyyMMddHHmmss}";
            _project.Current.Name = name;
            _project.MarkDirty("smoke-roundtrip");
            _project.SaveNow("smoke-roundtrip");
            _project.Reload();
            var ok = string.Equals(_project.Current.Name, name, StringComparison.Ordinal);
            _smokeProjectStatus = ok ? "ok" : "mismatch";
            _logger?.Info($"[SMOKE] project roundtrip {(_smokeProjectStatus)} path={_project.ProjectPath} name={_project.Current.Name}");
        }
        catch (Exception ex)
        {
            _smokeProjectStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] project roundtrip failed", ex);
        }
    }


    private void RunVideoSmoke()
    {
        _smokeVideoDone = true;
        if (_media == null) { _smokeVideoStatus = "no-media-module"; return; }
        try
        {
            var video = FindSmokeVideo();
            if (video == null)
            {
                _smokeVideoStatus = "no-sample";
                _logger?.Warn("[SMOKE] video: no local mp4/webm sample found");
                return;
            }
            var src = _media.Resolve(video);
            var deadline = DateTimeOffset.UtcNow.AddSeconds(12);
            while (DateTimeOffset.UtcNow < deadline)
            {
                Dispatcher.Invoke(() => { }, DispatcherPriority.Background);
                System.Threading.Thread.Sleep(250);
                if (src.State == Vj_S0le_0.Media.MediaSourceState.Ready && src.PixelsBgra != null)
                {
                    _smokeVideoStatus = $"ok:{src.Width}x{src.Height}";
                    _logger?.Info($"[SMOKE] video ok {src.Width}x{src.Height} uri={src.Uri}");
                    return;
                }
                if (src.State == Vj_S0le_0.Media.MediaSourceState.Faulted || src.State == Vj_S0le_0.Media.MediaSourceState.Missing)
                {
                    _smokeVideoStatus = $"unavailable:{src.State}:{src.LastError}";
                    _logger?.Warn($"[SMOKE] video unavailable {src.State} {src.LastError}");
                    return;
                }
            }
            _smokeVideoStatus = $"timeout:{src.State}:{src.LastError}";
            _logger?.Warn($"[SMOKE] video timeout state={src.State} err={src.LastError}");
        }
        catch (Exception ex)
        {
            _smokeVideoStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] video smoke failed", ex);
        }
    }

    private static string? FindSmokeVideo()
    {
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

    private async void RunWebcamSmoke()
    {
        _smokeWebcamDone = true;
        if (_media == null)
        {
            _smokeWebcamStatus = "no-media-module";
            return;
        }
        try
        {
            var src = _media.Resolve($"webcam:{_smokeWebcamDevice}");
            _media.SetPrimary(src.Uri);
            var firstFrameTimer = Stopwatch.StartNew();
            var deadline = DateTimeOffset.UtcNow.AddSeconds(10);
            while (DateTimeOffset.UtcNow < deadline)
            {
                if (src.State == Vj_S0le_0.Media.MediaSourceState.Ready && src.Width > 0 && src.Height > 0 && src.PixelsBgra != null)
                {
                    _smokeWebcamStatus = $"ok:{src.Width}x{src.Height}:first-frame-ms={firstFrameTimer.Elapsed.TotalMilliseconds:F0}";
                    _logger?.Info($"[SMOKE] webcam device={_smokeWebcamDevice} {_smokeWebcamStatus}");
                    return;
                }
                if (src.State == Vj_S0le_0.Media.MediaSourceState.Faulted || src.State == Vj_S0le_0.Media.MediaSourceState.Missing)
                {
                    _smokeWebcamStatus = $"unavailable:{src.State}:{src.LastError}";
                    _logger?.Warn($"[SMOKE] webcam device={_smokeWebcamDevice} unavailable {src.State} {src.LastError}");
                    return;
                }
                await System.Threading.Tasks.Task.Delay(50);
            }
            _smokeWebcamStatus = $"timeout:{src.State}";
            _logger?.Warn($"[SMOKE] webcam device={_smokeWebcamDevice} timeout state={src.State} err={src.LastError}");
        }
        catch (Exception ex)
        {
            _smokeWebcamStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] webcam smoke failed", ex);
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
            var okMissing = missing.State == Vj_S0le_0.Media.MediaSourceState.Missing;

            var pngPath = Path.Combine(baseDir, "smoke-test.png");
            CreateSmokePng(pngPath, 64, 64);
            var png = _media.Resolve(pngPath);
            var okPng = png.State == Vj_S0le_0.Media.MediaSourceState.Ready && png.PixelsBgra != null;

            var jpgPath = Path.Combine(baseDir, "smoke-test.jpg");
            CreateSmokeJpeg(jpgPath, 64, 64);
            var jpg = _media.Resolve(jpgPath);
            var okJpg = jpg.State == Vj_S0le_0.Media.MediaSourceState.Ready && jpg.PixelsBgra != null;

            var mp4 = FindSmokeVideo();
            var okMp4 = "no-sample";
            if (mp4 != null)
            {
                var v = _media.Resolve(mp4);
                var deadline = DateTimeOffset.UtcNow.AddSeconds(12);
                while (DateTimeOffset.UtcNow < deadline)
                {
                    Dispatcher.Invoke(() => { }, DispatcherPriority.Background);
                    System.Threading.Thread.Sleep(250);
                    if (v.State == Vj_S0le_0.Media.MediaSourceState.Ready && v.PixelsBgra != null) { okMp4 = "ok"; break; }
                    if (v.State == Vj_S0le_0.Media.MediaSourceState.Faulted || v.State == Vj_S0le_0.Media.MediaSourceState.Missing) { okMp4 = v.State.ToString(); break; }
                }
                if (okMp4 == "no-sample") okMp4 = v.State.ToString();
            }

            // WebM: accept ready, faulted, or missing - depends on system codecs; must not crash.
            var webmPath = Path.Combine(baseDir, "sample.webm");
            var okWebm = "n/a";
            if (File.Exists(webmPath))
            {
                var wv = _media.Resolve(webmPath);
                var deadline = DateTimeOffset.UtcNow.AddSeconds(8);
                while (DateTimeOffset.UtcNow < deadline)
                {
                    Dispatcher.Invoke(() => { }, DispatcherPriority.Background);
                    System.Threading.Thread.Sleep(250);
                    if (wv.State == Vj_S0le_0.Media.MediaSourceState.Ready && wv.PixelsBgra != null) { okWebm = "ok"; break; }
                    if (wv.State == Vj_S0le_0.Media.MediaSourceState.Faulted || wv.State == Vj_S0le_0.Media.MediaSourceState.Missing) { okWebm = wv.State.ToString(); break; }
                }
                if (okWebm == "n/a") okWebm = wv.State.ToString();
            }

            var ok = okMissing && okPng && okJpg && (okMp4 == "ok" || okMp4 == "no-sample");
            _smokeMediaStatus = ok ? $"ok png={okPng} jpg={okJpg} mp4={okMp4} webm={okWebm} missing={okMissing}" : $"fail png={okPng} jpg={okJpg} mp4={okMp4} webm={okWebm} missing={okMissing}";
            _logger?.Info($"[SMOKE] media {_smokeMediaStatus}");
        }
        catch (Exception ex)
        {
            _smokeMediaStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] media smoke failed", ex);
        }
    }

    private static void CreateSmokePng(string path, int w, int h) => CreateSmokeImage(path, w, h, new System.Windows.Media.Imaging.PngBitmapEncoder());

    private static void CreateSmokeJpeg(string path, int w, int h) => CreateSmokeImage(path, w, h, new System.Windows.Media.Imaging.JpegBitmapEncoder { QualityLevel = 90 });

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

    private void RunAutosaveSmoke()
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
                Dispatcher.Invoke(() => { }, DispatcherPriority.Background);
                System.Threading.Thread.Sleep(250);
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

    private void LogSmokeSummary()
    {
        if (_smokeSummaryLogged) return;
        _smokeSummaryLogged = true;
        var elapsed = (DateTimeOffset.Now - _startedAt).TotalSeconds;
        var avg = _fpsSamples > 0 ? _fpsSum / _fpsSamples : 0;
        var min = _fpsSamples > 0 ? _fpsMin : 0;
        var max = _fpsSamples > 0 ? _fpsMax : 0;
        var renderCallAvgMs = _renderCallCount > 0
            ? _renderCallDurationTicks * 1000.0 / Stopwatch.Frequency / _renderCallCount
            : 0;
        var renderCallMaxMs = _maxRenderCallDurationTicks * 1000.0 / Stopwatch.Frequency;
        var drawCallbackAvgMs = _drawCallbackCount > 0
            ? _drawCallbackDurationTicks * 1000.0 / Stopwatch.Frequency / _drawCallbackCount
            : 0;
        var drawCallbackMaxMs = _maxDrawCallbackDurationTicks * 1000.0 / Stopwatch.Frequency;
        var sortedIntervals = _frameIntervalsMs.OrderBy(interval => interval).ToArray();
        var frameIntervalCount = sortedIntervals.Length;
        var frameIntervalMinMs = frameIntervalCount > 0 ? sortedIntervals[0] : 0;
        var frameIntervalMedianMs = GetPercentile(sortedIntervals, 0.50);
        var frameIntervalP95Ms = GetPercentile(sortedIntervals, 0.95);
        var frameIntervalP99Ms = GetPercentile(sortedIntervals, 0.99);
        var frameIntervalMaxMs = frameIntervalCount > 0 ? sortedIntervals[^1] : 0;
        var frameIntervalsAboveSlowLimit = _frameIntervalsMs.Count(interval => interval > 1000.0 / 58.0);
        var frameIntervalsAboveLongStallLimit = _frameIntervalsMs.Count(interval => interval > 1000.0 / 30.0);
        var frameIntervalsBelowFastLimit = _frameIntervalsMs.Count(interval => interval < 1000.0 / 62.0);
        _logger?.Info($"[SMOKE-SUMMARY] backend={(_useOpenTk ? "OpenTK.GLWpfControl" : "SharpGL.WPF")} elapsed_s={elapsed:F1} render_timer_ticks={_renderTimerTickCount} render_callbacks={_renderCallbackCount} frames={_frameCount} fps_avg={avg:F2} fps_min={min:F2} fps_max={max:F2} samples={_fpsSamples} frame_interval_count={frameIntervalCount} frame_interval_ms_min={frameIntervalMinMs:F3} frame_interval_ms_p50={frameIntervalMedianMs:F3} frame_interval_ms_p95={frameIntervalP95Ms:F3} frame_interval_ms_p99={frameIntervalP99Ms:F3} frame_interval_ms_max={frameIntervalMaxMs:F3} frame_intervals_lt_16_13ms={frameIntervalsBelowFastLimit} frame_intervals_gt_17_24ms={frameIntervalsAboveSlowLimit} frame_intervals_gt_33_33ms={frameIntervalsAboveLongStallLimit} render_call_avg_ms={renderCallAvgMs:F2} render_call_max_ms={renderCallMaxMs:F2} render_calls={_renderCallCount} draw_callback_avg_ms={drawCallbackAvgMs:F2} draw_callback_max_ms={drawCallbackMaxMs:F2} draw_callback_calls={_drawCallbackCount} render_health={_render?.Health} project_health={_project?.Health} project_roundtrip={_smokeProjectStatus ?? "na"} autosave={_smokeAutosaveStatus ?? "na"} media={_smokeMediaStatus ?? "na"} webcam={_smokeWebcamStatus ?? "na"} video={_smokeVideoStatus ?? "na"} gl={_render?.GlVersion}");
        _logger?.Info($"[SMOKE-CLIENT] size_px={GetClientSize()} viewport={_render?.ViewportWidth}x{_render?.ViewportHeight}");
    }

    private static double GetPercentile(double[] sortedValues, double percentile)
    {
        if (sortedValues.Length == 0) return 0;
        var index = (int)Math.Ceiling(percentile * sortedValues.Length) - 1;
        return sortedValues[Math.Clamp(index, 0, sortedValues.Length - 1)];
    }

    private void TryLoadDefaultMedia()
    {
        if (_media == null) return;
        try
        {
            var mediaDir = Path.Combine(AppContext.BaseDirectory, "media");
            Directory.CreateDirectory(mediaDir);
            var sample = Path.Combine(mediaDir, "sample.png");
            if (!File.Exists(sample)) CreateSmokePng(sample, 320, 180);
            _media.SetPrimary(sample);
            _logger?.Info($"[Media] Default sample loaded: {sample}");
        }
        catch (Exception ex)
        {
            _logger?.Warn($"[Media] Default sample failed: {ex.Message}");
        }
    }

    private void GlControl_OpenGLInitialized(object sender, OpenGLRoutedEventArgs args)
    {
        TryInitialize();
    }

    private void TryInitialize()
    {
        if (_initialized || _modules == null || _render == null) return;
        try
        {
            _modules.InitializeAll();
            _initialized = true;
            GlText.Text = $"OpenGL: {_render.GlVersion} | {_render.GlRenderer}";
            StatusText.Text = "Status: rodando";
            _logger?.Info("Initialization complete");
            TryLoadDefaultMedia();
            StartRenderLoop();
        }
        catch (Exception ex)
        {
            _logger?.Error("Initialization failed", ex);
            StatusText.Text = "Status: falha na inicializacao";
        }
    }

    private void StartRenderLoop()
    {
        if (_renderLoopActive) return;
        _timer.Reset();
        _previousRenderingTimestamp = 0;
        _lastFrameStartTimestamp = 0;
        _renderPhase = 0;
        _frameIntervalsMs.Clear();
        _renderTimerTickCount = 0;
        _renderCallbackCount = 0;
        _renderCallDurationTicks = 0;
        _maxRenderCallDurationTicks = 0;
        _renderCallCount = 0;
        _drawCallbackDurationTicks = 0;
        _maxDrawCallbackDurationTicks = 0;
        _drawCallbackCount = 0;
        _renderLoopActive = true;
        if (_useOpenTk)
        {
            _logger?.Info("Render loop: OpenTK.GLWpfControl callback + 60 Hz pacing");
            return;
        }
        _renderTimer.Tick += OnRenderTimerTick;
        _renderTimer.Start();
        _logger?.Info("Render loop: 1 ms DispatcherTimer + 60 Hz pacing + OpenGLControl.DoRender (Manual)");
    }

    private void StopRenderLoop()
    {
        if (!_renderLoopActive) return;
        _renderTimer.Stop();
        _renderTimer.Tick -= OnRenderTimerTick;
        _renderLoopActive = false;
    }

    private void OnRenderTimerTick(object? sender, EventArgs e)
    {
        _renderTimerTickCount++;
        if (!_initialized || _modules == null) return;
        var now = Stopwatch.GetTimestamp();
        if (_previousRenderingTimestamp == 0)
        {
            _previousRenderingTimestamp = now;
            return;
        }

        var elapsed = (now - _previousRenderingTimestamp) / (double)Stopwatch.Frequency;
        _previousRenderingTimestamp = now;
        _renderPhase += elapsed * 60.0;
        if (_renderPhase < 1.0) return;
        _renderPhase -= 1.0;

        var renderStartedAt = Stopwatch.GetTimestamp();
        try
        {
            // Drives SharpGL manual render; this will raise OpenGLDraw.
            GlControl.DoRender();
        }
        finally
        {
            var renderDurationTicks = Stopwatch.GetTimestamp() - renderStartedAt;
            _renderCallDurationTicks += renderDurationTicks;
            _maxRenderCallDurationTicks = Math.Max(_maxRenderCallDurationTicks, renderDurationTicks);
            _renderCallCount++;
        }
    }

    private void GlControl_OpenGLDraw(object sender, OpenGLRoutedEventArgs args)
    {
        var callbackStartedAt = Stopwatch.GetTimestamp();
        try
        {
            RenderModulesFrame();
        }
        finally
        {
            var callbackDurationTicks = Stopwatch.GetTimestamp() - callbackStartedAt;
            _drawCallbackDurationTicks += callbackDurationTicks;
            _maxDrawCallbackDurationTicks = Math.Max(_maxDrawCallbackDurationTicks, callbackDurationTicks);
            _drawCallbackCount++;
        }
    }

    private void OpenTkControl_Render(TimeSpan delta)
    {
        _renderCallbackCount++;
        if (!_initialized)
        {
            TryInitialize();
            return;
        }
        if (!_renderLoopActive || _modules == null) return;

        var now = Stopwatch.GetTimestamp();
        if (_previousRenderingTimestamp == 0)
        {
            _previousRenderingTimestamp = now;
            return;
        }

        var elapsed = (now - _previousRenderingTimestamp) / (double)Stopwatch.Frequency;
        _previousRenderingTimestamp = now;
        _renderPhase += elapsed * 60.0;
        if (_renderPhase < 1.0) return;
        _renderPhase -= 1.0;

        var renderStartedAt = Stopwatch.GetTimestamp();
        try
        {
            RenderModulesFrame();
        }
        finally
        {
            var durationTicks = Stopwatch.GetTimestamp() - renderStartedAt;
            _renderCallDurationTicks += durationTicks;
            _maxRenderCallDurationTicks = Math.Max(_maxRenderCallDurationTicks, durationTicks);
            _renderCallCount++;
            _drawCallbackDurationTicks += durationTicks;
            _maxDrawCallbackDurationTicks = Math.Max(_maxDrawCallbackDurationTicks, durationTicks);
            _drawCallbackCount++;
        }
    }

    private void RenderModulesFrame()
    {
        if (!_initialized || _modules == null) return;

        var frameStartTimestamp = Stopwatch.GetTimestamp();
        if (_lastFrameStartTimestamp != 0)
            _frameIntervalsMs.Add((frameStartTimestamp - _lastFrameStartTimestamp) * 1000.0 / Stopwatch.Frequency);
        _lastFrameStartTimestamp = frameStartTimestamp;

        var report = _timer.Tick();
        var dt = _timer.DeltaTime;
        _frameCount++;
        _modules.UpdateAll(dt);
        _modules.RenderAll();

        if (!report) return;
        _lastFpsLog = _timer.Fps;
        _fpsSamples++;
        _fpsSum += _lastFpsLog;
        if (_lastFpsLog < _fpsMin) _fpsMin = _lastFpsLog;
        if (_lastFpsLog > _fpsMax) _fpsMax = _lastFpsLog;

        Dispatcher.BeginInvoke(() =>
        {
            FpsText.Text = $"FPS: {_lastFpsLog:F1}";
            FrameText.Text = $"dt: {dt * 1000.0:F2} ms | frames: {_frameCount}";
            var elapsed = (int)(DateTimeOffset.Now - _startedAt).TotalSeconds;
            var smoke = _smokeSeconds > 0 ? $" | smoke {elapsed}/{_smokeSeconds}s" : "";
            var proj = _project != null ? $" | proj {(_project.IsDirty ? "dirty" : "saved")}" : "";
            StatusText.Text = (_render?.Health == ModuleHealth.Healthy ? "Status: rodando" : $"Status: {_render?.Health} {_render?.LastError}") + smoke + proj;
        });
        _logger?.Debug($"FPS {_lastFpsLog:F1} dt_ms {(dt * 1000.0):F2} frames {_frameCount} health {_render?.Health} proj {_project?.Health}/{_project?.IsDirty}");
    }

    private void GlControl_Resized(object sender, OpenGLRoutedEventArgs args) { }

    private void SimFailBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_render == null) return;
        _render.SimulateFailure = true;
        _logger?.Warn("Simulated failure requested by user");
        StatusText.Text = "Status: falha simulada solicitada";
    }

    private void SaveProjectBtn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _project?.SaveNow("ui-button");
            StatusText.Text = "Status: projeto salvo";
        }
        catch (Exception ex)
        {
            _logger?.Error("Manual save failed", ex);
            StatusText.Text = "Status: erro ao salvar projeto";
        }
    }

    private void TouchProjectBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_project == null) return;
        _project.Current.Metadata["last_touch"] = DateTimeOffset.UtcNow.ToString("O");
        _project.MarkDirty("ui-touch");
        StatusText.Text = "Status: projeto modificado (autosave pendente)";
    }

    private void Window_Closed(object sender, EventArgs e)
    {
        try
        {
            StopRenderLoop();
            _smokeTimer.Stop();
            if (_fpsSamples > 0) LogSmokeSummary();
            _modules?.ShutdownAll();
            _logger?.Info("=== shutdown clean ===");
        }
        finally
        {
            _logger?.Dispose();
            _logger = null;
        }
        }

        private void TryParseSmokeSize(string value)
        {
            var dimensions = value.Split('x', 'X');
            if (dimensions.Length == 2 &&
                int.TryParse(dimensions[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var width) &&
                int.TryParse(dimensions[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var height) &&
                width > 0 && height > 0)
            {
                _smokeWidth = width;
                _smokeHeight = height;
            }
        }

        private void TryParseSmokePosition(string value)
        {
            var coordinates = value.Split(',');
            if (coordinates.Length == 2 &&
                int.TryParse(coordinates[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var left) &&
                int.TryParse(coordinates[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var top))
            {
                _smokeLeft = left;
                _smokeTop = top;
                _smokePositionSet = true;
            }
        }

    private string GetClientSize()
    {
        if (!GetClientRect(new WindowInteropHelper(this).Handle, out var rect))
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());

        return $"{rect.Right - rect.Left}x{rect.Bottom - rect.Top}";
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetClientRect(IntPtr hWnd, out NativeRect rect);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }
}
