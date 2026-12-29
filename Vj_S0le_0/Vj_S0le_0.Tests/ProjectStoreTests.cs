using System;
using System.IO;
using System.Linq;
using System.Text;
using Vj_S0le_0.Project;
using Xunit;

namespace Vj_S0le_0.Tests;

public class ProjectStoreTests : IDisposable
{
    private readonly string _dir;

    public ProjectStoreTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "vj-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { /* best-effort */ }
    }

    [Fact]
    public void SaveLoad_RoundTripsDocument()
    {
        var store = new ProjectStore(new NullLogger());
        var path = Path.Combine(_dir, "test.vjs0le.json");
        var doc = new ProjectDocument { Name = "store-test" };
        doc.Wall.Screens.AddRange(new[] { 0, 1 });
        doc.Wall.ConsoleScreen = 0;
        doc.OutputTransform.Scale = 0.8;
        doc.Scenes.Add(new SceneData { Name = "A" });

        store.Save(doc, path);
        var loaded = store.Load(path);

        Assert.Equal("store-test", loaded.Name);
        Assert.Equal(new[] { 0, 1 }, loaded.Wall.Screens);
        Assert.Equal(0, loaded.Wall.ConsoleScreen);
        Assert.Equal(0.8, loaded.OutputTransform.Scale);
        Assert.Single(loaded.Scenes);
        Assert.Equal("A", loaded.Scenes[0].Name);
    }

    [Fact]
    public void Save_SanitizesStateBeforePersistence()
    {
        var store = new ProjectStore(new NullLogger());
        var path = Path.Combine(_dir, "sanitize-on-save.vjs0le.json");
        var doc = new ProjectDocument();
        doc.Generative.Trail = 0.99;
        doc.OutputTransform.Scale = 99;

        store.Save(doc, path);
        var loaded = store.Load(path);

        Assert.Equal(0.985, doc.Generative.Trail);
        Assert.Equal(8.0, doc.OutputTransform.Scale);
        Assert.Equal(doc.Generative.Trail, loaded.Generative.Trail);
        Assert.Equal(doc.OutputTransform.Scale, loaded.OutputTransform.Scale);
    }

    [Fact]
    public void LightingPatch_Combine_Is_Normalized_On_Load()
    {
        var store = new ProjectStore(new NullLogger());
        var path = Path.Combine(_dir, "patch-combine.vjs0le.json");
        var doc = new ProjectDocument();
        doc.Lighting.Patches.Add(new LightingPatch { Channel = 1, Combine = "ADD" });
        doc.Lighting.Patches.Add(new LightingPatch { Channel = 2, Combine = "bogus" });
        doc.Lighting.Patches.Add(new LightingPatch { Channel = 3 }); // default "replace"

        store.Save(doc, path);
        var loaded = store.Load(path);

        Assert.Equal("add", loaded.Lighting.Patches[0].Combine);
        Assert.Equal("replace", loaded.Lighting.Patches[1].Combine);
        Assert.Equal("replace", loaded.Lighting.Patches[2].Combine);
    }

    [Fact]
    public void Lighting_Smoothing_And_Sensitivity_Are_Clamped_On_Load()
    {
        var store = new ProjectStore(new NullLogger());
        var path = Path.Combine(_dir, "lighting-sliders.vjs0le.json");
        var doc = new ProjectDocument();
        doc.Lighting.Smoothing = 5.0;     // > 0.95
        doc.Lighting.Sensitivity = -2.0;  // < 0

        store.Save(doc, path);
        var loaded = store.Load(path);

        Assert.Equal(0.95, loaded.Lighting.Smoothing, 3);
        Assert.Equal(0.0, loaded.Lighting.Sensitivity, 3);
    }

    [Fact]
    public void LayerGenMode_InvalidNulled_AliasNormalized_OnLoad()
    {
        var store = new ProjectStore(new NullLogger());
        var path = Path.Combine(_dir, "layer-gen.vjs0le.json");
        var doc = new ProjectDocument();
        doc.Scenes.Add(new SceneData { Name = "S" });
        doc.Scenes[0].Layers.Add(new LayerData { Name = "bad", GenMode = "not-a-mode" });
        doc.Scenes[0].Layers.Add(new LayerData { Name = "alias", GenMode = "FBM" });
        doc.Scenes[0].Layers.Add(new LayerData { Name = "ok", GenMode = "particles" });

        store.Save(doc, path);
        var loaded = store.Load(path);

        Assert.Null(loaded.Scenes[0].Layers[0].GenMode);
        Assert.Equal("noise", loaded.Scenes[0].Layers[1].GenMode);
        Assert.Equal("particles", loaded.Scenes[0].Layers[2].GenMode);
    }

    [Fact]
    public void LayerFitMode_Normalized_OnLoad()
    {
        var store = new ProjectStore(new NullLogger());
        var path = Path.Combine(_dir, "layer-fit.vjs0le.json");
        var doc = new ProjectDocument();
        doc.Scenes.Add(new SceneData { Name = "S" });
        doc.Scenes[0].Layers.Add(new LayerData { Name = "bad", FitMode = "bogus" });
        doc.Scenes[0].Layers.Add(new LayerData { Name = "upper", FitMode = "COVER" });
        doc.Scenes[0].Layers.Add(new LayerData { Name = "ok", FitMode = "stretch" });
        doc.Scenes[0].Layers.Add(new LayerData { Name = "auto" });

        store.Save(doc, path);
        var loaded = store.Load(path);

        Assert.Null(loaded.Scenes[0].Layers[0].FitMode);
        Assert.Equal("cover", loaded.Scenes[0].Layers[1].FitMode);
        Assert.Equal("stretch", loaded.Scenes[0].Layers[2].FitMode);
        Assert.Null(loaded.Scenes[0].Layers[3].FitMode);
    }

    [Fact]
    public void LayerGenScale_DefaultsAndClamps_OnLoad()
    {
        var store = new ProjectStore(new NullLogger());
        var path = Path.Combine(_dir, "layer-gen-scale.vjs0le.json");
        var doc = new ProjectDocument();
        doc.Scenes.Add(new SceneData { Name = "S" });
        doc.Scenes[0].Layers.Add(new LayerData { Name = "default" });
        doc.Scenes[0].Layers.Add(new LayerData { Name = "clamped", GenScale = 99 });
        doc.Scenes[0].Layers.Add(new LayerData { Name = "clamped-low", GenScale = 0 });
        doc.Scenes[0].Layers[1].GenOpacity = 1.4;
        doc.Scenes[0].Layers[2].GenOpacity = -0.2;
        store.Save(doc, path);
        var loaded = store.Load(path);
        Assert.Equal(1.0, loaded.Scenes[0].Layers[0].GenScale, 3);
        Assert.Equal(4.0, loaded.Scenes[0].Layers[1].GenScale, 3);
        Assert.Equal(0.1, loaded.Scenes[0].Layers[2].GenScale, 3);
        Assert.Equal(0.7, loaded.Scenes[0].Layers[0].GenOpacity, 3);
        Assert.Equal(1.0, loaded.Scenes[0].Layers[1].GenOpacity, 3);
        Assert.Equal(0.0, loaded.Scenes[0].Layers[2].GenOpacity, 3);
    }

    [Fact]
    public void LoadOrCreate_ReturnsFactoryWhenMissing()
    {
        var store = new ProjectStore(new NullLogger());
        var path = Path.Combine(_dir, "missing.vjs0le.json");

        var doc = store.LoadOrCreate(path, () => new ProjectDocument { Name = "created" });

        Assert.Equal("created", doc.Name);
    }

    [Fact]
    public void Load_SanitizesInvalidValuesAndNullSections()
    {
        var store = new ProjectStore(new NullLogger());
        var path = Path.Combine(_dir, "invalid.vjs0le.json");
        var json = """
        {
          "schema_version": 12,
          "name": "invalid",
          "generative": { "mode": "unknown", "speed": 99, "scale": -1, "trail": 0, "alpha": 2 },
          "output_transform": { "scale": 99, "offset_x": -2, "offset_y": 2 },
          "wall": { "enabled": true, "screens": [-1, 1, 1], "console_screen": -4 },
          "scenes": [{ "name": "A", "layers": [{ "opacity": 2 }] }],
          "cinema": { "bpm": 0 }
        }
        """;
        File.WriteAllText(path, json, new UTF8Encoding(false));

        var loaded = store.Load(path);

        Assert.Equal("noise", loaded.Generative.Mode);
        Assert.Equal(8.0, loaded.Generative.Speed);
        Assert.Equal(0.1, loaded.Generative.Scale);
        Assert.Equal(0.80, loaded.Generative.Trail);
        Assert.Equal(1.0, loaded.Generative.Alpha);
        Assert.Equal(8.0, loaded.OutputTransform.Scale);
        Assert.Equal(-1.0, loaded.OutputTransform.OffsetX);
        Assert.Equal(1.0, loaded.OutputTransform.OffsetY);
        Assert.Equal(new[] { 1 }, loaded.Wall.Screens);
        Assert.Equal(-1, loaded.Wall.ConsoleScreen);
        Assert.True(loaded.Wall.Enabled);
        Assert.Equal(1.0, loaded.Scenes.Single().Layers.Single().Opacity);
        // bpm 0 is valid: it means "free-running seconds", not a tempo.
        Assert.Equal(0.0, loaded.Cinema.Bpm);
    }

    [Theory]
    [InlineData("kinect_depth")]
    [InlineData("kinect_skeleton")]
    [InlineData("webcam_motion")]
    [InlineData("synthetic")]
    public void Load_PreservesSupportedTrackingSources(string source)
    {
        var store = new ProjectStore(new NullLogger());
        var path = Path.Combine(_dir, "tracking-" + source + ".vjs0le.json");
        File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(new { schema_version = 29, tracking = new { enabled = true, source } }),
            new UTF8Encoding(false));
        Assert.Equal(source, store.Load(path).Tracking.Source);
    }

    [Fact]
    public void Load_SanitizesTrackingSettings()
    {
        var store = new ProjectStore(new NullLogger());
        var path = Path.Combine(_dir, "tracking-sanitize.vjs0le.json");
        var json = """
        {
          "schema_version": 13,
          "name": "tracking",
          "tracking": { "enabled": true, "source": "blob_magic", "smoothing": 9.9, "midi_channel": 42 }
        }
        """;
        File.WriteAllText(path, json, new UTF8Encoding(false));

        var loaded = store.Load(path);

        Assert.Equal("kinect_skeleton", loaded.Tracking.Source);
        Assert.Equal(0.95, loaded.Tracking.Smoothing);
        Assert.Equal(15, loaded.Tracking.MidiChannel);
        Assert.True(loaded.Tracking.Enabled);
    }

    [Fact]
    public void Load_LegacyHandOscTrackingFallsBackToDefaultSource()
    {
        // Hand tracking (Fase 24) removido em 2026-12-28: projetos antigos com
        // source "hand_osc" caem para a fonte padrão (kinect_skeleton) e o
        // campo legado finger_mode é ignorado na desserialização.
        var store = new ProjectStore(new NullLogger());
        var path = Path.Combine(_dir, "legacy-hand-osc.vjs0le.json");
        var json = """
        {
          "schema_version": 13,
          "name": "legacy-hand-osc",
          "tracking": { "enabled": true, "source": "hand_osc", "finger_mode": "portal" }
        }
        """;
        File.WriteAllText(path, json, new UTF8Encoding(false));

        var loaded = store.Load(path);
        Assert.Equal("kinect_skeleton", loaded.Tracking.Source);
        Assert.True(loaded.Tracking.Enabled);
    }

    [Fact]
    public void Load_MigratesSl3000FromEnttecProToOpenDmxRaw()
    {
        // Bug: SL3000 e Enttec Open DMX (raw 250k). Projetos antigos salvaram
        // enttec_pro por engano — o LED piscava mas os ParLeds nao reagiam.
        var store = new ProjectStore(new NullLogger());
        var path = Path.Combine(_dir, "sl3000-migration.vjs0le.json");
        var json = """
        {
          "schema_version": 20,
          "name": "sl3000-migration",
          "lighting": {
            "enabled": true,
            "interface_profile": "sl3000",
            "outputs": [{ "protocol": "enttec_pro", "target": "COM3", "enabled": true, "fps": 40 }]
          }
        }
        """;
        File.WriteAllText(path, json, new UTF8Encoding(false));

        var loaded = store.Load(path);
        var output = Assert.Single(loaded.Lighting.Outputs);

        Assert.Equal("serial", output.Protocol);
        Assert.Equal("COM3", output.Target);
        Assert.True(output.Enabled);
    }

    [Fact]
    public void Load_KeepsGenericDmxOnEnttecPro()
    {
        var store = new ProjectStore(new NullLogger());
        var path = Path.Combine(_dir, "generic-pro.vjs0le.json");
        var json = """
        {
          "schema_version": 20,
          "name": "generic-pro",
          "lighting": {
            "interface_profile": "generic_dmx",
            "outputs": [{ "protocol": "enttec_pro", "target": "COM4", "enabled": true }]
          }
        }
        """;
        File.WriteAllText(path, json, new UTF8Encoding(false));

        var loaded = store.Load(path);

        Assert.Equal("enttec_pro", Assert.Single(loaded.Lighting.Outputs).Protocol);
    }

    [Fact]
    public void Load_RepairsExplicitlyNullSections()
    {
        var store = new ProjectStore(new NullLogger());
        var path = Path.Combine(_dir, "null-sections.vjs0le.json");
        var json = """
        {
          "schema_version": 12,
          "generative": null,
          "output_transform": null,
          "wall": { "screens": null, "scenes": null },
          "scenes": [null],
          "cinema": null
        }
        """;
        File.WriteAllText(path, json, new UTF8Encoding(false));

        var loaded = store.Load(path);

        Assert.NotNull(loaded.Generative);
        Assert.NotNull(loaded.OutputTransform);
        Assert.NotNull(loaded.Wall.Screens);
        Assert.NotNull(loaded.Wall.Scenes);
        Assert.NotNull(loaded.Scenes);
        Assert.NotNull(loaded.Cinema);
    }

    /// <summary>
    /// A null collection inside the JSON used to kill the matching module at
    /// Initialize (the ModuleManager swallowed the exception, so the module
    /// stayed dead for the whole set instead of crashing loudly). Every
    /// collection the modules iterate has to come back non-null.
    /// </summary>
    [Fact]
    public void Load_RepairsNullCollectionsUsedByModules()
    {
        var store = new ProjectStore(new NullLogger());
        var path = Path.Combine(_dir, "null-collections.vjs0le.json");
        var json = """
        {
          "schema_version": 12,
          "scenes": [{ "name": "A", "layers": null }],
          "presets": null,
          "surfaces": null,
          "mapping_routes": null,
          "media_bank": null,
          "metadata": null,
          "midi": { "mappings": null },
          "cinema": { "cues": null },
          "piano": null,
          "audio": null,
          "shader": null
        }
        """;
        File.WriteAllText(path, json, new UTF8Encoding(false));

        var loaded = store.Load(path);

        Assert.NotNull(loaded.Scenes[0].Layers);
        Assert.NotNull(loaded.Presets);
        Assert.NotNull(loaded.Surfaces);
        Assert.NotNull(loaded.MappingRoutes);
        Assert.NotNull(loaded.MediaBank);
        Assert.NotNull(loaded.Metadata);
        Assert.NotNull(loaded.Midi.Mappings);
        Assert.NotNull(loaded.Cinema.Cues);
        Assert.NotNull(loaded.Piano);
        Assert.NotNull(loaded.Audio);
        Assert.NotNull(loaded.Shader);
    }

    /// <summary>
    /// Null *elements* inside a list are as fatal as a null list: a null
    /// scene killed SceneModule.RebuildLayers on "scenes[index].Layers".
    /// Scenes keep their index (cues, MIDI mappings and wall cells address
    /// them by index), so a null scene becomes an empty one instead of being
    /// dropped.
    /// </summary>
    [Fact]
    public void Load_RepairsNullElementsInsideCollections()
    {
        var store = new ProjectStore(new NullLogger());
        var path = Path.Combine(_dir, "null-elements.vjs0le.json");
        var json = """
        {
          "schema_version": 12,
          "scenes": [null, { "name": "B", "layers": [null] }],
          "presets": [null],
          "surfaces": [null],
          "media_bank": [null],
          "midi": { "mappings": [null] },
          "cinema": { "cues": [null] },
          "advanced_output": { "screens": [null, { "name": "P", "slices": [null] }] }
        }
        """;
        File.WriteAllText(path, json, new UTF8Encoding(false));

        var loaded = store.Load(path);

        // The null scene keeps slot 0 so scene indices stay stable.
        Assert.Equal(2, loaded.Scenes.Count);
        Assert.NotNull(loaded.Scenes[0]);
        Assert.Equal("B", loaded.Scenes[1].Name);
        Assert.NotNull(loaded.Scenes[1].Layers);
        Assert.Empty(loaded.Scenes[1].Layers);
        Assert.Empty(loaded.Presets);
        Assert.Empty(loaded.Surfaces);
        Assert.Empty(loaded.MediaBank);
        Assert.Empty(loaded.Midi.Mappings);
        Assert.Empty(loaded.Cinema.Cues);
        Assert.Single(loaded.AdvancedOutput.Screens);
        Assert.Equal("P", loaded.AdvancedOutput.Screens[0].Name);
        Assert.Empty(loaded.AdvancedOutput.Screens[0].Slices);
    }

    /// <summary>
    /// A surface without corners would collapse the homography, so null
    /// corners fall back to the full-screen square instead of an empty list.
    /// </summary>
    [Fact]
    public void Load_RepairsNullSurfaceCornersWithUnitSquare()
    {
        var store = new ProjectStore(new NullLogger());
        var path = Path.Combine(_dir, "null-corners.vjs0le.json");
        var json = """
        {
          "schema_version": 12,
          "surfaces": [{ "name": "S", "corners": null }]
        }
        """;
        File.WriteAllText(path, json, new UTF8Encoding(false));

        var loaded = store.Load(path);

        var surface = Assert.Single(loaded.Surfaces);
        Assert.Equal(4, surface.Corners.Count);
        Assert.Equal(0.0, surface.Corners[0].X);
        Assert.Equal(1.0, surface.Corners[2].X);
    }

    [Fact]
    public void Load_PreservesNewGenerativeModes()
    {
        var store = new ProjectStore(new NullLogger());
        var path = Path.Combine(_dir, "new-generative-modes.vjs0le.json");

        foreach (var mode in new[] { "rotoscope", "signals" })
        {
            File.WriteAllText(path, $"{{ \"schema_version\": 12, \"generative\": {{ \"mode\": \"{mode}\" }} }}", new UTF8Encoding(false));
            Assert.Equal(mode, store.Load(path).Generative.Mode);
        }
    }

    [Fact]
    public void SaveLoad_RoundTripsAdvancedOutputPreset()
    {
        var store = new ProjectStore(new NullLogger());
        var path = Path.Combine(_dir, "advanced-output.vjs0le.json");
        var doc = new ProjectDocument();
        doc.AdvancedOutput.Enabled = true;
        doc.AdvancedOutput.UseUvRemap = true;
        var screen = new AdvancedScreenData { Name = "Projector", Width = 1280, Height = 720 };
        screen.Slices.Add(new AdvancedSliceData
        {
            SourceSurfaceId = "surface-a",
            InputRect = new AdvancedRect { X = 0.1, Y = 0.2, Width = 0.4, Height = 0.5 },
            OutputQuad = AdvancedPoint.UnitSquare(),
            ColorCorrection = new AdvancedColorCorrection { Brightness = 1.2, Red = 0.8 }
        });
        doc.AdvancedOutput.Screens.Add(screen);

        store.Save(doc, path);
        var loaded = store.Load(path);

        var slice = Assert.Single(Assert.Single(loaded.AdvancedOutput.Screens).Slices);
        Assert.True(loaded.AdvancedOutput.Enabled);
        Assert.True(loaded.AdvancedOutput.UseUvRemap);
        Assert.Equal(1280, loaded.AdvancedOutput.Screens[0].Width);
        Assert.Equal(0.4, slice.InputRect.Width);
        Assert.Equal("surface-a", slice.SourceSurfaceId);
        Assert.Equal(0.8, slice.ColorCorrection.Red);
    }

    [Fact]
    public void Load_SanitizesAdvancedOutputGeometry()
    {
        var store = new ProjectStore(new NullLogger());
        var path = Path.Combine(_dir, "invalid-advanced-output.vjs0le.json");
        var json = """
        {
          "schema_version": 12,
          "advanced_output": {
            "enabled": true,
            "editor_mode": "invalid",
            "snap_distance": 9,
            "screens": [{
              "width": 99999,
              "height": 0,
              "slices": [{
                "opacity": 9,
                "input_rect": { "x": -1, "y": 2, "width": 9, "height": -1 },
                "output_quad": [{ "x": -2, "y": 2 }]
              }]
            }]
          }
        }
        """;
        File.WriteAllText(path, json, new UTF8Encoding(false));

        var loaded = store.Load(path);
        var screen = Assert.Single(loaded.AdvancedOutput.Screens);
        var slice = Assert.Single(screen.Slices);

        Assert.Equal("output", loaded.AdvancedOutput.EditorMode);
        Assert.Equal(0.25, loaded.AdvancedOutput.SnapDistance);
        Assert.Equal(16384, screen.Width);
        Assert.Equal(1, screen.Height);
        Assert.Equal(1.0, slice.Opacity);
        Assert.Equal(4, slice.OutputQuad.Count);
        Assert.InRange(slice.InputRect.X, 0, 1);
        Assert.InRange(slice.InputRect.Y, 0, 1);
    }

    [Fact]
    public void Load_SanitizesMaskPolygon()
    {
        var store = new ProjectStore(new NullLogger());
        var path = Path.Combine(_dir, "mask-polygon.vjs0le.json");
        var json = """
        {
          "schema_version": 12,
          "advanced_output": {
            "screens": [{
              "slices": [{
                "source_mode": "bogus",
                "mask": {
                  "enabled": true,
                  "feather": 9,
                  "polygon": [
                    { "x": -1, "y": 0.5 },
                    { "x": 0.5, "y": 2 },
                    { "x": 1, "y": 1 }
                  ]
                }
              }]
            }]
          }
        }
        """;
        File.WriteAllText(path, json, new UTF8Encoding(false));

        var loaded = store.Load(path);
        var slice = Assert.Single(Assert.Single(loaded.AdvancedOutput.Screens).Slices);
        var mask = slice.Mask;

        Assert.Equal("program", slice.SourceMode);
        Assert.True(mask.Enabled);
        Assert.Equal(1.0, mask.Feather);
        Assert.Equal(3, mask.Polygon.Count);
        Assert.All(mask.Polygon, point =>
        {
            Assert.InRange(point.X, 0, 1);
            Assert.InRange(point.Y, 0, 1);
        });
    }

    [Fact]
    public void Legacy_Shader_Aliases_Are_Migrated_On_Load()
    {
        // depth-fog.fs foi renomeado para audio-spectrum.fs (2026-12-29):
        // projetos antigos com o nome no shader global, nas celulas de wall ou
        // em layer fx continuam abrindo com o arquivo atual (sem "Ausente").
        var store = new ProjectStore(new NullLogger());
        var path = Path.Combine(_dir, "legacy-shader-alias.vjs0le.json");
        var json = """
        {
          "schema_version": 29,
          "shader": { "file": "depth-fog.fs" },
          "wall": { "shaders": ["depth-fog.fs", "plasma.fs", "DEPTH-FOG.FS"] },
          "scenes": [
            {
              "name": "S",
              "layers": [
                {
                  "name": "L",
                  "effects": [ { "mode": "fs:depth-fog.fs" }, { "mode": "fs:plasma.fs" } ]
                }
              ]
            }
          ]
        }
        """;
        File.WriteAllText(path, json, new UTF8Encoding(false));

        var loaded = store.Load(path);

        Assert.Equal("audio-spectrum.fs", loaded.Shader.File);
        Assert.Equal(new[] { "audio-spectrum.fs", "plasma.fs", "audio-spectrum.fs" }, loaded.Wall.Shaders);
        var effects = loaded.Scenes[0].Layers[0].Effects;
        Assert.NotNull(effects);
        Assert.Equal("fs:audio-spectrum.fs", effects![0].Mode);
        Assert.Equal("fs:plasma.fs", effects[1].Mode);
    }
}
