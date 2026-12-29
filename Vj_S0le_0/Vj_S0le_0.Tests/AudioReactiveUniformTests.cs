using System;
using Vj_S0le_0.Audio;
using System.IO;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Regression tests for the audio -> shader reactive contract.
/// The renderer sets three symbolic uniforms on every shader pass and every
/// generative pass:
///   u_audio_symmetry  -> LowBand  (20..250 Hz)  with perceptual boost
///   u_audio_scale     -> HighBand (2..8 kHz)    with perceptual boost
///   u_audio_speed     -> MidBand  (250..2000 Hz) linear
///
/// Mapping v2 (2026-12-14): user-facing request was "Low/Sym and High/Scale
/// stronger, more marked" — so the Low and High bands go through a pow(0.6)
/// + 1.5x gain curve (clamped at 1) so a quiet guitar pluck already lights
/// up `u_audio_scale`. Mid → speed stays linear so vocals don't blow up the
/// rotation rate.
///
/// These tests pin the mapping so a refactor (e.g. someone renames a band,
/// forgets the idle floor, breaks reactivity scaling, or strips the boost)
/// cannot regress the visual contract without failing the build.
/// </summary>
public class AudioReactiveUniformTests
{
    [Fact]
    public void Idle_Floor_Is_Returned_When_Audio_Is_Null()
    {
        var (sym, scale, speed) = AudioReactiveUniforms.Compute(null, null, null, 1f);
        Assert.Equal(AudioReactiveUniforms.IdleFloor, sym);
        Assert.Equal(AudioReactiveUniforms.IdleFloor, scale);
        Assert.Equal(AudioReactiveUniforms.IdleFloor, speed);
    }

    [Fact]
    public void Idle_Floor_Is_Returned_When_Any_Band_Is_Null()
    {
        // Mixed nulls should still fall back to the floor — partial audio
        // sources are not a thing the renderer should special-case.
        var r1 = AudioReactiveUniforms.Compute(0.5f, null, 0.5f, 1f);
        Assert.Equal(AudioReactiveUniforms.IdleFloor, r1.symmetry);
        Assert.Equal(AudioReactiveUniforms.IdleFloor, r1.scale);
        Assert.Equal(AudioReactiveUniforms.IdleFloor, r1.speed);

        var r2 = AudioReactiveUniforms.Compute(null, 0.5f, null, 1f);
        Assert.Equal(AudioReactiveUniforms.IdleFloor, r2.symmetry);
        Assert.Equal(AudioReactiveUniforms.IdleFloor, r2.scale);
        Assert.Equal(AudioReactiveUniforms.IdleFloor, r2.speed);
    }

    [Fact]
    public void Mapping_Is_Low_Symmetry_High_Scale_Mid_Speed()
    {
        // Mapping v2 (2026-12-14): Low -> symmetry, High -> scale, Mid -> speed.
        // The mapping is the documented contract; tests pin it so a refactor
        // cannot silently swap bands.
        //
        // pow(0.6) * 1.5 curve (verified empirically by running the helper):
        //   0.15 -> 0.481    0.20 -> 0.571    0.30 -> 0.728
        //   0.40 -> 0.866    0.50 -> 0.990    0.80+ -> 1.0 (clamped)
        var (sym, scale, speed) = AudioReactiveUniforms.Compute(
            lowBand: 0.3f, midBand: 0.3f, highBand: 0.3f, reactivity: 1f);

        // Low boosted -> 0.728; High boosted -> 0.728; Mid linear -> 0.3.
        Assert.Equal(0.728f, sym, 3);
        Assert.Equal(0.728f, scale, 3);
        Assert.Equal(0.3f,   speed);

        // Pinning the asymmetry: now High drives scale, not Mid.
        var high = AudioReactiveUniforms.Compute(lowBand: 0.1f, midBand: 0.1f, highBand: 0.8f, reactivity: 1f);
        Assert.True(high.scale > high.speed, "High band should drive scale (boosted); Mid drives speed linearly.");
        Assert.Equal(1f, high.scale); // 0.8 boosted clamps to 1
    }

