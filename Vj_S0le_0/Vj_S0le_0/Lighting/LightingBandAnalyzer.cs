using System;

namespace Vj_S0le_0.Lighting;

/// <summary>
/// Analise de bandas LOW/MID/HI exclusiva da iluminacao — nao altera
/// AudioModule (que alimenta os shaders). Calcula a partir do
/// <c>AudioModule.Spectrum</c> (mag 0..1 por bin) uma "densidade" por
/// banda: sqrt(media dos quadrados) — energia por Hz, entao uma banda
/// larga nao domina so por ter mais bins. Referencia: medicao de banda
/// em consoles de luz usa nivel por banda normalizado, nao soma bruta
/// (soma bruta favorece a banda mais larga — MID 250-2000 Hz).
/// </summary>
public static class LightingBandAnalyzer
{
    /// <summary>Faixas em Hz: LOW grave, MID medios, HI agudos.</summary>
    private static readonly (double Lo, double Hi)[] Ranges =
    {
        (20.0, 250.0),
        (250.0, 2000.0),
        (2000.0, 8000.0)
    };

    /// <summary>Preenche dst[0..2] com a densidade de cada banda (0..1).</summary>
    public static void Compute(ReadOnlySpan<float> spectrum, double sampleRate,
        int fftSize, Span<float> dst)
    {
        for (var b = 0; b < dst.Length && b < Ranges.Length; b++)
        {
            dst[b] = BandDensity(spectrum, sampleRate, fftSize, Ranges[b].Lo, Ranges[b].Hi);
        }
        for (var b = Ranges.Length; b < dst.Length; b++) dst[b] = 0f;
    }

    private static float BandDensity(ReadOnlySpan<float> spectrum,
        double sampleRate, int fftSize, double lowHz, double highHz)
    {
        if (spectrum.Length == 0 || sampleRate <= 0 || fftSize <= 0) return 0f;
        var binHz = sampleRate / fftSize;
        var first = Math.Max(1, (int)(lowHz / binHz));
        var last = Math.Min(spectrum.Length - 1, (int)(highHz / binHz));
        if (last < first) return 0f;
        double sum = 0;
        var peak = 0f;
        for (var k = first; k <= last; k++)
        {
            var m = spectrum[k];
            sum += m * m;
            if (m > peak) peak = m;
        }
        // max(RMS, pico^2): a densidade (RMS por bin) impede a banda larga
        // de dominar em programa broadband; o pico^2 preserva a resposta
        // de tons/transientes — um agudo puro a 4 kHz nao pode render 5x
        // menos que o mesmo tom a 100 Hz so por a banda HI ser mais larga.
        var rms = (float)Math.Sqrt(sum / (last - first + 1));
        return Math.Max(rms, peak * peak);
    }
}
