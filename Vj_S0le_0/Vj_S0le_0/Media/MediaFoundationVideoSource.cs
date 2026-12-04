using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Vj_S0le_0.Core;

namespace Vj_S0le_0.Media;

/// <summary>
/// File video playback through Media Foundation SourceReader.
/// The reader negotiates RGB32, which avoids WPF's RenderTargetBitmap copy
/// and gives us a direct BGRA frame for the OpenGL texture upload.
/// </summary>
public sealed class MediaFoundationVideoSource : IMediaSource
{
    private readonly ILogger _logger;
    private readonly object _gate = new();
    private IMFSourceReader? _reader;
    private byte[]? _latest;
    private int _w;
    private int _h;
    private int _stride;
    private bool _bottomUp;
    private bool _newFrame;
    private bool _mfStarted;
    private bool _restartPending;
    private double _clock;
    private double _nextReadAt;
    private double _frameDuration = 1.0 / 30.0;
    private long _lastSampleTimestamp = long.MinValue;

    public MediaFoundationVideoSource(string id, string uri, ILogger logger)
    {
        Id = id;
        Uri = uri;
        _logger = logger;
    }

    private readonly Stopwatch _readWatch = new();
    private readonly Stopwatch _copyWatch = new();
    public double LastReadMs { get; private set; }
    public double LastCopyMs { get; private set; }
    public string Id { get; }
    public string Uri { get; }
    public MediaSourceKind Kind => MediaSourceKind.Video;
    public MediaSourceState State { get; private set; } = MediaSourceState.Unloaded;
    public string? LastError { get; private set; }
    public int Width { get { lock (_gate) return _w; } }
    public int Height { get { lock (_gate) return _h; } }
    public byte[]? PixelsBgra { get { lock (_gate) return _latest; } }
    public bool HasNewFrame { get { lock (_gate) return _newFrame; } }

    public void Open()
    {
        if (!File.Exists(Uri))
        {
            State = MediaSourceState.Missing;
            LastError = "File not found";
            return;
        }

        if (!MediaFoundationRuntime.Acquire(out var startupError))
        {
            State = MediaSourceState.Faulted;
            LastError = $"MFStartup failed: {startupError}";
            _logger.Error($"[Media] MF startup failed: {startupError}");
            return;
        }
        _mfStarted = true;

        IMFAttributes? attributes = null;
        try
        {
            var hr = MediaFoundationInterop.MFCreateAttributes(out attributes, 4);
            if (hr < 0) throw new COMException("MFCreateAttributes failed", hr);
            attributes.SetUINT32(MediaFoundationInterop.MF_SOURCE_READER_ENABLE_VIDEO_PROCESSING_GUID, 1);
            // Let the SourceReader use DXVA/hardware decoders. Without this the
            // 1080p H.264 decode alone costs ~20 ms per frame on this host.
            attributes.SetUINT32(MediaFoundationInterop.MF_READWRITE_ENABLE_HARDWARE_TRANSFORMS, 1);
            attributes.SetUINT32(MediaFoundationInterop.MF_SOURCE_READER_DISABLE_DXVA, 0);

            var url = new Uri(Path.GetFullPath(Uri)).AbsoluteUri;
            hr = MediaFoundationInterop.MFCreateSourceReaderFromURL(url, attributes, out var reader);
            if (hr < 0) throw new COMException("MFCreateSourceReaderFromURL failed", hr);

            try
            {
                ConfigureReader(reader);
                _reader = reader;
                _clock = 0;
                _nextReadAt = 0;
                _restartPending = false;
                // Prime the first frame so smoke checks and the first paint have pixels
                // even before the render loop gets another tick.
                ReadFrame(reader);
                State = MediaSourceState.Ready;
                _logger.Info($"[Media] MF video ready: {Path.GetFileName(Uri)} {_w}x{_h} stride={_stride} bottomUp={_bottomUp} frame={_frameDuration * 1000:F1}ms");
            }
            catch
            {
                Marshal.ReleaseComObject(reader);
                throw;
            }
        }
        catch (Exception ex)
        {
            State = MediaSourceState.Faulted;
            LastError = ex.Message;
            _logger.Warn($"[Media] MF video unavailable: {Path.GetFileName(Uri)}: {ex.Message}");
            ReleaseRuntime();
        }
        finally
        {
            if (attributes != null) Marshal.ReleaseComObject(attributes);
        }
    }

