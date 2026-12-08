using System;
using System.Runtime.InteropServices;
using System.Threading;
using Vj_S0le_0.Core;

namespace Vj_S0le_0.Media;

/// <summary>
/// NDI program output: the render thread rents a BGRA buffer, fills it with a
/// glReadPixels of the composition FBO, and hands it here; a worker thread
/// flips rows top-down and pushes it to NDIlib at the rate frames arrive.
/// Double buffering with drop-on-busy keeps the render thread unblocked.
/// </summary>
public sealed class NdiSender : IDisposable
{
    private const int MaxPending = 2;

    private readonly ILogger _logger;
    private readonly object _gate = new();
    private readonly string _name;

    private Thread? _thread;
    private volatile bool _stop;
    private volatile bool _enabled;

    private IntPtr _send;
    private IntPtr _ndiData;      // unmanaged BGRA buffer handed to NDIlib
    private int _ndiDataSize;
    private int _ndiW, _ndiH;
    private int _w, _h;            // dims of the pending submitted frame

    private byte[]?[] _pool = new byte[]?[MaxPending];
    private int _poolCount;
    private byte[]? _pending;
    private long _framesSent;
    private long _framesDropped;

    public NdiSender(ILogger logger, string? name = null)
    {
        _logger = logger;
        _name = string.IsNullOrWhiteSpace(name) ? "Vj_S0le_0" : name!;
    }

    public bool Enabled => _enabled;
    public string SenderName => _name;
    public string State => _send != IntPtr.Zero ? "sending" : _enabled ? "starting" : "off";
    public long FramesSent => _framesSent;

    public void SetEnabled(bool enabled)
    {
        if (_enabled == enabled) return;
        _enabled = enabled;
        if (enabled)
        {
            _stop = false;
            _thread ??= new Thread(Worker) { IsBackground = true, Name = "ndi-send" };
            if (!_thread.IsAlive) _thread.Start();
            _logger.Info($"[NDI] send enabled as '{_name}'");
        }
        else
        {
            _logger.Info($"[NDI] send disabled (sent={_framesSent} dropped={_framesDropped})");
        }
    }

    /// <summary>Render-thread: rent a BGRA buffer sized w*h*4, or null when busy.</summary>
    public byte[]? TryRentFrame(int w, int h)
    {
        if (!_enabled || w < 16 || h < 16) return null;
        var size = w * h * 4;
        lock (_gate)
        {
            for (var i = 0; i < _pool.Length; i++)
            {
                var b = _pool[i];
                if (b != null && b.Length >= size) { _pool[i] = null; _poolCount--; return b; }
            }
            if (_poolCount >= MaxPending) return null;
            _poolCount++;
            return new byte[size];
        }
    }

    /// <summary>Render-thread: hand a filled buffer to the sender (takes ownership).</summary>
    public void SubmitFrame(byte[] bgra, int w, int h)
    {
        if (!_enabled) { ReturnFrame(bgra); return; }
        lock (_gate)
        {
            if (_pending != null)
            {
                // Latest-wins: drop the older pending frame back to the pool.
                _framesDropped++;
                ReturnBufferLocked(_pending);
            }
            _pending = bgra;
            _w = w;
            _h = h;
            Monitor.Pulse(_gate);
        }
    }

    /// <summary>Render-thread: return an unused rented buffer.</summary>
    public void ReturnFrame(byte[] bgra)
    {
        lock (_gate) ReturnBufferLocked(bgra);
    }

    private void ReturnBufferLocked(byte[] b)
    {
        for (var i = 0; i < _pool.Length; i++)
            if (_pool[i] == null) { _pool[i] = b; _poolCount++; return; }
        // Pool full — drop the allocation; GC handles it.
    }

    private void Worker()
    {
        try
        {
            if (!NdiInterop.Initialize())
            {
                _logger.Warn("[NDI] send: runtime not found");
                return;
            }
            _send = NdiInterop.SendCreate(_name);
            if (_send == IntPtr.Zero)
            {
                _logger.Warn("[NDI] send: NDIlib_send_create failed");
                return;
            }
            _logger.Info($"[NDI] send ready '{_name}' -> visible as '{Environment.MachineName} ({_name})'");

            var frame = new NdiInterop.NdiVideoFrameV2
            {
                FourCC = NdiInterop.FourCC_BGRA,
                frame_rate_N = 60000,
                frame_rate_D = 1001,
                frame_format_type = 1, // progressive
                timecode = NdiInterop.TimecodeSynthesize,
                p_metadata = IntPtr.Zero,
                timestamp = 0
            };

            while (!_stop)
            {
                byte[]? buf;
                int w, h;
                lock (_gate)
                {
                    while (_pending == null && !_stop) Monitor.Wait(_gate, 500);
                    buf = _pending;
                    _pending = null;
                    w = _w;
                    h = _h;
                }
                if (buf == null || w <= 0 || h <= 0) continue;
                if (!_enabled) { ReturnFrame(buf); continue; }

                try
                {
                    EnsureNdiBuffer(w, h);
                    if (_ndiData == IntPtr.Zero) { ReturnFrame(buf); continue; }
                    FlipRows(buf, w, h);
                    frame.xres = w;
                    frame.yres = h;
                    frame.p_data = _ndiData;
                    frame.line_stride_in_bytes = w * 4;
                    NdiInterop.NDIlib_send_send_video_v2(_send, ref frame);
                    _framesSent++;
                }
                catch (Exception ex)
                {
                    _logger.Warn($"[NDI] send frame failed: {ex.Message}");
                }
                finally
                {
                    ReturnFrame(buf);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.Warn($"[NDI] send worker failed: {ex.Message}");
        }
        finally
        {
            if (_send != IntPtr.Zero)
            {
                NdiInterop.SendDestroy(_send);
                _send = IntPtr.Zero;
            }
            if (_ndiData != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(_ndiData);
                _ndiData = IntPtr.Zero;
                _ndiDataSize = 0;
            }
        }
    }

    private void EnsureNdiBuffer(int w, int h)
    {
        var size = w * h * 4;
        if (_ndiDataSize >= size && _ndiW == w && _ndiH == h) return;
        if (_ndiData != IntPtr.Zero) Marshal.FreeHGlobal(_ndiData);
        _ndiData = Marshal.AllocHGlobal(size);
        _ndiDataSize = size;
        _ndiW = w;
        _ndiH = h;
    }

    /// <summary>GL readPixels is bottom-up; NDI expects top-down — flip rows.</summary>
    private unsafe void FlipRows(byte[] src, int w, int h)
    {
        var row = w * 4;
        var dst = (byte*)_ndiData;
        fixed (byte* s = src)
        {
            for (var y = 0; y < h; y++)
                Buffer.MemoryCopy(s + (h - 1 - y) * row, dst + y * row, row, row);
        }
    }

    public void Dispose()
    {
        _enabled = false;
        _stop = true;
        lock (_gate) Monitor.PulseAll(_gate);
        var t = _thread;
        if (t != null && t.IsAlive && !t.Join(2000))
            _logger.Warn("[NDI] send thread did not stop");
        _thread = null;
        _stop = false;
    }
}
