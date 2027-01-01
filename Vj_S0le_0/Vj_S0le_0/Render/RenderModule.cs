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

/// <summary>
/// Identifies which consumer a render pass is drawing for. The render graph is
/// the same for both — only the destination FBO, the scissor target and the
/// ownership of the frame differ. Keeping the distinction in a named type (and
/// out of scattered `if`s) is what stops PREVIEW and COMPOSITION from drifting
/// apart: a pass that writes the composition FBO is, by definition, the live
/// program, and everything else is a non-committed projection of it.
/// </summary>
public enum MediaFillMode
{
    /// <summary>Source stretches to the whole output; aspect is deliberately ignored.</summary>
    Fill,

    /// <summary>Source keeps its aspect and the overflow is cropped (no letterbox bars).</summary>
    Fit,
}

public enum RenderViewportKind
{
    /// <summary>Live program: the frame that goes to the mapped output.</summary>
    Composition,

    /// <summary>Console monitors: a non-committed projection of the same graph.</summary>
    Preview,
}

/// <summary>
/// Where a frame lands and on whose behalf. <see cref="Fbo"/> is the attachment
/// the pass renders into; <see cref="Committed"/> is the single contract that
/// permits passes with side effects (recorder, probes) to run.
/// </summary>
public readonly record struct RenderViewport(RenderViewportKind Kind, uint Fbo, bool Committed)
{
    public static RenderViewport Composition(uint fbo) => new(RenderViewportKind.Composition, fbo, true);
    public static RenderViewport Preview(uint fbo) => new(RenderViewportKind.Preview, fbo, false);
}

public sealed partial class RenderModule : IModule
{
    // NV12 -> RGB is done on the GPU. Two planes are sampled (Y as luminance,
    // UV interleaved as luminance+alpha) and converted with the matrix/offset
    // for the video's color space. GLSL 1.20 keeps it compatible with the
    // legacy (compatibility) context that SharpGL/OpenGLControl creates.
    private const string Nv12VertexShader = @"#version 120
varying vec2 vUV;
void main()
{
    gl_Position = ftransform();
    vUV = gl_MultiTexCoord0.xy;
}";

    private const string Nv12FragmentShader = @"#version 120
uniform sampler2D texY;
uniform sampler2D texUV;
uniform vec3 yuvOffset;
uniform mat3 yuvMatrix;
uniform float alpha;
varying vec2 vUV;
void main()
{
    vec3 yuv = vec3(texture2D(texY, vUV).r, texture2D(texUV, vUV).ra);
    vec3 rgb = yuvMatrix * (yuv + yuvOffset);
    gl_FragColor = vec4(clamp(rgb, 0.0, 1.0), alpha);
}";

    // Crossfade composite: the scene FBOs are opaque frames, so the mix uses
    // the transition alpha instead of whatever alpha the layer pixels had.
    private const string CompositeFragmentShader = @"#version 120
uniform sampler2D tex;
uniform float alpha;
varying vec2 vUV;
void main()
{
    gl_FragColor = vec4(texture2D(tex, vUV).rgb, alpha);
}";

    // Projection mapping: each surface is drawn as a screen-space quad and the
    // fragment shader applies the inverse homography (NDC -> surface UV), so
    // the media warps exactly onto the four corners (corner pin).
    private const string MappingVertexShader = @"#version 120
varying vec2 vPos;
void main()
{
    gl_Position = ftransform();
    vPos = gl_Vertex.xy;
}";

    private const string MappingFragmentShader = @"#version 120
uniform sampler2D tex;
uniform sampler2D texUV;
uniform float isNv12;
uniform vec3 yuvOffset;
uniform mat3 yuvMatrix;
uniform mat3 hInv;
uniform float alpha;
uniform vec4 inputRect;
uniform float brightness;
uniform float contrast;
uniform vec3 colorRgb;
uniform vec4 maskRect;
uniform float maskMode;
uniform float feather;
uniform int maskPolyCount;
uniform vec2 maskPoly[32];
varying vec2 vPos;

// Even-odd point-in-polygon plus distance-to-edge for the feather. maskMode 3.
float polyCoverage(vec2 p)
{
    bool inside = false;
    float dist = 1e9;
    for (int i = 0; i < 32; i++)
    {
        if (i >= maskPolyCount) break;
        vec2 a = maskPoly[i];
        vec2 b = maskPoly[i + 1 == maskPolyCount ? 0 : i + 1];
        if ((a.y > p.y) != (b.y > p.y))
        {
            float xi = a.x + (p.y - a.y) * (b.x - a.x) / (b.y - a.y);
            if (p.x < xi) inside = !inside;
        }
        vec2 ab = b - a;
        vec2 ap = p - a;
        float l2 = dot(ab, ab);
        float t = l2 > 1e-12 ? clamp(dot(ap, ab) / l2, 0.0, 1.0) : 0.0;
        dist = min(dist, length(ap - ab * t));
    }
    return inside ? smoothstep(0.0, max(feather, 0.0001), dist) : 0.0;
}

void main()
{
    vec3 q = hInv * vec3(vPos, 1.0);
    if (abs(q.z) < 1e-7) discard;
    vec2 uv = q.xy / q.z;
    if (uv.x < 0.0 || uv.x > 1.0 || uv.y < 0.0 || uv.y > 1.0) discard;
    vec2 maskUv = uv;
    uv = inputRect.xy + uv * inputRect.zw;

    float m = 1.0;
    if (maskMode > 2.5)
    {
        m = polyCoverage(maskUv);
    }
    else if (maskMode > 1.5)
    {
        vec2 cc = (maskRect.xy + maskRect.zw) * 0.5;
        vec2 r = max((maskRect.zw - maskRect.xy) * 0.5, vec2(0.0001));
        float d = length((maskUv - cc) / r);
        m = 1.0 - smoothstep(1.0 - feather, 1.0, d);
    }
    else if (maskMode > 0.5)
    {
        float edge = min(min(maskUv.x - maskRect.x, maskRect.z - maskUv.x),
                         min(maskUv.y - maskRect.y, maskRect.w - maskUv.y));
        m = smoothstep(0.0, max(feather, 0.0001), edge);
    }
    if (m <= 0.0) discard;

    vec2 tuv = vec2(uv.x, 1.0 - uv.y);
    vec4 c;
    if (isNv12 > 0.5)
    {
        vec3 yuv = vec3(texture2D(tex, tuv).r, texture2D(texUV, tuv).ra);
        c = vec4(clamp(yuvMatrix * (yuv + yuvOffset), 0.0, 1.0), 1.0);
    }
    else
    {
        c = texture2D(tex, tuv);
    }
    c.rgb = clamp((c.rgb - 0.5) * contrast + 0.5, 0.0, 1.0) * brightness * colorRgb;
    gl_FragColor = vec4(clamp(c.rgb, 0.0, 1.0), c.a * alpha * m);
}";

    private const string UvBakeVertexShader = @"#version 120
varying vec2 vUv;
varying vec4 vColor;
void main()
{
    gl_Position = ftransform();
    vUv = gl_MultiTexCoord0.xy;
    vColor = gl_Color;
}";

    // lookup.rg = source UV, lookup.a = slice opacity * mask coverage.
    // vColor.rg carries the slice-space coordinate (0..1 across the slice)
    // so the mask can be evaluated per slice in the same pass.
    private const string UvBakeFragmentShader = @"#version 120
varying vec2 vUv;
varying vec4 vColor;
uniform vec4 maskRect;
uniform float maskMode;
uniform float feather;
uniform float sliceAlpha;
uniform int maskPolyCount;
uniform vec2 maskPoly[32];

float polyCoverage(vec2 p)
{
    bool inside = false;
    float dist = 1e9;
    for (int i = 0; i < 32; i++)
    {
        if (i >= maskPolyCount) break;
        vec2 a = maskPoly[i];
        vec2 b = maskPoly[i + 1 == maskPolyCount ? 0 : i + 1];
        if ((a.y > p.y) != (b.y > p.y))
        {
            float xi = a.x + (p.y - a.y) * (b.x - a.x) / (b.y - a.y);
            if (p.x < xi) inside = !inside;
        }
        vec2 ab = b - a;
        vec2 ap = p - a;
        float l2 = dot(ab, ab);
        float t = l2 > 1e-12 ? clamp(dot(ap, ab) / l2, 0.0, 1.0) : 0.0;
        dist = min(dist, length(ap - ab * t));
    }
    return inside ? smoothstep(0.0, max(feather, 0.0001), dist) : 0.0;
}

void main()
{
    vec2 suv = vColor.rg;
    float m = 1.0;
    if (maskMode > 1.5)
    {
        m = polyCoverage(suv);
    }
    else if (maskMode > 0.5)
    {
        float edge = min(min(suv.x - maskRect.x, maskRect.z - suv.x),
                         min(suv.y - maskRect.y, maskRect.w - suv.y));
        m = smoothstep(0.0, max(feather, 0.0001), edge);
    }
    gl_FragColor = vec4(vUv, 0.0, sliceAlpha * m);
}";

