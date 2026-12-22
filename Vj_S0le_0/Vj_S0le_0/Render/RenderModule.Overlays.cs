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
    /// Draws the piano's own analyzed camera frame (160x120 grey, flip already
    /// applied in the analysis) into the overlay box. Same texcoord pattern as
    /// <see cref="DrawBgra"/> so the image stands upright; pads drawn afterwards
    /// in the same rect therefore register exactly with the moving hand.
    /// </summary>
    private void DrawPianoFeed(OpenGL gl, PianoModule piano, float x0, float y0, float x1, float y1)
    {
        if (!piano.HasAnalysisFrame) return;
        var grey = piano.AnalysisGrey;
        var count = PianoModule.AnalysisWidth * PianoModule.AnalysisHeight;
        if (grey.Length < count) return;

        if (_pianoFeedTex[0] == 0)
        {
            gl.GenTextures(1, _pianoFeedTex);
            gl.ActiveTexture(OpenGL.GL_TEXTURE0);
            gl.Enable(OpenGL.GL_TEXTURE_2D);
            gl.BindTexture(OpenGL.GL_TEXTURE_2D, _pianoFeedTex[0]);
            gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_MIN_FILTER, (int)OpenGL.GL_LINEAR);
            gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_MAG_FILTER, (int)OpenGL.GL_LINEAR);
            gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
        }
        if (piano.AnalysisSequence != _pianoFeedSeq)
        {
            _pianoFeedSeq = piano.AnalysisSequence;
            _pianoFeedBgra ??= new byte[count * 4];
            for (var i = 0; i < count; i++)
            {
                var g = grey[i];
                var o = i * 4;
                _pianoFeedBgra[o] = g;
                _pianoFeedBgra[o + 1] = g;
                _pianoFeedBgra[o + 2] = g;
                _pianoFeedBgra[o + 3] = 255;
            }
            gl.ActiveTexture(OpenGL.GL_TEXTURE0);
            gl.Enable(OpenGL.GL_TEXTURE_2D);
            gl.BindTexture(OpenGL.GL_TEXTURE_2D, _pianoFeedTex[0]);
            gl.TexImage2D(OpenGL.GL_TEXTURE_2D, 0, OpenGL.GL_RGBA,
                PianoModule.AnalysisWidth, PianoModule.AnalysisHeight, 0,
                OpenGL.GL_BGRA, OpenGL.GL_UNSIGNED_BYTE, _pianoFeedBgra);
            gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
        }

        gl.UseProgram(0);
        gl.ActiveTexture(OpenGL.GL_TEXTURE0);
        gl.Enable(OpenGL.GL_TEXTURE_2D);
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, _pianoFeedTex[0]);
        gl.Color(1f, 1f, 1f, 0.9f);
        gl.Begin(OpenGL.GL_QUADS);
        gl.TexCoord(0f, 1f); gl.Vertex(x0, y0);
        gl.TexCoord(1f, 1f); gl.Vertex(x1, y0);
        gl.TexCoord(1f, 0f); gl.Vertex(x1, y1);
        gl.TexCoord(0f, 0f); gl.Vertex(x0, y1);
        gl.End();
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
    }

    private void DrawPianoOverlay(OpenGL gl, PianoModule piano)
    {
        var gx = piano.GridX;
        var gy = piano.GridY;
        var values = piano.PadValues;
        if (gx <= 0 || gy <= 0 || values.Length < gx * gy) return;

        // Preferred: encaixada no Live Output — pads over the piano camera's
        // own displayed image, through the same quad/framing transform the
        // layer is drawn with. Fallback when that camera is not in the scene:
        // the compact mini-feed box (image + pads in one rect).
        if (TryDrawPianoPadsOnOutput(gl, piano, gx, gy, values)) return;

        const float boxW = 0.92f, boxH = 0.64f;
        const float boxX = -boxW / 2f, boxY = -0.99f;
        DrawPianoFeed(gl, piano, boxX, boxY, boxX + boxW, boxY + boxH);

        gl.UseProgram(0);
        gl.Disable(OpenGL.GL_TEXTURE_2D);
        var cellW = boxW / gx;
        var cellH = boxH / gy;
        var padX = cellW * 0.05f;
        var padY = cellH * 0.05f;

        gl.Begin(OpenGL.GL_QUADS);
        for (var row = 0; row < gy; row++)
        {
            var y0 = boxY + row * cellH + padY;
            var y1 = boxY + (row + 1) * cellH - padY;
            for (var col = 0; col < gx; col++)
            {
                var value = Math.Clamp(values[row * gx + col], 0f, 1f);
                var x0 = boxX + col * cellW + padX;
                var x1 = boxX + (col + 1) * cellW - padX;
                gl.Color(1f, 0.9f, 0.25f, 0.10f + 0.60f * value);
                gl.Vertex(x0, y0);
                gl.Vertex(x1, y0);
                gl.Vertex(x1, y1);
                gl.Vertex(x0, y1);
            }
        }
        gl.End();

        gl.Enable(OpenGL.GL_TEXTURE_2D);
    }

    /// <summary>
    /// Draws the pads over the piano camera's displayed rect in the Live
    /// Output, using the identical quad + source-framing transforms as
    /// <see cref="DrawLayer"/> (Fill stretch or Fit center-crop) and the
    /// analysis mirror flip — so the pad under your hand on screen is the pad
    /// that fires. Returns false when the piano camera is not a visible scene
    /// layer (caller falls back to the mini-feed box).
    /// </summary>
    private bool TryDrawPianoPadsOnOutput(OpenGL gl, PianoModule piano, int gx, int gy, float[] values)
    {
        var layers = _scenes?.Layers;
        var uri = piano.SourceUri;
        if (layers == null || layers.Count == 0 || uri == "none" || uri == "synthetic") return false;
        SceneLayer? layer = null;
        foreach (var l in layers)
        {
            if (string.Equals(l.Source.Uri, uri, StringComparison.OrdinalIgnoreCase)) { layer = l; break; }
        }
        if (layer == null) return false;

        var sw = piano.SourceWidth > 0 ? piano.SourceWidth : layer.Source.Width;
        var sh = piano.SourceHeight > 0 ? piano.SourceHeight : layer.Source.Height;
        if (sw <= 0 || sh <= 0) return false;

        // Mesmo transform do DrawLayer: GetLayerQuad honra rect_x/y/w/h da
        // layer e GetSourceFraming usa o aspect DO RECT (nao o da viewport) —
        // sem isso os pads cobriam a tela inteira quando a camera estava num
        // sub-retangulo (grade "desencaixada" do Live Output).
        GetLayerQuad(sw, sh, layer.Data, out var qx0, out var qy0, out var qx1, out var qy1, out var viewAspect);
        GetSourceFraming(sw, sh, viewAspect, layer.Data, out var fu0, out var fv0, out var fu1, out var fv1);
        var flip = piano.FlipHorizontal;
        float MapX(float fx)
        {
            var u = flip ? 1f - fx : fx;
            return qx0 + (u - fu0) / Math.Max(0.0001f, fu1 - fu0) * (qx1 - qx0);
        }
        float MapY(float dTopDown)
        {
            return qy1 - (dTopDown - fv0) / Math.Max(0.0001f, fv1 - fv0) * (qy1 - qy0);
        }

        gl.UseProgram(0);
        gl.Disable(OpenGL.GL_TEXTURE_2D);
        gl.Begin(OpenGL.GL_QUADS);
        for (var row = 0; row < gy; row++)
        {
            // Pad row 0 is the bottom notes; analysis space is top-down.
            var dTop = 1f - (row + 1) / (float)gy;
            var dBot = 1f - row / (float)gy;
            var syTop = MapY(dTop);
            var syBot = MapY(dBot);
            var inY = Math.Abs(syTop - syBot) * 0.05f;
            for (var col = 0; col < gx; col++)
            {
                var xa = MapX(col / (float)gx);
                var xb = MapX((col + 1) / (float)gx);
                var xl = Math.Min(xa, xb);
                var xr = Math.Max(xa, xb);
                var inX = (xr - xl) * 0.05f;
                var value = Math.Clamp(values[row * gx + col], 0f, 1f);
                gl.Color(1f, 0.9f, 0.25f, 0.10f + 0.60f * value);
                gl.Vertex(xl + inX, syBot + inY);
                gl.Vertex(xr - inX, syBot + inY);
                gl.Vertex(xr - inX, syTop - inY);
                gl.Vertex(xl + inX, syTop - inY);
            }
        }
        gl.End();
        gl.Enable(OpenGL.GL_TEXTURE_2D);
        return true;
    }

    private void DrawAudioOverlay(OpenGL gl, AudioModule audio)
    {
        var spec = audio.Spectrum;
        if (!audio.Settings.ShowOverlay || spec.Length < 8) return;

        gl.UseProgram(0);
        gl.Disable(OpenGL.GL_TEXTURE_2D);

        const int bars = 64;
        var gain = (float)Math.Clamp(audio.Settings.Gain, 0.1, 8.0);
        var barW = 2f / bars;
        var maxHeight = 0.34f;
        var bottom = -0.98f;
        var logMax = Math.Log(spec.Length - 1);

        gl.Begin(OpenGL.GL_QUADS);
        for (var i = 0; i < bars; i++)
        {
            var k0 = (int)Math.Exp(logMax * i / bars);
            var k1 = Math.Max(k0 + 1, (int)Math.Exp(logMax * (i + 1) / bars));
            var level = 0f;
            for (var k = k0; k < k1 && k < spec.Length; k++)
                if (spec[k] > level) level = spec[k];
            level = Math.Clamp(level * gain, 0f, 1f);

            var t = i / (float)(bars - 1);
            var x0 = -1f + i * barW + barW * 0.12f;
            var x1 = -1f + (i + 1) * barW - barW * 0.12f;
            var y0 = bottom;
            var y1 = bottom + 0.02f + level * maxHeight;
            gl.Color(0.2f + 0.8f * t, 0.85f - 0.55f * t, 1f - 0.7f * t, 0.35f + 0.5f * level);
            gl.Vertex(x0, y0);
            gl.Vertex(x1, y0);
            gl.Vertex(x1, y1);
            gl.Vertex(x0, y1);
        }
        gl.End();

        gl.Enable(OpenGL.GL_TEXTURE_2D);
    }
}