    [Fact]
    public void Low_Band_Goes_Through_Boost_For_Symmetry()
    {
        // pow(0.6) * 1.5 lift: low input becomes visible. Quiet kick at 0.2
        // would normally be a faint fold; with the boost it's ~0.571.
        var (sym, _, _) = AudioReactiveUniforms.Compute(0.2f, 0.2f, 0.2f, reactivity: 1f);
        Assert.Equal(0.571f, sym, 3);

        // Clamped at 1 when boosted past 1.
        var (sym2, _, _) = AudioReactiveUniforms.Compute(0.8f, 0.8f, 0.8f, reactivity: 1f);
        Assert.Equal(1f, sym2);
    }

    [Fact]
    public void High_Band_Goes_Through_Boost_For_Scale()
    {
        // Same curve as Low — symmetry of the design: guitar pluck at 0.4
        // already pushes scale to ~0.866.
        var (_, scale, _) = AudioReactiveUniforms.Compute(0.4f, 0.4f, 0.4f, reactivity: 1f);
        Assert.Equal(0.866f, scale, 3);

        var (_, scale2, _) = AudioReactiveUniforms.Compute(0.8f, 0.8f, 0.8f, reactivity: 1f);
        Assert.Equal(1f, scale2);
    }

    [Fact]
    public void Mid_Band_Is_Linear_For_Speed()
    {
        // Mid band does NOT get the perceptual boost — vocals/instruments
        // shouldn't blow up rotation rate. Linear with reactivity.
        var (_, _, speed) = AudioReactiveUniforms.Compute(0.5f, 0.5f, 0.5f, reactivity: 1f);
        Assert.Equal(0.5f, speed);   // 0.5 * 1 = 0.5 (no boost)

        var (_, _, speed2) = AudioReactiveUniforms.Compute(0.5f, 0.5f, 0.5f, reactivity: 2f);
        Assert.Equal(1f, speed2);    // clamped at 1
    }

    [Fact]
    public void Values_Are_Clamped_To_Unit_Range()
    {
        // Bands can exceed 1 in raw form (FFT magnitudes, summed log energy);
        // the renderer must clamp before sending to GLSL.
        var (sym, scale, speed) = AudioReactiveUniforms.Compute(
            lowBand: 5f, midBand: 5f, highBand: 5f, reactivity: 1f);
        Assert.InRange(sym, 0f, 1f);
        Assert.InRange(scale, 0f, 1f);
        Assert.InRange(speed, 0f, 1f);
    }

    [Fact]
    public void Reactivity_Scales_All_Three_Uniforms()
    {
        // Mid -> speed linear (no boost): expect straight doubling with react.
        var (_, _, sp0) = AudioReactiveUniforms.Compute(0.4f, 0.4f, 0.4f, reactivity: 0.0f);
        var (_, _, sp1) = AudioReactiveUniforms.Compute(0.4f, 0.4f, 0.4f, reactivity: 1.0f);
        var (_, _, sp2) = AudioReactiveUniforms.Compute(0.4f, 0.4f, 0.4f, reactivity: 2.0f);

        Assert.Equal(0f, sp0);
        Assert.Equal(0.4f, sp1);
        Assert.Equal(0.8f, sp2);

        // Low/High go through boost: 0.4 boosted -> 0.866, then × reactivity.
        // react=2 -> 0.866*2 = 1.73, clamped to 1.
        var (sym0, scale0, _) = AudioReactiveUniforms.Compute(0.4f, 0.4f, 0.4f, reactivity: 0.0f);
        var (sym1, scale1, _) = AudioReactiveUniforms.Compute(0.4f, 0.4f, 0.4f, reactivity: 1.0f);
        var (sym2, scale2, _) = AudioReactiveUniforms.Compute(0.4f, 0.4f, 0.4f, reactivity: 2.0f);

        Assert.Equal(0f, sym0);
        Assert.Equal(0.866f, sym1, 3);
        Assert.Equal(1f, sym2);    // clamped

        Assert.Equal(0f, scale0);
        Assert.Equal(0.866f, scale1, 3);
        Assert.Equal(1f, scale2);  // clamped
    }

    [Fact]
    public void Negative_Reactivity_Is_Clamped_To_Zero()
    {
        // The setters in AudioModule clamp the user-facing reactivity to 0..2
        // before it reaches the helper, but a defensive clamp here protects
        // any new caller.
        var (s, sc, sp) = AudioReactiveUniforms.Compute(0.5f, 0.5f, 0.5f, reactivity: -3f);
        Assert.Equal(0f, s);
        Assert.Equal(0f, sc);
        Assert.Equal(0f, sp);
    }

