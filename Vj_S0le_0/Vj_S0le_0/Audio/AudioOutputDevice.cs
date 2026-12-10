using System;
using System.Collections.Generic;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using Vj_S0le_0.Core;

namespace Vj_S0le_0.Audio;

/// <summary>
/// Saida de audio monitorada: toca o PCM do LocalAudioPlayer em qualquer
/// endpoint WASAPI do Windows (Studio 24c, HDMI, speakers — qualquer interface
/// com driver nativo). NAudio WasapiPlayer em shared mode faz o resample para
/// a taxa nativa do dispositivo; nos entregamos float mono 48 kHz.
///
/// Cadeia por amostra: resample linear -> volume -> EQ 3 bandas (biquads RBJ:
/// low-shelf 200 Hz, peaking 1 kHz, high-shelf 4 kHz) -> BufferedWaveProvider.
/// O provider e' thread-safe; Write roda na thread de UI (Feed), leitura no
/// thread WASAPI. Buffer com DiscardOnBufferOverflow: se a UI travar, o audio
/// segue por alguns segundos e descarta o excesso em vez de acumular latencia.
/// </summary>
public sealed class AudioOutputDevice : IDisposable
{
    private const int Rate = 48000;

    public sealed record Endpoint(string Id, string Name);

    private readonly ILogger? _logger;
    private readonly object _gate = new();

    private WasapiPlayer? _player;
    private BufferedWaveProvider? _buffer;
    private MMDevice? _device;
    private string _deviceId = "";
    private float _volume = 0.8f;
    private readonly Biquad _low = new();
    private readonly Biquad _mid = new();
    private readonly Biquad _high = new();
    private bool _eqDirty = true;
    private float _eqLowDb, _eqMidDb, _eqHiDb;

    // Resampler linear stateful (chunks do Feed sao contiguos por faixa).
    private float _rsPrev;
    private double _rsPos;
    private int _rsSrcRate;

    private readonly float[] _work = new float[8192];
    private readonly byte[] _bytes = new byte[8192 * 2];

    public AudioOutputDevice(ILogger? logger = null) => _logger = logger;

    public string DeviceId { get => _deviceId; private set => _deviceId = value; }
    public float Volume { get => _volume; set => _volume = Math.Clamp(value, 0f, 1.25f); }
    public bool IsPlaying => _player?.PlaybackState == PlaybackState.Playing;

    public float EqLowDb { get => _eqLowDb; set { _eqLowDb = value; _eqDirty = true; } }
    public float EqMidDb { get => _eqMidDb; set { _eqMidDb = value; _eqDirty = true; } }
    public float EqHiDb  { get => _eqHiDb;  set { _eqHiDb  = value; _eqDirty = true; } }

