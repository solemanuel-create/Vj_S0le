using System;
using System.Buffers;
using SharpGL;
using Vj_S0le_0.Media;
using Vj_S0le_0.Project;

namespace Vj_S0le_0.Render;

/// <summary>
/// GPU point-cloud renderer for the kinect:pointcloud3d* stream modes
/// (KFB1 9/10/11). The bridge emits raw camera-space points (f32 x,y,z meters
/// + u8 rgba) on a fixed 320x240 grid; this path projects them as round
/// sprites and optionally connects grid neighbors into a wire/mesh so the
/// form reads as real 3D (TouchDesigner POP/point-cloud style), adapted to
/// SharpGL's fixed-function-compatible pipeline (gl_Vertex/gl_Color client
/// arrays, #version 120). No CPU splat, no intermediate texture.
/// </summary>
public sealed partial class RenderModule
{
    private const uint PcProgramPointSize = 0x8642; // GL_PROGRAM_POINT_SIZE
    private const uint PcPointSprite = 0x8861;       // GL_POINT_SPRITE
    private uint _pcProgram;
    private int _pcURect, _pcUAlpha, _pcUSizeNear, _pcUSizeFar, _pcUNear, _pcUFar;
    private int _pcUTime, _pcULow, _pcUMid, _pcUHigh, _pcUBeat, _pcUSprite;
    private int _pcULevel, _pcUCentroid, _pcUBeatPhase;
    private int _pcUSmoke, _pcUSmokeOnset;
    private int _pcUScale, _pcURotation, _pcUAspect;
    private bool _pcProgramFailed;

    // Kinect v1 optics (640x480): HFOV ~57.5deg, VFOV ~43.3deg - the
    // angular->NDC conversion uses tan(fov/2) per axis.
    private const float PcTanH = 0.548f;  // tan(57.5/2 deg)
    private const float PcTanV = 0.397f;  // tan(43.3/2 deg)
    private const float PcNearM = 0.8f;
    private const float PcFarM = 5.0f;
    // Kinect samples one point per 2x2 depth pixels. Larger screen-space
    // sprites close the visible gaps at 1080p while retaining perspective
    // attenuation so near geometry still reads as nearer.
    private const float PcSizeNearPx = 5.4f;
    private const float PcSizeFarPx = 1.8f;
    // Fixed 3D grid emitted by the bridge (step=2 over 640x480).
    private const int PcGridW = 320;
    private const int PcGridH = 240;
    private const float PcLineDepthJumpM = 0.08f; // break lines across depth discontinuities

