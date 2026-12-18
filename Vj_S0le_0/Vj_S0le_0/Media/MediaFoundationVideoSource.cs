using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Vj_S0le_0.Core;

namespace Vj_S0le_0.Media;

/// <summary>
/// File video playback through Media Foundation SourceReader.
/// Prefers NV12 planes and lets the renderer do YUV -> RGB on the GPU; if the
/// GPU path is unavailable it negotiates RGB32 so the old texture path still
/// works. WPF MediaPlayer remains the fallback when SourceReader cannot open
/// the file at all.
/// </summary>
public sealed class MediaFoundationVideoSource : IMediaSource, INv12Source, IVideoTransport
{
    // RenderModule turns this on once its color-conversion shader compiles.
    public static bool PreferNv12 { get; set; }

    private readonly ILogger _logger;
    private readonly bool _preferNv12;
    private readonly object _gate = new();
    private IMFSourceReader? _reader;
    private byte[]? _latest;
    private byte[]? _yPlane;
    private byte[]? _uvPlane;
    private int _w;
    private int _h;
    private int _stride;
    private bool _bottomUp;
    private bool _newFrame;
    private bool _mfStarted;
    private bool _restartPending;
    private bool _isNv12;
    private bool _usesBt709;
    private bool _usesFullRange;
    private double _clock;
    private double _nextReadAt;
    private double _frameDuration = 1.0 / 30.0;
    private long _lastSampleTimestamp = long.MinValue;

    // IVideoTransport state. _direction is +1 forward / -1 ping-pong reverse.
    private VideoLoopMode _loopMode = VideoLoopMode.Loop;
    private double _inPoint;
    private double _outPoint = -1; // <= 0 means "to end of stream"
    private double _speed = 1.0;
    private int _direction = 1;
    private bool _finished;
    private bool _transportDirty;

