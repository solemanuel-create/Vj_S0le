using System;

namespace Vj_S0le_0.Audio;

/// <summary>
/// Maps the audio analysis to the symbolic + transient shader uniforms the
/// renderer sets every frame. One small, deterministic helper used by both
/// the main shader pass and the generative pass — kept as a static so it can
/// be unit-tested without a GL context.
///
/// Mapping convention (kept stable across all shaders):
///   Low  band (20..250 Hz)   -> u_audio_symmetry  (bass-driven mirror/fold)
///   Mid  band (250..2000 Hz) -> u_audio_scale     (body/vocal-driven size)
///   High band (2..8 kHz)     -> u_audio_speed     (hi-hat/treble-driven rate)
///
/// Extended reactive contract (deep reactivity — domain warping + onset bursts):
///   Envelope          -> u_audio_amp    (global loudness drive)
///   OnsetPulse        -> u_audio_burst  (sharp transient explosion trigger)
///   SpectralCentroid  -> u_audio_hue    (brightness -> hue rotation)
///   LogBands[12]      -> u_audio_bands  (per-octave spectral detail)
///
/// When the audio module is absent the helper returns an idle floor so the
/// shader stays alive instead of freezing on zero. The floor is intentionally
/// low (0.15) so silence is still distinct from a quiet kick — the shader's
/// own idle logic (e.g. max(u_audio_level, 0.12) in plasma.fs) covers the
/// missing energy.
/// </summary>
public static class AudioReactiveUniforms
{
    /// <summary>Default value when no audio source is connected. Kept low so
    /// silence still reads as silence while the shader keeps ticking.</summary>
    public const float IdleFloor = 0.15f;

    /// <summary>Bands returned by <see cref="ComputeAll"/>: 12 log-spaced
    /// frequency bins from 30 Hz to 20 kHz.</summary>
    public const int LogBandCount = 12;

    /// <summary>
    /// Lightweight 3-uniform version (sym/scale/speed only). Kept for the
    /// few callers that don't need the extended contract; <see cref="ComputeAll"/>
    /// is the preferred entry point for the renderer.
    /// </summary>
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

    /// <summary>
    /// Full reactive contract: sym/scale/speed + burst/amp/hue + log bands.
    /// Returns zeros for every signal when any band/audio-source input is
    /// null (audio is off), so a shader can keep using the same code path.
    /// </summary>
    public static (float symmetry, float scale, float speed,
                   float burst, float amp, float hue,
                   float[] bands)
        ComputeAll(
            float? lowBand, float? midBand, float? highBand,
            float? envelope, float? onsetPulse, float? centroid,
            float[]? logBands, float reactivity)
    {
        var (sym, scale, speed) = Compute(lowBand, midBand, highBand, reactivity);

        var idleBands = new float[LogBandCount];
        if (lowBand == null || midBand == null || highBand == null ||
            envelope == null || onsetPulse == null || centroid == null)
        {
            return (sym, scale, speed, IdleFloor, IdleFloor, IdleFloor, idleBands);
        }

        var react = Math.Clamp(reactivity, 0f, 2f);

        // amp: envelope already smoothed; scale by reactivity to match the
        // other energy uniforms, but never go above 1.
        var amp = Math.Clamp(envelope.Value * react, 0f, 1f);

        // burst: onset pulse boosted by the current loudness so a kick on a
        // quiet pad triggers a smaller pulse than a kick in a full mix. The
        // 0.4 + 0.6*amp curve keeps the floor lively without dominating the
        // band's normal range.
        var burstRaw = onsetPulse.Value * (0.4f + 0.6f * amp);
        var burst = Math.Clamp(burstRaw, 0f, 1f);

        // hue: centroid is already 0..1 (AudioModule clamps it).
        var hue = Math.Clamp(centroid.Value, 0f, 1f);

        // bands: copy with reactivity, clamp per element. Always the full
        // 12-element array so the shader never needs a fallback branch.
        var bands = new float[LogBandCount];
        for (var i = 0; i < LogBandCount; i++)
        {
            if (logBands != null && i < logBands.Length)
                bands[i] = Math.Clamp(logBands[i] * react, 0f, 1f);
        }

        return (sym, scale, speed, burst, amp, hue, bands);
    }
}
