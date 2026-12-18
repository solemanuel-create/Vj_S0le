using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Vj_S0le_0.Audio;
using Vj_S0le_0.Core;
using Vj_S0le_0.Project;

namespace Vj_S0le_0.Media;

/// <summary>
/// Pure mixing math for video-file audio, kept free of MF/WASAPI so the
/// tests can drive it directly.
/// </summary>
public static class VideoAudioCore
{
    /// <summary>
    /// Mix one track's PCM window into <paramref name="dst"/> (accumulating).
    /// <paramref name="posSec"/> is the file position at frame start and
    /// <paramref name="fileRate"/> is file-seconds advanced per wall-second —
    /// signed, so ping-pong reverse (negative) plays the PCM backwards.
    /// Returns the number of destination samples that received signal.
    /// </summary>
    public static int MixInto(ReadOnlySpan<float> pcm, int pcmRate, double posSec, double fileRate,
        int dstRate, Span<float> dst)
    {
        if (pcmRate <= 0 || dstRate <= 0 || pcm.Length < 2 || fileRate == 0) return 0;
        var fed = 0;
        for (var i = 0; i < dst.Length; i++)
        {
            var src = (posSec + fileRate * (i / (double)dstRate)) * pcmRate;
            var i0 = (int)Math.Floor(src);
            if (i0 < 0 || i0 + 1 >= pcm.Length) continue;
            var f = (float)(src - i0);
            dst[i] += pcm[i0] * (1f - f) + pcm[i0 + 1] * f;
            fed++;
        }
        return fed;
    }
}

/// <summary>
/// Composition audio for local video files — the TouchDesigner "Audio Movie
/// CHOP follows Movie File In TOP" model: the audio is decoded once to PCM
/// and each frame a window is cut at the video transport's file position, so
/// seek/loop/in-out/speed stay in sync for free. Multiple clips mix into a
/// single stream written to the WASAPI output and injected into the
/// AudioModule analysis (reactive shaders read the same numbers).
/// </summary>
public sealed class VideoAudioBus
{
    /// <summary>One audio-enabled video layer feeding the mix this frame.</summary>
    public readonly struct FeedItem
    {
        public required string Key { get; init; }      // stable per-layer id
        public required string MediaUri { get; init; } // portable or absolute path
        public required IVideoTransport Transport { get; init; }
        /// <summary>Manual A/V offset in seconds: audio reads at position + offset.</summary>
        public double SyncOffsetSec { get; init; }
    }

    private sealed class Track
    {
        public required string Path;
        public float[]? Pcm;
        public int Rate;
        public string? Error;
        public bool Decoding;
    }

    private sealed class RateState
    {
        public double PrevPos;
        public double PrevMs;
        public double Smoothed = 1.0;
        public double IdleMs;
        public bool HasPrev;
    }

    private const double IdleSilenceMs = 250.0;

    private readonly ILogger? _logger;
    private readonly object _gate = new();
    private readonly Dictionary<string, Track> _tracks = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, RateState> _rates = new(StringComparer.Ordinal);
    private float[] _mix = new float[16384];
    private readonly System.Diagnostics.Stopwatch _watch = System.Diagnostics.Stopwatch.StartNew();

    public VideoAudioBus(ILogger? logger = null) => _logger = logger;

    /// <summary>Kick off (once) the async PCM decode for a layer media uri.</summary>
    public void Ensure(string mediaUri)
    {
        var path = ProjectStore.ResolveMediaPath(mediaUri);
        if (string.IsNullOrWhiteSpace(path)) return;
        lock (_gate)
        {
            if (_tracks.ContainsKey(path)) return;
            _tracks[path] = new Track { Path = path, Decoding = true };
        }
        var captured = path;
        _ = Task.Run(() =>
        {
            var ok = AudioFileDecoder.TryDecode(captured, out var p, out var r, out var e);
            var pcm = p; var rate = r; var err = e;
            lock (_gate)
            {
                if (!_tracks.TryGetValue(captured, out var t)) return;
                t.Decoding = false;
                if (ok) { t.Pcm = p; t.Rate = r; }
                else t.Error = err ?? "decode falhou";
            }
            _logger?.Info(ok
                ? $"[VideoAudio] '{Path.GetFileName(captured)}' -> {p.Length / (double)Math.Max(1, r):0.0}s @ {r}Hz"
                : $"[VideoAudio] '{Path.GetFileName(captured)}' sem audio: {err}");
        });
    }

