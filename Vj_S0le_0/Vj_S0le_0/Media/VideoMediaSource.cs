using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Vj_S0le_0.Core;

namespace Vj_S0le_0.Media;

public sealed class VideoMediaSource : IMediaSource, IVideoTransport
{
    private readonly ILogger _logger;
    private readonly object _gate = new();
    private MediaPlayer? _player;
    private DrawingVisual? _dv;
    private RenderTargetBitmap? _rtb;
    private byte[]? _latest;
    private int _w, _h;
    private bool _newFrame;
    private TimeSpan _lastPos = TimeSpan.MinValue;
    private DateTimeOffset _openedAt;

    private VideoLoopMode _loopMode = VideoLoopMode.Loop;
    private double _inPoint;
    private double _outPoint = -1;
    private double _speed = 1.0;
    private int _direction = 1;
    private bool _finished;
    private double _frameStep = 1.0 / 30.0;

    public VideoMediaSource(string id, string uri, ILogger logger)
    {
        Id = id;
        Uri = uri;
        _logger = logger;
    }

    public string Id { get; }
    public string Uri { get; }
    public MediaSourceKind Kind => MediaSourceKind.Video;
    public MediaSourceState State { get; private set; } = MediaSourceState.Unloaded;
    public string? LastError { get; private set; }
    public int Width { get { lock (_gate) return _w; } }
    public int Height { get { lock (_gate) return _h; } }
    public byte[]? PixelsBgra { get { lock (_gate) return _latest; } }
    public bool HasNewFrame { get { lock (_gate) return _newFrame; } }

    public double PositionSeconds
    {
        get { var p = _player; return p == null ? 0 : p.Position.TotalSeconds; }
    }

    /// <inheritdoc/>
    public bool EndReached => _finished;

    public void SetTransport(VideoLoopMode mode, double inPoint, double outPoint, double speed)
    {
        _loopMode = mode;
        _inPoint = Math.Max(0, inPoint);
        _outPoint = outPoint > _inPoint ? outPoint : -1;
        _speed = Math.Clamp(speed, 0.25, 4.0);
        _finished = false;
    }

    public bool SeekTo(double seconds)
    {
        var p = _player;
        if (p == null || State != MediaSourceState.Ready) return false;
        try
        {
            p.Position = TimeSpan.FromSeconds(Math.Max(0, seconds));
            _lastPos = TimeSpan.MinValue;
            _finished = false;
            _direction = 1;
            return true;
        }
        catch { return false; }
    }

    public void Open()
    {
        try
        {
            if (!File.Exists(Uri))
            {
                State = MediaSourceState.Missing;
                LastError = "File not found";
                return;
            }

            var player = new MediaPlayer { ScrubbingEnabled = true, Volume = 0 };
            player.MediaFailed += (_, e) => { State = MediaSourceState.Faulted; LastError = e.ErrorException?.Message; _logger.Error($"[Media] Video failed: {Uri}", e.ErrorException); };
            player.MediaEnded += (_, __) =>
            {
                if (_loopMode == VideoLoopMode.Once) { _finished = true; return; }
                try { player.Position = TimeSpan.FromSeconds(_inPoint); player.Play(); } catch { }
            };
            player.MediaOpened += (_, __) =>
            {
                lock (_gate)
                {
                    _w = player.NaturalVideoWidth > 0 ? player.NaturalVideoWidth : 640;
                    _h = player.NaturalVideoHeight > 0 ? player.NaturalVideoHeight : 360;
                    _rtb = new RenderTargetBitmap(_w, _h, 96, 96, PixelFormats.Pbgra32);
                    _latest = new byte[_w * _h * 4];
                    State = MediaSourceState.Ready;
                }
                _logger.Info($"[Media] Video ready: {Path.GetFileName(Uri)} {_w}x{_h}");
            };

            player.Open(new Uri(Uri, UriKind.Absolute));
            player.Play();
            _player = player;
            _dv = new DrawingVisual();
            _openedAt = DateTimeOffset.UtcNow;
            State = MediaSourceState.Loading;
        }
        catch (Exception ex)
        {
            State = MediaSourceState.Faulted;
            LastError = ex.Message;
            _logger.Error($"[Media] Video open failed: {Uri}", ex);
        }
    }

    public void Update(double deltaTime)
    {
        var p = _player;
        if (p == null) return;

        if (State == MediaSourceState.Loading && (DateTimeOffset.UtcNow - _openedAt).TotalSeconds > 8)
        {
            State = MediaSourceState.Faulted;
            LastError = "Video open timeout or unsupported codec";
            _logger.Warn($"[Media] Video timeout/unsupported: {Uri}");
            return;
        }

        if (State != MediaSourceState.Ready || _finished) return;
        try
        {
            var pos = p.Position.TotalSeconds;
            var end = _outPoint > 0 ? _outPoint : double.MaxValue;

            if (_direction > 0 && pos >= end)
            {
                if (_loopMode == VideoLoopMode.Once) { _finished = true; return; }
                if (_loopMode == VideoLoopMode.PingPong) { _direction = -1; }
                else { SeekTo(_inPoint); return; }
            }
            else if (_direction < 0 && pos <= _inPoint)
            {
                _direction = 1;
                SeekTo(_inPoint);
                return;
            }
            else if (_direction < 0)
            {
                // Reverse playback by stepping the position back each tick.
                SeekTo(Math.Max(_inPoint, pos - _frameStep / Math.Max(_speed, 0.01)));
                return;
            }

            if (p.Position == _lastPos) return; // no new frame
            _lastPos = p.Position;

            int w, h; RenderTargetBitmap? rtb; byte[]? buf;
            lock (_gate) { w = _w; h = _h; rtb = _rtb; buf = _latest; }
            if (rtb == null || w <= 0 || h <= 0 || _dv == null) return;
            if (buf == null || buf.Length != w * h * 4) buf = new byte[w * h * 4];

            using (var dc = _dv.RenderOpen())
            {
                dc.DrawVideo(p, new Rect(0, 0, w, h));
            }
            rtb.Render(_dv);
            rtb.CopyPixels(buf, w * 4, 0);
            // Opaque video: PBGRA alpha is typically 255, so skip unpremultiply for speed.
            lock (_gate)
            {
                _latest = buf;
                _newFrame = true;
            }
        }
        catch (Exception ex)
        {
            State = MediaSourceState.Faulted;
            LastError = ex.Message;
            _logger.Error($"[Media] Video frame failed: {Uri}", ex);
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
        try { _player?.Stop(); _player?.Close(); } catch { }
        _player = null;
        _rtb = null;
        State = MediaSourceState.Unloaded;
    }

    public void Dispose() => Close();
}
