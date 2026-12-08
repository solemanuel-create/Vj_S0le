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

namespace Vj_S0le_0.Media;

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
        try
        {
            using var frame = sender.TryAcquireLatestFrame();
            var softwareBitmap = frame?.VideoMediaFrame?.SoftwareBitmap;
            if (softwareBitmap == null)
            {
                // A null bitmap means frames are landing in GPU memory instead of
                // CPU memory (see MemoryPreference.Cpu above). Say so once rather
                // than counting arrivals that can never be drawn.
                if (_missingBitmaps++ == 0)
                    _logger.Warn("[Media] Webcam frames carry no SoftwareBitmap: check MemoryPreference");
                return;
            }

            SoftwareBitmap converted = softwareBitmap;
            bool disposeConverted = false;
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
            finally
            {
                if (disposeConverted) converted.Dispose();
            }
        }
        catch (Exception ex)
        {
            _frameErrors++;
            if (_frameErrors <= 3)
                _logger.Warn($"[Media] Webcam frame error #{_frameErrors}: {ex.GetType().Name}: {ex.Message}");
        }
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
                // Unsubscribing the reader here is safe on the Update/Close thread;
                // the reader callback never runs StopAsync on itself.
                _reader.FrameArrived -= Reader_FrameArrived;
                try { _reader.StopAsync().AsTask().Wait(500); } catch { }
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
