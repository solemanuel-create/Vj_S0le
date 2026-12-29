using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using SharpGL;
using SharpGL.WPF;
using Vj_S0le_0.Audio;
using Vj_S0le_0.Core;
using Vj_S0le_0.Generative;
using Vj_S0le_0.Mapping;
using Vj_S0le_0.Media;
using Vj_S0le_0.Piano;
using Vj_S0le_0.Project;
using Vj_S0le_0.Scenes;
using Vj_S0le_0.Shaders;

namespace Vj_S0le_0.Render;

public sealed partial class RenderModule
{
    /// <summary>
    /// FBO that holds the frame the outputs actually display: the composition
    /// after the output transform at output resolution. Falls back to the raw
    /// composition FBO if the present target is unavailable.
    /// </summary>
    private uint CompositionPresentFbo()
        => _programPresentFbo[0] != 0 ? _programPresentFbo[0] : _compositionFbo[0];

    private void CaptureMonitorFrames(OpenGL gl)
    {
        if (!MasterCompositionReady || !CompositionOutputReady || ViewportWidth <= 0 || ViewportHeight <= 0)
            return;
        // PREVIEW feeds the console monitor and must be filled every frame —
        // either as a projection of the committed composition or, while
        // auditioning, as the audition scene's own render. If neither ran
        // this frame (a path that fills the composition but skips the preview
        // pass), refuse to publish a stale frame instead of showing the
        // operator something that is not current.
        if (LastPreviewMirrorFrame != LastCompositionFrame) return;
        // Em show (program-out ativo) o monitor PREVIEW do console e'
        // secundario: cada captura gera WritePixels na UI thread + render
        // pass WPF — 4Hz x ~10ms era fatia visivel do tick. 1Hz mantem o
        // painel "vivo" sem pagar o custo durante o espetaculo.
        var monitorInterval = ProgramOutEnabled ? 1000 : 250;
        if (_monitorCaptureClock.IsRunning && _monitorCaptureClock.ElapsedMilliseconds < monitorInterval)
            return;

        _monitorCaptureClock.Restart();
        // FBOs may be larger than the backbuffer under RenderScale — read at
        // the FBO's own size so the monitor never sees a cropped frame.
        var mw = _masterW > 0 ? _masterW : ViewportWidth;
        var mh = _masterH > 0 ? _masterH : ViewportHeight;
        var cw = _compositionW > 0 ? _compositionW : ViewportWidth;
        var ch = _compositionH > 0 ? _compositionH : ViewportHeight;
        if (mw != cw || mh != ch) return; // mismatched FBO sizes: skip frame
        var size = checked(mw * mh * 4);
        if (_monitorPreviewBuffer == null || _monitorPreviewBuffer.Length != size)
            _monitorPreviewBuffer = new byte[size];
        if (_monitorCompositionBuffer == null || _monitorCompositionBuffer.Length != size)
            _monitorCompositionBuffer = new byte[size];

        if (!_monitorPboFailed)
        {
            try
            {
                CaptureMonitorFramesPbo(gl, mw, mh, cw, ch, size);
                return;
            }
            catch (Exception ex)
            {
                _monitorPboFailed = true;
                _logger.Warn($"[Render] monitor PBO capture unavailable, using sync readback: {ex.Message}");
                DeleteMonitorPbos(gl);
            }
        }

        var previous = new int[1];
        gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, previous);
        try
        {
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, _masterFbo[0]);
            gl.ReadPixels(0, 0, mw, mh, OpenGL.GL_BGRA,
                OpenGL.GL_UNSIGNED_BYTE, _monitorPreviewBuffer);
            // The COMPOSITION monitor is documented as "what goes to the
            // projector" — capture the output-present frame (composition +
            // output transform at output resolution), the same texture the
            // program-out window and local present display. Fall back to the
            // raw composition FBO only if the present target failed to build.
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT,
                CompositionPresentFbo());
            gl.ReadPixels(0, 0, cw, ch, OpenGL.GL_BGRA,
                OpenGL.GL_UNSIGNED_BYTE, _monitorCompositionBuffer);
        }
        catch (Exception ex)
        {
            _logger.Warn($"[Render] monitor frame capture skipped: {ex.Message}");
            return;
        }
        finally
        {
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, (uint)previous[0]);
        }

        MonitorFramesReady?.Invoke(_monitorPreviewBuffer, _monitorCompositionBuffer, mw, mh);
    }

    /// <summary>
    /// Async path for <see cref="CaptureMonitorFrames"/>: publishes the PREVIOUS
    /// capture (mapped from its PBO — the GPU finished it long ago at the 4 Hz
    /// monitor rate, so this does not stall rendering), then enqueues the
    /// current readback into the other PBO slot without waiting. The visible
    /// monitor frame is therefore one capture tick (~250 ms) older than the
    /// synchronous path; at 4 Hz operator monitors that lag is the accepted
    /// trade for never stalling the live render thread.
    /// </summary>
    private void CaptureMonitorFramesPbo(OpenGL gl, int mw, int mh, int cw, int ch, int size)
    {
        EnsureMonitorPbos(gl, size);
        var previousPack = new int[1];
        gl.GetInteger(OpenGL.GL_PIXEL_PACK_BUFFER_BINDING, previousPack);
        try
        {
            if (_monitorPboPending && _monitorPreviewBuffer != null && _monitorCompositionBuffer != null)
            {
                var read = _monitorPboWrite ^ 1;
                CopyMonitorPbo(gl, _monitorPreviewPbos[read], _monitorPreviewBuffer, _monitorPboSize);
                CopyMonitorPbo(gl, _monitorCompositionPbos[read], _monitorCompositionBuffer, _monitorPboSize);
                _monitorPboPending = false;
                MonitorFramesReady?.Invoke(_monitorPreviewBuffer, _monitorCompositionBuffer,
                    _monitorPboPendingW, _monitorPboPendingH);
                if (!_monitorPboLogged)
                {
                    _monitorPboLogged = true;
                    _logger.Info("[Render] monitor capture via PBO (async ping-pong)");
                }
            }

            var write = _monitorPboWrite;
            var previous = new int[1];
            gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, previous);
            try
            {
                gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, _masterFbo[0]);
                gl.BindBuffer(OpenGL.GL_PIXEL_PACK_BUFFER, _monitorPreviewPbos[write]);
                gl.ReadPixels(0, 0, mw, mh, OpenGL.GL_BGRA, OpenGL.GL_UNSIGNED_BYTE, IntPtr.Zero);
                gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, CompositionPresentFbo());
                gl.BindBuffer(OpenGL.GL_PIXEL_PACK_BUFFER, _monitorCompositionPbos[write]);
                gl.ReadPixels(0, 0, cw, ch, OpenGL.GL_BGRA, OpenGL.GL_UNSIGNED_BYTE, IntPtr.Zero);
            }
            finally
            {
                gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, (uint)previous[0]);
            }
            _monitorPboWrite = write ^ 1;
            _monitorPboPending = true;
            _monitorPboPendingW = mw;
            _monitorPboPendingH = mh;
        }
        finally
        {
            gl.BindBuffer(OpenGL.GL_PIXEL_PACK_BUFFER, (uint)previousPack[0]);
        }
    }

    private void EnsureMonitorPbos(OpenGL gl, int size)
    {
        if (_monitorPboSize == size
            && _monitorPreviewPbos[0] != 0 && _monitorPreviewPbos[1] != 0
            && _monitorCompositionPbos[0] != 0 && _monitorCompositionPbos[1] != 0)
            return;
        DeleteMonitorPbos(gl);
        gl.GenBuffers(2, _monitorPreviewPbos);
        gl.GenBuffers(2, _monitorCompositionPbos);
        foreach (var pbo in new[] { _monitorPreviewPbos[0], _monitorPreviewPbos[1], _monitorCompositionPbos[0], _monitorCompositionPbos[1] })
        {
            gl.BindBuffer(OpenGL.GL_PIXEL_PACK_BUFFER, pbo);
            gl.BufferData(OpenGL.GL_PIXEL_PACK_BUFFER, size, IntPtr.Zero, OpenGL.GL_STREAM_READ);
        }
        gl.BindBuffer(OpenGL.GL_PIXEL_PACK_BUFFER, 0);
        _monitorPboSize = size;
        _monitorPboPending = false;
        _monitorPboWrite = 0;
    }

    private void DeleteMonitorPbos(OpenGL gl)
    {
        if (_monitorPreviewPbos[0] != 0 || _monitorPreviewPbos[1] != 0)
            gl.DeleteBuffers(2, _monitorPreviewPbos);
        if (_monitorCompositionPbos[0] != 0 || _monitorCompositionPbos[1] != 0)
            gl.DeleteBuffers(2, _monitorCompositionPbos);
        Array.Clear(_monitorPreviewPbos, 0, _monitorPreviewPbos.Length);
        Array.Clear(_monitorCompositionPbos, 0, _monitorCompositionPbos.Length);
        _monitorPboSize = 0;
        _monitorPboPending = false;
        _monitorPboWrite = 0;
    }

    private static void CopyMonitorPbo(OpenGL gl, uint pbo, byte[] dest, int size)
    {
        gl.BindBuffer(OpenGL.GL_PIXEL_PACK_BUFFER, pbo);
        var ptr = gl.MapBuffer(OpenGL.GL_PIXEL_PACK_BUFFER, OpenGL.GL_READ_ONLY);
        if (ptr == IntPtr.Zero)
            throw new InvalidOperationException("MapBuffer returned null for monitor PBO");
        try { System.Runtime.InteropServices.Marshal.Copy(ptr, dest, 0, size); }
        finally { gl.UnmapBuffer(OpenGL.GL_PIXEL_PACK_BUFFER); }
    }

    // ---- Program-out frame feed (dedicated output window) ----

    /// <summary>Blit the composition through the output transform into the
    /// program-present FBO — the frame the dedicated output window shows is
    /// identical to what the local present shows, transform included.</summary>
    private void RenderProgramPresent(OpenGL gl)
    {
        // Output present target: program resolution when a dedicated output is
        // configured, otherwise the composition's own size. It is rendered
        // every frame (not only when the program-out window is enabled) so the
        // COMPOSITION monitor can show exactly what the output sees — the
        // composition after the output transform — instead of the raw FBO.
        var w = _programW > 0 ? _programW : _compositionW;
        var h = _programH > 0 ? _programH : _compositionH;
        if (w <= 0 || h <= 0 || _compositionTex[0] == 0) return;
        if (!EnsureProgramPresent(gl, w, h)) return;

        var previous = new int[1];
        gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, previous);
        try
        {
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, _programPresentFbo[0]);
            gl.Viewport(0, 0, w, h);
            gl.Disable(OpenGL.GL_SCISSOR_TEST);
            gl.ClearColor(0f, 0f, 0f, 1f);
            gl.Clear(OpenGL.GL_COLOR_BUFFER_BIT);
            gl.MatrixMode(OpenGL.GL_PROJECTION);
            gl.LoadIdentity();
            gl.MatrixMode(OpenGL.GL_MODELVIEW);
            gl.LoadIdentity();
            if (OutputTransformIsIdentity)
                DrawFullscreenTexture(gl, _compositionTex[0], 1f);
            else
                DrawOutputTransformed(gl, _compositionTex[0], w, h);
        }
        finally
        {
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, (uint)previous[0]);
            var vw = _screenW > 0 ? _screenW : ViewportWidth;
            var vh = _screenH > 0 ? _screenH : ViewportHeight;
            gl.Viewport(0, 0, vw, vh);
            gl.MatrixMode(OpenGL.GL_PROJECTION);
            gl.LoadIdentity();
            gl.MatrixMode(OpenGL.GL_MODELVIEW);
            gl.LoadIdentity();
        }
    }

    private bool EnsureProgramPresent(OpenGL gl, int w, int h)
    {
        if (_programPresentFbo[0] != 0 && _programPresentW == w && _programPresentH == h)
            return true;
        var restore = new int[1];
        gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, restore);
        try
        {
            DeleteProgramPresent(gl);
            gl.GenTextures(1, _programPresentTex);
            gl.GenFramebuffersEXT(1, _programPresentFbo);
            gl.BindTexture(OpenGL.GL_TEXTURE_2D, _programPresentTex[0]);
            gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_MIN_FILTER, OpenGL.GL_LINEAR);
            gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_MAG_FILTER, OpenGL.GL_LINEAR);
            gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_WRAP_S, OpenGL.GL_CLAMP_TO_EDGE);
            gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_WRAP_T, OpenGL.GL_CLAMP_TO_EDGE);
            gl.TexImage2D(OpenGL.GL_TEXTURE_2D, 0, OpenGL.GL_RGBA, w, h, 0,
                OpenGL.GL_RGBA, OpenGL.GL_UNSIGNED_BYTE, IntPtr.Zero);
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, _programPresentFbo[0]);
            gl.FramebufferTexture2DEXT(OpenGL.GL_FRAMEBUFFER_EXT, OpenGL.GL_COLOR_ATTACHMENT0_EXT,
                OpenGL.GL_TEXTURE_2D, _programPresentTex[0], 0);
            if (gl.CheckFramebufferStatusEXT(OpenGL.GL_FRAMEBUFFER_EXT) != OpenGL.GL_FRAMEBUFFER_COMPLETE_EXT)
            {
                _logger.Warn("[Render] program-present FBO incomplete");
                DeleteProgramPresent(gl);
                return false;
            }
            _programPresentW = w;
            _programPresentH = h;
            return true;
        }
        catch (Exception ex)
        {
            _logger.Warn($"[Render] program-present FBO setup failed: {ex.Message}");
            DeleteProgramPresent(gl);
            return false;
        }
        finally
        {
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, (uint)restore[0]);
            gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
        }
    }

    private void DeleteProgramPresent(OpenGL gl)
    {
        if (_programPresentFbo[0] != 0)
        {
            gl.DeleteFramebuffersEXT(1, _programPresentFbo);
            _programPresentFbo[0] = 0;
        }
        if (_programPresentTex[0] != 0)
        {
            gl.DeleteTextures(1, _programPresentTex);
            _programPresentTex[0] = 0;
        }
        _programPresentW = 0;
        _programPresentH = 0;
    }

    /// <summary>Read the program-present FBO every frame for the program-out
    /// window. Uses the same PBO ping-pong as the monitor capture so the GPU
    /// readback never stalls the render thread; publishes the PREVIOUS frame
    /// (one frame of latency, invisible at show rates).</summary>
    /// <summary>Downscale GPU-side do program-present para o FBO de captura:
    /// ler 1920x1080 custa ~8MB de GPU→CPU + 3 memcpys (~21ms medidos em
    /// cap-prog); capturar a 1280x720 (44% dos pixels) corta isso ~55% e o
    /// ProgramOutWindow estica via StretchBlt — custo de CPU desprezível,
    /// suavidade imperceptível em projeção. O fator e' fixo (max dim 1280)
    /// para qualquer resolucao de programa.</summary>
    private const int ProgramCaptureMaxDim = 1280;
    // Teto do maior lado quando ha' alvo (cliente da janela de saida): 1080p
    // e' capturado 1:1 (BitBlt puro no presenter); 4K sai 1920x1080 do FBO e
    // o upscale 2x fica no StretchBlt COLORONCOLOR (~1ms).
    private const int ProgramCaptureTargetMaxDim = 1920;
    private readonly uint[] _programCapFbo = new uint[1];
    private readonly uint[] _programCapTex = new uint[1];
    private int _programCapW;
    private int _programCapH;

    private void CaptureProgramFrame(OpenGL gl)
    {
        if (!ProgramOutEnabled) return;
        var w = _programPresentW;
        var h = _programPresentH;
        if (w <= 0 || h <= 0) return;
        if (_programCaptureClock.IsRunning && _programCaptureClock.ElapsedMilliseconds < ProgramCaptureIntervalMs)
            return;
        _programCaptureClock.Restart();

        // Dimensoes de captura (downscale uniforme, sempre par). Com alvo
        // (cliente da janela de saida), captura preenchendo o cliente para o
        // presenter fazer BitBlt 1:1; sem alvo, mantem o teto de 1280.
        var hasTarget = _programCaptureTargetW > 0 && _programCaptureTargetH > 0;
        var maxDim = hasTarget ? ProgramCaptureTargetMaxDim : ProgramCaptureMaxDim;
        var dstW = hasTarget ? _programCaptureTargetW : w;
        var dstH = hasTarget ? _programCaptureTargetH : h;
        var scale = Math.Min(1.0, maxDim / (double)Math.Max(dstW, dstH));
        var cw = Math.Max(2, (int)(dstW * scale) & ~1);
        var ch = Math.Max(2, (int)(dstH * scale) & ~1);
        var size = checked(cw * ch * 4);
        if (_programBuffers == null || _programBuffers[0].Length != size)
        {
            _programBuffers = new byte[4][];
            for (var i = 0; i < 4; i++) _programBuffers[i] = new byte[size];
            _programBufIdx = -1;
        }
        _programBufIdx = (_programBufIdx + 1) % 4;
        var frameBuf = _programBuffers[_programBufIdx];

        // Panic blackout must reach the program-out window too — publish a
        // black frame instead of freezing on the last composition image.
        if (Blackout || !_compositionFrameActive || _programPresentFbo[0] == 0)
        {
            // Descarta o readback PBO pendente: sem isso o primeiro frame
            // publicado depois do PANIC ainda seria a imagem antiga.
            _programPboPending = false;
            Array.Clear(frameBuf, 0, size);
            ProgramFramesReady?.Invoke(frameBuf, cw, ch);
            return;
        }

        // Downscale GPU-side: renderiza o program-present (ja' transformado)
        // no FBO de captura — custo de fill desprezivel na GTX1650.
        if (!EnsureProgramCap(gl, cw, ch)) return;
        RenderProgramCap(gl, cw, ch);

        if (!_programPboFailed)
        {
            try
            {
                CaptureProgramFramePbo(gl, cw, ch, size, frameBuf);
                return;
            }
            catch (Exception ex)
            {
                _programPboFailed = true;
                _logger.Warn($"[Render] program-out PBO capture unavailable, using sync readback: {ex.Message}");
                DeleteProgramPbos(gl);
            }
        }

        var previous = new int[1];
        gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, previous);
        try
        {
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, _programCapFbo[0]);
            gl.ReadPixels(0, 0, cw, ch, OpenGL.GL_BGRA, OpenGL.GL_UNSIGNED_BYTE, frameBuf);
        }
        catch (Exception ex)
        {
            _logger.Warn($"[Render] program-out frame capture skipped: {ex.Message}");
            return;
        }
        finally
        {
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, (uint)previous[0]);
        }
        ProgramFramesReady?.Invoke(frameBuf, cw, ch);
    }

    /// <summary>Renderiza _programPresentTex no FBO de captura cw×ch —
    /// o downscale e' GPU-side ( DrawFullscreenTexture ja' e' NDC quad ),
    /// entao o ReadPixels/PBO abaixo carrega ~44% dos bytes de antes.</summary>
    private void RenderProgramCap(OpenGL gl, int w, int h)
    {
        var previous = new int[1];
        var prevVp = new int[4];
        gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, previous);
        gl.GetInteger(OpenGL.GL_VIEWPORT, prevVp);
        try
        {
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, _programCapFbo[0]);
            gl.Viewport(0, 0, w, h);
            gl.Disable(OpenGL.GL_SCISSOR_TEST);
            gl.ClearColor(0f, 0f, 0f, 1f);
            gl.Clear(OpenGL.GL_COLOR_BUFFER_BIT);
            DrawFullscreenTexture(gl, _programPresentTex[0], 1f);
        }
        finally
        {
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, (uint)previous[0]);
            gl.Viewport(prevVp[0], prevVp[1], prevVp[2], prevVp[3]);
        }
    }

    private bool EnsureProgramCap(OpenGL gl, int w, int h)
    {
        if (_programCapFbo[0] != 0 && _programCapW == w && _programCapH == h)
            return true;
        var restore = new int[1];
        gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, restore);
        try
        {
            if (_programCapFbo[0] != 0) { gl.DeleteFramebuffersEXT(1, _programCapFbo); _programCapFbo[0] = 0; }
            if (_programCapTex[0] != 0) { gl.DeleteTextures(1, _programCapTex); _programCapTex[0] = 0; }
            gl.GenTextures(1, _programCapTex);
            gl.GenFramebuffersEXT(1, _programCapFbo);
            gl.BindTexture(OpenGL.GL_TEXTURE_2D, _programCapTex[0]);
            gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_MIN_FILTER, OpenGL.GL_LINEAR);
            gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_MAG_FILTER, OpenGL.GL_LINEAR);
            gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_WRAP_S, OpenGL.GL_CLAMP_TO_EDGE);
            gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_WRAP_T, OpenGL.GL_CLAMP_TO_EDGE);
            gl.TexImage2D(OpenGL.GL_TEXTURE_2D, 0, OpenGL.GL_RGBA, w, h, 0,
                OpenGL.GL_RGBA, OpenGL.GL_UNSIGNED_BYTE, IntPtr.Zero);
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, _programCapFbo[0]);
            gl.FramebufferTexture2DEXT(OpenGL.GL_FRAMEBUFFER_EXT, OpenGL.GL_COLOR_ATTACHMENT0_EXT,
                OpenGL.GL_TEXTURE_2D, _programCapTex[0], 0);
            if (gl.CheckFramebufferStatusEXT(OpenGL.GL_FRAMEBUFFER_EXT) != OpenGL.GL_FRAMEBUFFER_COMPLETE_EXT)
            {
                _logger.Warn("[Render] program-cap FBO incomplete");
                if (_programCapFbo[0] != 0) { gl.DeleteFramebuffersEXT(1, _programCapFbo); _programCapFbo[0] = 0; }
                if (_programCapTex[0] != 0) { gl.DeleteTextures(1, _programCapTex); _programCapTex[0] = 0; }
                return false;
            }
            _programCapW = w;
            _programCapH = h;
            return true;
        }
        catch (Exception ex)
        {
            _logger.Warn($"[Render] program-cap FBO setup failed: {ex.Message}");
            return false;
        }
        finally
        {
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, (uint)restore[0]);
            gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
        }
    }

    private void DeleteProgramCap(OpenGL gl)
    {
        if (_programCapFbo[0] != 0) { gl.DeleteFramebuffersEXT(1, _programCapFbo); _programCapFbo[0] = 0; }
        if (_programCapTex[0] != 0) { gl.DeleteTextures(1, _programCapTex); _programCapTex[0] = 0; }
        _programCapW = _programCapH = 0;
    }

    private void CaptureProgramFramePbo(OpenGL gl, int w, int h, int size, byte[] frameBuf)
    {
        EnsureProgramPbos(gl, size);
        var previousPack = new int[1];
        gl.GetInteger(OpenGL.GL_PIXEL_PACK_BUFFER_BINDING, previousPack);
        try
        {
            if (_programPboPending)
            {
                var read = _programPboWrite ^ 1;
                CopyMonitorPbo(gl, _programPbos[read], frameBuf, size);
                _programPboPending = false;
                ProgramFramesReady?.Invoke(frameBuf, w, h);
            }

            var write = _programPboWrite;
            var previous = new int[1];
            gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, previous);
            try
            {
                gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, _programCapFbo[0]);
                gl.BindBuffer(OpenGL.GL_PIXEL_PACK_BUFFER, _programPbos[write]);
                gl.ReadPixels(0, 0, w, h, OpenGL.GL_BGRA, OpenGL.GL_UNSIGNED_BYTE, IntPtr.Zero);
            }
            finally
            {
                gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, (uint)previous[0]);
            }
            _programPboWrite = write ^ 1;
            _programPboPending = true;
        }
        finally
        {
            gl.BindBuffer(OpenGL.GL_PIXEL_PACK_BUFFER, (uint)previousPack[0]);
        }
    }

    private void EnsureProgramPbos(OpenGL gl, int size)
    {
        if (_programPboSize == size && _programPbos[0] != 0 && _programPbos[1] != 0)
            return;
        DeleteProgramPbos(gl);
        gl.GenBuffers(2, _programPbos);
        foreach (var pbo in _programPbos)
        {
            gl.BindBuffer(OpenGL.GL_PIXEL_PACK_BUFFER, pbo);
            gl.BufferData(OpenGL.GL_PIXEL_PACK_BUFFER, size, IntPtr.Zero, OpenGL.GL_STREAM_READ);
        }
        gl.BindBuffer(OpenGL.GL_PIXEL_PACK_BUFFER, 0);
        _programPboSize = size;
        _programPboPending = false;
        _programPboWrite = 0;
    }

    private void DeleteProgramPbos(OpenGL gl)
    {
        if (_programPbos[0] != 0 || _programPbos[1] != 0)
            gl.DeleteBuffers(2, _programPbos);
        Array.Clear(_programPbos, 0, _programPbos.Length);
        _programPboSize = 0;
        _programPboPending = false;
        _programPboWrite = 0;
    }

    /// <summary>
    /// Copy the finished composition into a recorder buffer. The source is the
    /// composition FBO (the real show image) when available; this keeps operator
    /// overlays (audio/piano) out of the file. Wall mode renders directly to the
    /// backbuffer with no overlays, so it reads from the backbuffer. GL pixels are
    /// bottom-up; VideoRecorder flips rows so the MP4 is upright. Skipped silently
    /// (counted as drops) when the encoder is behind.
    /// </summary>
    private void CaptureForRecording(OpenGL gl, VideoRecorder recorder)
    {
        var useComposition = _compositionFrameActive && _compositionFbo[0] != 0 && _compositionW > 0 && _compositionH > 0;
        var w = (useComposition ? _compositionW : ViewportWidth) & ~1;
        var h = (useComposition ? _compositionH : ViewportHeight) & ~1;
        if (w < 16 || h < 16) return;
        if (w != recorder.Width || h != recorder.Height)
        {
            if (!_recordSizeWarned)
            {
                _recordSizeWarned = true;
                _logger.Warn($"[Recorder] source {(useComposition ? "composition" : "viewport")} {w}x{h} differs from recorded {recorder.Width}x{recorder.Height}; resize mid-recording is not captured");
            }
            return;
        }

        var buffer = recorder.TryRentFrame();
        if (buffer == null) return;
        var previous = new int[1];
        if (useComposition) gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, previous);
        try
        {
            // Read composition FBO when present; it never contains diagnostic overlays.
            if (useComposition)
                gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, _compositionFbo[0]);
            gl.ReadPixels(0, 0, w, h, OpenGL.GL_BGRA, OpenGL.GL_UNSIGNED_BYTE, buffer);
            recorder.SubmitFrame(buffer);
        }
        catch (Exception ex)
        {
            recorder.ReturnFrame(buffer);
            _logger.Warn("[Recorder] capture failed: " + ex.Message);
        }
        finally
        {
            if (useComposition)
                gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, (uint)previous[0]);
        }
    }

    /// <summary>
    /// Same clean-frame policy as the recorder: the NDI program feed reads the
    /// composition FBO (no operator overlays) when present, falling back to
    /// the backbuffer in wall mode. GL pixels are bottom-up; NdiSender flips
    /// rows before handing the frame to NDIlib.
    /// </summary>
    private void CaptureForNdi(OpenGL gl, NdiSender sender)
    {
        var useComposition = _compositionFrameActive && _compositionFbo[0] != 0 && _compositionW > 0 && _compositionH > 0;
        var w = (useComposition ? _compositionW : ViewportWidth) & ~1;
        var h = (useComposition ? _compositionH : ViewportHeight) & ~1;
        if (w < 16 || h < 16) return;

        var buffer = sender.TryRentFrame(w, h);
        if (buffer == null) return;
        var previous = new int[1];
        if (useComposition) gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, previous);
        try
        {
            if (useComposition)
                gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, _compositionFbo[0]);
            gl.ReadPixels(0, 0, w, h, OpenGL.GL_BGRA, OpenGL.GL_UNSIGNED_BYTE, buffer);
            sender.SubmitFrame(buffer, w, h);
        }
        catch (Exception ex)
        {
            sender.ReturnFrame(buffer);
            _logger.Warn("[NDI] capture failed: " + ex.Message);
        }
        finally
        {
            if (useComposition)
                gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, (uint)previous[0]);
        }
    }
}
