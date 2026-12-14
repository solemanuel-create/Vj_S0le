using System;
using Vj_S0le_0.Audio;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Regression tests for the audio -> shader reactive contract.
/// The renderer sets three symbolic uniforms on every shader pass and every
/// generative pass:
///   u_audio_symmetry  -> LowBand  (20..250 Hz)
///   u_audio_scale     -> MidBand  (250..2000 Hz)
///   u_audio_speed     -> HighBand (2..8 kHz)
///
/// These tests pin the mapping so a refactor (e.g. someone renames a band,
/// forgets the idle floor, or breaks reactivity scaling) cannot regress the
/// visual contract without failing the build.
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
    public void Mapping_Is_Low_Symmetry_Mid_Scale_High_Speed()
    {
        // Low -> symmetry, Mid -> scale, High -> speed. The mapping is the
        // documented contract; tests pin it so a refactor cannot silently swap
        // bands.
        var (sym, scale, speed) = AudioReactiveUniforms.Compute(
            lowBand: 0.8f, midBand: 0.5f, highBand: 0.3f, reactivity: 1f);

        // Direct mapping, react = 1.
        Assert.Equal(0.8f, sym);
        Assert.Equal(0.5f, scale);
        Assert.Equal(0.3f, speed);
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
        var (s1, sc1, sp1) = AudioReactiveUniforms.Compute(0.4f, 0.4f, 0.4f, reactivity: 1.0f);
        var (s2, sc2, sp2) = AudioReactiveUniforms.Compute(0.4f, 0.4f, 0.4f, reactivity: 2.0f);
        var (s0, sc0, sp0) = AudioReactiveUniforms.Compute(0.4f, 0.4f, 0.4f, reactivity: 0.0f);

        // react = 2 doubles the values (or clamps to 1).
        Assert.Equal(0.4f, s1);
        Assert.Equal(0.8f, s2);
        Assert.Equal(0f, s0);

        Assert.Equal(0.4f, sc1);
        Assert.Equal(0.8f, sc2);
        Assert.Equal(0f, sc0);

        Assert.Equal(0.4f, sp1);
        Assert.Equal(0.8f, sp2);
        Assert.Equal(0f, sp0);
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
}
