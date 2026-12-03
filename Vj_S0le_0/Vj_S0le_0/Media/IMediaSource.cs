namespace Vj_S0le_0.Media;

public enum MediaSourceKind
{
    Unknown = 0,
    Image,
    Video,
    Webcam,
    Generated
}

public enum MediaSourceState
{
    Unloaded = 0,
    Loading,
    Ready,
    Missing,
    Faulted,
    Ended
}

public sealed record MediaFrameInfo(int Width, int Height, double TimestampSeconds);

public interface IMediaSource : IDisposable
{
    string Id { get; }
    string Uri { get; }
    MediaSourceKind Kind { get; }
    MediaSourceState State { get; }
    string? LastError { get; }
    int Width { get; }
    int Height { get; }
    byte[]? PixelsBgra { get; }
    bool HasNewFrame { get; }
    void Open();
    void Update(double deltaTime);
    byte[]? ConsumeFrame();
    void Close();
}
