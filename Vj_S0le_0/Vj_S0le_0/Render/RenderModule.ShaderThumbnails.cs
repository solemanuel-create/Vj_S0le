using SharpGL;
using Vj_S0le_0.Shaders;

namespace Vj_S0le_0.Render;

public sealed partial class RenderModule
{
    // Requests are consumed on the GL render thread, one per interval.
    public ShaderModule.ShaderEntry? PreviewShaderEntry { get; set; }
    public event Action<ShaderModule.ShaderEntry, byte[]?, int, int, string?>? ShaderThumbnailReady;
    private long _shaderThumbNextMs;
    private bool _renderingShaderThumbnail;
    private readonly uint[] _shaderThumbCard = new uint[1];

    private uint EnsureShaderThumbCard(OpenGL gl)
    {
        if (_shaderThumbCard[0] != 0) return _shaderThumbCard[0];
        var pixels = new byte[ThumbW * ThumbH * 4];
        var colors = new (byte R, byte G, byte B)[] {
            (235, 70, 75), (245, 170, 55), (95, 205, 100),
            (50, 195, 215), (75, 110, 235), (185, 75, 215) };
        for (var y = 0; y < ThumbH; y++)
        for (var x = 0; x < ThumbW; x++)
        {
            var i = (y * ThumbW + x) * 4;
            var bar = x * 6 / ThumbW;
            var c = colors[bar];
            var dx = (x - ThumbW / 2f) / ThumbH;
            var dy = (y - ThumbH / 2f) / ThumbH;
            var shade = dx * dx + dy * dy < 0.13f ? 1f :
                ((x / 10 + y / 10) % 2 == 0 ? 0.65f : 0.85f);
            pixels[i] = (byte)(c.B * shade);
            pixels[i + 1] = (byte)(c.G * shade);
            pixels[i + 2] = (byte)(c.R * shade);
            pixels[i + 3] = 255;
        }
        gl.GenTextures(1, _shaderThumbCard);
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, _shaderThumbCard[0]);
        gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_MIN_FILTER, OpenGL.GL_LINEAR);
        gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_MAG_FILTER, OpenGL.GL_LINEAR);
        gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_WRAP_S, OpenGL.GL_CLAMP_TO_EDGE);
        gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_WRAP_T, OpenGL.GL_CLAMP_TO_EDGE);
        var pin = System.Runtime.InteropServices.GCHandle.Alloc(pixels, System.Runtime.InteropServices.GCHandleType.Pinned);
        try
        {
            gl.TexImage2D(OpenGL.GL_TEXTURE_2D, 0, OpenGL.GL_RGBA8, ThumbW, ThumbH, 0,
                OpenGL.GL_BGRA, OpenGL.GL_UNSIGNED_BYTE, pin.AddrOfPinnedObject());
        }
        finally { pin.Free(); gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0); }
        return _shaderThumbCard[0];
    }

    private void SetThumbnailAudioUniforms(OpenGL gl)
    {
        var signals = new (string Name, float Value)[] {
            ("u_audio_low", .55f), ("u_audio_mid", .4f), ("u_audio_high", .3f),
            ("u_audio_low_n", .7f), ("u_audio_mid_n", .55f), ("u_audio_high_n", .45f),
            ("u_audio_level", .5f), ("u_audio_rms", .5f), ("u_audio_peak", .7f),
            ("u_audio_centroid", .55f), ("u_audio_symmetry", .5f), ("u_audio_scale", .8f),
            ("u_audio_speed", .7f), ("u_audio_burst", .6f), ("u_audio_amp", .6f),
            ("u_audio_hue", .55f), ("u_onset", .5f), ("u_beat", .6f),
            ("u_beat_phase", .35f), ("u_bpm", 120f) };
        foreach (var signal in signals) SetShaderUniform(gl, signal.Name, signal.Value);
        for (var i = 0; i < Vj_S0le_0.Audio.AudioReactiveUniforms.LogBandCount; i++)
            SetShaderUniform(gl, $"u_audio_bands[{i}]", .25f + .3f * (float)Math.Abs(Math.Sin(i * 1.7)));
        for (var i = 0; i < Vj_S0le_0.Audio.AudioReactiveUniforms.SpectrumBandCount; i++)
        {
            var f = i / (float)(Vj_S0le_0.Audio.AudioReactiveUniforms.SpectrumBandCount - 1);
            var v = Math.Clamp(.20f + .55f * (float)Math.Abs(Math.Sin(i * 0.73 + 0.4)) * (1f - .35f * f), 0f, 1f);
            SetShaderUniform(gl, $"u_audio_spectrum[{i}]", v);
            SetShaderUniform(gl, $"u_audio_peaks[{i}]", Math.Clamp(v + .14f, 0f, 1f));
        }
    }

    private void MaybeRenderShaderThumbnail(OpenGL gl)
    {
        var entry = PreviewShaderEntry;
        if (entry == null || ShaderThumbnailReady == null) return;
        var now = Environment.TickCount64;
        if (now < _shaderThumbNextMs) return;
        _shaderThumbNextMs = now + 200;
        PreviewShaderEntry = null;
        if (_shader == null || !_shader.Entries.Contains(entry) || !EnsureThumbFbo(gl))
        {
            ShaderThumbnailReady?.Invoke(entry, null, 0, 0, "Prévia indisponível");
            return;
        }
        var fbo = new int[1];
        var viewport = new int[4];
        var scissorBox = new int[4];
        gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, fbo);
        gl.GetInteger(OpenGL.GL_VIEWPORT, viewport);
        var blend = gl.IsEnabled(OpenGL.GL_BLEND);
        var scissor = gl.IsEnabled(OpenGL.GL_SCISSOR_TEST);
        if (scissor) gl.GetInteger(OpenGL.GL_SCISSOR_BOX, scissorBox);
        var savedW = ViewportWidth;
        var savedH = ViewportHeight;
        var savedFrame = _shaderFrame;
        var savedTime = _shaderLastTime;
        byte[]? pixels = null;
        string? error = null;
        try
        {
            if (blend) gl.Disable(OpenGL.GL_BLEND);
            if (scissor) gl.Disable(OpenGL.GL_SCISSOR_TEST);
            gl.ActiveTexture(OpenGL.GL_TEXTURE0);
            EnsureShaderThumbCard(gl);
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, _thumbFbo[0]);
            ViewportWidth = ThumbW; ViewportHeight = ThumbH;
            gl.Viewport(0, 0, ThumbW, ThumbH);
            gl.MatrixMode(OpenGL.GL_PROJECTION); gl.LoadIdentity();
            gl.MatrixMode(OpenGL.GL_MODELVIEW); gl.LoadIdentity();
            gl.ClearColor(0f, 0f, 0f, 1f);
            gl.Clear(OpenGL.GL_COLOR_BUFFER_BIT);
            _renderingShaderThumbnail = true;
            DrawWallShader(gl, entry);
            if (!_wallShaders.TryGetValue(entry, out var state) || state.Failed || state.Program == 0)
                error = "Erro de compilação";
            else
            {
                pixels = new byte[ThumbW * ThumbH * 4];
                gl.ReadPixels(0, 0, ThumbW, ThumbH, OpenGL.GL_BGRA, OpenGL.GL_UNSIGNED_BYTE, pixels);
                FlipRowsBgra(pixels, ThumbW, ThumbH);
            }
        }
        catch (Exception ex)
        {
            pixels = null;
            error = "Prévia indisponível";
            _logger.Warn("[Shader thumbnail] " + ex.Message);
        }
        finally
        {
            _renderingShaderThumbnail = false;
            _shaderFrame = savedFrame; _shaderLastTime = savedTime;
            ViewportWidth = savedW; ViewportHeight = savedH;
            gl.UseProgram(0);
            gl.ActiveTexture(OpenGL.GL_TEXTURE1); gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
            gl.ActiveTexture(OpenGL.GL_TEXTURE2); gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
            gl.ActiveTexture(OpenGL.GL_TEXTURE0);
            gl.Enable(OpenGL.GL_TEXTURE_2D);
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, (uint)fbo[0]);
            gl.Viewport(viewport[0], viewport[1], viewport[2], viewport[3]);
            if (blend) gl.Enable(OpenGL.GL_BLEND);
            if (scissor) { gl.Enable(OpenGL.GL_SCISSOR_TEST); gl.Scissor(scissorBox[0], scissorBox[1], scissorBox[2], scissorBox[3]); }
        }
        ShaderThumbnailReady?.Invoke(entry, pixels, ThumbW, ThumbH, error);
    }
}
