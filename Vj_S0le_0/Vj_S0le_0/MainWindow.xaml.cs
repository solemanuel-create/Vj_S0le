using System;
using System.IO;
using System.Windows;
using SharpGL.WPF;
using Vj_S0le_0.Core;
using Vj_S0le_0.Render;

namespace Vj_S0le_0;

public partial class MainWindow : Window
{
    private FileLogger? _logger;
    private ModuleManager? _modules;
    private RenderModule? _render;
    private readonly FrameTimer _timer = new(1.0);
    private bool _initialized;
    private long _frameCount;
    private double _lastFpsLog;

    public MainWindow()
    {
        InitializeComponent();
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        var logDir = Path.Combine(AppContext.BaseDirectory, "logs");
        _logger = new FileLogger(logDir);
        _logger.Info("=== Vj_S0le_0 Phase 1 startup ===");
        _logger.Info($"OS: {Environment.OSVersion}");
        _logger.Info($".NET: {Environment.Version}");

        _modules = new ModuleManager(_logger);
        _render = new RenderModule(GlControl, _logger);
        _modules.Add(_render);

        // Initialize render immediately if GL context is ready; otherwise wait for OpenGLInitialized.
        TryInitialize();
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
            GlText.Text = $"OpenGL: {_render!.GlVersion} | {_render.GlRenderer}";
            StatusText.Text = "Status: rodando";
            _logger.Info("Initialization complete");
        }
        catch (Exception ex)
        {
            _logger?.Error("Initialization failed", ex);
            StatusText.Text = "Status: falha na inicializacao";
        }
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
            Dispatcher.BeginInvoke(() =>
            {
                FpsText.Text = $"FPS: {_lastFpsLog:F1}";
                FrameText.Text = $"dt: {dt * 1000.0:F2} ms | frames: {_frameCount}";
                StatusText.Text = _render?.Health == ModuleHealth.Healthy ? "Status: rodando" : $"Status: {_render?.Health} {_render?.LastError}";
            });
            _logger?.Debug($"FPS {_lastFpsLog:F1} dt_ms {(dt * 1000.0):F2} frames {_frameCount} health {_render?.Health}");
        }
    }

    private void GlControl_Resized(object sender, OpenGLRoutedEventArgs args)
    {
        // Viewport handled in RenderModule.Render
    }

    private void SimFailBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_render == null) return;
        _render.SimulateFailure = true;
        _logger?.Warn("Simulated failure requested by user");
        StatusText.Text = "Status: falha simulada solicitada";
    }

    private void Window_Closed(object sender, EventArgs e)
    {
        try
        {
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