    [Fact]
    public void Idle_Floor_Is_Stably_Low()
    {
        // Pinning the floor value guards against a future "make it 0.3 for
        // more life" tweak silently turning a silence scene into motion.
        Assert.Equal(0.15f, AudioReactiveUniforms.IdleFloor);
    }

    [Fact]
    public void BoostLow_Is_Pure_Helper()
    {
        // Curve pin: pow(0.6)*1.5 — independent of reactivity so callers can
        // preview the boost without the full Compute pipeline.
        Assert.Equal(0f, AudioReactiveUniforms.BoostLow(0f));
        Assert.Equal(0f, AudioReactiveUniforms.BoostLow(-1f)); // clamped input
        Assert.Equal(1f, AudioReactiveUniforms.BoostLow(1f));
        Assert.Equal(1f, AudioReactiveUniforms.BoostLow(5f));  // clamped output
        Assert.Equal(0.481f, AudioReactiveUniforms.BoostLow(0.15f), 3); // idle floor lifted
    }

    [Fact]
    public void BoostHigh_Matches_BoostLow_Curve()
    {
        // Symmetry of design: BoostHigh is intentionally identical to BoostLow
        // so a future tweak has to be applied to both or the contract drifts.
        Assert.Equal(AudioReactiveUniforms.BoostLow(0.3f),
                     AudioReactiveUniforms.BoostHigh(0.3f));
        Assert.Equal(AudioReactiveUniforms.BoostLow(0.7f),
                     AudioReactiveUniforms.BoostHigh(0.7f));
    }

    // ---- Extended contract (burst / amp / hue / log bands) -----------------

    [Fact]
    public void ComputeAll_Returns_Idle_Floor_When_Audio_Is_Null()
    {
        var r = AudioReactiveUniforms.ComputeAll(
            lowBand: null, midBand: null, highBand: null,
            envelope: null, onsetPulse: null, centroid: null,
            logBands: null, reactivity: 1f);

        Assert.Equal(AudioReactiveUniforms.IdleFloor, r.burst);
        Assert.Equal(AudioReactiveUniforms.IdleFloor, r.amp);
        Assert.Equal(AudioReactiveUniforms.IdleFloor, r.hue);
        Assert.Equal(AudioReactiveUniforms.LogBandCount, r.bands.Length);
        foreach (var b in r.bands) Assert.Equal(0f, b);
    }

    [Fact]
    public void ComputeAll_Burst_Scales_With_Onset_And_Amp()
    {
        // Burst = onset * (0.4 + 0.6*amp) at react=1.
        // 1) quiet: onset=1, amp=0 -> burst = 0.4
        var quiet = AudioReactiveUniforms.ComputeAll(
            0.5f, 0.5f, 0.5f, envelope: 0f, onsetPulse: 1f, centroid: 0.5f,
            logBands: null, reactivity: 1f);
        Assert.Equal(0.4f, quiet.burst, 3);
        // 2) loud: onset=1, amp=1 -> burst = 1.0 (clamped)
        var loud = AudioReactiveUniforms.ComputeAll(
            0.5f, 0.5f, 0.5f, envelope: 1f, onsetPulse: 1f, centroid: 0.5f,
            logBands: null, reactivity: 1f);
        Assert.Equal(1f, loud.burst);
        // 3) onset=0 -> burst=0 regardless of amp
        var silent = AudioReactiveUniforms.ComputeAll(
            0.5f, 0.5f, 0.5f, envelope: 1f, onsetPulse: 0f, centroid: 0.5f,
            logBands: null, reactivity: 1f);
        Assert.Equal(0f, silent.burst);
    }

