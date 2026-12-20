using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using Vj_S0le_0.Core;
using Windows.Devices.Enumeration;
using Windows.Graphics.Imaging;
using Windows.Media.Capture;
using Windows.Media.Capture.Frames;
using Windows.Media.MediaProperties;
using Windows.Storage.Streams;

namespace Vj_S0le_0.Media;

// IMemoryBufferByteAccess (docs.microsoft.com/windows/apps/develop/camera/
// process-media-frames-with-mediaframereader): acesso direto ao buffer do
// frame sem passar pelo marshal do DataReader/CopyTo.
[ComImport]
[Guid("905a0fef-bc53-11df-8c49-001e4fc686da")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMemoryBufferByteAccess
{
    void GetBuffer(out IntPtr buffer, out uint capacity);
}

public sealed class WebcamMediaSource : IMediaSource
{
    private readonly ILogger _logger;
    private readonly object _frameGate = new();
    private MediaCapture? _capture;
    private MediaFrameReader? _reader;
    private byte[]? _latest;
    private int _w, _h;
    private bool _newFrame;
    private bool _opening;
    private DateTimeOffset _lastFrameAt = DateTimeOffset.MinValue;
    private int _frameErrors;
    private int _missingBitmaps;
    private int _bufferCopyWarns;
    private long _frameCount;
    private DateTimeOffset _frameCapturedAt = DateTimeOffset.MinValue;
    private DateTimeOffset _lastOpenAttempt = DateTimeOffset.MinValue;
    private int _openAttempts;
    // True device OFF: set by Close(), cleared only by an explicit Open().
    // Update()/TryOpen must never resurrect a stopped camera, and an
    // OpenAsync that is still in flight when OFF is pressed must stand down
    // instead of finishing the boot and turning the camera back on.
    private volatile bool _stopped;

    public WebcamMediaSource(string id, string uri, ILogger logger)
    {
        Id = id;
        Uri = uri;
        _logger = logger;
    }

    public string Id { get; }
    public string Uri { get; }
    public MediaSourceKind Kind => MediaSourceKind.Webcam;
    public MediaSourceState State { get; private set; } = MediaSourceState.Unloaded;
    public string? LastError { get; private set; }
    public int Width => _w;
    public int Height => _h;
    public byte[]? PixelsBgra { get { lock (_frameGate) return _latest; } }
    public bool HasNewFrame { get { lock (_frameGate) return _newFrame; } }

    public void Open()
    {
        _stopped = false;
        TryOpen(force: true);
    }

    private void TryOpen(bool force)
    {
        if (_stopped) return;
        if (_opening) return;
        if (!force && State != MediaSourceState.Faulted && State != MediaSourceState.Missing && State != MediaSourceState.Unloaded) return;
        var now = DateTimeOffset.UtcNow;
        if (!force && now - _lastOpenAttempt < TimeSpan.FromSeconds(5)) return;
        _lastOpenAttempt = now;
        _opening = true;
        State = MediaSourceState.Loading;
        _openAttempts++;
        _logger.Info($"[Media] Webcam open attempt {_openAttempts}: {Uri}");
        _ = OpenAsync();
    }

    private async Task OpenAsync()
    {
        try
        {
            CleanupCapture();
            var capture = new MediaCapture();
            // Cpu is required here, and this was the bug behind a black output.
            // With Auto the driver leaves frames in GPU memory, so every arrival
            // carries a VideoMediaFrame whose SoftwareBitmap is null: the reader
            // fired ~38 times in 3s and produced nothing to draw. Measured on
            // this camera: Auto -> 0 bitmaps / 38 frames, Cpu -> 37 bitmaps /
            // 37 frames. Shared read-only lets the sensor be observed instead of
            // seized, which is what let the Kinect coexist with it.
            var settings = new MediaCaptureInitializationSettings
            {
                StreamingCaptureMode = StreamingCaptureMode.Video,
                MemoryPreference = MediaCaptureMemoryPreference.Cpu,
                SharingMode = MediaCaptureSharingMode.SharedReadOnly
            };
            var deviceId = await ResolveDeviceIdAsync();
            if (!string.IsNullOrEmpty(deviceId)) settings.VideoDeviceId = deviceId;
            await capture.InitializeAsync(settings);
            _capture = capture;
            if (_stopped) { CleanupCapture(); return; }
            capture.Failed += Capture_Failed;
            _logger.Info($"[Webcam] initialized device='{(deviceId ?? "default")}' sources={capture.FrameSources.Count}");

            var frameSource = capture.FrameSources.Values.FirstOrDefault(s =>
                s.Info.SourceKind == MediaFrameSourceKind.Color) ?? capture.FrameSources.Values.FirstOrDefault();
            if (frameSource == null)
                throw new InvalidOperationException("No webcam frame source found");

            // Format selection is deliberately NOT done here. SetFormatAsync
            // stops and restarts the source behind the camera's back, and the
            // source then reports MF_E_INVALIDREQUEST (0xC00D3E82, "cannot go
            // from interrupted to paused") -- measured on this host, with a
            // permanent black output. The reader delivers the source's own
            // native format, which is the one the driver is willing to stream.
            // Ask for the subtype the source already streams instead of forcing
            // Bgra8. Forcing a conversion makes the driver insert a colour
            // converter, and that converter is what raises MF_E_INVALIDREQUEST
            // here (measured: the failure lands exactly between
            // CreateFrameReaderAsync and StartAsync). Conversion to Bgra8 still
            // happens in Reader_FrameArrived, in software, where we control it.
            var nativeSubtype = frameSource.CurrentFormat?.Subtype ?? MediaEncodingSubtypes.Bgra8;
            _logger.Info($"[Webcam] source '{frameSource.Info.Id}' native={nativeSubtype} " +
                         $"formats={frameSource.SupportedFormats.Count}");
            var reader = await capture.CreateFrameReaderAsync(frameSource, nativeSubtype);
            if (_stopped) { CleanupCapture(); return; }
            reader.FrameArrived += Reader_FrameArrived;
            _reader = reader;
            _logger.Info($"[Webcam] reader created, starting");
            var status = await reader.StartAsync();
            _logger.Info($"[Webcam] StartAsync -> {status}");
            if (status != MediaFrameReaderStartStatus.Success)
                throw new InvalidOperationException($"FrameReader start failed: {status}");
            if (_stopped) { CleanupCapture(); return; }

            var wasDown = _downSince != DateTimeOffset.MinValue;
            State = MediaSourceState.Ready;
            LastError = null;
            if (wasDown)
            {
                MarkUp();
                _logger.Info($"[Media] Webcam recovered after {RecoveryCount} attempt(s)");
            }
            _logger.Info($"[Media] Webcam ready: {frameSource.Info.DeviceInformation?.Name ?? "default"}");
        }
        catch (Exception ex)
        {
            State = MediaSourceState.Faulted;
            LastError = ex.Message;
            FaultCount++;
            MarkDown(ex.Message);
            _logger.Warn($"[Media] Webcam unavailable: {ex.Message}");
            CleanupCapture();
        }
        finally
        {
            _opening = false;
        }
    }

    private async Task<string?> ResolveDeviceIdAsync()
    {
        // "webcam:" / "webcam:default" -> system default camera.
        // "webcam:0", "webcam:1"      -> camera index (enumeration order).
        // "webcam:EOS"                -> first device whose name contains the text.
        var spec = Uri.StartsWith("webcam:", StringComparison.OrdinalIgnoreCase)
            ? Uri.Substring("webcam:".Length).Trim()
            : string.Empty;
        if (spec.Length == 0 || spec.Equals("default", StringComparison.OrdinalIgnoreCase))
            return null;

        try
        {
            var devices = await DeviceInformation.FindAllAsync(DeviceClass.VideoCapture);
            if (devices.Count == 0) return null;

            if (int.TryParse(spec, out var index))
            {
                if (index >= 0 && index < devices.Count) return devices[index].Id;
                _logger.Warn($"[Media] Webcam index {index} out of range (devices={devices.Count}); using default");
                return null;
            }

            var match = devices.FirstOrDefault(d =>
                !string.IsNullOrEmpty(d.Name) && d.Name.Contains(spec, StringComparison.OrdinalIgnoreCase));
            if (match != null)
            {
                _logger.Info($"[Media] Webcam selected by name: {match.Name}");
                return match.Id;
            }
            _logger.Warn($"[Media] Webcam '{spec}' not found; using default");
        }
        catch (Exception ex)
        {
            _logger.Warn($"[Media] Webcam enumeration failed: {ex.Message}");
        }
        return null;
    }

    /// <summary>Names of all video capture devices, in enumeration order.</summary>
    public static async Task<string[]> ListDevicesAsync()
    {
        var devices = await DeviceInformation.FindAllAsync(DeviceClass.VideoCapture);
        return devices.Select((d, i) => $"{i}:{d.Name ?? "unnamed"}").ToArray();
    }

    /// <summary>How many times capture failed (unplugged, driver reset).</summary>
    public int FaultCount { get; private set; }

    /// <summary>How many times the source came back to Ready after a failure.</summary>
    public int RecoveryCount { get; private set; }

    /// <summary>Total seconds spent in Faulted/Missing and unable to deliver frames.</summary>
    public double DowntimeSeconds { get; private set; }

    private DateTimeOffset _downSince = DateTimeOffset.MinValue;

    private void MarkDown(string reason)
    {
        if (_downSince == DateTimeOffset.MinValue) _downSince = DateTimeOffset.UtcNow;
        if (State != MediaSourceState.Faulted && State != MediaSourceState.Missing) return;
        _logger.Warn($"[Media] Webcam down: {reason}");
    }

    private void MarkUp()
    {
        if (_downSince != DateTimeOffset.MinValue)
        {
            DowntimeSeconds += (DateTimeOffset.UtcNow - _downSince).TotalSeconds;
            _downSince = DateTimeOffset.MinValue;
            if (RecoveryCount >= 0) RecoveryCount++;
        }
    }

    private void Capture_Failed(MediaCapture sender, MediaCaptureFailedEventArgs errorEventArgs)
    {
        State = MediaSourceState.Faulted;
        LastError = errorEventArgs.Message;
        FaultCount++;
        MarkDown($"code={errorEventArgs.Code} {errorEventArgs.Message}");
        _logger.Warn($"[Media] Webcam failed: {errorEventArgs.Code} {errorEventArgs.Message}");

        // NEVER clean up from inside this callback. Unsubscribing a WinRT event
        // from its own handler faults the interop layer (measured: Fatal error
        // 0xC0000005 in EventSource.UnsubscribeFromNative), which is how the
        // whole app died. CleanupCapture is also a no-op here anyway: the
        // handler only fires while _capture is alive, and the assignment below
        // releases it once no callback is using it.
        _failedCapture = sender;
        _compactPending = true;
    }

    /// <summary>Capture that raised Failed, disposed on the next Update, outside the callback.</summary>
    private MediaCapture? _failedCapture;
    private volatile bool _compactPending;

    private void Reader_FrameArrived(MediaFrameReader sender, MediaFrameArrivedEventArgs args)
    {
        // Close() sets _stopped before CleanupCapture() tears the reader down.
        // A callback already queued on the reader thread can still arrive after
        // the frame/buffer was disposed: marshalling it faulted the CLR here
        // (Fatal error 0x80131506 in WindowsRuntimeBufferExtensions.CopyTo,
        // reproduced twice after the webcam smoke restored its scene). Stand
        // down before touching any WinRT object.
        if (_stopped) return;
        try
        {
            using var frame = sender.TryAcquireLatestFrame();
            var vmf = frame?.VideoMediaFrame;
            SoftwareBitmap? softwareBitmap = vmf?.SoftwareBitmap;
            var disposeBitmap = false;
            if (softwareBitmap == null)
            {
                // Some cameras/drivers ignore Cpu memory preference and hand frames
                // as GPU surfaces with no SoftwareBitmap. Copy the surface to CPU.
                var surface = vmf?.Direct3DSurface;
                if (surface != null)
                {
                    try
                    {
                        softwareBitmap = SoftwareBitmap.CreateCopyFromSurfaceAsync(surface).AsTask().GetAwaiter().GetResult();
                        disposeBitmap = true;
                    }
                    catch (Exception ex)
                    {
                        if (_frameErrors++ <= 3)
                            _logger.Warn($"[Media] Webcam surface->bitmap failed: {ex.GetType().Name}: {ex.Message}");
                        return;
                    }
                }
                else
                {
                    // EOS Webcam Utility (and some virtual cameras) deliver YUV as a
                    // BufferMediaFrame (e.g. I420) with no SoftwareBitmap/surface.
                    // Decode the buffer to BGRA ourselves so the image reaches output.
                    if (frame?.BufferMediaFrame != null && TryConvertBufferToBgra(frame, out var bbuf, out var bw, out var bh))
                    {
                        PublishFrame(bbuf, bw, bh);
                        return;
                    }
                    if (_missingBitmaps++ == 0)
                    {
                        var hasVmf = vmf != null;
                        var hasBuf = frame?.BufferMediaFrame != null;
                        var fmt = frame?.Format?.Subtype ?? "?";
                        _logger.Warn($"[Media] Webcam frame no bitmap/surface (vmf={hasVmf} buffer={hasBuf} fmt={fmt} sourceKind={frame?.SourceKind})");
                    }
                    return;
                }
            }

            SoftwareBitmap converted = softwareBitmap;
            var disposeConverted = false;
            if (softwareBitmap.BitmapPixelFormat != BitmapPixelFormat.Bgra8 || softwareBitmap.BitmapAlphaMode != BitmapAlphaMode.Premultiplied)
            {
                converted = SoftwareBitmap.Convert(softwareBitmap, BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);
                disposeConverted = true;
            }

            try
            {
                var w = converted.PixelWidth;
                var h = converted.PixelHeight;
                var buf = new byte[w * h * 4];
                converted.CopyToBuffer(buf.AsBuffer());
                PublishFrame(buf, w, h);
            }
            finally
            {
                if (disposeConverted) converted.Dispose();
                if (disposeBitmap) softwareBitmap.Dispose();
            }
        }
        catch (Exception ex)
        {
            _frameErrors++;
            if (_frameErrors <= 3)
                _logger.Warn($"[Media] Webcam frame error #{_frameErrors}: {ex.GetType().Name}: {ex.Message}");
        }
    }

    private void PublishFrame(byte[] buf, int w, int h)
    {
        var capturedAt = DateTimeOffset.UtcNow;
        lock (_frameGate)
        {
            _latest = buf;
            _w = w;
            _h = h;
            _newFrame = true;
            _frameCapturedAt = capturedAt;
            _lastFrameAt = capturedAt;
            _frameCount++;
        }
    }

    private bool TryConvertBufferToBgra(MediaFrameReference frame, out byte[] bgra, out int w, out int h)
    {
        bgra = Array.Empty<byte>();
        w = 0;
        h = 0;
        var bufferFrame = frame.BufferMediaFrame;
        if (bufferFrame == null) return false;
        var vf = frame.Format?.VideoFormat;
        w = (int)(vf?.Width ?? 0);
        h = (int)(vf?.Height ?? 0);
        if (w <= 0 || h <= 0) return false;
        var buffer = bufferFrame.Buffer;
        if (buffer == null) return false;
        byte[]? data;
        try
        {
            // IMemoryBufferByteAccess + Marshal.Copy (padrão do sample oficial
            // CameraGetPreviewFrame). Nem CopyTo nem DataReader.ReadBytes: os
            // dois caminhos WinRT faziam AV dentro do marshal quando a câmera
            // virtual (EOS/NDI) reciclava o IMFMediaBuffer — exceção fatal,
            // derrubava o processo inteiro ( crashes 0xC0000005 no event log).
            // IMemoryBufferByteAccess via QI COM manual: a projeção C#/WinRT
            // não faz cast de IBuffer para interfaces ComImport (InvalidCast),
            // então perguntamos o IID direto no IUnknown nativo.
            var access = GetByteAccess(buffer);
            if (access == null)
            {
                if (_bufferCopyWarns++ < 3) _logger.Warn("[Media] Webcam buffer frame: IMemoryBufferByteAccess QI falhou");
                return false;
            }
            data = CopyFrameBuffer(access, buffer.Length);
            if (data == null)
            {
                if (_bufferCopyWarns++ < 3) _logger.Warn("[Media] Webcam buffer frame: copy returned null");
                return false;
            }
        }
        catch (Exception ex)
        {
            if (_bufferCopyWarns++ < 3)
                _logger.Warn($"[Media] Webcam buffer frame copy failed: {ex.GetType().Name}: {ex.Message}");
            return false;
        }
        var subtype = frame.Format?.Subtype ?? string.Empty;
        if (string.Equals(subtype, "I420", StringComparison.OrdinalIgnoreCase)
            || string.Equals(subtype, "IYUV", StringComparison.OrdinalIgnoreCase)
            || subtype.Contains("30323449", StringComparison.OrdinalIgnoreCase))
            return TryI420ToBgra(data, w, h, out bgra);
        if (string.Equals(subtype, "NV12", StringComparison.OrdinalIgnoreCase)
            || subtype.Contains("3231564E", StringComparison.OrdinalIgnoreCase))
            return TryNv12ToBgra(data, w, h, out bgra);
        if (string.Equals(subtype, "YUY2", StringComparison.OrdinalIgnoreCase)
            || subtype.Contains("32595559", StringComparison.OrdinalIgnoreCase))
            return TryYuy2ToBgra(data, w, h, out bgra);
        // NDI virtual cameras (NDI Webcam Video 1-4) deliver packed 4:2:2 as
        // UYVY — {59565955-...} is its Media Foundation subtype GUID.
        if (string.Equals(subtype, "UYVY", StringComparison.OrdinalIgnoreCase)
            || subtype.Contains("59565955", StringComparison.OrdinalIgnoreCase))
            return TryUyvyToBgra(data, w, h, out bgra);
        return false;
    }

    private static readonly Guid ByteAccessIid = new("905a0fef-bc53-11df-8c49-001e4fc686da");

    private static IMemoryBufferByteAccess? GetByteAccess(IBuffer buffer)
    {
        var punk = Marshal.GetIUnknownForObject(buffer);
        try
        {
            if (Marshal.QueryInterface(punk, ByteAccessIid, out var ppv) != 0 || ppv == IntPtr.Zero)
                return null;
            try
            {
                return (IMemoryBufferByteAccess)Marshal.GetTypedObjectForIUnknown(ppv, typeof(IMemoryBufferByteAccess));
            }
            finally { Marshal.Release(ppv); }
        }
        finally { Marshal.Release(punk); }
    }

    private static byte[]? CopyFrameBuffer(IMemoryBufferByteAccess byteAccess, uint bufferLength)
    {
        byteAccess.GetBuffer(out var ptr, out var capacity);
        var length = (long)Math.Min(bufferLength, capacity);
        if (length <= 0 || length > int.MaxValue || ptr == IntPtr.Zero) return null;
        var data = new byte[(int)length];
        Marshal.Copy(ptr, data, 0, (int)length);
        return data;
    }

    // UYVY: per 4-byte pair the order is U,Y0,V,Y1 (chroma shared by both
    // pixels) — the inverse siting of YUY2's Y0,U,Y1,V.
    private static bool TryUyvyToBgra(byte[] data, int w, int h, out byte[] bgra)
    {
        bgra = Array.Empty<byte>();
        var frameSize = w * h * 2;
        if (data.Length < frameSize) return false;
        bgra = new byte[w * h * 4];
        for (var y = 0; y < h; y++)
        {
            var srcRow = y * w * 2;
            var dstRow = y * w * 4;
            for (var x = 0; x < w; x += 2)
            {
                var s = srcRow + x * 2;
                var u = data[s];
                var y0 = data[s + 1];
                var v = data[s + 2];
                var y1 = data[s + 3];
                YuvToBgra(y0, u, v, bgra, dstRow + x * 4);
                if (x + 1 < w)
                    YuvToBgra(y1, u, v, bgra, dstRow + (x + 1) * 4);
            }
        }
        return true;
    }

    private static bool TryI420ToBgra(byte[] data, int w, int h, out byte[] bgra)
    {
        bgra = Array.Empty<byte>();
        var ySize = w * h;
        var uvSize = (w / 2) * (h / 2);
        if (data.Length < ySize + uvSize * 2) return false;
        bgra = new byte[ySize * 4];
        var uOff = ySize;
        var vOff = ySize + uvSize;
        var halfW = w / 2;
        for (var y = 0; y < h; y++)
        {
            var yRow = y * w;
            var uvRow = (y / 2) * halfW;
            var dstRow = y * w * 4;
            for (var x = 0; x < w; x++)
            {
                var uv = uvRow + (x / 2);
                YuvToBgra(data[yRow + x], data[uOff + uv], data[vOff + uv], bgra, dstRow + x * 4);
            }
        }
        return true;
    }

    private static bool TryNv12ToBgra(byte[] data, int w, int h, out byte[] bgra)
    {
        bgra = Array.Empty<byte>();
        var ySize = w * h;
        if (data.Length < ySize + (w * h / 2)) return false;
        bgra = new byte[ySize * 4];
        var uvOff = ySize;
        for (var y = 0; y < h; y++)
        {
            var yRow = y * w;
            var uvRow = uvOff + (y / 2) * w;
            var dstRow = y * w * 4;
            for (var x = 0; x < w; x++)
            {
                var uv = uvRow + (x & ~1);
                YuvToBgra(data[yRow + x], data[uv], data[uv + 1], bgra, dstRow + x * 4);
            }
        }
        return true;
    }

    private static bool TryYuy2ToBgra(byte[] data, int w, int h, out byte[] bgra)
    {
        bgra = Array.Empty<byte>();
        var frameSize = w * h * 2;
        if (data.Length < frameSize) return false;
        bgra = new byte[w * h * 4];
        for (var y = 0; y < h; y++)
        {
            var srcRow = y * w * 2;
            var dstRow = y * w * 4;
            for (var x = 0; x < w; x += 2)
            {
                var s = srcRow + x * 2;
                var y0 = data[s];
                var u = data[s + 1];
                var y1 = data[s + 2];
                var v = data[s + 3];
                YuvToBgra(y0, u, v, bgra, dstRow + x * 4);
                if (x + 1 < w)
                    YuvToBgra(y1, u, v, bgra, dstRow + (x + 1) * 4);
            }
        }
        return true;
    }

    private static void YuvToBgra(byte y, byte u, byte v, byte[] dst, int i)
    {
        var c = y - 16;
        var d = u - 128;
        var e = v - 128;
        if (c < 0) c = 0;
        var r = (298 * c + 409 * e + 128) >> 8;
        var g = (298 * c - 100 * d - 208 * e + 128) >> 8;
        var b = (298 * c + 516 * d + 128) >> 8;
        dst[i] = (byte)(b < 0 ? 0 : (b > 255 ? 255 : b));
        dst[i + 1] = (byte)(g < 0 ? 0 : (g > 255 ? 255 : g));
        dst[i + 2] = (byte)(r < 0 ? 0 : (r > 255 ? 255 : r));
        dst[i + 3] = 255;
    }

    public void Update(double deltaTime)
    {
        if (_compactPending)
        {
            _compactPending = false;
            var dead = _failedCapture;
            _failedCapture = null;
            if (dead != null)
            {
                // Outside the Failed callback, so CsWinRT's event bookkeeping is
                // not mutating while it is dispatching to us.
                try { dead.Failed -= Capture_Failed; } catch { }
                try { dead.Dispose(); } catch { }
            }
            if (_capture == null)
            {
                lock (_frameGate) { _newFrame = false; }
            }
        }

        if (_stopped) return;
        if (State == MediaSourceState.Faulted || State == MediaSourceState.Missing)
            TryOpen(force: false);
    }

    public byte[]? ConsumeFrame()
    {
        lock (_frameGate)
        {
            if (!_newFrame) return null;
            _newFrame = false;
            RecordConsumeLatency(DateTimeOffset.UtcNow - _frameCapturedAt);
            return _latest;
        }
    }

    private readonly List<double> _consumeLatencyMs = new(256);

    private void RecordConsumeLatency(TimeSpan age)
    {
        if (_consumeLatencyMs.Count >= 600) _consumeLatencyMs.RemoveAt(0);
        _consumeLatencyMs.Add(age.TotalMilliseconds);
    }

    /// <summary>
    /// Capture -> consume latency percentiles in ms: how long a webcam frame
    /// waited before the render loop picked it up. This is the real lag the
    /// operator feels; FPS alone never reveals it.
    /// </summary>
    public (double P50, double P95, int Samples) GetConsumeLatencyStats()
    {
        lock (_frameGate)
        {
            if (_consumeLatencyMs.Count == 0) return (0, 0, 0);
            var sorted = _consumeLatencyMs.OrderBy(v => v).ToArray();
            double Pct(double q) => sorted[Math.Clamp((int)Math.Round((sorted.Length - 1) * q), 0, sorted.Length - 1)];
            return (Pct(0.50), Pct(0.95), sorted.Length);
        }
    }

    /// <summary>Seconds since the last delivered frame (0 before the first one).</summary>
    public double SecondsSinceLastFrame =>
        _lastFrameAt == DateTimeOffset.MinValue
            ? -1
            : (DateTimeOffset.UtcNow - _lastFrameAt).TotalSeconds;

    public void Close()
    {
        _stopped = true;
        CleanupCapture();
        State = MediaSourceState.Unloaded;
    }

    private void CleanupCapture()
    {
        try
        {
            if (_reader != null)
            {
                // Microsoft Learn teardown order: StopAsync first, then
                // unsubscribe and dispose. Unsubscribing first left an in-flight
                // FrameArrived callback holding a buffer whose reader was already
                // disposed -> CLR fatal error (0x80131506). The callback also
                // stands down on _stopped; the longer wait covers callbacks
                // queued just before Close() ran.
                try { _reader.StopAsync().AsTask().Wait(2000); } catch { }
                _reader.FrameArrived -= Reader_FrameArrived;
                _reader.Dispose();
                _reader = null;
            }
        }
        catch { }
        try
        {
            if (_capture != null)
            {
                _capture.Failed -= Capture_Failed;
                _capture.Dispose();
                _capture = null;
            }
        }
        catch { }
        lock (_frameGate) { _newFrame = false; }
    }

    public void Dispose() => Close();
}