    public MediaFoundationVideoSource(string id, string uri, ILogger logger, bool? preferNv12 = null)
    {
        Id = id;
        Uri = uri;
        _logger = logger;
        _preferNv12 = preferNv12 ?? PreferNv12;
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
    public bool HasFrame { get { lock (_gate) return _latest != null || _yPlane != null; } }
    public bool IsNv12 => _isNv12;
    public bool UsesBt709 => _usesBt709;
    public bool UsesFullRange => _usesFullRange;

    public double PositionSeconds => _lastSampleTimestamp == long.MinValue
        ? 0 : _lastSampleTimestamp / 10_000_000.0;

    /// <inheritdoc/>
    public bool EndReached => _finished;

    public void SetTransport(VideoLoopMode mode, double inPoint, double outPoint, double speed)
    {
        var clampedIn = Math.Max(0, inPoint);
        var clampedOut = outPoint > clampedIn ? outPoint : -1;
        var clampedSpeed = Math.Clamp(speed, 0.25, 4.0);
        if (_loopMode == mode && _inPoint == clampedIn && _outPoint == clampedOut && _speed == clampedSpeed)
            return;
        _loopMode = mode;
        _inPoint = clampedIn;
        _outPoint = clampedOut;
        _speed = clampedSpeed;
        _transportDirty = true;
    }

    public bool SeekTo(double seconds)
    {
        var reader = _reader;
        if (reader == null || State != MediaSourceState.Ready) return false;
        try
        {
            SeekAbsolute(Math.Max(0, seconds));
            _nextReadAt = _clock;
            _restartPending = false;
            _finished = false;
            _direction = 1;
            _transportDirty = false;
            return true;
        }
        catch (Exception ex)
        {
            _logger.Warn($"[Media] MF seek failed: {ex.Message}");
            return false;
        }
    }

    private void SeekAbsolute(double seconds)
    {
        var reader = _reader;
        if (reader == null) return;
        var position = new PropVariant { vt = 20 }; // VT_I8, 100ns units
        position.hVal = (long)(seconds * 10_000_000.0);
        var hr = reader.SetCurrentPosition(Guid.Empty, ref position);
        if (hr < 0) throw new COMException("SetCurrentPosition failed", hr);
        _lastSampleTimestamp = long.MinValue;
    }

    // Region/loop handling after a frame's timestamp is known.
    private void ApplyTransportBoundary()
    {
        if (_finished || _lastSampleTimestamp == long.MinValue) return;
        var pos = PositionSeconds;
        var end = _outPoint > 0 ? _outPoint : double.MaxValue;

        if (_direction > 0)
        {
            if (pos >= end)
            {
                switch (_loopMode)
                {
                    case VideoLoopMode.Once:
                        _finished = true;
                        break;
                    case VideoLoopMode.Loop:
                        SeekAbsolute(_inPoint);
                        _nextReadAt = _clock;
                        break;
                    case VideoLoopMode.PingPong:
                        _direction = -1;
                        SeekAbsolute(Math.Max(_inPoint, pos - _frameDuration));
                        _nextReadAt = _clock;
                        break;
                }
            }
        }
        else if (pos <= _inPoint)
        {
            _direction = 1;
            SeekAbsolute(_inPoint);
            _nextReadAt = _clock;
        }
    }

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
            // Let the SourceReader use DXVA/hardware decoders.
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
                // Prime the first frame so smoke checks and the first paint have
                // pixels even before the render loop gets another tick.
                ReadFrame(reader);
                State = MediaSourceState.Ready;
                var layout = _isNv12
                    ? $"nv12 bt709={_usesBt709} full={_usesFullRange}"
                    : $"rgb32 bottomUp={_bottomUp}";
                _logger.Info($"[Media] MF video ready: {Path.GetFileName(Uri)} {_w}x{_h} stride={_stride} {layout} frame={_frameDuration * 1000:F1}ms");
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
        uint? nativeMatrix = null;
        uint? nativeRange = null;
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
                if (native.GetUINT32(MediaFoundationInterop.MF_MT_YUV_MATRIX, out var nativeMatrixValue) >= 0)
                    nativeMatrix = nativeMatrixValue;
                if (native.GetUINT32(MediaFoundationInterop.MF_MT_VIDEO_NOMINAL_RANGE, out var nativeRangeValue) >= 0)
                    nativeRange = nativeRangeValue;
            }
            finally
            {
                Marshal.ReleaseComObject(native);
            }
        }

        _isNv12 = _preferNv12 && TrySetType(reader, MediaFoundationInterop.MFVideoFormat_NV12, nv12: true, nativeWidth, nativeHeight);
        if (!_isNv12)
        {
            if (_preferNv12)
                _logger.Warn($"[Media] MF NV12 unavailable, using RGB32: {Path.GetFileName(Uri)}");
            if (!TrySetType(reader, MediaFoundationInterop.MFVideoFormat_RGB32, nv12: false, nativeWidth, nativeHeight))
                throw new InvalidOperationException("No supported video output type");
        }

        hr = reader.GetCurrentMediaType(MediaFoundationInterop.MF_SOURCE_READER_FIRST_VIDEO_STREAM, out var current);
        if (hr < 0 || current == null) throw new COMException("GetCurrentMediaType failed", hr);

        // NV12 needs an explicit row pitch to split its planes safely. Some
        // SourceReader transforms accept NV12 but omit MF_MT_DEFAULT_STRIDE;
        // assuming pitch == visible width can corrupt padded surfaces. First
        // retry the negotiation asking for the stride explicitly — decoders
        // that honor it report the real pitch back (validated on the artist
        // mp4 set: all packed, stride == width). If the decoder ignores or
        // rejects the hint, the previous NV12 type stays and CopyNv12Auto
        // resolves the pitch per frame (IMF2DBuffer -> packed-length -> WPF).
        var nv12StrideUnknown = _isNv12 && current.GetUINT32(MediaFoundationInterop.MF_MT_DEFAULT_STRIDE, out _) < 0;
        if (nv12StrideUnknown)
        {
            _logger.Info($"[Media] MF NV12 without declared stride; retrying with stride hint: {Path.GetFileName(Uri)}");
            if (TrySetType(reader, MediaFoundationInterop.MFVideoFormat_NV12, nv12: true, nativeWidth, nativeHeight, strideHint: true))
            {
                Marshal.ReleaseComObject(current);
                hr = reader.GetCurrentMediaType(MediaFoundationInterop.MF_SOURCE_READER_FIRST_VIDEO_STREAM, out current);
                if (hr < 0 || current == null) throw new COMException("GetCurrentMediaType failed", hr);
                nv12StrideUnknown = current.GetUINT32(MediaFoundationInterop.MF_MT_DEFAULT_STRIDE, out _) < 0;
                if (!nv12StrideUnknown)
                    _logger.Info($"[Media] MF NV12 stride negotiated via hint: {Path.GetFileName(Uri)}");
            }
        }
        if (nv12StrideUnknown)
            _logger.Info($"[Media] MF NV12 stride still undeclared; per-frame pitch resolution: {Path.GetFileName(Uri)}");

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

            var stride = checked((int)width) * (_isNv12 ? 1 : 4);
            var hasStride = current.GetUINT32(MediaFoundationInterop.MF_MT_DEFAULT_STRIDE, out var strideBits) >= 0;
            if (hasStride)
            {
                var negotiated = unchecked((int)strideBits);
                if (negotiated != 0) stride = negotiated;
            }

            _w = checked((int)width);
            _h = checked((int)height);
            // NV12 sem stride declarado: 0 = resolver por frame em
            // CopyNv12Auto (IMF2DBuffer -> packed-length -> fallback WPF).
            _stride = nv12StrideUnknown ? 0 : Math.Abs(stride);
            _bottomUp = !_isNv12 && hasStride && stride < 0;
            if (_stride > 0 && _stride < _w * (_isNv12 ? 1 : 4)) _stride = _w * (_isNv12 ? 1 : 4);

            if (_isNv12)
            {
                // The negotiated output type usually loses the color tags, so
                // fall back to the native type first. When nothing is tagged,
                // default to BT.601 + limited range (MPEG-4/older H.264 files).
                var hasMatrix = current.GetUINT32(MediaFoundationInterop.MF_MT_YUV_MATRIX, out var matrix) >= 0;
                if (!hasMatrix && nativeMatrix.HasValue)
                {
                    matrix = nativeMatrix.Value;
                    hasMatrix = true;
                }
                var hasRange = current.GetUINT32(MediaFoundationInterop.MF_MT_VIDEO_NOMINAL_RANGE, out var range) >= 0;
                if (!hasRange && nativeRange.HasValue)
                {
                    range = nativeRange.Value;
                    hasRange = true;
                }

                _usesBt709 = hasMatrix && matrix == MediaFoundationInterop.MFVideoTransferMatrix_BT709;
                _usesFullRange = hasRange && range == MediaFoundationInterop.MFNominalRange_0_255;
                _logger.Info($"[Media] MF color: matrix={(hasMatrix ? matrix.ToString() : "untagged->601")} range={(hasRange ? range.ToString() : "untagged->limited")}");
            }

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

    private static bool TrySetType(IMFSourceReader reader, Guid subtype, bool nv12, uint nativeWidth, uint nativeHeight, bool strideHint = false)
    {
        var hr = MediaFoundationInterop.MFCreateMediaType(out var output);
        if (hr < 0) return false;

        try
        {
            if (output.SetGUID(MediaFoundationInterop.MF_MT_MAJOR_TYPE, MediaFoundationInterop.MFMediaType_Video) < 0) return false;
            if (output.SetGUID(MediaFoundationInterop.MF_MT_SUBTYPE, subtype) < 0) return false;
            if (output.SetUINT32(MediaFoundationInterop.MF_MT_INTERLACE_MODE, MediaFoundationInterop.MFVideoInterlace_Progressive) < 0) return false;
            if (nativeWidth > 0 && nativeHeight > 0)
            {
                ulong size = ((ulong)nativeWidth << 32) | nativeHeight;
                if (output.SetUINT64(MediaFoundationInterop.MF_MT_FRAME_SIZE, size) < 0) return false;
                // A positive stride requests top-down RGB32. For NV12 the
                // attribute is normally omitted by decoders; strideHint asks
                // for it anyway so the negotiated type reports the real pitch.
                var wantStride = !nv12 || strideHint;
                if (wantStride && output.SetUINT32(MediaFoundationInterop.MF_MT_DEFAULT_STRIDE, checked((uint)(nativeWidth * (nv12 ? 1u : 4u)))) < 0) return false;
            }

            return reader.SetCurrentMediaType(MediaFoundationInterop.MF_SOURCE_READER_FIRST_VIDEO_STREAM, IntPtr.Zero, output) >= 0;
        }
        finally
        {
            Marshal.ReleaseComObject(output);
        }
    }

    public void Update(double deltaTime)
    {
        if (State != MediaSourceState.Ready || _finished) return;
        var reader = _reader;
        if (reader == null) return;

        if (_transportDirty && _lastSampleTimestamp != long.MinValue)
        {
            // Region changed mid-playback: restart inside the new region.
            _transportDirty = false;
            SeekAbsolute(_inPoint);
            _nextReadAt = _clock;
        }

        _clock += Math.Max(0, deltaTime);
        if (_clock < _nextReadAt) return;

        try
        {
            _readWatch.Restart();
            if (_direction < 0)
            {
                // Ping-pong reverse: step back one frame, then read forward.
                var back = PositionSeconds - _frameDuration;
                SeekAbsolute(Math.Max(_inPoint, back));
                _nextReadAt = _clock + _frameDuration / _speed;
            }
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
            if (_loopMode == VideoLoopMode.PingPong && _lastSampleTimestamp != long.MinValue)
            {
                _direction = -1;
                SeekAbsolute(Math.Max(_inPoint, PositionSeconds - _frameDuration));
            }
            else
            {
                SeekAbsolute(_inPoint);
            }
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
            if ((flags & MediaFoundationInterop.MF_SOURCE_READERF_ENDOFSTREAM) != 0)
            {
                if (_loopMode == VideoLoopMode.Once)
                {
                    _finished = true;
                }
                else
                {
                    _restartPending = true;
                }
            }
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
            _nextReadAt = Math.Max(_nextReadAt + duration / _speed, _clock);
            if ((flags & MediaFoundationInterop.MF_SOURCE_READERF_ENDOFSTREAM) != 0)
            {
                if (_loopMode == VideoLoopMode.Once)
                    _finished = true;
                else
                    _restartPending = true;
            }
            ApplyTransportBoundary();
        }
        finally
        {
            Marshal.ReleaseComObject(sample);
        }
    }

    private void CopyFrame(IMFMediaBuffer buffer)
    {
        _copyWatch.Restart();
        int width, height, stride;
        bool nv12;
        lock (_gate) { width = _w; height = _h; stride = _stride; nv12 = _isNv12; }
        if (width <= 0 || height <= 0) return;

        // NV12: nunca confiar cegamente no stride do media type — ele pode
        // reportar a largura visível, não o pitch alinhado da superfície
        // (screen recording w=550 tinha pitch real 560 => skew diagonal).
        // CopyNv12Auto resolve por frame: Lock2D -> len-derived -> declared
        // -> packed -> exceção -> fallback WPF.
        if (nv12)
        {
            CopyNv12Auto(buffer, width, height, stride);
            _copyWatch.Stop();
            LastCopyMs = _copyWatch.Elapsed.TotalMilliseconds;
            return;
        }

        var lockHr = buffer.Lock(out var source, out _, out var currentLength);
        if (lockHr < 0) throw new COMException("IMFMediaBuffer.Lock failed", lockHr);

        try
        {
            if (nv12) CopyNv12(source, currentLength, width, height, stride);
            else CopyBgra(source, currentLength, width, height, stride);
        }
        finally
        {
            buffer.Unlock();
            _copyWatch.Stop();
            LastCopyMs = _copyWatch.Elapsed.TotalMilliseconds;
        }
    }

    /// <summary>
    /// NV12 frame copy with per-frame pitch resolution. Order:
    /// 1) IMF2DBuffer::Lock2D — real surface pitch, safe with padded rows;
    /// 2) pitch derivado do tamanho do buffer — len == pitch*(h+h/2) cobre
    ///    packed E alinhado (w=550 -> pitch 560 medido em screen recording;
    ///    o stride do media type reporta a largura visível, não o pitch —
    ///    confiar nele gerava skew diagonal no vídeo do usuário);
    /// 3) stride declarado no media type (MF_MT_DEFAULT_STRIDE real);
    /// 4) packed NV12 — buffer length == w*h + w*(h/2) prova stride == width;
    /// 5) senão InvalidOperationException -> fallback WPF, como antes.
    /// </summary>
    private void CopyNv12Auto(IMFMediaBuffer buffer, int width, int height, int declaredStride)
    {
        if (buffer is IMF2DBuffer b2d)
        {
            var hr = b2d.Lock2D(out var ptr, out var pitch, out var start, out var max);
            if (hr >= 0)
            {
                try
                {
                    var offset = (int)Math.Min(start, uint.MaxValue);
                    var length = max > start ? max - start : max;
                    // Pitch válido precisa cobrir Y (pitch*h) + UV (pitch*h/2).
                    // Pitch menor que width ou buffer curto = superfície
                    // inconsistente — tenta a próxima estratégia.
                    if (pitch >= width && length >= (long)pitch * height + (long)pitch * (height / 2))
                    {
                        if (_diagFrames < 3)
                        {
                            _diagFrames++;
                            _logger.Debug($"[Media] NV12 pitch lock2d={pitch} declared={declaredStride} len={length} w={width} h={height}");
                        }
                        CopyNv12(IntPtr.Add(ptr, offset), length, width, height, pitch);
                        return;
                    }
                    if (_diagFrames < 3)
                    {
                        _diagFrames++;
                        _logger.Debug($"[Media] NV12 lock2d pitch rejeitado={pitch} len={length} w={width} h={height} declared={declaredStride}");
                    }
                }
                finally
                {
                    b2d.Unlock2D();
                }
            }
        }

        // Lock primeiro: pcbCurrentLength = dados válidos do frame.
        // GetCurrentLength pode reportar o tamanho ALOCADO do buffer
        // (medido: 580.608 alocado vs 564.480 válido -> pitch errado).
        var lockHr0 = buffer.Lock(out var lockedPtr, out _, out var currentLength);
        if (lockHr0 < 0) throw new COMException("IMFMediaBuffer.Lock failed", lockHr0);
        try
        {
            // Pitch derivado do tamanho válido: len == pitch*(h + h/2)
            // quando Y e UV ocupam pitch*altura cada um, back-to-back.
            // Cobre packed (pitch==width) E alinhado (w=550 -> pitch real
            // 560 medido; o stride do media type reporta a largura visível,
            // não o pitch — confiar nele gerava skew diagonal).
            var planeRows = (long)height + height / 2;
            if (planeRows > 0 && currentLength % planeRows == 0)
            {
                var pitch = (int)((long)currentLength / planeRows);
                if (pitch >= width && pitch <= width + 8192)
                {
                    if (_diagFrames < 3)
                    {
                        _diagFrames++;
                        _logger.Debug($"[Media] NV12 pitch len-derived={pitch} declared={declaredStride} len={currentLength} w={width} h={height}");
                    }
                    CopyNv12(lockedPtr, currentLength, width, height, pitch);
                    return;
                }
            }

            if (declaredStride >= width)
            {
                if (_diagFrames < 3)
                {
                    _diagFrames++;
                    _logger.Debug($"[Media] NV12 pitch declared={declaredStride} len={currentLength} w={width} h={height}");
                }
                CopyNv12(lockedPtr, currentLength, width, height, declaredStride);
                return;
            }

            var packed = (long)width * height + (long)width * (height / 2);
            if (currentLength == packed)
            {
                CopyNv12(lockedPtr, currentLength, width, height, width);
                return;
            }

            throw new InvalidOperationException(
                $"NV12 stride unknown and buffer not packed ({currentLength} != {packed}); use WPF video fallback");
        }
        finally
        {
            buffer.Unlock();
        }
    }

    private void CopyBgra(IntPtr source, uint currentLength, int width, int height, int stride)
    {
        if (stride < width * 4) return;

        var required = (long)(height - 1) * stride + width * 4;
        if (currentLength < required)
            throw new InvalidOperationException($"Video buffer too small: {currentLength} < {required}");

        var frameSize = width * height * 4;
        byte[]? destination;
        lock (_gate) destination = _latest;
        if (destination == null || destination.Length != frameSize)
            destination = new byte[frameSize];

        var rowBytes = width * 4;
        if (!_bottomUp && stride == rowBytes)
        {
            // Common MF case: packed top-down rows, one native copy is enough.
            Marshal.Copy(source, destination, 0, frameSize);
        }
        else
        {
            for (var y = 0; y < height; y++)
            {
                var sourceRow = _bottomUp ? height - 1 - y : y;
                Marshal.Copy(IntPtr.Add(source, sourceRow * stride), destination, y * rowBytes, rowBytes);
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
            _yPlane = null;
            _uvPlane = null;
            _newFrame = true;
        }
    }

    private int _diagFrames;

    private void CopyNv12(IntPtr source, uint currentLength, int width, int height, int stride)
    {
        if (stride < width || (width & 1) != 0 || (height & 1) != 0) return;

        var ySize = width * height;
        var uvRows = height / 2;
        var uvSize = width * uvRows;

        // NV12 is Y first, then interleaved UV. The UV plane usually starts at
        // stride * height, but accept a packed Y plane as well.
        var uvOffset = (long)stride * height;
        var uvEnd = uvOffset + (long)stride * uvRows;
        if (uvEnd > currentLength)
        {
            uvOffset = ySize;
            uvEnd = uvOffset + (long)stride * uvRows;
            if (uvEnd > currentLength)
                throw new InvalidOperationException($"NV12 buffer too small: {currentLength} < {uvEnd}");
        }

        // Diagnóstico de layout: se currentLength excede uvEnd de forma
        // consistente, o pitch real pode ser maior que o stride declarado —
        // copiar com stride errado produz skew diagonal ("vídeo distorcido").
        if (_diagFrames < 3)
        {
            _diagFrames++;
            _logger.Debug($"[Media] NV12 layout w={width} h={height} stride={stride} len={currentLength} uvOff={uvOffset} uvEnd={uvEnd} slack={currentLength - uvEnd}");
        }

        byte[] yPlane, uvPlane;
        lock (_gate) { yPlane = _yPlane ?? new byte[ySize]; uvPlane = _uvPlane ?? new byte[uvSize]; }
        if (yPlane.Length != ySize) yPlane = new byte[ySize];
        if (uvPlane.Length != uvSize) uvPlane = new byte[uvSize];

        if (stride == width)
        {
            Marshal.Copy(source, yPlane, 0, ySize);
            Marshal.Copy(IntPtr.Add(source, checked((int)uvOffset)), uvPlane, 0, uvSize);
        }
        else
        {
            for (var row = 0; row < height; row++)
                Marshal.Copy(IntPtr.Add(source, row * stride), yPlane, row * width, width);
            for (var row = 0; row < uvRows; row++)
                Marshal.Copy(IntPtr.Add(source, checked((int)uvOffset) + row * stride), uvPlane, row * width, width);
        }

        lock (_gate)
        {
            _yPlane = yPlane;
            _uvPlane = uvPlane;
            _latest = null;
            _newFrame = true;
        }
    }

    public bool TryConsumeNv12(out byte[] y, out byte[] uv)
    {
        lock (_gate)
        {
            if (!_isNv12 || !_newFrame || _yPlane == null || _uvPlane == null)
            {
                y = Array.Empty<byte>();
                uv = Array.Empty<byte>();
                return false;
            }

            // Hand the renderer a private copy: the decode thread keeps
            // ownership of _yPlane/_uvPlane and may overwrite them while the
            // GL thread is still uploading the previous frame.
            _newFrame = false;
            y = (byte[])_yPlane.Clone();
            uv = (byte[])_uvPlane.Clone();
            return true;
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
        var watch = Stopwatch.StartNew();
        try
        {
            if (_reader != null)
            {
                try { _reader.Flush(MediaFoundationInterop.MF_SOURCE_READER_FIRST_VIDEO_STREAM); } catch { }
                _logger.Debug($"[MF] close flush {watch.ElapsedMilliseconds}ms");
                Marshal.ReleaseComObject(_reader);
                _reader = null;
            }
        }
        catch { }
        finally
        {
            _logger.Debug($"[MF] close reader {watch.ElapsedMilliseconds}ms");
            ReleaseRuntime();
            _logger.Debug($"[MF] close runtime {watch.ElapsedMilliseconds}ms");
            lock (_gate)
            {
                _latest = null;
                _yPlane = null;
                _uvPlane = null;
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
}
