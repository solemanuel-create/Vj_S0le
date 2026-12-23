using System;
using System.Collections.Generic;
using System.Linq;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using Vj_S0le_0.Core;

namespace Vj_S0le_0.Audio;

/// <summary>
/// Saida de audio monitorada com driver selecionavel:
/// - "wasapi" (default): endpoints WASAPI via MMDeviceEnumerator — qualquer
///   interface com driver Windows (Studio 24c, HDMI, speakers, cabos virtuais).
/// - "mme": waveOut legado (winmm) — fallback para devices que o WASAPI
///   nao expoe bem; ids "mme:{indice}".
/// - "asio": drivers ASIO via NAudio.Asio (AsioOut, IWavePlayer) — baixa
///   latencia em interfaces com driver ASIO (Focusrite, Behringer, ASIO4ALL).
/// NAudio faz o resample para a taxa nativa em shared mode; nos entregamos
/// float mono 48 kHz.
///
/// Cadeia por amostra: resample linear -> volume -> int16. SEM EQ: o
/// monitor e' bit-transparent (decisao 2026-12-23 — o antigo EQ de 3 bandas
/// coloria o que o artista ja' tinha ecualizado na mesa/interface; o
/// controle de banda virou ganho visual no AudioModule, lado da analise).
/// O provider e' thread-safe; Write roda na thread de UI (Feed), leitura no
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

    private IWavePlayer? _player;
    private BufferedWaveProvider? _buffer;
    private MMDevice? _device;
    private string _deviceId = "";
    private string _backend = "wasapi";
    private float _volume = 0.8f;

    // Resampler linear stateful (chunks do Feed sao contiguos por faixa).
    private float _rsPrev;
    private double _rsPos;
    private int _rsSrcRate;

    private readonly float[] _work = new float[8192];
    private readonly byte[] _bytes = new byte[8192 * 2];

    public AudioOutputDevice(ILogger? logger = null) => _logger = logger;

    public string DeviceId { get => _deviceId; private set => _deviceId = value; }
    public string Backend { get => _backend; private set => _backend = value; }

    public static readonly string[] Backends = { "wasapi", "mme", "asio" };

    public static bool IsValidBackend(string? b) =>
        b is "wasapi" or "mme" or "asio";
    public float Volume { get => _volume; set => _volume = Math.Clamp(value, 0f, 1.25f); }
    public bool IsPlaying => _player?.PlaybackState == PlaybackState.Playing;

    /// <summary>Enderecos de render do backend: WASAPI = endpoints MMDevice,
    /// MME = waveOut (id "mme:{i}"), ASIO = nomes de driver instalados.</summary>
    public static List<Endpoint> EnumerateDevices(string backend = "wasapi")
    {
        var list = new List<Endpoint>();
        try
        {
            switch (backend)
            {
                case "mme":
                    for (var i = 0; i < WaveOut.DeviceCount; i++)
                    {
                        var caps = WaveOut.GetCapabilities(i);
                        list.Add(new Endpoint($"mme:{i}", caps.ProductName));
                    }
                    break;
                case "asio":
                    foreach (var name in AsioDevice.GetDriverNames())
                        list.Add(new Endpoint(name, name));
                    break;
                default:
                    using (var en = new MMDeviceEnumerator())
                        foreach (var d in en.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
                            list.Add(new Endpoint(d.ID, d.FriendlyName));
                    break;
            }
        }
        catch { }
        return list;
    }

    /// <summary>Troca o backend de driver — reinicia o player com a mesma
    /// fila se o deviceId ainda existir no novo backend.</summary>
    public void SetBackend(string backend)
    {
        if (!IsValidBackend(backend)) backend = "wasapi";
        lock (_gate)
        {
            if (_backend == backend) return;
            _backend = backend;
            _deviceId = "";
            _device = null;
            StopLocked();
        }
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

        // Resample para 48 kHz (estado carregado entre chunks da mesma faixa).
        var n = ResampleInto(pcm, srcRate);
        var b = _bytes;
        var w = 0;
        for (var i = 0; i < n; i++)
        {
            var s = Math.Clamp(_work[i] * _volume, -1f, 1f);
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
                var fmt = new WaveFormat(Rate, 16, 1);
                _buffer = new BufferedWaveProvider(fmt, TimeSpan.FromSeconds(3))
                {
                    DiscardOnBufferOverflow = true
                };
                _player = CreatePlayerLocked();
                _player.Init(_buffer);
                _player.Play();
                _logger?.Info($"[AudioOut] {_backend} playing device='{_device?.FriendlyName ?? DeviceLabel}' id='{_deviceId}'");
            }
            catch (Exception ex)
            {
                _logger?.Warn($"[AudioOut] open failed ({_backend}): {ex.Message}");
                _player = null;
                _buffer = null;
            }
        }
    }

    private string DeviceLabel => _backend switch
    {
        "mme" => _deviceId.StartsWith("mme:", StringComparison.Ordinal) && int.TryParse(_deviceId.AsSpan(4), out var n) && n >= 0 && n < WaveOut.DeviceCount
            ? WaveOut.GetCapabilities(n).ProductName : "default",
        "asio" => _deviceId.Length > 0 ? _deviceId : "default",
        _ => _device?.FriendlyName ?? "default"
    };

    private IWavePlayer CreatePlayerLocked()
    {
        switch (_backend)
        {
            case "mme":
            {
                var num = -1;
                if (_deviceId.StartsWith("mme:", StringComparison.Ordinal)
                    && int.TryParse(_deviceId.AsSpan(4), out var n))
                    num = n;
                return new WaveOut { DeviceNumber = num, NumberOfBuffers = 4 };
            }
            case "asio":
            {
                var names = AsioDevice.GetDriverNames();
                if (_deviceId.Length > 0 && names.Contains(_deviceId))
                    return new AsioOut(_deviceId);
                return names.Length > 0 ? new AsioOut(names[0]) : new AsioOut();
            }
            default:
            {
                MMDevice? dev = null;
                if (_deviceId.Length > 0)
                {
                    using var en = new MMDeviceEnumerator();
                    foreach (var d in en.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
                        if (d.ID == _deviceId) { dev = d; break; }
                }
                _device = dev; // null => default endpoint
                var builder = new WasapiPlayerBuilder()
                    .WithEventSync()
                    .WithLatency(80);
                if (dev != null) builder = builder.WithDevice(dev);
                return builder.Build();
            }
        }
    }

    private void StopLocked()
    {
        try { _player?.Stop(); } catch { }
        try { _player?.Dispose(); } catch { }
        _player = null;
        _buffer = null;
        _device = null;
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

}
