using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Vj_S0le_0.Core;

namespace Vj_S0le_0.Media;

/// <summary>
/// NDI video source: discovers senders on the local network via NDIlib and
/// receives BGRA frames on a dedicated thread into a latest-wins double
/// buffer, mirroring WebcamMediaSource's contract for the renderer.
/// Uri form: "ndi://&lt;source name&gt;" (the "MACHINE (SOURCE)" string the
/// finder reports) or "ndi://auto" for the first discovered source.
/// </summary>
public sealed class NdiMediaSource : IMediaSource, IPointCloudSource
{
    private const int SourceWaitMs = 1000;
    private const int SourceDiscoveryTimeoutMs = 15000;
    private const int ConnectTimeoutMs = 3000;
    private const int CaptureTimeoutMs = 200;
    private const int MaxErrorFrames = 25;

    private readonly ILogger _logger;
    private readonly object _frameGate = new();
    private Thread? _thread;
    private volatile bool _stop;

    private IntPtr _recv;
    private IntPtr _finder;

    private byte[]? _latest;
    private byte[]? _spare;
    private bool _newFrame;
    private int _w, _h;
    private long _framesReceived;
    private int _errorFrames;
    private string? _connectedName;
    private int _unsupportedFourCC;

    // :pointcloud mode — BGRA frames are also synthesized into the KFB1
    // point-record layout (luminance-as-depth) for the GPU point renderer.
    private readonly bool _pointCloud;
    private byte[]? _pointVerts;
    private int _pointCount;
    private byte[]? _pcBuf;
    private byte[]? _pcSpare;

