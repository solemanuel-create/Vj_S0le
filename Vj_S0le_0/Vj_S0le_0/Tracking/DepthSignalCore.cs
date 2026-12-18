using System;

namespace Vj_S0le_0.Tracking;

/// <summary>Resultado do último <see cref="DepthSignalCore.Update"/> —
/// sinais normalizados 0..1 prontos para ApplySmoothed.</summary>
public struct DepthSignals
{
    /// <summary>Fração de células com retorno (presença absoluta — gente
    /// parada continua contando, diferente do diff do webcam_motion).</summary>
    public float Presence;
    /// <summary>Delta médio da grade de proximidade frame-a-frame.</summary>
    public float Motion;
    /// <summary>Centroide ponderado por proximidade, 0..1.</summary>
    public float CenterX;
    /// <summary>Centroide ponderado por proximidade, 0..1.</summary>
    public float CenterY;
    /// <summary>Energia do quadrante superior esquerdo (aprox. "mão").</summary>
    public float HandLeftUp;
    /// <summary>Energia do quadrante superior direito (aprox. "mão").</summary>
    public float HandRightUp;
    /// <summary>Células com retorno válido no frame.</summary>
    public int ValidCells;
    public long Tick;
}

/// <summary>Número de zonas do barramento de sinais (Fase 21).</summary>
public static class SignalZones
{
    public const int Count = 6;
}

/// <summary>
/// Fase 17 - Profundidade: núcleo puro de sinais sobre frames kinect:*.
///
/// O bridge já entrega cada modo como BGRA; no modo rawdepth a luma É a
/// proximidade codificada (perto=claro, 400–4000mm -> 0–255), e nos demais
/// modos (depth heat, player, infrared, color) a luma funciona como proxy de
/// energia/ocupação. Em vez do diff-contra-fundo do BlobTrackerCore, aqui os
/// sinais são ABSOLUTOS: presença = cobertura de retorno, centroide =
/// ponderado por proximidade, movimento = delta da grade. Isso detecta a
/// pessoa mesmo parada — semântica correta para instalação por profundidade.
/// </summary>
public sealed class DepthSignalCore
{
    /// <summary>Luma mínima para contar como retorno válido (rawdepth: ~3850mm+).</summary>
    public int ValidFloor { get; set; } = 12;
    /// <summary>Ganho do delta de movimento (mesma ordem do diff-grid).</summary>
    public float MotionGain { get; set; } = 6f;

    private readonly int _w;
    private readonly int _h;
    private readonly int _count;
    private readonly byte[] _near;
    private readonly byte[] _prevNear;
    private bool _primed;
    private float _smoothCx = 0.5f;
    private float _smoothCy = 0.5f;
    private bool _centerPrimed;
    private long _tick;

    /// <summary>Fração de ocupação por zona 3×2 do barramento (Fase 21) —
    /// buffer reutilizado, preenchido a cada <see cref="Update"/>:
    /// clamp(células válidas da zona / células da zona × 3).</summary>
    public readonly float[] ZoneLevel = new float[SignalZones.Count];

    public int Width => _w;
    public int Height => _h;
    public long Revision => _tick;
    public bool HasFrame => _primed;

    /// <summary>Copies proximity into GL texture order, with the bottom row first.</summary>
    public bool CopyProximityBottomUp(byte[] destination)
    {
        if (!_primed || destination == null || destination.Length < _count) return false;
        for (var y = 0; y < _h; y++)
            Array.Copy(_near, y * _w, destination, (_h - 1 - y) * _w, _w);
        return true;
    }

    public DepthSignalCore(int width = 80, int height = 60)
    {
        _w = Math.Max(8, width);
        _h = Math.Max(8, height);
        _count = _w * _h;
        _near = new byte[_count];
        _prevNear = new byte[_count];
    }

