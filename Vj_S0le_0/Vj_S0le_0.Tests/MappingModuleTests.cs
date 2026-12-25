using System;
using System.IO;
using Vj_S0le_0.Mapping;
using Vj_S0le_0.Media;
using Vj_S0le_0.Project;
using Xunit;

namespace Vj_S0le_0.Tests;

public sealed class MappingModuleTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "vj-mapping-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    [Fact]
    public void SurfaceCornerAndMaskEdits_DoNotChangeSiblingLayerOrProgramTransform()
    {
        Directory.CreateDirectory(_dir);
        var logger = new NullLogger();
        var project = new ProjectModule(logger, Path.Combine(_dir, "t.vjs0le.json"));
        project.Initialize();
        var media = new MediaModule(logger);
        media.Initialize();
        var mapping = new MappingModule(project, media, logger);
        mapping.Initialize();
        var first = mapping.AddSurface("A", "");
        var second = mapping.AddSurface("B", "");
        var layer = new LayerData { Name = "video", MediaUri = "img:video.png" };
        project.Current.Scenes[0].Layers.Add(layer);
        project.Current.OutputTransform.Scale = 1.75;

        Assert.True(mapping.SetCorner(0, 1, 0.85, 0.05));
        mapping.SetMaskMode(0, "inside");

        Assert.Equal(0.85, first.Corners[1].X, 6);
        Assert.Equal(0.05, first.Corners[1].Y, 6);
        Assert.Equal("inside", first.MaskMode);
        Assert.True(second.CornersEqual(new SurfaceData()));
        Assert.Equal("none", second.MaskMode);
        Assert.Equal(1.0, layer.TransformScaleX);
        Assert.Equal(0.0, layer.TransformRotation);
        Assert.Equal(1.75, project.Current.OutputTransform.Scale);
    }
}