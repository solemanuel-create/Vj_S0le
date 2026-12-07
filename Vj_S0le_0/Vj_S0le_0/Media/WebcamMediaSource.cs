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
    private DateTimeOffset _frameCapturedAt = DateTimeOffset.MinValue;
    private DateTimeOffset _lastOpenAttempt = DateTimeOffset.MinValue;
    private int _openAttempts;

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
        TryOpen(force: true);
    }

    private void TryOpen(bool force)
    {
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
            var settings = new MediaCaptureInitializationSettings
            {
                StreamingCaptureMode = StreamingCaptureMode.Video,
                MemoryPreference = MediaCaptureMemoryPreference.Cpu
            };
            var deviceId = await ResolveDeviceIdAsync();
            if (!string.IsNullOrEmpty(deviceId)) settings.VideoDeviceId = deviceId;
            await capture.InitializeAsync(settings);
            _capture = capture;
            capture.Failed += Capture_Failed;

            var frameSource = capture.FrameSources.Values.FirstOrDefault(s =>
                s.Info.SourceKind == MediaFrameSourceKind.Color) ?? capture.FrameSources.Values.FirstOrDefault();
            if (frameSource == null)
                throw new InvalidOperationException("No webcam frame source found");

            var preferred = frameSource.SupportedFormats
                .OrderByDescending(f => f.VideoFormat.Width * f.VideoFormat.Height)
                .ThenByDescending(f => string.Equals(f.Subtype, MediaEncodingSubtypes.Bgra8, StringComparison.OrdinalIgnoreCase))
                .FirstOrDefault();
            if (preferred != null)
            {
                try { await frameSource.SetFormatAsync(preferred); } catch { /* best effort */ }
            }

            var reader = await capture.CreateFrameReaderAsync(frameSource, MediaEncodingSubtypes.Bgra8);
            reader.FrameArrived += Reader_FrameArrived;
            _reader = reader;
            var status = await reader.StartAsync();
            if (status != MediaFrameReaderStartStatus.Success)
                throw new InvalidOperationException($"FrameReader start failed: {status}");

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
        CleanupCapture();
    }

    private void Reader_FrameArrived(MediaFrameReader sender, MediaFrameArrivedEventArgs args)
    {
        try
        {
            using var frame = sender.TryAcquireLatestFrame();
            var softwareBitmap = frame?.VideoMediaFrame?.SoftwareBitmap;
            if (softwareBitmap == null) return;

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
                }
            }
            finally
            {
                if (disposeConverted) converted.Dispose();
            }
        }
        catch (Exception ex)
        {
            _logger.Debug($"[Media] Webcam frame error: {ex.Message}");
        }
    }

    public void Update(double deltaTime)
    {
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
        CleanupCapture();
        State = MediaSourceState.Unloaded;
    }

    private void CleanupCapture()
    {
        try
        {
            if (_reader != null)
            {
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