    [Fact]
    public void ComputeAll_Amp_Scales_With_Envelope_And_Reactivity()
    {
        var r1 = AudioReactiveUniforms.ComputeAll(
            0.5f, 0.5f, 0.5f, envelope: 0.5f, onsetPulse: 0.5f, centroid: 0.5f,
            logBands: null, reactivity: 1f);
        Assert.Equal(0.5f, r1.amp);

        var r2 = AudioReactiveUniforms.ComputeAll(
            0.5f, 0.5f, 0.5f, envelope: 0.8f, onsetPulse: 0.5f, centroid: 0.5f,
            logBands: null, reactivity: 2f);
        Assert.Equal(1f, r2.amp); // 0.8*2 = 1.6, clamped to 1
    }

    [Fact]
    public void ComputeAll_Hue_Passes_Centroid_Through()
    {
        var r = AudioReactiveUniforms.ComputeAll(
            0.5f, 0.5f, 0.5f, envelope: 0.5f, onsetPulse: 0.5f, centroid: 0.37f,
            logBands: null, reactivity: 1f);
        Assert.Equal(0.37f, r.hue);
    }

    [Fact]
    public void ComputeAll_LogBands_Clamped_Per_Element()
    {
        var bands = new float[AudioReactiveUniforms.LogBandCount];
        for (var i = 0; i < bands.Length; i++) bands[i] = 0.9f;
        // Push one band past 1 to verify clamping.
        bands[3] = 5f;

        var r = AudioReactiveUniforms.ComputeAll(
            0.5f, 0.5f, 0.5f, envelope: 0.5f, onsetPulse: 0.5f, centroid: 0.5f,
            logBands: bands, reactivity: 1f);

        Assert.Equal(AudioReactiveUniforms.LogBandCount, r.bands.Length);
        Assert.Equal(1f, r.bands[3]);     // clamped
        Assert.Equal(0.9f, r.bands[0]);   // unchanged
    }

    [Fact]
    public void ComputeAll_LogBands_Handle_Null_And_Short_Input()
    {
        // Null logBands -> all zeros.
        var r1 = AudioReactiveUniforms.ComputeAll(
            0.5f, 0.5f, 0.5f, envelope: 0.5f, onsetPulse: 0.5f, centroid: 0.5f,
            logBands: null, reactivity: 1f);
        Assert.All(r1.bands, b => Assert.Equal(0f, b));

        // Shorter array -> remaining elements are zero.
        var r2 = AudioReactiveUniforms.ComputeAll(
            0.5f, 0.5f, 0.5f, envelope: 0.5f, onsetPulse: 0.5f, centroid: 0.5f,
            logBands: new float[] { 0.1f, 0.2f }, reactivity: 1f);
        Assert.Equal(0.1f, r2.bands[0]);
        Assert.Equal(0.2f, r2.bands[1]);
        Assert.All(r2.bands.Skip(2), b => Assert.Equal(0f, b));
    }

    [Fact]
    public void ComputeAll_Uses_New_Mapping_With_Boost()
    {
        // Sanity: same input bands (0.5 each) -> sym/scale boosted, speed linear.
        var r = AudioReactiveUniforms.ComputeAll(
            lowBand: 0.5f, midBand: 0.5f, highBand: 0.5f,
            envelope: 0.5f, onsetPulse: 0.5f, centroid: 0.5f,
            logBands: null, reactivity: 1f);

        // 0.5 boosted -> 0.99; 0.5 linear -> 0.5.
        Assert.Equal(0.99f, r.symmetry, 2);
        Assert.Equal(0.99f, r.scale, 2);
        Assert.Equal(0.5f,  r.speed);
    }

    // ---------- Ganho visual por banda (2026-12-23) ----------

    [Fact]
    public void DbToGain_ZeroDb_Is_Unity()
        => Assert.Equal(1f, AudioReactiveUniforms.DbToGain(0f), 3);

    [Fact]
    public void DbToGain_Plus6Db_Roughly_Doubles()
        => Assert.Equal(2f, AudioReactiveUniforms.DbToGain(6f), 1);

    [Fact]
    public void DbToGain_Minus6Db_Roughly_Halves()
        => Assert.Equal(0.5f, AudioReactiveUniforms.DbToGain(-6f), 1);

    [Fact]
    public void DbToGain_Clamps_At_Bounds()
    {
        // +/-15 dB do slider nao pode gerar ganho infinito nem zero —
        // faixa util [0.1, 8] cobre com folga.
        Assert.True(AudioReactiveUniforms.DbToGain(-60f) >= 0.1f);
        Assert.True(AudioReactiveUniforms.DbToGain(60f) <= 8f);
        Assert.Equal(0.1f, AudioReactiveUniforms.DbToGain(-60f), 3);
        Assert.Equal(8f, AudioReactiveUniforms.DbToGain(60f), 3);
    }