    private const string RemapVertexShader = @"#version 120
varying vec2 vScreenUv;
void main()
{
    gl_Position = ftransform();
    vScreenUv = gl_MultiTexCoord0.xy;
}";

    private const string RemapFragmentShader = @"#version 120
uniform sampler2D videoInput;
uniform sampler2D videoInputUv;
uniform sampler2D uvLookup;
uniform float isNv12;
uniform vec3 yuvOffset;
uniform mat3 yuvMatrix;
varying vec2 vScreenUv;
void main()
{
    vec4 lookup = texture2D(uvLookup, vScreenUv);
    if (lookup.a <= 0.001) discard;
    vec2 uv = lookup.rg;
    vec2 tuv = vec2(uv.x, 1.0 - uv.y);
    vec4 color;
    if (isNv12 > 0.5)
    {
        vec3 yuv = vec3(texture2D(videoInput, tuv).r, texture2D(videoInputUv, tuv).ra);
        color = vec4(clamp(yuvMatrix * (yuv + yuvOffset), 0.0, 1.0), 1.0);
    }
    else
    {
        color = texture2D(videoInput, tuv);
    }
    gl_FragColor = vec4(color.rgb, color.a * lookup.a);
}";

    private bool TryBuildUvBakeProgram(OpenGL gl)
    {
        uint vs = 0;
        uint fs = 0;
        try
        {
            vs = CompileShader(gl, OpenGL.GL_VERTEX_SHADER, UvBakeVertexShader, out var vsLog);
            fs = CompileShader(gl, OpenGL.GL_FRAGMENT_SHADER, UvBakeFragmentShader, out var fsLog);
            if (vs == 0 || fs == 0)
            {
                _logger.Warn($"[Render] UV bake shader failed: {vsLog} {fsLog}");
                return false;
            }
            _uvBakeProgram = LinkProgram(gl, vs, fs, "UV bake");
            if (_uvBakeProgram == 0) return false;
            _uBakeMask = gl.GetUniformLocation(_uvBakeProgram, "maskRect");
            _uBakeMaskMode = gl.GetUniformLocation(_uvBakeProgram, "maskMode");
            _uBakeFeather = gl.GetUniformLocation(_uvBakeProgram, "feather");
            _uBakeSliceAlpha = gl.GetUniformLocation(_uvBakeProgram, "sliceAlpha");
            _uBakePolyCount = gl.GetUniformLocation(_uvBakeProgram, "maskPolyCount");
            for (var i = 0; i < MaskPolyMax; i++)
                _uBakePoly[i] = gl.GetUniformLocation(_uvBakeProgram, $"maskPoly[{i}]");
            return _uBakeMask >= 0 && _uBakeMaskMode >= 0 &&
                   _uBakeFeather >= 0 && _uBakeSliceAlpha >= 0 && _uBakePolyCount >= 0;
        }
        finally
        {
            if (vs != 0) gl.DeleteShader(vs);
            if (fs != 0) gl.DeleteShader(fs);
        }
    }

    private bool TryBuildRemapProgram(OpenGL gl)
    {
        uint vs = 0;
        uint fs = 0;
        try
        {
            vs = CompileShader(gl, OpenGL.GL_VERTEX_SHADER, RemapVertexShader, out var vsLog);
            fs = CompileShader(gl, OpenGL.GL_FRAGMENT_SHADER, RemapFragmentShader, out var fsLog);
            if (vs == 0 || fs == 0)
            {
                _logger.Warn($"[Render] remap shader failed: {vsLog} {fsLog}");
                return false;
            }
            _remapProgram = LinkProgram(gl, vs, fs, "remap");
            if (_remapProgram == 0) return false;
            _uRemapVideo = gl.GetUniformLocation(_remapProgram, "videoInput");
            _uRemapVideoUv = gl.GetUniformLocation(_remapProgram, "videoInputUv");
            _uRemapLookup = gl.GetUniformLocation(_remapProgram, "uvLookup");
            _uRemapNv12 = gl.GetUniformLocation(_remapProgram, "isNv12");
            _uRemapOffset = gl.GetUniformLocation(_remapProgram, "yuvOffset");
            _uRemapMatrix = gl.GetUniformLocation(_remapProgram, "yuvMatrix");
            return _uRemapVideo >= 0 && _uRemapVideoUv >= 0 && _uRemapLookup >= 0 &&
                   _uRemapNv12 >= 0 && _uRemapOffset >= 0 && _uRemapMatrix >= 0;
        }
        finally
        {
            if (vs != 0) gl.DeleteShader(vs);
            if (fs != 0) gl.DeleteShader(fs);
        }
    }

    private uint LinkProgram(OpenGL gl, uint vertexShader, uint fragmentShader, string label)
    {
        var program = gl.CreateProgram();
        gl.AttachShader(program, vertexShader);
        gl.AttachShader(program, fragmentShader);
        gl.LinkProgram(program);
        var status = new int[1];
        gl.GetProgram(program, OpenGL.GL_LINK_STATUS, status);
        if (status[0] != 0) return program;
        _logger.Warn($"[Render] {label} program link failed: {GetProgramLog(gl, program)}");
        gl.DeleteProgram(program);
        return 0;
    }

    private readonly OpenGLControl _control;
    private readonly ILogger _logger;
    private MediaModule? _media;

    // Kinect reactivity: latest FrameStats of the freshest kinect:* source,
    // cached by tick and zeroed after 500 ms without new frames so shaders
    // never stick on a dead bridge's last values.
    private KinectMediaSource.FrameStats _kinectStats;
    private long _kinectStatsTick = -1;
    private long _kinectStatsChangedMs;

    private KinectMediaSource.FrameStats CurrentKinectStats()
    {
        if (_media == null) return default;
        KinectMediaSource.FrameStats best = default;
        var bestTick = -1L;
        foreach (var s in _media.Sources.Values)
        {
            if (s is not KinectMediaSource k) continue;
            var st = k.Stats;
            if (st.Tick > bestTick) { bestTick = st.Tick; best = st; }
        }
        if (bestTick < 0) { _kinectStatsTick = -1; return default; }
        var now = Environment.TickCount64;
        if (bestTick != _kinectStatsTick)
        {
            _kinectStatsTick = bestTick;
            _kinectStats = best;
            _kinectStatsChangedMs = now;
        }
        return now - _kinectStatsChangedMs > 500 ? default : _kinectStats;
    }
    private SceneModule? _scenes;

    /// <summary>How a layer's source fills the output (see <see cref="GetSourceFraming"/>).</summary>
    public MediaFillMode MediaMode { get; set; } = MediaFillMode.Fill;
    private MappingModule? _mapping;
    private AdvancedOutputModule? _advancedOutput;
    private PianoModule? _piano;
    private AudioModule? _audio;
    private ShaderModule? _shader;
    private GenerativeModule? _generative;
    private Vj_S0le_0.Tracking.TrackingModule? _tracking;
    private readonly uint[] _depthTexture = new uint[1];
    private byte[]? _depthPixels;
    private long _depthUploadedRevision = -1;
    private bool _depthUploadActive;

    private uint _shaderProgram;
    private int _shaderBuiltRevision = -1;
    private Dictionary<string, int> _shaderUniforms = new(StringComparer.Ordinal);
    private HashSet<string> _shaderIntUniforms = new(StringComparer.Ordinal);
    private readonly Stopwatch _shaderClock = new();
    private bool _probeShaderRequested;
    private int _probeShaderMinRevision = -1;
    private int _shaderFrame;
    private float _shaderLastTime = -1f;

