using System;

namespace Vj_S0le_0.Audio;

/// <summary>
/// Pitch (Hz + confianca) por autocorrelacao normalizada da janela de
/// analise pos-AGC. Roda a cada 4 blocos (~800k MACs, ~5 ms a 48k/fft2048)
/// para nao competir com o FFT; abaixo de 0.30 de correlacao devolve 0.
/// </summary>
public sealed class AudioPitchEstimator
{
    private float _pitchHz;
    private float _pitchConf;
    private int _skip;

    public float PitchHz => _pitchHz;
    public float PitchConfidence => _pitchConf;

    public void MaybeUpdate(float[] analysis, int fftSize, int sampleRate)
    {
        if (++_skip < 4) return;
        _skip = 0;
        Estimate(analysis, fftSize, sampleRate);
    }

    private void Estimate(float[] analysis, int fftSize, int sampleRate)
    {
        const int win = 1024;
        var n = Math.Min(win, fftSize);
        var minLag = Math.Max(2, sampleRate / 1200);
        var maxLag = Math.Min(n / 2, sampleRate / 60);
        if (maxLag <= minLag) { _pitchHz = 0; _pitchConf = 0; return; }

        // Energia do sinal — se muito baixo, nao ha pitch confiavel.
        double energy = 0;
        for (var i = 0; i < n; i++) energy += analysis[i] * analysis[i];
        if (energy < 1e-3) { _pitchHz = 0; _pitchConf = 0; return; }

        var bestLag = 0; var bestCorr = 0.0;
        for (var lag = minLag; lag <= maxLag; lag++)
        {
            double corr = 0;
            for (var i = 0; i + lag < n; i++) corr += analysis[i] * analysis[i + lag];
            corr /= energy; // correlacao normalizada ~1.0 para sinal periodico
            if (corr > bestCorr) { bestCorr = corr; bestLag = lag; }
        }
        if (bestLag == 0 || bestCorr < 0.30) { _pitchHz = 0; _pitchConf = 0; return; }
        _pitchConf = (float)Math.Clamp((bestCorr - 0.30) / 0.70, 0.0, 1.0);
        _pitchHz = (float)(sampleRate / (double)bestLag);
    }
}
