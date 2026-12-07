using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Vj_S0le_0.Core;

namespace Vj_S0le_0.Media;

/// <summary>
/// Records the composited output to an H.264 MP4 using Media Foundation's
/// SinkWriter (built into Windows - no ffmpeg install needed). This is the
/// "Record" idea from Resolume: the show keeps running while the file is
/// written.
///
/// Capture happens on the render thread (glReadPixels) and encoding on a
/// dedicated thread. When the encoder cannot keep up, frames are dropped
/// instead of stalling the output - a VJ never wants a stutter on the wall.
/// </summary>
public sealed class VideoRecorder : IDisposable
{
    private const int QueueCapacity = 6;
    private const int BufferPoolSize = 3;
    private const long Hns = 10_000_000; // Stopwatch/TimeSpan ticks per second

    private readonly ILogger _logger;
    private readonly object _gate = new();

    private BlockingCollection<Frame>? _queue;
    private ConcurrentBag<byte[]>? _pool;
    private Thread? _thread;
    private ManualResetEventSlim? _ready;
    private Stopwatch? _clock;

    private volatile bool _recording;
    private volatile bool _failed;
    private Exception? _startError;
    private string _path = "";
    private int _width;
    private int _height;
    private int _fps = 60;
    private int _bitrate;
    private int _frameBytes;
    private long _framesSubmitted;
    private long _framesWritten;
    private long _framesDropped;
    private long _framesSkipped;
    private long _bytes;
    private long _lastCaptureTicks = long.MinValue;

    public VideoRecorder(ILogger logger) => _logger = logger;

    public bool IsRecording => _recording;
    public string Path => _path;
    public int Width => _width;
    public int Height => _height;
    public int Fps => _fps;
    public int Bitrate => _bitrate;
    public int FramesSubmitted => (int)Interlocked.Read(ref _framesSubmitted);
    public int FramesWritten => (int)Interlocked.Read(ref _framesWritten);
    public int FramesDropped => (int)Interlocked.Read(ref _framesDropped);
    public int FramesSkipped => (int)Interlocked.Read(ref _framesSkipped);
    public long Bytes => Interlocked.Read(ref _bytes);
    public double Seconds => _clock?.Elapsed.TotalSeconds ?? 0;
    public string? LastError { get; private set; }

    // Bottom-center comes straight from the GL framebuffer; top-center is a
    // copy used by the smoke to prove the file is not upside down after the
    // flip. Center column avoids letterbox/pillarbox bars.
    public PixelSample LastBottomCenter { get; private set; }
    public PixelSample LastTopCenter { get; private set; }

    public readonly record struct PixelSample(byte B, byte G, byte R);

    /// <summary>
    /// Start a recording. Width/height are rounded down to even numbers because
    /// H.264 4:2:0 needs even dimensions. Returns false (with <see cref="LastError"/>)
    /// when the encoder is not available on this machine.
    /// </summary>
    public bool Start(string path, int width, int height, int fps = 60, int bitrate = 0)
    {
        lock (_gate)
        {
            if (_recording) return false;
            if (width < 16 || height < 16)
            {
                LastError = "viewport too small";
                return false;
            }

            _width = width & ~1;
            _height = height & ~1;
            _fps = Math.Clamp(fps, 1, 240);
            _bitrate = bitrate > 0 ? bitrate : Math.Max(4_000_000, _width * _height * _fps / 8);
            _frameBytes = _width * _height * 4;
            _path = path;
            _framesSubmitted = 0;
            _framesWritten = 0;
            _framesDropped = 0;
            _framesSkipped = 0;
            _bytes = 0;
            _lastCaptureTicks = long.MinValue;
            _failed = false;
            _startError = null;
            LastError = null;

            try
            {
                var dir = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path));
                if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
            }
            catch (Exception ex)
            {
                LastError = "cannot create folder: " + ex.Message;
                return false;
            }

            _queue = new BlockingCollection<Frame>(new ConcurrentQueue<Frame>(), QueueCapacity);
            _pool = new ConcurrentBag<byte[]>();
            for (var i = 0; i < BufferPoolSize; i++) _pool.Add(new byte[_frameBytes]);
            _ready = new ManualResetEventSlim(false);
            _thread = new Thread(EncodeLoop) { IsBackground = true, Name = "VideoRecorder" };
            _thread.Start();

            _ready.Wait(8000);
            if (_startError != null)
            {
                LastError = _startError.Message;
                CleanupAfterStartFailure();
                return false;
            }

