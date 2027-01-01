using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Vj_S0le_0.Core;

namespace Vj_S0le_0.Media;

/// <summary>
/// Kinect v1 (Xbox 360 / 1473, SDK v1.8) visual source.
/// Runs KinectBridge.exe --stream &lt;mode&gt; and reads packets from stdout using
/// the binary KFB1 protocol (full layout in KFB1_PROTOCOL.md at the repo root):
/// 16-byte header — magic 'K','F','B','1', mode[1], flags[1], reserved[2],
/// width u16le, height u16le, payloadBytes u32le — followed by the payload.
/// mode 1..7 = BGRA frame (A forced to 255), mode 8 = s16le mic PCM
/// (w=sampleRate, h=channels, routed to PcmReady), modes 9/10/11 = GPU point
/// cloud (u32 count + N x 16B f32 x,y,z + u8 r,g,b,a). This keeps the SDK in a
/// native process (required on .NET 10) and delivers frames as IMediaSource
/// BGRA so the whole pipeline (shaders, FX, mapping, wall, recorder) works
/// unchanged.
///
/// URI: kinect:color | kinect:depth | kinect:rawdepth | kinect:infrared |
///      kinect:player | kinect:pointcloud-depth | kinect:pointcloud-color |
///      kinect:pointcloud3d | kinect:pointcloud3d-depth
/// Append ":mic" (or "+mic") to any visual mode to also stream the Kinect
/// microphone array as 16kHz mono PCM16 (KFB1 mode=8 packets) — feeds the
/// audio bus via PcmReady so bands/onsets/shader uniforms react to it.
/// </summary>
public sealed class KinectMediaSource : IMediaSource, IPointCloudSource
{
    private readonly ILogger _logger;
    private readonly object _frameGate = new();
    private readonly object _lifeGate = new();
    private readonly string _mode;
    private readonly bool _mic;
    private Process? _process;
    private Thread? _reader;
    private volatile bool _stop;
    private byte[]? _latest;
    private int _w, _h;
    private bool _newFrame;
    private long _frameCount;
    private DateTimeOffset _lastFrameAt = DateTimeOffset.MinValue;

    /// <summary>
    /// Per-frame signal stats computed on the reader thread (sampled 80x60
    /// grid). Exposed to the generative/shader programs as u_kinect_* uniforms
    /// so every mode gets coherent reactivity: level=scene energy,
    /// motion=frame-to-frame change, presence=lit-pixel coverage,
    /// peak=95th-percentile luma. Semantics differ per mode — depth heat maps
    /// make "presence" the blob coverage and "level" the heat energy, player
    /// index makes "presence" the tracked-subject pixels, infrared makes
    /// "level" the reflectivity, color makes them brightness/movement.
    /// </summary>
    public readonly struct FrameStats
    {
        public readonly float Level, Motion, Presence, Peak;
        /// <summary>Centroide dos pixels acesos, -1..1 (esq/dir, cima/baixo
        /// no espaco da imagem) — "body center" para shaders (uBodyCenter).</summary>
        public readonly float CenterX, CenterY;
        public readonly long Tick;
        public FrameStats(float level, float motion, float presence, float peak,
            float centerX, float centerY, long tick)
        { Level = level; Motion = motion; Presence = presence; Peak = peak;
          CenterX = centerX; CenterY = centerY; Tick = tick; }
    }

    private FrameStats _stats;
    private float _smoothCx, _smoothCy;
    private bool _centerPrimed;
    // Point-cloud modes (KFB1 9/10): raw 16B vertex records consumed
    // directly by the GPU point renderer (zero-copy client arrays).
    private byte[]? _pointVerts;
    private int _pointCount;
    private float _prevPcCx, _prevPcCy;
    private int _prevPcCount = -1;
    private bool _pcCenterPrimed;
    private bool _pointFrameLogged;
    private byte[] _grid = new byte[StatsGridW * StatsGridH];
    private byte[] _prevGrid = new byte[StatsGridW * StatsGridH];
    private readonly int[] _hist = new int[256];
    private bool _gridPrimed;
    private const int StatsGridW = 80;
    private const int StatsGridH = 60;

    public FrameStats Stats { get { lock (_frameGate) return _stats; } }

    /// <summary>True for the GPU point-cloud stream modes (KFB1 9/10) —
    /// these carry a point list, not a BGRA frame, so the renderer takes
    /// the dedicated point-sprite path instead of a texture quad.</summary>
    public bool IsPointCloud => _mode is "pointcloud3d" or "pointcloud3d-depth" or "pointcloud3d-ir" or "pointcloud3d-test";

