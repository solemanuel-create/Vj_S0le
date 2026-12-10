using Vj_S0le_0.Tracking;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>Testes do núcleo de sinais de profundidade (Fase 17) — presença
/// absoluta (sujeito parado conta), centroide por proximidade, movimento por
/// delta de grade e quadrantes "mão".</summary>
public class DepthSignalCoreTests
{
    private const int W = 80, H = 60;
    private const int FW = 160, FH = 120;

    private static byte[] Frame(byte fill, byte block = 0)
    {
        var f = new byte[FW * FH * 4];
        for (int i = 0; i < FW * FH; i++)
        {
            f[i * 4 + 0] = fill; f[i * 4 + 1] = fill; f[i * 4 + 2] = fill; f[i * 4 + 3] = 255;
        }
        if (block > 0)
        {
            // quadrante superior direito
            for (int y = 0; y < FH / 2; y++)
                for (int x = FW / 2; x < FW; x++)
                {
                    int i = (y * FW + x) * 4;
                    f[i] = block; f[i + 1] = block; f[i + 2] = block;
                }
        }
        return f;
    }

    [Fact]
    public void EmptyFrame_ZeroSignals()
    {
        var core = new DepthSignalCore(W, H);
        var s = core.Update(Frame(0), FW, FH);
        Assert.Equal(0, s.Presence);
        Assert.Equal(0, s.Motion);
        Assert.Equal(0, s.ValidCells);
    }

    [Fact]
    public void FirstFrame_NoMotion_PrimedGrid()
    {
        var core = new DepthSignalCore(W, H);
        var s = core.Update(Frame(100, 220), FW, FH);
        Assert.Equal(0, s.Motion); // sem frame anterior não há diff
        Assert.True(s.Presence > 0.05f);
    }

    [Fact]
    public void StillSubject_PresencePersists_MotionDecays()
    {
        var core = new DepthSignalCore(W, H);
        core.Update(Frame(100), FW, FH);
        var a = core.Update(Frame(100, 220), FW, FH);
        var b = core.Update(Frame(100, 220), FW, FH); // sujeito PARADO
        var c = core.Update(Frame(100, 220), FW, FH);

        // presença absoluta: bloco continua contando mesmo sem diff
        Assert.True(b.Presence > 0.05f);
        Assert.True(c.Presence > 0.05f);
        // movimento do 3º frame idêntico ≈ 0
        Assert.True(c.Motion < 0.01f);
        // mas o frame da entrada do bloco teve movimento
        Assert.True(a.Motion > 0.001f);
    }

    [Fact]
    public void BrightBlockRight_PullsCentroidAndHandRight()
    {
        var core = new DepthSignalCore(W, H);
        core.Update(Frame(100), FW, FH);
        DepthSignals s = default;
        // centroide é suavizado (~5 frames): alimenta o bloco até convergir
        for (int i = 0; i < 12; i++) s = core.Update(Frame(100, 240), FW, FH);

        Assert.True(s.CenterX > 0.55f, $"cx={s.CenterX}");
        Assert.True(s.HandRightUp > s.HandLeftUp);
        Assert.True(s.HandRightUp > 0.3f, $"hR={s.HandRightUp}");
    }

    [Fact]
    public void SymmetricFrame_CentroidNearCenter()
    {
        var core = new DepthSignalCore(W, H);
        core.Update(Frame(0), FW, FH);
        var s = core.Update(Frame(150), FW, FH); // campo uniforme aceso
        Assert.InRange(s.CenterX, 0.4f, 0.6f);
        Assert.InRange(s.CenterY, 0.4f, 0.6f);
    }

    [Fact]
    public void InvalidFrame_ReturnsNeutral()
    {
        var core = new DepthSignalCore(W, H);
        var s = core.Update(new byte[10], FW, FH);
        Assert.Equal(0, s.ValidCells);
        Assert.Equal(0, s.Presence);
    }

    [Fact]
    public void Reset_ClearsMotionBaseline()
    {
        var core = new DepthSignalCore(W, H);
        core.Update(Frame(100), FW, FH);
        core.Update(Frame(100, 220), FW, FH);
        core.Reset();
        var s = core.Update(Frame(100, 220), FW, FH);
        Assert.Equal(0, s.Motion); // baseline zerado: sem diff no primeiro frame
        Assert.True(s.Presence > 0.05f);
    }
}
