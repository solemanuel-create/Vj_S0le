using Vj_S0le_0.Core;

namespace Vj_S0le_0.Media;

/// <summary>
/// Placeholder for a layer that has no media assigned yet (created by the
/// // LAYERS "+" button). Produces a fully transparent 2x2 frame so the
/// renderer draws an invisible quad instead of the magenta MissingMediaSource
/// checkerboard — the layer stays selectable in the UI until real content
/// (media file, camera, generative shader) is assigned to it.
/// </summary>
public sealed class EmptyMediaSource : IMediaSource
{
    public EmptyMediaSource(string id = "empty", string uri = "")
    {
        Id = id;
        Uri = uri;
    }

    public string Id { get; }
    public string Uri { get; }
    public MediaSourceKind Kind => MediaSourceKind.Unknown;
    public MediaSourceState State { get; private set; } = MediaSourceState.Ready;
    public string? LastError => null;
    public int Width { get; private set; }
    public int Height { get; private set; }
    public byte[]? PixelsBgra { get; private set; }
    public bool HasNewFrame { get; private set; }

    public void Open()
    {
        Width = 2;
        Height = 2;
        // BGRA fully transparent — the quad composites as nothing.
        PixelsBgra = new byte[2 * 2 * 4];
        HasNewFrame = true;
        State = MediaSourceState.Ready;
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
        HasNewFrame = false;
        State = MediaSourceState.Unloaded;
    }

    public void Dispose() => Close();
}
