using System;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Vj_S0le_0.Core;

namespace Vj_S0le_0.Media;

public sealed class ImageMediaSource : IMediaSource
{
    private readonly ILogger _logger;

    public ImageMediaSource(string id, string uri, ILogger logger)
    {
        Id = id;
        Uri = uri;
        _logger = logger;
    }

    public string Id { get; }
    public string Uri { get; }
    public MediaSourceKind Kind => MediaSourceKind.Image;
    public MediaSourceState State { get; private set; } = MediaSourceState.Unloaded;
    public string? LastError { get; private set; }
    public int Width { get; private set; }
    public int Height { get; private set; }
    public byte[]? PixelsBgra { get; private set; }
    public bool HasNewFrame { get; private set; }

    public void Open()
    {
        try
        {
            State = MediaSourceState.Loading;
            var path = Uri;
            if (!File.Exists(path))
            {
                State = MediaSourceState.Missing;
                LastError = "File not found";
                return;
            }

            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.UriSource = new Uri(path, UriKind.Absolute);
            bmp.EndInit();
            bmp.Freeze();

            var converted = new FormatConvertedBitmap(bmp, PixelFormats.Bgra32, null, 0);
            converted.Freeze();

            Width = converted.PixelWidth;
            Height = converted.PixelHeight;
            var stride = Width * 4;
            PixelsBgra = new byte[stride * Height];
            converted.CopyPixels(PixelsBgra, stride, 0);
            HasNewFrame = true;
            State = MediaSourceState.Ready;
            _logger.Info($"[Media] Image loaded: {Path.GetFileName(path)} {Width}x{Height}");
        }
        catch (Exception ex)
        {
            State = MediaSourceState.Faulted;
            LastError = ex.Message;
            _logger.Error($"[Media] Image load failed: {Uri}", ex);
        }
    }

    public void Update(double deltaTime) { }

    public byte[]? ConsumeFrame()
    {
        if (!HasNewFrame) return null;
        HasNewFrame = false;
        return PixelsBgra;
    }

    public void Close()
    {
        State = MediaSourceState.Unloaded;
        PixelsBgra = null;
        HasNewFrame = false;
    }

    public void Dispose() => Close();
}