    /// <summary>Byte offset of the first 16B vertex record inside
    /// <see cref="PointVerts"/> (the packet starts with a u32 count).</summary>
    public const int PointRecordOffset = 4;
    /// <summary>Bytes per vertex record: f32 x,y,z + u8 r,g,b,pad.</summary>
    public const int PointRecordSize = 16;

    /// <summary>Raw vertex records (16B each: f32 x,y,z + u8 r,g,b,pad) of
    /// the latest point-cloud packet, or null for frame modes.</summary>
    public byte[]? PointVerts { get { lock (_frameGate) return _pointVerts; } }
    public int PointCount { get { lock (_frameGate) return _pointCount; } }

    /// <summary>Reads buffer and count as one published frame. The bridge
    /// replaces the buffer on its reader thread, so separate property reads
    /// could pair an old array with a new count while the renderer is drawing.</summary>
    public bool TryGetPointCloudFrame(out byte[]? buffer, out int count)
    {
        lock (_frameGate)
        {
            buffer = _pointVerts;
            count = _pointCount;
            return buffer != null && count > 0 && buffer.Length >= PointRecordOffset + count * PointRecordSize;
        }
    }

    /// <summary>Fired on the reader thread with mono PCM samples (float -1..1)
    /// and the source sample rate, for KFB1 mode=8 packets.</summary>
    public event Action<float[], int>? PcmReady;

    /// <summary>True when the bridge was launched with --mic (mic suffix on URI).</summary>
    public bool WantsMic => _mic;

    // ---- Canal dedicado do microfone (fumaça do point cloud) ----
    // O PCM do mic TAMBÉM entra no barramento principal via PcmSink (buses
    // de generativo/shader seguem reagindo), mas a análise aqui é separada:
    // RMS com envelope + pulso de onset, atualizado por pacote na reader
    // thread — O(n), sem alocação. Lido na render thread para os uniforms
    // u_smoke/u_smoke_onset; float tearing é benigno (1 frame estranho).
    private float _micLevel;
    private float _micOnset;
    private float _micPrev;

    /// <summary>Envelope do microfone 0..1 (attack instantâneo, release ~300ms).</summary>
    public float MicLevel => _micLevel;
    /// <summary>Pulso de onset do microfone 0..1 (decai ~90%/pacote).</summary>
    public float MicOnset => _micOnset;
    /// <summary>True quando o microfone está pedido na URI (:mic).</summary>
    public bool HasMic => _mic;

    public KinectMediaSource(string id, string uri, ILogger logger)
    {
        Id = id;
        Uri = uri;
        _logger = logger;
        var rest = (uri ?? "").Trim();
        _mic = rest.EndsWith(":mic", StringComparison.OrdinalIgnoreCase)
            || rest.EndsWith("+mic", StringComparison.OrdinalIgnoreCase)
            || rest.EndsWith("-mic", StringComparison.OrdinalIgnoreCase);
        if (_mic) rest = rest.Substring(0, rest.Length - 4); // "kinect:color:mic" -> "kinect:color"
        _mode = ParseMode(rest);
    }

    public string Id { get; }
    public string Uri { get; }
    public MediaSourceKind Kind => MediaSourceKind.Webcam; // treated as live device source
    public MediaSourceState State { get; private set; } = MediaSourceState.Unloaded;
    public string? LastError { get; private set; }
    public int Width => _w;
    public int Height => _h;
    public byte[]? PixelsBgra { get { lock (_frameGate) return _latest; } }
    public bool HasNewFrame { get { lock (_frameGate) return _newFrame; } }

    public static string ParseMode(string uri)
    {
        var rest = (uri ?? "").Trim();
        if (rest.StartsWith("kinect://", StringComparison.OrdinalIgnoreCase)) rest = rest.Substring(9);
        else if (rest.StartsWith("kinect:", StringComparison.OrdinalIgnoreCase)) rest = rest.Substring(7);
        rest = rest.Trim().ToLowerInvariant();
        return rest switch
        {
            "color" or "rgb" => "color",
            "depth" => "depth",
            "rawdepth" or "depthraw" or "raw-depth" => "rawdepth",
            "infrared" or "ir" => "infrared",
            "player" or "playerindex" or "player-index" or "bodyindex" => "player",
            "pointcloud-depth" or "pointclouddepth" or "depth-pointcloud" => "pointcloud-depth",
            "pointcloud-color" or "pointcloudcolor" or "color-pointcloud" => "pointcloud-color",
            "pointcloud3d" or "pointcloud-3d" or "pc3d" => "pointcloud3d",
            "pointcloud3d-depth" or "pointcloud3d-heat" or "pc3d-depth" => "pointcloud3d-depth",
            "pointcloud3d-ir" or "pc3d-ir" => "pointcloud3d-ir",
            "pointcloud3d-test" or "pc3d-test" => "pointcloud3d-test",
            "test" or "smoke" => "test",
            _ => "color"
        };
    }

