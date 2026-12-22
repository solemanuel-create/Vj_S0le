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
    /// Renders the outgoing and incoming scenes into separate FBOs, then mixes
    /// them on screen as incoming * t + outgoing * (1 - t).
    /// </summary>
    private void DrawCrossfade(OpenGL gl, SceneModule scenes)
    {
        var t = (float)scenes.TransitionProgress;
        DrawSceneBlend(gl, scenes.OutgoingLayers, scenes.Layers, t, scenes.TransitionKind);
        ProbeCrossfade(gl, t);
    }

    /// <summary>
    /// Renders two layer stacks into separate FBOs, then mixes them on screen
    /// as incoming * t + outgoing * (1 - t). Shared by timed transitions and
    /// the manual A/B crossfader.
    /// </summary>
    private void DrawSceneBlend(OpenGL gl, IReadOnlyList<SceneLayer> outLayers,
        IReadOnlyList<SceneLayer> inLayers, float t, string kind)
    {
        if (!EnsureCrossfadeFbos(gl))
        {
            // Fallback: outgoing opaque, incoming over it with transition alpha.
            foreach (var layer in outLayers)
                DrawSceneLayer(gl, layer, (float)layer.Opacity);
            foreach (var layer in inLayers)
                DrawSceneLayer(gl, layer, (float)(layer.Opacity * t));
            return;
        }

        var restore = new int[1];
        gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, restore);

        RenderSceneToFbo(gl, _fboIds[0], outLayers);
        RenderSceneToFbo(gl, _fboIds[1], inLayers);

        gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, (uint)restore[0]);
        gl.Viewport(0, 0, ViewportWidth, ViewportHeight);
        gl.Clear(OpenGL.GL_COLOR_BUFFER_BIT | OpenGL.GL_DEPTH_BUFFER_BIT | OpenGL.GL_STENCIL_BUFFER_BIT);
        if (kind == "wipe")
        {
            // Left-to-right reveal: outgoing stays opaque, incoming is drawn
            // only inside a scissor window that grows with t.
            DrawFullscreenTexture(gl, _fboTexIds[0], 1f);
            var wipeW = Math.Max(1, (int)Math.Round(ViewportWidth * t));
            gl.Enable(OpenGL.GL_SCISSOR_TEST);
            gl.Scissor(0, 0, wipeW, ViewportHeight);
            DrawFullscreenTexture(gl, _fboTexIds[1], 1f);
            gl.Disable(OpenGL.GL_SCISSOR_TEST);
        }
        else
        {
            DrawFullscreenTexture(gl, _fboTexIds[0], 1f);
            DrawFullscreenTexture(gl, _fboTexIds[1], t);
        }
    }

    private void ProbeCrossfade(OpenGL gl, float t)
    {
        if (t < 0.4f) { _probeThisTransition = false; return; }
        if (t > 0.6f || _probeThisTransition) return;
        _probeThisTransition = true;
        try
        {
            var px = new byte[4];
            gl.ReadPixels(ViewportWidth / 2, ViewportHeight / 2, 1, 1,
                OpenGL.GL_RGBA, OpenGL.GL_UNSIGNED_BYTE, px);
            LastCrossfadeProbe = $"px={px[0]},{px[1]},{px[2]}:t={t:F2}";
            _logger.Info($"[SMOKE] crossfade {LastCrossfadeProbe}");
        }
        catch (Exception ex)
        {
            LastCrossfadeProbe = "error:" + ex.Message;
            _logger.Warn($"[SMOKE] crossfade probe failed: {ex.Message}");
        }
    }

    private void RenderSceneToFbo(OpenGL gl, uint fbo, IReadOnlyList<SceneLayer> layers)
    {
        gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, fbo);
        gl.Viewport(0, 0, _fboW, _fboH);
        gl.Clear(OpenGL.GL_COLOR_BUFFER_BIT | OpenGL.GL_DEPTH_BUFFER_BIT | OpenGL.GL_STENCIL_BUFFER_BIT);
        foreach (var layer in layers)
        {
            var layerAlpha = (float)layer.Opacity;
            if (layerAlpha > 0.001f) DrawSceneLayer(gl, layer, layerAlpha);
        }
    }

    private bool EnsureCrossfadeFbos(OpenGL gl)
    {
        if (_fboFailed || !_compositeReady || ViewportWidth <= 0 || ViewportHeight <= 0) return false;
        if (_fboIds[0] != 0 && _fboW == ViewportWidth && _fboH == ViewportHeight) return true;

        var restore = new int[1];
        gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, restore);
        try
        {
            DeleteCrossfadeFbos(gl);
            gl.GenTextures(2, _fboTexIds);
            gl.GenFramebuffersEXT(2, _fboIds);
            for (var i = 0; i < 2; i++)
            {
                gl.BindTexture(OpenGL.GL_TEXTURE_2D, _fboTexIds[i]);
                gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_MIN_FILTER, OpenGL.GL_LINEAR);
                gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_MAG_FILTER, OpenGL.GL_LINEAR);
                gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_WRAP_S, OpenGL.GL_CLAMP_TO_EDGE);
                gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_WRAP_T, OpenGL.GL_CLAMP_TO_EDGE);
                gl.TexImage2D(OpenGL.GL_TEXTURE_2D, 0, OpenGL.GL_RGBA8,
                    ViewportWidth, ViewportHeight, 0, OpenGL.GL_RGBA, OpenGL.GL_UNSIGNED_BYTE, IntPtr.Zero);

                gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, _fboIds[i]);
                gl.FramebufferTexture2DEXT(OpenGL.GL_FRAMEBUFFER_EXT, OpenGL.GL_COLOR_ATTACHMENT0_EXT,
                    OpenGL.GL_TEXTURE_2D, _fboTexIds[i], 0);
                var status = gl.CheckFramebufferStatusEXT(OpenGL.GL_FRAMEBUFFER_EXT);
                if (status != OpenGL.GL_FRAMEBUFFER_COMPLETE_EXT)
                {
                    _logger.Warn($"[Render] Crossfade FBO incomplete (status=0x{status:X}); using overlay fallback");
                    DeleteCrossfadeFbos(gl);
                    _fboFailed = true;
                    return false;
                }
            }

            _fboW = ViewportWidth;
            _fboH = ViewportHeight;
            return true;
        }
        catch (Exception ex)
        {
            _logger.Warn($"[Render] Crossfade FBO setup failed: {ex.Message}; using overlay fallback");
            DeleteCrossfadeFbos(gl);
            _fboFailed = true;
            return false;
        }
        finally
        {
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, (uint)restore[0]);
            gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
        }
    }

    private void DrawFullscreenTexture(OpenGL gl, uint tex, float alpha)
    {
        gl.UseProgram(_compositeProgram);
        gl.ActiveTexture(OpenGL.GL_TEXTURE0);
        gl.Enable(OpenGL.GL_TEXTURE_2D);
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, tex);
        gl.Uniform1(_uCompTex, 0);
        gl.Uniform1(_uCompAlpha, alpha);

        // FBO rows are already bottom-up, so the mapping is not flipped like
        // the source-image quads in DrawBgra/DrawNv12.
        gl.Begin(OpenGL.GL_QUADS);
        gl.TexCoord(0f, 0f); gl.Vertex(-1f, -1f);
        gl.TexCoord(1f, 0f); gl.Vertex(1f, -1f);
        gl.TexCoord(1f, 1f); gl.Vertex(1f, 1f);
        gl.TexCoord(0f, 1f); gl.Vertex(-1f, 1f);
        gl.End();

        gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
        gl.UseProgram(0);
    }

    private void DeleteCrossfadeFbos(OpenGL gl)
    {
        if (_fboIds[0] != 0 || _fboIds[1] != 0)
        {
            gl.DeleteFramebuffersEXT(2, _fboIds);
            _fboIds[0] = 0;
            _fboIds[1] = 0;
        }
        if (_fboTexIds[0] != 0 || _fboTexIds[1] != 0)
        {
            gl.DeleteTextures(2, _fboTexIds);
            _fboTexIds[0] = 0;
            _fboTexIds[1] = 0;
        }
        _fboW = 0;
        _fboH = 0;
    }
}