    private void ConfigureReader(IMFSourceReader reader)
    {
        var hr = reader.SetStreamSelection(MediaFoundationInterop.MF_SOURCE_READER_FIRST_VIDEO_STREAM, 1);
        if (hr < 0) throw new COMException("SetStreamSelection failed", hr);

        uint nativeWidth = 0;
        uint nativeHeight = 0;
        hr = reader.GetNativeMediaType(MediaFoundationInterop.MF_SOURCE_READER_FIRST_VIDEO_STREAM, 0, out var native);
        if (hr >= 0 && native != null)
        {
            try
            {
                if (native.GetUINT64(MediaFoundationInterop.MF_MT_FRAME_SIZE, out var size) >= 0)
                {
                    nativeWidth = (uint)(size >> 32);
                    nativeHeight = (uint)(size & 0xFFFFFFFF);
                }
            }
            finally
            {
                Marshal.ReleaseComObject(native);
            }
        }

        hr = MediaFoundationInterop.MFCreateMediaType(out var output);
        if (hr < 0) throw new COMException("MFCreateMediaType failed", hr);

        try
        {
            ThrowIfFailed(output.SetGUID(MediaFoundationInterop.MF_MT_MAJOR_TYPE, MediaFoundationInterop.MFMediaType_Video), "Set major type");
            ThrowIfFailed(output.SetGUID(MediaFoundationInterop.MF_MT_SUBTYPE, MediaFoundationInterop.MFVideoFormat_RGB32), "Set RGB32 subtype");
            ThrowIfFailed(output.SetUINT32(MediaFoundationInterop.MF_MT_INTERLACE_MODE, MediaFoundationInterop.MFVideoInterlace_Progressive), "Set progressive");
            if (nativeWidth > 0 && nativeHeight > 0)
            {
                ulong size = ((ulong)nativeWidth << 32) | nativeHeight;
                ThrowIfFailed(output.SetUINT64(MediaFoundationInterop.MF_MT_FRAME_SIZE, size), "Set frame size");
                // A positive stride requests top-down RGB32. Some decoders ignore it,
                // so ReadFrame() still inspects the negotiated stride.
                ThrowIfFailed(output.SetUINT32(MediaFoundationInterop.MF_MT_DEFAULT_STRIDE, checked(nativeWidth * 4)), "Set stride");
            }

            ThrowIfFailed(reader.SetCurrentMediaType(MediaFoundationInterop.MF_SOURCE_READER_FIRST_VIDEO_STREAM, IntPtr.Zero, output), "Set RGB32 output type");
        }
        finally
        {
            Marshal.ReleaseComObject(output);
        }

        hr = reader.GetCurrentMediaType(MediaFoundationInterop.MF_SOURCE_READER_FIRST_VIDEO_STREAM, out var current);
        if (hr < 0 || current == null) throw new COMException("GetCurrentMediaType failed", hr);

        try
        {
            uint width = nativeWidth;
            uint height = nativeHeight;
            if (current.GetUINT64(MediaFoundationInterop.MF_MT_FRAME_SIZE, out var size) >= 0)
            {
                width = (uint)(size >> 32);
                height = (uint)(size & 0xFFFFFFFF);
            }
            if (width == 0 || height == 0) throw new InvalidOperationException("Video frame size unavailable");

            var stride = checked((int)width * 4);
            if (current.GetUINT32(MediaFoundationInterop.MF_MT_DEFAULT_STRIDE, out var strideBits) >= 0)
            {
                var negotiated = unchecked((int)strideBits);
                if (negotiated != 0) stride = negotiated;
            }

            _w = checked((int)width);
            _h = checked((int)height);
            _bottomUp = stride < 0;
            _stride = Math.Abs(stride);
            if (_stride < _w * 4) _stride = _w * 4;

            if (current.GetUINT64(MediaFoundationInterop.MF_MT_FRAME_RATE, out var rate) >= 0)
            {
                var numerator = (uint)(rate >> 32);
                var denominator = (uint)(rate & 0xFFFFFFFF);
                if (numerator > 0 && denominator > 0)
                    _frameDuration = (double)denominator / numerator;
            }
        }
        finally
        {
            Marshal.ReleaseComObject(current);
        }
    }

    public void Update(double deltaTime)
    {
        if (State != MediaSourceState.Ready) return;
        var reader = _reader;
        if (reader == null) return;

        _clock += Math.Max(0, deltaTime);
        if (_clock < _nextReadAt) return;

        try
        {
            _readWatch.Restart();
            ReadFrame(reader);
            _readWatch.Stop();
            LastReadMs = _readWatch.Elapsed.TotalMilliseconds;
        }
        catch (Exception ex)
        {
            State = MediaSourceState.Faulted;
            LastError = ex.Message;
            _logger.Error($"[Media] MF video frame failed: {Uri}", ex);
        }
    }

