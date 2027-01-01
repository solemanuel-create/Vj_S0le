using System;

namespace Vj_S0le_0.Media;

/// <summary>
/// Conversores YUV -> BGRA em CPU (I420/IYUV, NV12 contiguo, YUY2, UYVY e
/// planos NV12 separados Y/UV) usados pela captura de camera.
/// Coeficientes Q8 equivalentes as matrizes do shader NV12 do RenderModule.
/// </summary>
public static class YuvToBgraConverter
{
    // UYVY: per 4-byte pair the order is U,Y0,V,Y1 (chroma shared by both
    // pixels) — the inverse siting of YUY2's Y0,U,Y1,V.
    public static bool TryUyvyToBgra(byte[] data, int w, int h, byte[] dst)
    {
        var frameSize = w * h * 2;
        if (data.Length < frameSize || dst.Length < w * h * 4) return false;
        for (var y = 0; y < h; y++)
        {
            var srcRow = y * w * 2;
            var dstRow = y * w * 4;
            for (var x = 0; x < w; x += 2)
            {
                var s = srcRow + x * 2;
                var u = data[s];
                var y0 = data[s + 1];
                var v = data[s + 2];
                var y1 = data[s + 3];
                YuvToBgra(y0, u, v, dst, dstRow + x * 4);
                if (x + 1 < w)
                    YuvToBgra(y1, u, v, dst, dstRow + (x + 1) * 4);
            }
        }
        return true;
    }

    public static bool TryI420ToBgra(byte[] data, int w, int h, byte[] dst)
    {
        var ySize = w * h;
        var uvSize = (w / 2) * (h / 2);
        if (data.Length < ySize + uvSize * 2 || dst.Length < ySize * 4) return false;
        var uOff = ySize;
        var vOff = ySize + uvSize;
        var halfW = w / 2;
        for (var y = 0; y < h; y++)
        {
            var yRow = y * w;
            var uvRow = (y / 2) * halfW;
            var dstRow = y * w * 4;
            for (var x = 0; x < w; x++)
            {
                var uv = uvRow + (x / 2);
                YuvToBgra(data[yRow + x], data[uOff + uv], data[vOff + uv], dst, dstRow + x * 4);
            }
        }
        return true;
    }

    public static bool TryNv12ToBgra(byte[] data, int w, int h, byte[] dst)
    {
        var ySize = w * h;
        if (data.Length < ySize + (w * h / 2) || dst.Length < ySize * 4) return false;
        var uvOff = ySize;
        for (var y = 0; y < h; y++)
        {
            var yRow = y * w;
            var uvRow = uvOff + (y / 2) * w;
            var dstRow = y * w * 4;
            for (var x = 0; x < w; x++)
            {
                var uv = uvRow + (x & ~1);
                YuvToBgra(data[yRow + x], data[uv], data[uv + 1], dst, dstRow + x * 4);
            }
        }
        return true;
    }

    public static bool TryYuy2ToBgra(byte[] data, int w, int h, byte[] dst)
    {
        var frameSize = w * h * 2;
        if (data.Length < frameSize || dst.Length < w * h * 4) return false;
        for (var y = 0; y < h; y++)
        {
            var srcRow = y * w * 2;
            var dstRow = y * w * 4;
            for (var x = 0; x < w; x += 2)
            {
                var s = srcRow + x * 2;
                var y0 = data[s];
                var u = data[s + 1];
                var y1 = data[s + 2];
                var v = data[s + 3];
                YuvToBgra(y0, u, v, dst, dstRow + x * 4);
                if (x + 1 < w)
                    YuvToBgra(y1, u, v, dst, dstRow + (x + 1) * 4);
            }
        }
        return true;
    }

    public static void YuvToBgra(byte y, byte u, byte v, byte[] dst, int i)
    {
        var c = y - 16;
        var d = u - 128;
        var e = v - 128;
        if (c < 0) c = 0;
        var r = (298 * c + 409 * e + 128) >> 8;
        var g = (298 * c - 100 * d - 208 * e + 128) >> 8;
        var b = (298 * c + 516 * d + 128) >> 8;
        dst[i] = (byte)(b < 0 ? 0 : (b > 255 ? 255 : b));
        dst[i + 1] = (byte)(g < 0 ? 0 : (g > 255 ? 255 : g));
        dst[i + 2] = (byte)(r < 0 ? 0 : (r > 255 ? 255 : r));
        dst[i + 3] = 255;
    }

    // Conversao NV12 (planos separados Y/UV intercalado, UV stride w) para
    // BGRA usada por consumidores legados (Piano/Tracking/recording/smoke).
    // Coeficientes Q8 equivalentes as matrizes do shader NV12 do RenderModule.
    public static bool TryNv12PlanesToBgra(byte[] yPlane, byte[] uvPlane, int w, int h, byte[] dst,
        bool bt709, bool fullRange)
    {
        var ySize = w * h;
        if (yPlane.Length < ySize || uvPlane.Length < ySize / 2 || dst.Length < ySize * 4) return false;
        int yScale, rV, gU, gV, bU, yOffset, uvOffset;
        if (bt709)
        {
            if (fullRange) { yScale = 256; rV = 403; gU = -48; gV = -120; bU = 475; yOffset = 0; uvOffset = 128; }
            else { yScale = 298; rV = 459; gU = -55; gV = -136; bU = 541; yOffset = 16; uvOffset = 128; }
        }
        else
        {
            if (fullRange) { yScale = 256; rV = 359; gU = -88; gV = -183; bU = 454; yOffset = 0; uvOffset = 128; }
            else { yScale = 298; rV = 409; gU = -100; gV = -208; bU = 516; yOffset = 16; uvOffset = 128; }
        }
        for (var y = 0; y < h; y++)
        {
            var yRow = y * w;
            var uvRow = (y >> 1) * w;
            var dstRow = yRow * 4;
            for (var x = 0; x < w; x++)
            {
                var uv = uvRow + (x & ~1);
                var c = yPlane[yRow + x] - yOffset;
                var d = uvPlane[uv] - uvOffset;
                var e = uvPlane[uv + 1] - uvOffset;
                var yy = yScale * c + 128;
                var r = (yy + rV * e) >> 8;
                var g = (yy + gU * d + gV * e) >> 8;
                var b = (yy + bU * d) >> 8;
                var i = dstRow + x * 4;
                dst[i] = (byte)(b < 0 ? 0 : (b > 255 ? 255 : b));
                dst[i + 1] = (byte)(g < 0 ? 0 : (g > 255 ? 255 : g));
                dst[i + 2] = (byte)(r < 0 ? 0 : (r > 255 ? 255 : r));
                dst[i + 3] = 255;
            }
        }
        return true;
    }
}
