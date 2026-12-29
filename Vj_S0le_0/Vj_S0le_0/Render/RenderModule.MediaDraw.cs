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
    private void EnsureTextureData(OpenGL gl, LayerTexture tex, IMediaSource src)
    {
        if (!src.HasNewFrame) return;
        if (_nv12Ready && src is INv12Source nv12 && nv12.IsNv12
            && nv12.TryConsumeNv12(out var y, out var uv))
        {
            UploadNv12(gl, tex, src, y, uv, nv12.UsesBt709, nv12.UsesFullRange);
            tex.Nv12 = true;
            return;
        }
        // Fallback BGRA (fonte sem NV12, shader NV12 indisponivel ou frame
        // veio por caminho BGRA): consome o frame pendente e sobe como antes.
        var pixels = src.ConsumeFrame();
        if (pixels != null && src.Width > 0 && src.Height > 0)
        {
            UploadBgra(gl, tex, src, pixels);
            tex.Nv12 = false;
        }
    }

    private void DrawLayer(OpenGL gl, IMediaSource src, float alpha, LayerData? data = null)
    {
        // Fonte Unloaded (Close/OFF ou ainda não aberta): a textura cacheada
        // por src.Id guardaria o último frame para sempre — fonte morta não
        // compõe imagem (mesma regra do EnsureGenVideoFrame acima).
        if (src.State == MediaSourceState.Unloaded) return;
        // GPU point cloud: kinect:pointcloud3d* (real depth) and
        // webcam:/ndi://...:pointcloud (luminance-as-depth synthesis) —
        // point list, not a texture: dedicated sprite path inside the
        // same layer quad/fit rules.
        if (src is IPointCloudSource pcs && pcs.IsPointCloud)
        {
            TimePass("pc-layer", () => DrawKinectPointCloud(gl, src, pcs, alpha, data));
            return;
        }
        var tex = GetOrCreateTexture(src);
        EnsureTextureData(gl, tex, src);

        if (tex.W <= 0 || tex.H <= 0) return;
        var srcW = src.Width > 0 ? src.Width : tex.W;
        var srcH = src.Height > 0 ? src.Height : tex.H;
        GetLayerQuad(srcW, srcH, data, out var x0, out var y0, out var x1, out var y1, out var viewAspect);
        GetSourceFraming(srcW, srcH, viewAspect, data, out var u0, out var v0, out var u1, out var v1);

        if (tex.Nv12) DrawNv12(gl, tex, x0, y0, x1, y1, alpha, u0, v0, u1, v1, data);
        else DrawBgra(gl, tex, x0, y0, x1, y1, alpha, u0, v0, u1, v1, data);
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
        float u0 = 0f, float v0 = 0f, float u1 = 1f, float v1 = 1f, LayerData? data = null)
    {
        gl.UseProgram(0);
        gl.ActiveTexture(OpenGL.GL_TEXTURE0);
        gl.Enable(OpenGL.GL_TEXTURE_2D);
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, tex.Ids[0]);
        gl.Color(1f, 1f, 1f, alpha);

        gl.Begin(OpenGL.GL_QUADS);
        gl.TexCoord(u0, v1); LayerVertex(gl, data, x0, y0);
        gl.TexCoord(u1, v1); LayerVertex(gl, data, x1, y0);
        gl.TexCoord(u1, v0); LayerVertex(gl, data, x1, y1);
        gl.TexCoord(u0, v0); LayerVertex(gl, data, x0, y1);
        gl.End();

        gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
    }

    private void DrawNv12(OpenGL gl, LayerTexture tex, float x0, float y0, float x1, float y1, float alpha,
        float u0 = 0f, float v0 = 0f, float u1 = 1f, float v1 = 1f, LayerData? data = null)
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
        gl.TexCoord(u0, v1); LayerVertex(gl, data, x0, y0);
        gl.TexCoord(u1, v1); LayerVertex(gl, data, x1, y0);
        gl.TexCoord(u1, v0); LayerVertex(gl, data, x1, y1);
        gl.TexCoord(u0, v0); LayerVertex(gl, data, x0, y1);
        gl.End();

        gl.ActiveTexture(OpenGL.GL_TEXTURE0);
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0);
        gl.UseProgram(0);
    }

    private void LayerVertex(OpenGL gl, LayerData? data, float x, float y)
    {
        var sx = Math.Clamp(data?.TransformScaleX ?? 1.0, 0.1, 4.0);
        var sy = Math.Clamp(data?.TransformScaleY ?? 1.0, 0.1, 4.0);
        var angle = (data?.TransformRotation ?? 0.0) * Math.PI / 180.0;
        if (sx == 1.0 && sy == 1.0 && Math.Abs(angle) < 1e-9) { gl.Vertex(x, y); return; }
        var cx = ((data?.RectX ?? 0.0) + (data?.RectW ?? 1.0) / 2.0) * 2.0 - 1.0;
        var cy = 1.0 - ((data?.RectY ?? 0.0) + (data?.RectH ?? 1.0) / 2.0) * 2.0;
        var aspect = ViewportWidth > 0 && ViewportHeight > 0 ? (double)ViewportWidth / ViewportHeight : 1.0;
        var px = (x - cx) * aspect * sx;
        var py = (y - cy) * sy;
        var rx = px * Math.Cos(angle) - py * Math.Sin(angle);
        var ry = px * Math.Sin(angle) + py * Math.Cos(angle);
        gl.Vertex((float)(cx + rx / aspect), (float)(cy + ry));
    }

    private void UploadBgra(OpenGL gl, LayerTexture tex, IMediaSource src, byte[] pixels)
    {
        gl.ActiveTexture(OpenGL.GL_TEXTURE0);
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, tex.Ids[0]);
        var expected = src.Width * src.Height * 4;
        if (pixels.Length < expected) { gl.BindTexture(OpenGL.GL_TEXTURE_2D, 0); return; }

        // SharpGL 3.1.1 TexSubImage2D(byte[]) overload is not available; TexImage2D(byte[]) is.
        // Internalformat BGRA (não RGBA): o frame já chega BGRA — pedir RGBA
        // forçava o driver a swizzlear ~4MB por frame (medido up_ms 35-63ms
        // em webcam 720p). BGRA interno zera a conversão; a amostragem
        // continua devolvendo (r,g,b,a) correto. Pino via GCHandle em vez do
        // overload byte[] para eliminar qualquer marshal escondido.
        _uploadWatch.Restart();
        var pin = System.Runtime.InteropServices.GCHandle.Alloc(pixels, System.Runtime.InteropServices.GCHandleType.Pinned);
        try
        {
            gl.TexImage2D(OpenGL.GL_TEXTURE_2D, 0, OpenGL.GL_BGRA, src.Width, src.Height, 0,
                OpenGL.GL_BGRA, OpenGL.GL_UNSIGNED_BYTE, pin.AddrOfPinnedObject());
        }
        finally
        {
            pin.Free();
        }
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
        var pinY = System.Runtime.InteropServices.GCHandle.Alloc(y, System.Runtime.InteropServices.GCHandleType.Pinned);
        try
        {
            gl.TexImage2D(OpenGL.GL_TEXTURE_2D, 0, OpenGL.GL_LUMINANCE, w, h, 0,
                OpenGL.GL_LUMINANCE, OpenGL.GL_UNSIGNED_BYTE, pinY.AddrOfPinnedObject());
        }
        finally { pinY.Free(); }

        gl.ActiveTexture(OpenGL.GL_TEXTURE1);
        gl.BindTexture(OpenGL.GL_TEXTURE_2D, uvTex);
        var pinUv = System.Runtime.InteropServices.GCHandle.Alloc(uv, System.Runtime.InteropServices.GCHandleType.Pinned);
        try
        {
            gl.TexImage2D(OpenGL.GL_TEXTURE_2D, 0, OpenGL.GL_LUMINANCE_ALPHA, cw, ch, 0,
                OpenGL.GL_LUMINANCE_ALPHA, OpenGL.GL_UNSIGNED_BYTE, pinUv.AddrOfPinnedObject());
        }
        finally { pinUv.Free(); }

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
        var fillRect = mode is "cover" or "stretch"; // native uses source pixel dimensions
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
        if (mode == "native") { qw = srcW; qh = srcH; }
        else if (fillRect) { qw = pw; qh = ph; }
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
            DeleteProgramCap(gl);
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
