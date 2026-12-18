namespace Vj_S0le_0.Media;

/// <summary>
/// Playback transport for video sources: loop region (in/out points),
/// ping-pong direction and speed. Implemented by the file-video sources;
/// images, webcams and generated sources ignore it.
/// </summary>
public enum VideoLoopMode
{
    /// <summary>Play once through the region, then hold the last frame.</summary>
    Once = 0,
    /// <summary>Loop the region (whole clip when no out point is set).</summary>
    Loop = 1,
    /// <summary>Forward then backward through the region, forever.</summary>
    PingPong = 2
}

public interface IVideoTransport
{
    /// <summary>Current playback position in seconds from the start of the file.</summary>
    double PositionSeconds { get; }

    /// <summary>Apply transport settings. Values are clamped; unchanged settings are cheap no-ops.</summary>
    void SetTransport(VideoLoopMode mode, double inPoint, double outPoint, double speed);

    /// <summary>Seek to an absolute position in seconds. Best effort.</summary>
    bool SeekTo(double seconds);

    /// <summary>
    /// True once playback has finished the transport region in
    /// <see cref="VideoLoopMode.Once"/> (last frame held). Loop and
    /// ping-pong never report it. Folder playlists use it to advance to
    /// the next clip.
    /// </summary>
    bool EndReached { get; }
}
