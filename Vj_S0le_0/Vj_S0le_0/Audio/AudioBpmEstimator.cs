using System;
using System.Collections.Generic;

namespace Vj_S0le_0.Audio;

/// <summary>
/// Onsets por fluxo espectral e estimativa de BPM/fase de compasso.
/// Limiar = max(flux medio suavizado * 1.5, 0.001) com debounce de 150 ms; o
/// BPM sai da mediana dos ultimos 8 intervalos e a confianca da dispersao
/// relativa (MAD/mediana). A fase so e publicada com lock confiavel
/// (confianca >= 0.6, BPM > 0 e ultimo onset valido).
/// </summary>
public sealed class AudioBpmEstimator
{
    private readonly Queue<double> _intervals = new();
    private double _bpm;
    private double _bpmConfidence;
    private float _beatPhase;
    private double _lastOnsetMs = -1;

    public long OnsetCount { get; private set; }
    public double Bpm => _bpm;
    public float BpmConfidence => (float)_bpmConfidence;
    public float BeatPhase => _beatPhase;
    public double LastOnsetMs => _lastOnsetMs;

    public bool DetectOnset(float flux, float fluxAvg, double clockMs)
    {
        var threshold = MathF.Max(fluxAvg * 1.5f, 0.001f);
        if (!(flux > threshold && (_lastOnsetMs < 0 || clockMs - _lastOnsetMs > 150)))
            return false;
        if (_lastOnsetMs >= 0)
        {
            _intervals.Enqueue(clockMs - _lastOnsetMs);
            while (_intervals.Count > 8) _intervals.Dequeue();
            var sorted = _intervals.ToArray();
            Array.Sort(sorted);
            var median = sorted[sorted.Length / 2];
            if (median > 100 && median < 2000)
                _bpm = 60000.0 / median;

            // Confianca do lock: dispersao relativa dos intervalos
            // (desvio medio absoluto sobre a mediana). Com >= 4 onsets e
            // ritmo estavel a fase de compasso passa a valer; com
            // instrumento solto o valor cai e a fase fica desligada.
            if (sorted.Length >= 4)
            {
                double mad = 0;
                foreach (var v in sorted) mad += Math.Abs(v - median);
                mad /= sorted.Length;
                _bpmConfidence = Math.Clamp(1.0 - mad / median, 0.0, 1.0);
            }
            else _bpmConfidence = 0;
        }
        _lastOnsetMs = clockMs;
        OnsetCount++;
        return true;
    }

    /// <summary>
    /// Fase de compasso a partir do BPM estimado. So publica quando o lock e'
    /// confiavel (>= 4 onsets e dispersao baixa) — com instrumento solto o
    /// BPM oscila (100 -> 50 -> 88 -> 66 nos ensaios) e uma fase nesse cenario
    /// faria o visual pulsar fora do compasso. Sem lock -> fase 0.
    /// </summary>
    public void UpdateBeatPhase(double clockMs)
    {
        if (_bpmConfidence < 0.6 || _bpm <= 0 || _lastOnsetMs < 0)
        {
            _beatPhase = 0f;
            return;
        }
        var period = 60000.0 / _bpm;
        if (period <= 1) { _beatPhase = 0f; return; }
        var phase = ((clockMs - _lastOnsetMs) / period) % 1.0;
        if (phase < 0) phase += 1.0;
        _beatPhase = (float)Math.Clamp(phase, 0.0, 1.0);
    }
}
