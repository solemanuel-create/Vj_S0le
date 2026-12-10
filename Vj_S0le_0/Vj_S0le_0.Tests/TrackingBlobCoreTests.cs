using Vj_S0le_0.Tracking;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>Testes do núcleo puro de blob tracking (Fase 14.2) — fundo
/// aprendido, componentes conexos, IDs estáveis e absorção de parado.</summary>
public class TrackingBlobCoreTests
{
    private const int W = 80, H = 60;

    private static byte[] Frame(int value) => Enumerable.Repeat((byte)value, W * H).ToArray();

    private static void PaintRect(byte[] f, int x0, int y0, int x1, int y1, byte v)
    {
        for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
                f[y * W + x] = v;
    }

    [Fact]
    public void FirstFrame_OnlyLearnsBackground()
    {
        var core = new BlobTrackerCore(W, H);
        var f = core.Update(Frame(30));
        Assert.Equal(0, f.ChangedPixels);
        Assert.Equal(0, f.BlobCount);
    }

    [Fact]
    public void BrightBlock_ProducesSingleBlobAtRightSide()
    {
        var core = new BlobTrackerCore(W, H);
        core.Update(Frame(30));
        var f2 = Frame(30);
        PaintRect(f2, 50, 10, 70, 30, (byte)220); // 20x20 px no quadrante sup. direito
        var f = core.Update(f2);

        Assert.True(f.ChangedPixels > 0);
        Assert.Equal(1, f.BlobCount);
        Assert.True(f.Blobs[0].X > 0.6f, $"blob X={f.Blobs[0].X} esperado >0.6");
        Assert.True(f.Blobs[0].Y > 0.1f && f.Blobs[0].Y < 0.6f);
        Assert.True(f.Blobs[0].Area >= 300);
        Assert.True(f.UpperRightSum > f.UpperLeftSum);
    }

    [Fact]
    public void TwoBlocks_ProduceTwoBlobs_SortedByEnergy()
    {
        var core = new BlobTrackerCore(W, H);
        core.Update(Frame(30));
        var f2 = Frame(30);
        PaintRect(f2, 5, 5, 20, 20, (byte)200);   // esq, menor
        PaintRect(f2, 55, 35, 75, 55, (byte)240); // dir, maior
        var f = core.Update(f2);
        Assert.Equal(2, f.BlobCount);
        Assert.True(f.Blobs[0].Energy >= f.Blobs[1].Energy);
    }

    [Fact]
    public void TinyChange_BelowMinArea_NoBlob_ButCountsAsChanged()
    {
        var core = new BlobTrackerCore(W, H);
        core.Update(Frame(30));
        var f2 = Frame(30);
        PaintRect(f2, 40, 40, 42, 42, (byte)220); // 2x2 = 4 px < MinArea 6
        var f = core.Update(f2);
        Assert.True(f.ChangedPixels > 0);
        Assert.Equal(0, f.BlobCount);
    }

    [Fact]
    public void StableBlob_KeepsId_AcrossFrames_NewBlob_GetsNewId()
    {
        var core = new BlobTrackerCore(W, H);
        core.Update(Frame(30));
        var a = Frame(30);
        PaintRect(a, 10, 10, 30, 30, (byte)200);
        var f1 = core.Update(a);
        Assert.Equal(1, f1.BlobCount);
        int id1 = f1.Blobs[0].Id;

        // mesmo blob, um pouco deslocado (dentro de MaxAssocDist)
        var b = Frame(30);
        PaintRect(b, 14, 12, 34, 32, (byte)200);
        var f2 = core.Update(b);
        Assert.Equal(1, f2.BlobCount);
        Assert.Equal(id1, f2.Blobs[0].Id);

        // blob extra aparece -> id novo
        var c = Frame(30);
        PaintRect(c, 14, 12, 34, 32, (byte)200);
        PaintRect(c, 55, 5, 70, 20, (byte)220);
        var f3 = core.Update(c);
        Assert.Equal(2, f3.BlobCount);
        Assert.Contains(f3.Blobs, bl => bl.Id == id1);
        Assert.Contains(f3.Blobs, bl => bl.Id != id1);
    }

    [Fact]
    public void StationaryObject_IsEventuallyAbsorbed_ByBackground()
    {
        var core = new BlobTrackerCore(W, H) { ChangedDriftRate = 0.05f };
        core.Update(Frame(30));
        var moved = Frame(30);
        PaintRect(moved, 30, 20, 50, 40, (byte)200);
        var f = core.Update(moved);
        Assert.Equal(1, f.BlobCount);

        // objeto parado: o fundo absorve devagar até o diff cair abaixo do threshold
        int frames = 0;
        while (frames < 500 && core.Update(moved).BlobCount > 0) frames++;
        Assert.True(frames < 500, "objeto parado nunca foi absorvido pelo fundo");
    }

    [Fact]
    public void Reset_ForcesBackgroundRelearn()
    {
        var core = new BlobTrackerCore(W, H);
        core.Update(Frame(30));
        var changed = Frame(200);
        core.Update(changed); // cena nova ainda não aprendida -> tudo difere
        core.Reset();
        var f = core.Update(changed); // primeiro frame após reset = só aprende
        Assert.Equal(0, f.ChangedPixels);
    }
}
