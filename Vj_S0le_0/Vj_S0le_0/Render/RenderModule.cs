using System;
using System.Diagnostics;
using SharpGL;
using SharpGL.WPF;
using Vj_S0le_0.Core;
using Vj_S0le_0.Media;

namespace Vj_S0le_0.Render;

public sealed class RenderModule : IModule
{
    private readonly OpenGLControl _control;
    private readonly ILogger _logger;
    private MediaModule? _media;
    private uint[] _texIds = new uint[1];
    private int _texW;
    private int _texH;
    private string? _boundSourceId;
    private readonly Stopwatch _uploadWatch = new();

    public double LastUploadMs { get; private set; }

    public string Name => "Render";
    public ModuleHealth Health { get; private set; } = ModuleHealth.Healthy;
    public string? LastError { get; private set; }
    public bool SimulateFailure { get; set; }

    public int ViewportWidth { get; private set; }
    public int ViewportHeight { get; private set; }
    public string GlVersion { get; private set; } = "unknown";
    public string GlRenderer { get; private set; } = "unknown";

    public RenderModule(OpenGLControl control, ILogger logger)
    {
        _control = control;
        _logger = logger;
    }

    public void SetMediaModule(MediaModule media) => _media = media;

    public void Initialize()
    {
        try
        {
            var gl = _control.OpenGL;
            GlVersion = gl.GetString(OpenGL.GL_VERSION) ?? "unknown";
            GlRenderer = gl.GetString(OpenGL.GL_RENDERER) ?? "unknown";
            gl.ClearColor(0f, 0f, 0f, 1f);
            gl.Disable(OpenGL.GL_DEPTH_TEST);
            gl.Enable(OpenGL.GL_TEXTURE_2D);
            gl.GenTextures(1, _texIds);
            gl.BindTexture(OpenGL.GL_TEXTURE_2D, _texIds[0]);
            gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_MIN_FILTER, OpenGL.GL_LINEAR);
            gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_MAG_FILTER, OpenGL.GL_LINEAR);
            gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
            Health = ModuleHealth.Healthy;
            _logger.Info($"OpenGL Version: {GlVersion}");
            _logger.Info($"OpenGL Renderer: {GlRenderer}");
        }
        catch (Exception ex)
        {
            Health = ModuleHealth.Faulted;
            LastError = ex.Message;
            _logger.Error("Render initialize failed", ex);
        }
    }

    public void Update(double deltaTime)
    {
        if (SimulateFailure)
        {
            SimulateFailure = false;
            Health = ModuleHealth.Degraded;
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

            DrawMedia(gl);

            gl.Flush();
            if (Health == ModuleHealth.Degraded) Health = ModuleHealth.Healthy;
        }
        catch (Exception ex)
        {
            Health = ModuleHealth.Faulted;
            LastError = ex.Message;
            _logger.Error("Render failed", ex);
        }
    }

    private void DrawMedia(OpenGL gl)
    {
        var src = _media?.PrimarySource;
        if (src == null) return;
        var pixels = src.HasNewFrame ? src.ConsumeFrame() : null;
        if (pixels != null && src.Width > 0 && src.Height > 0)
        {
            UploadTexture(gl, src, pixels);
        }

        if (_texW <= 0 || _texH <= 0 || _texIds[0] == 0) return;

        gl.MatrixMode(OpenGL.GL_PROJECTION);
        gl.LoadIdentity();
        gl.MatrixMode(OpenGL.GL_MODELVIEW);
        gl.LoadIdentity();

        gl.Enable(OpenGL.GL_TEXTURE_2D);
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, _texIds[0]);
        gl.Color(1f, 1f, 1f, 1f);

        // Fit texture preserving aspect ratio
        GetQuad(src?.Width ?? _texW, src?.Height ?? _texH, out var x0, out var y0, out var x1, out var y1);

        gl.Begin(OpenGL.GL_QUADS);
        gl.TexCoord(0f, 1f); gl.Vertex(x0, y0);
        gl.TexCoord(1f, 1f); gl.Vertex(x1, y0);
        gl.TexCoord(1f, 0f); gl.Vertex(x1, y1);
        gl.TexCoord(0f, 0f); gl.Vertex(x0, y1);
        gl.End();

        gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
    }

    private void UploadTexture(OpenGL gl, IMediaSource src, byte[] pixels)
    {
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, _texIds[0]);
        var expected = src.Width * src.Height * 4;
        if (pixels.Length < expected) { gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0); return; }

        // SharpGL 3.1.1 TexSubImage2D(byte[]) overload is not available; TexImage2D(byte[]) is.
        _uploadWatch.Restart();
        gl.TexImage2D(OpenGL.GL_TEXTURE_2D, 0, OpenGL.GL_RGBA, src.Width, src.Height, 0,
            OpenGL.GL_BGRA, OpenGL.GL_UNSIGNED_BYTE, pixels);
        _uploadWatch.Stop();
        LastUploadMs = _uploadWatch.Elapsed.TotalMilliseconds;
        if (_boundSourceId != src.Id || _texW != src.Width || _texH != src.Height)
        {
            _texW = src.Width;
            _texH = src.Height;
            _boundSourceId = src.Id;
            _logger.Info($"[Render] Texture uploaded: {src.Id} {src.Width}x{src.Height}");
        }
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
    }

    private void GetQuad(int srcW, int srcH, out float x0, out float y0, out float x1, out float y1)
    {
        if (ViewportWidth <= 0 || ViewportHeight <= 0 || srcW <= 0 || srcH <= 0)
        { x0 = -1; y0 = -1; x1 = 1; y1 = 1; return; }
        var viewAspect = (float)ViewportWidth / ViewportHeight;
        var srcAspect = (float)srcW / srcH;
        float w = 1f, h = 1f;
        if (srcAspect > viewAspect) { w = 1f; h = viewAspect / srcAspect; }
        else { h = 1f; w = srcAspect / viewAspect; }
        x0 = -w; x1 = w; y0 = -h; y1 = h;
    }

    public void Shutdown()
    {
        try
        {
            if (_texIds[0] != 0)
            {
                var gl = _control.OpenGL;
                gl.DeleteTextures(1, _texIds);
                _texIds[0] = 0;
            }
        }
        catch { /* best-effort */ }
    }
}
