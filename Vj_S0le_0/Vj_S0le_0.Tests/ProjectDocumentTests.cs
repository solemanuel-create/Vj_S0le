using Vj_S0le_0.Project;
using Xunit;

namespace Vj_S0le_0.Tests;

public class ProjectDocumentTests
{
    [Fact]
    public void SchemaVersion_IsCurrent()
    {
        Assert.Equal(ProjectDocument.CurrentSchemaVersion, new ProjectDocument().SchemaVersion);
        Assert.Equal(29, ProjectDocument.CurrentSchemaVersion);
    }

    [Fact]
    public void JsonRoundTrip_PreservesLayerGenMode()
    {
        var doc = new ProjectDocument();
        doc.Scenes.Add(new SceneData { Name = "S" });
        doc.Scenes[0].Layers.Add(new LayerData { Name = "fx", GenMode = "particles" });
        doc.Scenes[0].Layers.Add(new LayerData { Name = "fit", FitMode = "cover" });
        doc.Scenes[0].Layers.Add(new LayerData { Name = "plain" });

        var back = ProjectDocument.FromJson(doc.ToJson());

        Assert.NotNull(back);
        Assert.Equal("particles", back!.Scenes[0].Layers[0].GenMode);
        Assert.Equal("cover", back.Scenes[0].Layers[1].FitMode);
        Assert.Null(back.Scenes[0].Layers[2].GenMode);
        Assert.Null(back.Scenes[0].Layers[2].FitMode);
    }

    [Fact]
    public void JsonRoundTrip_PreservesLayerSyncOffset()
    {
        var doc = new ProjectDocument();
        doc.Scenes.Add(new SceneData { Name = "S" });
        doc.Scenes[0].Layers.Add(new LayerData { Name = "clip", SyncOffset = -0.35 });
        doc.Scenes[0].Layers.Add(new LayerData { Name = "plain" });

        var back = ProjectDocument.FromJson(doc.ToJson());

        Assert.NotNull(back);
        Assert.Equal(-0.35, back!.Scenes[0].Layers[0].SyncOffset, 3);
        Assert.Equal(0.0, back.Scenes[0].Layers[1].SyncOffset);
    }

    [Fact]
    public void JsonRoundTrip_PreservesLayerPlaylistDir()
    {
        var doc = new ProjectDocument();
        doc.Scenes.Add(new SceneData { Name = "S" });
        doc.Scenes[0].Layers.Add(new LayerData { Name = "deck", PlaylistDir = @"C:\media\clips" });
        doc.Scenes[0].Layers.Add(new LayerData { Name = "plain" });

        var back = ProjectDocument.FromJson(doc.ToJson());

        Assert.NotNull(back);
        Assert.Equal(@"C:\media\clips", back!.Scenes[0].Layers[0].PlaylistDir);
        Assert.Equal("", back.Scenes[0].Layers[1].PlaylistDir);
    }

    [Fact]
    public void JsonRoundTrip_PreservesAudioInputDriver()
    {
        var doc = new ProjectDocument();
        Assert.Equal("mme", doc.Audio.InputDriver);

        doc.Audio.InputDriver = "wasapi";
        var back = ProjectDocument.FromJson(doc.ToJson());
        Assert.Equal("wasapi", back!.Audio.InputDriver);

        // Projetos antigos (sem a chave) caem no default validado — a
        // migracao em si e' coberta pelos testes de ProjectStore.
        var legacy = ProjectDocument.FromJson("{\"schema_version\":27,\"audio\":{}}");
        Assert.Equal("mme", legacy!.Audio.InputDriver);
    }

    [Fact]
    public void JsonRoundTrip_PreservesWorkspaceClipGridPreference()
    {
        var doc = new ProjectDocument();
        doc.Ui.Workspaces.Add(new UiWorkspaceData { Name = "PERFORMANCE", ClipGrid = true });

        var back = ProjectDocument.FromJson(doc.ToJson());

        Assert.True(Assert.Single(back!.Ui.Workspaces).ClipGrid);
    }

    [Fact]
    public void ShaderFxResolutionScale_RoundTrips()
    {
        var doc = new ProjectDocument();
        Assert.Equal(1.0, doc.Shader.LayerFxResolutionScale);
        doc.Shader.LayerFxResolutionScale = 1.5;
        var back = ProjectDocument.FromJson(doc.ToJson());
        Assert.NotNull(back);
        Assert.Equal(1.5, back!.Shader.LayerFxResolutionScale);
    }