    /// <summary>Center-pixel sample taken after drawing the active shader.</summary>
    public string? LastShaderProbe { get; private set; }

    public void ResetShaderProbe(int minRevision = -1)
    {
        LastShaderProbe = null;
        _probeShaderRequested = true;
        _probeShaderMinRevision = minRevision;
    }

    private uint _genProgram;
    private int _genBuiltRevision = -1;
    private readonly Dictionary<string, int> _genUniforms = new(StringComparer.Ordinal);
    private readonly Stopwatch _genClock = new();
    private bool _probeGenRequested;
    private int _probeGenMinRevision = -1;
    private int _genFrame;
    private float _genLastTime = -1f;
    private float _beatPulse;
    private long _lastOnsetCount = -1;
    private double _outScale = 1.0;
    private double _outOffX;
    private double _outOffY;
    private double _outRotDeg;
    private bool _outMirrorX;
    private bool _outMirrorY;
    private double _outCropL, _outCropT, _outCropR, _outCropB;
    private readonly uint[] _genFboIds = new uint[2];
    private readonly uint[] _genFboTexIds = new uint[2];
    private int _genFboW;
    private int _genFboH;
    private int _genReadIndex;
    private bool _genFboFailed;

    // Video snapshot for generative modes that sample the program feed
    // (particles): the topmost drawn media source is re-blitted into this
    // FBO each generative pass so the shader can read it as u_video without
    // a feedback loop on the render target.
    private readonly uint[] _genVideoFbo = new uint[1];
    private readonly uint[] _genVideoTex = new uint[1];
    private readonly uint[] _genVideoPrevTex = new uint[1];
    private int _genVideoW;
    private int _genVideoH;
    private bool _genVideoFailed;
    private IMediaSource? _genVideoSrc;
    // Frame-diff (estilo TouchDesigner cache -1): _genVideoPrevTex guarda o
    // frame anterior para u_video_prev — shaders medem movimento real.
    private int _genVideoTick = -1;
    private IMediaSource? _genVideoTickSrc;
    private int _renderTick;

    // Per-layer generative clips (schema v22): a layer with LayerData.GenMode
    // renders its mode GLSL into a private FBO sized to the layer rect, then
    // the texture is composited inside the rect like any media frame. The
    // program itself is shared through the wall per-mode cache; only the
    // FBO/texture pair is per layer.
    private sealed class LayerGenTarget
    {
        public string Mode = "";
        public uint Fbo;
        public uint Tex;
        public int W;
        public int H;
        public bool Failed;
    }
    private readonly Dictionary<string, LayerGenTarget> _layerGenTargets = new(StringComparer.Ordinal);
    private float _layerGenLastTime = -1f;
    // Layer FF_EFFECT passes (Fase 23): u_input texture + u_alpha override
    // while DrawLayerFsPass runs; -1 opacity = use shader.Settings.Alpha.
    private uint _layerFxInputTex;
    private float _layerFxOpacity = -1f;
    private readonly HashSet<string> _layerFxMissingLogged = new(StringComparer.OrdinalIgnoreCase);
    private static readonly GenerativeSettings s_fallbackGenSettings = new();

    /// <summary>Center-pixel sample taken after drawing the active generative pass.</summary>
    public string? LastGenerativeProbe { get; private set; }

    public void ResetGenerativeProbe(int minRevision = -1)
    {
        LastGenerativeProbe = null;
        _probeGenRequested = true;
        _probeGenMinRevision = minRevision;
    }

    private readonly Dictionary<string, LayerTexture> _layerTex = new(StringComparer.OrdinalIgnoreCase);
    private readonly Stopwatch _uploadWatch = new();

    private uint _nv12Program;
    private bool _nv12Ready;
    private int _uTexY = -1;
    private int _uTexUV = -1;
    private int _uOffset = -1;
    private int _uMatrix = -1;
    private int _uAlpha = -1;

    private uint _compositeProgram;
    private bool _compositeReady;
    private int _uCompTex = -1;
    private int _uCompAlpha = -1;

    private uint _mappingProgram;
    private bool _mappingReady;
    private int _uMapTex = -1;
    private int _uMapTexUV = -1;
    private int _uMapIsNv12 = -1;
    private int _uMapOffset = -1;
    private int _uMapYuvMatrix = -1;
    private int _uMapHInv = -1;
    private int _uMapAlpha = -1;
    private int _uMapInputRect = -1;
    private int _uMapBrightness = -1;
    private int _uMapContrast = -1;
    private int _uMapColorRgb = -1;
    private int _uMapMask = -1;
    private int _uMapMaskMode = -1;
    private int _uMapFeather = -1;
    private int _uMapPolyCount = -1;
    private readonly int[] _uMapPoly = new int[MaskPolyMax];
    private bool _probeMappingRequested;
    private bool _recordSizeWarned;
    private bool _compositionFrameActive;
    private readonly float[] _homography = new float[9];

    private uint _uvBakeProgram;
    private int _uBakeMask = -1;
    private int _uBakeMaskMode = -1;
    private int _uBakeFeather = -1;
    private int _uBakeSliceAlpha = -1;
    private int _uBakePolyCount = -1;
    private readonly int[] _uBakePoly = new int[MaskPolyMax];
    private bool _uvBakeReady;
    private uint _remapProgram;
    private bool _remapReady;
    private int _uRemapVideo = -1;
    private int _uRemapVideoUv = -1;
    private int _uRemapLookup = -1;
    private int _uRemapNv12 = -1;
    private int _uRemapOffset = -1;
    private int _uRemapMatrix = -1;
    private readonly uint[] _uvLookupFbo = new uint[1];
    private readonly uint[] _uvLookupTex = new uint[1];
    private int _uvLookupW;
    private int _uvLookupH;
    private int _uvLookupRevision = -1;
    private bool _uvLookupFailed;

    private readonly uint[] _masterFbo = new uint[1];
    private readonly uint[] _masterTex = new uint[1];
    private int _masterW;
    private int _masterH;
    private bool _masterFailed;

    private readonly uint[] _compositionFbo = new uint[1];
    private readonly uint[] _compositionTex = new uint[1];
    private int _compositionW;
    private int _compositionH;
    private bool _compositionFailed;
    /// <summary>Frame counter of the composition pass and of the last PREVIEW
    /// mirror. They must match for the preview to be publishable.</summary>
    private long LastCompositionFrame { get; set; }
    private long LastPreviewMirrorFrame { get; set; }
    private readonly Stopwatch _monitorCaptureClock = new();
    // Program-out feed: from 2026-12-28 the present runs on a dedicated GDI
    // thread (ProgramOutWindow), so the cap here only evita capturar mais de
    // uma vez por frame renderizado — o render loop ja' e' paced pelo
    // target_fps (default 60). 12ms deixa capturar todo tick (>=16,7ms a
    // 60fps) sem capturas redundantes no mesmo frame.
    private readonly Stopwatch _programCaptureClock = new();
    private const int ProgramCaptureIntervalMs = 12;
    private byte[]? _monitorPreviewBuffer;
    private byte[]? _monitorCompositionBuffer;
    // Piano monitor feed texture (160x120 analysis grey -> BGRA), drawn under
    // the pads in the same rect so hand-over-pad alignment holds by construction.
    private readonly uint[] _pianoFeedTex = new uint[1];
    private byte[]? _pianoFeedBgra;
    private long _pianoFeedSeq = -1;
    // Async monitor capture (PBO ping-pong): ReadPixels enqueues into a
    // PIXEL_PACK_BUFFER without waiting for the GPU; the PREVIOUS capture is
    // mapped/published on the next tick (250 ms later the GPU is long done,
    // so the map does not stall the render thread). Any failure permanently
    // falls back to the synchronous readback below.
    private readonly uint[] _monitorPreviewPbos = new uint[2];
    private readonly uint[] _monitorCompositionPbos = new uint[2];
    private int _monitorPboWrite;
    private bool _monitorPboPending;
    private bool _monitorPboFailed;
    private bool _monitorPboLogged;
    private int _monitorPboSize;
    private int _monitorPboPendingW;
    private int _monitorPboPendingH;