    /// <summary>Short status for UI tooltips: decoding / ready / error.</summary>
    public string StatusOf(string mediaUri)
    {
        var path = ProjectStore.ResolveMediaPath(mediaUri);
        lock (_gate)
        {
            if (path.Length == 0 || !_tracks.TryGetValue(path, out var t)) return "";
            if (t.Decoding) return "decodificando audio...";
            if (t.Pcm != null) return $"audio {t.Pcm.Length / (double)Math.Max(1, t.Rate):0.0}s";
            return t.Error ?? "sem audio";
        }
    }

    /// <summary>
    /// Cut one PCM window per feed at its transport position, mix, then push
    /// to the WASAPI output and the AudioModule analysis — same contract as
    /// LocalAudioPlayer.Feed.
    /// </summary>
    public int Feed(double dt, AudioModule? audio, AudioOutputDevice? output, IReadOnlyList<FeedItem> items)
    {
        if (items.Count == 0) return 0;
        var rate = audio?.SampleRate > 0 ? audio.SampleRate : 48000;
        var need = (int)Math.Clamp(rate * Math.Clamp(dt, 0.001, 0.25), 256, _mix.Length - 64) + 32;
        if (need > _mix.Length) Array.Resize(ref _mix, need + 4096);
        var mix = _mix.AsSpan(0, need);
        mix.Clear();

        var nowMs = _watch.Elapsed.TotalMilliseconds;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var fed = 0;
        foreach (var item in items)
        {
            seen.Add(item.Key);
            var path = ProjectStore.ResolveMediaPath(item.MediaUri);
            Track? track;
            lock (_gate) _tracks.TryGetValue(path, out track);
            if (track?.Pcm == null || track.Rate <= 0) continue;

            // sync_offset shifts only the PCM read position — the rate
            // estimator keeps using the raw transport delta (offset is
            // constant, so it cancels out of the difference anyway).
            var pos = item.Transport.PositionSeconds + item.SyncOffsetSec;
            if (!_rates.TryGetValue(item.Key, out var st))
            {
                st = new RateState();
                _rates[item.Key] = st;
            }
            double fileRate;
            if (st.HasPrev)
            {
                var inst = (pos - st.PrevPos) / Math.Max(1.0, nowMs - st.PrevMs) * 1000.0;
                if (Math.Abs(inst) < 0.02) st.IdleMs += nowMs - st.PrevMs;
                else st.IdleMs = 0;
                // Ping-pong reverses position; speed scales it; a finished
                // "once" clip parks the position -> silence instead of a drone.
                st.Smoothed += (Math.Clamp(inst, -8.0, 8.0) - st.Smoothed) * 0.35;
                fileRate = st.IdleMs > IdleSilenceMs ? 0 : st.Smoothed;
            }
            else fileRate = 1.0;
            st.PrevPos = pos; st.PrevMs = nowMs; st.HasPrev = true;

            fed += VideoAudioCore.MixInto(track.Pcm, track.Rate, pos, fileRate, rate, mix);
        }
        // Drop rate state for layers that left the scene.
        if (_rates.Count > items.Count)
        {
            var stale = new List<string>();
            foreach (var k in _rates.Keys) if (!seen.Contains(k)) stale.Add(k);
            foreach (var k in stale) _rates.Remove(k);
        }
        if (fed == 0) return 0;

        var span = mix[..need];
        output?.Write(span, rate);
        audio?.InjectExternalPcm(span, rate);
        return fed;
    }
}