    private const string PointCloudVertexShader = @"#version 120
varying vec4 vColor;
varying float vDepth;
varying float vSmoke;
uniform vec4 u_rect;      // layer quad in NDC: x0,y0,x1,y1
uniform vec2 u_scale;
uniform float u_rotation;
uniform float u_aspect;
uniform float u_near;
uniform float u_far;
uniform float u_sizeNear;
uniform float u_sizeFar;
uniform float u_time;
uniform float u_audio_low;
uniform float u_audio_mid;
uniform float u_audio_high;
uniform float u_beat;
uniform float u_level;      // envelope RMS 0..1 (gate do caos global)
uniform float u_centroid;  // brilho espectral 0..1 (agudos=1)
uniform float u_beat_phase; // fase do compasso 0..1 quando o BPM trava
uniform float u_smoke;       // envelope do mic Kinect (ou fallback do programa) 0..1
uniform float u_smoke_onset; // pulso de onset do mic 0..1 — acelera/esquenta a fumaça
void main()
{
    vec3 p = gl_Vertex.xyz;              // camera space: x right, y up, z fwd (m)
    // Invalid grid slot (bridge sentinel): keep it offscreen / invisible.
    if (gl_Color.a < 0.01 || p.z <= 0.01) {
        gl_Position = vec4(2.0, 2.0, 0.0, 1.0);
        gl_PointSize = 0.0;
        vColor = vec4(0.0);
        vDepth = 99.0;
        vSmoke = 0.0;
        return;
    }
    float low = clamp(u_audio_low, 0.0, 1.0);
    float mid = clamp(u_audio_mid, 0.0, 1.0);
    float high = clamp(u_audio_high, 0.0, 1.0);
    float beat = clamp(u_beat, 0.0, 1.0);
    float level = clamp(u_level, 0.0, 1.0);
    float cent = clamp(u_centroid, 0.0, 1.0);
    // Community pattern (uisato TD presets / Derivative tutorial): the whole
    // cloud breathes with the program level — silent = calm statue, loud =
    // agitation. Bands shape the motion, level gates its amplitude.
    float chaos = 0.25 + level * 0.75;
    // Keep the tracked body recognizable while adding POP-like flowing
    // fibres. Distinct bands control vertical breathing, lateral wisps and
    // beat transients; displacement is in camera-space metres.
    float wave = sin(p.y * 25.0 + p.x * 8.0 + u_time * (1.4 + high * 2.0));
    float grain = cos(p.x * 31.0 - p.y * 11.0 - u_time * (1.0 + mid * 2.5));
    p.x += wave * grain * (0.003 + mid * 0.018 + beat * 0.012) * chaos;
    p.y += sin(p.x * 17.0 + p.z * 3.0 + u_time * (1.0 + low * 1.5))
         * (0.002 + low * 0.010 + beat * 0.014) * chaos;
    // Bright transients (centroid high) tighten the ripple frequency —
    // guitar harmonics shimmer instead of just swelling.
    float shimmer = sin(p.y * 60.0 - u_time * (3.0 + cent * 4.0) + p.z * 9.0)
                  * cent * level * 0.006;
    p.z += shimmer;
    // Downbeat swell: a slow breath locked to the bar phase (0 at the beat)
    // — strummed guitar patterns push the whole cloud forward/back gently.
    float bar = sin(u_beat_phase * 6.2831853) * 0.5 + 0.5;
    p.z += (bar - 0.5) * level * 0.010;

    // Gentle auto-orbit around the capture volume so the cloud reads as real
    // 3D (parallax), not a flat billboard. Pivot near typical body distance.
    float yaw = sin(u_time * 0.28) * 0.42 + sin(u_time * 0.11) * 0.10;
    float pitch = cos(u_time * 0.22) * 0.08;
    vec3 pivot = vec3(0.0, -0.05, 2.2);
    vec3 q = p - pivot;
    float cy = cos(yaw); float sy = sin(yaw);
    q = vec3(q.x * cy + q.z * sy, q.y, -q.x * sy + q.z * cy);
    float cp = cos(pitch); float sp = sin(pitch);
    q = vec3(q.x, q.y * cp - q.z * sp, q.y * sp + q.z * cp);
    p = q + pivot;

    // ---- Fumaça sincronizada com o microfone do Kinect ----
    // Seed estável por ponto (posição): uma fração dos pontos do corpo se
    // desprende e sobe em loop (life 0->1 = vida da partícula). u_smoke
    // controla quantos pontos viram fumaça (o corpo se desfaz com o som);
    // u_smoke_onset acelera a subida e esquenta a cor no fragment.
    // Referência: uisato TD v2 — disintegration of the body into ash como
    // comportamento audio-reativo; aqui a fonte é o array do Kinect
    // (voz/ambiente), não o programa musical.
    float smokeSel = step(
        fract(sin(dot(p.xz, vec2(12.9898, 78.233)) + p.y * 3.71) * 43758.5453),
        clamp(u_smoke * 0.42, 0.0, 0.72));
    float smokeGrow = 0.0;
    float smokeAlpha = 1.0;
    if (smokeSel > 0.5)
    {
        float seed = fract(sin(dot(p.xz, vec2(39.346, 11.135)) + p.y * 5.33) * 24634.6345);
        float speed = 0.20 + seed * 0.30 + u_smoke_onset * 0.9;
        float life = fract(u_time * speed + seed * 9.7);
        // Redemoinho lateral que abre com a altura — lê como coluna de fumaça.
        p.x += sin(life * 6.2831853 + seed * 43.0) * (0.03 + life * 0.11);
        p.z += cos(life * 5.1 + seed * 31.0) * (0.03 + life * 0.09);
        p.y += life * (0.45 + seed * 0.80) * (1.0 + u_smoke_onset * 0.7);
        vSmoke = 1.0 - smoothstep(0.60, 1.0, life);
        smokeAlpha = smoothstep(0.0, 0.10, life) * (1.0 - smoothstep(0.72, 1.0, life));
        smokeGrow = life;
    }
    else vSmoke = 0.0;

    float z = max(p.z, 0.05);
    // Pinhole: angular coords -> scene NDC -> remap into the layer rect.
    vec2 ang = vec2(p.x, p.y) / z;
    vec2 scene = vec2(ang.x / 0.548, ang.y / 0.397); // tan(hfov/2), tan(vfov/2)
    vec2 rect = mix(u_rect.xy, u_rect.zw, scene * 0.5 + 0.5);
    vec2 center = (u_rect.xy + u_rect.zw) * 0.5;
    vec2 pixelSpace = (rect - center) * vec2(u_aspect, 1.0) * u_scale;
    float cr = cos(u_rotation); float sr = sin(u_rotation);
    pixelSpace = mat2(cr, -sr, sr, cr) * pixelSpace;
    rect = center + pixelSpace / vec2(u_aspect, 1.0);
    gl_Position = vec4(rect, 0.0, 1.0);
    float t = clamp((z - u_near) / max(u_far - u_near, 0.01), 0.0, 1.0);
    gl_PointSize = mix(u_sizeNear, u_sizeFar, t)
                 * (1.0 + beat * 0.35 + high * 0.12 + level * 0.18)
                 * (1.0 + smokeGrow * 1.4);
    vColor = vec4(gl_Color.rgb, gl_Color.a * smokeAlpha);
    vDepth = z;
}";

