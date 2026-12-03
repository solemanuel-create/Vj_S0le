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

    public void Open()
    {
        State = MediaSourceState.Missing;
        LastError = "Media not found";
        _logger.Warn($"[Media] Missing source: {Uri}");
    }

    public void Update(double deltaTime) { }

    public void Close()
    {
        State = MediaSourceState.Unloaded;
    }

    public void Dispose()
    {
        Close();
    }
}
