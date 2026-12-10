using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Vj_S0le_0.Audio;

namespace Vj_S0le_0.Media;

/// <summary>
/// Player local de audio (mp3/wav via AudioFileDecoder) que alimenta o
/// AudioModule pelo mesmo funil do waveIn/NDI — ou seja, os shaders reagem
/// ao arquivo exatamente como reagiriam ao microfone. Decode e completo em
/// memoria (faixas de minutos = dezenas de MB, aceitavel em show).
/// Transporte: play/pause, prev/next, seek, volume e loop de playlist.
/// </summary>
public sealed class LocalAudioPlayer
{
    public sealed class Track
    {
        public required string Path;
        public required string Name;
        public required float[] Pcm;
        public required int Rate;
        public double DurationSec => Rate > 0 ? Pcm.Length / (double)Rate : 0;
    }

    private readonly List<Track> _tracks = new();
    private readonly float[] _chunk = new float[8192];
    private int _index = -1;
    private int _pos;
    private bool _playing;
    private bool _loop = true;
    private float _volume = 0.8f;

    public IReadOnlyList<Track> Tracks => _tracks;
    public int Index => _index;
    public bool Playing => _playing;
    public bool Loop
    {
        get => _loop;
        set => _loop = value;
    }
    public float Volume { get => _volume; set => _volume = Math.Clamp(value, 0f, 1f); }

    /// <summary>
    /// Saida monitorada (WASAPI): recebe o PCM cru da faixa — volume/EQ do
    /// AudioOutputDevice sao independentes do _volume que so' afeta a analise.
    /// </summary>
    public Audio.AudioOutputDevice? Output { get; set; }
    public Track? Current => _index >= 0 && _index < _tracks.Count ? _tracks[_index] : null;
    public double PositionSec => Current is { } t && t.Rate > 0 ? _pos / (double)t.Rate : 0;
    public double DurationSec => Current?.DurationSec ?? 0;
    public string StatusText => Current is { } t
        ? $"{(_playing ? "▶" : "❚❚")} {t.Name}  {PositionSec:F0}/{DurationSec:F0}s"
        : _tracks.Count > 0 ? $"❚❚ {_tracks[_index < 0 ? 0 : _index].Name} (parado)"
        : "sem midia";

    /// <summary>Decodifica e adiciona ao fim da playlist. Retorna erro ou null.</summary>
    public string? AddFile(string path)
    {
        if (!AudioFileDecoder.TryDecode(path, out var pcm, out var rate, out var err))
            return err ?? "decode falhou";
        _tracks.Add(new Track { Path = path, Name = Path.GetFileName(path), Pcm = pcm, Rate = rate });
        if (_index < 0) _index = 0;
        return null;
    }

    /// <summary>
    /// Variante async: o decode roda numa thread de trabalho para que um
    /// arquivo inteiro (milhoes de amostras) nao congele a UI — o caminho MF
    /// lia sample-a-sample e travou o soak de 1h em 2026-12-10.
    /// </summary>
    public async Task<string?> AddFileAsync(string path)
    {
        var (ok, pcm, rate, err) = await Task.Run(() =>
        {
            var success = AudioFileDecoder.TryDecode(path, out var p, out var r, out var e);
            return (success, p, r, e);
        }).ConfigureAwait(true);
        if (!ok) return err ?? "decode falhou";
        _tracks.Add(new Track
        {
            Path = path,
            Name = Path.GetFileName(path),
            Pcm = pcm,
            Rate = rate
        });
        if (_index < 0) _index = 0;
        return null;
    }

    public bool PlayPause()
    {
        if (Current == null) return false;
        _playing = !_playing;
        return true;
    }

    public void Play() => _playing = Current != null;
    public void Stop() => _playing = false;

    public bool Next()
    {
        if (_tracks.Count == 0) return false;
        _index = (_index + 1) % _tracks.Count;
        _pos = 0;
        return true;
    }

    public bool Prev()
    {
        if (_tracks.Count == 0) return false;
        _index = (_index - 1 + _tracks.Count) % _tracks.Count;
        _pos = 0;
        return true;
    }

    public void Seek(double seconds)
    {
        if (Current is not { } t || t.Rate <= 0) return;
        _pos = Math.Clamp((int)(seconds * t.Rate), 0, t.Pcm.Length - 1);
    }

    /// <summary>
    /// Avanca o transporte em dt segundos e injeta o trecho no AudioModule.
    /// Chamar 1x por frame antes de UpdateAll. Volume aplicado no chunk.
    /// </summary>
    public void Feed(double dt, AudioModule audio)
    {
        if (audio == null || !_playing || Current is not { } t || t.Rate <= 0) return;
        var need = (int)Math.Max(64, t.Rate * Math.Clamp(dt, 0.001, 0.25)) + 32;
        var written = 0;
        while (written < need)
        {
            var take = Math.Min(need - written, t.Pcm.Length - _pos);
            if (take <= 0)
            {
                if (!_loop || _tracks.Count <= 1) { _playing = false; return; }
                Next();
                continue;
            }
            var n = Math.Min(take, _chunk.Length);
            Array.Copy(t.Pcm, _pos, _chunk, 0, n);
            Output?.Write(_chunk.AsSpan(0, n), t.Rate);
            if (_volume < 0.999f)
                for (var i = 0; i < n; i++) _chunk[i] *= _volume;
            audio.InjectExternalPcm(_chunk.AsSpan(0, n), t.Rate);
            _pos += n;
            written += n;
            if (_pos >= t.Pcm.Length && written < need)
            {
                if (!_loop || _tracks.Count <= 1) { _playing = false; return; }
                Next();
            }
        }
    }
}