    private const string PointCloudFragmentShader = @"#version 120
varying vec4 vColor;
varying float vDepth;
varying float vSmoke;
uniform float u_alpha;
uniform float u_near;
uniform float u_far;
uniform float u_audio_high;
uniform float u_beat;
uniform float u_level;
uniform float u_centroid;
uniform float u_smoke_onset;
void main()
{
    if (vColor.a < 0.01) discard; // invalid grid slot
    vec2 d = gl_PointCoord - vec2(0.5);
    float r = length(d) * 2.0;                    // 0 center -> 1 edge
    // GLSL leaves smoothstep undefined when edge0 >= edge1. The reversed
    // edges used here returned zero on Intel, discarding every point.
    float a = 1.0 - smoothstep(0.35, 1.0, r);     // soft round sprite
    if (a <= 0.004) discard;
    float t = clamp((vDepth - u_near) / max(u_far - u_near, 0.01), 0.0, 1.0);
    float fade = mix(1.0, 0.42, t);               // far points sink into haze
    float level = clamp(u_level, 0.0, 1.0);
    float cent = clamp(u_centroid, 0.0, 1.0);
    float energy = clamp(u_audio_high * 0.18 + u_beat * 0.28 + level * 0.16, 0.0, 0.55);
    // Centroid hue drift: dark/low material stays in the captured hue,
    // bright harmonic content (guitar leads, cymbals) warms toward gold.
    vec3 warm = vec3(1.0, 0.82, 0.45);
    vec3 col = mix(vColor.rgb, warm, cent * level * 0.22);
    // Fumaça: dessatura para cinza-frio; onset do mic esquenta para brasa —
    // puffs visuais nos transientes de voz/batida próximas ao array.
    vec3 smokeCol = mix(vec3(0.60, 0.65, 0.75), vec3(1.0, 0.52, 0.22),
                        clamp(u_smoke_onset, 0.0, 1.0));
    col = mix(col, smokeCol, vSmoke * 0.9);
    // rgb carries per-point color (RGB mode) or mono luminance (depth/IR).
    gl_FragColor = vec4(col * (1.0 + energy), a * fade * u_alpha);
}";

