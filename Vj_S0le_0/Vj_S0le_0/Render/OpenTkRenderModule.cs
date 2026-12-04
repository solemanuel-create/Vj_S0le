using OpenTK.Graphics.OpenGL4;
using OpenTK.Wpf;
using Vj_S0le_0.Core;
using Vj_S0le_0.Media;
using LegacyGL = OpenTK.Graphics.OpenGL.GL;

namespace Vj_S0le_0.Render;

public sealed class OpenTkRenderModule : IRenderModule
{
    private readonly GLWpfControl _control;
    private readonly ILogger _logger;
    private MediaModule? _media;
    private int _textureId;
    private string? _boundSourceId;

    public string Name => "OpenTK Render";
    public ModuleHealth Health { get; private set; } = ModuleHealth.Healthy;
    public string? LastError { get; private set; }
    public bool SimulateFailure { get; set; }
    public string GlVersion { get; private set; } = "unknown";
    public string GlRenderer { get; private set; } = "unknown";
    public int ViewportWidth { get; private set; }
    public int ViewportHeight { get; private set; }
    public int TextureWidth { get; private set; }
    public int TextureHeight { get; private set; }

    public OpenTkRenderModule(GLWpfControl control, ILogger logger)
    {
        _control = control;
        _logger = logger;
    }

    public void SetMediaModule(MediaModule media) => _media = media;

    public void Initialize()
    {
        try
        {
            MakeContextCurrent();
            GlVersion = GL.GetString(StringName.Version) ?? "unknown";
            GlRenderer = GL.GetString(StringName.Renderer) ?? "unknown";
            GL.ClearColor(0f, 0f, 0f, 1f);
            GL.Disable(EnableCap.DepthTest);
            LegacyGL.Enable(OpenTK.Graphics.OpenGL.EnableCap.Texture2D);
            GL.GenTextures(1, out _textureId);
            GL.BindTexture(TextureTarget.Texture2D, _textureId);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
            GL.BindTexture(TextureTarget.Texture2D, 0);
            Health = ModuleHealth.Healthy;
            _logger.Info($"OpenGL Version: {GlVersion}");
            _logger.Info($"OpenGL Renderer: {GlRenderer}");
        }
        catch (Exception ex)
        {
            Health = ModuleHealth.Faulted;
            LastError = ex.Message;
            _logger.Error("OpenTK render initialize failed", ex);
        }
    }

    public void Update(double deltaTime)
    {
        if (!SimulateFailure) return;
        SimulateFailure = false;
        Health = ModuleHealth.Degraded;
        throw new InvalidOperationException("Simulated render module failure");
    }

    public void Render()
    {
        try
        {
            ViewportWidth = (int)_control.ActualWidth;
            ViewportHeight = (int)_control.ActualHeight;
            if (ViewportWidth > 0 && ViewportHeight > 0)
                GL.Viewport(0, 0, ViewportWidth, ViewportHeight);

            GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit | ClearBufferMask.StencilBufferBit);
            DrawMedia();
            GL.Flush();
            if (Health == ModuleHealth.Degraded)
                Health = ModuleHealth.Healthy;
        }
        catch (Exception ex)
        {
            Health = ModuleHealth.Faulted;
            LastError = ex.Message;
            _logger.Error("OpenTK render failed", ex);
        }
    }

    private void DrawMedia()
    {
        var source = _media?.PrimarySource;
        var pixels = source?.HasNewFrame == true ? source.ConsumeFrame() : null;
        if (source != null && pixels != null && source.Width > 0 && source.Height > 0)
            UploadTexture(source, pixels);

        if (TextureWidth <= 0 || TextureHeight <= 0 || _textureId == 0)
            return;

        LegacyGL.MatrixMode(OpenTK.Graphics.OpenGL.MatrixMode.Projection);
        LegacyGL.LoadIdentity();
        LegacyGL.MatrixMode(OpenTK.Graphics.OpenGL.MatrixMode.Modelview);
        LegacyGL.LoadIdentity();

        LegacyGL.Enable(OpenTK.Graphics.OpenGL.EnableCap.Texture2D);
        LegacyGL.BindTexture(OpenTK.Graphics.OpenGL.TextureTarget.Texture2D, _textureId);
        LegacyGL.Color4(1f, 1f, 1f, 1f);
        GetQuad(source?.Width ?? TextureWidth, source?.Height ?? TextureHeight,
            out var x0, out var y0, out var x1, out var y1);

        LegacyGL.Begin(OpenTK.Graphics.OpenGL.PrimitiveType.Quads);
        LegacyGL.TexCoord2(0f, 1f); LegacyGL.Vertex2(x0, y0);
        LegacyGL.TexCoord2(1f, 1f); LegacyGL.Vertex2(x1, y0);
        LegacyGL.TexCoord2(1f, 0f); LegacyGL.Vertex2(x1, y1);
        LegacyGL.TexCoord2(0f, 0f); LegacyGL.Vertex2(x0, y1);
        LegacyGL.End();
        LegacyGL.BindTexture(OpenTK.Graphics.OpenGL.TextureTarget.Texture2D, 0);
    }

    private void UploadTexture(IMediaSource source, byte[] pixels)
    {
        var expectedLength = (long)source.Width * source.Height * 4;
        if (expectedLength > pixels.Length)
            return;

        GL.BindTexture(TextureTarget.Texture2D, _textureId);
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba,
            source.Width, source.Height, 0, PixelFormat.Bgra, PixelType.UnsignedByte, pixels);
        if (_boundSourceId != source.Id || TextureWidth != source.Width || TextureHeight != source.Height)
        {
            TextureWidth = source.Width;
            TextureHeight = source.Height;
            _boundSourceId = source.Id;
            _logger.Info($"[Render] Texture uploaded: {source.Id} {source.Width}x{source.Height}");
        }
        GL.BindTexture(TextureTarget.Texture2D, 0);
    }

    private void GetQuad(int sourceWidth, int sourceHeight, out float x0, out float y0, out float x1, out float y1)
    {
        if (ViewportWidth <= 0 || ViewportHeight <= 0 || sourceWidth <= 0 || sourceHeight <= 0)
        {
            x0 = -1;
            y0 = -1;
            x1 = 1;
            y1 = 1;
            return;
        }

        var viewAspect = (float)ViewportWidth / ViewportHeight;
        var sourceAspect = (float)sourceWidth / sourceHeight;
        var width = 1f;
        var height = 1f;
        if (sourceAspect > viewAspect)
            height = viewAspect / sourceAspect;
        else
            width = sourceAspect / viewAspect;
        x0 = -width;
        x1 = width;
        y0 = -height;
        y1 = height;
    }

    public void Shutdown()
    {
        if (_textureId == 0) return;
        MakeContextCurrent();
        GL.DeleteTextures(1, new[] { _textureId });
        _textureId = 0;
    }

    private void MakeContextCurrent()
    {
        var context = _control.Context
            ?? throw new InvalidOperationException("OpenTK GL context is not initialized");
        context.MakeCurrent();
    }
}