    public NdiMediaSource(string id, string uri, ILogger logger)
    {
        Id = id;
        Uri = uri;
        _logger = logger;
        var rest = uri.StartsWith("ndi://", StringComparison.OrdinalIgnoreCase)
            ? uri.Substring(6)
            : uri.StartsWith("ndi:", StringComparison.OrdinalIgnoreCase) ? uri.Substring(4) : uri;
        _pointCloud = rest.EndsWith(":pointcloud", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>True when the URI requested the synthesized point-cloud
    /// output (ndi://...:pointcloud).</summary>
    public bool IsPointCloud => _pointCloud;

    /// <summary>Latest synthesized point records (u32 count + 16B records),
    /// same wire layout as the Kinect GPU point-cloud path.</summary>
    public bool TryGetPointCloudFrame(out byte[]? buffer, out int count)
    {
        lock (_frameGate)
        {
            buffer = _pointVerts;
            count = _pointCount;
            return buffer != null && count > 0
                && buffer.Length >= PointCloudSynth.HeaderSize + count * PointCloudSynth.RecordSize;
        }
    }

    public string Id { get; }
    public string Uri { get; }
    public MediaSourceKind Kind => MediaSourceKind.Ndi;
    public MediaSourceState State { get; private set; } = MediaSourceState.Unloaded;
    public string? LastError { get; private set; }
    public int Width => _w;
    public int Height => _h;
    public byte[]? PixelsBgra { get { lock (_frameGate) return _latest; } }
    public bool HasNewFrame { get { lock (_frameGate) return _newFrame; } }
    public string? ConnectedName => _connectedName;

    /// <summary>
    /// Fires on the capture thread with mono float PCM (-1..1) and its sample
    /// rate, for the audio analyzer. Only ONE source may claim the audio bus
    /// at a time (first to deliver a frame wins; released on Close) — mixing
    /// streams in the analysis queue would corrupt the bands.
    /// </summary>
    public event Action<float[], int>? PcmReady;
    private static int _audioClaimed;
    private bool _audioClaimedHere;
    private int _audioFrames;

    private string WantedName
    {
        get
        {
            var rest = Uri.StartsWith("ndi://", StringComparison.OrdinalIgnoreCase)
                ? Uri.Substring(6)
                : Uri.StartsWith("ndi:", StringComparison.OrdinalIgnoreCase) ? Uri.Substring(4) : Uri;
            if (rest.Length == 0 || rest.Equals("auto", StringComparison.OrdinalIgnoreCase)) return "";
            if (rest.EndsWith(":pointcloud", StringComparison.OrdinalIgnoreCase))
                rest = rest.Substring(0, rest.Length - ":pointcloud".Length);
            try { return System.Uri.UnescapeDataString(rest); }
            catch { return rest; }
        }
    }

    public void Open()
    {
        _stop = false;
        if (_thread != null) return;
        State = MediaSourceState.Loading;
        _thread = new Thread(CaptureLoop) { IsBackground = true, Name = "ndi-recv" };
        _thread.Start();
    }

    private void CaptureLoop()
    {
        try
        {
            if (!NdiInterop.Initialize())
            {
                Fail("NDI runtime not found (Processing.NDI.Lib.x64.dll)");
                return;
            }

            // The finder stays alive for the connection's lifetime: the
            // source array (and its strings) is owned by the finder.
            _finder = NdiInterop.CreateFinder();
            if (_finder == IntPtr.Zero) { Fail("NDIlib_find_create failed"); return; }

            var wanted = WantedName;
            var srcPtr = IntPtr.Zero;
            string? picked = null;
            var sources = new List<(IntPtr Ptr, string Name)>();
            var discovery = System.Diagnostics.Stopwatch.StartNew();
            do
            {
                NdiInterop.FindWaitForSources(_finder, SourceWaitMs);
                sources = NdiInterop.GetCurrentSources(_finder);
                foreach (var s in sources)
                {
                    if (wanted.Length == 0 || s.Name.Contains(wanted, StringComparison.OrdinalIgnoreCase) ||
                        wanted.Contains(s.Name, StringComparison.OrdinalIgnoreCase))
                    {
                        srcPtr = s.Ptr;
                        picked = s.Name;
                        break;
                    }
                }
            } while (srcPtr == IntPtr.Zero && !_stop && discovery.ElapsedMilliseconds < SourceDiscoveryTimeoutMs);
            if (srcPtr == IntPtr.Zero)
            {
                State = MediaSourceState.Missing;
                LastError = sources.Count == 0
                    ? "nenhuma fonte NDI na rede"
                    : $"fonte NDI '{wanted}' não encontrada ({sources.Count} disponíveis)";
                if (sources.Count == 0)
                    _logger.Warn($"[NDI] no sources found for '{Uri}' after {discovery.ElapsedMilliseconds}ms");
                else
                    _logger.Warn($"[NDI] source '{wanted}' not found; available: {string.Join(" | ", sources.ConvertAll(s => s.Name))}");
                return;
            }

            _recv = NdiInterop.RecvCreate();
            if (_recv == IntPtr.Zero) { Fail("NDIlib_recv_create failed"); return; }
            NdiInterop.RecvConnect(_recv, srcPtr, ConnectTimeoutMs);
            _connectedName = picked;
            _logger.Info($"[NDI] connected '{picked}' for {Uri}");
            State = MediaSourceState.Ready;

            while (!_stop)
            {
                var video = default(NdiInterop.NdiVideoFrameV2);
                var audio = default(NdiInterop.NdiAudioFrameV2);
                var metadata = default(NdiInterop.NdiMetadataFrame);
                var type = NdiInterop.RecvCapture(_recv, ref video, ref audio, ref metadata, CaptureTimeoutMs);
                if (type == NdiInterop.FrameTypeAudio)
                    OnAudioFrame(ref audio);
                if (type == NdiInterop.FrameTypeMetadata && metadata.p_data != IntPtr.Zero)
                    NdiInterop.RecvFreeMetadata(_recv, ref metadata);
                if (type == NdiInterop.FrameTypeVideo && video.p_data != IntPtr.Zero)
                {
                    try { OnVideoFrame(ref video); }
                    finally { NdiInterop.RecvFreeVideo(_recv, ref video); }
                    _errorFrames = 0;
                }
                else if (type == NdiInterop.FrameTypeError)
                {
                    if (++_errorFrames > MaxErrorFrames)
                    {
                        Fail($"NDI stream error x{_errorFrames} ({_connectedName})");
                        return;
                    }
                }
                else if (type == NdiInterop.FrameTypeNone)
                {
                    _errorFrames = 0;
                }
            }
        }
        catch (Exception ex)
        {
            Fail("capture loop: " + ex.Message);
        }
        finally
        {
            CleanupNative();
        }
    }

    /// <summary>
    /// NDI audio arrives as planar float32 (FLTP): channel c at
    /// p_data + c*channel_stride_in_bytes, no_samples floats each. We downmix
    /// to mono and hand it to the analyzer via PcmReady — only when a
    /// subscriber exists and this source holds the single audio claim.
    /// </summary>
    private void OnAudioFrame(ref NdiInterop.NdiAudioFrameV2 frame)
    {
        try
        {
            var channels = frame.no_channels;
            var samples = frame.no_samples;
            var rate = frame.sample_rate;
            var stride = frame.channel_stride_in_bytes;
            if (PcmReady == null || frame.p_data == IntPtr.Zero ||
                channels < 1 || samples < 1 || samples > 1_000_000 || rate < 8000 || rate > 192000)
                return;

            if (!_audioClaimedHere)
            {
                if (System.Threading.Interlocked.CompareExchange(ref _audioClaimed, 1, 0) != 0)
                    return; // another NDI source owns the audio bus
                _audioClaimedHere = true;
                _logger.Info($"[NDI] {Uri}: audio claimed ({rate}Hz x{channels}ch)");
            }

            var mono = new float[samples];
            unsafe
            {
                var basePtr = (byte*)frame.p_data;
                for (var ch = 0; ch < channels; ch++)
                {
                    var chPtr = (float*)(basePtr + ch * stride);
                    for (var i = 0; i < samples; i++)
                        mono[i] += chPtr[i];
                }
            }
            var inv = 1f / channels;
            for (var i = 0; i < samples; i++) mono[i] *= inv;

            _audioFrames++;
            PcmReady?.Invoke(mono, rate);
        }
        catch (Exception ex)
        {
            _logger.Warn($"[NDI] {Uri}: audio frame failed: {ex.Message}");
        }
        finally
        {
            try { NdiInterop.RecvFreeAudio(_recv, ref frame); } catch { }
        }
    }

    private void OnVideoFrame(ref NdiInterop.NdiVideoFrameV2 frame)
    {
        var w = frame.xres;
        var h = frame.yres;
        if (w < 8 || h < 8 || frame.p_data == IntPtr.Zero) return;
        var isBgra = frame.FourCC == NdiInterop.FourCC_BGRA;
        var isBgrx = frame.FourCC == NdiInterop.FourCC_BGRX;
        if (!isBgra && !isBgrx)
        {
            // UYVY/NV12/I420 etc are not handled in v1 — skip silently except
            // for a one-time log of the format we saw.
            if (_unsupportedFourCC != frame.FourCC)
            {
                _unsupportedFourCC = frame.FourCC;
                _logger.Warn($"[NDI] {Uri}: unsupported FourCC 0x{frame.FourCC:X8} ({w}x{h}); only BGRA/BGRX accepted");
            }
            return;
        }
        _unsupportedFourCC = 0;

        var need = w * h * 4;
        var stride = frame.line_stride_in_bytes > 0 ? frame.line_stride_in_bytes : w * 4;
        var rowBytes = w * 4;

        // Copy under the frame gate: the renderer reads _latest without the
        // gate after ConsumeFrame, so the swap must be atomic with the fill.
        lock (_frameGate)
        {
            if (_latest == null || _latest.Length < need || _spare == null || _spare.Length < need)
            {
                _latest = new byte[need];
                _spare = new byte[need];
            }
            var dst = _spare!;
            unsafe
            {
                var src = (byte*)frame.p_data;
                fixed (byte* d = dst)
                {
                    for (var y = 0; y < h; y++)
                        Buffer.MemoryCopy(src + y * stride, d + y * rowBytes, rowBytes, rowBytes);
                }
            }
            if (isBgrx)
            {
                // BGRX carries no alpha; force opaque for deterministic blending.
                for (var i = 3; i < need; i += 4) dst[i] = 255;
            }
            (_latest, _spare) = (_spare, _latest);
            _w = w;
            _h = h;
            _newFrame = true;
            _framesReceived++;
            if (_pointCloud)
            {
                if (_pcBuf == null || _pcBuf.Length < PointCloudSynth.BufferSize)
                {
                    _pcBuf = new byte[PointCloudSynth.BufferSize];
                    _pcSpare = new byte[PointCloudSynth.BufferSize];
                }
                // _latest is the just-published frame (post-swap).
                PointCloudSynth.Fill(_pcSpare!, _latest!, w, h);
                (_pcBuf, _pcSpare) = (_pcSpare, _pcBuf);
                _pointVerts = _pcBuf;
                _pointCount = PointCloudSynth.PointCount;
            }
        }
    }

    private void Fail(string reason)
    {
        State = MediaSourceState.Faulted;
        LastError = reason;
        _logger.Warn($"[NDI] {Uri}: {reason}");
    }

    private void CleanupNative()
    {
        if (_recv != IntPtr.Zero)
        {
            try { NdiInterop.RecvDisconnect(_recv); } catch { }
            try { NdiInterop.RecvDestroy(_recv); } catch { }
            _recv = IntPtr.Zero;
        }
        if (_finder != IntPtr.Zero)
        {
            try { NdiInterop.FindDestroy(_finder); } catch { }
            _finder = IntPtr.Zero;
        }
    }

    private DateTimeOffset _lastReconnectAt = DateTimeOffset.MinValue;

    public void Update(double deltaTime)
    {
        var threadDead = _thread == null || !_thread.IsAlive;
        if (State == MediaSourceState.Ready && threadDead && !_stop)
            Fail("capture thread exited");

        // Self-heal (mesmo contrato do WebcamMediaSource/KinectMediaSource):
        // sender NDI cai e volta o tempo todo em show — sem retry a layer
        // ficava preta para sempre mesmo com a fonte de volta na rede.
        // Open() exige _thread == null, entao o handle morto e' limpo aqui.
        // Throttle de 10s > SourceDiscoveryTimeoutMs nao se aplica (a thread
        // ja morreu), mas evita spawn imediato em loop quando o sender esta'
        // ausente: cada tentativa ja' gasta ate' 15s em discovery.
        if (!_stop && threadDead &&
            (State == MediaSourceState.Faulted || State == MediaSourceState.Missing))
        {
            var now = DateTimeOffset.UtcNow;
            if (now - _lastReconnectAt < TimeSpan.FromSeconds(10)) return;
            _lastReconnectAt = now;
            _thread = null;
            _logger.Info($"[NDI] reconnect attempt {Uri} (was {State})");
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

    public void Close()
    {
        _stop = true;
        var t = _thread;
        _thread = null;
        if (t != null && t.IsAlive && !t.Join(1500))
            _logger.Warn($"[NDI] capture thread did not stop for {Uri}");
        CleanupNative();
        lock (_frameGate)
        {
            _latest = null;
            _spare = null;
            _newFrame = false;
            _pointVerts = null;
            _pointCount = 0;
        }
        if (State != MediaSourceState.Faulted && State != MediaSourceState.Missing)
            State = MediaSourceState.Unloaded;
        if (_audioClaimedHere)
        {
            _audioClaimedHere = false;
            System.Threading.Interlocked.Exchange(ref _audioClaimed, 0);
        }
        _logger.Info($"[NDI] closed {Uri} frames={_framesReceived} audio={_audioFrames}");
    }

    public void Dispose() => Close();
}