    private bool TryBuildPointCloudProgram(OpenGL gl)
    {
        if (_pcProgram != 0) return true;
        if (_pcProgramFailed) return false;
        uint vs = 0, fs = 0;
        try
        {
            vs = CompileShader(gl, OpenGL.GL_VERTEX_SHADER, PointCloudVertexShader, out var vsLog);
            if (vs == 0)
            {
                _logger.Warn($"[Render] PointCloud vertex shader failed: {vsLog}");
                _pcProgramFailed = true;
                return false;
            }
            fs = CompileShader(gl, OpenGL.GL_FRAGMENT_SHADER, PointCloudFragmentShader, out var fsLog);
            if (fs == 0)
            {
                _logger.Warn($"[Render] PointCloud fragment shader failed: {fsLog}");
                _pcProgramFailed = true;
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
                _logger.Warn($"[Render] PointCloud program link failed: {GetProgramLog(gl, program)}");
                gl.DeleteProgram(program);
                _pcProgramFailed = true;
                return false;
            }
            _pcProgram = program;
            _pcURect = gl.GetUniformLocation(program, "u_rect");
            _pcUScale = gl.GetUniformLocation(program, "u_scale");
            _pcURotation = gl.GetUniformLocation(program, "u_rotation");
            _pcUAspect = gl.GetUniformLocation(program, "u_aspect");
            _pcUAlpha = gl.GetUniformLocation(program, "u_alpha");
            _pcUSizeNear = gl.GetUniformLocation(program, "u_sizeNear");
            _pcUSizeFar = gl.GetUniformLocation(program, "u_sizeFar");
            _pcUNear = gl.GetUniformLocation(program, "u_near");
            _pcUFar = gl.GetUniformLocation(program, "u_far");
            _pcUTime = gl.GetUniformLocation(program, "u_time");
            _pcULow = gl.GetUniformLocation(program, "u_audio_low");
            _pcUMid = gl.GetUniformLocation(program, "u_audio_mid");
            _pcUHigh = gl.GetUniformLocation(program, "u_audio_high");
            _pcUBeat = gl.GetUniformLocation(program, "u_beat");
            _pcULevel = gl.GetUniformLocation(program, "u_level");
            _pcUCentroid = gl.GetUniformLocation(program, "u_centroid");
            _pcUBeatPhase = gl.GetUniformLocation(program, "u_beat_phase");
            _pcUSmoke = gl.GetUniformLocation(program, "u_smoke");
            _pcUSmokeOnset = gl.GetUniformLocation(program, "u_smoke_onset");
            _pcUSprite = gl.GetUniformLocation(program, "u_sprite");
            _logger.Info("[Render] PointCloud program ready (GL_POINTS sprites + wire grid)");
            return true;
        }
        catch (Exception ex)
        {
            _logger.Warn($"[Render] PointCloud shader setup failed: {ex.Message}");
            _pcProgramFailed = true;
            return false;
        }
        finally
        {
            if (vs != 0) gl.DeleteShader(vs);
            if (fs != 0) gl.DeleteShader(fs);
        }
    }

