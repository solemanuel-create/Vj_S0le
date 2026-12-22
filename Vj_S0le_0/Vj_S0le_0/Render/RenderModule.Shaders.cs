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
    private void DrawShader(OpenGL gl, ShaderModule shader, ShaderModule.ShaderEntry? entry = null)
    {
        if (shader.Revision != _shaderBuiltRevision)
            EnsureShaderProgram(gl, shader);
        if (_shaderProgram == 0) return;

        gl.UseProgram(_shaderProgram);
        gl.Disable(OpenGL.GL_TEXTURE_2D);

        // Faders "Ajustes do efeito" (GenerativeSettings) tambem dirigem os
        // shaders da biblioteca: SPEED escala u_time, SEED desloca a fase,
        // REACT multiplica a reatividade de audio; SCALE/SYMMETRY/COLOR/
        // DETAIL chegam por uniform e sao consumidos no GLSL de cada .fs.
        var fxSet = _generative?.Settings;
        var legacyFx = fxSet != null && fxSet.Detail == 0 && fxSet.Color == 0
                    && fxSet.React == 0 && fxSet.Symmetry == 0;
        var fxSpeed = fxSet == null ? 1.0 : Math.Clamp(fxSet.Speed, 0.05, 8.0);
        var fxSeed = fxSet?.Seed ?? 0;
        var fxReactAmt = legacyFx ? 1.0 : Math.Clamp(fxSet?.React ?? 1.0, 0.0, 2.0);
        var fxDetail = fxSet == null || fxSet.Detail <= 0 ? 1.0 : fxSet.Detail;
        var fxSym = fxSet == null || fxSet.Symmetry <= 0 ? 1.0 : fxSet.Symmetry;
        var fxColor = legacyFx ? 0.5 : Math.Clamp(fxSet?.Color ?? 0.5, 0.0, 1.0);
        var fxScale = fxSet == null ? 1.0 : Math.Clamp(fxSet.Scale, 0.1, 16.0);
        var time = (_renderingShaderThumbnail ? 1.5f : (float)_shaderClock.Elapsed.TotalSeconds)
                 * (float)fxSpeed + (float)fxSeed * 0.618f;
        var delta = _renderingShaderThumbnail ? 1f / 60f : _shaderLastTime < 0f ? 0f : Math.Max(0f, time - _shaderLastTime);
        _shaderLastTime = time;
        if (_renderingShaderThumbnail) _shaderFrame = 1;
        else _shaderFrame++;
        var react = (_audio?.ReactivityScale ?? 1f) * (float)fxReactAmt;
        var glow = _audio != null ? (float)Math.Clamp(_audio.LowBand * react, 0f, 1f) : 0f;
        var gmid = _audio != null ? (float)Math.Clamp(_audio.MidBand * react, 0f, 1f) : 0f;
        var ghigh = _audio != null ? (float)Math.Clamp(_audio.HighBand * react, 0f, 1f) : 0f;
        var alpha = _layerFxOpacity >= 0f ? (float)Math.Clamp(_layerFxOpacity, 0.0, 1.0)
            : _renderingShaderThumbnail ? 1f : (float)Math.Clamp(shader.Settings.Alpha, 0.0, 1.0);

        SetShaderUniform(gl, "u_time", time);
        SetShaderUniform(gl, "u_delta", delta);
        SetShaderUniform(gl, "u_alpha", alpha);
        SetShaderUniform(gl, "u_scale", (float)fxScale);
        SetShaderUniform(gl, "u_symmetry", (float)Math.Clamp(fxSym, 1.0, 8.0));
        SetShaderUniform(gl, "u_color", (float)fxColor);
        SetShaderUniform(gl, "u_detail", (float)Math.Clamp(fxDetail, 0.1, 4.0));
        SetShaderUniform(gl, "u_audio_low", glow);
        SetShaderUniform(gl, "u_audio_mid", gmid);
        SetShaderUniform(gl, "u_audio_high", ghigh);
        var reactiveAll = Vj_S0le_0.Audio.AudioReactiveUniforms.ComputeAll(
            _audio?.LowBand, _audio?.MidBand, _audio?.HighBand,
            _audio?.Envelope, _audio?.OnsetPulse, _audio?.Centroid,
            _audio?.LogBands, react);
        SetShaderUniform(gl, "u_audio_symmetry", reactiveAll.symmetry);
        SetShaderUniform(gl, "u_audio_scale", reactiveAll.scale);
        SetShaderUniform(gl, "u_audio_speed", reactiveAll.speed);
        SetShaderUniform(gl, "u_audio_burst", reactiveAll.burst);
        SetShaderUniform(gl, "u_audio_amp", reactiveAll.amp);
        SetShaderUniform(gl, "u_audio_hue", reactiveAll.hue);
        for (var bi = 0; bi < Vj_S0le_0.Audio.AudioReactiveUniforms.LogBandCount; bi++)
            SetShaderUniform(gl, $"u_audio_bands[{bi}]", reactiveAll.bands[bi]);
        if (_audio != null)
        {
            SetShaderUniform(gl, "u_audio_level", Math.Clamp(_audio.Envelope * react, 0f, 1f));
            SetShaderUniform(gl, "u_audio_peak", Math.Clamp(_audio.Peak * react, 0f, 1f));
            SetShaderUniform(gl, "u_audio_centroid", _audio.Centroid);
            SetShaderUniform(gl, "u_onset", Math.Clamp(_audio.OnsetPulse * react, 0f, 1f));
            SetShaderUniform(gl, "u_beat", Math.Clamp(_beatPulse * react, 0f, 1f));
            SetShaderUniform(gl, "u_audio_rms", Math.Clamp(_audio.RawRms * react, 0f, 1f));
            SetShaderUniform(gl, "u_pitch_hz", _audio.PitchHz);
            SetShaderUniform(gl, "u_pitch_conf", _audio.PitchConfidence);
            // Sinais novos (aditivos): bandas normalizadas no auto-range
            // (independentes do nivel absoluto da mesa) e fase de compasso
            // (so com lock de BPM confiavel). As bandas brutas acima ficam
            // intactas — shaders ja calibrados nao mudam de comportamento.
            SetShaderUniform(gl, "u_audio_low_n", Math.Clamp(_audio.NormLow * react, 0f, 1f));
            SetShaderUniform(gl, "u_audio_mid_n", Math.Clamp(_audio.NormMid * react, 0f, 1f));
            SetShaderUniform(gl, "u_audio_high_n", Math.Clamp(_audio.NormHigh * react, 0f, 1f));
            SetShaderUniform(gl, "u_beat_phase", _audio.BeatPhase);
            SetShaderUniform(gl, "u_bpm", (float)_audio.Bpm);
        }
        var ks = CurrentKinectStats();
        SetShaderUniform(gl, "u_kinect_level", ks.Level);
        SetShaderUniform(gl, "u_kinect_motion", ks.Motion);
        SetShaderUniform(gl, "u_kinect_presence", ks.Presence);
        SetShaderUniform(gl, "u_kinect_peak", ks.Peak);
        SetShaderUniform(gl, "u_kinect_cx", ks.CenterX);
        SetShaderUniform(gl, "u_kinect_cy", ks.CenterY);
        var tr = _tracking;
        SetShaderUniform(gl, "u_tracking_presence", tr?.Presence ?? 0f);
        SetShaderUniform(gl, "u_tracking_motion", tr?.Motion ?? 0f);
        SetShaderUniform(gl, "u_tracking_cx", tr?.CenterX ?? 0.5f);
        SetShaderUniform(gl, "u_tracking_cy", tr?.CenterY ?? 0.5f);
        SetShaderUniform(gl, "u_tracking_hand_l", tr?.HandLeftUp ?? 0f);
        SetShaderUniform(gl, "u_tracking_hand_r", tr?.HandRightUp ?? 0f);
        SetShaderUniform(gl, "u_tracking_blobs", tr?.BlobCount ?? 0);
        var bus = tr?.Bus;
        SetShaderUniform(gl, "u_sig_energy", bus?.EnergyE.Value ?? 0f);
        SetShaderUniform(gl, "u_sig_density", bus?.DensityE.Value ?? 0f);
        SetShaderUniform(gl, "u_sig_speed", bus?.SpeedE.Value ?? 0f);
        SetShaderUniform(gl, "u_sig_coherence", bus?.CoherenceE.Value ?? 0f);
        SetShaderUniform(gl, "u_sig_ambient", bus?.AmbientE.Value ?? 0f);
        for (var zi = 0; zi < Tracking.SignalBusCore.Zones; zi++)
            SetShaderUniform(gl, $"u_sig_zone[{zi}]", bus?.ZoneE[zi].Value ?? 0f);
        // Hand tracking (Fase 24): ponta do indicador + pinch por mão.
        // Coordenadas em espaço GL (0..1, y para cima); u_finger_*_on = 0
        // quando a mão não está presente — shaders devem multiplicar por ele.
        SetShaderUniform(gl, "u_finger_l_on", tr != null && tr.FingerOnLeft ? 1f : 0f);
        SetShaderUniform(gl, "u_finger_r_on", tr != null && tr.FingerOnRight ? 1f : 0f);
        SetShaderUniform(gl, "u_finger_lx", tr?.FingerTipLX ?? 0.5f);
        SetShaderUniform(gl, "u_finger_ly", tr?.FingerTipLY ?? 0.5f);
        SetShaderUniform(gl, "u_finger_rx", tr?.FingerTipRX ?? 0.5f);
        SetShaderUniform(gl, "u_finger_ry", tr?.FingerTipRY ?? 0.5f);
        SetShaderUniform(gl, "u_finger_pinch_l", tr?.FingerPinchLeftSm ?? 0f);
        SetShaderUniform(gl, "u_finger_pinch_r", tr?.FingerPinchRightSm ?? 0f);
        // u_finger_mode (tracking.finger_mode): 0 glow, 1 orbe, 2 portal.
        var fm = _tracking?.Settings.FingerMode;
        SetShaderUniform(gl, "u_finger_mode",
            string.Equals(fm, "orb", StringComparison.OrdinalIgnoreCase) ? 1f
            : string.Equals(fm, "portal", StringComparison.OrdinalIgnoreCase) ? 2f : 0f);
        // u_video: snapshot of the last media layer (same feed generative
        // modes sample) — webcam/NDI/kinect/video all arrive here as the
        // displayed frame, letterboxed. u_video_on flags a live feed.
        var videoTex = 0u;
        if (_shaderUniforms.TryGetValue("u_video", out var vidLoc) && vidLoc >= 0)
        {
            videoTex = _renderingShaderThumbnail ? _shaderThumbCard[0] : EnsureGenVideoFrame(gl);
            gl.ActiveTexture(OpenGL.GL_TEXTURE1);
            gl.BindTexture(OpenGL.GL_TEXTURE_2D, videoTex);
            gl.Uniform1(vidLoc, videoTex != 0 ? 1 : 0);
            gl.ActiveTexture(OpenGL.GL_TEXTURE0);
            // EnsureGenVideoFrame -> DrawLayer troca o program bound; sem
            // isto o quad do shader desenhava com o programa errado (tela
            // branca com camera/video ativo — regressao do u_video).
            gl.UseProgram(_shaderProgram);
            // u_video_prev: frame anterior da mesma fonte — frame-diff p/
            // movimento real (estilo TouchDesigner cache -1).
            if (_shaderUniforms.TryGetValue("u_video_prev", out var vpLoc) && vpLoc >= 0)
            {
                gl.ActiveTexture(OpenGL.GL_TEXTURE2);
                var previousVideo = _renderingShaderThumbnail ? _shaderThumbCard[0] : _genVideoPrevTex[0];
                gl.BindTexture(OpenGL.GL_TEXTURE_2D, previousVideo);
                gl.Uniform1(vpLoc, previousVideo != 0 ? 2 : 0);
                gl.ActiveTexture(OpenGL.GL_TEXTURE0);
            }
        }
        SetShaderUniform(gl, "u_video_on", videoTex != 0 ? 1f : 0f);
        if (!_renderingShaderThumbnail) BindDepthTexture(gl);
        // u_cam_on: só fontes de câmera (webcam/NDI/Kinect) — a fusão
        // câmera↔shader dos .fs usa este sinal, não o feed de arquivo.
        var camOn = !_renderingShaderThumbnail && (_genVideoSrc is WebcamMediaSource or KinectMediaSource or NdiMediaSource) ? 1f : 0f;
        SetShaderUniform(gl, "u_cam_on", camOn);
        SetShaderUniform(gl, "TIME", time);
        SetShaderIntUniform(gl, "PASSINDEX", 0);
        SetShaderUniform(gl, "iTime", time);
        SetShaderIntUniform(gl, "u_frame", _shaderFrame);
        SetShaderIntUniform(gl, "iFrame", _shaderFrame);
        if (_shaderUniforms.TryGetValue("u_resolution", out var resLoc) && resLoc >= 0)
            gl.Uniform2(resLoc, (float)ViewportWidth, (float)ViewportHeight);
        if (_shaderUniforms.TryGetValue("iResolution", out var iResLoc) && iResLoc >= 0)
            gl.Uniform2(iResLoc, (float)ViewportWidth, (float)ViewportHeight);
        if (_shaderUniforms.TryGetValue("RENDERSIZE", out var rsLoc) && rsLoc >= 0)
            gl.Uniform2(rsLoc, (float)ViewportWidth, (float)ViewportHeight);
        var now = DateTime.Now;
        if (_shaderUniforms.TryGetValue("DATE", out var dateLoc) && dateLoc >= 0)
            gl.Uniform4(dateLoc, now.Year, now.Month, now.Day, (float)now.TimeOfDay.TotalSeconds);
        if (_shaderUniforms.TryGetValue("u_date", out var udateLoc) && udateLoc >= 0)
            gl.Uniform4(udateLoc, now.Year, now.Month, now.Day, (float)now.TimeOfDay.TotalSeconds);
        if (_shaderUniforms.TryGetValue("iDate", out var idateLoc) && idateLoc >= 0)
            gl.Uniform4(idateLoc, now.Year, now.Month, now.Day, (float)now.TimeOfDay.TotalSeconds);

        foreach (var input in entry?.Inputs ?? shader.ActiveInputs)
        {
            if (!_shaderUniforms.TryGetValue(input.Name, out var loc) || loc < 0) continue;
            if (input.Type == "bool" || input.Type == "int")
                gl.Uniform1(loc, (int)input.Value);
            else
                gl.Uniform1(loc, input.Value);
        }

        if (_renderingShaderThumbnail) SetThumbnailAudioUniforms(gl);

        // u_input: texture of the layer FX chain so far (FF_EFFECT passes,
        // Fase 23). Bound to unit 4; u_input_on = 0 outside layer passes.
        if (_layerFxInputTex != 0 &&
            _shaderUniforms.TryGetValue("u_input", out var inputLoc) && inputLoc >= 0)
        {
            gl.ActiveTexture(OpenGL.GL_TEXTURE4);
            gl.BindTexture(OpenGL.GL_TEXTURE_2D, _layerFxInputTex);
            gl.Uniform1(inputLoc, 4);
            gl.ActiveTexture(OpenGL.GL_TEXTURE0);
        }
        SetShaderUniform(gl, "u_input_on", _layerFxInputTex != 0 ? 1f : 0f);

        gl.Begin(OpenGL.GL_QUADS);
        gl.Vertex(-1f, -1f);
        gl.Vertex(1f, -1f);
        gl.Vertex(1f, 1f);
        gl.Vertex(-1f, 1f);
        gl.End();

        gl.Enable(OpenGL.GL_TEXTURE_2D);
        gl.UseProgram(0);
        ProbeShader(gl);
    }

    private sealed class WallShaderProgram
    {
        public uint Program;
        public Dictionary<string, int> Uniforms = new(StringComparer.Ordinal);
        public HashSet<string> IntUniforms = new(StringComparer.Ordinal);
        public bool Failed;
    }
    private readonly Dictionary<ShaderModule.ShaderEntry, WallShaderProgram> _wallShaders = new();

    private void DrawWallShader(OpenGL gl, ShaderModule.ShaderEntry entry)
    {
        if (_shader == null) return;
        // Library reload replaces entries. Release programs for old entries.
        if (_wallShaders.Count > _shader.Entries.Count + 4)
        {
            foreach (var old in _wallShaders.Keys.Where(k => !_shader.Entries.Contains(k)).ToArray())
            {
                if (_wallShaders[old].Program != 0) gl.DeleteProgram(_wallShaders[old].Program);
                _wallShaders.Remove(old);
            }
        }
        var savedProgram = _shaderProgram;
        var savedRevision = _shaderBuiltRevision;
        var savedUniforms = _shaderUniforms;
        var savedInts = _shaderIntUniforms;
        try
        {
            var state = EnsureShaderState(gl, entry, "Wall shader");
            if (state == null || state.Failed || state.Program == 0) return;
            _shaderProgram = state.Program;
            _shaderUniforms = state.Uniforms;
            _shaderIntUniforms = state.IntUniforms;
            _shaderBuiltRevision = _shader.Revision;
            DrawShader(gl, _shader, entry);
        }
        finally
        {
            _shaderProgram = savedProgram;
            _shaderBuiltRevision = savedRevision;
            _shaderUniforms = savedUniforms;
            _shaderIntUniforms = savedInts;
        }
    }

    /// <summary>
    /// Lazily compile (once per <see cref="ShaderModule.ShaderEntry"/>) a
    /// library .fs/.isf program and cache its uniform locations. Shared by
    /// the wall per-cell shader path and the layer FF_EFFECT passes (Fase 23).
    /// During a fresh compile the shader state fields are swapped to the
    /// state's dicts so <see cref="CacheShaderUniforms"/> fills them; the
    /// caller re-assigns the active program afterwards.
    /// </summary>
    private WallShaderProgram? EnsureShaderState(OpenGL gl, ShaderModule.ShaderEntry entry, string tag)
    {
        if (_shader == null) return null;
        if (_wallShaders.TryGetValue(entry, out var existing)) return existing;
        var state = new WallShaderProgram();
        _wallShaders[entry] = state;
        _shaderProgram = 0;
        _shaderUniforms = state.Uniforms;
        _shaderIntUniforms = state.IntUniforms;
        if (entry.ParseError != null || string.IsNullOrWhiteSpace(entry.Source))
        {
            state.Failed = true;
            _logger.Warn($"[{tag}] {entry.FileName}: {entry.ParseError ?? "empty source"}");
        }
        else if (TryBuildGenerativeProgram(gl, entry.Source, out var program, out _, out var error))
        {
            state.Program = program;
            CacheShaderUniforms(gl, program, _shader, entry);
            _logger.Info($"[{tag}] ready {entry.FileName}");
        }
        else
        {
            state.Failed = true;
            _logger.Warn($"[{tag}] {entry.FileName}: {error}");
        }
        return state;
    }

    private void EnsureShaderProgram(OpenGL gl, ShaderModule shader)
    {
        _shaderBuiltRevision = shader.Revision;
        if (_shaderProgram != 0)
        {
            gl.DeleteProgram(_shaderProgram);
            _shaderProgram = 0;
        }
        _shaderUniforms.Clear();
        _shaderIntUniforms.Clear();

        if (shader.ActiveParseError != null)
        {
            shader.SetCompileResult(false, shader.ActiveParseError);
            return;
        }
        var source = shader.ActiveSource;
        if (string.IsNullOrWhiteSpace(source))
        {
            shader.SetCompileResult(false, "empty shader source");
            return;
        }

        uint vs = 0, fs = 0, program = 0;
        try
        {
            vs = CompileShader(gl, OpenGL.GL_VERTEX_SHADER, Nv12VertexShader, out var vsLog);
            if (vs == 0)
            {
                shader.SetCompileResult(false, "vertex: " + vsLog);
                return;
            }
            fs = CompileShader(gl, OpenGL.GL_FRAGMENT_SHADER, source, out var fsLog);
            if (fs == 0)
            {
                shader.SetCompileResult(false, fsLog);
                return;
            }

            program = gl.CreateProgram();
            gl.AttachShader(program, vs);
            gl.AttachShader(program, fs);
            gl.LinkProgram(program);
            var status = new int[1];
            gl.GetProgram(program, OpenGL.GL_LINK_STATUS, status);
            if (status[0] == 0)
            {
                shader.SetCompileResult(false, GetProgramLog(gl, program));
                gl.DeleteProgram(program);
                return;
            }

            _shaderProgram = program;
            CacheShaderUniforms(gl, program, shader);
            shader.SetCompileResult(true, "");
        }
        catch (Exception ex)
        {
            shader.SetCompileResult(false, ex.Message);
        }
        finally
        {
            if (vs != 0) gl.DeleteShader(vs);
            if (fs != 0) gl.DeleteShader(fs);
        }
    }

    // Upload only on new depth frames, and only for shaders that request it.
    private void BindDepthTexture(OpenGL gl) => BindDepthTexture(gl, _shaderUniforms);

    private void BindDepthTexture(OpenGL gl, IReadOnlyDictionary<string, int> uniforms)
    {
        var available = _tracking is { HasDepthTexture: true };
        if (uniforms.TryGetValue("u_depth_on", out var onLoc) && onLoc >= 0)
            gl.Uniform1(onLoc, available ? 1f : 0f);
        if (!uniforms.TryGetValue("u_depth", out var loc) || loc < 0) return;
        if (!available || _tracking == null)
        {
            _depthUploadActive = false;
            gl.Uniform1(loc, 0);
            return;
        }
        var width = _tracking.DepthTextureWidth;
        var height = _tracking.DepthTextureHeight;
        gl.ActiveTexture(OpenGL.GL_TEXTURE3);
        if (_depthTexture[0] == 0)
        {
            gl.GenTextures(1, _depthTexture);
            gl.BindTexture(OpenGL.GL_TEXTURE_2D, _depthTexture[0]);
            gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_MIN_FILTER, OpenGL.GL_LINEAR);
            gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_MAG_FILTER, OpenGL.GL_LINEAR);
            gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_WRAP_S, OpenGL.GL_CLAMP_TO_EDGE);
            gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_WRAP_T, OpenGL.GL_CLAMP_TO_EDGE);
            _depthUploadedRevision = -1;
        }
        else gl.BindTexture(OpenGL.GL_TEXTURE_2D, _depthTexture[0]);
        if (_depthUploadedRevision != _tracking.DepthTextureRevision)
        {
            if (_depthPixels == null || _depthPixels.Length != width * height) _depthPixels = new byte[width * height];
            if (_tracking.CopyDepthTexture(_depthPixels))
            {
                gl.PixelStore(OpenGL.GL_UNPACK_ALIGNMENT, 1);
                gl.TexImage2D(OpenGL.GL_TEXTURE_2D, 0, OpenGL.GL_LUMINANCE, width, height, 0,
                    OpenGL.GL_LUMINANCE, OpenGL.GL_UNSIGNED_BYTE, _depthPixels);
                gl.PixelStore(OpenGL.GL_UNPACK_ALIGNMENT, 4);
                _depthUploadedRevision = _tracking.DepthTextureRevision;
                if (!_depthUploadActive)
                {
                    _logger.Info($"[Render] depth texture uploaded {width}x{height}");
                    _depthUploadActive = true;
                }
            }
        }
        gl.Uniform1(loc, 3);
        gl.ActiveTexture(OpenGL.GL_TEXTURE0);
    }

    private void CacheShaderUniforms(OpenGL gl, uint program, ShaderModule shader, ShaderModule.ShaderEntry? entry = null)
    {
        string[] names =
        {
            "u_time", "u_delta", "u_frame", "u_date", "u_resolution", "u_alpha",
            "u_scale", "u_symmetry", "u_color", "u_detail",
            "u_audio_low", "u_audio_mid", "u_audio_high",
            "u_audio_symmetry", "u_audio_scale", "u_audio_speed",
            "u_audio_burst", "u_audio_amp", "u_audio_hue",
            "u_audio_level", "u_audio_peak", "u_audio_centroid", "u_onset", "u_beat",
            "u_audio_rms", "u_pitch_hz", "u_pitch_conf",
            "u_audio_low_n", "u_audio_mid_n", "u_audio_high_n", "u_beat_phase", "u_bpm",
            "u_kinect_level", "u_kinect_motion", "u_kinect_presence", "u_kinect_peak",
            "u_kinect_cx", "u_kinect_cy",
            "u_tracking_presence", "u_tracking_motion", "u_tracking_cx", "u_tracking_cy",
            "u_tracking_hand_l", "u_tracking_hand_r", "u_tracking_blobs",
            "u_sig_energy", "u_sig_density", "u_sig_speed", "u_sig_coherence", "u_sig_ambient",
            "u_sig_zone[0]", "u_sig_zone[1]", "u_sig_zone[2]",
            "u_sig_zone[3]", "u_sig_zone[4]", "u_sig_zone[5]",
            "u_video", "u_video_on", "u_video_prev", "u_cam_on", "u_depth", "u_depth_on",
            "u_input", "u_input_on",
            "u_finger_l_on", "u_finger_r_on",
            "u_finger_lx", "u_finger_ly", "u_finger_rx", "u_finger_ry",
            "u_finger_pinch_l", "u_finger_pinch_r", "u_finger_mode",
            "TIME", "RENDERSIZE", "DATE", "PASSINDEX",
            "iTime", "iFrame", "iDate", "iResolution"
        };
        foreach (var name in names)
            _shaderUniforms[name] = gl.GetUniformLocation(program, name);
        for (var bi = 0; bi < Vj_S0le_0.Audio.AudioReactiveUniforms.LogBandCount; bi++)
            _shaderUniforms[$"u_audio_bands[{bi}]"] = gl.GetUniformLocation(program, $"u_audio_bands[{bi}]");
        foreach (var input in entry?.Inputs ?? shader.ActiveInputs)
            _shaderUniforms[input.Name] = gl.GetUniformLocation(program, input.Name);

        // Frame-like uniforms may be declared float (glslViewer style) or int
        // (Shadertoy style); sending the wrong command silently leaves them 0.
        var count = new int[1];
        var maxLen = new int[1];
        gl.GetProgram(program, OpenGL.GL_ACTIVE_UNIFORMS, count);
        gl.GetProgram(program, OpenGL.GL_ACTIVE_UNIFORM_MAX_LENGTH, maxLen);
        var buffer = Math.Max(maxLen[0], 64);
        for (var i = 0; i < count[0]; i++)
        {
            gl.GetActiveUniform(program, (uint)i, buffer,
                out _, out _, out var type, out var name);
            if (type == OpenGL.GL_INT || type == OpenGL.GL_BOOL || type == OpenGL.GL_SAMPLER_2D)
                _shaderIntUniforms.Add(name);
        }
    }

    private void SetShaderUniform(OpenGL gl, string name, float value)
    {
        if (_shaderUniforms.TryGetValue(name, out var loc) && loc >= 0)
            gl.Uniform1(loc, value);
    }

    private void SetShaderIntUniform(OpenGL gl, string name, int value)
    {
        if (!_shaderUniforms.TryGetValue(name, out var loc) || loc < 0) return;
        if (_shaderIntUniforms.Contains(name))
            gl.Uniform1(loc, value);
        else
            gl.Uniform1(loc, (float)value);
    }

    private void ProbeShader(OpenGL gl)
    {
        if (!_probeShaderRequested) return;
        if (_shaderBuiltRevision < _probeShaderMinRevision) return;
        _probeShaderRequested = false;
        try
        {
            var px = new byte[4];
            gl.ReadPixels(ViewportWidth / 2, ViewportHeight / 2, 1, 1,
                OpenGL.GL_RGBA, OpenGL.GL_UNSIGNED_BYTE, px);
            LastShaderProbe = $"px={px[0]},{px[1]},{px[2]}";
            _logger.Info($"[SMOKE] shader {LastShaderProbe}");
        }
        catch (Exception ex)
        {
            LastShaderProbe = "error:" + ex.Message;
            _logger.Warn($"[SMOKE] shader probe failed: {ex.Message}");
        }
    }
}
