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
    /// Video wall: one viewport+scissor cell per screen, each compositing a
    /// different scene. Generative and shader are global program layers, so
    /// they draw per cell clipped by that cell's scissor — every screen gets
    /// the live visuals instead of only static scene media. Mapping, piano
    /// and audio stay on the single-view path.
    /// </summary>
    /// <summary>
    /// Wall mirror mode: every cell renders the active scene instead of its
    /// assigned SceneIndex — single program across all screens.
    /// </summary>
    public bool WallMirror { get; set; }

    // Chaves estaveis por celula: evita concatenar "__wall_shader_" + idx
    // (e o LINQ FirstOrDefault) a cada celula em cada frame do video wall.
    private readonly List<string> _wallShaderKeys = new();

    private string WallShaderKey(int cellIndex)
    {
        while (_wallShaderKeys.Count <= cellIndex)
            _wallShaderKeys.Add("__wall_shader_" + _wallShaderKeys.Count);
        return _wallShaderKeys[cellIndex];
    }

    private ShaderModule.ShaderEntry? FindWallShaderEntry(string? fileName)
    {
        if (fileName == null) return null;
        var entries = _shader?.Entries;
        if (entries == null) return null;
        for (var i = 0; i < entries.Count; i++)
            if (string.Equals(entries[i].FileName, fileName, StringComparison.OrdinalIgnoreCase))
                return entries[i];
        return null;
    }

    private void RenderWall(OpenGL gl, WallCell[] cells)
    {
        var cellIndex = 0;
        var wallW = ViewportWidth;
        var wallH = ViewportHeight;
        var savedVideo = _genVideoSrc;
        var mirrorScene = WallMirror ? (_scenes?.ActiveSceneIndex ?? -1) : -1;
        foreach (var cell in cells)
        {
            if (cell.Width <= 4 || cell.Height <= 4) { cellIndex++; continue; }
            if (WallIdentify || !cell.Enabled)
            {
                gl.Viewport(cell.X, cell.Y, cell.Width, cell.Height);
                gl.Enable(OpenGL.GL_SCISSOR_TEST);
                gl.Scissor(cell.X, cell.Y, cell.Width, cell.Height);
                gl.ClearColor(0f, 0f, 0f, 1f);
                gl.Clear(OpenGL.GL_COLOR_BUFFER_BIT | OpenGL.GL_DEPTH_BUFFER_BIT);
                if (WallIdentify) DrawWallNumber(gl, cellIndex);
                cellIndex++;
                continue;
            }
            _genVideoSrc = null;
            var explicitShader = !string.IsNullOrEmpty(cell.ShaderFile);
            var entry = explicitShader && cell.ShaderFile != WallSettings.NoShader
                ? FindWallShaderEntry(cell.ShaderFile) : null;
            LayerGenTarget? localTarget = null;
            var previousFbo = new int[1];
            var savedW = ViewportWidth;
            var savedH = ViewportHeight;
            var calibration = cell.Calibration;
            var calibrated = calibration != null && !calibration.IsIdentity;
            if (entry != null || (!explicitShader && _shader is { Enabled: true }) || calibrated)
            {
                var key = WallShaderKey(cellIndex);
                if (!_layerGenTargets.TryGetValue(key, out localTarget) || localTarget.W != cell.Width || localTarget.H != cell.Height)
                {
                    if (localTarget != null) DeleteLayerGenTarget(gl, localTarget);
                    localTarget = EnsureLayerGenTarget(gl, key, "wall-shader", cell.Width, cell.Height);
                }
                if (!localTarget.Failed && localTarget.Fbo != 0)
                {
                    gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, previousFbo);
                    gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, localTarget.Fbo);
                    ViewportWidth = cell.Width;
                    ViewportHeight = cell.Height;
                }
                else localTarget = null;
            }
            ViewportWidth = cell.Width;
            ViewportHeight = cell.Height;
            gl.Viewport(localTarget != null ? 0 : cell.X, localTarget != null ? 0 : cell.Y, cell.Width, cell.Height);
            gl.Enable(OpenGL.GL_SCISSOR_TEST);
            gl.Scissor(localTarget != null ? 0 : cell.X, localTarget != null ? 0 : cell.Y, cell.Width, cell.Height);
            gl.Clear(OpenGL.GL_COLOR_BUFFER_BIT | OpenGL.GL_DEPTH_BUFFER_BIT);
            gl.MatrixMode(OpenGL.GL_PROJECTION);
            gl.LoadIdentity();
            gl.MatrixMode(OpenGL.GL_MODELVIEW);
            gl.LoadIdentity();

            var sceneIndex = mirrorScene >= 0 ? mirrorScene : cell.SceneIndex;
            var layers = _scenes?.LayersForScene(sceneIndex);
            if (cell.OverrideSource)
            {
                if (cell.Source != null) DrawLayer(gl, cell.Source, 1f);
            }
            else DrawMediaFor(gl, layers, false);

            // Per-cell generative seed: same program, distinct pattern per
            // screen. Feedback mode shares one ping-pong FBO pair globally,
            // so it keeps the master seed (per-cell would cross-contaminate).
            if (_generative is { Enabled: true } genCell)
            {
                var seedOffset = genCell.RequiresFeedback ? 0 : cellIndex * 37 + 11;
                var genMode = _scenes?.GenModeForScene(sceneIndex);
                TimePass("gen-wall", () => DrawGenerative(gl, genCell, seedOffset, genMode));
            }
            if (string.IsNullOrEmpty(cell.ShaderFile))
            {
                if (_shader is { Enabled: true } shaderCell) TimePass("shader-wall", () => DrawShader(gl, shaderCell));
            }
            if (localTarget != null)
            {
                if (entry != null) DrawWallShader(gl, entry);
                gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, (uint)previousFbo[0]);
                ViewportWidth = savedW;
                ViewportHeight = savedH;
                gl.Viewport(cell.X, cell.Y, cell.Width, cell.Height);
                gl.Scissor(cell.X, cell.Y, cell.Width, cell.Height);
                gl.MatrixMode(OpenGL.GL_PROJECTION); gl.LoadIdentity();
                gl.MatrixMode(OpenGL.GL_MODELVIEW); gl.LoadIdentity();
                if (calibrated && calibration != null)
                {
                    gl.ClearColor(0f, 0f, 0f, 1f);
                    gl.Clear(OpenGL.GL_COLOR_BUFFER_BIT);
                    DrawCalibratedWallTexture(gl, localTarget.Tex, calibration);
                }
                else DrawFullscreenTexture(gl, localTarget.Tex, 1f);
            }
            ViewportWidth = wallW;
            ViewportHeight = wallH;
            cellIndex++;
        }
        _genVideoSrc = savedVideo;
        gl.ClearColor(0f, 0f, 0f, 1f);
        gl.Disable(OpenGL.GL_SCISSOR_TEST);
        gl.Viewport(0, 0, ViewportWidth, ViewportHeight);
        gl.MatrixMode(OpenGL.GL_PROJECTION);
        gl.LoadIdentity();
        gl.MatrixMode(OpenGL.GL_MODELVIEW);
        gl.LoadIdentity();
    }

    private readonly record struct WallVertex(float X, float Y, float U, float V, float Light);
    private readonly Dictionary<WallCalibration, WallVertex[]> _wallMeshes = new();

    private void DrawCalibratedWallTexture(OpenGL gl, uint texture, WallCalibration calibration)
    {
        if (!_wallMeshes.TryGetValue(calibration, out var vertices))
        {
            if (_wallMeshes.Count >= 16) _wallMeshes.Clear();
            static double[] Axis(double start, double end)
            {
                var points = new SortedSet<double> { 0, .5, 1 };
                if (start > 0) for (var i = 1; i <= 4; i++) points.Add(start * i / 4);
                if (end > 0) for (var i = 1; i <= 4; i++) points.Add(1 - end * i / 4);
                return points.ToArray();
            }
            var us = Axis(calibration.FadeLeft, calibration.FadeRight);
            var vs = Axis(calibration.FadeTop, calibration.FadeBottom);
            var mesh = new List<WallVertex>();
            WallVertex Vertex(double u, double v)
            {
                var point = calibration.Map(u, v);
                var uv = calibration.TexturePoint(u, v);
                return new((float)(2*point.X-1), (float)(1-2*point.Y),
                    (float)uv.X, (float)(1-uv.Y), (float)calibration.Brightness(u, v));
            }
            for (var y = 0; y < vs.Length-1; y++)
                for (var x = 0; x < us.Length-1; x++)
                {
                    mesh.Add(Vertex(us[x], vs[y+1])); mesh.Add(Vertex(us[x+1], vs[y+1]));
                    mesh.Add(Vertex(us[x+1], vs[y])); mesh.Add(Vertex(us[x], vs[y]));
                }
            vertices = mesh.ToArray();
            _wallMeshes[calibration] = vertices;
        }
        gl.UseProgram(0);
        gl.ActiveTexture(OpenGL.GL_TEXTURE0);
        gl.Enable(OpenGL.GL_TEXTURE_2D);
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, texture);
        gl.Begin(OpenGL.GL_QUADS);
        foreach (var v in vertices)
        {
            gl.Color(v.Light, v.Light, v.Light, 1f);
            gl.TexCoord(v.U, v.V);
            gl.Vertex(v.X, v.Y);
        }
        gl.End();
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
        gl.Color(1f, 1f, 1f, 1f);
    }

    private static void DrawWallNumber(OpenGL gl, int index)
    {
        var colors = new[] { (0.20f, 0.45f, 0.80f), (0.60f, 0.25f, 0.65f), (0.15f, 0.55f, 0.38f), (0.70f, 0.36f, 0.16f) };
        var c = colors[index % colors.Length];
        gl.ClearColor(c.Item1, c.Item2, c.Item3, 1f); gl.Clear(OpenGL.GL_COLOR_BUFFER_BIT);
        gl.ClearColor(0f, 0f, 0f, 1f);
        gl.UseProgram(0); gl.Disable(OpenGL.GL_TEXTURE_2D);
        gl.MatrixMode(OpenGL.GL_PROJECTION); gl.LoadIdentity();
        gl.MatrixMode(OpenGL.GL_MODELVIEW); gl.LoadIdentity();
        var masks = new[] { 0x06, 0x5b, 0x4f, 0x66 };
        var segments = new (float X, float Y, float W, float H)[]
        { (-.30f,.65f,.60f,.10f), (.23f,.08f,.10f,.58f), (.23f,-.60f,.10f,.58f),
          (-.30f,-.70f,.60f,.10f), (-.33f,-.60f,.10f,.58f), (-.33f,.08f,.10f,.58f), (-.30f,-.05f,.60f,.10f) };
        gl.Color(1f,1f,1f,1f); gl.Begin(OpenGL.GL_QUADS);
        for (var i = 0; i < 7; i++)
        {
            if ((masks[index % 4] & (1 << i)) == 0) continue;
            var r = segments[i];
            gl.Vertex(r.X,r.Y); gl.Vertex(r.X+r.W,r.Y); gl.Vertex(r.X+r.W,r.Y+r.H); gl.Vertex(r.X,r.Y+r.H);
        }
        gl.End(); gl.Enable(OpenGL.GL_TEXTURE_2D);
    }
}
