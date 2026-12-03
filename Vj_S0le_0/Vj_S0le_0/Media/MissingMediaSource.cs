using Vj_S0le_0.Core;

namespace Vj_S0le_0.Media;

public sealed class MissingMediaSource : IMediaSource
{
    private readonly ILogger _logger;

    public MissingMediaSource(string id, string uri, ILogger logger)
    {
        Id = id;
        Uri = uri;
        _logger = logger;
    }

    public string Id { get; }
    public string Uri { get; }
    public MediaSourceKind Kind => MediaSourceKind.Unknown;
    public MediaSourceState State { get; private set; } = MediaSourceState.Missing;
    public string? LastError { get; private set; }
    public int Width { get; private set; }
    public int Height { get; private set; }
    public byte[]? PixelsBgra { get; private set; }
    public bool HasNewFrame { get; private set; }

    public void Open()
    {
        State = MediaSourceState.Missing;
        LastError = "Media not found or unsupported";
        // 2x2 magenta/black placeholder BGRA
        Width = 2; Height = 2;
        PixelsBgra = new byte[]
        {
            255,0,255,255,  0,0,0,255,
            0,0,0,255,      255,0,255,255
        };
        HasNewFrame = true;
        _logger.Warn($"[Media] Missing/unsupported source: {Uri}");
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
        HasNewFrame = false;
    }

    public void Dispose()
    {
        Close();
    }
}
