using System;
using Xunit;
using Vj_S0le_0.Media;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Regressoes do split do WebcamMediaSource (2027-01-01): pool rotativo de
/// buffers (BGRA e planos NV12) e ciclo de vida basico da fonte sem abrir
/// dispositivo de captura.
/// </summary>
public class WebcamRefactorTests
{
    [Fact]
    public void BufferPool_RentBgra_RotatesFourSlots_AndReusesMemory()
    {
        var pool = new WebcamBufferPool();
        var b0 = pool.RentBgra(4, 2);
        var b1 = pool.RentBgra(4, 2);
        var b2 = pool.RentBgra(4, 2);
        var b3 = pool.RentBgra(4, 2);
        var b4 = pool.RentBgra(4, 2);
        Assert.Equal(32, b0.Length);
        Assert.NotSame(b0, b1);
        Assert.NotSame(b1, b2);
        Assert.NotSame(b2, b3);
        Assert.NotSame(b3, b0);
        Assert.NotSame(b2, b3);
        // Depois de 4 publishes o slot 0 volta, com a mesma memoria (sem alloc).
        Assert.Same(b0, b4);
    }

    [Fact]
    public void BufferPool_RentBgra_Realigns_OnResolutionChange()
    {
        var pool = new WebcamBufferPool();
        var small = pool.RentBgra(4, 2);
        var big = pool.RentBgra(16, 8);
        Assert.NotSame(small, big);
        Assert.Equal(16 * 8 * 4, big.Length);
        var big2 = pool.RentBgra(16, 8);
        var big3 = pool.RentBgra(16, 8);
        var big4 = pool.RentBgra(16, 8);
        Assert.NotSame(big, big2);
        Assert.NotSame(big2, big3);
        Assert.NotSame(big3, big4);
        Assert.Same(big, pool.RentBgra(16, 8)); // slot 0 volta apos 4 rents
    }

    [Fact]
    public void BufferPool_RentNv12Planes_RotatesPairs_WithExpectedSizes()
    {
        var pool = new WebcamBufferPool();
        pool.RentNv12Planes(8, 4, out var y0, out var uv0);
        pool.RentNv12Planes(8, 4, out var y1, out var uv1);
        Assert.Equal(32, y0.Length);
        Assert.Equal(16, uv0.Length);
        Assert.NotSame(y0, y1);
        Assert.NotSame(uv0, uv1);
        // 3 rents depois volta ao par 0.
        pool.RentNv12Planes(8, 4, out _, out _);
        pool.RentNv12Planes(8, 4, out _, out _);
        pool.RentNv12Planes(8, 4, out var y4, out var uv4);
        Assert.Same(y0, y4);
        Assert.Same(uv0, uv4);
    }

    [Fact]
    public void BufferPool_RentNv12Planes_Realigns_OnResolutionChange()
    {
        var pool = new WebcamBufferPool();
        pool.RentNv12Planes(4, 2, out var ySmall, out var uvSmall);
        pool.RentNv12Planes(10, 6, out var yBig, out var uvBig);
        Assert.Equal(60, yBig.Length);
        Assert.Equal(30, uvBig.Length);
        Assert.NotSame(ySmall, yBig);
        Assert.NotSame(uvSmall, uvBig);
    }

    [Fact]
    public void Converter_Nv12Planes_RejectsShortBuffers()
    {
        var ok = YuvToBgraConverter.TryNv12PlanesToBgra(new byte[3], new byte[2], 2, 2, new byte[16], false, false);
        Assert.False(ok);
        var ok2 = YuvToBgraConverter.TryNv12PlanesToBgra(new byte[4], new byte[2], 2, 2, new byte[3], false, false);
        Assert.False(ok2);
    }

    [Fact]
    public void Webcam_Unopened_Lifecycle_IsSafe_And_Resets_On_Close()
    {
        var src = new WebcamMediaSource("cam", "webcam:HD User Facing", new NullLogger());
        Assert.Equal(MediaSourceState.Unloaded, src.State);
        Assert.Equal(0, src.Width);
        Assert.Equal(0, src.Height);
        Assert.False(src.HasFrame);
        Assert.False(src.IsNv12);
        Assert.False(src.IsPointCloud);
        Assert.Null(src.ConsumeFrame());
        Assert.False(src.TryConsumeNv12(out var y, out var uv));
        Assert.Empty(y);
        Assert.Empty(uv);

        // Close/Dispose sem Open nao pode lancar e e idempotente.
        src.Close();
        src.Close();
        src.Dispose();
        Assert.Equal(MediaSourceState.Unloaded, src.State);
        Assert.Equal(0, src.Width);
    }

    [Fact]
    public void Webcam_PointCloudSuffix_Is_Parsed_And_Stripped()
    {
        var pc = new WebcamMediaSource("cam", "webcam:HD User Facing:pointcloud", new NullLogger());
        Assert.True(pc.IsPointCloud);
        Assert.False(pc.TryGetPointCloudFrame(out var buf, out var count));
        Assert.Null(buf);
        Assert.Equal(0, count);
        pc.Close();
    }
}
