using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using SharpGL.WPF;
using Vj_S0le_0.Core;
using Vj_S0le_0.Project;
using Vj_S0le_0.Render;

namespace Vj_S0le_0;

public partial class MainWindow : Window
{
    private FileLogger? _logger;
    private ModuleManager? _modules;
    private RenderModule? _render;
    private ProjectModule? _project;
    private readonly FrameTimer _timer = new(1.0);
    private readonly DispatcherTimer _smokeTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private bool _initialized;
    private bool _renderLoopActive;
    private long _frameCount;
    private double _lastFpsLog;
    private DateTimeOffset _startedAt;
    private int _smokeSeconds;
    private int _simulateFailureAt = -1;
    private bool _smokeExit;
    private bool _failureSimulated;
    private double _fpsMin = double.MaxValue;
    private double _fpsMax = double.MinValue;
    private double _fpsSum;
    private int _fpsSamples;
    private bool _smokeSummaryLogged;
    private bool _smokeProjectRoundtrip;
    private bool _smokeProjectRoundtripDone;
    private string? _smokeProjectStatus;

    public MainWindow()
    {
        InitializeComponent();
        ParseArgs(App.StartupArgs);
    }

    private void ParseArgs(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            var a = args[i];
            if (a.Equals("--smoke-seconds", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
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
            else if (a.Equals("--no-dialog", StringComparison.OrdinalIgnoreCase))
            { /* handled in App */ }
        }
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        var logDir = Path.Combine(AppContext.BaseDirectory, "logs");
        _logger = new FileLogger(logDir);
        _startedAt = DateTimeOffset.Now;
        _logger.Info("=== Vj_S0le_0 Phase 2 startup ===");
        _logger.Info($"OS: {Environment.OSVersion}");
        _logger.Info($".NET: {Environment.Version}");
        _logger.Info($"Args: {string.Join(' ', App.StartupArgs)}");
        _logger.Info($"SmokeSeconds={_smokeSeconds} SimulateFailureAt={_simulateFailureAt} SmokeExit={_smokeExit} ProjectRoundtrip={_smokeProjectRoundtrip}");

        _modules = new ModuleManager(_logger);
        _project = new ProjectModule(_logger);
        _render = new RenderModule(GlControl, _logger);
        _modules.Add(_project);
        _modules.Add(_render);

        _smokeTimer.Tick += SmokeTimer_Tick;
        _smokeTimer.Start();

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

    private void LogSmokeSummary()
    {
        if (_smokeSummaryLogged) return;
        _smokeSummaryLogged = true;
        var elapsed = (DateTimeOffset.Now - _startedAt).TotalSeconds;
        var avg = _fpsSamples > 0 ? _fpsSum / _fpsSamples : 0;
        var min = _fpsSamples > 0 ? _fpsMin : 0;
        var max = _fpsSamples > 0 ? _fpsMax : 0;
        _logger?.Info($"[SMOKE-SUMMARY] elapsed_s={elapsed:F1} frames={_frameCount} fps_avg={avg:F2} fps_min={min:F2} fps_max={max:F2} samples={_fpsSamples} render_health={_render?.Health} project_health={_project?.Health} project_roundtrip={_smokeProjectStatus ?? "na"} gl={_render?.GlVersion}");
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
            _logger.Info("Initialization complete");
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
        CompositionTarget.Rendering += OnCompositionTargetRendering;
        _renderLoopActive = true;
        _logger?.Info("Render loop: CompositionTarget.Rendering + OpenGLControl.DoRender (Manual)");
    }

    private void StopRenderLoop()
    {
        if (!_renderLoopActive) return;
        CompositionTarget.Rendering -= OnCompositionTargetRendering;
        _renderLoopActive = false;
    }

    private void OnCompositionTargetRendering(object? sender, EventArgs e)
    {
        if (!_initialized || _modules == null) return;
        // Drives SharpGL manual render; this will raise OpenGLDraw.
        GlControl.DoRender();
    }

    private void GlControl_OpenGLDraw(object sender, OpenGLRoutedEventArgs args)
    {
        if (!_initialized || _modules == null) return;

        var report = _timer.Tick();
        var dt = _timer.DeltaTime;
        _frameCount++;

        _modules.UpdateAll(dt);
        _modules.RenderAll();

        if (report)
        {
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
}