    // Program-out channel (Resolume-style dedicated output window): when a
    // program resolution is set, the composition/master FBOs render at that
    // resolution regardless of the UI window size, and every frame the
    // composition is read back through dedicated PBOs for the output window.
    // The readback buffer is reused — subscribers must copy before the next
    // frame (WriteableBitmap.WritePixels already does).
    private int _programW;
    private int _programH;
    // Post-transform present target: the program-out window must show the
    // SAME transformed frame the local output shows (scale/offset/rotation/
    // mirror/crop), so the composition is blitted through the transform
    // into this FBO once per frame and THAT is what gets read back.
    private readonly uint[] _programPresentFbo = new uint[1];
    private readonly uint[] _programPresentTex = new uint[1];
    private int _programPresentW;
    private int _programPresentH;
    // Pool rotativo de 4 buffers de captura: ProgramFramesReady passa a
    // referencia diretamente ao ProgramOutWindow (sem BlockCopy de 8MB por
    // frame — medido ~21ms de cap-prog). A captura acompanha o tick do
    // render (~16,7ms a 60fps), entao um slot e' reescrito em ~67ms (4
    // capturas). O apresentador drena o slot e copia para o DIB no inicio
    // do ciclo (~1-2ms), muito antes do reuso — frame rasgado so se o
    // presenter travar >67ms.
    private byte[][]? _programBuffers;
    private int _programBufIdx = -1;
    private readonly uint[] _programPbos = new uint[2];
    private int _programPboWrite;
    private bool _programPboPending;
    private bool _programPboFailed;
    private int _programPboSize;

    public event Action<byte[], byte[], int, int>? MonitorFramesReady;

    /// <summary>BGRA bottom-up frame of the composition at program resolution,
    /// fired once per rendered frame while program output is enabled.</summary>
    public event Action<byte[], int, int>? ProgramFramesReady;

    /// <summary>Program output resolution in pixels; 0x0 = off (composition
    /// renders at viewport size, legacy behavior).</summary>
    public int ProgramOutWidth => _programW;
    public int ProgramOutHeight => _programH;
    public bool ProgramOutEnabled => _programW > 0 && _programH > 0;

    /// <summary>Set the dedicated program output resolution (e.g. 1920x1080
    /// or 3840x2160). Pass 0x0 to disable. Takes effect on the next frame;
    /// FBOs reallocate lazily because they track the content viewport size.</summary>
    public void SetProgramOutput(int width, int height)
    {
        _programW = Math.Clamp(width, 0, 8192);
        _programH = Math.Clamp(height, 0, 8192);
        if (_programW == 0 || _programH == 0) { _programW = _programH = 0; }
    }

    // Alvo da captura = area cliente (pixels fisicos) da janela de saida:
    // o FBO de captura e' desenhado nesse tamanho (escala GPU/GL_LINEAR) e o
    // apresentador GDI faz BitBlt 1:1 (~2ms). Sem alvo, cai no teto
    // historico de 1280 + StretchBlt no presenter.
    private int _programCaptureTargetW;
    private int _programCaptureTargetH;

    /// <summary>Pixel size of the program-out client area; 0x0 = no target
    /// (capture uses the 1280 max-dim fallback).</summary>
    public void SetProgramCaptureTarget(int width, int height)
    {
        _programCaptureTargetW = Math.Clamp(width, 0, 8192);
        _programCaptureTargetH = Math.Clamp(height, 0, 8192);
        if (_programCaptureTargetW == 0 || _programCaptureTargetH == 0)
            _programCaptureTargetW = _programCaptureTargetH = 0;
    }

    /// <summary>Center-pixel sample taken while surfaces are mapped, for smoke evidence.</summary>
    public string? LastMappingProbe { get; private set; }

    public bool MasterCompositionReady => _masterFbo[0] != 0 && !_masterFailed;

    public bool CompositionOutputReady => _compositionFbo[0] != 0 && !_compositionFailed;

    /// <summary>
    /// True when the PREVIEW target was mirrored from the current composition
    /// frame. A false value means the console monitor cannot be trusted as a
    /// projection of the live program (the mirror has not run since the last
    /// composition pass).
    /// </summary>
    public bool IsPreviewSynchronized => MasterCompositionReady && LastPreviewMirrorFrame == LastCompositionFrame;

    /// <summary>Center-pixel sample of the composition, for "is there an image?" evidence.</summary>
    public string? LastFrameProbe { get; private set; }

    private bool _probeFrameRequested;

