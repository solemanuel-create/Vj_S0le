namespace Vj_S0le_0.Media;

public enum MediaSourceKind
{
    Unknown = 0,
    Image,
    Video,
    Webcam,
    Ndi,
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
    // True when a frame is available in whatever format this source produces.
    // NV12 sources have no PixelsBgra, so callers should use this for readiness.
    bool HasFrame => PixelsBgra != null;
    void Open();
    void Update(double deltaTime);
    byte[]? ConsumeFrame();
    void Close();
}

/// <summary>
/// Optional path for sources that publish GPU point-cloud frames in the
/// KFB1 16-byte record layout (u32 count + f32 xyz + u8 rgba per point).
/// Implemented by kinect:pointcloud3d* (real depth) and by 2D sources in
/// :pointcloud mode (webcam:/ndi:// — luminance-as-depth synthesis).
/// </summary>
public interface IPointCloudSource
{
    bool IsPointCloud { get; }
    bool TryGetPointCloudFrame(out byte[]? buffer, out int count);
}

/// <summary>
/// Optional path for sources that can hand out NV12 planes so the renderer
/// can convert color on the GPU instead of the CPU.
/// </summary>
public interface INv12Source
{
    bool IsNv12 { get; }
    bool TryConsumeNv12(out byte[] y, out byte[] uv);
    bool UsesBt709 { get; }
    bool UsesFullRange { get; }
}
