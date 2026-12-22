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
    private uint _pcProgram;
    private int _pcURect, _pcUAlpha, _pcUSizeNear, _pcUSizeFar, _pcUNear, _pcUFar;
    private bool _pcProgramFailed;

    // Kinect v1 optics (640x480): HFOV ~57.5deg, VFOV ~43.3deg — the
    // angular->NDC conversion uses tan(fov/2) per axis.
    private const float PcTanH = 0.548f;  // tan(57.5/2 deg)
    private const float PcTanV = 0.397f;  // tan(43.3/2 deg)
    private const float PcNearM = 0.8f;
    private const float PcFarM = 5.0f;
    private const float PcSizeNearPx = 6.5f;
    private const float PcSizeFarPx = 2.5f;

    private const string PointCloudVertexShader = @"#version 120
varying vec4 vColor;
varying float vDepth;
uniform vec4 u_rect;      // layer quad in NDC: x0,y0,x1,y1
uniform float u_near;
uniform float u_far;
uniform float u_sizeNear;
uniform float u_sizeFar;
void main()
{
    vec3 p = gl_Vertex.xyz;              // camera space: x right, y up, z fwd (m)
    float z = max(p.z, 0.05);
    // Pinhole: angular coords -> scene NDC -> remap into the layer rect.
    vec2 ang = vec2(p.x, p.y) / z;
    vec2 scene = vec2(ang.x / 0.548, ang.y / 0.397); // tan(hfov/2), tan(vfov/2)
    vec2 rect = mix(u_rect.xy, u_rect.zw, scene * 0.5 + 0.5);
    gl_Position = vec4(rect, 0.0, 1.0);
    float t = clamp((z - u_near) / max(u_far - u_near, 0.01), 0.0, 1.0);
    gl_PointSize = mix(u_sizeNear, u_sizeFar, t);
    vColor = gl_Color;
    vDepth = z;
}";

    private const string PointCloudFragmentShader = @"#version 120
varying vec4 vColor;
varying float vDepth;
uniform float u_alpha;
uniform float u_near;
uniform float u_far;
void main()
{
    vec2 d = gl_PointCoord - vec2(0.5);
    float r = length(d) * 2.0;                    // 0 center -> 1 edge
    float a = smoothstep(1.0, 0.35, r);           // soft round sprite
    if (a <= 0.004) discard;
    float t = clamp((vDepth - u_near) / max(u_far - u_near, 0.01), 0.0, 1.0);
    float fade = mix(1.0, 0.30, t);               // far points sink into haze
    // vColor.a is the record pad byte (0) — sprite alpha comes from shape
    // only; rgb still carries the per-point color.
    gl_FragColor = vec4(vColor.rgb, a * fade * u_alpha);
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
    /// Client-side vertex/color arrays feed gl_Vertex/gl_Color directly —
    /// zero GPU upload cost beyond the draw itself.</summary>
    private void DrawKinectPointCloud(OpenGL gl, KinectMediaSource src, float alpha, LayerData? data)
    {
        var verts = src.PointVerts;
        var count = src.PointCount;
        if (verts == null || count <= 0) return;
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

        // 16B records: f32 x,y,z @0 + u8 r,g,b,pad @12. The buffer starts
        // with a u32 count — skip PointRecordOffset bytes.
        var stride = KinectMediaSource.PointRecordSize;
        var baseOff = KinectMediaSource.PointRecordOffset;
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
        gl.UseProgram(0);
        _genVideoSrc = src;
    }
}
