using System;

namespace Vj_S0le_0.Audio;

/// <summary>
/// Maps the three audio bands to the symbolic shader uniforms the renderer
/// sets every frame: symmetry (Low), scale (Mid), speed (High). One small,
/// deterministic helper used by both the main shader pass and the generative
/// pass — kept as a static so it can be unit-tested without a GL context.
///
/// Mapping convention (kept stable across all shaders):
///   Low  band (20..250 Hz)   -> u_audio_symmetry  (bass-driven mirror/fold)
///   Mid  band (250..2000 Hz) -> u_audio_scale     (body/vocal-driven size)
///   High band (2..8 kHz)     -> u_audio_speed     (hi-hat/treble-driven rate)
///
/// When the audio module is absent or bands are zero the helper returns an
/// idle floor so the shader stays alive instead of freezing on zero. The
/// floor is intentionally low (0.15) so silence is still distinct from a
/// quiet kick — the shader's existing idle logic (e.g. max(u_audio_level,
/// 0.12) in plasma.fs) covers the missing energy.
/// </summary>
public static class AudioReactiveUniforms
{
    /// <summary>Default value when no audio source is connected. Kept low so
    /// silence still reads as silence while the shader keeps ticking.</summary>
    public const float IdleFloor = 0.15f;

    /// <summary>
    /// Computes the three uniform values for one frame.
    /// </summary>
    /// <param name="lowBand">AudioModule.LowBand, or null if audio is off.</param>
    /// <param name="midBand">AudioModule.MidBand, or null if audio is off.</param>
    /// <param name="highBand">AudioModule.HighBand, or null if audio is off.</param>
    /// <param name="reactivity">AudioModule.ReactivityScale (0..2).</param>
    public static (float symmetry, float scale, float speed) Compute(
        float? lowBand, float? midBand, float? highBand, float reactivity)
    {
        var r = Math.Clamp(reactivity, 0f, 2f);
        if (lowBand == null || midBand == null || highBand == null)
            return (IdleFloor, IdleFloor, IdleFloor);
        return (
            Math.Clamp(lowBand.Value  * r, 0f, 1f),
            Math.Clamp(midBand.Value  * r, 0f, 1f),
            Math.Clamp(highBand.Value * r, 0f, 1f));
    }
}
