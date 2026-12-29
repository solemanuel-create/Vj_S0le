using System;

namespace Vj_S0le_0.Audio;

/// <summary>
/// Maps the audio analysis to the symbolic + transient shader uniforms the
/// renderer sets every frame. One small, deterministic helper used by both
/// the main shader pass and the generative pass — kept as a static so it can
/// be unit-tested without a GL context.
///
/// Mapping convention (kept stable across all shaders, v2 — `[IA-minimax]` 2026-12-14):
///   Low  band (20..250 Hz)   -> u_audio_symmetry  (bass-driven mirror/fold — STRONG)
///   High band (2..8 kHz)     -> u_audio_scale     (treble-driven density/size — MARKED)
///   Mid  band (250..2000 Hz) -> u_audio_speed     (body/vocal-driven rate)
///
/// The Low and High ends of the spectrum get a perceptual boost (pow 0.6 + 1.5x
/// gain, clamped) so the visual coupling is "marcado" even on quiet input —
/// guitar plucks light up `u_audio_scale`, bass notes light up `u_audio_symmetry`.
///
/// Extended reactive contract (deep reactivity — domain warping + onset bursts):
///   Envelope          -> u_audio_amp    (global loudness drive)
///   OnsetPulse        -> u_audio_burst  (sharp transient explosion trigger)
///   SpectralCentroid  -> u_audio_hue    (brightness -> hue rotation)
///   LogBands[12]      -> u_audio_bands  (per-octave spectral detail)
///   SpectrumBands[32] -> u_audio_spectrum (fine ~1/3 octave RTA bands)
///   SpectrumPeaks[32] -> u_audio_peaks    (per-band peak hold)
///
/// When the audio module is absent the helper returns an idle floor so the
/// shader stays alive instead of freezing on zero. The floor is intentionally
/// low (0.15) so silence is still distinct from a quiet kick — the shader's
/// own idle logic (e.g. max(u_audio_level, 0.12) in plasma.fs) covers the
/// missing energy.
/// </summary>
public static class AudioReactiveUniforms
{
    /// <summary>Fine log-spaced spectrum (RTA style, ~1/3 octave, 30 Hz..20 kHz)
    /// used by audio-spectrum.fs: 32 bands, ratio (20000/30)^(1/32) ~ 1.225.</summary>
    public const int SpectrumBandCount = 32;

    /// <summary>Default value when no audio source is connected. Kept low so
    /// silence still reads as silence while the shader keeps ticking.</summary>
    public const float IdleFloor = 0.15f;

    /// <summary>Bands returned by <see cref="ComputeAll"/>: 12 log-spaced
    /// frequency bins from 30 Hz to 20 kHz.</summary>
    public const int LogBandCount = 12;

    /// <summary>
    /// Ajuste de palco medido em 2026-12-20 com a guitarra no Studio 24c
    /// (gain=3, FFT 2048): LOW 0,12x, MID 0,48x, HIGH 0,45x. Aplicado pelo
    /// AudioModule às bandas antes do gate/auto-range e do Compute. A soma da
    /// energia dos bins da banda LOW passava de 1 (p90=1,78), saturando o
    /// boost em 1,0 e apagando a dinâmica do `u_audio_symmetry`. Estes trims
    /// centralizam p10..p90 nas janelas calibradas de `audio-trio-reactive.fs`
    /// sem alterar as curvas de boost nem o contrato dos uniforms.
    /// </summary>
    public static readonly float[] CalibrationTrim = { 0.12f, 0.48f, 0.45f };

    /// <summary>Perceptual boost on the Low band so bass notes have visible
    /// impact on `u_audio_symmetry` even on quiet input (guitar body, kick
    /// in sparse mixes). pow(0.6) lifts small values, ×1.5 pushes the result
    /// into the visible range, clamped at 1. Final formula:
    /// <c>boost(x) = clamp(pow(x, 0.6) * 1.5, 0, 1)</c>.</summary>
    public static float BoostLow(float x)
        => Math.Clamp(MathF.Pow(Math.Clamp(x, 0f, 1f), 0.6f) * 1.5f, 0f, 1f);

    /// <summary>Perceptual boost on the High band so plucks/cymbals have
    /// visible impact on `u_audio_scale` (was MID in the previous mapping).
    /// Same curve shape as <see cref="BoostLow"/>; symmetry of the design.</summary>
    public static float BoostHigh(float x)
        => Math.Clamp(MathF.Pow(Math.Clamp(x, 0f, 1f), 0.6f) * 1.5f, 0f, 1f);

    /// <summary>Ganho visual por banda em dB -> multiplicador linear.
    /// Sliders da UI vao de -15..+15 dB; clamp em [0.1, 8] evita ganho
    /// infinito/zero e mantem a resposta dos shaders util em qualquer
    /// posicao. 0 dB = unity (default dos projetos).</summary>
    public static float DbToGain(float db)
        => Math.Clamp(MathF.Pow(10f, db / 20f), 0.1f, 8f);

    /// <summary>
    /// Lightweight 3-uniform version (sym/scale/speed only). Kept for the
    /// few callers that don't need the extended contract; <see cref="ComputeAll"/>
    /// is the preferred entry point for the renderer.
    ///
    /// Mapping v2 (2026-12-14): Low → sym, High → scale (was MID), Mid → speed.
    /// Low and High pass through <see cref="BoostLow"/>/<see cref="BoostHigh"/>
    /// so the visual coupling on guitar (bass body + pluck attack) reads as
    /// "marcado" (perceptual boost: pow 0.6 + 1.5x gain). Mid → speed stays
    /// linear so vocals/instruments don't blow up the rotation rate.
    /// </summary>
    public static (float symmetry, float scale, float speed) Compute(
        float? lowBand, float? midBand, float? highBand, float reactivity)
    {
        var r = Math.Clamp(reactivity, 0f, 2f);
        if (lowBand == null || midBand == null || highBand == null)
            return (IdleFloor, IdleFloor, IdleFloor);

        // Apply reactivity as a multiplier AFTER the perceptual boost so the
        // global reactivity slider still scales the result consistently.
        return (
            Math.Clamp(BoostLow(lowBand.Value)  * r, 0f, 1f),
            Math.Clamp(BoostHigh(highBand.Value) * r, 0f, 1f),
            Math.Clamp(midBand.Value            * r, 0f, 1f));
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

    /// <summary>
    /// Fine spectrum + peak-hold arrays for the renderer: writes into the
    /// caller's buffers (no per-frame allocation on the render hot path).
    /// Null inputs yield zeros; values are clamped to 0..1 after reactivity.
    /// </summary>
    public static void FillSpectrum(float[]? spectrumBands, float[]? peakBands, float reactivity,
        float[] spectrumTarget, float[] peakTarget)
    {
        var react = Math.Clamp(reactivity, 0f, 2f);
        for (var i = 0; i < SpectrumBandCount; i++)
        {
            if (i >= spectrumTarget.Length || i >= peakTarget.Length) break;
            var s = spectrumBands != null && i < spectrumBands.Length
                ? Math.Clamp(spectrumBands[i] * react, 0f, 1f) : 0f;
            var p = peakBands != null && i < peakBands.Length
                ? Math.Clamp(peakBands[i] * react, 0f, 1f) : 0f;
            spectrumTarget[i] = s;
            peakTarget[i] = Math.Max(p, s);
        }
    }
}