            _clock = Stopwatch.StartNew();
            _recording = true;
            _logger.Info($"[Recorder] Recording {System.IO.Path.GetFileName(path)} {_width}x{_height}@{_fps} bitrate={_bitrate}");
            return true;
        }
    }

    /// <summary>
    /// Render-thread side: rent a frame buffer. Captures every rendered frame
    /// (the file carries real timestamps, so the playback speed is correct
    /// even when the render rate is not exactly the nominal fps). Returns null
    /// only while the encoder queue is full, i.e. frames are dropped instead
    /// of stalling the show.
    /// </summary>
    public byte[]? TryRentFrame()
    {
        if (!_recording || _failed) return null;
        var clock = _clock;
        var pool = _pool;
        if (clock == null || pool == null) return null;

        if (!pool.TryTake(out var buffer))
        {
            Interlocked.Increment(ref _framesDropped);
            return null;
        }

        _lastCaptureTicks = clock.Elapsed.Ticks;
        return buffer;
    }

    /// <summary>Render-thread side: hand a filled buffer to the encoder.</summary>
    public void SubmitFrame(byte[] buffer)
    {
        var clock = _clock;
        var queue = _queue;
        var pool = _pool;
        if (clock == null || queue == null || pool == null)
        {
            ReturnFrame(buffer);
            return;
        }

        var stride = _width * 4;
        var center = (_width / 2) * 4;
        var top = (_height - 1) * stride + center;
        if (center + 4 <= buffer.Length && top + 4 <= buffer.Length)
        {
            LastBottomCenter = new PixelSample(buffer[center], buffer[center + 1], buffer[center + 2]);
            LastTopCenter = new PixelSample(buffer[top], buffer[top + 1], buffer[top + 2]);
        }

        try
        {
            if (!queue.TryAdd(new Frame(buffer, clock.Elapsed.Ticks)))
            {
                Interlocked.Increment(ref _framesDropped);
                pool.Add(buffer);
                return;
            }
        }
        catch (InvalidOperationException)
        {
            // Stop() already closed the queue; the tail of the recording is lost.
            Interlocked.Increment(ref _framesDropped);
            pool.Add(buffer);
            return;
        }

        Interlocked.Increment(ref _framesSubmitted);
    }

    public void ReturnFrame(byte[] buffer) => _pool?.Add(buffer);

    /// <summary>Stop, drain the queue, finalize the MP4 and return the final size.</summary>
    public void Stop()
    {
        Thread? thread;
        BlockingCollection<Frame>? queue;
        lock (_gate)
        {
            if (_thread == null) return;
            _recording = false;
            queue = _queue;
            thread = _thread;
            _thread = null;
        }

        try { queue?.CompleteAdding(); } catch { }
        if (thread != null && thread != Thread.CurrentThread && !thread.Join(TimeSpan.FromSeconds(20)))
            _logger.Warn("[Recorder] finalize timed out (file may be incomplete)");

        var seconds = Seconds;
        lock (_gate)
        {
            if (File.Exists(_path))
            {
                try { Interlocked.Exchange(ref _bytes, new FileInfo(_path).Length); } catch { }
            }
            _queue?.Dispose();
            _queue = null;
            _pool = null;
            _clock = null;
            _ready?.Dispose();
            _ready = null;
        }

        _logger.Info($"[Recorder] Stopped {System.IO.Path.GetFileName(_path)} frames={FramesWritten} dropped={FramesDropped} bytes={Bytes} seconds={seconds:F2}"
                     + (LastError != null ? $" error={LastError}" : ""));
    }

    public void Dispose() => Stop();

    private void CleanupAfterStartFailure()
    {
        _recording = false;
        try { _queue?.CompleteAdding(); } catch { }
        _thread?.Join(TimeSpan.FromSeconds(5));
        _thread = null;
        _queue?.Dispose();
        _queue = null;
        _pool = null;
        _ready?.Dispose();
        _ready = null;
    }

    private void EncodeLoop()
    {
        IMFSinkWriter? writer = null;
        var mfStarted = false;
        var streamIndex = 0u;
        var lastTimestamp = 0L;
        var firstDuration = Math.Max(1, Hns / _fps);
        var flipped = new byte[_frameBytes];

        try
        {
            if (!MediaFoundationRuntime.Acquire(out var mfError))
                throw new InvalidOperationException("MFStartup failed: " + mfError);
            mfStarted = true;

            var hr = MediaFoundationInterop.MFCreateSinkWriterFromURL(_path, IntPtr.Zero, null, out writer);
            if (hr < 0) throw new COMException("MFCreateSinkWriterFromURL failed", hr);

            var target = CreateVideoType(MediaFoundationInterop.MFVideoFormat_H264, _bitrate, null);
            try
            {
                hr = writer.AddStream(target, out streamIndex);
                if (hr < 0) throw new COMException("AddStream failed", hr);
            }
            finally
            {
                Marshal.ReleaseComObject(target);
            }

            var input = CreateVideoType(MediaFoundationInterop.MFVideoFormat_RGB32, 0, _width * 4);
            try
            {
                hr = writer.SetInputMediaType(streamIndex, input, null);
                if (hr < 0) throw new COMException("SetInputMediaType failed", hr);
            }
            finally
            {
                Marshal.ReleaseComObject(input);
            }

            hr = writer.BeginWriting();
            if (hr < 0) throw new COMException("BeginWriting failed", hr);
            _ready?.Set();

            foreach (var frame in _queue!.GetConsumingEnumerable())
            {
                // glReadPixels is bottom-up; Media Foundation RGB32 with a
                // positive stride is top-down, so flip the rows once.
                var stride = _width * 4;
                for (var y = 0; y < _height; y++)
                    Buffer.BlockCopy(frame.Data, (_height - 1 - y) * stride, flipped, y * stride, stride);

                var duration = lastTimestamp == 0 ? firstDuration : Math.Max(1, frame.Timestamp - lastTimestamp);
                WriteFrame(writer, streamIndex, flipped, frame.Timestamp, duration);
                lastTimestamp = frame.Timestamp;
                Interlocked.Increment(ref _framesWritten);
                _pool?.Add(frame.Data);
            }

            var finalHr = writer.Finalize_();
            if (finalHr < 0) _logger.Warn($"[Recorder] finalize returned 0x{finalHr:X8}");
            Marshal.ReleaseComObject(writer);
            writer = null;

            if (File.Exists(_path))
            {
                try { Interlocked.Exchange(ref _bytes, new FileInfo(_path).Length); } catch { }
            }
            _logger.Info($"[Recorder] Encoded {FramesWritten} frame(s) in {lastTimestamp / (double)Hns:F2}s dropped={FramesDropped} bytes={Bytes}");
        }
        catch (Exception ex)
        {
            _failed = true;
            LastError = ex.Message;
            _logger.Error("[Recorder] encode failed", ex);
        }
        finally
        {
            _ready?.Set();
            _recording = false;
            if (writer != null)
            {
                try { writer.Finalize_(); } catch { }
                try { Marshal.ReleaseComObject(writer); } catch { }
            }
            if (mfStarted) MediaFoundationRuntime.Release();
        }
    }

    private IMFMediaType CreateVideoType(Guid subtype, int bitrate, int? stride)
    {
        var hr = MediaFoundationInterop.MFCreateMediaType(out var type);
        if (hr < 0) throw new COMException("MFCreateMediaType failed", hr);

        var size = ((ulong)(uint)_width << 32) | (uint)_height;
        var rate = ((ulong)(uint)_fps << 32) | 1;
        var par = ((ulong)1 << 32) | 1;

        type.SetGUID(MediaFoundationInterop.MF_MT_MAJOR_TYPE, MediaFoundationInterop.MFMediaType_Video);
        type.SetGUID(MediaFoundationInterop.MF_MT_SUBTYPE, subtype);
        type.SetUINT32(MediaFoundationInterop.MF_MT_INTERLACE_MODE, MediaFoundationInterop.MFVideoInterlace_Progressive);
        type.SetUINT64(MediaFoundationInterop.MF_MT_FRAME_SIZE, size);
        type.SetUINT64(MediaFoundationInterop.MF_MT_FRAME_RATE, rate);
        type.SetUINT64(MediaFoundationInterop.MF_MT_PIXEL_ASPECT_RATIO, par);
        if (bitrate > 0) type.SetUINT32(MediaFoundationInterop.MF_MT_AVG_BITRATE, (uint)bitrate);
        if (stride is { } value) type.SetUINT32(MediaFoundationInterop.MF_MT_DEFAULT_STRIDE, (uint)value);
        return type;
    }

    private static void WriteFrame(IMFSinkWriter writer, uint streamIndex, byte[] pixels, long timestamp, long duration)
    {
        var hr = MediaFoundationInterop.MFCreateMemoryBuffer((uint)pixels.Length, out var buffer);
        if (hr < 0) throw new COMException("MFCreateMemoryBuffer failed", hr);

        try
        {
            hr = buffer.Lock(out var ptr, out _, out _);
            if (hr < 0) throw new COMException("IMFMediaBuffer.Lock failed", hr);
            try
            {
                Marshal.Copy(pixels, 0, ptr, pixels.Length);
            }
            finally
            {
                buffer.Unlock();
            }

            hr = buffer.SetCurrentLength((uint)pixels.Length);
            if (hr < 0) throw new COMException("SetCurrentLength failed", hr);

            hr = MediaFoundationInterop.MFCreateSample(out var sample);
            if (hr < 0) throw new COMException("MFCreateSample failed", hr);
            try
            {
                hr = sample.AddBuffer(buffer);
                if (hr < 0) throw new COMException("IMFSample.AddBuffer failed", hr);
                hr = sample.SetSampleTime(timestamp);
                if (hr < 0) throw new COMException("SetSampleTime failed", hr);
                hr = sample.SetSampleDuration(duration);
                if (hr < 0) throw new COMException("SetSampleDuration failed", hr);
                hr = writer.WriteSample(streamIndex, sample);
                if (hr < 0) throw new COMException("WriteSample failed", hr);
            }
            finally
            {
                Marshal.ReleaseComObject(sample);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(buffer);
        }
    }

    private sealed record Frame(byte[] Data, long Timestamp);
}
