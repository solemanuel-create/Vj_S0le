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
    /// Generative + shader effect stack drawn on top of mapped surfaces in
    /// the non-remap paths. In the UV-remap path they are baked into the
    /// master composition instead (see EnsureMasterComposition).
    /// </summary>
    /// <summary>
    /// Program visuals that are part of the composition (the actual show image).
    /// Diagnostic overlays (piano/audio) are intentionally excluded so the
    /// recorded/exported composition stays clean.
    /// </summary>
    private void DrawProgramEffects(OpenGL gl)
    {
        // O shader .fs escreve um quad opaco por cima — com os dois ligados
        // só o shader era visível. Pulamos o passe generativo (mesmos pixels,
        // menos GPU) e resetamos o relógio p/ não herdar um u_delta gigante
        // ao religar. A exclusão nos módulos evita o estado via UI.
        if (_shader is { Enabled: true })
        {
            _genLastTime = -1f;
            TimePass("shader-fx", () => DrawShader(gl, _shader));
            return;
        }
        if (_generative is { Enabled: true } generative)
            TimePass("gen-fx", () => DrawGenerative(gl, generative));
    }

    /// <summary>
    /// Diagnostic overlays drawn on top of the final output for the operator.
    /// Never part of the composition FBO / recording.
    /// </summary>
    private void DrawDiagnosticOverlays(OpenGL gl)
    {
        if (_piano is { Enabled: true } piano)
            DrawPianoOverlay(gl, piano);
        if (_audio is { Active: true } audio)
            DrawAudioOverlay(gl, audio);
    }

    private void DrawMapping(OpenGL gl, MappingModule mapping)
    {
        foreach (var layer in mapping.Layers)
        {
            if (!layer.Data.Visible) continue;
            var alpha = (float)layer.Data.Opacity;
            if (alpha <= 0.001f) continue;
            DrawSurface(gl, layer.Data, layer.Source, alpha);
        }
        if (_probeMappingRequested) ProbeMapping(gl);
    }

    private void DrawUvRemappedOutput(OpenGL gl, AdvancedOutputModule advanced, MappingModule mapping)
    {
        if (!EnsureMasterComposition(gl, mapping) || !EnsureUvLookupMap(gl, advanced) ||
            !EnsureCompositionOutput(gl)) return;

        var previous = new int[1];
        gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, previous);
        try
        {
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, _compositionFbo[0]);
            gl.Viewport(0, 0, _compositionW, _compositionH);
            gl.Disable(OpenGL.GL_SCISSOR_TEST);
            gl.ClearColor(0f, 0f, 0f, 0f);
            gl.Clear(OpenGL.GL_COLOR_BUFFER_BIT);
            DrawUvRemapPass(gl, advanced);
            DrawIndependentOutputSlices(gl, advanced, mapping);
            LastCompositionFrame++;
        }
        finally
        {
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, (uint)previous[0]);
            gl.Viewport(0, 0, _screenW > 0 ? _screenW : ViewportWidth,
                _screenH > 0 ? _screenH : ViewportHeight);
        }

        DrawCompositionPresent(gl);
        if (advanced.TestCardEnabled) DrawAdvancedTestCard(gl);
    }

    private void DrawUvRemapPass(OpenGL gl, AdvancedOutputModule advanced)
    {

        gl.UseProgram(_remapProgram);
        gl.ActiveTexture(OpenGL.GL_TEXTURE0);
        gl.Enable(OpenGL.GL_TEXTURE_2D);
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, _masterTex[0]);
        gl.ActiveTexture(OpenGL.GL_TEXTURE1);
        gl.Enable(OpenGL.GL_TEXTURE_2D);
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, _masterTex[0]);
        gl.ActiveTexture(OpenGL.GL_TEXTURE2);
        gl.Enable(OpenGL.GL_TEXTURE_2D);
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, _uvLookupTex[0]);
        gl.Uniform1(_uRemapVideo, 0);
        gl.Uniform1(_uRemapVideoUv, 1);
        gl.Uniform1(_uRemapLookup, 2);
        gl.Uniform1(_uRemapNv12, 0f);

        gl.Begin(OpenGL.GL_QUADS);
        gl.TexCoord(0f, 0f); gl.Vertex(-1f, -1f);
        gl.TexCoord(1f, 0f); gl.Vertex(1f, -1f);
        gl.TexCoord(1f, 1f); gl.Vertex(1f, 1f);
        gl.TexCoord(0f, 1f); gl.Vertex(-1f, 1f);
        gl.End();

        gl.ActiveTexture(OpenGL.GL_TEXTURE2); gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
        gl.ActiveTexture(OpenGL.GL_TEXTURE1); gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
        gl.ActiveTexture(OpenGL.GL_TEXTURE0); gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
        gl.UseProgram(0);
    }

    private bool EnsureCompositionOutput(OpenGL gl)
    {
        if (_compositionFailed || ViewportWidth <= 0 || ViewportHeight <= 0) return false;
        if (_compositionFbo[0] != 0 && _compositionW == ViewportWidth && _compositionH == ViewportHeight)
            return true;

        var restore = new int[1];
        gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, restore);
        try
        {
            DeleteCompositionOutput(gl);
            gl.GenTextures(1, _compositionTex);
            gl.GenFramebuffersEXT(1, _compositionFbo);
            gl.BindTexture(OpenGL.GL_TEXTURE_2D, _compositionTex[0]);
            gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_MIN_FILTER, OpenGL.GL_LINEAR);
            gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_MAG_FILTER, OpenGL.GL_LINEAR);
            gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_WRAP_S, OpenGL.GL_CLAMP_TO_EDGE);
            gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_WRAP_T, OpenGL.GL_CLAMP_TO_EDGE);
            gl.TexImage2D(OpenGL.GL_TEXTURE_2D, 0, OpenGL.GL_RGBA, ViewportWidth, ViewportHeight, 0,
                OpenGL.GL_RGBA, OpenGL.GL_UNSIGNED_BYTE, IntPtr.Zero);
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, _compositionFbo[0]);
            gl.FramebufferTexture2DEXT(OpenGL.GL_FRAMEBUFFER_EXT, OpenGL.GL_COLOR_ATTACHMENT0_EXT,
                OpenGL.GL_TEXTURE_2D, _compositionTex[0], 0);
            var status = gl.CheckFramebufferStatusEXT(OpenGL.GL_FRAMEBUFFER_EXT);
            if (status != OpenGL.GL_FRAMEBUFFER_COMPLETE_EXT)
            {
                _logger.Warn($"[Render] composition output FBO incomplete (status=0x{status:X})");
                DeleteCompositionOutput(gl);
                _compositionFailed = true;
                return false;
            }
            _compositionW = ViewportWidth;
            _compositionH = ViewportHeight;
            return true;
        }
        catch (Exception ex)
        {
            _logger.Warn($"[Render] composition output FBO setup failed: {ex.Message}");
            DeleteCompositionOutput(gl);
            _compositionFailed = true;
            return false;
        }
        finally
        {
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, (uint)restore[0]);
            gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
        }
    }

    /// <summary>Present the composition texture with the OUTPUT TRANSFORM
    /// applied — scale/offset live in backbuffer space and affect every path
    /// (normal, advanced non-remap, UV remap) uniformly at the final blit.</summary>
    private void DrawCompositionPresent(OpenGL gl)
    {
        var vw = _screenW > 0 ? _screenW : ViewportWidth;
        var vh = _screenH > 0 ? _screenH : ViewportHeight;
        if (!OutputTransformIsIdentity && _compositionTex[0] != 0)
        {
            // Full transform (scale/offset/rotation/mirror/crop) in vertex
            // space — the quad itself carries the transform, so GL clips at
            // the backbuffer and no scissor state is needed.
            DrawOutputTransformed(gl, _compositionTex[0], vw, vh);
            DrawMasterDimmer(gl);
            return;
        }

        // Identity transform: aspect-fit the composition into the backbuffer
        // when the program resolution's aspect differs from the window's.
        var fit = _compositionFrameActive && _compositionW > 1 && _compositionH > 1
            ? FitAspectRect(vw, vh, _compositionW, _compositionH) : null;
        if (fit.HasValue)
        {
            var f = fit!.Value;
            gl.Viewport(f.X, f.Y, f.W, f.H);
        }
        DrawCompositionTexture(gl);
        DrawMasterDimmer(gl);
        if (fit.HasValue)
        {
            gl.Viewport(0, 0, vw, vh);
            gl.MatrixMode(OpenGL.GL_PROJECTION);
            gl.LoadIdentity();
            gl.MatrixMode(OpenGL.GL_MODELVIEW);
            gl.LoadIdentity();
        }
    }

    /// <summary>
    /// Blit a composition-space texture through the whole output transform
    /// (scale, offset, rotation, mirror, crop) in vertex space. vw/vh are the
    /// TARGET's pixel dimensions in GL bottom-up coords — works identically
    /// for the backbuffer, the master preview FBO and the program-out FBO,
    /// which is what keeps preview, local output, program-out and recording
    /// coherent under the same transform.
    /// </summary>
    private void DrawOutputTransformed(OpenGL gl, uint tex, int vw, int vh)
    {
        if (vw <= 0 || vh <= 0) return;
        // Route through the composite program when available: it is the same
        // shader path DrawFullscreenTexture uses for the identity blit, so the
        // transformed present stays pixel-identical in behavior (fixed-function
        // fallback kept for contexts where the program failed to build).
        var useShader = _compositeProgram != 0;
        gl.UseProgram(useShader ? _compositeProgram : 0);
        gl.ActiveTexture(OpenGL.GL_TEXTURE0);
        gl.Enable(OpenGL.GL_TEXTURE_2D);
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, tex);
        if (useShader)
        {
            gl.Uniform1(_uCompTex, 0);
            gl.Uniform1(_uCompAlpha, 1f);
        }
        else
        {
            gl.Color(1f, 1f, 1f, 1f);
        }

        var cx = vw * 0.5;
        var cy = vh * 0.5;
        var w = vw * _outScale;
        var h = vh * _outScale;
        var x0 = cx - w * 0.5 + _outOffX * vw;
        var y0 = cy - h * 0.5 + _outOffY * vh;
        var x1 = x0 + w;
        var y1 = y0 + h;

        // Crop window in texture space (v: 0=bottom of FBO, 1=top).
        var u0 = _outCropL; var u1 = 1.0 - _outCropR;
        var v0 = _outCropB; var v1 = 1.0 - _outCropT;
        if (_outMirrorX) (u0, u1) = (u1, u0);
        if (_outMirrorY) (v0, v1) = (v1, v0);

        var rad = _outRotDeg * Math.PI / 180.0;
        var cos = Math.Cos(rad);
        var sin = Math.Sin(rad);

        // GL_QUADS order: bottom-left, bottom-right, top-right, top-left.
        Span<(double X, double Y)> corners = stackalloc (double, double)[4];
        corners[0] = (x0, y0); corners[1] = (x1, y0); corners[2] = (x1, y1); corners[3] = (x0, y1);
        ReadOnlySpan<(double U, double V)> uvs = stackalloc (double, double)[4]
            { (u0, v0), (u1, v0), (u1, v1), (u0, v1) };

        gl.Begin(OpenGL.GL_QUADS);
        for (var i = 0; i < 4; i++)
        {
            var (px, py) = corners[i];
            var dx = px - cx;
            var dy = py - cy;
            var rx = cx + dx * cos - dy * sin;
            var ry = cy + dx * sin + dy * cos;
            var (uu, vv) = uvs[i];
            gl.TexCoord((float)uu, (float)vv);
            gl.Vertex((float)(rx / cx - 1.0), (float)(ry / cy - 1.0));
        }
        gl.End();
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
        gl.Color(1f, 1f, 1f, 1f);
    }

    /// <summary>Largest centered rect of the composition's aspect inside the
    /// backbuffer; null when aspects already match (plain stretch is fine).</summary>
    private static (int X, int Y, int W, int H)? FitAspectRect(int sw, int sh, int cw, int ch)
    {
        if (sw <= 0 || sh <= 0 || cw <= 0 || ch <= 0) return null;
        var compAspect = (double)cw / ch;
        var screenAspect = (double)sw / sh;
        if (Math.Abs(compAspect - screenAspect) < 0.001) return null;
        int w, h;
        if (compAspect > screenAspect) { w = sw; h = (int)Math.Round(sw / compAspect); }
        else { h = sh; w = (int)Math.Round(sh * compAspect); }
        return ((sw - w) / 2, (sh - h) / 2, w, h);
    }

    private void DrawCompositionTexture(OpenGL gl)
    {
        gl.UseProgram(0);
        gl.Enable(OpenGL.GL_TEXTURE_2D);
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, _compositionTex[0]);
        gl.Begin(OpenGL.GL_QUADS);
        gl.TexCoord(0f, 0f); gl.Vertex(-1f, -1f);
        gl.TexCoord(1f, 0f); gl.Vertex(1f, -1f);
        gl.TexCoord(1f, 1f); gl.Vertex(1f, 1f);
        gl.TexCoord(0f, 1f); gl.Vertex(-1f, 1f);
        gl.End();
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
    }

    /// <summary>Black overlay at final present — dims toward black (the safe
    /// VJ behavior), leaving composition/recorder/NDI frames untouched.</summary>
    private void DrawMasterDimmer(OpenGL gl)
    {
        if (MasterDimmer >= 0.999f) return;
        gl.Disable(OpenGL.GL_TEXTURE_2D);
        gl.Color(0f, 0f, 0f, 1f - MasterDimmer);
        gl.Begin(OpenGL.GL_QUADS);
        gl.Vertex(-1f, -1f);
        gl.Vertex(1f, -1f);
        gl.Vertex(1f, 1f);
        gl.Vertex(-1f, 1f);
        gl.End();
        gl.Color(1f, 1f, 1f, 1f);
        gl.Enable(OpenGL.GL_TEXTURE_2D);
    }

    private void DeleteCompositionOutput(OpenGL gl)
    {
        if (_compositionFbo[0] != 0)
        {
            gl.DeleteFramebuffersEXT(1, _compositionFbo);
            _compositionFbo[0] = 0;
        }
        if (_compositionTex[0] != 0)
        {
            gl.DeleteTextures(1, _compositionTex);
            _compositionTex[0] = 0;
        }
        _compositionW = 0;
        _compositionH = 0;
        if (_thumbFbo[0] != 0) { gl.DeleteFramebuffersEXT(1, _thumbFbo); _thumbFbo[0] = 0; }
        if (_thumbTex[0] != 0) { gl.DeleteTextures(1, _thumbTex); _thumbTex[0] = 0; }
        if (_shaderThumbCard[0] != 0) { gl.DeleteTextures(1, _shaderThumbCard); _shaderThumbCard[0] = 0; }
    }

    private bool TryBeginComposition(OpenGL gl, out uint previousFbo)
    {
        previousFbo = 0;
        if (!EnsureCompositionOutput(gl)) return false;
        var previous = new int[1];
        gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, previous);
        previousFbo = (uint)previous[0];
        gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, _compositionFbo[0]);
        gl.Viewport(0, 0, _compositionW, _compositionH);
        gl.Disable(OpenGL.GL_SCISSOR_TEST);
        gl.ClearColor(0f, 0f, 0f, 0f);
        gl.Clear(OpenGL.GL_COLOR_BUFFER_BIT);
        gl.MatrixMode(OpenGL.GL_PROJECTION);
        gl.LoadIdentity();
        gl.MatrixMode(OpenGL.GL_MODELVIEW);
        gl.LoadIdentity();
        LastCompositionFrame++;
        return true;
    }

    /// <summary>
    /// Fills the PREVIEW target once per frame. Default: mirror the committed
    /// composition (see <see cref="MirrorCompositionToMaster"/>). While the
    /// operator auditions a non-active scene (<see cref="SceneModule.PreviewDiverges"/>),
    /// PREVIEW instead renders that scene's own layers + generative + shader —
    /// Arena "on deck" semantics: the monitor shows what is being prepared,
    /// never what is on program, and never leaks into COMPOSITION/outputs.
    /// </summary>
    private void MirrorOrRenderPreview(OpenGL gl)
    {
        if (_scenes?.PreviewDiverges == true) RenderAuditionPreview(gl);
        else MirrorCompositionToMaster(gl);
    }

    /// <summary>
    /// Renders the audition scene into the master/preview FBO: resolved
    /// <see cref="SceneModule.EditingLayers"/> (media + per-layer generative
    /// clips via <see cref="DrawSceneLayer"/>) plus the global generative and
    /// shader overlays, matching the scene-program feed used by
    /// <see cref="EnsureMasterComposition"/>. Feedback generative modes work
    /// here because they share the global ping-pong pair — only per-layer
    /// feedback remains unsupported (Fatia B).
    /// </summary>
    private void RenderAuditionPreview(OpenGL gl)
    {
        var scenes = _scenes;
        if (scenes == null || !EnsureMasterTarget(gl)) return;
        var previous = new int[1];
        gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, previous);
        try
        {
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, _masterFbo[0]);
            gl.Viewport(0, 0, _masterW, _masterH);
            gl.Disable(OpenGL.GL_SCISSOR_TEST);
            gl.ClearColor(0f, 0f, 0f, 0f);
            gl.Clear(OpenGL.GL_COLOR_BUFFER_BIT);
            gl.MatrixMode(OpenGL.GL_PROJECTION);
            gl.LoadIdentity();
            gl.MatrixMode(OpenGL.GL_MODELVIEW);
            gl.LoadIdentity();
            var editIndex = scenes.EditingSceneIndex;
            DrawMediaFor(gl, scenes.EditingLayers, false);
            if (_generative is { Enabled: true } genAudition)
            {
                var seedOffset = genAudition.RequiresFeedback ? 0 : 97;
                TimePass("gen-aud", () => DrawGenerative(gl, genAudition, seedOffset, scenes.GenModeForScene(editIndex)));
            }
            if (_shader is { Enabled: true } shaderAudition) TimePass("shader-aud", () => DrawShader(gl, shaderAudition));
            LastPreviewMirrorFrame = LastCompositionFrame;
        }
        finally
        {
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, (uint)previous[0]);
            gl.Viewport(0, 0, ViewportWidth, ViewportHeight);
            gl.MatrixMode(OpenGL.GL_PROJECTION);
            gl.LoadIdentity();
            gl.MatrixMode(OpenGL.GL_MODELVIEW);
            gl.LoadIdentity();
        }
    }

    /// <summary>
    /// Copies the finished composition frame into the PREVIEW target
    /// (<see cref="RenderViewport.Preview"/>). PREVIEW is not a second
    /// composition: it is a non-committed projection of the same render graph,
    /// so it must show the frame the composition pass just produced — never a
    /// convenience feed. Called once per frame on every path that fills
    /// <c>_compositionFbo</c>.
    /// </summary>
    private void MirrorCompositionToMaster(OpenGL gl)
    {
        if (!EnsureMasterTarget(gl) || _compositionTex[0] == 0) return;
        var previous = new int[1];
        gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, previous);
        try
        {
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, _masterFbo[0]);
            gl.Viewport(0, 0, _masterW, _masterH);
            gl.Disable(OpenGL.GL_SCISSOR_TEST);
            gl.ClearColor(0f, 0f, 0f, 0f);
            gl.Clear(OpenGL.GL_COLOR_BUFFER_BIT);
            gl.MatrixMode(OpenGL.GL_PROJECTION);
            gl.LoadIdentity();
            gl.MatrixMode(OpenGL.GL_MODELVIEW);
            gl.LoadIdentity();
            // Mirror what the outputs actually show: the transform is
            // normalized, so it applies identically at master resolution —
            // preview, local present, program-out and recording stay
            // coherent even under supersample/program-out res changes.
            if (OutputTransformIsIdentity)
                DrawFullscreenTexture(gl, _compositionTex[0], 1f);
            else
                DrawOutputTransformed(gl, _compositionTex[0], _masterW, _masterH);
            LastPreviewMirrorFrame = LastCompositionFrame;
        }
        finally
        {
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, (uint)previous[0]);
            gl.Viewport(0, 0, ViewportWidth, ViewportHeight);
            gl.MatrixMode(OpenGL.GL_PROJECTION);
            gl.LoadIdentity();
            gl.MatrixMode(OpenGL.GL_MODELVIEW);
            gl.LoadIdentity();
        }
    }

    private bool EnsureMasterTarget(OpenGL gl)
    {
        if (_masterFailed || !_compositeReady || ViewportWidth <= 0 || ViewportHeight <= 0) return false;
        if (_masterFbo[0] == 0 || _masterW != ViewportWidth || _masterH != ViewportHeight)
        {
            var restore = new int[1];
            gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, restore);
            try
            {
                DeleteMasterComposition(gl);
                gl.GenTextures(1, _masterTex);
                gl.GenFramebuffersEXT(1, _masterFbo);
                gl.BindTexture(OpenGL.GL_TEXTURE_2D, _masterTex[0]);
                gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_MIN_FILTER, OpenGL.GL_LINEAR);
                gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_MAG_FILTER, OpenGL.GL_LINEAR);
                gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_WRAP_S, OpenGL.GL_CLAMP_TO_EDGE);
                gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_WRAP_T, OpenGL.GL_CLAMP_TO_EDGE);
                gl.TexImage2D(OpenGL.GL_TEXTURE_2D, 0, OpenGL.GL_RGBA, ViewportWidth, ViewportHeight, 0,
                    OpenGL.GL_RGBA, OpenGL.GL_UNSIGNED_BYTE, IntPtr.Zero);
                gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, _masterFbo[0]);
                gl.FramebufferTexture2DEXT(OpenGL.GL_FRAMEBUFFER_EXT, OpenGL.GL_COLOR_ATTACHMENT0_EXT,
                    OpenGL.GL_TEXTURE_2D, _masterTex[0], 0);
                var status = gl.CheckFramebufferStatusEXT(OpenGL.GL_FRAMEBUFFER_EXT);
                if (status != OpenGL.GL_FRAMEBUFFER_COMPLETE_EXT)
                {
                    _logger.Warn($"[Render] master composition FBO incomplete (status=0x{status:X})");
                    DeleteMasterComposition(gl);
                    _masterFailed = true;
                    return false;
                }

                _masterW = ViewportWidth;
                _masterH = ViewportHeight;
            }
            catch (Exception ex)
            {
                _logger.Warn($"[Render] master composition FBO setup failed: {ex.Message}");
                DeleteMasterComposition(gl);
                _masterFailed = true;
                return false;
            }
            finally
            {
                gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, (uint)restore[0]);
                gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
            }
        }
        return true;
    }

    private bool EnsureMasterComposition(OpenGL gl, MappingModule mapping)
    {
        if (!EnsureMasterTarget(gl)) return false;

        var previous = new int[1];
        gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, previous);
        try
        {
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, _masterFbo[0]);
            gl.Viewport(0, 0, _masterW, _masterH);
            gl.Disable(OpenGL.GL_SCISSOR_TEST);
            gl.ClearColor(0f, 0f, 0f, 0f);
            gl.Clear(OpenGL.GL_COLOR_BUFFER_BIT);
            gl.MatrixMode(OpenGL.GL_PROJECTION);
            gl.LoadIdentity();
            gl.MatrixMode(OpenGL.GL_MODELVIEW);
            gl.LoadIdentity();
            // The remap feed is the scene program (layers + generative +
            // shader) so the console layer controls stay live on this path.
            // Surface feeds remain as fallback for scenes without layers.
            var sceneLayers = _scenes?.Layers;
            if (sceneLayers is { Count: > 0 })
            {
                DrawMediaFor(gl, sceneLayers, false);
            }
            else
            {
                var drewFeed = false;
                foreach (var layer in mapping.Layers)
                {
                    if (!layer.Data.Visible || layer.Data.Opacity <= 0.001) continue;
                    DrawLayer(gl, layer.Source, (float)layer.Data.Opacity);
                    drewFeed = true;
                }
                if (!drewFeed) DrawMediaFor(gl, null, false);
            }
            if (_generative is { Enabled: true } genMaster) TimePass("gen-master", () => DrawGenerative(gl, genMaster));
            if (_shader is { Enabled: true } shaderMaster) TimePass("shader-master", () => DrawShader(gl, shaderMaster));
            return true;
        }
        finally
        {
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, (uint)previous[0]);
            gl.Viewport(0, 0, ViewportWidth, ViewportHeight);
            gl.MatrixMode(OpenGL.GL_PROJECTION);
            gl.LoadIdentity();
            gl.MatrixMode(OpenGL.GL_MODELVIEW);
            gl.LoadIdentity();
        }
    }

    private void DeleteMasterComposition(OpenGL gl)
    {
        if (_masterFbo[0] != 0)
        {
            gl.DeleteFramebuffersEXT(1, _masterFbo);
            _masterFbo[0] = 0;
        }
        if (_masterTex[0] != 0)
        {
            gl.DeleteTextures(1, _masterTex);
            _masterTex[0] = 0;
        }
        _masterW = 0;
        _masterH = 0;
    }

    private bool EnsureUvLookupMap(OpenGL gl, AdvancedOutputModule advanced)
    {
        if (_uvLookupFailed || !_uvBakeReady || ViewportWidth <= 0 || ViewportHeight <= 0) return false;
        if (_uvLookupFbo[0] != 0 && _uvLookupW == ViewportWidth && _uvLookupH == ViewportHeight &&
            _uvLookupRevision == advanced.BakeRevision) return true;

        var restore = new int[1];
        gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, restore);
        try
        {
            DeleteUvLookupMap(gl);
            gl.GenTextures(1, _uvLookupTex);
            gl.GenFramebuffersEXT(1, _uvLookupFbo);
            gl.BindTexture(OpenGL.GL_TEXTURE_2D, _uvLookupTex[0]);
            gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_MIN_FILTER, OpenGL.GL_NEAREST);
            gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_MAG_FILTER, OpenGL.GL_NEAREST);
            gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_WRAP_S, OpenGL.GL_CLAMP_TO_EDGE);
            gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_WRAP_T, OpenGL.GL_CLAMP_TO_EDGE);
            gl.TexImage2D(OpenGL.GL_TEXTURE_2D, 0, 0x8814, ViewportWidth, ViewportHeight, 0,
                OpenGL.GL_RGBA, 0x1406, IntPtr.Zero);
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, _uvLookupFbo[0]);
            gl.FramebufferTexture2DEXT(OpenGL.GL_FRAMEBUFFER_EXT, OpenGL.GL_COLOR_ATTACHMENT0_EXT,
                OpenGL.GL_TEXTURE_2D, _uvLookupTex[0], 0);
            var status = gl.CheckFramebufferStatusEXT(OpenGL.GL_FRAMEBUFFER_EXT);
            if (status != OpenGL.GL_FRAMEBUFFER_COMPLETE_EXT)
            {
                _logger.Warn($"[Render] UV lookup FBO incomplete (status=0x{status:X})");
                DeleteUvLookupMap(gl);
                _uvLookupFailed = true;
                return false;
            }

            gl.Viewport(0, 0, ViewportWidth, ViewportHeight);
            gl.Disable(OpenGL.GL_BLEND);
            gl.ClearColor(0f, 0f, 0f, 0f);
            gl.Clear(OpenGL.GL_COLOR_BUFFER_BIT);
            gl.UseProgram(_uvBakeProgram);
            foreach (var screen in advanced.Settings.Screens)
            {
                foreach (var slice in screen.Slices)
                {
                    if (!slice.Visible || slice.Opacity <= 0.001 || slice.OutputQuad.Count != 4) continue;
                    // Independent-source slices are drawn by
                    // DrawIndependentOutputSlices after the remap pass — they
                    // must not claim lookup pixels (that would show the
                    // program feed underneath their own media).
                    if (AdvancedOutputModule.SliceUsesIndependentSource(slice)) continue;
                    var mask = slice.Mask;
                    var maskOn = mask is { Enabled: true } && mask.Polygon is { Count: >= 3 };
                    var maskRect = maskOn
                        ? MaskBounds(mask!)
                        : (Left: 0.0, Top: 0.0, Right: 1.0, Bottom: 1.0);
                    gl.Uniform4(_uBakeMask, (float)maskRect.Left, (float)maskRect.Top,
                        (float)maskRect.Right, (float)maskRect.Bottom);
                    gl.Uniform1(_uBakeMaskMode, maskOn ? 2f : 0f);
                    SetMaskPolygonUniforms(gl, _uBakePolyCount, _uBakePoly, maskOn ? mask!.Polygon : null);
                    gl.Uniform1(_uBakeFeather, (float)Math.Clamp(mask?.Feather ?? 0.0, 0.0, 1.0));
                    gl.Uniform1(_uBakeSliceAlpha, (float)Math.Clamp(slice.Opacity, 0.0, 1.0));
                    DrawUvLookupSlice(gl, slice, slice.InputRect);
                }
            }
            gl.UseProgram(0);
            gl.Enable(OpenGL.GL_BLEND);
            _uvLookupW = ViewportWidth;
            _uvLookupH = ViewportHeight;
            _uvLookupRevision = advanced.BakeRevision;
            return true;
        }
        catch (Exception ex)
        {
            _logger.Warn($"[Render] UV lookup setup failed: {ex.Message}");
            DeleteUvLookupMap(gl);
            _uvLookupFailed = true;
            return false;
        }
        finally
        {
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, (uint)restore[0]);
            gl.Viewport(0, 0, ViewportWidth, ViewportHeight);
            gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
        }
    }

    private static void DrawUvLookupSlice(OpenGL gl, AdvancedSliceData slice, AdvancedRect rect)
    {
        var mesh = slice.OutputMesh;
        var columns = mesh?.Columns ?? 0;
        var rows = mesh?.Rows ?? 0;
        var vertices = mesh?.Vertices;
        var hasMesh = columns >= 2 && rows >= 2 && vertices is { Count: >= 4 } &&
                      vertices.Count >= columns * rows;

        gl.Begin(OpenGL.GL_QUADS);
        if (!hasMesh)
        {
            EmitUvLookupVertex(gl, slice.OutputQuad[0], 0.0, 0.0, rect.X, rect.Y);
            EmitUvLookupVertex(gl, slice.OutputQuad[1], 1.0, 0.0, rect.X + rect.Width, rect.Y);
            EmitUvLookupVertex(gl, slice.OutputQuad[2], 1.0, 1.0, rect.X + rect.Width, rect.Y + rect.Height);
            EmitUvLookupVertex(gl, slice.OutputQuad[3], 0.0, 1.0, rect.X, rect.Y + rect.Height);
            gl.End();
            return;
        }

        var smooth = mesh?.Smooth == true;
        var sub = smooth ? MeshSmoothSubdivisions : 1;
        for (var row = 0; row < rows - 1; row++)
        {
            for (var column = 0; column < columns - 1; column++)
            {
                for (var sy = 0; sy < sub; sy++)
                {
                    for (var sx = 0; sx < sub; sx++)
                    {
                        var u0 = (column + (double)sx / sub) / (columns - 1);
                        var v0 = (row + (double)sy / sub) / (rows - 1);
                        var u1 = (column + (double)(sx + 1) / sub) / (columns - 1);
                        var v1 = (row + (double)(sy + 1) / sub) / (rows - 1);
                        EmitUvLookupMeshVertex(gl, slice.OutputQuad,
                            SampleMeshPoint(vertices!, columns, rows, u0, v0, smooth), rect);
                        EmitUvLookupMeshVertex(gl, slice.OutputQuad,
                            SampleMeshPoint(vertices!, columns, rows, u1, v0, smooth), rect);
                        EmitUvLookupMeshVertex(gl, slice.OutputQuad,
                            SampleMeshPoint(vertices!, columns, rows, u1, v1, smooth), rect);
                        EmitUvLookupMeshVertex(gl, slice.OutputQuad,
                            SampleMeshPoint(vertices!, columns, rows, u0, v1, smooth), rect);
                    }
                }
            }
        }
        gl.End();
    }

    /// <summary>Max vertices a slice mask polygon can carry into the shaders.</summary>
    private const int MaskPolyMax = 32;

    /// <summary>Micro-quads per mesh cell when Smooth (Catmull-Rom) is enabled — bake-time only.</summary>
    private const int MeshSmoothSubdivisions = 6;

    /// <summary>
    /// Samples the mesh control grid at global (u, v) in 0..1. Linear mode reads
    /// the cell's four vertices; smooth mode evaluates a tensor-product
    /// Catmull-Rom patch through the 4x4 neighborhood (clamped borders), the
    /// same curve family Zmaper/NawsMapper use for "smooth" mesh warps.
    /// </summary>
    private static AdvancedPoint SampleMeshPoint(IReadOnlyList<AdvancedPoint> vertices,
        int columns, int rows, double u, double v, bool smooth)
    {
        if (!smooth)
        {
            var cx = Math.Clamp(u * (columns - 1), 0, columns - 1.001);
            var cy = Math.Clamp(v * (rows - 1), 0, rows - 1.001);
            var x0 = (int)cx;
            var y0 = (int)cy;
            var fx = cx - x0;
            var fy = cy - y0;
            var p00 = vertices[y0 * columns + x0];
            var p10 = vertices[y0 * columns + Math.Min(x0 + 1, columns - 1)];
            var p01 = vertices[Math.Min(y0 + 1, rows - 1) * columns + x0];
            var p11 = vertices[Math.Min(y0 + 1, rows - 1) * columns + Math.Min(x0 + 1, columns - 1)];
            return new AdvancedPoint
            {
                X = (p00.X + (p10.X - p00.X) * fx) + (((p01.X + (p11.X - p01.X) * fx) - (p00.X + (p10.X - p00.X) * fx)) * fy),
                Y = (p00.Y + (p10.Y - p00.Y) * fx) + (((p01.Y + (p11.Y - p01.Y) * fx) - (p00.Y + (p10.Y - p00.Y) * fx)) * fy)
            };
        }

        var fu = Math.Clamp(u, 0, 1) * (columns - 1);
        var fv = Math.Clamp(v, 0, 1) * (rows - 1);
        var ix = Math.Clamp((int)Math.Floor(fu), 0, columns - 2);
        var iy = Math.Clamp((int)Math.Floor(fv), 0, rows - 2);
        var sx = fu - ix;
        var sy = fv - iy;

        // Interpolate along columns for the 4 surrounding rows, then along rows.
        Span<double> px = stackalloc double[8];
        Span<double> py = stackalloc double[8];
        for (var r = -1; r <= 2; r++)
        {
            var row = Math.Clamp(iy + r, 0, rows - 1);
            var x = CatmullRom(
                vertices[row * columns + Math.Clamp(ix - 1, 0, columns - 1)].X,
                vertices[row * columns + ix].X,
                vertices[row * columns + Math.Min(ix + 1, columns - 1)].X,
                vertices[row * columns + Math.Min(ix + 2, columns - 1)].X, sx);
            var y = CatmullRom(
                vertices[row * columns + Math.Clamp(ix - 1, 0, columns - 1)].Y,
                vertices[row * columns + ix].Y,
                vertices[row * columns + Math.Min(ix + 1, columns - 1)].Y,
                vertices[row * columns + Math.Min(ix + 2, columns - 1)].Y, sx);
            px[r + 1] = x;
            py[r + 1] = y;
        }
        return new AdvancedPoint
        {
            X = CatmullRom(px[0], px[1], px[2], px[3], sy),
            Y = CatmullRom(py[0], py[1], py[2], py[3], sy)
        };
    }

    private static double CatmullRom(double p0, double p1, double p2, double p3, double t)
        => 0.5 * ((2.0 * p1) + (-p0 + p2) * t + (2.0 * p0 - 5.0 * p1 + 4.0 * p2 - p3) * t * t
                  + (-p0 + 3.0 * p1 - 3.0 * p2 + p3) * t * t * t);

    private static void EmitUvLookupMeshVertex(OpenGL gl, IReadOnlyList<AdvancedPoint> quad,
        AdvancedPoint uv, AdvancedRect rect)
    {
        var point = BilinearQuadPoint(quad, uv.X, uv.Y);
        EmitUvLookupVertex(gl, point, uv.X, uv.Y, rect.X + uv.X * rect.Width, rect.Y + uv.Y * rect.Height);
    }

    private static void EmitUvLookupVertex(OpenGL gl, AdvancedPoint output,
        double sliceU, double sliceV, double u, double v)
    {
        gl.Color((float)sliceU, (float)sliceV, 0f, 1f);
        gl.TexCoord((float)u, (float)v);
        gl.Vertex((float)(output.X * 2 - 1), (float)(1 - output.Y * 2));
    }

    private static AdvancedPoint BilinearQuadPoint(IReadOnlyList<AdvancedPoint> quad, double u, double v)
    {
        var topX = quad[0].X + (quad[1].X - quad[0].X) * u;
        var topY = quad[0].Y + (quad[1].Y - quad[0].Y) * u;
        var bottomX = quad[3].X + (quad[2].X - quad[3].X) * u;
        var bottomY = quad[3].Y + (quad[2].Y - quad[3].Y) * u;
        return new AdvancedPoint
        {
            X = topX + (bottomX - topX) * v,
            Y = topY + (bottomY - topY) * v
        };
    }

    private void DeleteUvLookupMap(OpenGL gl)
    {
        if (_uvLookupFbo[0] != 0) { gl.DeleteFramebuffersEXT(1, _uvLookupFbo); _uvLookupFbo[0] = 0; }
        if (_uvLookupTex[0] != 0) { gl.DeleteTextures(1, _uvLookupTex); _uvLookupTex[0] = 0; }
        _uvLookupW = 0;
        _uvLookupH = 0;
        _uvLookupRevision = -1;
    }

    private void DrawAdvancedOutput(OpenGL gl, AdvancedOutputModule advanced, MappingModule mapping)
    {
        var fallback = FindFirstVisibleMappingLayer(mapping);
        if (fallback == null) return;
        foreach (var screen in advanced.Settings.Screens)
        {
            foreach (var slice in screen.Slices)
            {
                if (!slice.Visible || slice.Opacity <= 0.001 || slice.OutputQuad.Count != 4) continue;
                var source = AdvancedOutputModule.SliceUsesIndependentSource(slice)
                    ? FindMappingLayer(mapping, slice.SourceSurfaceId) ?? fallback
                    : fallback;
                DrawAdvancedSlice(gl, slice, source.Source, (float)slice.Opacity);
            }
        }

        if (advanced.TestCardEnabled) DrawAdvancedTestCard(gl);
    }

    /// <summary>
    /// Slices with source_mode="surface" draw their own mapping-surface media
    /// on top of the UV-remap result — the independent-source path that lets
    /// each mapping cell show different content (video-wall style) while the
    /// rest of the frame still comes from the scene program lookup.
    /// Runs inside the composition FBO right after the remap pass.
    /// Limitation: mesh warp does not apply here (homography quad only).
    /// </summary>
    private void DrawIndependentOutputSlices(OpenGL gl, AdvancedOutputModule advanced, MappingModule mapping)
    {
        var fallback = FindFirstVisibleMappingLayer(mapping);
        if (fallback == null) return;
        foreach (var screen in advanced.Settings.Screens)
        {
            foreach (var slice in screen.Slices)
            {
                if (!AdvancedOutputModule.SliceUsesIndependentSource(slice) ||
                    !slice.Visible || slice.Opacity <= 0.001 || slice.OutputQuad.Count != 4) continue;
                var source = FindMappingLayer(mapping, slice.SourceSurfaceId) ?? fallback;
                DrawAdvancedSlice(gl, slice, source.Source, (float)slice.Opacity);
            }
        }
    }

    private static MappingLayer? FindFirstVisibleMappingLayer(MappingModule mapping)
    {
        foreach (var layer in mapping.Layers)
        {
            if (layer.Data.Visible && layer.Data.Opacity > 0.001 && layer.Source != null)
                return layer;
        }

        return null;
    }

    private static MappingLayer? FindMappingLayer(MappingModule mapping, string sourceSurfaceId)
    {
        if (string.IsNullOrWhiteSpace(sourceSurfaceId)) return null;
        foreach (var layer in mapping.Layers)
        {
            if (string.Equals(layer.Data.Id, sourceSurfaceId, StringComparison.OrdinalIgnoreCase) &&
                layer.Data.Visible && layer.Data.Opacity > 0.001 && layer.Source != null)
                return layer;
        }

        return null;
    }

    private void DrawAdvancedSlice(OpenGL gl, AdvancedSliceData slice, IMediaSource src, float alpha)
    {
        var tex = GetOrCreateTexture(src);
        EnsureTextureData(gl, tex, src);
        if (tex.W <= 0 || tex.H <= 0 || !_mappingReady ||
            !AdvancedOutputMath.TryComputeInverseHomography(slice.OutputQuad, out var hInv)) return;

        gl.UseProgram(_mappingProgram);
        gl.ActiveTexture(OpenGL.GL_TEXTURE0);
        gl.Enable(OpenGL.GL_TEXTURE_2D);
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, tex.Ids[0]);
        gl.ActiveTexture(OpenGL.GL_TEXTURE1);
        gl.Enable(OpenGL.GL_TEXTURE_2D);
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, tex.Nv12 ? tex.Ids[1] : tex.Ids[0]);
        gl.Uniform1(_uMapTex, 0);
        gl.Uniform1(_uMapTexUV, 1);
        gl.Uniform1(_uMapIsNv12, tex.Nv12 ? 1f : 0f);
        if (tex.Nv12)
        {
            gl.Uniform3(_uMapOffset, tex.OffsetR, tex.OffsetG, tex.OffsetB);
            gl.UniformMatrix3(_uMapYuvMatrix, 1, true, tex.Matrix);
        }
        gl.UniformMatrix3(_uMapHInv, 1, true, hInv);
        gl.Uniform1(_uMapAlpha, alpha);
        gl.Uniform4(_uMapInputRect, (float)slice.InputRect.X, (float)slice.InputRect.Y,
            (float)slice.InputRect.Width, (float)slice.InputRect.Height);
        gl.Uniform1(_uMapBrightness, (float)slice.ColorCorrection.Brightness);
        gl.Uniform1(_uMapContrast, (float)slice.ColorCorrection.Contrast);
        gl.Uniform3(_uMapColorRgb, (float)slice.ColorCorrection.Red,
            (float)slice.ColorCorrection.Green, (float)slice.ColorCorrection.Blue);
        var mask = slice.Mask ?? new AdvancedMaskData();
        var maskRect = MaskBounds(mask);
        var maskPoly = mask.Enabled && mask.Polygon is { Count: >= 3 } ? mask.Polygon : null;
        gl.Uniform4(_uMapMask, (float)maskRect.Left, (float)maskRect.Top,
            (float)maskRect.Right, (float)maskRect.Bottom);
        gl.Uniform1(_uMapMaskMode, mask.Enabled ? (maskPoly != null ? 3f : 1f) : 0f);
        SetMaskPolygonUniforms(gl, _uMapPolyCount, _uMapPoly, maskPoly);
        gl.Uniform1(_uMapFeather, (float)Math.Clamp(mask.Feather, 0.0, 1.0));

        gl.Begin(OpenGL.GL_QUADS);
        foreach (var point in slice.OutputQuad)
            gl.Vertex((float)(point.X * 2.0 - 1.0), (float)(1.0 - point.Y * 2.0));
        gl.End();
        gl.ActiveTexture(OpenGL.GL_TEXTURE1);
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
        gl.ActiveTexture(OpenGL.GL_TEXTURE0);
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
        gl.UseProgram(0);
    }

    /// <summary>
    /// Uploads a slice mask polygon (slice-space 0..1) to the maskPoly uniform
    /// array, truncated to <see cref="MaskPolyMax"/> points. Null or degenerate
    /// polygons upload count 0 so the shader falls back to maskRect/maskMode.
    /// </summary>
    private static void SetMaskPolygonUniforms(OpenGL gl, int countLoc, int[] pointLocs,
        IReadOnlyList<AdvancedPoint>? polygon)
    {
        var count = polygon is { Count: >= 3 } ? Math.Min(polygon.Count, MaskPolyMax) : 0;
        gl.Uniform1(countLoc, count);
        for (var i = 0; i < count; i++)
        {
            if (pointLocs[i] < 0) continue;
            gl.Uniform2(pointLocs[i], (float)Math.Clamp(polygon![i].X, 0.0, 1.0),
                (float)Math.Clamp(polygon[i].Y, 0.0, 1.0));
        }
    }

    private static (double Left, double Top, double Right, double Bottom) MaskBounds(AdvancedMaskData mask)
    {
        if (mask.Polygon is not { Count: >= 3 }) return (0, 0, 1, 1);
        var left = mask.Polygon.Min(point => point.X);
        var top = mask.Polygon.Min(point => point.Y);
        var right = mask.Polygon.Max(point => point.X);
        var bottom = mask.Polygon.Max(point => point.Y);
        return (Math.Clamp(left, 0, 1), Math.Clamp(top, 0, 1),
            Math.Clamp(right, 0, 1), Math.Clamp(bottom, 0, 1));
    }

    private static void DrawAdvancedTestCard(OpenGL gl)
    {
        gl.UseProgram(0);
        gl.Disable(OpenGL.GL_TEXTURE_2D);
        gl.Color(1f, 1f, 1f, 0.35f);
        gl.Begin(OpenGL.GL_LINES);
        for (var i = 1; i < 10; i++)
        {
            var p = -1f + i * 0.2f;
            gl.Vertex(p, -1f); gl.Vertex(p, 1f);
            gl.Vertex(-1f, p); gl.Vertex(1f, p);
        }
        gl.End();
        gl.Enable(OpenGL.GL_TEXTURE_2D);
    }

    private void DrawSurface(OpenGL gl, SurfaceData data, IMediaSource src, float alpha)
    {
        var tex = GetOrCreateTexture(src);
        EnsureTextureData(gl, tex, src);
        if (tex.W <= 0 || tex.H <= 0) return;

        if (!_mappingReady || data.Corners.Count != 4 || !TryComputeHomography(data.Corners, out var hInv))
        {
            DrawLayer(gl, src, alpha);
            return;
        }

        gl.UseProgram(_mappingProgram);
        gl.ActiveTexture(OpenGL.GL_TEXTURE0);
        gl.Enable(OpenGL.GL_TEXTURE_2D);
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, tex.Ids[0]);
        gl.ActiveTexture(OpenGL.GL_TEXTURE1);
        gl.Enable(OpenGL.GL_TEXTURE_2D);
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, tex.Nv12 ? tex.Ids[1] : tex.Ids[0]);

        gl.Uniform1(_uMapTex, 0);
        gl.Uniform1(_uMapTexUV, 1);
        gl.Uniform1(_uMapIsNv12, tex.Nv12 ? 1f : 0f);
        if (tex.Nv12)
        {
            gl.Uniform3(_uMapOffset, tex.OffsetR, tex.OffsetG, tex.OffsetB);
            gl.UniformMatrix3(_uMapYuvMatrix, 1, true, tex.Matrix);
        }
        gl.UniformMatrix3(_uMapHInv, 1, true, hInv);
        gl.Uniform1(_uMapAlpha, alpha);
        gl.Uniform4(_uMapInputRect, 0f, 0f, 1f, 1f);
        gl.Uniform1(_uMapBrightness, 1f);
        gl.Uniform1(_uMapContrast, 1f);
        gl.Uniform3(_uMapColorRgb, 1f, 1f, 1f);
        gl.Uniform4(_uMapMask, (float)data.MaskLeft, (float)data.MaskTop,
            (float)data.MaskRight, (float)data.MaskBottom);
        gl.Uniform1(_uMapMaskMode, MaskModeValue(data.MaskMode));
        gl.Uniform1(_uMapPolyCount, 0);
        gl.Uniform1(_uMapFeather, (float)Math.Max(0.0, data.MaskFeather));

        gl.Begin(OpenGL.GL_QUADS);
        foreach (var corner in data.Corners)
            gl.Vertex((float)(corner.X * 2.0 - 1.0), (float)(1.0 - corner.Y * 2.0));
        gl.End();

        gl.ActiveTexture(OpenGL.GL_TEXTURE1);
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
        gl.ActiveTexture(OpenGL.GL_TEXTURE0);
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
        gl.UseProgram(0);
    }

    private static float MaskModeValue(string mode) => mode?.ToLowerInvariant() switch
    {
        "rect" => 1f,
        "ellipse" => 2f,
        _ => 0f
    };

    /// <summary>
    /// Inverse homography NDC -> surface UV. The corners arrive in normalized
    /// screen coordinates (origin top-left, order TL/TR/BR/BL); the unit square
    /// maps (0,0)=TL, (1,0)=TR, (1,1)=BR, (0,1)=BL, matching mask coordinates.
    /// </summary>
    private bool TryComputeHomography(IReadOnlyList<SurfaceCorner> corners, out float[] hInv)
    {
        hInv = _homography;
        var x = new double[4];
        var y = new double[4];
        for (var i = 0; i < 4; i++)
        {
            x[i] = corners[i].X * 2.0 - 1.0;
            y[i] = 1.0 - corners[i].Y * 2.0;
        }

        double x0 = x[0], y0 = y[0], x1 = x[1], y1 = y[1];
        double x2 = x[2], y2 = y[2], x3 = x[3], y3 = y[3];
        var dx1 = x1 - x2;
        var dx2 = x3 - x2;
        var dy1 = y1 - y2;
        var dy2 = y3 - y2;
        var sx = x0 - x1 + x2 - x3;
        var sy = y0 - y1 + y2 - y3;

        double g, h;
        if (Math.Abs(sx) < 1e-9 && Math.Abs(sy) < 1e-9)
        {
            g = 0;
            h = 0;
        }
        else
        {
            var den = dx1 * dy2 - dx2 * dy1;
            if (Math.Abs(den) < 1e-9) return false;
            g = (sx * dy2 - dx2 * sy) / den;
            h = (dx1 * sy - sx * dy1) / den;
        }

        var a = x1 - x0 + g * x1;
        var b = x3 - x0 + h * x3;
        var c = x0;
        var d = y1 - y0 + g * y1;
        var e = y3 - y0 + h * y3;
        var f = y0;

        var det = a * (e - f * h) - b * (d - f * g) + c * (d * h - e * g);
        if (Math.Abs(det) < 1e-12) return false;
        var inv = 1.0 / det;

        hInv[0] = (float)((e - f * h) * inv);
        hInv[1] = (float)((c * h - b) * inv);
        hInv[2] = (float)((b * f - c * e) * inv);
        hInv[3] = (float)((f * g - d) * inv);
        hInv[4] = (float)((a - c * g) * inv);
        hInv[5] = (float)((c * d - a * f) * inv);
        hInv[6] = (float)((d * h - e * g) * inv);
        hInv[7] = (float)((b * g - a * h) * inv);
        hInv[8] = (float)((a * e - b * d) * inv);
        return true;
    }

    private void ProbeMapping(OpenGL gl)
    {
        _probeMappingRequested = false;
        try
        {
            var px = new byte[4];
            gl.ReadPixels(ViewportWidth / 2, ViewportHeight / 2, 1, 1,
                OpenGL.GL_RGBA, OpenGL.GL_UNSIGNED_BYTE, px);
            LastMappingProbe = $"px={px[0]},{px[1]},{px[2]}";
            _logger.Info($"[SMOKE] mapping {LastMappingProbe}");
        }
        catch (Exception ex)
        {
            LastMappingProbe = "error:" + ex.Message;
            _logger.Warn($"[SMOKE] mapping probe failed: {ex.Message}");
        }
    }
}
