using Vj_S0le_0.Audio;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Equalização de palco medida em 2026-12-20 com a guitarra no Studio 24c.
/// Os percentis abaixo vieram da sonda isolada (5157 blocos, 30 s) e devem
/// cair dentro das janelas de `audio-trio-reactive.fs` depois do trim.
/// </summary>
public class AudioReactiveCalibrationTests
{
    private static readonly (string Name, double P10, double P90, double Lo, double Hi)[] Cases =
    {
        ("LOW/symmetry",  0.5121, 1.7779, 0.110, 0.620),
        ("MID/speed",     0.2026, 1.2965, 0.100, 0.620),
        ("HIGH/scale",    0.0032, 0.0573, 0.025, 0.260),
    };

    [Fact]
    public void Measured_Bands_Stay_Inside_Shader_Windows_After_Trim()
    {
        Assert.Equal(3, AudioReactiveUniforms.CalibrationTrim.Length);

        for (var i = 0; i < Cases.Length; i++)
        {
            var (name, p10, p90, lo, hi) = Cases[i];
            var trim = AudioReactiveUniforms.CalibrationTrim[i];
            var u10 = Compute(i, (float)(p10 * trim));
            var u90 = Compute(i, (float)(p90 * trim));

            Assert.InRange(u10, (float)(lo - 0.01), (float)(hi + 0.01));
            Assert.InRange(u90, (float)(lo - 0.01), (float)(hi + 0.01));
            Assert.True(u10 <= u90, $"{name}: a curva deve ser monotônica");
        }
    }

    [Fact]
    public void Raw_Low_Band_No_Longer_Saturates_The_Boost()
    {
        // Antes do trim, p90=1,78 -> boost saturado em 1,0 (99% do tempo).
        var before = AudioReactiveUniforms.BoostLow(1.7779f);
        var after = AudioReactiveUniforms.BoostLow(1.7779f * AudioReactiveUniforms.CalibrationTrim[0]);

        Assert.Equal(1f, before, 4);
        Assert.InRange(after, 0.5f, 0.62f);
    }

    private static float Compute(int band, float value)
        => band switch
        {
            0 => AudioReactiveUniforms.Compute(value, 0f, 0f, 1f).symmetry,
            1 => AudioReactiveUniforms.Compute(0f, value, 0f, 1f).speed,
            _ => AudioReactiveUniforms.Compute(0f, 0f, value, 1f).scale,
        };
}
