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



    // Shaders do point cloud vivem em ShaderLibrary/PointCloud/ (copiados para
    // <exe>/shaders/PointCloud no build) em vez de strings C# — falha de
    // compilacao fica rastreavel no arquivo, nao escondida no assembly.
    private static string LoadPointCloudShader(string fileName)
    {
        var path = System.IO.Path.Combine(AppContext.BaseDirectory, "shaders", "PointCloud", fileName);
        return System.IO.File.Exists(path) ? System.IO.File.ReadAllText(path) : string.Empty;
    }

    private bool TryBuildPointCloudProgram(OpenGL gl)
    {
        if (_pcProgram != 0) return true;
        if (_pcProgramFailed) return false;
        uint vs = 0, fs = 0;
        try
        {
            vs = CompileShader(gl, OpenGL.GL_VERTEX_SHADER, LoadPointCloudShader("pointcloud.vert"), out var vsLog);
            if (vs == 0)
            {
                _logger.Warn($"[Render] PointCloud vertex shader failed: {vsLog}");
                _pcProgramFailed = true;
                return false;
            }
            fs = CompileShader(gl, OpenGL.GL_FRAGMENT_SHADER, LoadPointCloudShader("pointcloud.fsh"), out var fsLog);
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