    [Fact]
    public void AudioOutput_Chain_Has_No_EQ_Biquads()
    {
        // Regressao 2026-12-23: o EQ de 3 bandas do monitor coloria o audio
        // que o artista ja' tinha ecualizado na mesa — a saida deve ser
        // bit-transparent (so resample + volume).
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Vj_S0le_0.slnx")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        var cs = File.ReadAllText(Path.Combine(dir.FullName,
            "Vj_S0le_0", "Audio", "AudioOutputDevice.cs"));
        Assert.DoesNotContain("Biquad", cs);
        Assert.DoesNotContain("EqLowDb", cs);
        Assert.DoesNotContain("SetLowShelf", cs);
    }

    [Fact]
    public void AudioModule_Applies_BandGains_To_Visual_Bands()
    {
        // Os sliders LOW/MID/HI (Audio.Band*Db) precisam chegar ao _bands
        // que alimenta u_audio_* — o ganho e' aplicado no AudioModule.
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Vj_S0le_0.slnx")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        var cs = File.ReadAllText(Path.Combine(dir.FullName,
            "Vj_S0le_0", "Audio", "AudioModule.cs"));
        Assert.Contains("DbToGain((float)au.BandLowDb)", cs);
        Assert.Contains("DbToGain((float)au.BandMidDb)", cs);
        Assert.Contains("DbToGain((float)au.BandHighDb)", cs);
    }

    [Fact]
    public void FillSpectrum_Null_Inputs_Yield_Zeros()
    {
        var n = AudioReactiveUniforms.SpectrumBandCount;
        var spectrum = new float[n];
        var peaks = new float[n];
        Array.Fill(spectrum, 1f);
        Array.Fill(peaks, 1f);

        AudioReactiveUniforms.FillSpectrum(null, null, 1f, spectrum, peaks);

        Assert.All(spectrum, v => Assert.Equal(0f, v));
        Assert.All(peaks, v => Assert.Equal(0f, v));
    }

    [Fact]
    public void FillSpectrum_Scales_By_Reactivity_And_Clamps()
    {
        var n = AudioReactiveUniforms.SpectrumBandCount;
        Assert.Equal(32, n);
        var bands = new float[n];
        var hold = new float[n];
        Array.Fill(bands, 0.25f);
        Array.Fill(hold, 0.5f);
        var spectrum = new float[n];
        var peaks = new float[n];

        AudioReactiveUniforms.FillSpectrum(bands, hold, 1.5f, spectrum, peaks);
        Assert.Equal(0.375f, spectrum[0], 4);
        Assert.Equal(0.75f, peaks[0], 4);

        // Reactivity 2 + loud input clamps to 1; peak never below the bar.
        bands[0] = 0.9f;
        hold[0] = 0.3f;
        AudioReactiveUniforms.FillSpectrum(bands, hold, 2f, spectrum, peaks);
        Assert.Equal(1f, spectrum[0]);
        Assert.Equal(1f, peaks[0]);

        // Negative reactivity clamps to zero.
        AudioReactiveUniforms.FillSpectrum(bands, hold, -1f, spectrum, peaks);
        Assert.Equal(0f, spectrum[0]);
        Assert.Equal(0f, peaks[0]);
    }

    [Fact]
    public void FillSpectrum_Short_Arrays_Leave_The_Tail_Zero()
    {
        var n = AudioReactiveUniforms.SpectrumBandCount;
        var spectrum = new float[n];
        var peaks = new float[n];
        Array.Fill(spectrum, 9f);
        Array.Fill(peaks, 9f);

        AudioReactiveUniforms.FillSpectrum(new[] { 0.5f }, new[] { 0.6f }, 1f, spectrum, peaks);

        Assert.Equal(0.5f, spectrum[0]);
        Assert.Equal(0.6f, peaks[0]);
        for (var i = 1; i < n; i++)
        {
            Assert.Equal(0f, spectrum[i]);
            Assert.Equal(0f, peaks[i]);
        }
    }
}
