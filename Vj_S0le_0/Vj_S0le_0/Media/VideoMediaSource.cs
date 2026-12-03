using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Vj_S0le_0.Core;

namespace Vj_S0le_0.Media;

public sealed class VideoMediaSource : IMediaSource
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
            player.MediaEnded += (_, __) => { try { player.Position = TimeSpan.Zero; player.Play(); } catch { } };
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

        // if still loading after timeout, mark faulted
        if (State == MediaSourceState.Loading && (DateTimeOffset.UtcNow - _openedAt).TotalSeconds > 8)
        {
            State = MediaSourceState.Faulted;
            LastError = "Video open timeout or unsupported codec";
            _logger.Warn($"[Media] Video timeout/unsupported: {Uri}");
            return;
        }

        if (State != MediaSourceState.Ready) return;
        try
        {
            if (p.Position == _lastPos) return; // no new frame
            _lastPos = p.Position;

            int w, h; RenderTargetBitmap? rtb;
            lock (_gate) { w = _w; h = _h; rtb = _rtb; }
            if (rtb == null || w <= 0 || h <= 0 || _dv == null) return;

            using (var dc = _dv.RenderOpen())
            {
                dc.DrawVideo(p, new Rect(0, 0, w, h));
            }
            rtb.Render(_dv);
            var buf = new byte[w * h * 4];
            rtb.CopyPixels(buf, w * 4, 0);
            // PBGRA -> BGRA (unpremultiply roughly for alpha 255 common case)
            UnpremultiplyBgra(buf);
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

    private static void UnpremultiplyBgra(byte[] buf)
    {
        for (int i = 0; i < buf.Length; i += 4)
        {
            var a = buf[i + 3];
            if (a == 0 || a == 255) continue;
            buf[i + 0] = (byte)Math.Min(255, buf[i + 0] * 255 / a);
            buf[i + 1] = (byte)Math.Min(255, buf[i + 1] * 255 / a);
            buf[i + 2] = (byte)Math.Min(255, buf[i + 2] * 255 / a);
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
