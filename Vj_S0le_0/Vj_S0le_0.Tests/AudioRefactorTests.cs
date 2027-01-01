using System;
using Xunit;
using Vj_S0le_0.Audio;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Regressoes do split do AudioModule (2027-01-01): FFT, BPM/onsets e pitch
/// passam a ser classes proprias — estes testes fixam o comportamento que
/// antes vivia dentro da analise do modulo.
/// </summary>
public class AudioRefactorTests
{
    private static float[] Sine(float hz, int rate, int n, float amp = 0.5f)
    {
        var b = new float[n];
        for (var i = 0; i < n; i++) b[i] = amp * MathF.Sin(2f * MathF.PI * hz * i / rate);
        return b;
    }

    [Fact]
    public void Fft_Ensure_ClampsAndRebuildsOnSizeChange()
    {
        var fft = new AudioFft();
        fft.Ensure(4096);
        Assert.Equal(4096, fft.Size);
        Assert.Equal(2048, fft.Spectrum.Length);
        fft.Ensure(100);      // < MinSize
        Assert.Equal(512, fft.Size);
        fft.Ensure(99999);    // > MaxSize
        Assert.Equal(8192, fft.Size);
        fft.Ensure(3000);     // nao potencia de 2 -> 2048
        Assert.Equal(2048, fft.Size);
    }

    [Fact]
    public void Fft_Analyze_FindsToneBinAndCentroid()
    {
        var fft = new AudioFft();
        fft.Ensure(2048);
        const int rate = 48000;
        var block = Sine(440f, rate, 2048);
        for (var i = 0; i < 2048; i++) { fft.Analysis[i] = block[i]; }
        fft.Analyze(rate, out var rms, out var peak, out var centroid, out var flux);

        Assert.InRange(rms, 0.30f, 0.40f); // 0.5/sqrt(2) ~= 0.3535
        Assert.InRange(peak, 0.45f, 0.55f);
        var maxBin = 0;
        for (var k = 1; k < fft.Spectrum.Length; k++)
            if (fft.Spectrum[k] > fft.Spectrum[maxBin]) maxBin = k;
        var hz = maxBin * (double)rate / 2048;
        Assert.InRange(hz, 420, 460);
        // Energia concentrada em 440 Hz -> centroide normalizado baixo.
        Assert.InRange(centroid, 0.0f, 0.2f);
        Assert.InRange(flux, 0.0f, 0.2f); // primeiro frame: prevMag zerado
    }

    [Fact]
    public void Fft_Analyze_IsIdempotentOnSteadyTone()
    {
        var fft = new AudioFft();
        fft.Ensure(2048);
        const int rate = 48000;
        var block = Sine(1000f, rate, 2048);
        for (var i = 0; i < 2048; i++) fft.Analysis[i] = block[i];
        fft.Analyze(rate, out _, out _, out var c1, out _);
        fft.Analyze(rate, out _, out _, out var c2, out var flux2);
        Assert.Equal(c1, c2);
        Assert.True(flux2 < 1e-4f); // sem variacao espectral -> flux ~0
    }

    [Fact]
    public void BpmEstimate_FromPeriodicOnsets_LocksAndPhases()
    {
        var bpm = new AudioBpmEstimator();
        Assert.False(bpm.DetectOnset(0.0005f, 0.001f, 0)); // abaixo do limiar
        Assert.True(bpm.DetectOnset(1.0f, 0.01f, 0));
        Assert.False(bpm.DetectOnset(1.0f, 0.01f, 50)); // debounce 150ms
        Assert.Equal(1, bpm.OnsetCount);

        // 6 onsets a cada 500 ms -> 120 BPM, lock confiavel.
        for (var i = 1; i <= 5; i++) Assert.True(bpm.DetectOnset(1.0f, 0.01f, i * 500.0));
        Assert.Equal(6, bpm.OnsetCount);
        Assert.InRange(bpm.Bpm, 119.0, 121.0);
        Assert.True(bpm.BpmConfidence > 0.95f);
        Assert.Equal(2500.0, bpm.LastOnsetMs);

        bpm.UpdateBeatPhase(2750.0); // meio periodo depois do onset -> fase 0.5
        Assert.InRange(bpm.BeatPhase, 0.49f, 0.51f);
        bpm.UpdateBeatPhase(2500.0);
        Assert.InRange(bpm.BeatPhase, 0.0f, 0.001f);
    }

    [Fact]
    public void BpmEstimate_WithoutLock_PhaseStaysZero()
    {
        var bpm = new AudioBpmEstimator();
        bpm.DetectOnset(1.0f, 0.01f, 1000);
        bpm.UpdateBeatPhase(1200);
        Assert.Equal(0f, bpm.BeatPhase);
        Assert.Equal(0.0, bpm.Bpm);
        Assert.Equal(0f, bpm.BpmConfidence);
    }

    [Fact]
    public void PitchEstimator_DetectsToneAndSkipsFirstThreeBlocks()
    {
        var pitch = new AudioPitchEstimator();
        const int rate = 48000;
        var win = Sine(440f, rate, 2048);
        pitch.MaybeUpdate(win, 2048, rate); // skip 1
        pitch.MaybeUpdate(win, 2048, rate); // skip 2
        pitch.MaybeUpdate(win, 2048, rate); // skip 3
        Assert.Equal(0f, pitch.PitchHz);
        pitch.MaybeUpdate(win, 2048, rate); // 4o bloco -> estima
        Assert.InRange(pitch.PitchHz, 430f, 450f);
        Assert.True(pitch.PitchConfidence > 0.0f);
    }

    [Fact]
    public void PitchEstimator_Silence_YieldsZero()
    {
        var pitch = new AudioPitchEstimator();
        var silent = new float[2048];
        for (var i = 0; i < 4; i++) pitch.MaybeUpdate(silent, 2048, 48000);
        Assert.Equal(0f, pitch.PitchHz);
        Assert.Equal(0f, pitch.PitchConfidence);
    }
}
