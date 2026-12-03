using System;
using SharpGL;
using SharpGL.WPF;

namespace Vj_S0le_0.Render;

public sealed class RenderModule : Vj_S0le_0.Core.IModule
{
    private readonly OpenGLControl _control;
    private readonly Vj_S0le_0.Core.ILogger _logger;
    public string Name => "Render";
    public Vj_S0le_0.Core.ModuleHealth Health { get; private set; } = Vj_S0le_0.Core.ModuleHealth.Healthy;
    public string? LastError { get; private set; }
    public bool SimulateFailure { get; set; }

    public int ViewportWidth { get; private set; }
    public int ViewportHeight { get; private set; }
    public string GlVersion { get; private set; } = "unknown";
    public string GlRenderer { get; private set; } = "unknown";

    public RenderModule(OpenGLControl control, Vj_S0le_0.Core.ILogger logger)
    {
        _control = control;
        _logger = logger;
    }

    public void Initialize()
    {
        try
        {
            var gl = _control.OpenGL;
            GlVersion = gl.GetString(OpenGL.GL_VERSION) ?? "unknown";
            GlRenderer = gl.GetString(OpenGL.GL_RENDERER) ?? "unknown";
            gl.ClearColor(0f, 0f, 0f, 1f);
            gl.Disable(OpenGL.GL_DEPTH_TEST);
            Health = Vj_S0le_0.Core.ModuleHealth.Healthy;
            _logger.Info($"OpenGL Version: {GlVersion}");
            _logger.Info($"OpenGL Renderer: {GlRenderer}");
        }
        catch (Exception ex)
        {
            Health = Vj_S0le_0.Core.ModuleHealth.Faulted;
            LastError = ex.Message;
            _logger.Error("Render initialize failed", ex);
        }
    }

    public void Update(double deltaTime)
    {
        if (SimulateFailure)
        {
            SimulateFailure = false;
            Health = Vj_S0le_0.Core.ModuleHealth.Degraded;
            throw new InvalidOperationException("Simulated render module failure");
        }
    }

    public void Render()
    {
        try
        {
            var gl = _control.OpenGL;
            ViewportWidth = (int)_control.ActualWidth;
            ViewportHeight = (int)_control.ActualHeight;
            if (ViewportWidth > 0 && ViewportHeight > 0)
                gl.Viewport(0, 0, ViewportWidth, ViewportHeight);
            gl.Clear(OpenGL.GL_COLOR_BUFFER_BIT | OpenGL.GL_DEPTH_BUFFER_BIT | OpenGL.GL_STENCIL_BUFFER_BIT);
            gl.Flush();
            if (Health == Vj_S0le_0.Core.ModuleHealth.Degraded) Health = Vj_S0le_0.Core.ModuleHealth.Healthy;
        }
        catch (Exception ex)
        {
            Health = Vj_S0le_0.Core.ModuleHealth.Faulted;
            LastError = ex.Message;
            _logger.Error("Render failed", ex);
        }
    }

    public void Shutdown()
    {
        // SharpGL control is owned by WPF; nothing to dispose here.
    }
}
