using System;
using System.IO;
using Vj_S0le_0.Project;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Project files must not capture the build directory. A video art piece gets
/// copied to another machine and opened from a different build config; if the
/// document stores absolute .../bin/Debug/... paths, the visuals are lost.
/// </summary>
public class MediaPathPortabilityTests
{
    [Fact]
    public void AppRelativePathBecomesPortable()
    {
        var inside = Path.Combine(AppContext.BaseDirectory, "media", "clip.mp4");
        var portable = ProjectStore.ToPortableMediaPath(inside);

        Assert.False(Path.IsPathFullyQualified(portable), "app media must be stored relative");
        Assert.DoesNotContain('\\', portable); // forward slashes keep JSON portable
        Assert.Equal("media/clip.mp4", portable);
    }

    [Fact]
    public void PortablePathResolvesBackToTheSameFile()
    {
        var portable = "media/clip.mp4";
        var resolved = ProjectStore.ResolveMediaPath(portable);

        Assert.Equal(Path.Combine(AppContext.BaseDirectory, "media", "clip.mp4"), resolved);
        Assert.Equal(portable, ProjectStore.ToPortableMediaPath(resolved));
    }

    [Fact]
    public void ExternalAbsolutePathIsLeftAlone()
    {
        // User media elsewhere on disk cannot be made portable; rewriting it
        // would silently break the link on the machine it does exist on.
        var external = Path.Combine(Path.GetTempPath(), "elsewhere", "clip.mp4");
        Assert.Equal(external, ProjectStore.ToPortableMediaPath(external));
        Assert.Equal(external, ProjectStore.ResolveMediaPath(external));
    }

    [Fact]
    public void PathFromSiblingBuildBecomesPortable()
    {
        // Real case: a project saved by Debug opened from Release carried
        // ...\bin\Debug\net10.0-...\media\scene-a.png and silently survived as
        // an absolute path. It must collapse back to media/scene-a.png.
        var appRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", ".."));
        // Sibling build = a different config dir, so the path is NOT under the
        // current BaseDirectory and exercises the bin-marker branch.
        var other = Path.Combine(appRoot, "bin", "Release", "net10.0-windows10.0.22621", "media", "scene-a.png");

        var portable = ProjectStore.ToPortableMediaPath(other);

        Assert.False(Path.IsPathFullyQualified(portable), "a sibling-build path must not stay absolute");
        // Collapses to the shared media root — the only portable form that
        // ResolveMediaPath can re-anchor under the current build.
        Assert.Equal("media/scene-a.png", portable);
        Assert.Equal(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "media", "scene-a.png")),
            ProjectStore.ResolveMediaPath(portable));
    }

    [Fact]
    public void ConfigPathSquattingWithoutMediaRootIsNotTouched()
    {
        // Guard against over-eager rewriting: a bin/<Config>/ path that is not
        // an app layout must stay absolute.
        var stray = Path.Combine(Path.GetTempPath(), "bin", "Debug", "some.dll");
        Assert.Equal(stray, ProjectStore.ToPortableMediaPath(stray));
    }

    [Fact]
    public void EmptyAndRelativePathsAreStable()
    {
        Assert.Equal("", ProjectStore.ToPortableMediaPath(""));
        Assert.Equal("", ProjectStore.ResolveMediaPath(""));
        Assert.Equal("media/a.png", ProjectStore.ToPortableMediaPath("media/a.png"));
        Assert.Equal("media/a.png", ProjectStore.ToPortableMediaPath(ProjectStore.ResolveMediaPath("media/a.png")));
    }
}