    private void ReadFrame(IMFSourceReader reader)
    {
        if (_restartPending)
        {
            _restartPending = false;
            var position = new PropVariant { vt = 20 }; // VT_I8, zero = beginning
            reader.SetCurrentPosition(Guid.Empty, ref position);
            _nextReadAt = _clock;
        }

        var hr = reader.ReadSample(
            MediaFoundationInterop.MF_SOURCE_READER_FIRST_VIDEO_STREAM,
            0,
            out _,
            out var flags,
            out var timestamp,
            out var sample);

        if (hr < 0) throw new COMException("ReadSample failed", hr);
        if ((flags & MediaFoundationInterop.MF_SOURCE_READERF_ERROR) != 0)
            throw new InvalidOperationException("SourceReader reported a stream error");

        if (sample == null)
        {
            if ((flags & MediaFoundationInterop.MF_SOURCE_READERF_STREAMTICK) != 0) return;
            if ((flags & MediaFoundationInterop.MF_SOURCE_READERF_ENDOFSTREAM) != 0) _restartPending = true;
            return;
        }

        try
        {
            var duration = _frameDuration;
            if (sample.GetSampleDuration(out var durationHns) >= 0 && durationHns > 0)
                duration = durationHns / 10_000_000.0;

            var converted = sample.ConvertToContiguousBuffer(out var buffer);
            if (converted < 0)
            {
                // A few decoders hand out a single non-contiguous buffer; fall back
                // to buffer 0 only when one exists.
                sample.GetBufferCount(out var bufferCount);
                if (bufferCount == 0) throw new COMException("ConvertToContiguousBuffer failed", converted);
                var bufferHr = sample.GetBufferByIndex(0, out buffer);
                if (bufferHr < 0) throw new COMException("GetBufferByIndex failed", bufferHr);
            }

            try
            {
                CopyFrame(buffer);
            }
            finally
            {
                Marshal.ReleaseComObject(buffer);
            }

            _lastSampleTimestamp = timestamp;
            _nextReadAt = Math.Max(_nextReadAt + duration, _clock);
            if ((flags & MediaFoundationInterop.MF_SOURCE_READERF_ENDOFSTREAM) != 0)
                _restartPending = true;
        }
        finally
        {
            Marshal.ReleaseComObject(sample);
        }
    }

    private void CopyFrame(IMFMediaBuffer buffer)
    {
        _copyWatch.Restart();
        var lockHr = buffer.Lock(out var source, out _, out var currentLength);
        if (lockHr < 0) throw new COMException("IMFMediaBuffer.Lock failed", lockHr);

        try
        {
            int width, height, stride;
            lock (_gate) { width = _w; height = _h; stride = _stride; }
            if (width <= 0 || height <= 0 || stride < width * 4) return;

            var required = (long)(height - 1) * stride + width * 4;
            if (currentLength < required)
                throw new InvalidOperationException($"Video buffer too small: {currentLength} < {required}");

            var frameSize = width * height * 4;
            byte[]? destination;
            lock (_gate) destination = _latest;
            if (destination == null || destination.Length != frameSize)
                destination = new byte[frameSize];

            var rowBytes = width * 4;
            var bottomUp = _bottomUp;
            if (!bottomUp && stride == rowBytes)
            {
                // Common MF case: packed top-down rows, one native copy is enough.
                Marshal.Copy(source, destination, 0, frameSize);
            }
            else
            {
                for (var y = 0; y < height; y++)
                {
                    var sourceRow = bottomUp ? height - 1 - y : y;
                    var sourceOffset = IntPtr.Add(source, sourceRow * stride);
                    Marshal.Copy(sourceOffset, destination, y * rowBytes, rowBytes);
                }
            }

            // RGB32 leaves the fourth byte unspecified. The renderer blends with
            // alpha 1.0, so make every frame opaque even when the decoder emits 0.
            // Treat the frame as uint pixels so the JIT can vectorize the OR.
            var pixels = MemoryMarshal.Cast<byte, uint>(destination.AsSpan());
            for (var i = 0; i < pixels.Length; i++)
                pixels[i] |= 0xFF000000u;

            lock (_gate)
            {
                _latest = destination;
                _newFrame = true;
            }
        }
        finally
        {
            buffer.Unlock();
            _copyWatch.Stop();
            LastCopyMs = _copyWatch.Elapsed.TotalMilliseconds;
        }
    }

    public byte[]? ConsumeFrame()
    {
        lock (_gate)
        {
            if (!_newFrame) return null;
            _newFrame = false;
            return _latest;
        }
    }

    public void Close()
    {
        try
        {
            if (_reader != null)
            {
                try { _reader.Flush(MediaFoundationInterop.MF_SOURCE_READER_FIRST_VIDEO_STREAM); } catch { }
                Marshal.ReleaseComObject(_reader);
                _reader = null;
            }
        }
        catch { }
        finally
        {
            ReleaseRuntime();
            lock (_gate)
            {
                _latest = null;
                _newFrame = false;
                _w = 0;
                _h = 0;
            }
            State = MediaSourceState.Unloaded;
        }
    }

    private void ReleaseRuntime()
    {
        if (!_mfStarted) return;
        _mfStarted = false;
        MediaFoundationRuntime.Release();
    }

    public void Dispose() => Close();

    private static void ThrowIfFailed(int hr, string operation)
    {
        if (hr < 0) throw new COMException($"{operation} failed", hr);
    }
}