    [Fact]
    public void LayerFitMode_Normalize_ValidInvalid()
    {
        Assert.Equal("fit", LayerData.NormalizeFitMode("FIT"));
        Assert.Equal("cover", LayerData.NormalizeFitMode(" cover "));
        Assert.Equal("stretch", LayerData.NormalizeFitMode("stretch"));
        Assert.Equal("native", LayerData.NormalizeFitMode("NATIVE"));
        Assert.Null(LayerData.NormalizeFitMode("bogus"));
        Assert.Null(LayerData.NormalizeFitMode(null));
        Assert.Null(LayerData.NormalizeFitMode("  "));
    }

    [Fact]
    public void KinectSettings_DefaultsEnabled_AndRoundTrips()
    {
        var doc = new ProjectDocument();
        Assert.True(doc.Kinect.Enabled);

        var back = ProjectDocument.FromJson(doc.ToJson());
        Assert.NotNull(back);
        Assert.True(back!.Kinect.Enabled);

        doc.Kinect.Enabled = false;
        var off = ProjectDocument.FromJson(doc.ToJson());
        Assert.False(off!.Kinect.Enabled);
    }

    [Fact]
    public void JsonRoundTrip_PreservesWallAndTransform()
    {
        var doc = new ProjectDocument();
        doc.Wall.Enabled = true;
        doc.Wall.Screens.AddRange(new[] { 0, 1 });
        doc.Wall.ConsoleScreen = 0;
        doc.Wall.Scenes.AddRange(new[] { 2, 3 });
        doc.OutputTransform.Scale = 1.5;
        doc.OutputTransform.OffsetX = -0.25;
        doc.OutputTransform.OffsetY = 0.5;

        var back = ProjectDocument.FromJson(doc.ToJson());

        Assert.NotNull(back);
        Assert.True(back!.Wall.Enabled);
        Assert.Equal(new[] { 0, 1 }, back.Wall.Screens);
        Assert.Equal(0, back.Wall.ConsoleScreen);
        Assert.Equal(new[] { 2, 3 }, back.Wall.Scenes);
        Assert.Equal(1.5, back.OutputTransform.Scale);
        Assert.Equal(-0.25, back.OutputTransform.OffsetX);
        Assert.Equal(0.5, back.OutputTransform.OffsetY);
    }

    [Fact]
    public void JsonRoundTrip_PreservesMappingRoutes()
    {
        var doc = new ProjectDocument();
        doc.MappingRoutes.Add(new MappingRouteData
        {
            LayerId = "layer-1",
            SurfaceId = "surface-1",
            ScreenId = "screen-1",
            SliceId = "slice-1"
        });

        var back = ProjectDocument.FromJson(doc.ToJson());

        var route = Assert.Single(back!.MappingRoutes);
        Assert.Equal("layer-1", route.LayerId);
        Assert.Equal("surface-1", route.SurfaceId);
        Assert.Equal("screen-1", route.ScreenId);
        Assert.Equal("slice-1", route.SliceId);
    }

    [Fact]
    public void V11Json_WithoutOutputTransform_GetsDefaults()
    {
        var json = """
        {
          "schema_version": 11,
          "name": "legacy",
          "wall": { "enabled": true, "screens": [1], "console_screen": 0 }
        }
        """;

        var doc = ProjectDocument.FromJson(json);

        Assert.NotNull(doc);
        Assert.Equal("legacy", doc!.Name);
        Assert.True(doc.Wall.Enabled);
        Assert.Equal(1, doc.Wall.Screens.Single());
        Assert.Equal(0, doc.Wall.ConsoleScreen);
        Assert.Equal(1.0, doc.OutputTransform.Scale);
        Assert.Equal(0.0, doc.OutputTransform.OffsetX);
        Assert.Equal(0.0, doc.OutputTransform.OffsetY);
        // v13 tracking defaults (neutral/off)
        Assert.False(doc.Tracking.Enabled);
        Assert.Equal("kinect_skeleton", doc.Tracking.Source);
    }

    [Fact]
    public void JsonRoundTrip_PreservesTrackingSettings()
    {
        var doc = new ProjectDocument();
        doc.Tracking.Enabled = true;
        doc.Tracking.Source = "webcam_motion";
        doc.Tracking.Webcam = "webcam:1";
        doc.Tracking.Smoothing = 0.5;

        var back = ProjectDocument.FromJson(doc.ToJson());

        Assert.NotNull(back);
        Assert.True(back!.Tracking.Enabled);
        Assert.Equal("webcam_motion", back.Tracking.Source);
        Assert.Equal("webcam:1", back.Tracking.Webcam);
        Assert.Equal(0.5, back.Tracking.Smoothing);
    }

    [Fact]
    public void Clone_ProducesIndependentCopy()
    {
        var doc = new ProjectDocument();
        doc.Wall.Screens.Add(1);
        var clone = doc.Clone();
        clone.Wall.Screens.Add(2);

        Assert.Single(doc.Wall.Screens);
        Assert.Equal(2, clone.Wall.Screens.Count);
    }
}
