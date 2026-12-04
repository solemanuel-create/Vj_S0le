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
        Assert.Equal(1.0, loaded.Cinema.Bpm);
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
}
