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
    private void DrawGenerative(OpenGL gl, GenerativeModule gen, int seedOffset = 0, string? modeOverride = null)
    {
        // Wall per-cell override: scene.gen_mode picks a different compiled
        // program for this cell. Feedback modes and the globally active mode
        // resolve to the shared path (ResolveWallGenMode returns null).
        WallGenEntry? wallEntry = null;
        var wallMode = ResolveWallGenMode(gen, modeOverride);
        if (wallMode != null) wallEntry = EnsureWallGenProgram(gl, wallMode);
        if (wallMode != null && wallEntry == null) return; // bad mode: skip FX on this cell

        if (wallEntry == null)
        {
            if (gen.Revision != _genBuiltRevision)
                EnsureGenerativeProgram(gl, gen);
            if (_genProgram == 0) return;
        }

        var program = wallEntry?.Program ?? _genProgram;
        var uniforms = wallEntry?.Uniforms ?? (IReadOnlyDictionary<string, int>)_genUniforms;
        var isFeedback = wallEntry == null && gen.RequiresFeedback;

        // All modes declare the shared u_video contract, so one snapshot of
        // the program feed drives both their native look and the common
        // camera-reactive finish. EnsureGenVideoFrame returns immediately
        // when no source is present.
        var videoTex = uniforms.ContainsKey("u_video") ? EnsureGenVideoFrame(gl) : 0u;

        var time = (float)_genClock.Elapsed.TotalSeconds;
        var delta = _genLastTime < 0f ? 0f : Math.Max(0f, time - _genLastTime);
        _genLastTime = time;
        _genFrame++;

        var low = _audio != null ? (float)Math.Clamp(_audio.LowBand, 0f, 1f) : 0f;
        var mid = _audio != null ? (float)Math.Clamp(_audio.MidBand, 0f, 1f) : 0f;
        var high = _audio != null ? (float)Math.Clamp(_audio.HighBand, 0f, 1f) : 0f;
        var alpha = (float)Math.Clamp(gen.Settings.Alpha, 0.0, 1.0);

        // Beat pulse: spikes on each detected onset, exponential decay.
        // Drives u_beat so generative modes hit the kick like pro tools.
        var onsets = _audio?.OnsetCount ?? 0;
        if (onsets != _lastOnsetCount) { _beatPulse = 1f; _lastOnsetCount = onsets; }
        _beatPulse = Math.Max(0f, _beatPulse - delta * 3.5f);

        if (isFeedback)
        {
            DrawGenerativeFeedback(gl, gen, time, delta, alpha, low, mid, high, videoTex, seedOffset);
            return;
        }

        gl.UseProgram(program);
        gl.Disable(OpenGL.GL_TEXTURE_2D);
        BindDepthTexture(gl, uniforms);
        SetGenerativeUniforms(gl, time, delta, alpha,
            ViewportWidth, ViewportHeight, low, mid, high, gen.Settings,
            hasPrev: false, seedOffset: seedOffset, uniforms: uniforms, videoTex: videoTex);
        DrawFullscreenQuad(gl);
        gl.Enable(OpenGL.GL_TEXTURE_2D);
        gl.UseProgram(0);
    }

    private void DrawGenerativeFeedback(OpenGL gl, GenerativeModule gen,
        float time, float delta, float alpha, float low, float mid, float high, uint videoTex, int seedOffset = 0)
    {
        if (!EnsureGenerativeFbos(gl)) return;

        var write = 1 - _genReadIndex;
        var read = _genReadIndex;
        var restore = new int[1];
        gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, restore);

        try
        {
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, _genFboIds[write]);
            gl.Viewport(0, 0, _genFboW, _genFboH);
            gl.Clear(OpenGL.GL_COLOR_BUFFER_BIT);

            gl.UseProgram(_genProgram);
            gl.Enable(OpenGL.GL_TEXTURE_2D);
            gl.ActiveTexture(OpenGL.GL_TEXTURE0);
            gl.BindTexture(OpenGL.GL_TEXTURE_2D, _genFboTexIds[read]);
            BindDepthTexture(gl, _genUniforms);
            SetGenerativeUniforms(gl, time, delta, alpha,
                _genFboW, _genFboH, low, mid, high, gen.Settings, hasPrev: true,
                seedOffset, videoTex: videoTex);
            DrawFullscreenQuad(gl);
            gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
            gl.UseProgram(0);

            _genReadIndex = write;

            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, (uint)restore[0]);
            gl.Viewport(0, 0, ViewportWidth, ViewportHeight);
            DrawFullscreenTexture(gl, _genFboTexIds[write], alpha);
        }
        finally
        {
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, (uint)restore[0]);
            gl.Viewport(0, 0, ViewportWidth, ViewportHeight);
            gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
        }
    }

    private static void DrawFullscreenQuad(OpenGL gl)
    {
        gl.Begin(OpenGL.GL_QUADS);
        gl.Vertex(-1f, -1f);
        gl.Vertex(1f, -1f);
        gl.Vertex(1f, 1f);
        gl.Vertex(-1f, 1f);
        gl.End();
    }

    /// <summary>
    /// Draw one resolved scene layer. When <see cref="LayerData.GenMode"/>
    /// names a valid non-feedback generative mode, the shader renders into a
    /// per-layer FBO and the result is composited inside the layer rect;
    /// anything else (media, empty layer, invalid/feedback mode or clip
    /// failure) falls back to the regular media path unchanged.
    /// </summary>
    private void DrawSceneLayer(OpenGL gl, SceneLayer layer, float alpha)
    {
        if (layer.Data?.Effects is { } effects)
        {
            // Fase 23: any enabled "fs:" shader effect switches the whole
            // chain to ping-pong FBOs so shader passes can filter the
            // accumulated media+generative image (u_input).
            if (effects.Any(e => e != null && e.Enabled && LayerEffect.IsShaderMode(e.Mode)))
            {
                DrawSceneLayerFxChain(gl, layer, alpha, effects);
                return;
            }
            DrawLayerMediaAndGenEffects(gl, layer, alpha, effects);
            return;
        }
        var mode = layer.Data?.GenMode;
        if (!string.IsNullOrWhiteSpace(mode) &&
            GenerativeModule.IsValidModeName(mode) &&
            !GenerativeModule.ModeRequiresFeedback(mode) &&
            DrawGenLayerClip(gl, layer, GenerativeModule.NormalizeModeName(mode), alpha))
            return;
        DrawLayer(gl, layer.Source, alpha, layer.Data);
    }

    /// <summary>
    /// Render a generative mode into the layer's private FBO — sized to the
    /// layer rect aspect and capped so big rects stay cheap — then composite
    /// the texture as a quad inside the rect. Returns false when the clip
    /// cannot be produced; the caller falls back to the media source.
    /// </summary>
    private bool DrawGenLayerClip(OpenGL gl, SceneLayer layer, string mode, float alpha, LayerEffect? effect = null, int slot = 0)
    {
        var data = layer.Data;
        if (data == null || ViewportWidth <= 0 || ViewportHeight <= 0) return false;
        var entry = EnsureWallGenProgram(gl, mode);
        if (entry == null) return false;

        var rw = Math.Clamp(data.RectW, 0.0, 1.0);
        var rh = Math.Clamp(data.RectH, 0.0, 1.0);
        if (rw <= 0.001 || rh <= 0.001) return false;
        var aspect = (float)(rw * ViewportWidth) / (float)(rh * ViewportHeight);
        var fw = aspect >= 1f ? 512 : (int)(512 * aspect);
        var fh = aspect >= 1f ? (int)(512 / aspect) : 512;
        fw = Math.Clamp(fw, 32, 1024);
        fh = Math.Clamp(fh, 32, 1024);

        var key = effect == null ? data.Id : data.Id + "__effect_" + slot;
        if (!_layerGenTargets.TryGetValue(key, out var target) ||
            target.Mode != mode || target.W != fw || target.H != fh)
        {
            if (target != null) DeleteLayerGenTarget(gl, target);
            target = EnsureLayerGenTarget(gl, key, mode, fw, fh);
        }
        if (target == null || target.Failed) return false;

        var settings = _generative?.Settings ?? s_fallbackGenSettings;
        var time = (float)_genClock.Elapsed.TotalSeconds;
        var delta = _layerGenLastTime < 0f ? 0f : Math.Max(0f, time - _layerGenLastTime);
        _layerGenLastTime = time;

        var low = _audio != null ? (float)Math.Clamp(_audio.LowBand, 0f, 1f) : 0f;
        var mid = _audio != null ? (float)Math.Clamp(_audio.MidBand, 0f, 1f) : 0f;
        var high = _audio != null ? (float)Math.Clamp(_audio.HighBand, 0f, 1f) : 0f;
        var genOpacity = (float)Math.Clamp(effect?.Opacity ?? data.GenOpacity, 0.0, 1.0);

        // Beat pulse mirrors the global generative path so layer clips hit
        // the kick even when the FX pass is off (shared envelope, decays a
        // touch faster if both paths run in the same frame — cosmetic only).
        var onsets = _audio?.OnsetCount ?? 0;
        if (onsets != _lastOnsetCount) { _beatPulse = 1f; _lastOnsetCount = onsets; }
        _beatPulse = Math.Max(0f, _beatPulse - delta * 3.5f);

        var videoTex = entry.Uniforms.ContainsKey("u_video") ? EnsureGenVideoFrame(gl) : 0u;

        var restoreFbo = new int[1];
        var restoreVp = new int[4];
        var scissorOn = gl.IsEnabled(OpenGL.GL_SCISSOR_TEST);
        var blendOn = gl.IsEnabled(OpenGL.GL_BLEND);
        var prevSc = new int[4];
        gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, restoreFbo);
        gl.GetInteger(OpenGL.GL_VIEWPORT, restoreVp);
        if (scissorOn)
        {
            gl.GetInteger(OpenGL.GL_SCISSOR_BOX, prevSc);
            gl.Disable(OpenGL.GL_SCISSOR_TEST);
        }
        try
        {
            // Shader output must retain its straight alpha in the private
            // texture. Blend only once later, over the media layer.
            if (blendOn) gl.Disable(OpenGL.GL_BLEND);
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, target.Fbo);
            gl.Viewport(0, 0, target.W, target.H);
            gl.ClearColor(0f, 0f, 0f, 0f);
            gl.Clear(OpenGL.GL_COLOR_BUFFER_BIT);
            gl.MatrixMode(OpenGL.GL_PROJECTION);
            gl.LoadIdentity();
            gl.MatrixMode(OpenGL.GL_MODELVIEW);
            gl.LoadIdentity();
            gl.UseProgram(entry.Program);
            gl.Disable(OpenGL.GL_TEXTURE_2D);
            BindDepthTexture(gl, entry.Uniforms);
            // Keep the shader texture's own alpha for holes/particles; apply
            // this layer's mix once, at composition with the media.
            SetGenerativeUniforms(gl, time, delta, 1f,
                target.W, target.H, low, mid, high, settings,
                hasPrev: false, seedOffset: StableSeedOffset(key), scaleOverride: effect?.Scale ?? data.GenScale,
                uniforms: entry.Uniforms, videoTex: videoTex);
            DrawFullscreenQuad(gl);
            gl.Enable(OpenGL.GL_TEXTURE_2D);
            gl.UseProgram(0);
        }
        finally
        {
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, (uint)restoreFbo[0]);
            gl.Viewport(restoreVp[0], restoreVp[1], restoreVp[2], restoreVp[3]);
            if (blendOn) gl.Enable(OpenGL.GL_BLEND);
            if (scissorOn)
            {
                gl.Enable(OpenGL.GL_SCISSOR_TEST);
                gl.Scissor(prevSc[0], prevSc[1], prevSc[2], prevSc[3]);
            }
            gl.MatrixMode(OpenGL.GL_PROJECTION);
            gl.LoadIdentity();
            gl.MatrixMode(OpenGL.GL_MODELVIEW);
            gl.LoadIdentity();
        }

        // Composite inside the layer rect. The FBO aspect matches the rect
        // aspect by construction, so GetLayerQuad returns ~the full rect.
        // Texcoords map v=0 at the bottom vertex — FBO rows are bottom-up,
        // same convention as DrawFullscreenTexture.
        GetLayerQuad(target.W, target.H, data, out var x0, out var y0, out var x1, out var y1, out _);
        // The chain already drew the media once before its first effect.
        if (effect == null) DrawLayer(gl, layer.Source, alpha, data);
        if (effect?.Blend == "add") gl.BlendFunc(OpenGL.GL_SRC_ALPHA, OpenGL.GL_ONE);
        gl.UseProgram(0);
        gl.ActiveTexture(OpenGL.GL_TEXTURE0);
        gl.Enable(OpenGL.GL_TEXTURE_2D);
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, target.Tex);
        gl.Color(1f, 1f, 1f, Math.Clamp(alpha * genOpacity, 0f, 1f));
        gl.Begin(OpenGL.GL_QUADS);
        gl.TexCoord(0f, 0f); LayerVertex(gl, data, x0, y0);
        gl.TexCoord(1f, 0f); LayerVertex(gl, data, x1, y0);
        gl.TexCoord(1f, 1f); LayerVertex(gl, data, x1, y1);
        gl.TexCoord(0f, 1f); LayerVertex(gl, data, x0, y1);
        gl.End();
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
        gl.Color(1f, 1f, 1f, 1f);
        if (effect?.Blend == "add") gl.BlendFunc(OpenGL.GL_SRC_ALPHA, OpenGL.GL_ONE_MINUS_SRC_ALPHA);
        return true;
    }

    /// <summary>
    /// Media + generative overlay chain without shader passes — the classic
    /// per-effect path (each overlay renders to its own FBO and composites
    /// over the framebuffer).
    /// </summary>
    private void DrawLayerMediaAndGenEffects(OpenGL gl, SceneLayer layer, float alpha, LayerEffect[] effects)
    {
        DrawLayer(gl, layer.Source, alpha, layer.Data);
        for (var i = 0; i < Math.Min(effects.Length, LayerEffect.MaximumCount); i++)
        {
            var effect = effects[i];
            if (effect == null || !effect.Enabled || LayerEffect.IsShaderMode(effect.Mode) ||
                !GenerativeModule.IsValidModeName(effect.Mode) ||
                GenerativeModule.ModeRequiresFeedback(effect.Mode)) continue;
            DrawGenLayerClip(gl, layer, GenerativeModule.NormalizeModeName(effect.Mode), alpha, effect, i);
        }
    }

    /// <summary>
    /// FF_EFFECT chain (Fase 23): when a layer's effect list contains "fs:"
    /// shader entries, the whole chain renders inside two ping-pong FBOs
    /// sized to the layer rect — media first, then each enabled effect in
    /// order. Generative modes keep overlaying their own clip; shader modes
    /// run <see cref="DrawShader"/> with the accumulated image bound as
    /// u_input. The finished texture composites once at the layer rect with
    /// the caller's alpha.
    /// </summary>
    private void DrawSceneLayerFxChain(OpenGL gl, SceneLayer layer, float alpha, LayerEffect[] effects)
    {
        var data = layer.Data;
        if (data == null || ViewportWidth <= 0 || ViewportHeight <= 0 || _shader == null)
        {
            DrawLayerMediaAndGenEffects(gl, layer, alpha, effects);
            return;
        }
        var rw = Math.Clamp(data.RectW, 0.0, 1.0);
        var rh = Math.Clamp(data.RectH, 0.0, 1.0);
        if (rw <= 0.001 || rh <= 0.001) return;
        var aspect = (float)(rw * ViewportWidth) / (float)(rh * ViewportHeight);
        var fw = aspect >= 1f ? 1024 : (int)(1024 * aspect);
        var fh = aspect >= 1f ? (int)(1024 / aspect) : 1024;
        fw = Math.Clamp(fw, 32, 2048);
        fh = Math.Clamp(fh, 32, 2048);
        if (_maxLayerFxTextureSize <= 0)
        {
            var maxTextureSize = new int[1];
            gl.GetInteger(0x0D33, maxTextureSize); // GL_MAX_TEXTURE_SIZE
            _maxLayerFxTextureSize = maxTextureSize[0] > 0 ? maxTextureSize[0] : 2048;
        }
        var maxSize = _maxLayerFxTextureSize;
        var requestedScale = Math.Clamp(LayerFxResolutionScale, 0.25, 2.0);
        var requestedW = Math.Clamp((int)Math.Round(fw * requestedScale), 32, Math.Min(4096, maxSize));
        var requestedH = Math.Clamp((int)Math.Round(fh * requestedScale), 32, Math.Min(4096, maxSize));

        var keyA = "__layerfx_" + data.Id;
        var keyB = keyA + "_b";
        LayerGenTarget? targetA = null, targetB = null;
        var candidates = new[] { 1.0, 0.75, 0.5, 0.375, 0.25 };
        foreach (var factor in candidates)
        {
            var tryW = Math.Clamp((int)Math.Round(requestedW * factor), 32, maxSize);
            var tryH = Math.Clamp((int)Math.Round(requestedH * factor), 32, maxSize);
            targetA = GetLayerFxTarget(gl, keyA, tryW, tryH);
            targetB = GetLayerFxTarget(gl, keyB, tryW, tryH);
            if (targetA != null && targetB != null) { fw = tryW; fh = tryH; break; }
            targetA = targetB = null;
        }
        if (targetA == null || targetB == null)
        {
            DrawLayerMediaAndGenEffects(gl, layer, alpha, effects);
            return;
        }

        // Warm the u_video snapshot at real viewport resolution BEFORE
        // ViewportWidth/Height shrink to the layer FBO — EnsureGenVideoFrame
        // sizes its target from them.
        EnsureGenVideoFrame(gl);

        // Inside the FBO the layer covers the whole target: a rect-full
        // clone keeps every fit mode (fit/cover/stretch) pixel-identical.
        var dataFull = data.Clone();
        dataFull.RectX = 0; dataFull.RectY = 0; dataFull.RectW = 1; dataFull.RectH = 1;
        dataFull.TransformScaleX = 1; dataFull.TransformScaleY = 1; dataFull.TransformRotation = 0;
        var layerFull = new SceneLayer(layer.Source, 1.0, dataFull);

        var savedFbo = new int[1];
        var savedVp = new int[4];
        var prevSc = new int[4];
        var scissorOn = gl.IsEnabled(OpenGL.GL_SCISSOR_TEST);
        var savedW = ViewportWidth;
        var savedH = ViewportHeight;
        gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, savedFbo);
        gl.GetInteger(OpenGL.GL_VIEWPORT, savedVp);
        if (scissorOn)
        {
            gl.GetInteger(OpenGL.GL_SCISSOR_BOX, prevSc);
            gl.Disable(OpenGL.GL_SCISSOR_TEST);
        }
        var cur = targetA;
        var next = targetB;
        try
        {
            ViewportWidth = fw;
            ViewportHeight = fh;
            gl.MatrixMode(OpenGL.GL_PROJECTION);
            gl.LoadIdentity();
            gl.MatrixMode(OpenGL.GL_MODELVIEW);
            gl.LoadIdentity();

            // Invariant: at each effect's start, cur.Fbo is bound with
            // viewport (0,0,fw,fh) holding the accumulated image.
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, cur.Fbo);
            gl.Viewport(0, 0, fw, fh);
            gl.ClearColor(0f, 0f, 0f, 0f);
            gl.Clear(OpenGL.GL_COLOR_BUFFER_BIT);
            DrawLayer(gl, layer.Source, 1f, dataFull);

            for (var i = 0; i < Math.Min(effects.Length, LayerEffect.MaximumCount); i++)
            {
                var effect = effects[i];
                if (effect == null || !effect.Enabled) continue;
                if (LayerEffect.IsShaderMode(effect.Mode))
                {
                    if (DrawLayerFsPass(gl, effect, cur, next)) (cur, next) = (next, cur);
                }
                else if (GenerativeModule.IsValidModeName(effect.Mode) &&
                         !GenerativeModule.ModeRequiresFeedback(effect.Mode))
                {
                    DrawGenLayerClip(gl, layerFull, GenerativeModule.NormalizeModeName(effect.Mode), 1f, effect, i);
                }
            }
        }
        finally
        {
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, (uint)savedFbo[0]);
            gl.Viewport(savedVp[0], savedVp[1], savedVp[2], savedVp[3]);
            ViewportWidth = savedW;
            ViewportHeight = savedH;
            if (scissorOn)
            {
                gl.Enable(OpenGL.GL_SCISSOR_TEST);
                gl.Scissor(prevSc[0], prevSc[1], prevSc[2], prevSc[3]);
            }
            gl.MatrixMode(OpenGL.GL_PROJECTION);
            gl.LoadIdentity();
            gl.MatrixMode(OpenGL.GL_MODELVIEW);
            gl.LoadIdentity();
        }

        // Composite the finished chain once, at the layer rect, with the
        // caller's alpha (layer opacity/fade already folded in).
        GetLayerQuad(cur.W, cur.H, data, out var x0, out var y0, out var x1, out var y1, out _);
        gl.UseProgram(0);
        gl.ActiveTexture(OpenGL.GL_TEXTURE0);
        gl.Enable(OpenGL.GL_TEXTURE_2D);
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, cur.Tex);
        gl.Color(1f, 1f, 1f, Math.Clamp(alpha, 0f, 1f));
        gl.Begin(OpenGL.GL_QUADS);
        gl.TexCoord(0f, 0f); LayerVertex(gl, data, x0, y0);
        gl.TexCoord(1f, 0f); LayerVertex(gl, data, x1, y0);
        gl.TexCoord(1f, 1f); LayerVertex(gl, data, x1, y1);
        gl.TexCoord(0f, 1f); LayerVertex(gl, data, x0, y1);
        gl.End();
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
        gl.Color(1f, 1f, 1f, 1f);
    }

    private LayerGenTarget? GetLayerFxTarget(OpenGL gl, string key, int w, int h)
    {
        if (!_layerGenTargets.TryGetValue(key, out var target) || target.W != w || target.H != h)
        {
            if (target != null) DeleteLayerGenTarget(gl, target);
            target = EnsureLayerGenTarget(gl, key, "layerfx", w, h);
        }
        return target == null || target.Failed ? null : target;
    }

    /// <summary>
    /// One FF_EFFECT pass: blit the accumulated image (read) into write,
    /// then run the layer's .fs shader with u_input = read so it filters the
    /// result. Returns false when the shader cannot run — the chain keeps
    /// the previous image (pass skipped).
    /// </summary>
    private bool DrawLayerFsPass(OpenGL gl, LayerEffect effect, LayerGenTarget read, LayerGenTarget write)
    {
        var file = effect.ShaderFile;
        if (file == null || _shader == null) return false;
        var entry = _shader.Entries.FirstOrDefault(e =>
            string.Equals(e.FileName, file, StringComparison.OrdinalIgnoreCase));
        if (entry == null)
        {
            if (_layerFxMissingLogged.Add(file))
                _logger.Warn($"[LayerFX] shader '{file}' not found in library — effect skipped");
            return false;
        }

        var savedProgram = _shaderProgram;
        var savedRevision = _shaderBuiltRevision;
        var savedUniforms = _shaderUniforms;
        var savedInts = _shaderIntUniforms;
        var savedInputTex = _layerFxInputTex;
        var savedOpacity = _layerFxOpacity;
        var savedBlendSrc = new int[1];
        var savedBlendDst = new int[1];
        gl.GetInteger(OpenGL.GL_BLEND_SRC_RGB, savedBlendSrc);
        gl.GetInteger(OpenGL.GL_BLEND_DST_RGB, savedBlendDst);
        try
        {
            var state = EnsureShaderState(gl, entry, "LayerFX");
            if (state == null || state.Failed || state.Program == 0) return false;
            _shaderProgram = state.Program;
            _shaderUniforms = state.Uniforms;
            _shaderIntUniforms = state.IntUniforms;
            _shaderBuiltRevision = _shader.Revision;

            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, write.Fbo);
            gl.Viewport(0, 0, write.W, write.H);
            // Base = accumulated image; the shader blends its output over it.
            gl.Disable(OpenGL.GL_TEXTURE_2D);
            DrawFullscreenTexture(gl, read.Tex, 1f);
            gl.Enable(OpenGL.GL_TEXTURE_2D);
            _layerFxInputTex = read.Tex;
            _layerFxOpacity = (float)Math.Clamp(effect.Opacity, 0.0, 1.0);
            if (effect.Blend == "add")
                gl.BlendFunc(OpenGL.GL_SRC_ALPHA, OpenGL.GL_ONE);
            DrawShader(gl, _shader, entry);
            return true;
        }
        finally
        {
            _shaderProgram = savedProgram;
            _shaderBuiltRevision = savedRevision;
            _shaderUniforms = savedUniforms;
            _shaderIntUniforms = savedInts;
            _layerFxInputTex = savedInputTex;
            _layerFxOpacity = savedOpacity;
            gl.BlendFunc((uint)savedBlendSrc[0], (uint)savedBlendDst[0]);
        }
    }

    private LayerGenTarget EnsureLayerGenTarget(OpenGL gl, string key, string mode, int w, int h)
    {
        var target = new LayerGenTarget { Mode = mode, W = w, H = h };
        _layerGenTargets[key] = target;
        var texIds = new uint[1];
        var fboIds = new uint[1];
        var prevFbo = new int[1];
        gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, prevFbo);
        try
        {
            gl.GenTextures(1, texIds);
            gl.BindTexture(OpenGL.GL_TEXTURE_2D, texIds[0]);
            gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_MIN_FILTER, OpenGL.GL_LINEAR);
            gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_MAG_FILTER, OpenGL.GL_LINEAR);
            gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_WRAP_S, OpenGL.GL_CLAMP_TO_EDGE);
            gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_WRAP_T, OpenGL.GL_CLAMP_TO_EDGE);
            gl.TexImage2D(OpenGL.GL_TEXTURE_2D, 0, OpenGL.GL_RGBA8,
                w, h, 0, OpenGL.GL_RGBA, OpenGL.GL_UNSIGNED_BYTE, IntPtr.Zero);
            gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);

            gl.GenFramebuffersEXT(1, fboIds);
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, fboIds[0]);
            gl.FramebufferTexture2DEXT(OpenGL.GL_FRAMEBUFFER_EXT, OpenGL.GL_COLOR_ATTACHMENT0_EXT,
                OpenGL.GL_TEXTURE_2D, texIds[0], 0);
            var status = gl.CheckFramebufferStatusEXT(OpenGL.GL_FRAMEBUFFER_EXT);
            if (status != OpenGL.GL_FRAMEBUFFER_COMPLETE_EXT)
            {
                _logger.Warn($"[Render] layer gen FBO incomplete (status=0x{status:X})");
                target.Failed = true;
                return target;
            }
            target.Fbo = fboIds[0];
            target.Tex = texIds[0];
        }
        catch (Exception ex)
        {
            _logger.Warn($"[Render] layer gen target failed: {ex.Message}");
            target.Failed = true;
        }
        finally
        {
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, (uint)prevFbo[0]);
            gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
        }
        return target;
    }

    private void DeleteLayerGenTarget(OpenGL gl, LayerGenTarget target)
    {
        if (target.Fbo != 0)
        {
            gl.DeleteFramebuffersEXT(1, new[] { target.Fbo });
            target.Fbo = 0;
        }
        if (target.Tex != 0)
        {
            gl.DeleteTextures(1, new[] { target.Tex });
            target.Tex = 0;
        }
        target.Failed = true;
    }

    /// <summary>Stable per-layer seed offset (FNV-1a over the layer id).</summary>
    private static int StableSeedOffset(string key)
    {
        unchecked
        {
            var hash = 2166136261u;
            foreach (var c in key)
            {
                hash ^= c;
                hash *= 16777619u;
            }
            return (int)(hash % 100000);
        }
    }

    private void SetGenerativeUniforms(OpenGL gl, float time, float delta, float alpha,
        int width, int height, float low, float mid, float high,
        GenerativeSettings settings, bool hasPrev, int seedOffset = 0,
        IReadOnlyDictionary<string, int>? uniforms = null, uint videoTex = 0,
        double? scaleOverride = null)
    {
        var u = uniforms ?? _genUniforms;
        void SetU(string name, float value)
        {
            if (u.TryGetValue(name, out var loc) && loc >= 0) gl.Uniform1(loc, value);
        }
        var react = _audio?.ReactivityScale ?? 1f;
        SetU("u_time", time);
        SetU("u_delta", delta);
        SetU("u_alpha", alpha);
        SetU("u_audio_low", Math.Clamp(low * react, 0f, 1f));
        SetU("u_audio_mid", Math.Clamp(mid * react, 0f, 1f));
        SetU("u_audio_high", Math.Clamp(high * react, 0f, 1f));
        var reactiveGen = Vj_S0le_0.Audio.AudioReactiveUniforms.ComputeAll(
            _audio?.LowBand, _audio?.MidBand, _audio?.HighBand,
            _audio?.Envelope, _audio?.OnsetPulse, _audio?.Centroid,
            _audio?.LogBands, react);
        SetU("u_audio_symmetry", reactiveGen.symmetry);
        SetU("u_audio_scale", reactiveGen.scale);
        SetU("u_audio_speed", reactiveGen.speed);
        SetU("u_audio_burst", reactiveGen.burst);
        SetU("u_audio_amp", reactiveGen.amp);
        SetU("u_audio_hue", reactiveGen.hue);
        for (var bi = 0; bi < Vj_S0le_0.Audio.AudioReactiveUniforms.LogBandCount; bi++)
            SetU($"u_audio_bands[{bi}]", reactiveGen.bands[bi]);
        SetU("u_beat", Math.Clamp(_beatPulse * react, 0f, 1f));
        if (_audio != null)
        {
            SetU("u_audio_level", Math.Clamp(_audio.Envelope * react, 0f, 1f));
            SetU("u_audio_peak", Math.Clamp(_audio.Peak * react, 0f, 1f));
            SetU("u_audio_centroid", _audio.Centroid);
            SetU("u_onset", Math.Clamp(_audio.OnsetPulse * react, 0f, 1f));
            SetU("u_audio_rms", Math.Clamp(_audio.RawRms * react, 0f, 1f));
            SetU("u_pitch_hz", _audio.PitchHz);
            SetU("u_pitch_conf", _audio.PitchConfidence);
            // Sinais novos (aditivos) — ver DrawShader.
            SetU("u_audio_low_n", Math.Clamp(_audio.NormLow * react, 0f, 1f));
            SetU("u_audio_mid_n", Math.Clamp(_audio.NormMid * react, 0f, 1f));
            SetU("u_audio_high_n", Math.Clamp(_audio.NormHigh * react, 0f, 1f));
            SetU("u_beat_phase", _audio.BeatPhase);
            SetU("u_bpm", (float)_audio.Bpm);
        }
        var logBands = _audio?.LogBands;
        for (var i = 0; i < AudioModule.LogBandCount; i++)
            SetU($"u_bands[{i}]", logBands != null && i < logBands.Length ? Math.Clamp(logBands[i] * react, 0f, 1f) : 0f);
        SetU("u_seed", (float)(settings.Seed + seedOffset));
        SetU("u_scale", (float)Math.Clamp(scaleOverride ?? settings.Scale, 0.1, 16.0));
        SetU("u_speed", (float)Math.Clamp(settings.Speed, 0.05, 8.0));
        SetU("u_trail", (float)Math.Clamp(settings.Trail, 0.80, 0.985));
        // legacy projects (pre-new-params) deserialize missing doubles as 0
        var detail = settings.Detail <= 0 ? 1.0 : settings.Detail;
        var reactAmt = (settings.Detail == 0 && settings.Color == 0 && settings.React == 0 && settings.Symmetry == 0) ? 1.0 : settings.React;
        var sym = settings.Symmetry <= 0 ? 1.0 : settings.Symmetry;
        var color = (settings.Detail == 0 && settings.Color == 0 && settings.React == 0 && settings.Symmetry == 0) ? 0.5 : settings.Color;
        SetU("u_detail", (float)Math.Clamp(detail, 0.1, 4.0));
        SetU("u_color", (float)Math.Clamp(color, 0.0, 1.0));
        SetU("u_react", (float)Math.Clamp(reactAmt, 0.0, 2.0));
        SetU("u_symmetry", (float)Math.Clamp(sym, 1.0, 8.0));
        var ks = CurrentKinectStats();
        SetU("u_kinect_level", ks.Level);
        SetU("u_kinect_motion", ks.Motion);
        SetU("u_kinect_presence", ks.Presence);
        SetU("u_kinect_peak", ks.Peak);
        SetU("u_kinect_cx", ks.CenterX);
        SetU("u_kinect_cy", ks.CenterY);
        var tr = _tracking;
        SetU("u_tracking_presence", tr?.Presence ?? 0f);
        SetU("u_tracking_motion", tr?.Motion ?? 0f);
        SetU("u_tracking_cx", tr?.CenterX ?? 0.5f);
        SetU("u_tracking_cy", tr?.CenterY ?? 0.5f);
        SetU("u_tracking_hand_l", tr?.HandLeftUp ?? 0f);
        SetU("u_tracking_hand_r", tr?.HandRightUp ?? 0f);
        SetU("u_tracking_blobs", tr?.BlobCount ?? 0);
        var bus = tr?.Bus;
        SetU("u_sig_energy", bus?.EnergyE.Value ?? 0f);
        SetU("u_sig_density", bus?.DensityE.Value ?? 0f);
        SetU("u_sig_speed", bus?.SpeedE.Value ?? 0f);
        SetU("u_sig_coherence", bus?.CoherenceE.Value ?? 0f);
        SetU("u_sig_ambient", bus?.AmbientE.Value ?? 0f);
        for (var zi = 0; zi < Tracking.SignalBusCore.Zones; zi++)
            SetU($"u_sig_zone[{zi}]", bus?.ZoneE[zi].Value ?? 0f);
        if (u.TryGetValue("u_resolution", out var resLoc) && resLoc >= 0)
            gl.Uniform2(resLoc, (float)width, (float)height);
        if (hasPrev && u.TryGetValue("u_prev", out var prevLoc) && prevLoc >= 0)
            gl.Uniform1(prevLoc, 0);
        if (u.TryGetValue("u_video", out var videoLoc) && videoLoc >= 0)
        {
            gl.ActiveTexture(OpenGL.GL_TEXTURE1);
            gl.BindTexture(OpenGL.GL_TEXTURE_2D, videoTex);
            gl.Uniform1(videoLoc, 1);
            SetU("u_video_on", videoTex != 0 ? 1f : 0f);
            gl.ActiveTexture(OpenGL.GL_TEXTURE0);
        }
        SetU("u_cam_on", _genVideoSrc is WebcamMediaSource or KinectMediaSource or NdiMediaSource ? 1f : 0f);
    }

    /// <summary>Per-mode generative program cache for wall per-cell overrides.</summary>
    private sealed class WallGenEntry
    {
        public uint Program;
        public readonly Dictionary<string, int> Uniforms = new(StringComparer.Ordinal);
        public bool Failed;
    }
    private readonly Dictionary<string, WallGenEntry> _wallGenPrograms = new(StringComparer.Ordinal);

    private void EnsureGenerativeProgram(OpenGL gl, GenerativeModule gen)
    {
        _genBuiltRevision = gen.Revision;
        if (_genProgram != 0)
        {
            gl.DeleteProgram(_genProgram);
            _genProgram = 0;
        }
        _genUniforms.Clear();

        var source = gen.ActiveSource;
        if (string.IsNullOrWhiteSpace(source))
        {
            gen.SetCompileResult(false, "empty generative source");
            return;
        }

        if (!TryBuildGenerativeProgram(gl, source, out var program, out var uniforms, out var error))
        {
            gen.SetCompileResult(false, error);
            return;
        }
        _genProgram = program;
        foreach (var kv in uniforms) _genUniforms[kv.Key] = kv.Value;
        gen.SetCompileResult(true, "");
    }

    /// <summary>
    /// Compile+link one generative fragment program and cache its uniform
    /// locations. Shared by the global mode path and the wall per-cell
    /// override cache.
    /// </summary>
    private bool TryBuildGenerativeProgram(OpenGL gl, string source,
        out uint program, out Dictionary<string, int> uniforms, out string error)
    {
        program = 0;
        uniforms = new Dictionary<string, int>(StringComparer.Ordinal);
        error = "";
        uint vs = 0, fs = 0;
        try
        {
            vs = CompileShader(gl, OpenGL.GL_VERTEX_SHADER, Nv12VertexShader, out var vsLog);
            if (vs == 0)
            {
                error = "vertex: " + vsLog;
                return false;
            }
            fs = CompileShader(gl, OpenGL.GL_FRAGMENT_SHADER, source, out var fsLog);
            if (fs == 0)
            {
                error = fsLog;
                return false;
            }

            program = gl.CreateProgram();
            gl.AttachShader(program, vs);
            gl.AttachShader(program, fs);
            gl.LinkProgram(program);
            var status = new int[1];
            gl.GetProgram(program, OpenGL.GL_LINK_STATUS, status);
            if (status[0] == 0)
            {
                error = GetProgramLog(gl, program);
                gl.DeleteProgram(program);
                program = 0;
                return false;
            }

            var names = new List<string>
            {
                "u_time", "u_delta", "u_alpha", "u_resolution",
                "u_audio_low", "u_audio_mid", "u_audio_high",
                "u_audio_symmetry", "u_audio_scale", "u_audio_speed",
                "u_audio_burst", "u_audio_amp", "u_audio_hue", "u_beat",
                "u_audio_level", "u_audio_peak", "u_audio_centroid", "u_onset",
                "u_audio_rms", "u_pitch_hz", "u_pitch_conf",
                "u_audio_low_n", "u_audio_mid_n", "u_audio_high_n", "u_beat_phase", "u_bpm",
                "u_kinect_level", "u_kinect_motion", "u_kinect_presence", "u_kinect_peak",
                "u_kinect_cx", "u_kinect_cy",
                "u_tracking_presence", "u_tracking_motion", "u_tracking_cx", "u_tracking_cy",
                "u_tracking_hand_l", "u_tracking_hand_r", "u_tracking_blobs",
                "u_sig_energy", "u_sig_density", "u_sig_speed", "u_sig_coherence", "u_sig_ambient",
                "u_seed", "u_scale", "u_speed", "u_trail", "u_detail", "u_color", "u_react", "u_symmetry", "u_prev",
                "u_video", "u_video_on", "u_cam_on", "u_depth", "u_depth_on"
            };
            for (var i = 0; i < AudioModule.LogBandCount; i++)
                names.Add($"u_bands[{i}]");
            for (var i = 0; i < AudioReactiveUniforms.LogBandCount; i++)
                names.Add($"u_audio_bands[{i}]");
            for (var zi = 0; zi < Tracking.SignalBusCore.Zones; zi++)
                names.Add($"u_sig_zone[{zi}]");
            foreach (var name in names)
                uniforms[name] = gl.GetUniformLocation(program, name);
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            if (program != 0) { gl.DeleteProgram(program); program = 0; }
            return false;
        }
        finally
        {
            if (vs != 0) gl.DeleteShader(vs);
            if (fs != 0) gl.DeleteShader(fs);
        }
    }

    /// <summary>
    /// Lazily compile (once per mode name) the generative program a wall cell
    /// asked for via its scene's gen_mode override. Returns null on failure —
    /// the caller then skips FX for that cell rather than drawing the wrong
    /// mode. Feedback modes never reach here (rejected in ResolveWallGenMode).
    /// </summary>
    private WallGenEntry? EnsureWallGenProgram(OpenGL gl, string mode)
    {
        if (_wallGenPrograms.TryGetValue(mode, out var entry))
            return entry.Failed ? null : entry;
        entry = new WallGenEntry();
        _wallGenPrograms[mode] = entry;
        var source = GenerativeModule.SourceForModeName(mode);
        var error = source == null ? "unknown mode" : "";
        if (source == null ||
            !TryBuildGenerativeProgram(gl, source, out entry.Program, out var uniforms, out error))
        {
            entry.Failed = true;
            _logger.Warn($"[Generative] wall mode '{mode}' unavailable: {error}");
            return null;
        }
        foreach (var kv in uniforms) entry.Uniforms[kv.Key] = kv.Value;
        _logger.Info($"[Generative] wall mode '{mode}' compiled");
        return entry;
    }

    /// <summary>
    /// Resolve a per-cell mode override to a cache key, or null to use the
    /// global generative path. Rejects invalid names, feedback (shared FBO)
    /// and the mode already active globally (would just duplicate it).
    /// </summary>
    private static string? ResolveWallGenMode(GenerativeModule gen, string? modeOverride)
    {
        if (string.IsNullOrWhiteSpace(modeOverride)) return null;
        if (!GenerativeModule.IsValidModeName(modeOverride)) return null;
        if (GenerativeModule.ModeRequiresFeedback(modeOverride)) return null;
        var normalized = GenerativeModule.NormalizeModeName(modeOverride);
        return normalized == gen.Mode ? null : normalized;
    }

    private bool EnsureGenerativeFbos(OpenGL gl)
    {
        if (_genFboFailed || !_compositeReady || ViewportWidth <= 0 || ViewportHeight <= 0) return false;
        if (_genFboIds[0] != 0 && _genFboW == ViewportWidth && _genFboH == ViewportHeight) return true;

        var restore = new int[1];
        gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, restore);
        try
        {
            DeleteGenerativeFbos(gl);
            gl.GenTextures(2, _genFboTexIds);
            gl.GenFramebuffersEXT(2, _genFboIds);
            for (var i = 0; i < 2; i++)
            {
                gl.BindTexture(OpenGL.GL_TEXTURE_2D, _genFboTexIds[i]);
                gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_MIN_FILTER, OpenGL.GL_LINEAR);
                gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_MAG_FILTER, OpenGL.GL_LINEAR);
                gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_WRAP_S, OpenGL.GL_CLAMP_TO_EDGE);
                gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_WRAP_T, OpenGL.GL_CLAMP_TO_EDGE);
                gl.TexImage2D(OpenGL.GL_TEXTURE_2D, 0, OpenGL.GL_RGBA8,
                    ViewportWidth, ViewportHeight, 0, OpenGL.GL_RGBA, OpenGL.GL_UNSIGNED_BYTE, IntPtr.Zero);

                gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, _genFboIds[i]);
                gl.FramebufferTexture2DEXT(OpenGL.GL_FRAMEBUFFER_EXT, OpenGL.GL_COLOR_ATTACHMENT0_EXT,
                    OpenGL.GL_TEXTURE_2D, _genFboTexIds[i], 0);
                var status = gl.CheckFramebufferStatusEXT(OpenGL.GL_FRAMEBUFFER_EXT);
                if (status != OpenGL.GL_FRAMEBUFFER_COMPLETE_EXT)
                {
                    _logger.Warn($"[Render] Generative FBO incomplete (status=0x{status:X})");
                    DeleteGenerativeFbos(gl);
                    _genFboFailed = true;
                    return false;
                }
            }

            // Start feedback from black instead of undefined texture memory.
            gl.Viewport(0, 0, ViewportWidth, ViewportHeight);
            gl.ClearColor(0f, 0f, 0f, 1f);
            for (var i = 0; i < 2; i++)
            {
                gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, _genFboIds[i]);
                gl.Clear(OpenGL.GL_COLOR_BUFFER_BIT);
            }

            _genFboW = ViewportWidth;
            _genFboH = ViewportHeight;
            _genReadIndex = 0;
            return true;
        }
        catch (Exception ex)
        {
            _logger.Warn($"[Render] Generative FBO setup failed: {ex.Message}");
            DeleteGenerativeFbos(gl);
            _genFboFailed = true;
            return false;
        }
        finally
        {
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, (uint)restore[0]);
            gl.Viewport(0, 0, ViewportWidth, ViewportHeight);
            gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
        }
    }

    private void DeleteGenerativeFbos(OpenGL gl)
    {
        if (_genFboIds[0] != 0 || _genFboIds[1] != 0)
        {
            gl.DeleteFramebuffersEXT(2, _genFboIds);
            _genFboIds[0] = 0;
            _genFboIds[1] = 0;
        }
        if (_genFboTexIds[0] != 0 || _genFboTexIds[1] != 0)
        {
            gl.DeleteTextures(2, _genFboTexIds);
            _genFboTexIds[0] = 0;
            _genFboTexIds[1] = 0;
        }
        _genFboW = 0;
        _genFboH = 0;
        _genReadIndex = 0;
        DeleteGenVideoTarget(gl);
    }

    /// <summary>
    /// Renders the current program feed (the last media source drawn before
    /// the generative pass) into <see cref="_genVideoTex"/> so generative
    /// modes like particles can sample the actual video as u_video. DrawLayer
    /// already handles BGRA/NV12 decode + aspect-fit letterbox, so the
    /// snapshot matches what the audience sees. Returns the texture id, or 0
    /// when there is no video source / the target failed.
    /// </summary>
    private uint EnsureGenVideoFrame(OpenGL gl)
    {
        if (_genVideoFailed || ViewportWidth <= 0 || ViewportHeight <= 0) return 0u;
        var src = _genVideoSrc;
        if (src == null) return 0u;
        // Fonte descarregada (botão OFF / Release): o objeto pode continuar
        // referenciado aqui com a textura do último frame — sem este guard o
        // snapshot u_video (e a fusão u_cam_on) ficava congelado para sempre.
        if (src.State == MediaSourceState.Unloaded)
        {
            _genVideoSrc = null;
            return 0u;
        }
        // Mesmo frame + mesma fonte: o snapshot ja' foi renderizado neste
        // Render() — reusa sem redraw (varios passes/passes de shader por
        // frame chamam isto; antes cada um re-blitava a midia).
        if (_renderTick == _genVideoTick && ReferenceEquals(src, _genVideoTickSrc)
            && _genVideoTex[0] != 0)
            return _genVideoTex[0];
        try
        {
            if (_genVideoFbo[0] == 0 || _genVideoW != ViewportWidth || _genVideoH != ViewportHeight)
            {
                var allocationFbo = new int[1];
                gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, allocationFbo);
                DeleteGenVideoTarget(gl);
                gl.GenTextures(1, _genVideoTex);
                gl.GenTextures(1, _genVideoPrevTex);
                gl.GenFramebuffersEXT(1, _genVideoFbo);
                gl.BindTexture(OpenGL.GL_TEXTURE_2D, _genVideoTex[0]);
                gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_MIN_FILTER, OpenGL.GL_LINEAR);
                gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_MAG_FILTER, OpenGL.GL_LINEAR);
                gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_WRAP_S, OpenGL.GL_CLAMP_TO_EDGE);
                gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_WRAP_T, OpenGL.GL_CLAMP_TO_EDGE);
                gl.TexImage2D(OpenGL.GL_TEXTURE_2D, 0, OpenGL.GL_RGBA8,
                    ViewportWidth, ViewportHeight, 0, OpenGL.GL_RGBA, OpenGL.GL_UNSIGNED_BYTE, IntPtr.Zero);
                gl.BindTexture(OpenGL.GL_TEXTURE_2D, _genVideoPrevTex[0]);
                gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_MIN_FILTER, OpenGL.GL_LINEAR);
                gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_MAG_FILTER, OpenGL.GL_LINEAR);
                gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_WRAP_S, OpenGL.GL_CLAMP_TO_EDGE);
                gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_WRAP_T, OpenGL.GL_CLAMP_TO_EDGE);
                gl.TexImage2D(OpenGL.GL_TEXTURE_2D, 0, OpenGL.GL_RGBA8,
                    ViewportWidth, ViewportHeight, 0, OpenGL.GL_RGBA, OpenGL.GL_UNSIGNED_BYTE, IntPtr.Zero);
                gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, _genVideoFbo[0]);
                gl.FramebufferTexture2DEXT(OpenGL.GL_FRAMEBUFFER_EXT, OpenGL.GL_COLOR_ATTACHMENT0_EXT,
                    OpenGL.GL_TEXTURE_2D, _genVideoTex[0], 0);
                var status = gl.CheckFramebufferStatusEXT(OpenGL.GL_FRAMEBUFFER_EXT);
                gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, (uint)allocationFbo[0]);
                if (status != OpenGL.GL_FRAMEBUFFER_COMPLETE_EXT)
                {
                    _logger.Warn($"[Render] Generative video FBO incomplete (status=0x{status:X})");
                    DeleteGenVideoTarget(gl);
                    _genVideoFailed = true;
                    return 0u;
                }
                _genVideoW = ViewportWidth;
                _genVideoH = ViewportHeight;
            }

            var prevFbo = new int[1];
            var prevVp = new int[4];
            var prevSc = new int[4];
            var scissorOn = gl.IsEnabled(OpenGL.GL_SCISSOR_TEST);
            gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, prevFbo);
            gl.GetInteger(OpenGL.GL_VIEWPORT, prevVp);
            gl.GetInteger(OpenGL.GL_SCISSOR_BOX, prevSc);
            try
            {
                gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, _genVideoFbo[0]);
                gl.Viewport(0, 0, _genVideoW, _genVideoH);
                if (scissorOn) gl.Disable(OpenGL.GL_SCISSOR_TEST);
                // Frame-diff: copia o frame anterior p/ prev ANTES do clear —
                // u_video_prev = camera de ~1 frame atras (movimento real).
                if (_genVideoPrevTex[0] != 0)
                {
                    gl.ActiveTexture(OpenGL.GL_TEXTURE2);
                    gl.BindTexture(OpenGL.GL_TEXTURE_2D, _genVideoPrevTex[0]);
                    gl.CopyTexSubImage2D(OpenGL.GL_TEXTURE_2D, 0, 0, 0, 0, 0, _genVideoW, _genVideoH);
                    gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
                    gl.ActiveTexture(OpenGL.GL_TEXTURE0);
                }
                gl.ClearColor(0f, 0f, 0f, 0f);
                gl.Clear(OpenGL.GL_COLOR_BUFFER_BIT);
                gl.MatrixMode(OpenGL.GL_PROJECTION);
                gl.LoadIdentity();
                gl.MatrixMode(OpenGL.GL_MODELVIEW);
                gl.LoadIdentity();
                DrawLayer(gl, src, 1f);
            }
            finally
            {
                gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, (uint)prevFbo[0]);
                gl.Viewport(prevVp[0], prevVp[1], prevVp[2], prevVp[3]);
                if (scissorOn) gl.Enable(OpenGL.GL_SCISSOR_TEST);
                gl.MatrixMode(OpenGL.GL_PROJECTION);
                gl.LoadIdentity();
                gl.MatrixMode(OpenGL.GL_MODELVIEW);
                gl.LoadIdentity();
            }
            _genVideoTick = _renderTick;
            _genVideoTickSrc = src;
            return _genVideoTex[0];
        }
        catch (Exception ex)
        {
            _logger.Warn($"[Render] generative video frame failed: {ex.Message}");
            _genVideoFailed = true;
            DeleteGenVideoTarget(gl);
            return 0u;
        }
    }

    private void DeleteGenVideoTarget(OpenGL gl)
    {
        if (_genVideoFbo[0] != 0)
        {
            gl.DeleteFramebuffersEXT(1, _genVideoFbo);
            _genVideoFbo[0] = 0;
        }
        if (_genVideoTex[0] != 0)
        {
            gl.DeleteTextures(1, _genVideoTex);
            _genVideoTex[0] = 0;
        }
        if (_genVideoPrevTex[0] != 0)
        {
            gl.DeleteTextures(1, _genVideoPrevTex);
            _genVideoPrevTex[0] = 0;
        }
        _genVideoW = 0;
        _genVideoH = 0;
        _genVideoTick = -1;
        _genVideoTickSrc = null;
    }

    private void ProbeGenerative(OpenGL gl)
    {
        if (!_probeGenRequested) return;
        if (_genBuiltRevision < _probeGenMinRevision) return;
        _probeGenRequested = false;
        try
        {
            // One center pixel lied about pointcloud: the frame had 8-100%
            // non-black area while px landed on empty space. Mirror ProbeFrame:
            // read blocks from the composition (rebinding it first, as the
            // recorder/NDI paths do) and spread a 3x3 grid over the frame so a
            // sparse mode cannot hide behind a dark center. lit=N/M is an
            // integer count - a rounded "0%" must not become a false negative.
            var useComposition = _compositionFrameActive && _compositionFbo[0] != 0
                && _compositionW > 0 && _compositionH > 0;
            var w = useComposition ? _compositionW : ViewportWidth;
            var h = useComposition ? _compositionH : ViewportHeight;
            const int N = 16;
            const int GRID = 3;
            if (w < N || h < N) { LastGenerativeProbe = "no-frame"; return; }

            var previous = new int[1];
            if (useComposition) gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, previous);
            try
            {
                if (useComposition)
                    gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, _compositionFbo[0]);

                var samples = GRID * GRID * N * N;
                var px = new byte[N * N * 4];
                long sum = 0;
                var nonBlack = 0;
                for (var gy = 0; gy < GRID; gy++)
                {
                    for (var gx = 0; gx < GRID; gx++)
                    {
                        var x = Math.Clamp(w * (gx + 1) / (GRID + 1) - N / 2, 0, w - N);
                        var y = Math.Clamp(h * (gy + 1) / (GRID + 1) - N / 2, 0, h - N);
                        gl.ReadPixels(x, y, N, N, OpenGL.GL_RGBA, OpenGL.GL_UNSIGNED_BYTE, px);
                        for (var i = 0; i < px.Length; i += 4)
                        {
                            var luma = (px[i] + px[i + 1] + px[i + 2]) / 3;
                            sum += luma;
                            if (luma > 8) nonBlack++;
                        }
                    }
                }
                LastGenerativeProbe = $"avg={sum / (double)samples:F1}:nonblack={nonBlack / (double)samples:P0}:lit={nonBlack}/{samples}";
            }
            finally
            {
                if (useComposition)
                    gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, (uint)previous[0]);
            }
            _logger.Info($"[SMOKE] generative {LastGenerativeProbe}");
        }
        catch (Exception ex)
        {
            LastGenerativeProbe = "error:" + ex.Message;
            _logger.Warn($"[SMOKE] generative probe failed: {ex.Message}");
        }
    }
}