    /// <summary>
    /// Reads the center pixel of the composition FBO. Used by the webcam smoke:
    /// the camera opening proves the driver works, but only a non-black pixel
    /// proves a frame actually reached the output.
    /// </summary>
    private void ProbeFrame(OpenGL gl)
    {
        _probeFrameRequested = false;
        try
        {
            var w = _compositionW > 0 ? _compositionW : ViewportWidth;
            var h = _compositionH > 0 ? _compositionH : ViewportHeight;
            if (_compositionFbo[0] == 0 || w <= 0 || h <= 0) { LastFrameProbe = "no-fbo"; return; }

            var previous = new int[1];
            gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, previous);
            try
            {
                gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, _compositionFbo[0]);
                // A 16x16 block, not one pixel: a single sample can be black by
                // luck (dark clothes, a face in shadow) and prove nothing.
                const int N = 16;
                var px = new byte[N * N * 4];
                gl.ReadPixels(w / 2 - N / 2, h / 2 - N / 2, N, N,
                    OpenGL.GL_RGBA, OpenGL.GL_UNSIGNED_BYTE, px);

                long sum = 0;
                int nonBlack = 0;
                // Bands at the vertical edges reveal a stretched source: a fitted
                // 16:9 camera on a 16:10 window crops, it never shears.
                long leftBand = 0, rightBand = 0;
                for (var y = 0; y < N; y++)
                {
                    var iL = (y * N + 0) * 4;
                    var iR = (y * N + (N - 1)) * 4;
                    leftBand += (px[iL] + px[iL + 1] + px[iL + 2]) / 3;
                    rightBand += (px[iR] + px[iR + 1] + px[iR + 2]) / 3;
                }
                for (var i = 0; i < px.Length; i += 4)
                {
                    var luma = (px[i] + px[i + 1] + px[i + 2]) / 3;
                    sum += luma;
                    if (luma > 8) nonBlack++;
                }
                var avg = sum / (double)(N * N);
                var fraction = nonBlack / (double)(N * N);
                LastFrameProbe = $"avg={avg:F1}:nonblack={fraction:P0}:left={leftBand / (double)N:F1}:right={rightBand / (double)N:F1}";
            }
            finally
            {
                gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, (uint)previous[0]);
            }
        }
        catch (Exception ex)
        {
            LastFrameProbe = "error:" + ex.Message;
        }
    }

    public void RequestFrameProbe() => _probeFrameRequested = true;

    public void ResetMappingProbe()
    {
        LastMappingProbe = null;
        _probeMappingRequested = true;
    }

    private readonly uint[] _fboIds = new uint[2];
    private readonly uint[] _fboTexIds = new uint[2];
    private int _fboW;
    private int _fboH;
    private bool _fboFailed;
    private bool _probeThisTransition;

    /// <summary>Center-pixel sample taken mid-crossfade, for smoke evidence.</summary>
    public string? LastCrossfadeProbe { get; private set; }

    public void ResetCrossfadeProbe()
    {
        LastCrossfadeProbe = null;
        _probeThisTransition = false;
    }

    private sealed class LayerTexture
    {
        public readonly uint[] Ids = new uint[2];
        public int W;
        public int H;
        public bool Nv12;
        public readonly float[] Matrix = new float[9];
        public float OffsetR;
        public float OffsetG;
        public float OffsetB;
    }

    public double LastUploadMs { get; private set; }

    /// <summary>
    /// When true, Render() waits for the GPU (glFinish) and records the full
    /// submit-to-complete time. Only for the latency smoke: it stalls the
    /// pipeline, so it stays off during normal playback.
    /// </summary>
    public bool MeasureLatency { get; set; }
    private readonly System.Collections.Generic.List<double> _latencyMs = new();
    private readonly Stopwatch _latencyWatch = new();

    public (double P50, double P95, int Samples) GetLatencyStats()
    {
        if (_latencyMs.Count == 0) return (0, 0, 0);
        var sorted = new System.Collections.Generic.List<double>(_latencyMs);
        sorted.Sort();
        double At(double q)
        {
            var idx = (int)Math.Round((sorted.Count - 1) * q);
            return sorted[Math.Clamp(idx, 0, sorted.Count - 1)];
        }
        return (At(0.50), At(0.95), sorted.Count);
    }

    public string Name => "Render";
    public ModuleHealth Health { get; private set; } = ModuleHealth.Healthy;
    public string? LastError { get; private set; }
    public bool SimulateFailure { get; set; }

    /// <summary>
    /// One video-wall cell in window pixel coordinates. SceneIndex selects
    /// which scene the cell composites; -1 or out-of-range falls back to the
    /// media primary source.
    /// </summary>
    public readonly record struct WallCell(int X, int Y, int Width, int Height, int SceneIndex,
        string? ShaderFile = null, bool Enabled = true, IMediaSource? Source = null, bool OverrideSource = false,
        WallCalibration? Calibration = null);
    public bool WallIdentify { get; set; }

    private WallCell[]? _wallCells;

    /// <summary>Enable/disable video-wall rendering. Null or empty = normal single view.</summary>
    public void SetWallCells(IReadOnlyList<WallCell>? cells)
    {
        if (cells == null || cells.Count == 0) { _wallCells = null; return; }
        var arr = new WallCell[cells.Count];
        for (var i = 0; i < cells.Count; i++) arr[i] = cells[i];
        _wallCells = arr;
    }

    /// <summary>Active wall cell count (0 = single view). Smoke/tests assert on this.</summary>
    public int WallCellCount => _wallCells?.Length ?? 0;

    /// <summary>
    /// Global output transform (Resolume Output Transformation): uniform scale
    /// plus fractional offsets applied to the composed program on the
    /// single-view path. Identity values disable the transform.
    /// </summary>
    public void SetOutputTransform(double scale, double offsetX, double offsetY,
        double rotationDeg = 0, bool mirrorX = false, bool mirrorY = false,
        double cropLeft = 0, double cropTop = 0, double cropRight = 0, double cropBottom = 0)
    {
        _outScale = Math.Clamp(scale, 0.05, 8.0);
        _outOffX = Math.Clamp(offsetX, -1.0, 1.0);
        _outOffY = Math.Clamp(offsetY, -1.0, 1.0);
        _outRotDeg = Math.Clamp(rotationDeg, -180.0, 180.0);
        _outMirrorX = mirrorX;
        _outMirrorY = mirrorY;
        _outCropL = Math.Clamp(cropLeft, 0.0, 0.45);
        _outCropT = Math.Clamp(cropTop, 0.0, 0.45);
        _outCropR = Math.Clamp(cropRight, 0.0, 0.45);
        _outCropB = Math.Clamp(cropBottom, 0.0, 0.45);
    }

    /// <summary>True when the transform is identity — callers can take the
    /// plain fullscreen blit path.</summary>
    private bool OutputTransformIsIdentity =>
        Math.Abs(_outScale - 1.0) < 0.001 && Math.Abs(_outOffX) < 0.001 && Math.Abs(_outOffY) < 0.001
        && Math.Abs(_outRotDeg) < 0.01 && !_outMirrorX && !_outMirrorY
        && _outCropL < 0.001 && _outCropT < 0.001 && _outCropR < 0.001 && _outCropB < 0.001;

    public int ViewportWidth { get; private set; }
    /// <summary>Internal render scale (supersampling): the program renders at
    /// viewport×scale into the composition/master FBOs and is presented
    /// downscaled — used to simulate 4K output on lower-res displays.
    /// Wall cells always render at native monitor resolution.</summary>
    public float RenderScale { get; set; } = 1f;
    /// <summary>Resolution multiplier for per-layer shader chains.</summary>
    public double LayerFxResolutionScale { get; set; } = 1.0;
    private int _maxLayerFxTextureSize;
    private int _screenW, _screenH;
    /// <summary>Physical pixels per WPF DIP of the GL control — 1.0 at 96 DPI,
    /// 1.5 on a 4K screen at 150% scaling. Wall cells arrive in DIPs and are
    /// converted with this before hitting the GL viewport.</summary>
    public double DipToPixelScale { get; private set; } = 1.0;
    // VisualTreeHelper.GetDpi per frame percorre a arvore visual; cacheado e
    // revalidado em mudanca de tamanho ou no maximo 1x/s (troca de monitor/DPI).
    private double _dpiScaleX = 1.0, _dpiScaleY = 1.0;
    private double _lastDpiControlW = -1, _lastDpiControlH = -1;
    private long _lastDpiCheckMs;
    public int ViewportHeight { get; private set; }
    public string GlVersion { get; private set; } = "unknown";
    public string GlRenderer { get; private set; } = "unknown";
    /// <summary>True when the context reports OpenGL >= 4.5.</summary>
    public bool GlVersionOk { get; private set; } = true;

    private static bool ParseGlVersionOk(string version)
    {
        // "4.6.0 - Build ..." / "3.3.0 ..." / "Compatibility Profile ..."
        var span = version.AsSpan();
        var dot = span.IndexOf('.');
        if (dot <= 0) return true; // unparseable: don't penalize unknown drivers
        if (!int.TryParse(span[..dot], out var major)) return true;
        var rest = span[(dot + 1)..];
        var end = rest.IndexOfAny(' ', '.');
        var minorStr = end < 0 ? rest : rest[..end];
        return !int.TryParse(minorStr, out var minor) || major > 4 || (major == 4 && minor >= 5);
    }

    public RenderModule(OpenGLControl control, ILogger logger)
    {
        _control = control;
        _logger = logger;
    }

    public void SetMediaModule(MediaModule media) => _media = media;

    public void SetSceneModule(SceneModule scenes) => _scenes = scenes;

    // ---- Deck scene thumbnails: round-robin tiny-FBO renders of every scene,
    // read back as BGRA and handed to the UI for the // DECK cells. One scene
    // per ~120ms keeps the cost negligible while the whole deck refreshes
    // about once a second. ----
    private readonly uint[] _thumbFbo = new uint[1];
    private readonly uint[] _thumbTex = new uint[1];
    private const int ThumbW = 160;
    private const int ThumbH = 90;
    private int _thumbCursor;
    private int _thumbIntervalMs = 120;
    private long _thumbNextMs;
    private bool _thumbFailed;
    public bool DeckThumbnails { get; set; } = true;
    public event Action<int, byte[], int, int>? SceneThumbnailReady;

    // Preview is independent of the program and runs only while the browser is open.
    public string? PreviewEffectMode { get; set; }
    public event Action<byte[], int, int>? EffectPreviewReady;
    private long _effectPreviewNextMs;

    private void MaybeRenderEffectPreview(OpenGL gl)
    {
        var mode = PreviewEffectMode;
        if (mode == null || EffectPreviewReady == null || !GenerativeModule.IsValidModeName(mode)
            || GenerativeModule.ModeRequiresFeedback(mode)) return;
        var now = Environment.TickCount64;
        if (now < _effectPreviewNextMs) return;
        _effectPreviewNextMs = now + 200;
        if (!EnsureThumbFbo(gl)) return;
        var entry = EnsureWallGenProgram(gl, mode);
        if (entry == null) return;
        var fbo = new int[1];
        var viewport = new int[4];
        gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, fbo);
        gl.GetInteger(OpenGL.GL_VIEWPORT, viewport);
        var blend = gl.IsEnabled(OpenGL.GL_BLEND);
        var scissor = gl.IsEnabled(OpenGL.GL_SCISSOR_TEST);
        var scissorBox = new int[4];
        if (scissor) gl.GetInteger(OpenGL.GL_SCISSOR_BOX, scissorBox);
        var pixels = new byte[ThumbW * ThumbH * 4];
        try
        {
            if (blend) gl.Disable(OpenGL.GL_BLEND);
            if (scissor) gl.Disable(OpenGL.GL_SCISSOR_TEST);
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, _thumbFbo[0]);
            gl.Viewport(0, 0, ThumbW, ThumbH);
            gl.MatrixMode(OpenGL.GL_PROJECTION);
            gl.LoadIdentity();
            gl.MatrixMode(OpenGL.GL_MODELVIEW);
            gl.LoadIdentity();
            gl.ClearColor(0f, 0f, 0f, 1f);
            gl.Clear(OpenGL.GL_COLOR_BUFFER_BIT);
            gl.UseProgram(entry.Program);
            gl.Disable(OpenGL.GL_TEXTURE_2D);
            SetGenerativeUniforms(gl, (float)_genClock.Elapsed.TotalSeconds, 0.2f, 1f,
                ThumbW, ThumbH, _audio?.LowBand ?? 0f, _audio?.MidBand ?? 0f,
                _audio?.HighBand ?? 0f, _generative?.Settings ?? s_fallbackGenSettings,
                hasPrev: false, uniforms: entry.Uniforms);
            DrawFullscreenQuad(gl);
            gl.ReadPixels(0, 0, ThumbW, ThumbH, OpenGL.GL_BGRA, OpenGL.GL_UNSIGNED_BYTE, pixels);
            FlipRowsBgra(pixels, ThumbW, ThumbH);
        }
        catch (Exception ex)
        {
            _logger.Warn("[Effects] preview failed: " + ex.Message);
            PreviewEffectMode = null;
            return;
        }
        finally
        {
            gl.UseProgram(0);
            gl.Enable(OpenGL.GL_TEXTURE_2D);
            gl.ActiveTexture(OpenGL.GL_TEXTURE0);
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, (uint)fbo[0]);
            gl.Viewport(viewport[0], viewport[1], viewport[2], viewport[3]);
            if (blend) gl.Enable(OpenGL.GL_BLEND);
            if (scissor) { gl.Enable(OpenGL.GL_SCISSOR_TEST); gl.Scissor(scissorBox[0], scissorBox[1], scissorBox[2], scissorBox[3]); }
        }
        EffectPreviewReady?.Invoke(pixels, ThumbW, ThumbH);
    }

    private void MaybeRenderSceneThumbnail(OpenGL gl)
    {
        var scenes = _scenes;
        if (!DeckThumbnails || scenes == null || Blackout) return;
        var now = Environment.TickCount64;
        if (now < _thumbNextMs) return;
        _thumbNextMs = now + _thumbIntervalMs;
        var count = scenes.SceneCount;
        if (count <= 0) return;
        var index = _thumbCursor++ % count;
        if (!EnsureThumbFbo(gl)) return;

        var previous = new int[1];
        gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, previous);
        var saveW = ViewportWidth;
        var saveH = ViewportHeight;
        var pixels = new byte[ThumbW * ThumbH * 4];
        var thumbSw = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            ViewportWidth = ThumbW;
            ViewportHeight = ThumbH;
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, _thumbFbo[0]);
            gl.Viewport(0, 0, ThumbW, ThumbH);
            gl.MatrixMode(OpenGL.GL_PROJECTION);
            gl.LoadIdentity();
            gl.MatrixMode(OpenGL.GL_MODELVIEW);
            gl.LoadIdentity();
            gl.Clear(OpenGL.GL_COLOR_BUFFER_BIT | OpenGL.GL_DEPTH_BUFFER_BIT | OpenGL.GL_STENCIL_BUFFER_BIT);
            DrawMediaFor(gl, scenes.LayersForScene(index), false);
            gl.ReadPixels(0, 0, ThumbW, ThumbH, OpenGL.GL_BGRA, OpenGL.GL_UNSIGNED_BYTE, pixels);
            FlipRowsBgra(pixels, ThumbW, ThumbH);
            SceneThumbnailReady?.Invoke(index, pixels, ThumbW, ThumbH);
        }
        catch (Exception ex)
        {
            _logger.Warn($"[Deck] scene thumbnail {index} failed: {ex.Message}");
        }
        finally
        {
            ViewportWidth = saveW;
            ViewportHeight = saveH;
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, (uint)previous[0]);
            gl.Viewport(0, 0, saveW, saveH);
        }
        // Backoff adaptativo: a 160x90 o custo é dominado pelos passes de
        // layer (point cloud processa os 77k vértices mesmo em miniatura).
        // Em cena pesada o thumb custava ~5-10ms e rodava quase todo tick
        // (~8fps => período ≈ intervalo de 120ms). Se o render estoura
        // ~6ms, espaça até 600ms; se fica barato, volta a 120ms.
        thumbSw.Stop();
        var ms = thumbSw.Elapsed.TotalMilliseconds;
        if (ms > 6.0) _thumbIntervalMs = (int)Math.Min(_thumbIntervalMs * 1.6, 600);
        else if (ms < 3.0) _thumbIntervalMs = (int)Math.Max(_thumbIntervalMs * 0.8, 120);
    }

    private static void FlipRowsBgra(byte[] px, int w, int h)
    {
        var stride = w * 4;
        var row = new byte[stride];
        for (var y = 0; y < h / 2; y++)
        {
            var top = y * stride;
            var bottom = (h - 1 - y) * stride;
            Array.Copy(px, top, row, 0, stride);
            Array.Copy(px, bottom, px, top, stride);
            Array.Copy(row, 0, px, bottom, stride);
        }
    }

    private bool EnsureThumbFbo(OpenGL gl)
    {
        if (_thumbFailed || _thumbFbo[0] != 0) return _thumbFbo[0] != 0;
        try
        {
            var previous = new int[1];
            gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, previous);
            gl.GenTextures(1, _thumbTex);
            gl.BindTexture(OpenGL.GL_TEXTURE_2D, _thumbTex[0]);
            gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_MIN_FILTER, OpenGL.GL_LINEAR);
            gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_MAG_FILTER, OpenGL.GL_LINEAR);
            gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_WRAP_S, OpenGL.GL_CLAMP_TO_EDGE);
            gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_WRAP_T, OpenGL.GL_CLAMP_TO_EDGE);
            gl.TexImage2D(OpenGL.GL_TEXTURE_2D, 0, OpenGL.GL_RGBA8,
                ThumbW, ThumbH, 0, OpenGL.GL_BGRA, OpenGL.GL_UNSIGNED_BYTE, IntPtr.Zero);
            gl.GenFramebuffersEXT(1, _thumbFbo);
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, _thumbFbo[0]);
            gl.FramebufferTexture2DEXT(OpenGL.GL_FRAMEBUFFER_EXT, OpenGL.GL_COLOR_ATTACHMENT0_EXT,
                OpenGL.GL_TEXTURE_2D, _thumbTex[0], 0);
            var status = gl.CheckFramebufferStatusEXT(OpenGL.GL_FRAMEBUFFER_EXT);
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, (uint)previous[0]);
            gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
            if (status != OpenGL.GL_FRAMEBUFFER_COMPLETE_EXT)
            {
                _thumbFailed = true;
                return false;
            }
            return true;
        }
        catch (Exception ex)
        {
            _thumbFailed = true;
            _logger.Warn("[Deck] thumbnail FBO failed: " + ex.Message);
            return false;
        }
    }

    public void SetMappingModule(MappingModule mapping) => _mapping = mapping;

    public void SetAdvancedOutputModule(AdvancedOutputModule advancedOutput) => _advancedOutput = advancedOutput;

    public void SetPianoModule(PianoModule piano) => _piano = piano;

    public void SetAudioModule(AudioModule audio) => _audio = audio;

    public void SetShaderModule(ShaderModule shader) => _shader = shader;

    public void SetGenerativeModule(GenerativeModule generative) => _generative = generative;

    public void SetTrackingModule(Vj_S0le_0.Tracking.TrackingModule tracking) => _tracking = tracking;

    /// <summary>Optional recorder fed with the final composited frame.</summary>
    public VideoRecorder? Recorder { get; set; }

    /// <summary>Optional NDI program output fed with the same clean composition frame.</summary>
    public NdiSender? NdiSender { get; set; }

    /// <summary>Master dimmer 0..1 applied only at final present (output stays
    /// clean for recorder/NDI/monitors). Momentary — not persisted; 1 = full.</summary>
    public float MasterDimmer { get; set; } = 1f;

    /// <summary>PANIC/blackout: while on, Render only clears to black and
    /// skips composition, monitor publish and recorder capture — the projector
    /// goes dark instantly without touching project state. Toggling off
    /// resumes the exact live program.</summary>
    public bool Blackout { get; set; }

    public void Initialize()
    {
        try
        {
            var gl = _control.OpenGL;
            GlVersion = gl.GetString(OpenGL.GL_VERSION) ?? "unknown";
            GlRenderer = gl.GetString(OpenGL.GL_RENDERER) ?? "unknown";
            GlVersionOk = ParseGlVersionOk(GlVersion);
            if (!GlVersionOk)
                _logger.Warn($"[Render] OpenGL {GlVersion} below recommended 4.5 — some features may degrade");
            gl.ClearColor(0f, 0f, 0f, 1f);
            gl.Disable(OpenGL.GL_DEPTH_TEST);
            gl.Enable(OpenGL.GL_TEXTURE_2D);
            gl.Enable(OpenGL.GL_BLEND);
            gl.BlendFunc(OpenGL.GL_SRC_ALPHA, OpenGL.GL_ONE_MINUS_SRC_ALPHA);
            _shaderClock.Start();
            _genClock.Start();

            _nv12Ready = TryBuildNv12Program(gl);
            if (_nv12Ready)
            {
                // Picked up by MediaFoundationVideoSource the next time it opens
                // a file, so it negotiates NV12 and the GPU does the conversion.
                MediaFoundationVideoSource.PreferNv12 = true;
                _logger.Info("[Render] NV12 GPU color conversion ready");
            }
            else
            {
                _logger.Warn("[Render] NV12 shader unavailable; video stays on RGB32 (CPU conversion)");
            }

            _compositeReady = TryBuildCompositeProgram(gl);
            if (!_compositeReady)
                _logger.Warn("[Render] Crossfade composite shader unavailable; scene switches fall back to a simple overlay");

            _mappingReady = TryBuildMappingProgram(gl);
            if (!_mappingReady)
                _logger.Warn("[Render] Mapping shader unavailable; surfaces fall back to unwarped layers");
            else
                _logger.Info("[Render] Projection mapping shader ready (homography, rect/ellipse mask)");

            _uvBakeReady = TryBuildUvBakeProgram(gl);
            _remapReady = TryBuildRemapProgram(gl);
            if (_uvBakeReady && _remapReady)
                _logger.Info("[Render] UV lookup/remap pipeline ready (RGBA32F)");
            else
                _logger.Warn("[Render] UV lookup/remap unavailable; legacy geometry mapping remains active");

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

    // ---- Per-pass render profiler (DEBUG telemetry, ~zero cost) ----
    // render_ms media só o total; quando o frame está lento é preciso saber
    // QUAL passe come o tempo (content draw, mirror, program present, PBO
    // captures, thumbnails). TimePass acumula por nome; a janela de 10s é
    // drenada por MainWindow no log [PERF].
    private sealed class PassStat
    {
        public double Sum;
        public long Count;
        public double Max;
        public void Add(double ms) { Sum += ms; Count++; if (ms > Max) Max = ms; }
    }

    private readonly Dictionary<string, PassStat> _passWindow = new(StringComparer.Ordinal);

    private void TimePass(string name, Action a)
    {
        var t0 = Stopwatch.GetTimestamp();
        try { a(); }
        finally
        {
            var ms = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
            if (!_passWindow.TryGetValue(name, out var s)) _passWindow[name] = s = new PassStat();
            s.Add(ms);
        }
    }

    /// <summary>Drena as médias por passe desde a última chamada (log [PERF]).</summary>
    public string ConsumePassStatsWindow()
    {
        var sb = new StringBuilder();
        foreach (var kv in _passWindow)
        {
            if (sb.Length > 0) sb.Append(' ');
            sb.Append(kv.Key).Append('=')
              .Append((kv.Value.Sum / Math.Max(1, kv.Value.Count)).ToString("F1"))
              .Append('/').Append(kv.Value.Max.ToString("F0"));
        }
        _passWindow.Clear();
        return sb.ToString();
    }

    public void Render()
    {
        try
        {
            _renderTick++;
            var gl = _control.OpenGL;
            if (MeasureLatency) _latencyWatch.Restart();
            PrepareViewport(gl);
            if (Blackout)
            {
                RenderBlackout(gl);
                return;
            }

            gl.MatrixMode(OpenGL.GL_PROJECTION);
            gl.LoadIdentity();
            gl.MatrixMode(OpenGL.GL_MODELVIEW);
            gl.LoadIdentity();

            var wallCells = _wallCells;
            var advancedReady = _advancedOutput is { Enabled: true, HasRenderableSlices: true };
            var remapPath = advancedReady &&
                _advancedOutput is { UseUvRemap: true } &&
                _uvBakeReady && _remapReady && _mapping != null;
            // The non-remap advanced path still needs surface feeds for its
            // slices; without them the normal program path takes over.
            var advancedDraw = advancedReady && _mapping != null &&
                (remapPath || _mapping.HasVisibleSurfaces);

            var programOut = ResolveContentViewport(wallCells);

            // Non-remap paths render into the composition FBO so the
            // COMPOSITION monitor always mirrors the live output frame.
            var compBound = false;
            var previousFbo = 0u;
            _compositionFrameActive = false;
            if ((wallCells == null && !remapPath) || (wallCells != null && programOut))
            {
                compBound = TryBeginComposition(gl, out previousFbo);
                _compositionFrameActive = compBound;
            }

            TimePass("content", () => RenderContentPass(gl, wallCells, advancedDraw, remapPath));

            if (compBound)
            {
                PresentCompositionPath(gl, previousFbo);
            }
            else if (remapPath)
            {
                PresentRemapPath(gl, programOut);
            }

            RestoreScreenViewport(gl);
            if (_probeFrameRequested) ProbeFrame(gl);
            if (_probeGenRequested) ProbeGenerative(gl);
            CaptureAfterFrame(gl);
            _compositionFrameActive = false;
            if (Health == ModuleHealth.Degraded) Health = ModuleHealth.Healthy;
        }
        catch (Exception ex)
        {
            Health = ModuleHealth.Faulted;
            LastError = ex.Message;
            _logger.Error("Render failed", ex);
        }
    }

    /// <summary>DPI cache + viewport fisico + clear do backbuffer (1x por frame,
    /// antes de qualquer desenho).</summary>
    private void PrepareViewport(OpenGL gl)
    {
        // GL works in physical pixels; WPF lays out in DIPs. Multiply by
        // the monitor DPI scale so UHD/4K outputs stay pixel-perfect.
        var controlW = _control.ActualWidth;
        var controlH = _control.ActualHeight;
        var dpiNowMs = Environment.TickCount64;
        if (_lastDpiControlW != controlW || _lastDpiControlH != controlH
            || dpiNowMs - _lastDpiCheckMs >= 1000)
        {
            var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(_control);
            _dpiScaleX = dpi.DpiScaleX > 0 ? dpi.DpiScaleX : 1.0;
            _dpiScaleY = dpi.DpiScaleY > 0 ? dpi.DpiScaleY : 1.0;
            _lastDpiControlW = controlW;
            _lastDpiControlH = controlH;
            _lastDpiCheckMs = dpiNowMs;
        }
        DipToPixelScale = _dpiScaleX;
        ViewportWidth = Math.Max(0, (int)Math.Round(controlW * _dpiScaleX));
        ViewportHeight = Math.Max(0, (int)Math.Round(controlH * _dpiScaleY));
        if (ViewportWidth > 0 && ViewportHeight > 0)
            gl.Viewport(0, 0, ViewportWidth, ViewportHeight);
        gl.Clear(OpenGL.GL_COLOR_BUFFER_BIT | OpenGL.GL_DEPTH_BUFFER_BIT | OpenGL.GL_STENCIL_BUFFER_BIT);
    }

    private void RenderBlackout(OpenGL gl)
    {
        _compositionFrameActive = false;
        // Keep the output-present target honest during blackout: the
        // program window goes black via CaptureProgramFrame, so the
        // FBO the COMPOSITION monitor reads must go black too.
        if (_programPresentFbo[0] != 0)
        {
            var prev = new int[1];
            gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, prev);
            try
            {
                gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, _programPresentFbo[0]);
                gl.ClearColor(0f, 0f, 0f, 1f);
                gl.Clear(OpenGL.GL_COLOR_BUFFER_BIT);
            }
            finally
            {
                gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, (uint)prev[0]);
            }
        }
    }

    /// <summary>Resolve a resolucao de conteudo do frame (program-out dedicado,
    /// supersample ou backbuffer) e devolve se o program-out esta ativo.</summary>
    private bool ResolveContentViewport(WallCell[]? wallCells)
    {
        // Supersample: content passes render into FBOs at viewport×scale
        // while screen-space overlays/monitors keep the real backbuffer
        // size. Wall cells skip this — each monitor renders natively.
        _screenW = ViewportWidth;
        _screenH = ViewportHeight;
        var ss = Math.Clamp(RenderScale, 1f, 4f);
        // Dedicated program out (Resolume-style clean feed): content
        // renders at the configured output resolution regardless of the
        // UI window size — the composition FBO and the master preview
        // target both track this size, and the backbuffer present scales
        // it down with aspect fit.
        var programOut = ProgramOutEnabled;
        if (programOut)
        {
            ViewportWidth = _programW;
            ViewportHeight = _programH;
        }
        else if (ss > 1.01f && wallCells == null && _screenW > 0 && _screenH > 0)
        {
            ViewportWidth = Math.Min(8192, (int)Math.Round(_screenW * ss));
            ViewportHeight = Math.Min(8192, (int)Math.Round(_screenH * ss));
        }
        return programOut;
    }

    private void RenderContentPass(OpenGL gl, WallCell[]? wallCells, bool advancedDraw, bool remapPath)
    {
        if (wallCells != null)
        {
            RenderWall(gl, wallCells);
        }
        else if (advancedDraw)
        {
            if (remapPath)
            {
                DrawUvRemappedOutput(gl, _advancedOutput!, _mapping!);
                _compositionFrameActive = true;
                // Back to backbuffer space for probes/overlays.
                ViewportWidth = _screenW;
                ViewportHeight = _screenH;
                gl.Viewport(0, 0, _screenW, _screenH);
                if (_probeMappingRequested) ProbeMapping(gl);
                if (_probeFrameRequested) ProbeFrame(gl);
                if (_probeGenRequested) ProbeGenerative(gl);
            }
            else
            {
                DrawAdvancedOutput(gl, _advancedOutput!, _mapping!);
                DrawProgramEffects(gl);
            }
        }
        else if (_mapping is { HasVisibleSurfaces: true } mappingLegacy)
        {
            DrawMapping(gl, mappingLegacy);
            DrawProgramEffects(gl);
        }
        else
        {
            DrawMedia(gl);
            DrawProgramEffects(gl);
        }
    }

    /// <summary>Finaliza o caminho normal: espelha/desenha preview, restaura
    /// o backbuffer e apresenta a composicao + overlays.</summary>
    private void PresentCompositionPath(OpenGL gl, uint previousFbo)
    {
        // Mirror BEFORE restoring the viewport: the master target
        // tracks ViewportWidth, so under program-out it allocates at
        // program resolution and copies the composition 1:1 (the
        // preview/monitor path then publishes program-res frames).
        // While auditioning a non-active scene this renders that
        // scene instead of mirroring (Arena on-deck semantics).
        TimePass("mirror", () => MirrorOrRenderPreview(gl));
        ViewportWidth = _screenW;
        ViewportHeight = _screenH;
        gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, previousFbo);
        gl.Viewport(0, 0, _screenW, _screenH);
        gl.MatrixMode(OpenGL.GL_PROJECTION);
        gl.LoadIdentity();
        gl.MatrixMode(OpenGL.GL_MODELVIEW);
        gl.LoadIdentity();
        TimePass("present", () => { DrawCompositionPresent(gl); RenderProgramPresent(gl); });
        // Operator-only overlays: drawn after the composition is
        // presented/mirrored so they never leak into the recorded file
        // or the PREVIEW/COMPOSITION monitors.
        TimePass("overlays", () => DrawDiagnosticOverlays(gl));
    }

    /// <summary>Finaliza o caminho de remap UV (sem FBO de composicao bound):
    /// mirror no tamanho de conteudo e present do program-out.</summary>
    private void PresentRemapPath(OpenGL gl, bool programOut)
    {
        // The UV remap path writes the composition FBO from inside
        // DrawUvRemappedOutput, so the composition is already on screen
        // here — but nothing mirrors it to the PREVIEW target. Without
        // this the console monitor shows the scene program (what
        // EnsureMasterComposition draws as a feed) while the output
        // shows the remapped composition: two different frames, which
        // is exactly the preview/live divergence this pass exists to
        // prevent. Mirror once, after the live present, so both
        // viewports come from the same composition texture.
        // Under program-out the mirror must run at content
        // (program) resolution so master matches composition 1:1.
        if (programOut)
        {
            ViewportWidth = _programW;
            ViewportHeight = _programH;
        }
        TimePass("mirror", () => MirrorOrRenderPreview(gl));
        if (programOut)
        {
            ViewportWidth = _screenW;
            ViewportHeight = _screenH;
            gl.Viewport(0, 0, _screenW, _screenH);
        }
        // The UV-remap path also fills _compositionFbo — the program-out
        // feed must be fed here too, otherwise the dedicated window
        // freezes on black whenever remap is active.
        TimePass("present", () => RenderProgramPresent(gl));
        TimePass("overlays", () => DrawDiagnosticOverlays(gl));
    }

    /// <summary>Safety: nunca deixa o viewport logico escalado para trabalho
    /// em espaco de tela (overlays, captura, gravador).</summary>
    private void RestoreScreenViewport(OpenGL gl)
    {
        if (ViewportWidth != _screenW || ViewportHeight != _screenH)
        {
            ViewportWidth = _screenW;
            ViewportHeight = _screenH;
            gl.Viewport(0, 0, _screenW, _screenH);
        }
    }

    /// <summary>Probes pos-frame, flush, capturas (monitor/program/gravador/NDI),
    /// medicao de latencia e thumbnails. Roda depois de todo o desenho.</summary>
    private void CaptureAfterFrame(OpenGL gl)
    {
        gl.Flush();
        TimePass("cap-mon", () => CaptureMonitorFrames(gl));
        TimePass("cap-prog", () => CaptureProgramFrame(gl));
        if (MeasureLatency)
        {
            gl.Finish();
            _latencyWatch.Stop();
            if (_latencyMs.Count < 60000) _latencyMs.Add(_latencyWatch.Elapsed.TotalMilliseconds);
        }
        // Capture happens after the latency probe on purpose: the readback
        // stall must not be counted as GPU render time.
        if (Recorder is { IsRecording: true } recorder) TimePass("cap-rec", () => CaptureForRecording(gl, recorder));
        if (NdiSender is { Enabled: true } ndiSender) TimePass("cap-ndi", () => CaptureForNdi(gl, ndiSender));
        TimePass("thumbs", () =>
        {
            MaybeRenderSceneThumbnail(gl);
            MaybeRenderEffectPreview(gl);
            MaybeRenderShaderThumbnail(gl);
        });
    }

    private void DrawMedia(OpenGL gl)
    {
        // A/B crossfader wins over timed transitions: explicit mixer state.
        if (_scenes is { CrossfaderEngaged: true } xf)
        {
            var pos = (float)xf.CrossfaderPosition;
            if (pos <= 0.001f) { DrawMediaFor(gl, xf.CrossfaderLayersA, false); return; }
            if (pos >= 0.999f) { DrawMediaFor(gl, xf.CrossfaderLayersB, false); return; }
            DrawSceneBlend(gl, xf.CrossfaderLayersA, xf.CrossfaderLayersB, pos, "fade");
            return;
        }
        if (_scenes is { Transitioning: true } scenes)
        {
            DrawCrossfade(gl, scenes);
            return;
        }

        // Scene-aware paths (empty scene = black, Arena semantics) pass
        // allowPrimaryFallback:false; the primary-source fallback only
        // remains for the no-scene-module legacy path.
        DrawMediaFor(gl, _scenes?.Layers, _scenes == null);
    }

    private void DrawMediaFor(OpenGL gl, IReadOnlyList<SceneLayer>? layers, bool allowPrimaryFallback = true)
    {
        if (layers != null && layers.Count > 0)
        {
            foreach (var layer in layers)
            {
                var layerAlpha = (float)layer.Opacity;
                if (layerAlpha > 0.001f) DrawSceneLayer(gl, layer, layerAlpha);
            }
            return;
        }
        if (!allowPrimaryFallback) return;

        // Scenes without media layers (or no scene module) fall back to the
        // module primary source, preserving the pre-scene behavior.
        var src = _media?.PrimarySource;
        if (src != null) DrawLayer(gl, src, 1f);
    }
}
