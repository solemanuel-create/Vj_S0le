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
    private int _fingerDiagTick;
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
    // Fase 24.5 — u_finger_video: snapshot dedicado da câmera de tracking
    // (TrackingModule.HandCameraSource — HD User Facing), usado dentro dos
    // retângulos de dedo quando presente. Sem prev-texture (não há
    // frame-diff aqui) e só renderiza com dedo ativo.
    private readonly uint[] _fingerVideoFbo = new uint[1];
    private readonly uint[] _fingerVideoTex = new uint[1];
    private int _fingerVideoW;
    private int _fingerVideoH;
    private long _fingerVideoTick = -1;
    private IMediaSource? _fingerVideoTickSrc;
    private bool _fingerVideoFailed;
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
    private byte[]? _programBuffer;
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
    private int _screenW, _screenH;
    /// <summary>Physical pixels per WPF DIP of the GL control — 1.0 at 96 DPI,
    /// 1.5 on a 4K screen at 150% scaling. Wall cells arrive in DIPs and are
    /// converted with this before hitting the GL viewport.</summary>
    public double DipToPixelScale { get; private set; } = 1.0;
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
        _thumbNextMs = now + 120;
        var count = scenes.SceneCount;
        if (count <= 0) return;
        var index = _thumbCursor++ % count;
        if (!EnsureThumbFbo(gl)) return;

        var previous = new int[1];
        gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, previous);
        var saveW = ViewportWidth;
        var saveH = ViewportHeight;
        var pixels = new byte[ThumbW * ThumbH * 4];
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

    public void Render()
    {
        try
        {
            _renderTick++;
            var gl = _control.OpenGL;
            if (MeasureLatency) _latencyWatch.Restart();
            // GL works in physical pixels; WPF lays out in DIPs. Multiply by
            // the monitor DPI scale so UHD/4K outputs stay pixel-perfect.
            var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(_control);
            DipToPixelScale = dpi.DpiScaleX > 0 ? dpi.DpiScaleX : 1.0;
            ViewportWidth = Math.Max(0, (int)Math.Round(_control.ActualWidth * dpi.DpiScaleX));
            ViewportHeight = Math.Max(0, (int)Math.Round(_control.ActualHeight * dpi.DpiScaleY));
            if (ViewportWidth > 0 && ViewportHeight > 0)
                gl.Viewport(0, 0, ViewportWidth, ViewportHeight);
            gl.Clear(OpenGL.GL_COLOR_BUFFER_BIT | OpenGL.GL_DEPTH_BUFFER_BIT | OpenGL.GL_STENCIL_BUFFER_BIT);
            if (Blackout)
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
                // Fase 24.3 — overlay de mãos (esqueleto/satélites): dentro
                // do passe de conteúdo, então aparece em shader, generativo
                // e modo só-vídeo (composition FBO -> program out).
                DrawHandOverlay(gl);
            }

            if (compBound)
            {
                // Mirror BEFORE restoring the viewport: the master target
                // tracks ViewportWidth, so under program-out it allocates at
                // program resolution and copies the composition 1:1 (the
                // preview/monitor path then publishes program-res frames).
                // While auditioning a non-active scene this renders that
                // scene instead of mirroring (Arena on-deck semantics).
                MirrorOrRenderPreview(gl);
                ViewportWidth = _screenW;
                ViewportHeight = _screenH;
                gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, previousFbo);
                gl.Viewport(0, 0, _screenW, _screenH);
                gl.MatrixMode(OpenGL.GL_PROJECTION);
                gl.LoadIdentity();
                gl.MatrixMode(OpenGL.GL_MODELVIEW);
                gl.LoadIdentity();
                DrawCompositionPresent(gl);
                RenderProgramPresent(gl);
                // Operator-only overlays: drawn after the composition is
                // presented/mirrored so they never leak into the recorded file
                // or the PREVIEW/COMPOSITION monitors.
                DrawDiagnosticOverlays(gl);
            }
            else if (remapPath)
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
                MirrorOrRenderPreview(gl);
                if (programOut)
                {
                    ViewportWidth = _screenW;
                    ViewportHeight = _screenH;
                    gl.Viewport(0, 0, _screenW, _screenH);
                }
                // The UV-remap path also fills _compositionFbo — the program-out
                // feed must be fed here too, otherwise the dedicated window
                // freezes on black whenever remap is active.
                RenderProgramPresent(gl);
                DrawDiagnosticOverlays(gl);
            }

            // Safety: never leave the logical viewport scaled for
            // screen-space work (overlays, capture, recorder).
            if (ViewportWidth != _screenW || ViewportHeight != _screenH)
            {
                ViewportWidth = _screenW;
                ViewportHeight = _screenH;
                gl.Viewport(0, 0, _screenW, _screenH);
            }

            // Probe after the whole frame, so both the normal and the remap path
            // are covered by a single call site.
            if (_probeFrameRequested) ProbeFrame(gl);
            // Generative is probed here too, after the whole frame (shader
            // included): probing inside DrawGenerative measured only the
            // generative layer on its first frame, when pointcloud/feedback
            // are legitimately dark, and produced false negatives.
            if (_probeGenRequested) ProbeGenerative(gl);
            gl.Flush();
            CaptureMonitorFrames(gl);
            CaptureProgramFrame(gl);
            if (MeasureLatency)
            {
                gl.Finish();
                _latencyWatch.Stop();
                if (_latencyMs.Count < 60000) _latencyMs.Add(_latencyWatch.Elapsed.TotalMilliseconds);
            }
            // Capture happens after the latency probe on purpose: the readback
            // stall must not be counted as GPU render time.
            if (Recorder is { IsRecording: true } recorder) CaptureForRecording(gl, recorder);
            if (NdiSender is { Enabled: true } ndiSender) CaptureForNdi(gl, ndiSender);
            MaybeRenderSceneThumbnail(gl);
            MaybeRenderEffectPreview(gl);
            MaybeRenderShaderThumbnail(gl);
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
        if (_monitorCaptureClock.IsRunning && _monitorCaptureClock.ElapsedMilliseconds < 250)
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
    private void CaptureProgramFrame(OpenGL gl)
    {
        if (!ProgramOutEnabled) return;
        var w = _programPresentW;
        var h = _programPresentH;
        if (w <= 0 || h <= 0) return;
        var size = checked(w * h * 4);
        if (_programBuffer == null || _programBuffer.Length != size)
            _programBuffer = new byte[size];

        // Panic blackout must reach the program-out window too — publish a
        // black frame instead of freezing on the last composition image.
        if (Blackout || !_compositionFrameActive || _programPresentFbo[0] == 0)
        {
            Array.Clear(_programBuffer, 0, size);
            ProgramFramesReady?.Invoke(_programBuffer, w, h);
            return;
        }

        if (!_programPboFailed)
        {
            try
            {
                CaptureProgramFramePbo(gl, w, h, size);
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
            gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, _programPresentFbo[0]);
            gl.ReadPixels(0, 0, w, h, OpenGL.GL_BGRA, OpenGL.GL_UNSIGNED_BYTE, _programBuffer);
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
        ProgramFramesReady?.Invoke(_programBuffer!, w, h);
    }

    private void CaptureProgramFramePbo(OpenGL gl, int w, int h, int size)
    {
        EnsureProgramPbos(gl, size);
        var previousPack = new int[1];
        gl.GetInteger(OpenGL.GL_PIXEL_PACK_BUFFER_BINDING, previousPack);
        try
        {
            if (_programPboPending && _programBuffer != null)
            {
                var read = _programPboWrite ^ 1;
                CopyMonitorPbo(gl, _programPbos[read], _programBuffer, size);
                _programPboPending = false;
                ProgramFramesReady?.Invoke(_programBuffer, w, h);
            }

            var write = _programPboWrite;
            var previous = new int[1];
            gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, previous);
            try
            {
                gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, _programPresentFbo[0]);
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
                ? _shader?.Entries.FirstOrDefault(e => string.Equals(e.FileName, cell.ShaderFile, StringComparison.OrdinalIgnoreCase)) : null;
            LayerGenTarget? localTarget = null;
            var previousFbo = new int[1];
            var savedW = ViewportWidth;
            var savedH = ViewportHeight;
            var calibration = cell.Calibration;
            var calibrated = calibration != null && !calibration.IsIdentity;
            if (entry != null || (!explicitShader && _shader is { Enabled: true }) || calibrated)
            {
                var key = "__wall_shader_" + cellIndex;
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
                DrawGenerative(gl, genCell, seedOffset, genMode);
            }
            if (string.IsNullOrEmpty(cell.ShaderFile))
            {
                if (_shader is { Enabled: true } shaderCell) DrawShader(gl, shaderCell);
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
        var alpha = _renderingShaderThumbnail ? 1f : (float)Math.Clamp(shader.Settings.Alpha, 0.0, 1.0);

        SetShaderUniform(gl, "u_time", time);
        SetShaderUniform(gl, "u_delta", delta);
        SetShaderUniform(gl, "u_alpha", alpha);
        // Fase 24.4 — pinça polegar↔indicador escala o efeito (1×..2×).
        var fingerScale = _renderingShaderThumbnail ? 1f : (_tracking?.FingerScaleFactor ?? 1f);
        SetShaderUniform(gl, "u_scale", (float)(fxScale * fingerScale));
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
        SetShaderUniform(gl, "u_finger_ang_l", tr?.FingerAngleLeft ?? 0f);
        SetShaderUniform(gl, "u_finger_ang_r", tr?.FingerAngleRight ?? 0f);
        // Fase 24.3 — espelho do vídeo dentro do retângulo (tracking.finger_flip).
        SetShaderUniform(gl, "u_finger_flip", tr?.Settings.FingerFlip == true ? 1f : 0f);
        // Fase 24.7 — u_finger_invert: composição invertida (câmera base,
        // shader dentro da esfera). OFF = shader cheio + vídeo na esfera.
        SetShaderUniform(gl, "u_finger_invert", tr?.Settings.FingerInvert == true ? 1f : 0f);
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
        // Fase 24.5/24.7 — u_finger_video: snapshot da câmera de tracking
        // (HD User Facing). Com a composição invertida da 24.7 a câmera é
        // a BASE em tela cheia — o snapshot precisa renderizar SEMPRE que
        // o shader declara o uniform, não só com dedo ativo (sem mão a
        // base continuava caindo no u_video e a câmera sumia).
        // Unidade 3 (0=prev, 1=video, 2=video_prev).
        var fingerVideoTex = 0u;
        if (!_renderingShaderThumbnail
            && _shaderUniforms.TryGetValue("u_finger_video", out var fvLoc) && fvLoc >= 0)
        {
            fingerVideoTex = EnsureFingerVideoFrame(gl);
            gl.ActiveTexture(OpenGL.GL_TEXTURE3);
            gl.BindTexture(OpenGL.GL_TEXTURE_2D, fingerVideoTex);
            gl.Uniform1(fvLoc, fingerVideoTex != 0 ? 3 : 0);
            // EnsureFingerVideoFrame -> DrawLayer troca o program bound;
            // mesmo motivo do rebind após u_video acima.
            gl.UseProgram(_shaderProgram);
            gl.ActiveTexture(OpenGL.GL_TEXTURE0);
        }
        SetShaderUniform(gl, "u_finger_video_on", fingerVideoTex != 0 ? 1f : 0f);
        SetShaderUniform(gl, "u_video_on", videoTex != 0 ? 1f : 0f);
        // Diagnóstico Fase 24.4 — vídeo no retângulo do dedo: loga a cada
        // ~4 s com dedo ativo se a textura de vídeo está viva.
        if (tr != null && (tr.FingerOnLeft || tr.FingerOnRight) && (++_fingerDiagTick % 120) == 0)
            _logger.Info($"[Diag] finger-video tex={videoTex} fv={fingerVideoTex} cam={_tracking?.HandCameraSource?.Uri ?? "null"} src={_genVideoSrc?.GetType().Name ?? "null"} failed={_genVideoFailed} flip={tr.Settings.FingerFlip}");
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
            if (!_wallShaders.TryGetValue(entry, out var state))
            {
                state = new WallShaderProgram();
                _wallShaders[entry] = state;
                _shaderProgram = 0;
                _shaderUniforms = state.Uniforms;
                _shaderIntUniforms = state.IntUniforms;
                if (entry.ParseError != null || string.IsNullOrWhiteSpace(entry.Source))
                {
                    state.Failed = true;
                    _logger.Warn($"[Wall shader] {entry.FileName}: {entry.ParseError ?? "empty source"}");
                }
                else if (TryBuildGenerativeProgram(gl, entry.Source, out var program, out _, out var error))
                {
                    state.Program = program;
                    CacheShaderUniforms(gl, program, _shader, entry);
                    _logger.Info($"[Wall shader] ready {entry.FileName}");
                }
                else
                {
                    state.Failed = true;
                    _logger.Warn($"[Wall shader] {entry.FileName}: {error}");
                }
            }
            if (state.Failed || state.Program == 0) return;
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
    private void BindDepthTexture(OpenGL gl)
    {
        var available = _tracking is { HasDepthTexture: true };
        SetShaderUniform(gl, "u_depth_on", available ? 1f : 0f);
        if (!_shaderUniforms.TryGetValue("u_depth", out var loc) || loc < 0) return;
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
            "u_finger_l_on", "u_finger_r_on", "u_finger_lx", "u_finger_ly",
            "u_finger_rx", "u_finger_ry", "u_finger_pinch_l", "u_finger_pinch_r",
            "u_finger_ang_l", "u_finger_ang_r", "u_finger_flip", "u_finger_invert",
            "u_finger_video", "u_finger_video_on",
            "u_sig_energy", "u_sig_density", "u_sig_speed", "u_sig_coherence", "u_sig_ambient",
            "u_sig_zone[0]", "u_sig_zone[1]", "u_sig_zone[2]",
            "u_sig_zone[3]", "u_sig_zone[4]", "u_sig_zone[5]",
            "u_video", "u_video_on", "u_depth", "u_depth_on",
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

        // Modes that declare u_video (particles) get a snapshot of the
        // program feed rendered into _genVideoFbo — one extra quad blit,
        // skipped entirely for modes without the uniform.
        var videoTex = uniforms.ContainsKey("u_video") ? EnsureGenVideoFrame(gl) : 0u;
        // Fase 24.5/24.7 — u_finger_video: mesma ideia, mas a fonte é a
        // câmera de tracking (HD User Facing). Com a base invertida da
        // 24.7 o snapshot é necessário sempre que o modo declara o
        // uniform — não só com dedo ativo.
        var fingerTex = uniforms.ContainsKey("u_finger_video")
            ? EnsureFingerVideoFrame(gl) : 0u;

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
            DrawGenerativeFeedback(gl, gen, time, delta, alpha, low, mid, high, seedOffset);
            return;
        }

        gl.UseProgram(program);
        gl.Disable(OpenGL.GL_TEXTURE_2D);
        SetGenerativeUniforms(gl, time, delta, alpha,
            ViewportWidth, ViewportHeight, low, mid, high, gen.Settings,
            hasPrev: false, seedOffset: seedOffset, uniforms: uniforms,
            videoTex: videoTex, fingerVideoTex: fingerTex);
        DrawFullscreenQuad(gl);
        gl.Enable(OpenGL.GL_TEXTURE_2D);
        gl.UseProgram(0);
    }

    private void DrawGenerativeFeedback(OpenGL gl, GenerativeModule gen,
        float time, float delta, float alpha, float low, float mid, float high, int seedOffset = 0)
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
            SetGenerativeUniforms(gl, time, delta, alpha,
                _genFboW, _genFboH, low, mid, high, gen.Settings, hasPrev: true, seedOffset);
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
            DrawLayer(gl, layer.Source, alpha, layer.Data);
            for (var i = 0; i < Math.Min(effects.Length, LayerEffect.MaximumCount); i++)
            {
                var effect = effects[i];
                if (!effect.Enabled || !GenerativeModule.IsValidModeName(effect.Mode) ||
                    GenerativeModule.ModeRequiresFeedback(effect.Mode)) continue;
                DrawGenLayerClip(gl, layer, GenerativeModule.NormalizeModeName(effect.Mode), alpha, effect, i);
            }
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
        var fingerTex = entry.Uniforms.ContainsKey("u_finger_video")
            ? EnsureFingerVideoFrame(gl) : 0u;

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
            // Keep the shader texture's own alpha for holes/particles; apply
            // this layer's mix once, at composition with the media.
            SetGenerativeUniforms(gl, time, delta, 1f,
                target.W, target.H, low, mid, high, settings,
                hasPrev: false, seedOffset: StableSeedOffset(key), scaleOverride: effect?.Scale ?? data.GenScale,
                uniforms: entry.Uniforms, videoTex: videoTex, fingerVideoTex: fingerTex);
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
        gl.TexCoord(0f, 0f); gl.Vertex(x0, y0);
        gl.TexCoord(1f, 0f); gl.Vertex(x1, y0);
        gl.TexCoord(1f, 1f); gl.Vertex(x1, y1);
        gl.TexCoord(0f, 1f); gl.Vertex(x0, y1);
        gl.End();
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
        gl.Color(1f, 1f, 1f, 1f);
        if (effect?.Blend == "add") gl.BlendFunc(OpenGL.GL_SRC_ALPHA, OpenGL.GL_ONE_MINUS_SRC_ALPHA);
        return true;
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
        uint fingerVideoTex = 0, double? scaleOverride = null)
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
        // Fase 24.4 — pinça polegar↔indicador escala o efeito (1×..2×).
        var genFingerScale = _tracking?.FingerScaleFactor ?? 1f;
        SetU("u_scale", (float)Math.Clamp((scaleOverride ?? settings.Scale) * genFingerScale, 0.1, 16.0));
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
        SetU("u_finger_l_on", tr != null && tr.FingerOnLeft ? 1f : 0f);
        SetU("u_finger_r_on", tr != null && tr.FingerOnRight ? 1f : 0f);
        SetU("u_finger_lx", tr?.FingerTipLX ?? 0.5f);
        SetU("u_finger_ly", tr?.FingerTipLY ?? 0.5f);
        SetU("u_finger_rx", tr?.FingerTipRX ?? 0.5f);
        SetU("u_finger_ry", tr?.FingerTipRY ?? 0.5f);
        SetU("u_finger_pinch_l", tr?.FingerPinchLeftSm ?? 0f);
        SetU("u_finger_pinch_r", tr?.FingerPinchRightSm ?? 0f);
        SetU("u_finger_ang_l", tr?.FingerAngleLeft ?? 0f);
        SetU("u_finger_ang_r", tr?.FingerAngleRight ?? 0f);
        SetU("u_finger_flip", tr?.Settings.FingerFlip == true ? 1f : 0f);
        SetU("u_finger_invert", tr?.Settings.FingerInvert == true ? 1f : 0f);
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
        // Fase 24.5 — u_finger_video (unidade 2 aqui; no caminho .fs é a 3):
        // câmera de tracking dentro do retângulo de dedo. on=0 -> o shader
        // cai no u_video de sempre.
        if (u.TryGetValue("u_finger_video", out var fvLoc) && fvLoc >= 0)
        {
            gl.ActiveTexture(OpenGL.GL_TEXTURE2);
            gl.BindTexture(OpenGL.GL_TEXTURE_2D, fingerVideoTex);
            gl.Uniform1(fvLoc, fingerVideoTex != 0 ? 2 : 0);
            SetU("u_finger_video_on", fingerVideoTex != 0 ? 1f : 0f);
            gl.ActiveTexture(OpenGL.GL_TEXTURE0);
        }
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
        _logger?.Info($"[Generative] finger uniforms: l_on loc={(_genUniforms.TryGetValue("u_finger_l_on", out var fl) ? fl : -99)} " +
                      $"lx loc={(_genUniforms.TryGetValue("u_finger_lx", out var fx) ? fx : -99)} names={uniforms.Count}");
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
                "u_finger_l_on", "u_finger_r_on", "u_finger_lx", "u_finger_ly",
                "u_finger_rx", "u_finger_ry", "u_finger_pinch_l", "u_finger_pinch_r",
                "u_finger_ang_l", "u_finger_ang_r", "u_finger_flip", "u_finger_invert",
                "u_finger_video", "u_finger_video_on",
                "u_sig_energy", "u_sig_density", "u_sig_speed", "u_sig_coherence", "u_sig_ambient",
                "u_seed", "u_scale", "u_speed", "u_trail", "u_detail", "u_color", "u_react", "u_symmetry", "u_prev",
                "u_video", "u_video_on"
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
        DeleteFingerVideoTarget(gl);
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

    /// <summary>
    /// Fase 24.5 — snapshot da câmera de tracking (HD User Facing) para
    /// u_finger_video: o retângulo de dedo mostra SEMPRE a câmera que
    /// alimenta o hand tracking, mesmo quando u_video é outra layer
    /// (arquivo/vídeo). Mesma técnica do EnsureGenVideoFrame (DrawLayer
    /// resolve BGRA/NV12 + fit/letterbox), mas sem u_video_prev e com a
    /// fonte vinda de TrackingModule.HandCameraSource — nunca da "última
    /// layer". DrawLayer escreve _genVideoSrc como efeito colateral;
    /// salvamos e restauramos para não contaminar u_video/u_cam_on.
    /// Retorna o texture id ou 0 sem câmera/hand tracking.
    /// </summary>
    private uint EnsureFingerVideoFrame(OpenGL gl)
    {
        if (_fingerVideoFailed || ViewportWidth <= 0 || ViewportHeight <= 0) return 0u;
        var src = _tracking?.HandCameraSource;
        if (src == null || src.State != MediaSourceState.Ready) return 0u;
        if (_renderTick == _fingerVideoTick && ReferenceEquals(src, _fingerVideoTickSrc)
            && _fingerVideoTex[0] != 0)
            return _fingerVideoTex[0];
        var savedVideoSrc = _genVideoSrc;
        try
        {
            if (_fingerVideoFbo[0] == 0 || _fingerVideoW != ViewportWidth || _fingerVideoH != ViewportHeight)
            {
                var allocationFbo = new int[1];
                gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, allocationFbo);
                DeleteFingerVideoTarget(gl);
                gl.GenTextures(1, _fingerVideoTex);
                gl.GenFramebuffersEXT(1, _fingerVideoFbo);
                gl.BindTexture(OpenGL.GL_TEXTURE_2D, _fingerVideoTex[0]);
                gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_MIN_FILTER, OpenGL.GL_LINEAR);
                gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_MAG_FILTER, OpenGL.GL_LINEAR);
                gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_WRAP_S, OpenGL.GL_CLAMP_TO_EDGE);
                gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_WRAP_T, OpenGL.GL_CLAMP_TO_EDGE);
                gl.TexImage2D(OpenGL.GL_TEXTURE_2D, 0, OpenGL.GL_RGBA8,
                    ViewportWidth, ViewportHeight, 0, OpenGL.GL_RGBA, OpenGL.GL_UNSIGNED_BYTE, IntPtr.Zero);
                gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, _fingerVideoFbo[0]);
                gl.FramebufferTexture2DEXT(OpenGL.GL_FRAMEBUFFER_EXT, OpenGL.GL_COLOR_ATTACHMENT0_EXT,
                    OpenGL.GL_TEXTURE_2D, _fingerVideoTex[0], 0);
                var status = gl.CheckFramebufferStatusEXT(OpenGL.GL_FRAMEBUFFER_EXT);
                gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, (uint)allocationFbo[0]);
                if (status != OpenGL.GL_FRAMEBUFFER_COMPLETE_EXT)
                {
                    _logger.Warn($"[Render] Finger video FBO incomplete (status=0x{status:X})");
                    DeleteFingerVideoTarget(gl);
                    _fingerVideoFailed = true;
                    return 0u;
                }
                _fingerVideoW = ViewportWidth;
                _fingerVideoH = ViewportHeight;
            }

            var prevFbo = new int[1];
            var prevVp = new int[4];
            var scissorOn = gl.IsEnabled(OpenGL.GL_SCISSOR_TEST);
            gl.GetInteger(OpenGL.GL_FRAMEBUFFER_BINDING_EXT, prevFbo);
            gl.GetInteger(OpenGL.GL_VIEWPORT, prevVp);
            try
            {
                gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, _fingerVideoFbo[0]);
                gl.Viewport(0, 0, _fingerVideoW, _fingerVideoH);
                if (scissorOn) gl.Disable(OpenGL.GL_SCISSOR_TEST);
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
            _fingerVideoTick = _renderTick;
            _fingerVideoTickSrc = src;
            return _fingerVideoTex[0];
        }
        catch (Exception ex)
        {
            _logger.Warn($"[Render] finger video frame failed: {ex.Message}");
            _fingerVideoFailed = true;
            DeleteFingerVideoTarget(gl);
            return 0u;
        }
        finally
        {
            _genVideoSrc = savedVideoSrc;
        }
    }

    private void DeleteFingerVideoTarget(OpenGL gl)
    {
        if (_fingerVideoFbo[0] != 0)
        {
            gl.DeleteFramebuffersEXT(1, _fingerVideoFbo);
            _fingerVideoFbo[0] = 0;
        }
        if (_fingerVideoTex[0] != 0)
        {
            gl.DeleteTextures(1, _fingerVideoTex);
            _fingerVideoTex[0] = 0;
        }
        _fingerVideoW = 0;
        _fingerVideoH = 0;
        _fingerVideoTick = -1;
        _fingerVideoTickSrc = null;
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
        if (_generative is { Enabled: true } generative)
            DrawGenerative(gl, generative);
        if (_shader is { Enabled: true } shader)
            DrawShader(gl, shader);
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
                DrawGenerative(gl, genAudition, seedOffset, scenes.GenModeForScene(editIndex));
            }
            if (_shader is { Enabled: true } shaderAudition) DrawShader(gl, shaderAudition);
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
            if (_generative is { Enabled: true } genMaster) DrawGenerative(gl, genMaster);
            if (_shader is { Enabled: true } shaderMaster) DrawShader(gl, shaderMaster);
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

    // ---- Fase 24.3 — overlay de mãos (hand_osc) -------------------------
    // Esqueleto (21 landmarks, tracking.show_skeleton) + retângulos
    // satélite nos dedos médio/anelar/mínimo estendidos — o indicador já
    // tem o retângulo principal com vídeo. Fixed-function GL, coords NDC
    // com correção de aspecto (unidades de meia-altura, y para cima).

    // Conexões MediaPipe Hands (pulso->ponta por dedo + arco da palma).
    private static readonly int[] HandBones =
    {
        0,1, 1,2, 2,3, 3,4,          // polegar
        0,5, 5,6, 6,7, 7,8,          // indicador
        5,9, 9,10, 10,11, 11,12,     // médio
        9,13, 13,14, 14,15, 15,16,   // anelar
        13,17, 17,18, 18,19, 19,20,  // mínimo
        0,17                         // base do mínimo
    };

    private void DrawHandOverlay(OpenGL gl)
    {
        var tr = _tracking;
        if (tr == null) return;
        // Fase 24.4 — esqueleto só em modo só-câmera (sem shader/generativo);
        // satélites por dedo só fazem sentido junto dos retângulos de dedo.
        var fxActive = _shader is { Enabled: true } || _generative is { Enabled: true };
        var showSkel = tr.Settings.ShowSkeleton && !fxActive;
        var skelL = showSkel ? tr.SkeletonLeft : null;
        var skelR = showSkel ? tr.SkeletonRight : null;
        var satL = fxActive ? tr.SatelliteTipsLeft : null;
        var satR = fxActive ? tr.SatelliteTipsRight : null;
        if (!showSkel && satL == null && satR == null) return;
        var ar = ViewportHeight > 0 ? (float)ViewportWidth / ViewportHeight : 1f;

        gl.UseProgram(0);
        gl.Disable(OpenGL.GL_TEXTURE_2D);
        gl.MatrixMode(OpenGL.GL_PROJECTION);
        gl.LoadIdentity();
        gl.MatrixMode(OpenGL.GL_MODELVIEW);
        gl.LoadIdentity();

        if (showSkel)
        {
            DrawSkeleton(gl, skelL, 0.35f, 0.85f, 1.0f);
            DrawSkeleton(gl, skelR, 1.0f, 0.55f, 0.15f);
        }
        DrawSatellites(gl, satL, tr.SatelliteMaskLeft, ar, 0.35f, 0.85f, 1.0f);
        DrawSatellites(gl, satR, tr.SatelliteMaskRight, ar, 1.0f, 0.55f, 0.15f);
        gl.Enable(OpenGL.GL_TEXTURE_2D);
    }

    private static void DrawSkeleton(OpenGL gl, float[]? skel, float r, float g, float b)
    {
        if (skel == null) return;
        gl.Color(r, g, b, 0.8f);
        gl.Begin(OpenGL.GL_LINES);
        for (var i = 0; i < HandBones.Length; i += 2)
        {
            var a = HandBones[i] * 2;
            var c = HandBones[i + 1] * 2;
            gl.Vertex(skel[a] * 2f - 1f, skel[a + 1] * 2f - 1f);
            gl.Vertex(skel[c] * 2f - 1f, skel[c + 1] * 2f - 1f);
        }
        gl.End();
        // Fase 24.6 — esqueleto "ponto e linha": junta em cada um dos 21
        // landmarks. GL_POINTS depende de glPointSize, que o driver pode
        // ignorar (pontos invisiveis -> "nao parece esqueleto"); circulo
        // via TRIANGLE_FAN renderiza sempre, com tamanho deterministico.
        // rx/ry compensam o aspect do viewport (16:9 tipico) p/ ciculos redondos.
        const float jx = 0.0055f, jy = 0.0095f;
        const int seg = 8;
        gl.Color(r, g, b, 0.95f);
        for (var lm = 0; lm < Tracking.HandLandmarkCore.LandmarkCount; lm++)
        {
            var i = lm * 2;
            var cx = skel[i] * 2f - 1f;
            var cy = skel[i + 1] * 2f - 1f;
            gl.Begin(OpenGL.GL_TRIANGLE_FAN);
            gl.Vertex(cx, cy);
            for (var s = 0; s <= seg; s++)
            {
                var a = s * (float)(Math.PI * 2.0 / seg);
                gl.Vertex(cx + (float)Math.Cos(a) * jx, cy + (float)Math.Sin(a) * jy);
            }
            gl.End();
        }
    }

    /// <summary>Marcadores nas pontas dos dedos médio/anelar/mínimo
    /// estendidos (sat[i*3..] = x,y,ang y-up; mask bit i). Fase 24.7:
    /// quadrados -> CÍRCULOS, mesma linguagem das esferas do shader.</summary>
    private static void DrawSatellites(OpenGL gl, float[]? sat, int mask, float ar,
        float r, float g, float b)
    {
        if (sat == null) return;
        const int seg = 10;
        // rx/ry em NDC: mesmo tamanho visual do quad anterior (hw=0.030,
        // hh=0.016 no espaço fx) compensando o aspect.
        var crx = 0.060f / ar;
        var cry = 0.032f;
        for (var f = 0; f < 3; f++)
        {
            if (((mask >> f) & 1) == 0) continue;
            var si = f * 3;
            var cx = (sat[si] - 0.5f) * 2f;
            var cy = (sat[si + 1] - 0.5f) * 2f;
            gl.Color(r * 0.7f, g * 0.7f, b * 0.7f, 0.9f);
            gl.Begin(OpenGL.GL_TRIANGLE_FAN);
            gl.Vertex(cx, cy);
            for (var s = 0; s <= seg; s++)
            {
                var a = s * (float)(Math.PI * 2.0 / seg);
                gl.Vertex(cx + (float)Math.Cos(a) * crx, cy + (float)Math.Sin(a) * cry);
            }
            gl.End();
        }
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

    private void EnsureTextureData(OpenGL gl, LayerTexture tex, IMediaSource src)
    {
        if (_nv12Ready && src is INv12Source nv12 && nv12.IsNv12)
        {
            if (src.HasNewFrame && nv12.TryConsumeNv12(out var y, out var uv))
            {
                UploadNv12(gl, tex, src, y, uv, nv12.UsesBt709, nv12.UsesFullRange);
                tex.Nv12 = true;
            }
        }
        else if (src.HasNewFrame)
        {
            var pixels = src.ConsumeFrame();
            if (pixels != null && src.Width > 0 && src.Height > 0)
            {
                UploadBgra(gl, tex, src, pixels);
                tex.Nv12 = false;
            }
        }
    }

    private void DrawLayer(OpenGL gl, IMediaSource src, float alpha, LayerData? data = null)
    {
        var tex = GetOrCreateTexture(src);
        EnsureTextureData(gl, tex, src);

        if (tex.W <= 0 || tex.H <= 0) return;
        var srcW = src.Width > 0 ? src.Width : tex.W;
        var srcH = src.Height > 0 ? src.Height : tex.H;
        GetLayerQuad(srcW, srcH, data, out var x0, out var y0, out var x1, out var y1, out var viewAspect);
        GetSourceFraming(srcW, srcH, viewAspect, data, out var u0, out var v0, out var u1, out var v1);

        if (tex.Nv12) DrawNv12(gl, tex, x0, y0, x1, y1, alpha, u0, v0, u1, v1);
        else DrawBgra(gl, tex, x0, y0, x1, y1, alpha, u0, v0, u1, v1);
        _genVideoSrc = src;
    }

    private LayerTexture GetOrCreateTexture(IMediaSource src)
    {
        if (_layerTex.TryGetValue(src.Id, out var existing)) return existing;

        var gl = _control.OpenGL;
        var tex = new LayerTexture();
        gl.GenTextures(2, tex.Ids);
        for (var i = 0; i < tex.Ids.Length; i++)
        {
            gl.BindTexture(OpenGL.GL_TEXTURE_2D, tex.Ids[i]);
            gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_MIN_FILTER, OpenGL.GL_LINEAR);
            gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_MAG_FILTER, OpenGL.GL_LINEAR);
            gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_WRAP_S, OpenGL.GL_CLAMP_TO_EDGE);
            gl.TexParameter(OpenGL.GL_TEXTURE_2D, OpenGL.GL_TEXTURE_WRAP_T, OpenGL.GL_CLAMP_TO_EDGE);
        }
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
        _layerTex[src.Id] = tex;
        return tex;
    }

    private void DrawBgra(OpenGL gl, LayerTexture tex, float x0, float y0, float x1, float y1, float alpha,
        float u0 = 0f, float v0 = 0f, float u1 = 1f, float v1 = 1f)
    {
        gl.UseProgram(0);
        gl.ActiveTexture(OpenGL.GL_TEXTURE0);
        gl.Enable(OpenGL.GL_TEXTURE_2D);
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, tex.Ids[0]);
        gl.Color(1f, 1f, 1f, alpha);

        gl.Begin(OpenGL.GL_QUADS);
        gl.TexCoord(u0, v1); gl.Vertex(x0, y0);
        gl.TexCoord(u1, v1); gl.Vertex(x1, y0);
        gl.TexCoord(u1, v0); gl.Vertex(x1, y1);
        gl.TexCoord(u0, v0); gl.Vertex(x0, y1);
        gl.End();

        gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
    }

    private void DrawNv12(OpenGL gl, LayerTexture tex, float x0, float y0, float x1, float y1, float alpha,
        float u0 = 0f, float v0 = 0f, float u1 = 1f, float v1 = 1f)
    {
        gl.UseProgram(_nv12Program);
        gl.ActiveTexture(OpenGL.GL_TEXTURE0);
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, tex.Ids[0]);
        gl.ActiveTexture(OpenGL.GL_TEXTURE1);
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, tex.Ids[1]);

        gl.Uniform1(_uTexY, 0);
        gl.Uniform1(_uTexUV, 1);
        gl.Uniform3(_uOffset, tex.OffsetR, tex.OffsetG, tex.OffsetB);
        gl.UniformMatrix3(_uMatrix, 1, true, tex.Matrix);
        gl.Uniform1(_uAlpha, alpha);

        gl.Begin(OpenGL.GL_QUADS);
        gl.TexCoord(u0, v1); gl.Vertex(x0, y0);
        gl.TexCoord(u1, v1); gl.Vertex(x1, y0);
        gl.TexCoord(u1, v0); gl.Vertex(x1, y1);
        gl.TexCoord(u0, v0); gl.Vertex(x0, y1);
        gl.End();

        gl.ActiveTexture(OpenGL.GL_TEXTURE0);
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
        gl.UseProgram(0);
    }

    private void UploadBgra(OpenGL gl, LayerTexture tex, IMediaSource src, byte[] pixels)
    {
        gl.ActiveTexture(OpenGL.GL_TEXTURE0);
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, tex.Ids[0]);
        var expected = src.Width * src.Height * 4;
        if (pixels.Length < expected) { gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0); return; }

        // SharpGL 3.1.1 TexSubImage2D(byte[]) overload is not available; TexImage2D(byte[]) is.
        _uploadWatch.Restart();
        gl.TexImage2D(OpenGL.GL_TEXTURE_2D, 0, OpenGL.GL_RGBA, src.Width, src.Height, 0,
            OpenGL.GL_BGRA, OpenGL.GL_UNSIGNED_BYTE, pixels);
        _uploadWatch.Stop();
        LastUploadMs = _uploadWatch.Elapsed.TotalMilliseconds;
        if (tex.W != src.Width || tex.H != src.Height)
        {
            tex.W = src.Width;
            tex.H = src.Height;
            _logger.Info($"[Render] Texture uploaded: {src.Id} {src.Width}x{src.Height} bgra");
        }
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
    }

    private void UploadNv12(OpenGL gl, LayerTexture tex, IMediaSource src, byte[] y, byte[] uv, bool bt709, bool fullRange)
    {
        var w = src.Width;
        var h = src.Height;
        var cw = w / 2;
        var ch = h / 2;
        if (w <= 0 || h <= 0 || cw <= 0 || ch <= 0) return;
        if (y.Length < w * h || uv.Length < cw * ch * 2) return;

        var yTex = tex.Ids[0];
        var uvTex = tex.Ids[1];
        if (yTex == 0 || uvTex == 0) return;

        _uploadWatch.Restart();
        // NV12 planes are byte-packed; rows are not 4-byte aligned (odd widths
        // like 557 UV texels), so the default UNPACK_ALIGNMENT=4 makes the
        // driver read past the buffer end -> access violation.
        gl.PixelStore(OpenGL.GL_UNPACK_ALIGNMENT, 1);
        gl.ActiveTexture(OpenGL.GL_TEXTURE0);
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, yTex);
        gl.TexImage2D(OpenGL.GL_TEXTURE_2D, 0, OpenGL.GL_LUMINANCE, w, h, 0,
            OpenGL.GL_LUMINANCE, OpenGL.GL_UNSIGNED_BYTE, y);

        gl.ActiveTexture(OpenGL.GL_TEXTURE1);
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, uvTex);
        gl.TexImage2D(OpenGL.GL_TEXTURE_2D, 0, OpenGL.GL_LUMINANCE_ALPHA, cw, ch, 0,
            OpenGL.GL_LUMINANCE_ALPHA, OpenGL.GL_UNSIGNED_BYTE, uv);

        gl.ActiveTexture(OpenGL.GL_TEXTURE0);
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
        _uploadWatch.Stop();
        LastUploadMs = _uploadWatch.Elapsed.TotalMilliseconds;

        UpdateNv12Color(tex, bt709, fullRange);
        if (tex.W != w || tex.H != h)
        {
            tex.W = w;
            tex.H = h;
            _logger.Info($"[Render] Texture uploaded: {src.Id} {w}x{h} nv12 bt709={bt709} full={fullRange}");
        }
    }

    private static void UpdateNv12Color(LayerTexture tex, bool bt709, bool fullRange)
    {
        if (bt709)
        {
            if (fullRange)
            {
                tex.OffsetR = 0f; tex.OffsetG = -0.5f; tex.OffsetB = -0.5f;
                SetMatrix(tex, 1.0000f, 0.0000f, 1.5748f,
                              1.0000f, -0.1873f, -0.4681f,
                              1.0000f, 1.8556f, 0.0000f);
            }
            else
            {
                tex.OffsetR = -16f / 255f; tex.OffsetG = -128f / 255f; tex.OffsetB = -128f / 255f;
                SetMatrix(tex, 1.1644f, 0.0000f, 1.7927f,
                              1.1644f, -0.2132f, -0.5329f,
                              1.1644f, 2.1124f, 0.0000f);
            }
        }
        else
        {
            if (fullRange)
            {
                tex.OffsetR = 0f; tex.OffsetG = -0.5f; tex.OffsetB = -0.5f;
                SetMatrix(tex, 1.0000f, 0.0000f, 1.4020f,
                              1.0000f, -0.3441f, -0.7141f,
                              1.0000f, 1.7720f, 0.0000f);
            }
            else
            {
                tex.OffsetR = -16f / 255f; tex.OffsetG = -128f / 255f; tex.OffsetB = -128f / 255f;
                SetMatrix(tex, 1.1644f, 0.0000f, 1.5960f,
                              1.1644f, -0.3918f, -0.8130f,
                              1.1644f, 2.0172f, 0.0000f);
            }
        }
    }

    private static void SetMatrix(
        LayerTexture tex,
        float r0, float r1, float r2,
        float g0, float g1, float g2,
        float b0, float b1, float b2)
    {
        // Row-major here; UniformMatrix3 is called with transpose = true.
        tex.Matrix[0] = r0; tex.Matrix[1] = r1; tex.Matrix[2] = r2;
        tex.Matrix[3] = g0; tex.Matrix[4] = g1; tex.Matrix[5] = g2;
        tex.Matrix[6] = b0; tex.Matrix[7] = b1; tex.Matrix[8] = b2;
    }

    private bool TryBuildNv12Program(OpenGL gl)
    {
        uint vs = 0;
        uint fs = 0;
        try
        {
            vs = CompileShader(gl, OpenGL.GL_VERTEX_SHADER, Nv12VertexShader, out var vsLog);
            if (vs == 0)
            {
                _logger.Warn($"[Render] NV12 vertex shader failed: {vsLog}");
                return false;
            }
            fs = CompileShader(gl, OpenGL.GL_FRAGMENT_SHADER, Nv12FragmentShader, out var fsLog);
            if (fs == 0)
            {
                _logger.Warn($"[Render] NV12 fragment shader failed: {fsLog}");
                return false;
            }

            var program = gl.CreateProgram();
            gl.AttachShader(program, vs);
            gl.AttachShader(program, fs);
            gl.LinkProgram(program);
            var status = new int[1];
            gl.GetProgram(program, OpenGL.GL_LINK_STATUS, status);
            if (status[0] == 0)
            {
                var log = GetProgramLog(gl, program);
                gl.DeleteProgram(program);
                _logger.Warn($"[Render] NV12 program link failed: {log}");
                return false;
            }

            _nv12Program = program;
            _uTexY = gl.GetUniformLocation(program, "texY");
            _uTexUV = gl.GetUniformLocation(program, "texUV");
            _uOffset = gl.GetUniformLocation(program, "yuvOffset");
            _uMatrix = gl.GetUniformLocation(program, "yuvMatrix");
            _uAlpha = gl.GetUniformLocation(program, "alpha");
            return _uTexY >= 0 && _uTexUV >= 0 && _uOffset >= 0 && _uMatrix >= 0 && _uAlpha >= 0;
        }
        catch (Exception ex)
        {
            _logger.Warn($"[Render] NV12 shader setup failed: {ex.Message}");
            return false;
        }
        finally
        {
            if (vs != 0) gl.DeleteShader(vs);
            if (fs != 0) gl.DeleteShader(fs);
        }
    }

    private bool TryBuildCompositeProgram(OpenGL gl)
    {
        uint vs = 0;
        uint fs = 0;
        try
        {
            vs = CompileShader(gl, OpenGL.GL_VERTEX_SHADER, Nv12VertexShader, out var vsLog);
            if (vs == 0)
            {
                _logger.Warn($"[Render] Composite vertex shader failed: {vsLog}");
                return false;
            }
            fs = CompileShader(gl, OpenGL.GL_FRAGMENT_SHADER, CompositeFragmentShader, out var fsLog);
            if (fs == 0)
            {
                _logger.Warn($"[Render] Composite fragment shader failed: {fsLog}");
                return false;
            }

            var program = gl.CreateProgram();
            gl.AttachShader(program, vs);
            gl.AttachShader(program, fs);
            gl.LinkProgram(program);
            var status = new int[1];
            gl.GetProgram(program, OpenGL.GL_LINK_STATUS, status);
            if (status[0] == 0)
            {
                var log = GetProgramLog(gl, program);
                gl.DeleteProgram(program);
                _logger.Warn($"[Render] Composite program link failed: {log}");
                return false;
            }

            _compositeProgram = program;
            _uCompTex = gl.GetUniformLocation(program, "tex");
            _uCompAlpha = gl.GetUniformLocation(program, "alpha");
            return _uCompTex >= 0 && _uCompAlpha >= 0;
        }
        catch (Exception ex)
        {
            _logger.Warn($"[Render] Composite shader setup failed: {ex.Message}");
            return false;
        }
        finally
        {
            if (vs != 0) gl.DeleteShader(vs);
            if (fs != 0) gl.DeleteShader(fs);
        }
    }

    private bool TryBuildMappingProgram(OpenGL gl)
    {
        uint vs = 0;
        uint fs = 0;
        try
        {
            vs = CompileShader(gl, OpenGL.GL_VERTEX_SHADER, MappingVertexShader, out var vsLog);
            if (vs == 0)
            {
                _logger.Warn($"[Render] Mapping vertex shader failed: {vsLog}");
                return false;
            }
            fs = CompileShader(gl, OpenGL.GL_FRAGMENT_SHADER, MappingFragmentShader, out var fsLog);
            if (fs == 0)
            {
                _logger.Warn($"[Render] Mapping fragment shader failed: {fsLog}");
                return false;
            }

            var program = gl.CreateProgram();
            gl.AttachShader(program, vs);
            gl.AttachShader(program, fs);
            gl.LinkProgram(program);
            var status = new int[1];
            gl.GetProgram(program, OpenGL.GL_LINK_STATUS, status);
            if (status[0] == 0)
            {
                var log = GetProgramLog(gl, program);
                gl.DeleteProgram(program);
                _logger.Warn($"[Render] Mapping program link failed: {log}");
                return false;
            }

            _mappingProgram = program;
            _uMapTex = gl.GetUniformLocation(program, "tex");
            _uMapTexUV = gl.GetUniformLocation(program, "texUV");
            _uMapIsNv12 = gl.GetUniformLocation(program, "isNv12");
            _uMapOffset = gl.GetUniformLocation(program, "yuvOffset");
            _uMapYuvMatrix = gl.GetUniformLocation(program, "yuvMatrix");
            _uMapHInv = gl.GetUniformLocation(program, "hInv");
            _uMapAlpha = gl.GetUniformLocation(program, "alpha");
            _uMapInputRect = gl.GetUniformLocation(program, "inputRect");
            _uMapBrightness = gl.GetUniformLocation(program, "brightness");
            _uMapContrast = gl.GetUniformLocation(program, "contrast");
            _uMapColorRgb = gl.GetUniformLocation(program, "colorRgb");
            _uMapMask = gl.GetUniformLocation(program, "maskRect");
            _uMapMaskMode = gl.GetUniformLocation(program, "maskMode");
            _uMapFeather = gl.GetUniformLocation(program, "feather");
            _uMapPolyCount = gl.GetUniformLocation(program, "maskPolyCount");
            for (var i = 0; i < MaskPolyMax; i++)
                _uMapPoly[i] = gl.GetUniformLocation(program, $"maskPoly[{i}]");
            return _uMapTex >= 0 && _uMapTexUV >= 0 && _uMapIsNv12 >= 0 &&
                   _uMapHInv >= 0 && _uMapAlpha >= 0 && _uMapInputRect >= 0 &&
                   _uMapBrightness >= 0 && _uMapContrast >= 0 && _uMapColorRgb >= 0 &&
                   _uMapMask >= 0 &&
                   _uMapMaskMode >= 0 && _uMapFeather >= 0 && _uMapPolyCount >= 0;
        }
        catch (Exception ex)
        {
            _logger.Warn($"[Render] Mapping shader setup failed: {ex.Message}");
            return false;
        }
        finally
        {
            if (vs != 0) gl.DeleteShader(vs);
            if (fs != 0) gl.DeleteShader(fs);
        }
    }

    private static uint CompileShader(OpenGL gl, uint type, string source, out string log)
    {
        log = string.Empty;
        var shader = gl.CreateShader(type);
        if (shader == 0) { log = "CreateShader returned 0"; return 0; }
        gl.ShaderSource(shader, source);
        gl.CompileShader(shader);
        var status = new int[1];
        gl.GetShader(shader, OpenGL.GL_COMPILE_STATUS, status);
        if (status[0] == 0)
        {
            log = GetShaderLog(gl, shader);
            gl.DeleteShader(shader);
            return 0;
        }
        return shader;
    }

    private static string GetShaderLog(OpenGL gl, uint shader)
    {
        try
        {
            var info = new StringBuilder(4096);
            gl.GetShaderInfoLog(shader, info.Capacity, IntPtr.Zero, info);
            return info.ToString().Trim();
        }
        catch { return "unavailable"; }
    }

    private static string GetProgramLog(OpenGL gl, uint program)
    {
        try
        {
            var info = new StringBuilder(4096);
            gl.GetProgramInfoLog(program, info.Capacity, IntPtr.Zero, info);
            return info.ToString().Trim();
        }
        catch { return "unavailable"; }
    }

    private void GetQuad(int srcW, int srcH, out float x0, out float y0, out float x1, out float y1)
    {
        if (ViewportWidth <= 0 || ViewportHeight <= 0 || srcW <= 0 || srcH <= 0)
        { x0 = -1; y0 = -1; x1 = 1; y1 = 1; return; }
        var viewAspect = (float)ViewportWidth / ViewportHeight;
        var srcAspect = (float)srcW / srcH;
        float w = 1f, h = 1f;
        if (srcAspect > viewAspect) { w = 1f; h = viewAspect / srcAspect; }
        else { h = 1f; w = srcAspect / viewAspect; }
        x0 = -w; x1 = w; y0 = -h; y1 = h;
    }

    /// <summary>
    /// TEXTURE_COORDINATE fator for the current media mode. The projection is
    /// identity, so vertices are NDC: Fill stretches the source over the whole
    /// output (no black bars, aspect deliberately ignored — the old behaviour
    /// and the default). Fit (letterbox) needs the aspect honoured, and the only
    /// place left to do it is the sampling rect: under Fill the rect is always
    /// 0..1 because the quad itself was already shaped.
    /// </summary>
    /// <summary>
    /// Destination quad for a scene layer. Without a custom rect this is the
    /// historical full-frame <see cref="GetQuad"/>; with rect_x/y/w/h set the
    /// same aspect-fit is computed inside that normalized sub-rectangle
    /// (pixel space, because NDC axes are not isotropic).
    /// </summary>
    /// <summary>
    /// Effective per-layer aspect mode: explicit <see cref="LayerData.FitMode"/>
    /// ("fit"/"cover"/"stretch") wins; null inherits the legacy global
    /// <see cref="MediaMode"/> (Fill→fit letterbox, Fit→cover crop).
    /// </summary>
    private string EffectiveFitMode(LayerData? data)
    {
        var f = LayerData.NormalizeFitMode(data?.FitMode);
        if (f != null) return f;
        return MediaMode == MediaFillMode.Fit ? "cover" : "fit";
    }

    private void GetLayerQuad(int srcW, int srcH, LayerData? data,
        out float x0, out float y0, out float x1, out float y1, out float viewAspect)
    {
        viewAspect = ViewportWidth > 0 && ViewportHeight > 0
            ? (float)ViewportWidth / ViewportHeight : 1f;
        var rx = Math.Clamp(data?.RectX ?? 0.0, 0.0, 1.0);
        var ry = Math.Clamp(data?.RectY ?? 0.0, 0.0, 1.0);
        var rw = Math.Clamp(data?.RectW ?? 1.0, 0.0, 1.0);
        var rh = Math.Clamp(data?.RectH ?? 1.0, 0.0, 1.0);
        var fullFrame = rx <= 0.0 && ry <= 0.0 && rw >= 1.0 && rh >= 1.0;
        var mode = EffectiveFitMode(data);
        var fillRect = mode != "fit"; // cover & stretch take the whole rect
        if ((fullFrame || ViewportWidth <= 0 || ViewportHeight <= 0 || srcW <= 0 || srcH <= 0)
            && !(fillRect && ViewportWidth > 0 && ViewportHeight > 0))
        {
            GetQuad(srcW, srcH, out x0, out y0, out x1, out y1);
            return;
        }

        var viewW = (double)ViewportWidth;
        var viewH = (double)ViewportHeight;
        var px = fullFrame ? 0.0 : rx * viewW;
        var py = fullFrame ? 0.0 : ry * viewH;
        var pw = fullFrame ? viewW : Math.Max(1.0, rw * viewW);
        var ph = fullFrame ? viewH : Math.Max(1.0, rh * viewH);
        viewAspect = (float)(pw / ph);
        double qw, qh;
        if (fillRect) { qw = pw; qh = ph; }
        else
        {
            var srcAspect = (float)srcW / srcH;
            if (srcAspect > viewAspect) { qw = pw; qh = pw / srcAspect; }
            else { qh = ph; qw = ph * srcAspect; }
        }
        var cx = px + pw / 2.0;
        var cy = py + ph / 2.0;
        x0 = (float)((cx - qw / 2.0) / viewW * 2.0 - 1.0);
        x1 = (float)((cx + qw / 2.0) / viewW * 2.0 - 1.0);
        y0 = (float)(1.0 - (cy + qh / 2.0) / viewH * 2.0);
        y1 = (float)(1.0 - (cy - qh / 2.0) / viewH * 2.0);
    }

    private void GetSourceFraming(int srcW, int srcH, out float u0, out float v0, out float u1, out float v1)
        => GetSourceFraming(srcW, srcH, 0f, null, out u0, out v0, out u1, out v1);

    /// <summary>
    /// UV sampling rect for the layer's effective fit mode: only "cover"
    /// crops the texture to the destination aspect; "fit" (letterboxed quad)
    /// and "stretch" (distorted quad) both sample the full texture.
    /// </summary>
    private void GetSourceFraming(int srcW, int srcH, float viewAspect, LayerData? data,
        out float u0, out float v0, out float u1, out float v1)
    {
        u0 = 0f; v0 = 0f; u1 = 1f; v1 = 1f;
        var fit = LayerData.NormalizeFitMode(data?.FitMode);
        var cover = fit != null ? fit == "cover" : MediaMode == MediaFillMode.Fit;
        if (!cover) return;
        if (srcW <= 0 || srcH <= 0) return;
        if (viewAspect <= 0f)
            viewAspect = ViewportWidth > 0 && ViewportHeight > 0
                ? (float)ViewportWidth / ViewportHeight : 0f;
        if (viewAspect <= 0f) return;

        var srcAspect = (float)srcW / srcH;
        if (srcAspect > viewAspect)
        {
            // Source is wider than the output: crop left/right.
            var keep = viewAspect / srcAspect;
            u0 = (1f - keep) / 2f; u1 = 1f - u0;
        }
        else if (srcAspect < viewAspect)
        {
            // Source is taller: crop top/bottom.
            var keep = srcAspect / viewAspect;
            v0 = (1f - keep) / 2f; v1 = 1f - v0;
        }
    }

    public void Shutdown()
    {
        try
        {
            var gl = _control.OpenGL;
            if (_nv12Program != 0)
            {
                gl.DeleteProgram(_nv12Program);
                _nv12Program = 0;
            }
            if (_compositeProgram != 0)
            {
                gl.DeleteProgram(_compositeProgram);
                _compositeProgram = 0;
            }
            if (_mappingProgram != 0)
            {
                gl.DeleteProgram(_mappingProgram);
                _mappingProgram = 0;
            }
            if (_uvBakeProgram != 0)
            {
                gl.DeleteProgram(_uvBakeProgram);
                _uvBakeProgram = 0;
            }
            if (_remapProgram != 0)
            {
                gl.DeleteProgram(_remapProgram);
                _remapProgram = 0;
            }
            if (_shaderProgram != 0)
            {
                gl.DeleteProgram(_shaderProgram);
                _shaderProgram = 0;
            }
            if (_genProgram != 0)
            {
                gl.DeleteProgram(_genProgram);
                _genProgram = 0;
            }
            foreach (var wallShader in _wallShaders.Values)
                if (wallShader.Program != 0) gl.DeleteProgram(wallShader.Program);
            _wallShaders.Clear();
            foreach (var wallGen in _wallGenPrograms.Values)
                if (wallGen.Program != 0) gl.DeleteProgram(wallGen.Program);
            _wallGenPrograms.Clear();
            foreach (var layerGen in _layerGenTargets.Values)
                DeleteLayerGenTarget(gl, layerGen);
            _layerGenTargets.Clear();
            DeleteCrossfadeFbos(gl);
            if (_depthTexture[0] != 0)
            {
                gl.DeleteTextures(1, _depthTexture);
                _depthTexture[0] = 0;
            }
            if (_pianoFeedTex[0] != 0)
            {
                gl.DeleteTextures(1, _pianoFeedTex);
                _pianoFeedTex[0] = 0;
            }
            DeleteMonitorPbos(gl);
            DeleteProgramPbos(gl);
            DeleteProgramPresent(gl);
            DeleteGenerativeFbos(gl);
            DeleteUvLookupMap(gl);
            DeleteMasterComposition(gl);
            DeleteCompositionOutput(gl);
            foreach (var tex in _layerTex.Values)
            {
                if (tex.Ids[0] != 0 || tex.Ids[1] != 0)
                {
                    gl.DeleteTextures(2, tex.Ids);
                    tex.Ids[0] = 0;
                    tex.Ids[1] = 0;
                }
            }
            _layerTex.Clear();
        }
        catch { /* best-effort */ }
    }
}
