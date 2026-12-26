using System;

namespace Vj_S0le_0.Media;

/// <summary>
/// Synthesizes the KFB1-style 16-byte point records consumed by the GPU
/// point-cloud renderer, from a plain BGRA frame. Used by 2D sources
/// (webcam:*, ndi://*) that have no depth channel: luminance becomes the
/// depth axis, so bright subjects (a face under "user facing" framing)
/// come forward and dark backgrounds sink into the haze — the same
/// "photo in relief" look depth cameras produce, without new hardware.
///
/// Wire format matches KinectMediaSource: u32 count + count records of
/// (f32 x,y,z meters + u8 r,g,b,a). Grid is fixed at 320x240 so the
/// renderer's wire/mesh adjacency (PcGridW/PcGridH) works unchanged.
/// </summary>
internal static class PointCloudSynth
{
    public const int GridW = 320;
    public const int GridH = 240;
    public const int RecordSize = 16;
    public const int HeaderSize = 4;
    public const int PointCount = GridW * GridH;
    public const int BufferSize = HeaderSize + PointCount * RecordSize;

    // Camera-space extents chosen so a 16:9 frame fills the layer quad
    // through the renderer's Kinect pinhole (tan hfov 0.548 / vfov 0.397):
    // at mean depth ~2.2 m, x/z ~ 0.5 keeps scene coords near +/-0.9.
    private const float HalfX = 1.05f;
    private const float HalfY = 0.60f;
    // Depth-from-luma range inside the renderer's PcNearM..PcFarM window.
    private const float ZNear = 0.85f;
    private const float ZFar = 4.40f;

    /// <summary>
    /// Fills <paramref name="dst"/> (>= BufferSize) with one full-grid point
    /// cloud. dst[0..3] = count LE, then records. Safe to call on the
    /// capture thread: reads only the supplied BGRA snapshot.
    /// </summary>
    public static void Fill(byte[] dst, byte[] bgra, int srcW, int srcH)
    {
        if (dst == null || dst.Length < BufferSize) return;
        if (bgra == null || srcW <= 0 || srcH <= 0) return;

        dst[0] = (byte)(PointCount & 0xFF);
        dst[1] = (byte)((PointCount >> 8) & 0xFF);
        dst[2] = (byte)((PointCount >> 16) & 0xFF);
        dst[3] = (byte)((PointCount >> 24) & 0xFF);

        // Cell-center sampling: each grid cell reads one source pixel.
        // sx/sy are fixed-point-free float steps computed once.
        float stepX = (float)srcW / GridW;
        float stepY = (float)srcH / GridH;
        int o = HeaderSize;
        for (int gy = 0; gy < GridH; gy++)
        {
            int sy = Math.Min(srcH - 1, (int)((gy + 0.5f) * stepY));
            int row = sy * srcW * 4;
            float py = (0.5f - (gy + 0.5f) / GridH) * 2f * HalfY;
            for (int gx = 0; gx < GridW; gx++)
            {
                int sx = Math.Min(srcW - 1, (int)((gx + 0.5f) * stepX));
                int p = row + sx * 4;
                byte b = bgra[p], g = bgra[p + 1], r = bgra[p + 2];

                // Rec.601 luma, gamma-lifted so shadows still separate
                // from pure black (dark backgrounds stay far but visible).
                float lum = (0.299f * r + 0.587f * g + 0.114f * b) / 255f;
                lum = MathF.Pow(Math.Min(lum, 1f), 0.75f);
                float z = ZFar - lum * (ZFar - ZNear);
                float px = ((gx + 0.5f) / GridW - 0.5f) * 2f * HalfX;

                // f32 x,y,z little-endian + rgba (alpha opaque: the sprite
                // shape owns coverage, same rule as the Kinect path).
                WriteF32(dst, o, px);
                WriteF32(dst, o + 4, py);
                WriteF32(dst, o + 8, z);
                dst[o + 12] = r;
                dst[o + 13] = g;
                dst[o + 14] = b;
                dst[o + 15] = 255;
                o += RecordSize;
            }
        }
    }

    private static void WriteF32(byte[] dst, int o, float v)
    {
        // BitConverter-free: avoids per-point alloc; IEEE754 LE on all
        // supported targets (x86/x64/ARM are LE).
        int bits = BitConverter.SingleToInt32Bits(v);
        dst[o] = (byte)bits;
        dst[o + 1] = (byte)(bits >> 8);
        dst[o + 2] = (byte)(bits >> 16);
        dst[o + 3] = (byte)(bits >> 24);
    }
}