    /// <summary>Enderecos de render ativos (DataFlow.Render, DeviceState.Active).</summary>
    public static List<Endpoint> EnumerateDevices()
    {
        var list = new List<Endpoint>();
        try
        {
            using var en = new MMDeviceEnumerator();
            foreach (var d in en.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
                list.Add(new Endpoint(d.ID, d.FriendlyName));
        }
        catch { }
        return list;
    }

    /// <summary>Seleciona endpoint por ID (vazio = default do Windows).</summary>
    public void SetDevice(string id)
    {
        lock (_gate)
        {
            if (_deviceId == id) return;
            _deviceId = id;
            StopLocked();
        }
    }

    /// <summary>
    /// PCM mono float -1..1 em srcRate — chamado pelo LocalAudioPlayer.Feed
    /// uma vez por frame. No-op silencioso se nenhum device foi aberto ainda
    /// (start preguiçoso na primeira escrita ou SetDevice+EnsureStarted).
    /// </summary>
    public void Write(ReadOnlySpan<float> pcm, int srcRate)
    {
        if (pcm.Length == 0) return;
        EnsureStarted();
        var buf = _buffer;
        if (buf == null) return;
        if (_eqDirty) UpdateEqLocked();

        // Resample para 48 kHz (estado carregado entre chunks da mesma faixa).
        var n = ResampleInto(pcm, srcRate);
        var b = _bytes;
        var w = 0;
        for (var i = 0; i < n; i++)
        {
            var s = _low.Process(_work[i]);
            s = _mid.Process(s);
            s = _high.Process(s);
            s = Math.Clamp(s * _volume, -1f, 1f);
            var v = (int)(s * 32767f);
            b[w++] = (byte)(v & 0xFF);
            b[w++] = (byte)((v >> 8) & 0xFF);
        }
        buf.AddSamples(b, 0, w);
    }

    public void EnsureStarted()
    {
        lock (_gate)
        {
            if (_player != null) return;
            try
            {
                MMDevice? dev = null;
                if (_deviceId.Length > 0)
                {
                    using var en = new MMDeviceEnumerator();
                    foreach (var d in en.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
                        if (d.ID == _deviceId) { dev = d; break; }
                }
                _device = dev; // null => default endpoint
                var fmt = new WaveFormat(Rate, 16, 1);
                _buffer = new BufferedWaveProvider(fmt, TimeSpan.FromSeconds(3))
                {
                    DiscardOnBufferOverflow = true
                };
                var builder = new WasapiPlayerBuilder()
                    .WithEventSync()
                    .WithLatency(80);
                if (dev != null) builder = builder.WithDevice(dev);
                _player = builder.Build();
                _player.Init(_buffer);
                _player.Play();
                _logger?.Info($"[AudioOut] WASAPI playing device='{_device?.FriendlyName ?? "default"}' id='{_deviceId}'");
            }
            catch (Exception ex)
            {
                _logger?.Warn($"[AudioOut] open failed: {ex.Message}");
                _player = null;
                _buffer = null;
            }
        }
    }

    private void StopLocked()
    {
        try { _player?.Stop(); } catch { }
        try { _player?.Dispose(); } catch { }
        _player = null;
        _buffer = null;
    }

    private void UpdateEqLocked()
    {
        _eqDirty = false;
        _low.SetLowShelf(Rate, 200f, 0.707f, _eqLowDb);
        _mid.SetPeaking(Rate, 1000f, 1.0f, _eqMidDb);
        _high.SetHighShelf(Rate, 4000f, 0.707f, _eqHiDb);
    }

    private int ResampleInto(ReadOnlySpan<float> src, int srcRate)
    {
        if (srcRate <= 0 || srcRate == Rate)
        {
            _rsSrcRate = Rate;
            _rsPos = 0;
            _rsPrev = 0;
            var n = Math.Min(src.Length, _work.Length);
            src.Slice(0, n).CopyTo(_work);
            return n;
        }
        if (_rsSrcRate != srcRate) { _rsSrcRate = srcRate; _rsPos = 0; _rsPrev = src.Length > 0 ? src[0] : 0f; }
        var ratio = (double)srcRate / Rate;
        var outN = 0;
        while (_rsPos < src.Length - 1 && outN < _work.Length)
        {
            var i0 = (int)_rsPos;
            var frac = (float)(_rsPos - i0);
            _work[outN++] = src[i0] * (1f - frac) + src[i0 + 1] * frac;
            _rsPos += ratio;
        }
        _rsPrev = src.Length > 0 ? src[^1] : _rsPrev;
        return outN;
    }

    public void Dispose()
    {
        lock (_gate) StopLocked();
    }

    // ---------- RBJ audio EQ cookbook biquads ----------

    private sealed class Biquad
    {
        private float _b0 = 1, _b1, _b2, _a1, _a2;
        private float _x1, _x2, _y1, _y2;

        public void SetLowShelf(int fs, float f0, float q, float gainDb) => Set(fs, f0, q, gainDb, Shelf.Low);
        public void SetHighShelf(int fs, float f0, float q, float gainDb) => Set(fs, f0, q, gainDb, Shelf.High);
        public void SetPeaking(int fs, float f0, float q, float gainDb) => Set(fs, f0, q, gainDb, Shelf.Peak);

        private enum Shelf { Low, High, Peak }

        private void Set(int fs, float f0, float q, float gainDb, Shelf kind)
        {
            var a = (float)Math.Pow(10.0, gainDb / 40.0);
            var w0 = 2f * (float)Math.PI * f0 / fs;
            var cw = (float)Math.Cos(w0);
            var alpha = (float)Math.Sin(w0) / (2f * q);
            float b0, b1, b2, a0, a1, a2;
            if (kind == Shelf.Peak)
            {
                b0 = 1 + alpha * a; b1 = -2 * cw; b2 = 1 - alpha * a;
                a0 = 1 + alpha / a; a1 = -2 * cw; a2 = 1 - alpha / a;
            }
            else if (kind == Shelf.Low)
            {
                var sq = 2f * (float)Math.Sqrt(a) * alpha;
                b0 = a * ((a + 1) - (a - 1) * cw + sq);
                b1 = 2 * a * ((a - 1) - (a + 1) * cw);
                b2 = a * ((a + 1) - (a - 1) * cw - sq);
                a0 = (a + 1) + (a - 1) * cw + sq;
                a1 = -2 * ((a - 1) + (a + 1) * cw);
                a2 = (a + 1) + (a - 1) * cw - sq;
            }
            else
            {
                var sq = 2f * (float)Math.Sqrt(a) * alpha;
                b0 = a * ((a + 1) + (a - 1) * cw + sq);
                b1 = -2 * a * ((a - 1) + (a + 1) * cw);
                b2 = a * ((a + 1) + (a - 1) * cw - sq);
                a0 = (a + 1) - (a - 1) * cw + sq;
                a1 = 2 * ((a - 1) - (a + 1) * cw);
                a2 = (a + 1) - (a - 1) * cw - sq;
            }
            _b0 = b0 / a0; _b1 = b1 / a0; _b2 = b2 / a0;
            _a1 = a1 / a0; _a2 = a2 / a0;
            _x1 = _x2 = _y1 = _y2 = 0f;
        }

        public float Process(float x)
        {
            var y = _b0 * x + _b1 * _x1 + _b2 * _x2 - _a1 * _y1 - _a2 * _y2;
            _x2 = _x1; _x1 = x; _y2 = _y1; _y1 = y;
            return y;
        }
    }
}
