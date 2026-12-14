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
}
