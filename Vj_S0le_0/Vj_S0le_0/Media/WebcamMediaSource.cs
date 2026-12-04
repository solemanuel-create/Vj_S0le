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
            DeviceInformation? selectedDevice = null;
            var selector = Uri.StartsWith("webcam:", StringComparison.OrdinalIgnoreCase)
                ? Uri.Substring("webcam:".Length).Trim()
                : string.Empty;
            if (!string.IsNullOrEmpty(selector) && !selector.Equals("default", StringComparison.OrdinalIgnoreCase))
            {
                var devices = await DeviceInformation.FindAllAsync(DeviceClass.VideoCapture);
                selectedDevice = devices.FirstOrDefault(device =>
                    device.Id.Equals(selector, StringComparison.OrdinalIgnoreCase) ||
                    device.Name.Equals(selector, StringComparison.OrdinalIgnoreCase));
                if (selectedDevice == null)
                    throw new InvalidOperationException($"Webcam device not found: {selector}");
            }

            var capture = new MediaCapture();
            var settings = new MediaCaptureInitializationSettings
            {
                StreamingCaptureMode = StreamingCaptureMode.Video,
                MemoryPreference = MediaCaptureMemoryPreference.Cpu,
                VideoDeviceId = selectedDevice?.Id
            };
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

            State = MediaSourceState.Ready;
            LastError = null;
            _logger.Info($"[Media] Webcam ready: {frameSource.Info.DeviceInformation?.Name ?? selectedDevice?.Name ?? "default"}");
        }
        catch (Exception ex)
        {
            State = MediaSourceState.Faulted;
            LastError = ex.Message;
            _logger.Warn($"[Media] Webcam unavailable: {ex.Message}");
            CleanupCapture();
        }
        finally
        {
            _opening = false;
        }
    }

    private void Capture_Failed(MediaCapture sender, MediaCaptureFailedEventArgs errorEventArgs)
    {
        State = MediaSourceState.Faulted;
        LastError = errorEventArgs.Message;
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
                lock (_frameGate)
                {
                    _latest = buf;
                    _w = w;
                    _h = h;
                    _newFrame = true;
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
            return _latest;
        }
    }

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
