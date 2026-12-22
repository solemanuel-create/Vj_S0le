using System;
using SharpGL;
using Vj_S0le_0.Media;
using Vj_S0le_0.Project;

namespace Vj_S0le_0.Render;

/// <summary>
/// GPU point-cloud renderer for the kinect:pointcloud3d* stream modes
/// (KFB1 9/10). The bridge emits raw camera-space points (f32 x,y,z meters
/// + u8 rgb); this path projects them as round sprites with gl_PointSize —
/// the TouchDesigner Point Sprite / openFrameworks VBO approach, adapted
/// to the fixed-function-compatible pipeline (gl_Vertex/gl_Color client
/// arrays, #version 120). No CPU splat, no intermediate texture: the
/// vertex buffer is pinned and drawn directly each frame.
/// </summary>
public sealed partial class RenderModule
{
    private const uint PcProgramPointSize = 0x8642; // GL_PROGRAM_POINT_SIZE
    private const uint PcPointSprite = 0x8861;       // GL_POINT_SPRITE
    private uint _pcProgram;
    private int _pcURect, _pcUAlpha, _pcUSizeNear, _pcUSizeFar, _pcUNear, _pcUFar;
    private int _pcUTime, _pcULow, _pcUMid, _pcUHigh, _pcUBeat;
    private bool _pcProgramFailed;

    // Kinect v1 optics (640x480): HFOV ~57.5deg, VFOV ~43.3deg — the
    // angular->NDC conversion uses tan(fov/2) per axis.
    private const float PcTanH = 0.548f;  // tan(57.5/2 deg)
    private const float PcTanV = 0.397f;  // tan(43.3/2 deg)
    private const float PcNearM = 0.8f;
    private const float PcFarM = 5.0f;
    // Kinect samples one point per 2x2 depth pixels. Larger screen-space
    // sprites close the visible gaps at 1080p while retaining perspective
    // attenuation so near geometry still reads as nearer.
    private const float PcSizeNearPx = 4.8f;
    private const float PcSizeFarPx = 2.5f;

    private const string PointCloudVertexShader = @"#version 120
varying vec4 vColor;
varying float vDepth;
uniform vec4 u_rect;      // layer quad in NDC: x0,y0,x1,y1
uniform float u_near;
uniform float u_far;
uniform float u_sizeNear;
uniform float u_sizeFar;
uniform float u_time;
uniform float u_audio_low;
uniform float u_audio_mid;
uniform float u_audio_high;
uniform float u_beat;
void main()
{
    vec3 p = gl_Vertex.xyz;              // camera space: x right, y up, z fwd (m)
    float low = clamp(u_audio_low, 0.0, 1.0);
    float mid = clamp(u_audio_mid, 0.0, 1.0);
    float high = clamp(u_audio_high, 0.0, 1.0);
    float beat = clamp(u_beat, 0.0, 1.0);
    // Keep the tracked body recognizable while adding POP-like flowing
    // fibres. Distinct bands control vertical breathing, lateral wisps and
    // beat transients; displacement is in camera-space metres.
    float wave = sin(p.y * 25.0 + p.x * 8.0 + u_time * (1.4 + high * 2.0));
    float grain = cos(p.x * 31.0 - p.y * 11.0 - u_time * (1.0 + mid * 2.5));
    p.x += wave * grain * (0.004 + mid * 0.025 + beat * 0.018);
    p.y += sin(p.x * 17.0 + p.z * 3.0 + u_time * (1.0 + low * 1.5))
         * (0.003 + low * 0.014 + beat * 0.020);
    float z = max(p.z, 0.05);
    // Pinhole: angular coords -> scene NDC -> remap into the layer rect.
    vec2 ang = vec2(p.x, p.y) / z;
    vec2 scene = vec2(ang.x / 0.548, ang.y / 0.397); // tan(hfov/2), tan(vfov/2)
    vec2 rect = mix(u_rect.xy, u_rect.zw, scene * 0.5 + 0.5);
    gl_Position = vec4(rect, 0.0, 1.0);
    float t = clamp((z - u_near) / max(u_far - u_near, 0.01), 0.0, 1.0);
    gl_PointSize = mix(u_sizeNear, u_sizeFar, t) * (1.0 + beat * 0.45 + high * 0.18);
    vColor = gl_Color;
    vDepth = z;
}";

    private const string PointCloudFragmentShader = @"#version 120
varying vec4 vColor;
varying float vDepth;
uniform float u_alpha;
uniform float u_near;
uniform float u_far;
uniform float u_audio_high;
uniform float u_beat;
void main()
{
    vec2 d = gl_PointCoord - vec2(0.5);
    float r = length(d) * 2.0;                    // 0 center -> 1 edge
    // GLSL leaves smoothstep undefined when edge0 >= edge1. The reversed
    // edges used here returned zero on Intel, discarding every point.
    float a = 1.0 - smoothstep(0.35, 1.0, r);     // soft round sprite
    if (a <= 0.004) discard;
    float t = clamp((vDepth - u_near) / max(u_far - u_near, 0.01), 0.0, 1.0);
    float fade = mix(1.0, 0.38, t);               // far points sink into haze
    float energy = clamp(u_audio_high * 0.20 + u_beat * 0.32, 0.0, 0.42);
    // vColor.a is the record pad byte (0) — sprite alpha comes from shape
    // only; rgb still carries the per-point color.
    gl_FragColor = vec4(vColor.rgb * (1.0 + energy), a * fade * u_alpha);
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
            _logger.Info("[Render] PointCloud program ready (GL_POINTS sprites)");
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
    /// Client-side vertex/color arrays feed gl_Vertex/gl_Color directly.</summary>
    private void DrawKinectPointCloud(OpenGL gl, KinectMediaSource src, float alpha, LayerData? data)
    {
        if (!src.TryGetPointCloudFrame(out var verts, out var count) || verts == null) return;
        if (!TryBuildPointCloudProgram(gl)) return;

        var srcW = src.Width > 0 ? src.Width : 640;
        var srcH = src.Height > 0 ? src.Height : 480;
        GetLayerQuad(srcW, srcH, data, out var x0, out var y0, out var x1, out var y1, out _);

        gl.UseProgram(_pcProgram);
        gl.Uniform4(_pcURect, x0, y0, x1, y1);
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

        // 16B records: f32 x,y,z @0 + u8 r,g,b,pad @12. The buffer starts
        // with a u32 count — skip PointRecordOffset bytes.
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
}
