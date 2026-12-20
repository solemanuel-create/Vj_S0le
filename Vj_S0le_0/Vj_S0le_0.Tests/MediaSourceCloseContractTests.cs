using System.IO;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Pins the "closed source serves no frame" contract for realtime capture
/// sources. <c>NdiMediaSource.Close</c> already nulls its frame buffers;
/// webcam/kinect kept serving the last frame after OFF, which left a
/// frozen image composited (cached texture + _genVideoSrc) — the bug behind
/// "desliguei a câmera e a imagem ficou congelada".
///
/// The render-side guards (DrawLayer/EnsureGenVideoFrame skip
/// MediaSourceState.Unloaded) are GL-bound and verified by smoke; this test
/// freezes the source-side half: every capture source that keeps a
/// latest-frame buffer must clear it in Close().
/// </summary>
public class MediaSourceCloseContractTests
{
    private static string RepoFile(params string[] parts)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (Directory.GetFiles(dir.FullName, "Vj_S0le_0.slnx").Length > 0)
                break;
            dir = dir.Parent;
        }
        Assert.NotNull(dir);
        return Path.Combine(new[] { dir!.FullName, "Vj_S0le_0" }.Concat(parts).ToArray());
    }

    public static IEnumerable<object[]> CaptureSources => new[]
    {
        new object[] { "WebcamMediaSource.cs" },
        new object[] { "KinectMediaSource.cs" },
        new object[] { "NdiMediaSource.cs" },
    };

    [Theory]
    [MemberData(nameof(CaptureSources))]
    public void Close_Clears_Last_Frame_Buffer(string fileName)
    {
        var src = File.ReadAllText(RepoFile("Media", fileName));

        var closeIdx = src.IndexOf("public void Close()", StringComparison.Ordinal);
        Assert.True(closeIdx >= 0, $"{fileName}: Close() not found");
        var closeBody = src.Substring(closeIdx, Math.Min(2500, src.Length - closeIdx));

        Assert.Contains("_latest = null", closeBody);
        Assert.Contains("_newFrame = false", closeBody);
    }

    [Fact]
    public void WebcamMediaSource_Close_Resets_Dimensions()
    {
        var src = File.ReadAllText(RepoFile("Media", "WebcamMediaSource.cs"));
        var closeIdx = src.IndexOf("public void Close()", StringComparison.Ordinal);
        var closeBody = src.Substring(closeIdx, Math.Min(2500, src.Length - closeIdx));

        // Width/Height alimentam o quad da layer e o frame-forward do
        // tracking — zerar evita geometria fantasma após o OFF.
        Assert.Contains("_w = 0", closeBody);
        Assert.Contains("_h = 0", closeBody);
    }
}
