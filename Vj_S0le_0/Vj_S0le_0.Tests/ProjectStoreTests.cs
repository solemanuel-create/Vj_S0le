using System;
using System.IO;
using System.Linq;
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
}
