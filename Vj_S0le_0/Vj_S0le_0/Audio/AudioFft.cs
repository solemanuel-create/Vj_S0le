using System;

namespace Vj_S0le_0.Audio;

/// <summary>
/// Motor FFT radix-2 do AudioModule: janela Hann, tabelas de bit-reverse e
/// twiddles reconstruidas so quando o tamanho muda, janela deslizante de
/// analise (Size amostras) e espectro de magnitude normalizado com fluxo
/// espectral (soma das diferencas positivas vs. o espectro anterior).
/// </summary>
public sealed class AudioFft
{
    public const int MinSize = 512;
    public const int MaxSize = 8192;

    private int _builtSize = -1;
    private float[] _window = Array.Empty<float>();
    private float[] _windowed = Array.Empty<float>();
    private float[] _re = Array.Empty<float>();
    private float[] _im = Array.Empty<float>();
    private int[] _bitRev = Array.Empty<int>();
    private float[] _cos = Array.Empty<float>();
    private float[] _sin = Array.Empty<float>();
    private float[] _analysis = Array.Empty<float>();
    private float[] _prevMag = Array.Empty<float>();
    private float[] _spectrum = Array.Empty<float>();

    public int Size { get; private set; } = 2048;

    /// <summary>Ultimas Size amostras (pos-AGC) para FFT/pitch.</summary>
    public float[] Analysis => _analysis;

    /// <summary>Espectro de magnitude normalizado (Size/2 bins, 0..1).</summary>
    public float[] Spectrum => _spectrum;

    public void Ensure(int requested)
    {
        Size = requested < MinSize ? MinSize : requested > MaxSize ? MaxSize : requested;
        if ((Size & (Size - 1)) != 0)
            Size = 2048;
        if (_builtSize == Size) return;

        _builtSize = Size;
        _window = new float[Size];
        for (var i = 0; i < Size; i++)
            _window[i] = 0.5f - 0.5f * MathF.Cos(2f * MathF.PI * i / (Size - 1));
        _windowed = new float[Size];
        _re = new float[Size];
        _im = new float[Size];
        _bitRev = new int[Size];
        _cos = new float[Size / 2];
        _sin = new float[Size / 2];
        for (var i = 0; i < Size / 2; i++)
        {
            _cos[i] = MathF.Cos(-2f * MathF.PI * i / Size);
            _sin[i] = MathF.Sin(-2f * MathF.PI * i / Size);
        }
        var bits = (int)Math.Log2(Size);
        for (var i = 0; i < Size; i++)
        {
            var r = 0;
            for (var b = 0; b < bits; b++)
                if ((i & (1 << b)) != 0) r |= 1 << (bits - 1 - b);
            _bitRev[i] = r;
        }
        _analysis = new float[Size];
        _spectrum = new float[Size / 2];
        _prevMag = new float[Size / 2];
    }

    public void Append(float[] block, int count)
    {
        if (count >= Size)
        {
            Array.Copy(block, count - Size, _analysis, 0, Size);
            return;
        }
        Array.Copy(_analysis, count, _analysis, 0, Size - count);
        Array.Copy(block, 0, _analysis, Size - count, count);
    }

    public void Analyze(int sampleRate, out float rms, out float peak, out float centroid, out float flux)
    {
        var n = Size;
        var sumSq = 0f;
        var peakLocal = 0f;
        for (var i = 0; i < n; i++)
        {
            var s = _analysis[i];
            sumSq += s * s;
            var a = MathF.Abs(s);
            if (a > peakLocal) peakLocal = a;
            _windowed[i] = s * _window[i];
        }
        rms = MathF.Sqrt(sumSq / n);
        peak = peakLocal;

        for (var i = 0; i < n; i++)
        {
            var j = _bitRev[i];
            _re[i] = _windowed[j];
            _im[i] = 0;
        }

        for (var size = 2; size <= n; size <<= 1)
        {
            var half = size >> 1;
            var step = n / size;
            for (var start = 0; start < n; start += size)
            {
                for (var k = 0; k < half; k++)
                {
                    var tw = k * step;
                    var c = _cos[tw];
                    var s = _sin[tw];
                    var a = start + k;
                    var b = a + half;
                    var tr = _re[b] * c - _im[b] * s;
                    var ti = _re[b] * s + _im[b] * c;
                    _re[b] = _re[a] - tr;
                    _im[b] = _im[a] - ti;
                    _re[a] += tr;
                    _im[a] += ti;
                }
            }
        }

        const float norm = 4f;
        double centroidNum = 0, centroidDen = 0;
        var binHz = (double)sampleRate / n;
        var nyquist = sampleRate * 0.5;
        for (var k = 0; k < n / 2; k++)
        {
            var mag = norm * MathF.Sqrt(_re[k] * _re[k] + _im[k] * _im[k]) / n;
            var m = Math.Clamp(mag, 0f, 1f);
            _spectrum[k] = m;
            centroidNum += k * binHz * m;
            centroidDen += m;
        }
        centroid = centroidDen > 1e-5
            ? (float)Math.Clamp(centroidNum / centroidDen / nyquist, 0.0, 1.0)
            : 0f;

        flux = 0f;
        for (var k = 0; k < _spectrum.Length; k++)
        {
            var diff = _spectrum[k] - _prevMag[k];
            if (diff > 0) flux += diff;
            _prevMag[k] = _spectrum[k];
        }
        flux /= _spectrum.Length;
    }

    public float BandLevel(double lowHz, double highHz, int sampleRate)
    {
        var binHz = (double)sampleRate / Size;
        var first = Math.Max(1, (int)(lowHz / binHz));
        var last = Math.Min(_spectrum.Length - 1, (int)(highHz / binHz));
        if (last < first) return 0;
        var sum = 0f;
        for (var k = first; k <= last; k++) sum += _spectrum[k] * _spectrum[k];
        return MathF.Sqrt(sum);
    }
}