    /// <summary>Draw the latest GPU point buffer inside the layer quad.
    /// Client-side vertex/color arrays feed gl_Vertex/gl_Color directly.
    /// Also draws a lightweight wire grid over the fixed 320x240 depth grid
    /// so the cloud reads as a 3D surface (\"linhas que unem os pontos\").
    /// Source-agnostic: works for the Kinect depth pipeline and for 2D
    /// sources (webcam:/ndi://) synthesizing points via PointCloudSynth.</summary>
    private void DrawKinectPointCloud(OpenGL gl, IMediaSource src, IPointCloudSource pcs, float alpha, LayerData? data)
    {
        if (!pcs.TryGetPointCloudFrame(out var verts, out var count) || verts == null) return;
        if (!TryBuildPointCloudProgram(gl)) return;

        var srcW = src.Width > 0 ? src.Width : 640;
        var srcH = src.Height > 0 ? src.Height : 480;
        GetLayerQuad(srcW, srcH, data, out var x0, out var y0, out var x1, out var y1, out _);

        gl.UseProgram(_pcProgram);
        gl.Uniform4(_pcURect, x0, y0, x1, y1);
        gl.Uniform2(_pcUScale, (float)Math.Clamp(data?.TransformScaleX ?? 1.0, 0.1, 4.0), (float)Math.Clamp(data?.TransformScaleY ?? 1.0, 0.1, 4.0));
        gl.Uniform1(_pcURotation, (float)((data?.TransformRotation ?? 0.0) * Math.PI / 180.0));
        gl.Uniform1(_pcUAspect, ViewportWidth > 0 && ViewportHeight > 0 ? (float)ViewportWidth / ViewportHeight : 1f);
        gl.Uniform1(_pcUAlpha, alpha);
        gl.Uniform1(_pcUSizeNear, PcSizeNearPx);
        gl.Uniform1(_pcUSizeFar, PcSizeFarPx);
        gl.Uniform1(_pcUNear, PcNearM);
        gl.Uniform1(_pcUFar, PcFarM);
        var react = _audio?.ReactivityScale ?? 1f;
        gl.Uniform1(_pcUTime, (float)_shaderClock.Elapsed.TotalSeconds);
        gl.Uniform1(_pcULow, _audio == null ? 0f : Math.Clamp(_audio.NormLow * react, 0f, 1f));
        gl.Uniform1(_pcUMid, _audio == null ? 0f : Math.Clamp(_audio.NormMid * react, 0f, 1f));
        gl.Uniform1(_pcUHigh, _audio == null ? 0f : Math.Clamp(_audio.NormHigh * react, 0f, 1f));
        gl.Uniform1(_pcUBeat, _audio == null ? 0f : Math.Clamp(_audio.OnsetPulse * react, 0f, 1f));
        gl.Uniform1(_pcULevel, _audio == null ? 0f : Math.Clamp(_audio.Envelope * react, 0f, 1f));
        gl.Uniform1(_pcUCentroid, _audio == null ? 0f : Math.Clamp(_audio.Centroid, 0f, 1f));
        gl.Uniform1(_pcUBeatPhase, _audio == null ? 0f : Math.Clamp(_audio.BeatPhase * react, 0f, 1f));
        // Fumaça: canal dedicado do microfone do Kinect quando presente
        // (:mic na URI); sem ele, o envelope do programa vira o driver —
        // fontes 2D (webcam/NDI/test) também ganham fumaça reativa ao som.
        float smokeLvl, smokeOnset;
        if (src is KinectMediaSource kmic && kmic.HasMic)
        {
            smokeLvl = Math.Clamp(kmic.MicLevel * 1.15f, 0f, 1f);
            smokeOnset = Math.Clamp(kmic.MicOnset, 0f, 1f);
        }
        else
        {
            smokeLvl = Math.Clamp((_audio?.Envelope ?? 0f) * 0.9f, 0f, 1f);
            smokeOnset = Math.Clamp(_audio?.OnsetPulse ?? 0f, 0f, 1f);
        }
        gl.Uniform1(_pcUSmoke, smokeLvl);
        gl.Uniform1(_pcUSmokeOnset, smokeOnset);

        // 16B records: f32 x,y,z @0 + u8 r,g,b,a @12. The buffer starts
        // with a u32 count - skip PointRecordOffset bytes.
        var stride = KinectMediaSource.PointRecordSize;
        var baseOff = KinectMediaSource.PointRecordOffset;
        var hadProgramPointSize = gl.IsEnabled(PcProgramPointSize);
        var hadPointSprite = gl.IsEnabled(PcPointSprite);
        gl.Enable(PcProgramPointSize);
        gl.Enable(PcPointSprite);
        unsafe
        {
            fixed (byte* p = verts)
            {
                var vptr = (IntPtr)(void*)(p + baseOff);
                var cptr = (IntPtr)(void*)(p + baseOff + 12);
                gl.EnableClientState(OpenGL.GL_VERTEX_ARRAY);
                gl.VertexPointer(3, OpenGL.GL_FLOAT, stride, vptr);
                gl.EnableClientState(OpenGL.GL_COLOR_ARRAY);
                gl.ColorPointer(4, OpenGL.GL_UNSIGNED_BYTE, stride, cptr);

                // 1) Wire grid (lines connecting neighboring valid points).
                // Only when the bridge emitted the fixed grid (count == grid points or grid+tracked joints).
                var gridCount = PcGridW * PcGridH;
                if (count >= gridCount)
                {
                    gl.Uniform1(_pcUSprite, 0.0f);
                    gl.Uniform1(_pcUAlpha, alpha * 0.75f);
                    DrawPointCloudWireGrid(gl, p + baseOff, count);
                }

                // 2) Point sprites on top.
                gl.Uniform1(_pcUSprite, 1.0f);
                gl.Uniform1(_pcUSizeNear, PcSizeNearPx);
                gl.Uniform1(_pcUSizeFar, PcSizeFarPx);
                gl.Uniform1(_pcUAlpha, alpha);
                gl.DrawArrays(OpenGL.GL_POINTS, 0, count);

                gl.DisableClientState(OpenGL.GL_COLOR_ARRAY);
                gl.DisableClientState(OpenGL.GL_VERTEX_ARRAY);
            }
        }
        if (!hadPointSprite) gl.Disable(PcPointSprite);
        if (!hadProgramPointSize) gl.Disable(PcProgramPointSize);
        gl.UseProgram(0);
        _genVideoSrc = src;
    }

