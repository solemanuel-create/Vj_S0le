using System;
using System.Linq;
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

public sealed class WebcamMediaSource : IMediaSource, INv12Source, IPointCloudSource
{
    private readonly ILogger _logger;
    private readonly object _frameGate = new();
    private MediaCapture? _capture;
    private MediaFrameReader? _reader;
    private byte[]? _latest;
    private byte[]? _latestY;
    private byte[]? _latestUv;
    private volatile bool _isNv12;
    private volatile bool _usesBt709;
    private volatile bool _usesFullRange;
    private int _w, _h;
    private bool _newFrame;
    private bool _opening;
    private DateTimeOffset _lastFrameAt = DateTimeOffset.MinValue;
    private int _frameErrors;
    private int _missingBitmaps;
    private long _frameCount;
    private DateTimeOffset _frameCapturedAt = DateTimeOffset.MinValue;
    private DateTimeOffset _lastOpenAttempt = DateTimeOffset.MinValue;
    private int _openAttempts;
    // True device OFF: set by Close(), cleared only by an explicit Open().
    // Update()/TryOpen must never resurrect a stopped camera, and an
    // OpenAsync that is still in flight when OFF is pressed must stand down
    // instead of finishing the boot and turning the camera back on.
    private volatile bool _stopped;

    public string Id { get; }
    public string Uri { get; }
    public MediaSourceKind Kind => MediaSourceKind.Webcam;
    public MediaSourceState State { get; private set; } = MediaSourceState.Unloaded;
    public string? LastError { get; private set; }
    public int Width => _w;
    public int Height => _h;
    public byte[]? PixelsBgra
    {
        get
        {
            lock (_frameGate)
            {
                if (_latest != null || !_isNv12 || _latestY == null || _latestUv == null) return _latest;
                return ConvertNv12Locked();
            }
        }
    }
    public bool HasNewFrame { get { lock (_frameGate) return _newFrame; } }
    public bool HasFrame
    {
        get { lock (_frameGate) return _latest != null || (_isNv12 && _latestY != null); }
    }

    // INv12Source: entrega Y/UV direto para o shader NV12 do RenderModule.
    // SoftwareBitmap.Convert para Bgra8 custava ~54ms/frame a 720p (medido
    // com HD User Facing); copiar NV12 cru custa ~3ms e a conversao de cor
    // vai para a GPU. PixelsBgra/ConsumeFrame seguem funcionando via
    // conversao preguicosa em software 601/709 full/limited.
    public bool IsNv12 => _isNv12;
    public bool UsesBt709 => _usesBt709;
    public bool UsesFullRange => _usesFullRange;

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
        var spec = _deviceSpec;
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

    // :pointcloud mode — same BGRA frames, but the renderer reads a
    // synthesized point list (luminance-as-depth) instead of a texture.
    private readonly bool _pointCloud;
    private byte[]? _pointVerts;
    private int _pointCount;
    private byte[]? _pcBuf;
    private byte[]? _pcSpare;

    // Frame buffer pool. Antes cada frame alocava new byte[w*h*4] (~3.7MB
    // a 720p, ~8.3MB a 1080p) x30fps = ~110-250MB/s de lixo -> GC gen2
    // constante -> os dt_ms 100-230ms do [PERF]. Com 4 slots o buffer
    // publicado só volta a ser preenchido depois de ~4 publishes (~130ms
    // a 30fps) — margem de ~40x sobre o upload GL (~3ms), então o renderer
    // nunca lê um frame rasgado na pratica.
    private const int FrameBufferCount = 4;
    private byte[][]? _framePool;
    private int _frameFillIdx = -1;
    private byte[]? _rawFrameBuf; // pooled packed-YUV bytes (tamanho exato do formato)
    // Pool dos planos NV12 (4 slots, mesma margem do pool BGRA). O scratch
    // e' o destino unico do SoftwareBitmap.CopyToBuffer (Y+UV contiguos).
    private byte[][]? _nvYPlanes;
    private byte[][]? _nvUvPlanes;
    private int _nvFillIdx = -1;
    private byte[]? _nv12RawScratch;
    private int _nv12Fallbacks;
    private int _nv12DirectLogged;