    /// <summary>
    /// Amostra o frame BGRA num centroide de célula (_w×_h) e deriva os
    /// sinais. No primeiro frame só popula movimento=0 (sem diff anterior).
    /// </summary>
    public DepthSignals Update(byte[] bgra, int width, int height)
    {
        var s = new DepthSignals();
        _tick++;
        s.Tick = _tick;
        if (bgra == null || bgra.Length < (long)width * height * 4 || width <= 0 || height <= 0)
            return s;

        var floor = Math.Clamp(ValidFloor, 1, 255);
        var cellW = Math.Max(1, width / _w);
        var cellH = Math.Max(1, height / _h);
        int valid = 0;
        long sumW = 0, sumX = 0, sumY = 0;
        long handLSum = 0, handRSum = 0;
        int handCount = 0;
        var midY = _h / 2;
        var midX = _w / 2;
        Span<int> zoneValid = stackalloc int[SignalZones.Count];
        Span<int> zoneCells = stackalloc int[SignalZones.Count];

        for (var gy = 0; gy < _h; gy++)
        {
            var py = Math.Min(height - 1, gy * cellH + cellH / 2);
            var row = py * width * 4;
            var grow = gy * _w;
            var top = gy < midY;
            for (var gx = 0; gx < _w; gx++)
            {
                var px = Math.Min(width - 1, gx * cellW + cellW / 2);
                var i = row + px * 4;
                var luma = (bgra[i] + bgra[i + 1] + bgra[i + 2]) / 3;
                _near[grow + gx] = (byte)luma;
                var zc = Math.Min(gx * 3 / _w, 2);
                var zr = Math.Min(gy * 2 / _h, 1);
                var zi = zr * 3 + zc;
                zoneCells[zi]++;
                if (luma <= floor) continue;

                valid++;
                zoneValid[zi]++;
                sumW += luma;
                sumX += (long)luma * gx;
                sumY += (long)luma * gy;
                if (top)
                {
                    if (gx < midX) handLSum += luma; else handRSum += luma;
                }
            }
        }
        // células de cada quadrante superior (mãos): (W/2)*(H/2)
        handCount = (_w / 2) * (_h / 2);

        s.ValidCells = valid;
        s.Presence = Math.Clamp(valid / (float)_count, 0f, 1f);

        float ncx = 0.5f, ncy = 0.5f;
        if (sumW > 0)
        {
            ncx = Math.Clamp((float)sumX / sumW / Math.Max(1, _w - 1), 0f, 1f);
            ncy = Math.Clamp((float)sumY / sumW / Math.Max(1, _h - 1), 0f, 1f);
        }
        if (!_centerPrimed) { _smoothCx = ncx; _smoothCy = ncy; _centerPrimed = true; }
        else
        {
            _smoothCx += (ncx - _smoothCx) * 0.2f;
            _smoothCy += (ncy - _smoothCy) * 0.2f;
        }
        s.CenterX = _smoothCx;
        s.CenterY = _smoothCy;

        // "mãos" = luminância média do quadrante superior E/D (mesma
        // aproximação do webcam_motion, mas absoluta: objeto perto e parado
        // continua contando — não depende de diff).
        s.HandLeftUp = Math.Clamp(handLSum / (float)Math.Max(1, handCount) / 200f, 0f, 1f);
        s.HandRightUp = Math.Clamp(handRSum / (float)Math.Max(1, handCount) / 200f, 0f, 1f);

        // Nível por zona 3×2 para o barramento de sinais (Fase 21): mesma
        // escala do Ctrl-v-0 — zona cheia = 1, fração×3 com clamp.
        for (var zi = 0; zi < SignalZones.Count; zi++)
            ZoneLevel[zi] = zoneCells[zi] > 0
                ? Math.Clamp(zoneValid[zi] / (float)zoneCells[zi] * 3f, 0f, 1f)
                : 0f;

        if (_primed)
        {
            long d = 0;
            for (var i = 0; i < _count; i++)
                d += Math.Abs(_near[i] - _prevNear[i]);
            s.Motion = Math.Clamp(d / (float)_count / 255f * Math.Clamp(MotionGain, 0f, 20f), 0f, 1f);
        }
        Array.Copy(_near, _prevNear, _count);
        _primed = true;
        return s;
    }

    /// <summary>Reaprende o frame anterior (troca de fonte/cena).</summary>
    public void Reset()
    {
        _primed = false;
        _tick++;
        _centerPrimed = false;
        _smoothCx = _smoothCy = 0.5f;
        Array.Clear(_prevNear, 0, _prevNear.Length);
    }
}
