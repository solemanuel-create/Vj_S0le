using System;
using Vj_S0le_0.Lighting;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Regressao da separacao LOW/MID/HI da iluminacao: a banda antiga somava
/// energia bruta, entao MID (250-2000 Hz, ~7x mais larga que LOW) dominava
/// e os LEDs "distorciam" — tudo reagia junto. O analyzer usa densidade
/// (energia media por bin) para comparar bandas de larguras diferentes.
/// </summary>
public class LightingBandAnalyzerTests
{
    private const int Fft = 2048;
    private const int Rate = 48000;
    private static readonly double BinHz = (double)Rate / Fft;

    private static float[] SpectrumWithPeak(double hz, float amp = 0.8f)
    {
        var spec = new float[Fft / 2];
        var bin = (int)Math.Round(hz / BinHz);
        if (bin >= 0 && bin < spec.Length) spec[bin] = amp;
        return spec;
    }

    [Fact]
    public void Low_Peak_Only_Lights_Low_Band()
    {
        var dst = new float[3];
        LightingBandAnalyzer.Compute(SpectrumWithPeak(100), Rate, Fft, dst);
        Assert.True(dst[0] > 0.5f, $"LOW deveria reagir, veio {dst[0]}");
        Assert.True(dst[1] < 0.05f && dst[2] < 0.05f,
            $"MID/HI nao podem vazar do pico de 100 Hz: {dst[1]}/{dst[2]}");
    }

    [Fact]
    public void Mid_Peak_Only_Lights_Mid_Band()
    {
        var dst = new float[3];
        LightingBandAnalyzer.Compute(SpectrumWithPeak(1000), Rate, Fft, dst);
        Assert.True(dst[1] > 0.5f, $"MID deveria reagir, veio {dst[1]}");
        Assert.True(dst[0] < 0.05f && dst[2] < 0.05f,
            $"LOW/HI nao podem vazar do pico de 1 kHz: {dst[0]}/{dst[2]}");
    }

    [Fact]
    public void High_Peak_Only_Lights_High_Band()
    {
        var dst = new float[3];
        LightingBandAnalyzer.Compute(SpectrumWithPeak(4000), Rate, Fft, dst);
        Assert.True(dst[2] > 0.5f, $"HI deveria reagir, veio {dst[2]}");
        Assert.True(dst[0] < 0.05f && dst[1] < 0.05f,
            $"LOW/MID nao podem vazar do pico de 4 kHz: {dst[0]}/{dst[1]}");
    }

    [Fact]
    public void Wide_Band_Does_Not_Dominate_By_Bin_Count()
    {
        // Ruido branco fraco em toda a faixa: cada banda deve dar valor
        // proximo (densidade), nao MID explodindo por ter mais bins.
        var spec = new float[Fft / 2];
        var rnd = new Random(42);
        for (var i = 0; i < spec.Length; i++) spec[i] = (float)rnd.NextDouble() * 0.2f;
        var dst = new float[3];
        LightingBandAnalyzer.Compute(spec, Rate, Fft, dst);
        var max = Math.Max(dst[0], Math.Max(dst[1], dst[2]));
        var min = Math.Min(dst[0], Math.Min(dst[1], dst[2]));
        Assert.True(max - min < max * 0.6,
            $"bandas desbalanceadas demais com ruido uniforme: {dst[0]}/{dst[1]}/{dst[2]}");
    }

    [Fact]
    public void Empty_Or_Invalid_Returns_Zeros()
    {
        var dst = new float[3] { 9, 9, 9 };
        LightingBandAnalyzer.Compute(ReadOnlySpan<float>.Empty, Rate, Fft, dst);
        Assert.All(dst, v => Assert.Equal(0f, v));
        LightingBandAnalyzer.Compute(SpectrumWithPeak(100), 0, Fft, dst);
        Assert.All(dst, v => Assert.Equal(0f, v));
    }
}