    public WebcamMediaSource(string id, string uri, ILogger logger)
    {
        Id = id;
        Uri = uri;
        _logger = logger;
        var spec = uri.StartsWith("webcam:", StringComparison.OrdinalIgnoreCase)
            ? uri.Substring("webcam:".Length).Trim()
            : string.Empty;
        if (spec.EndsWith(":pointcloud", StringComparison.OrdinalIgnoreCase))
        {
            _pointCloud = true;
            _deviceSpec = spec.Substring(0, spec.Length - ":pointcloud".Length).Trim();
        }
        else
        {
            _deviceSpec = spec;
        }
    }

    private readonly string _deviceSpec = "";

    /// <summary>True when the URI requested the synthesized point-cloud
    /// output (webcam:*:pointcloud).</summary>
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

    /// <summary>Capture that raised Failed — o teardown (StopAsync/Dispose)
    /// roda em background via CompactFailedCapture, nunca na render thread.</summary>
    private MediaCapture? _failedCapture;
    private volatile bool _compactPending;
    private int _compactBusy;

    private void CompactFailedCapture()
    {
        try
        {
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
        finally { Interlocked.Exchange(ref _compactBusy, 0); }
    }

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
                    }
                    catch (Exception ex)
                    {
                        if (_frameErrors++ <= 3)
                            _logger.Warn($"[Media] Webcam surface->bitmap failed: {ex.GetType().Name}: {ex.Message}");
                        return;
                    }
                    finally
                    {
                        // Mesma regra do SoftwareBitmap (MS Learn): o
                        // Direct3DSurface de VideoMediaFrame tem referencia
                        // forte propria e so' volta ao pool com Dispose
                        // explicito.
                        surface.Dispose();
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
            try
            {
                // Caminho NV12 direto (GPU YUV): evita o SoftwareBitmap.Convert
                // para Bgra8 (~54ms a 720p medido). So' para fonte de imagem (o
                // modo :pointcloud sintetiza a partir do BGRA).
                if (!_pointCloud && softwareBitmap.BitmapPixelFormat == BitmapPixelFormat.Nv12
                    && TryPublishNv12(softwareBitmap))
                    return;
                if (softwareBitmap.BitmapPixelFormat != BitmapPixelFormat.Bgra8 || softwareBitmap.BitmapAlphaMode != BitmapAlphaMode.Premultiplied)
                {
                    converted = SoftwareBitmap.Convert(softwareBitmap, BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);
                    disposeConverted = true;
                }
                var w = converted.PixelWidth;
                var h = converted.PixelHeight;
                var buf = RentBgra(w, h);
                converted.CopyToBuffer(buf.AsBuffer());
                PublishFrame(buf, w, h);
            }
            finally
            {
                // O SoftwareBitmap de VideoMediaFrame tem referencia forte
                // propria: o Dispose do MediaFrameReference NAO o libera. Sem
                // Dispose explicito os buffers so voltam ao pool quando o
                // finalizador do RCW roda num GC; com GCs raros o pool do
                // FrameReader esgota (~9 frames) e o FrameArrived para ate' o
                // proximo GC — medido: 9 frames por GC.Collect, tela congela
                // 10-15s e volta em rajada. MS Learn (Process media frames
                // with MediaFrameReader): "if the number of allocated bitmaps
                // or surfaces exceeds the maximum amount allowed by the
                // system, the flow of new frames will stop".
                if (disposeConverted) converted.Dispose();
                softwareBitmap.Dispose();
            }
        }
        catch (Exception ex)
        {
            _frameErrors++;
            if (_frameErrors <= 3)
                _logger.Warn($"[Media] Webcam frame error #{_frameErrors}: {ex.GetType().Name}: {ex.Message}");
        }
    }

    /// <summary>Reservou o proximo slot BGRA do pool (roda no callback do
    /// reader, serializado pelo WinRT). O slot so volta a ser entregue
    /// depois de FrameBufferCount publishes — o frame publicado em
    /// _latest nunca e reescrito enquanto o renderer ainda pode le-lo.</summary>
    private byte[] RentBgra(int w, int h)
    {
        lock (_frameGate) return RentBgraLocked(w, h);
    }

    private byte[] RentBgraLocked(int w, int h)
    {
        var need = w * h * 4;
        if (_framePool == null || _framePool[0].Length != need)
        {
            _framePool = new byte[FrameBufferCount][];
            for (var i = 0; i < FrameBufferCount; i++) _framePool[i] = new byte[need];
            _frameFillIdx = -1;
        }
        _frameFillIdx = (_frameFillIdx + 1) % FrameBufferCount;
        return _framePool[_frameFillIdx];
    }

    private void RentNv12Planes(int w, int h, out byte[] y, out byte[] uv)
    {
        var yNeed = w * h;
        var uvNeed = yNeed / 2;
        if (_nvYPlanes == null || _nvUvPlanes == null
            || _nvYPlanes[0].Length != yNeed || _nvUvPlanes[0].Length != uvNeed)
        {
            _nvYPlanes = new byte[FrameBufferCount][];
            _nvUvPlanes = new byte[FrameBufferCount][];
            for (var i = 0; i < FrameBufferCount; i++)
            {
                _nvYPlanes[i] = new byte[yNeed];
                _nvUvPlanes[i] = new byte[uvNeed];
            }
            _nvFillIdx = -1;
        }
        _nvFillIdx = (_nvFillIdx + 1) % FrameBufferCount;
        y = _nvYPlanes[_nvFillIdx];
        uv = _nvUvPlanes[_nvFillIdx];
    }

    private bool TryPublishNv12(SoftwareBitmap bitmap)
    {
        try
        {
            var w = bitmap.PixelWidth;
            var h = bitmap.PixelHeight;
            if (w < 2 || h < 2 || (w & 1) != 0 || (h & 1) != 0) return false;
            var ySize = w * h;
            var uvSize = ySize / 2;
            // Layout NV12 esperado pelo shader/UploadNv12: plano Y (w x h,
            // stride w) seguido do plano UV intercalado (w/2 x h/2, stride w)
            // em StartIndex == ySize. Qualquer layout diferente cai no
            // SoftwareBitmap.Convert BGRA de compatibilidade.
            using (var locked = bitmap.LockBuffer(BitmapBufferAccessMode.Read))
            {
                var planes = locked.GetPlaneCount();
                var layoutOk = planes >= 2;
                var yDesc = layoutOk ? locked.GetPlaneDescription(0) : default;
                var uvDesc = layoutOk ? locked.GetPlaneDescription(1) : default;
                if (!layoutOk
                    || yDesc.StartIndex != 0 || yDesc.Stride != w || yDesc.Width != w || yDesc.Height != h
                    || uvDesc.StartIndex != ySize || uvDesc.Stride != w || uvDesc.Width != w / 2 || uvDesc.Height != h / 2)
                {
                    if (_nv12Fallbacks++ == 0)
                        _logger.Warn($"[Media] Webcam NV12 com layout inesperado ({w}x{h} planos={planes}); usando Convert BGRA");
                    return false;
                }
            }
            var total = ySize + uvSize;
            if (_nv12RawScratch == null || _nv12RawScratch.Length != total)
                _nv12RawScratch = new byte[total];
            // CopyToBuffer copia Y+UV contiguos (~3ms a 720p) sem o Convert
            // WinRT (~54ms). Os planos do pool sao separados em Y/UV para o
            // UploadNv12 (GL_LUMINANCE + GL_LUMINANCE_ALPHA).
            bitmap.CopyToBuffer(_nv12RawScratch.AsBuffer());
            RentNv12Planes(w, h, out var y, out var uv);
            System.Buffer.BlockCopy(_nv12RawScratch, 0, y, 0, ySize);
            System.Buffer.BlockCopy(_nv12RawScratch, ySize, uv, 0, uvSize);
            PublishNv12(y, uv, w, h);
            return true;
        }
        catch (Exception ex)
        {
            if (_nv12Fallbacks++ < 3)
                _logger.Warn($"[Media] Webcam NV12 direto falhou, usando Convert BGRA: {ex.GetType().Name}: {ex.Message}");
            return false;
        }
    }

    private void PublishNv12(byte[] y, byte[] uv, int w, int h)
    {
        var capturedAt = DateTimeOffset.UtcNow;
        // Camera HD (>= 720p) entrega NV12 BT.709 limited (medido: 709 bateu
        // com o SoftwareBitmap.Convert; 601 dava erro de cor).
        var bt709 = w >= 960 || h >= 720;
        lock (_frameGate)
        {
            _latestY = y;
            _latestUv = uv;
            _latest = null;
            _isNv12 = true;
            _usesBt709 = bt709;
            _usesFullRange = false;
            _w = w;
            _h = h;
            _newFrame = true;
            _frameCapturedAt = capturedAt;
            _lastFrameAt = capturedAt;
            _frameCount++;
        }
        if (Interlocked.Exchange(ref _nv12DirectLogged, 1) == 0)
            _logger.Info($"[Media] Webcam NV12 direto: {w}x{h} bt709={bt709} full=False");
    }

    public bool TryConsumeNv12(out byte[] y, out byte[] uv)
    {
        lock (_frameGate)
        {
            if (!_isNv12 || !_newFrame || _latestY == null || _latestUv == null)
            {
                y = Array.Empty<byte>();
                uv = Array.Empty<byte>();
                return false;
            }
            _newFrame = false;
            RecordConsumeLatency(DateTimeOffset.UtcNow - _frameCapturedAt);
            y = _latestY;
            uv = _latestUv;
            return true;
        }
    }

    private byte[]? ConvertNv12Locked()
    {
        var w = _w;
        var h = _h;
        var y = _latestY;
        var uv = _latestUv;
        if (w <= 0 || h <= 0 || y == null || uv == null) return null;
        var ySize = w * h;
        if (y.Length < ySize || uv.Length < ySize / 2) return null;
        var bgra = RentBgraLocked(w, h);
        TryNv12PlanesToBgra(y, uv, w, h, bgra, _usesBt709, _usesFullRange);
        _latest = bgra;
        return bgra;
    }

    private void PublishFrame(byte[] buf, int w, int h)
    {
        var capturedAt = DateTimeOffset.UtcNow;
        lock (_frameGate)
        {
            _latest = buf;
            _latestY = null;
            _latestUv = null;
            _isNv12 = false;
            _usesBt709 = false;
            _usesFullRange = false;
            _w = w;
            _h = h;
            _newFrame = true;
            _frameCapturedAt = capturedAt;
            _lastFrameAt = capturedAt;
            _frameCount++;
            if (_pointCloud)
            {
                // Synthesize on the capture thread while the BGRA snapshot
                // is still owned here — double-buffered so the renderer
                // never sees a half-written record list.
                if (_pcBuf == null || _pcBuf.Length < PointCloudSynth.BufferSize)
                {
                    _pcBuf = new byte[PointCloudSynth.BufferSize];
                    _pcSpare = new byte[PointCloudSynth.BufferSize];
                }
                PointCloudSynth.Fill(_pcSpare!, buf, w, h);
                (_pcBuf, _pcSpare) = (_pcSpare, _pcBuf);
                _pointVerts = _pcBuf;
                _pointCount = PointCloudSynth.PointCount;
            }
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
        // bgra = slot do pool (sem alloc por frame); data = buffer cru
        // reaproveitado — o tamanho e' estavel por formato/resolucao,
        // entao so realoca quando muda.
        bgra = RentBgra(w, h);
        byte[] data;
        try
        {
            // DataReader.FromBuffer avoids the WindowsRuntimeBufferExtensions.CopyTo
            // path that faulted the CLR during shutdown. The frame is still alive
            // (using var in the callback) for the whole read.
            using var bufferReader = DataReader.FromBuffer(bufferFrame.Buffer);
            var length = bufferReader.UnconsumedBufferLength;
            if (length == 0 || length > int.MaxValue) return false;
            if (_rawFrameBuf == null || _rawFrameBuf.Length != (int)length)
                _rawFrameBuf = new byte[(int)length];
            data = _rawFrameBuf;
            bufferReader.ReadBytes(data);
        }
        catch { return false; }
        var subtype = frame.Format?.Subtype ?? string.Empty;
        var ok =
            (string.Equals(subtype, "I420", StringComparison.OrdinalIgnoreCase)
                || string.Equals(subtype, "IYUV", StringComparison.OrdinalIgnoreCase)
                || subtype.Contains("30323449", StringComparison.OrdinalIgnoreCase))
                && TryI420ToBgra(data, w, h, bgra)
            || (string.Equals(subtype, "NV12", StringComparison.OrdinalIgnoreCase)
                || subtype.Contains("3231564E", StringComparison.OrdinalIgnoreCase))
                && TryNv12ToBgra(data, w, h, bgra)
            || (string.Equals(subtype, "YUY2", StringComparison.OrdinalIgnoreCase)
                || subtype.Contains("32595559", StringComparison.OrdinalIgnoreCase))
                && TryYuy2ToBgra(data, w, h, bgra)
            // NDI virtual cameras (NDI Webcam Video 1-4) deliver packed 4:2:2 as
            // UYVY — {59565955-...} is its Media Foundation subtype GUID.
            || (string.Equals(subtype, "UYVY", StringComparison.OrdinalIgnoreCase)
                || subtype.Contains("59565955", StringComparison.OrdinalIgnoreCase))
                && TryUyvyToBgra(data, w, h, bgra);
        if (!ok) bgra = Array.Empty<byte>();
        return ok;
    }

    // UYVY: per 4-byte pair the order is U,Y0,V,Y1 (chroma shared by both
    // pixels) — the inverse siting of YUY2's Y0,U,Y1,V.
    private static bool TryUyvyToBgra(byte[] data, int w, int h, byte[] dst)
    {
        var frameSize = w * h * 2;
        if (data.Length < frameSize || dst.Length < w * h * 4) return false;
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
                YuvToBgra(y0, u, v, dst, dstRow + x * 4);
                if (x + 1 < w)
                    YuvToBgra(y1, u, v, dst, dstRow + (x + 1) * 4);
            }
        }
        return true;
    }

    private static bool TryI420ToBgra(byte[] data, int w, int h, byte[] dst)
    {
        var ySize = w * h;
        var uvSize = (w / 2) * (h / 2);
        if (data.Length < ySize + uvSize * 2 || dst.Length < ySize * 4) return false;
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
                YuvToBgra(data[yRow + x], data[uOff + uv], data[vOff + uv], dst, dstRow + x * 4);
            }
        }
        return true;
    }

    private static bool TryNv12ToBgra(byte[] data, int w, int h, byte[] dst)
    {
        var ySize = w * h;
        if (data.Length < ySize + (w * h / 2) || dst.Length < ySize * 4) return false;
        var uvOff = ySize;
        for (var y = 0; y < h; y++)
        {
            var yRow = y * w;
            var uvRow = uvOff + (y / 2) * w;
            var dstRow = y * w * 4;
            for (var x = 0; x < w; x++)
            {
                var uv = uvRow + (x & ~1);
                YuvToBgra(data[yRow + x], data[uv], data[uv + 1], dst, dstRow + x * 4);
            }
        }
        return true;
    }

    private static bool TryYuy2ToBgra(byte[] data, int w, int h, byte[] dst)
    {
        var frameSize = w * h * 2;
        if (data.Length < frameSize || dst.Length < w * h * 4) return false;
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
                YuvToBgra(y0, u, v, dst, dstRow + x * 4);
                if (x + 1 < w)
                    YuvToBgra(y1, u, v, dst, dstRow + (x + 1) * 4);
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

    // Conversao NV12 (planos separados Y/UV intercalado, UV stride w) para
    // BGRA usada por consumidores legados (Piano/Tracking/recording/smoke).
    // Coeficientes Q8 equivalentes as matrizes do shader NV12 do RenderModule.
    private static bool TryNv12PlanesToBgra(byte[] yPlane, byte[] uvPlane, int w, int h, byte[] dst,
        bool bt709, bool fullRange)
    {
        var ySize = w * h;
        if (yPlane.Length < ySize || uvPlane.Length < ySize / 2 || dst.Length < ySize * 4) return false;
        int yScale, rV, gU, gV, bU, yOffset, uvOffset;
        if (bt709)
        {
            if (fullRange) { yScale = 256; rV = 403; gU = -48; gV = -120; bU = 475; yOffset = 0; uvOffset = 128; }
            else { yScale = 298; rV = 459; gU = -55; gV = -136; bU = 541; yOffset = 16; uvOffset = 128; }
        }
        else
        {
            if (fullRange) { yScale = 256; rV = 359; gU = -88; gV = -183; bU = 454; yOffset = 0; uvOffset = 128; }
            else { yScale = 298; rV = 409; gU = -100; gV = -208; bU = 516; yOffset = 16; uvOffset = 128; }
        }
        for (var y = 0; y < h; y++)
        {
            var yRow = y * w;
            var uvRow = (y >> 1) * w;
            var dstRow = yRow * 4;
            for (var x = 0; x < w; x++)
            {
                var uv = uvRow + (x & ~1);
                var c = yPlane[yRow + x] - yOffset;
                var d = uvPlane[uv] - uvOffset;
                var e = uvPlane[uv + 1] - uvOffset;
                var yy = yScale * c + 128;
                var r = (yy + rV * e) >> 8;
                var g = (yy + gU * d + gV * e) >> 8;
                var b = (yy + bU * d) >> 8;
                var i = dstRow + x * 4;
                dst[i] = (byte)(b < 0 ? 0 : (b > 255 ? 255 : b));
                dst[i + 1] = (byte)(g < 0 ? 0 : (g > 255 ? 255 : g));
                dst[i + 2] = (byte)(r < 0 ? 0 : (r > 255 ? 255 : r));
                dst[i + 3] = 255;
            }
        }
        return true;
    }

    public void Update(double deltaTime)
    {
        // O compact (StopAsync().Wait(2000) + dispose) NAO pode rodar na
        // render thread — UpdateAll chama isto dentro do frame GL e 2s de
        // espera = tela congelada. Dispara uma vez em background; o
        // _stopped/reader guards tornam Close() concorrente seguro.
        if (_compactPending && Interlocked.Exchange(ref _compactBusy, 1) == 0)
        {
            _compactPending = false;
            _ = Task.Run(CompactFailedCapture);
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
            if (_latest == null && _isNv12 && _latestY != null && _latestUv != null)
                return ConvertNv12Locked();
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
        // Fonte fechada nao pode continuar servindo o ultimo frame — sem
        // isto PixelsBgra/HasFrame respondiam "vivo" para sempre e o render
        // (textura cacheada + _genVideoSrc) compunha a imagem congelada
        // depois do OFF (referência: OBS #6692 / vMix — fonte desativada
        // vai a preto/nada, nunca frame velho).
        lock (_frameGate)
        {
            _latest = null;
            _latestY = null;
            _latestUv = null;
            _isNv12 = false;
            _usesBt709 = false;
            _usesFullRange = false;
            _newFrame = false;
            _w = 0;
            _h = 0;
            _pointVerts = null;
            _pointCount = 0;
        }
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