    public static string LabelForMode(string mode) => mode switch
    {
        "color" => "Color",
        "depth" => "Depth",
        "rawdepth" => "Raw Depth",
        "infrared" => "Infrared",
        "player" => "Player Index",
        "pointcloud-depth" => "Depth Point Cloud",
        "pointcloud-color" => "Color Point Cloud",
        "pointcloud3d" => "Point Cloud 3D",
        "pointcloud3d-depth" => "Point Cloud 3D Depth",
        "pointcloud3d-ir" => "Point Cloud 3D IR",
        "pointcloud3d-test" => "Point Cloud 3D Test",
        _ => mode
    };

    public void Open()
    {
        if (_process != null) return;
        _stop = false;
        State = MediaSourceState.Loading;
        if (_mode == "test")
        {
            StartTestPattern();
            return;
        }
        if (_mode == "pointcloud3d-test")
        {
            StartTestPointCloud();
            return;
        }
        try
        {
            var exe = BridgePath();
            if (exe == null)
            {
                State = MediaSourceState.Missing;
                LastError = "KinectBridge.exe nao encontrado ao lado do app";
                _logger.Warn("[KinectSrc] " + LastError);
                return;
            }

            var psi = new ProcessStartInfo(exe)
            {
                Arguments = "--stream " + _mode + (_mic ? " --mic" : ""),
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            _process = Process.Start(psi);
            if (_process == null)
            {
                State = MediaSourceState.Faulted;
                LastError = "Process.Start retornou null";
                return;
            }

            _reader = new Thread(ReadLoop) { IsBackground = true, Name = "KinectStream-" + _mode };
            _reader.Start();
            // drain stderr to log (small)
            new Thread(ReadErrLoop) { IsBackground = true, Name = "KinectStreamErr-" + _mode }.Start();
            _logger.Info($"[KinectSrc] bridge started mode={_mode} uri={Uri}");
        }
        catch (Exception ex)
        {
            State = MediaSourceState.Faulted;
            LastError = ex.Message;
            _logger.Warn($"[KinectSrc] open failed: {ex.Message}");
        }
    }

    private static string? BridgePath()
    {
        var dir = AppContext.BaseDirectory;
        foreach (var candidate in new[] { "KinectBridge.exe", Path.Combine("KinectBridge", "KinectBridge.exe") })
        {
            var full = Path.Combine(dir, candidate);
            if (File.Exists(full)) return full;
        }
        return null;
    }

    private void ReadLoop()
    {
        var p = _process;
        if (p == null) return;
        try
        {
            // Binary stdout. Protocol per frame:
            // magic[4] = 'K','F','B','1'
            // mode[1], flags[1], reserved[2]
            // width[2 LE], height[2 LE]
            // payloadBytes[4 LE]
            // payload BGRA
            using var s = p.StandardOutput.BaseStream;
            var header = new byte[16];
            while (!_stop)
            {
                if (!ReadExact(s, header, 0, 16)) break;
                if (header[0] != (byte)'K' || header[1] != (byte)'F' || header[2] != (byte)'B' || header[3] != (byte)'1')
                {
                    // Lost sync or bridge printed text; try to resync by scanning for magic.
                    if (!Resync(s, header)) break;
                }
                int w = header[8] | (header[9] << 8);
                int h = header[10] | (header[11] << 8);
                int len = header[12] | (header[13] << 8) | (header[14] << 16) | (header[15] << 24);
                // KFB1 mode=8: Kinect mic — w=sampleRate, h=channels, payload
                // is s16le PCM. Routed to PcmReady instead of the frame path.
                if (header[4] == 8)
                {
                    if (len <= 0 || len > 4 * 1024 * 1024 || w <= 0)
                    {
                        if (!ReadExact(s, new byte[Math.Min(Math.Max(len, 0), 1 << 20)], 0, Math.Min(Math.Max(len, 0), 1 << 20))) { }
                        continue;
                    }
                    var pcm = new byte[len];
                    if (!ReadExact(s, pcm, 0, len)) break;
                    DeliverAudio(pcm, len, w, h);
                    continue;
                }
                // KFB1 mode=9/10/11: GPU point cloud — u32 count + N×16B
                // records (f32 x,y,z camera-space + u8 r,g,b,pad). Routed to
                // the point buffer instead of the BGRA frame path.
                if (header[4] == 9 || header[4] == 10 || header[4] == 11)
                {
                    if (len <= 4 || len > 8 * 1024 * 1024)
                    {
                        if (len > 0) { var skip = new byte[Math.Min(len, 1 << 20)]; ReadExact(s, skip, 0, skip.Length); }
                        continue;
                    }
                    var pb = new byte[len];
                    if (!ReadExact(s, pb, 0, len)) break;
                    DeliverPoints(pb, len);
                    continue;
                }
                if (w <= 0 || h <= 0 || w > 4096 || h > 4096 || len <= 0 || len > 64 * 1024 * 1024)
                {
                    LastError = $"frame invalido {w}x{h} len={len}";
                    State = MediaSourceState.Faulted;
                    break;
                }
                var buf = new byte[len];
                if (!ReadExact(s, buf, 0, len)) break;
                // BGRA frames must carry A=255: the renderer blends with
                // SRC_ALPHA and an X=0 alpha byte would draw fully transparent.
                for (int i = 3; i + 3 < len; i += 4) buf[i] = 255;
                var stats = ComputeStats(buf, w, h);
                _retrySeconds = 4; // frames flowing: device is back, restore fast retry
                lock (_frameGate)
                {
                    if (_stop) break;
                    _latest = buf;
                    _w = w;
                    _h = h;
                    _newFrame = true;
                    _frameCount++;
                    _lastFrameAt = DateTimeOffset.UtcNow;
                    _stats = stats;
                    State = MediaSourceState.Ready;
                    LastError = null;
                }
            }
        }
        catch (Exception ex)
        {
            if (!_stop)
            {
                LastError = ex.Message;
                State = MediaSourceState.Faulted;
                _logger.Warn($"[KinectSrc] read failed ({_mode}): {ex.Message}");
            }
        }
        finally
        {
            if (!_stop && State != MediaSourceState.Ready)
            {
                try
                {
                    if (p.HasExited && p.ExitCode != 0)
                        LastError = $"bridge saiu ({p.ExitCode})";
                }
                catch { }
                if (State == MediaSourceState.Loading) State = MediaSourceState.Faulted;
            }
        }
    }

    /// <summary>s16le PCM -> float[] mono (channels mixed down if needed),
    /// then PcmReady. Runs on the reader thread; subscribers must be cheap.</summary>
    private void DeliverAudio(byte[] pcm, int len, int sampleRate, int channels)
    {
        if (channels < 1) channels = 1;
        int frames = len / (2 * channels);
        if (frames <= 0) return;
        var samples = new float[frames];
        for (int i = 0; i < frames; i++)
        {
            float acc = 0;
            for (int c = 0; c < channels; c++)
            {
                int o = (i * channels + c) * 2;
                short v = (short)(pcm[o] | (pcm[o + 1] << 8));
                acc += v / 32768f;
            }
            samples[i] = acc / channels;
        }
        UpdateMicStats(samples);
        try { PcmReady?.Invoke(samples, sampleRate); }
        catch { /* subscriber errors must not kill the stream */ }
    }

    /// <summary>Análise leve do mic para o canal de fumaça: RMS instantâneo
    /// com boost (o array do Kinect é silencioso perto), envelope com ataque
    /// imediato e release exponencial, e onset quando o nível salta vs. a
    /// média recente — fala/batidas próximas viram "puffs" de fumaça.</summary>
    private void UpdateMicStats(ReadOnlySpan<float> samples)
    {
        double sum = 0;
        for (int i = 0; i < samples.Length; i++) sum += samples[i] * samples[i];
        var rms = (float)Math.Sqrt(sum / Math.Max(1, samples.Length));
        var lvl = Math.Min(1f, rms * 7f); // mic ambiente é quieto: ganho fixo
        if (lvl > _micPrev * 1.9f && lvl > 0.035f)
            _micOnset = Math.Min(1f, _micOnset + lvl * 2.2f);
        _micOnset *= 0.90f;
        _micPrev = _micPrev * 0.65f + lvl * 0.35f;
        if (lvl > _micLevel) _micLevel = lvl;          // attack imediato
        else _micLevel += (lvl - _micLevel) * 0.10f;   // release ~suave
    }

    /// <summary>Point-list packet (u32 count + N×16B verts) -> latest GPU
    /// buffer + derived FrameStats (presence/level/center/motion computed
    /// from the cloud itself so u_kinect_* keeps driving shaders).</summary>
    private void DeliverPoints(byte[] pb, int len)
    {
        int count = pb[0] | (pb[1] << 8) | (pb[2] << 16) | (pb[3] << 24);
        int need = 4 + count * 16;
        if (count <= 0 || need > len) return;
        // ReadLoop owns this packet array after delivery. Reuse it when the
        // payload is exact (the normal case) and trim only padded packets.
        byte[] verts;
        if (len == need) verts = pb;
        else
        {
            verts = new byte[need];
            Array.Copy(pb, 0, verts, 0, need);
        }
        var stats = ComputePointStats(verts, count);
        if (!_pointFrameLogged)
        {
            _pointFrameLogged = true;
            _logger.Info($"[KinectSrc] pointcloud first packet count={count} bytes={need}");
        }
        lock (_frameGate)
        {
            if (_stop) return;
            _pointVerts = verts;
            _pointCount = count;
            _w = 640; _h = 480; // logical frame size for layer fit/cover math
            _stats = stats;
            _frameCount++;
            _lastFrameAt = DateTimeOffset.UtcNow;
            State = MediaSourceState.Ready;
            LastError = null;
        }
    }

    /// <summary>Cheap per-packet stats over the vertex buffer: centroid in
    /// normalized camera space, mean luma as level, count coverage as
    /// presence, centroid/count delta as motion. ~50k records — trivial
    /// next to the pipe copy.</summary>
    private FrameStats ComputePointStats(byte[] v, int count)
    {
        double sx = 0, sy = 0, lum = 0;
        const double maxCount = 45000.0; // step-2 grid upper bound ~76k
        for (int i = 0; i < count; i++)
        {
            int o = 4 + i * 16;
            sx += BitConverter.ToSingle(v, o);
            sy += BitConverter.ToSingle(v, o + 4);
            lum += (v[o + 12] + v[o + 13] + v[o + 14]) / 3.0;
        }
        float ncx = count > 0 ? (float)Math.Clamp((sx / count) / 0.9, -1, 1) : 0f;
        float ncy = count > 0 ? (float)Math.Clamp((sy / count) / 0.75, -1, 1) : 0f;
        if (!_pcCenterPrimed) { _prevPcCx = ncx; _prevPcCy = ncy; _prevPcCount = count; _pcCenterPrimed = true; }
        float dMotion = (float)(Math.Abs(ncx - _prevPcCx) + Math.Abs(ncy - _prevPcCy)
                     + (_prevPcCount > 0 ? Math.Abs(count - _prevPcCount) / (double)_prevPcCount * 0.5 : 0.0));
        _prevPcCx = ncx; _prevPcCy = ncy; _prevPcCount = count;
        return new FrameStats(
            (float)Math.Clamp(lum / (255.0 * Math.Max(1, count)), 0, 1),
            (float)Math.Clamp(dMotion * 3.0, 0, 1),
            (float)Math.Clamp(count / maxCount, 0, 1),
            count > 0 ? (float)Math.Clamp(lum / (255.0 * count) * 1.4, 0, 1) : 0f,
            ncx, ncy, _frameCount);
    }

    private static bool ReadExact(Stream s, byte[] buf, int offset, int count)
    {
        int read = 0;
        while (read < count)
        {
            int n = s.Read(buf, offset + read, count - read);
            if (n <= 0) return false;
            read += n;
        }
        return true;
    }

    private static bool Resync(Stream s, byte[] header)
    {
        // shift window byte-by-byte looking for KFB1
        var window = new byte[4];
        Array.Copy(header, 0, window, 0, 4);
        while (true)
        {
            if (window[0] == (byte)'K' && window[1] == (byte)'F' && window[2] == (byte)'B' && window[3] == (byte)'1')
            {
                Array.Copy(window, 0, header, 0, 4);
                return ReadExact(s, header, 4, 12);
            }
            window[0] = window[1]; window[1] = window[2]; window[2] = window[3];
            int b = s.ReadByte();
            if (b < 0) return false;
            window[3] = (byte)b;
        }
    }

    private void ReadErrLoop()
    {
        try
        {
            var p = _process;
            if (p == null) return;
            string? line;
            while (!_stop && (line = p.StandardError.ReadLine()) != null)
            {
                line = line.Trim();
                if (line.Length == 0) continue;
                _logger.Warn($"[KinectSrc:{_mode}] {line}");
                // capture last meaningful error for UI
                if (line.Contains("error", StringComparison.OrdinalIgnoreCase) || line.Contains("falha", StringComparison.OrdinalIgnoreCase))
                    LastError = line;
                // E_NUI_NOTCONNECTED (0x83010014) / E_NUI_NOTPOWERED
                // (0x8301027F): hardware ausente ou sem energia — retentar a
                // cada 4s so gera churn de processo (~900 spawns/hora num
                // soak de 1h). Backoff longo; volta a 4s quando frames fluem.
                if (line.Contains("0x83010014", StringComparison.OrdinalIgnoreCase) ||
                    line.Contains("0x8301027F", StringComparison.OrdinalIgnoreCase))
                    _retrySeconds = 20;
            }
        }
        catch { }
    }

    private DateTimeOffset _nextRetryAt = DateTimeOffset.MinValue;
    private int _retrySeconds = 4;

    /// <summary>
    /// Samples the frame on an 80x60 grid (cell-center pixels) and derives the
    /// four normalized signals. Runs on the reader thread — ~4.8k reads/frame,
    /// negligible next to the 1.2 MB pipe copy. Motion diffs against the
    /// previous frame's grid; first frame reports motion=0.
    /// </summary>
    private FrameStats ComputeStats(byte[] buf, int w, int h)
    {
        if (w <= 0 || h <= 0 || buf.Length < w * h * 4)
            return new FrameStats(0, 0, 0, 0, 0, 0, _frameCount);

        Array.Clear(_hist, 0, _hist.Length);
        long sum = 0, lit = 0, motionSum = 0;
        // Centroide ponderado dos pixels acima do limiar de presenca —
        // aproximacao barata do "body center" sem esqueleto.
        double cxSum = 0, cySum = 0, cWeight = 0;
        var cellW = Math.Max(1, w / StatsGridW);
        var cellH = Math.Max(1, h / StatsGridH);
        var samples = 0;

        for (var gy = 0; gy < StatsGridH; gy++)
        {
            var py = Math.Min(h - 1, gy * cellH + cellH / 2);
            var row = py * w * 4;
            var grow = gy * StatsGridW;
            for (var gx = 0; gx < StatsGridW; gx++)
            {
                var px = Math.Min(w - 1, gx * cellW + cellW / 2);
                var i = row + px * 4;
                var luma = (buf[i] + buf[i + 1] + buf[i + 2]) / 3;
                _grid[grow + gx] = (byte)luma;
                sum += luma;
                if (luma > 24)
                {
                    lit++;
                    var weight = (luma - 24) / 231.0; // 0..1 acima do piso
                    cxSum += (gx / (double)(StatsGridW - 1) * 2.0 - 1.0) * weight;
                    cySum += (gy / (double)(StatsGridH - 1) * 2.0 - 1.0) * weight;
                    cWeight += weight;
                }
                _hist[luma]++;
                samples++;
            }
        }

        var level = sum / (255.0 * Math.Max(1, samples));
        var presence = lit / (double)Math.Max(1, samples);

        // Highlight ceiling: the luma exceeded by only ~5% of pixels.
        var peakLuma = 0;
        var acc = 0;
        var top5 = samples * 0.05;
        for (var v = 255; v >= 0; v--)
        {
            acc += _hist[v];
            if (acc >= top5) { peakLuma = v; break; }
        }

        if (_gridPrimed)
        {
            long m = 0;
            for (var i = 0; i < _grid.Length; i++)
                m += Math.Abs(_grid[i] - _prevGrid[i]);
            motionSum = m / Math.Max(1, _grid.Length);
        }
        (_prevGrid, _grid) = (_grid, _prevGrid);
        _gridPrimed = true;

        // Centroide suavizado (~5 frames) — sem isso o centro "tremula"
        // com o ruido do frame a frame.
        float ncx = 0, ncy = 0;
        if (cWeight > 1e-6)
        {
            ncx = (float)Math.Clamp(cxSum / cWeight, -1, 1);
            ncy = (float)Math.Clamp(cySum / cWeight, -1, 1);
        }
        if (!_centerPrimed) { _smoothCx = ncx; _smoothCy = ncy; _centerPrimed = true; }
        else
        {
            _smoothCx += (ncx - _smoothCx) * 0.2f;
            _smoothCy += (ncy - _smoothCy) * 0.2f;
        }

        return new FrameStats(
            (float)Math.Clamp(level, 0, 1),
            (float)Math.Clamp(motionSum / 255.0 * 4.0, 0, 1), // x4 gain: subtle motion still registers
            (float)Math.Clamp(presence, 0, 1),
            peakLuma / 255f,
            _smoothCx, _smoothCy,
            _frameCount);
    }

    public void Update(double deltaTime)
    {
        // If process died, surface it — then keep retrying while the source is
        // still wanted. The Kinect SDK v1 is single-owner: a leftover bridge
        // (orphaned by a crash/taskkill before the parent watchdog existed)
        // makes every NuiInitialize fail with DEVICE_IN_USE until it exits.
        // Retrying here lets the layer self-heal the moment the sensor frees,
        // instead of staying black until the user re-clicks the mode.
        var p = _process;
        if (p == null) return;
        bool exited;
        try { exited = p.HasExited; } catch { exited = true; }
        if (!exited) return;
        // A dead bridge must surface as Faulted from ANY live state — the
        // reader loop only flips Loading, so a Ready source would freeze on
        // its last frame forever without this.
        if (State is MediaSourceState.Ready or MediaSourceState.Loading)
        {
            State = MediaSourceState.Faulted;
            if (string.IsNullOrEmpty(LastError)) LastError = "bridge saiu";
        }
        if (_stop || State != MediaSourceState.Faulted) return;
        var now = DateTimeOffset.UtcNow;
        if (now < _nextRetryAt) return;
        _nextRetryAt = now.AddSeconds(_retrySeconds);
        // _lifeGate serializes against Close(): without it a release landing
        // between "_process = null" and Open()'s assignment would orphan a
        // live bridge holding the single-owner sensor.
        lock (_lifeGate)
        {
            if (_stop) return;
            try { p.Dispose(); } catch { }
            _process = null;
            _logger.Info($"[KinectSrc] bridge retry mode={_mode} uri={Uri}");
            Open();
        }
    }

    public byte[]? ConsumeFrame()
    {
        lock (_frameGate)
        {
            if (!_newFrame) return null;
            _newFrame = false;
            return _latest;
        }
    }

    private void StartTestPattern()
    {
        // Synthetic frame so the full pipeline (shader/FX/mapping/recorder) can be
        // validated without a physical Kinect. Simulates a depth-like gradient + moving blob.
        var th = new Thread(() =>
        {
            int w = 640, h = 480;
            var buf = new byte[w * h * 4];
            double t0 = Environment.TickCount64 / 1000.0;
            while (!_stop)
            {
                double t = Environment.TickCount64 / 1000.0 - t0;
                int cx = (int)(w * (0.5 + 0.25 * Math.Sin(t * 1.1)));
                int cy = (int)(h * (0.5 + 0.20 * Math.Cos(t * 0.9)));
                for (int y = 0; y < h; y++)
                {
                    int row = y * w * 4;
                    for (int x = 0; x < w; x++)
                    {
                        double dx = (x - cx) / 90.0; double dy = (y - cy) / 90.0;
                        double d = Math.Sqrt(dx * dx + dy * dy);
                        double blob = Math.Max(0, 1.0 - d);
                        byte depth = (byte)(30 + 180 * (1.0 - (double)y / h));
                        byte r = (byte)Math.Clamp(depth * 0.2 + blob * 220 + 40 * Math.Sin(t + x * 0.02), 0, 255);
                        byte g = (byte)Math.Clamp(depth * 0.8 + blob * 80, 0, 255);
                        byte bcol = (byte)Math.Clamp(220 - depth + blob * 40, 0, 255);
                        int i = row + x * 4;
                        buf[i + 0] = bcol; buf[i + 1] = g; buf[i + 2] = r; buf[i + 3] = 255;
                    }
                }
                var stats = ComputeStats(buf, w, h);
                lock (_frameGate)
                {
                    if (_stop) break;
                    _latest = (byte[])buf.Clone();
                    _w = w; _h = h; _newFrame = true; _frameCount++;
                    _lastFrameAt = DateTimeOffset.UtcNow;
                    _stats = stats;
                    State = MediaSourceState.Ready;
                    LastError = null;
                }
                // Synthetic mic: 512 samples @16kHz of a 220Hz sine so the
                // PcmReady -> audio-bus path is exercisable without hardware.
                var pcm = new float[512];
                double ph = t * 2 * Math.PI * 220 / 16000.0;
                for (int i = 0; i < pcm.Length; i++)
                    pcm[i] = (float)(0.2 * Math.Sin(ph + i * 2 * Math.PI * 220 / 16000.0));
                // Mesmo funil do mic real: alimenta o canal de fumaça para
                // o modo teste exercitar u_smoke sem hardware.
                UpdateMicStats(pcm);
                try { PcmReady?.Invoke(pcm, 16000); } catch { }
                Thread.Sleep(33);
            }
        }) { IsBackground = true, Name = "KinectTestPattern" };
        _reader = th;
        th.Start();
        _logger.Info("[KinectSrc] synthetic test pattern running (no hardware)");
    }

    /// <summary>Deterministic animated 3D bust for checking the real point
    /// renderer without a connected Kinect. This stays an explicit test URI;
    /// it never replaces a failed physical source.</summary>
    private void StartTestPointCloud()
    {
        State = MediaSourceState.Loading;
        _stop = false;
        var thread = new Thread(() =>
        {
            const int gridW = 320, gridH = 240;
            var points = new List<(float X, float Y, float Z, byte R, byte G, byte B)>();
            for (int gy = 0; gy < gridH; gy++)
            {
                float y = (0.5f - (gy + 0.5f) / gridH) * 1.5f;
                for (int gx = 0; gx < gridW; gx++)
                {
                    float x = ((gx + 0.5f) / gridW - 0.5f) * 2.0f;
                    float head = x * x / (0.27f * 0.27f) + (y - 0.30f) * (y - 0.30f) / (0.34f * 0.34f);
                    float torso = x * x / (0.70f * 0.70f) + (y + 0.42f) * (y + 0.42f) / (0.48f * 0.48f);
                    if (head > 1f && torso > 1f) continue;
                    float edge = Math.Clamp(Math.Min(1.1f - head, 1.1f - torso), 0f, 1f);
                    float hue = Math.Clamp((y + 0.75f) / 1.5f, 0f, 1f);
                    points.Add((x, y, 2.15f, (byte)(42 + 185 * hue),
                        (byte)(72 + 115 * edge), (byte)(220 - 145 * hue)));
                }
            }
            while (!_stop)
            {
                float wobble = (float)Math.Sin(Environment.TickCount64 * 0.0018) * 0.06f;
                var verts = new byte[PointRecordOffset + points.Count * PointRecordSize];
                verts[0] = (byte)points.Count;
                verts[1] = (byte)(points.Count >> 8);
                verts[2] = (byte)(points.Count >> 16);
                verts[3] = (byte)(points.Count >> 24);
                for (int i = 0; i < points.Count; i++)
                {
                    var p = points[i];
                    int o = PointRecordOffset + i * PointRecordSize;
                    BitConverter.TryWriteBytes(verts.AsSpan(o, 4), p.X);
                    BitConverter.TryWriteBytes(verts.AsSpan(o + 4, 4), p.Y);
                    BitConverter.TryWriteBytes(verts.AsSpan(o + 8, 4), p.Z + wobble * p.X);
                    verts[o + 12] = p.R; verts[o + 13] = p.G; verts[o + 14] = p.B; verts[o + 15] = 255;
                }
                var stats = ComputePointStats(verts, points.Count);
                lock (_frameGate)
                {
                    if (_stop) break;
                    _pointVerts = verts; _pointCount = points.Count;
                    _w = 640; _h = 480; _stats = stats;
                    _frameCount++; _lastFrameAt = DateTimeOffset.UtcNow;
                    State = MediaSourceState.Ready; LastError = null;
                }
                Thread.Sleep(33);
            }
        }) { IsBackground = true, Name = "KinectPointCloudTest" };
        _reader = thread;
        thread.Start();
        _logger.Info("[KinectSrc] synthetic 3D pointcloud test running (no hardware)");
    }

    public void Close()
    {
        lock (_lifeGate)
        {
            _stop = true;
            try { if (_process is { HasExited: false }) _process.Kill(entireProcessTree: true); } catch { }
            try { _process?.Dispose(); } catch { }
            _process = null;
            State = MediaSourceState.Unloaded;
        }
        // Mesmo contrato do WebcamMediaSource/NdiMediaSource: fonte fechada
        // zera o frame — PixelsBgra/HasFrame nao podem responder "vivo".
        lock (_frameGate)
        {
            _latest = null;
            _newFrame = false;
            _w = 0;
            _h = 0;
            _pointVerts = null;
            _pointCount = 0;
        }
    }

    public void Dispose() => Close();
}