    /// <summary>
    /// Builds index pairs for adjacent valid grid points (4-neighborhood, stride 2 in grid
    /// to keep draw count reasonable) and draws GL_LINES. Skips invalid slots (a==0) and
    /// depth discontinuities to avoid long \"rubber bands\" at object edges.
    /// </summary>
    private static unsafe void DrawPointCloudWireGrid(OpenGL gl, byte* basePtr, int totalCount)
    {
        var gridCount = PcGridW * PcGridH;
        if (totalCount < gridCount) return;
        // Stride 3 => ~1/3 das células do stride 2: a malha continua lendo
        // como superfície 3D mas corta ~55% do custo CPU (varredura +
        // índice) e dos segmentos GL_LINES por frame — medido pc-layer
        // ~9-11ms com sprites+wire juntos.
        const int s = 3;
        // Worst case: two neighbors per visited cell, 2 indices per segment.
        var maxPairs = ((PcGridH / s) * (PcGridW / s) * 4);
        // uint, não ushort: o índice do grid chega a 76799 (>65535) — com
        // ushort os pontos do terço inferior conectavam no vértice errado
        // (linhas espúrias na base da nuvem).
        var indices = ArrayPool<uint>.Shared.Rent(maxPairs);
        int n = 0;
        try
        {
            for (int y = 0; y < PcGridH; y += s)
            {
                int y2 = y + s;
                for (int x = 0; x < PcGridW; x += s)
                {
                    int i = y * PcGridW + x;
                    if (!IsValidPcPoint(basePtr, i)) continue;
                    float zi = ReadPcZ(basePtr, i);

                    int x2 = x + s;
                    if (x2 < PcGridW)
                    {
                        int j = y * PcGridW + x2;
                        if (IsValidPcPoint(basePtr, j) && MathF.Abs(zi - ReadPcZ(basePtr, j)) <= PcLineDepthJumpM)
                        {
                            indices[n++] = (uint)i;
                            indices[n++] = (uint)j;
                        }
                    }
                    if (y2 < PcGridH)
                    {
                        int j = y2 * PcGridW + x;
                        if (IsValidPcPoint(basePtr, j) && MathF.Abs(zi - ReadPcZ(basePtr, j)) <= PcLineDepthJumpM)
                        {
                            indices[n++] = (uint)i;
                            indices[n++] = (uint)j;
                        }
                    }
                }
            }

            if (n >= 2)
            {
                // Slightly dimmer/thinner look than points: we reuse same shader/alpha
                // but drawing lines gives the \"mesh\" feel requested.
                gl.LineWidth(1.0f);
                fixed (uint* ip = indices)
                {
                    gl.DrawElements(OpenGL.GL_LINES, n, OpenGL.GL_UNSIGNED_INT, (IntPtr)(void*)ip);
                }
            }
        }
        finally
        {
            ArrayPool<uint>.Shared.Return(indices);
        }
    }

    private static unsafe bool IsValidPcPoint(byte* basePtr, int index)
    {
        // record layout: float xyz (12B) + rgba (4B), alpha at offset 15.
        return basePtr[index * KinectMediaSource.PointRecordSize + 15] > 10;
    }

    private static unsafe float ReadPcZ(byte* basePtr, int index)
    {
        return *(float*)(basePtr + index * KinectMediaSource.PointRecordSize + 8);
    }
}