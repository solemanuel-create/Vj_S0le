using System;
using System.IO;
using System.Linq;
using Vj_S0le_0.Media;
using Vj_S0le_0.Project;
using Vj_S0le_0.Scenes;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Regression coverage for SceneModule.MoveLayer — the z-order primitive
/// behind the layer-list ▲▼ buttons. Fake URIs resolve to Missing sources
/// but still produce resolved SceneLayers, which is all the reorder needs.
/// </summary>
public class SceneModuleTests : IDisposable
{
    private readonly string _dir;

    public SceneModuleTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "vj-scenes-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    private (SceneModule Scenes, ProjectModule Project) Create()
    {
        var logger = new NullLogger();
        var project = new ProjectModule(logger, Path.Combine(_dir, "t.vjs0le.json"));
        project.Initialize();
        var media = new MediaModule(logger);
        var scenes = new SceneModule(project, media, logger);
        scenes.Initialize();
        return (scenes, project);
    }

    private static LayerData Layer(string name, string uri) => new()
    {
        Name = name,
        MediaUri = uri,
        Opacity = 1.0,
        Visible = true,
        RectW = 1,
        RectH = 1
    };

    [Fact]
    public void MoveLayer_ReordersResolvedList_BottomToTop()
    {
        var (scenes, project) = Create();
        var scene = project.Current.Scenes[scenes.ActiveSceneIndex];
        scene.Layers.Add(Layer("a", "img:a.png"));
        scene.Layers.Add(Layer("b", "img:b.png"));
        scene.Layers.Add(Layer("c", "img:c.png"));
        scenes.Reapply();

        // Render order = list order, last draws on top.
        Assert.Equal(new[] { "a", "b", "c" },
            scenes.Layers.Select(l => l.Data!.Name).ToArray());

        // Move "a" (bottom) two steps forward -> becomes top.
        var bottom = scenes.Layers[0];
        Assert.True(scenes.MoveLayer(bottom, +2));
        Assert.Equal(new[] { "b", "c", "a" },
            scenes.Layers.Select(l => l.Data!.Name).ToArray());
    }

    [Fact]
    public void MoveLayer_ClampsAtBounds_AndKeepsSelectionIdentity()
    {
        var (scenes, project) = Create();
        var scene = project.Current.Scenes[scenes.ActiveSceneIndex];
        scene.Layers.Add(Layer("a", "img:a.png"));
        scene.Layers.Add(Layer("b", "img:b.png"));
        scenes.Reapply();

        var top = scenes.Layers[^1];
        // Already top: +1 is a no-op returning false.
        Assert.False(scenes.MoveLayer(top, +1));
        Assert.Equal(new[] { "a", "b" },
            scenes.Layers.Select(l => l.Data!.Name).ToArray());

        // Move top layer back one -> order swaps, Data identity preserved.
        Assert.True(scenes.MoveLayer(top, -1));
        Assert.Equal(new[] { "b", "a" },
            scenes.Layers.Select(l => l.Data!.Name).ToArray());
        Assert.Same(scene.Layers[1], scenes.Layers[1].Data);
    }

    [Fact]
    public void AddLayer_EmptyLayerResolvesTransparent_AndIsSelectable()
    {
        var (scenes, project) = Create();
        var added = scenes.AddLayer();
        Assert.NotNull(added);
        Assert.Equal("", added!.MediaUri);

        // A layer sem MediaUri precisa aparecer na lista resolvida (senão o
        // botão "+" criaria uma layer invisível e impossível de selecionar).
        var resolved = scenes.Layers.Single(l => ReferenceEquals(l.Data, added));
        Assert.IsType<EmptyMediaSource>(resolved.Source);
        Assert.Equal(2, resolved.Source.Width);
        Assert.Equal(MediaSourceState.Ready, resolved.Source.State);
    }

    [Fact]
    public void RemoveLayer_RemovesFromScene_AndRebuildsResolvedList()
    {
        var (scenes, project) = Create();
        var scene = project.Current.Scenes[scenes.ActiveSceneIndex];
        scene.Layers.Add(Layer("keep", "img:keep.png"));
        var victim = scenes.AddLayer()!;
        scenes.Reapply();
        Assert.Equal(2, scenes.Layers.Count);

        var resolvedVictim = scenes.Layers.Single(l => ReferenceEquals(l.Data, victim));
        Assert.True(scenes.RemoveLayer(resolvedVictim));

        Assert.Single(scene.Layers);
        Assert.Single(scenes.Layers);
        Assert.Equal("keep", scenes.Layers[0].Data!.Name);
    }

    [Fact]
    public void RemoveLayer_UnknownLayer_ReturnsFalse()
    {
        var (scenes, _) = Create();
        Assert.False(scenes.RemoveLayer(new SceneLayer(new EmptyMediaSource(), 1.0, null)));
    }

    [Fact]
    public void SetLayerGenMode_SetsNormalizes_AndClears()
    {
        var (scenes, project) = Create();
        var scene = project.Current.Scenes[scenes.ActiveSceneIndex];
        var data = Layer("fx", "");
        scene.Layers.Add(data);
        scenes.Reapply();
        var resolved = scenes.Layers.Single(l => ReferenceEquals(l.Data, data));

        // Alias resolve para o nome canônico; feedback é armazenado mas o
        // render o rejeita (precisa do ping-pong FBO compartilhado).
        Assert.True(scenes.SetLayerGenMode(resolved, "FBM"));
        Assert.Equal("noise", data.GenMode);
        Assert.True(scenes.SetLayerGenMode(resolved, "particles"));
        Assert.Equal("particles", data.GenMode);
        Assert.False(scenes.SetLayerGenMode(resolved, "particles")); // no-op
        Assert.False(scenes.SetLayerGenMode(resolved, "not-a-mode")); // inválido
        Assert.Equal("particles", data.GenMode);

        Assert.True(scenes.SetLayerGenMode(resolved, null));
        Assert.Null(data.GenMode);
        Assert.False(scenes.SetLayerGenMode(resolved, null)); // já limpo
    }

    // ---- Arena audition: PREVIEW/edit target a non-active scene until TAKE ----

    [Fact]
    public void Audition_EditingLayersResolveOtherScene_AndSettersTargetIt()
    {
        var (scenes, project) = Create();
        var liveScene = project.Current.Scenes[scenes.ActiveSceneIndex];
        liveScene.Layers.Add(Layer("live", "img:live.png"));

        var idx = scenes.AddScene("draft");
        project.Current.Scenes[idx].Layers.Add(Layer("draft1", "img:d1.png"));
        scenes.Reapply();
        scenes.SetEditingScene(idx);

        Assert.True(scenes.PreviewDiverges);
        Assert.Equal(idx, scenes.EditingSceneIndex);
        Assert.Equal(0, scenes.ActiveSceneIndex);
        Assert.Equal("draft1", scenes.EditingLayers[0].Data!.Name);
        Assert.Equal("live", scenes.Layers[0].Data!.Name);

        // Opacity edit lands on the DRAFT scene; the program scene is untouched.
        var draftLayer = scenes.EditingLayers[0];
        Assert.True(scenes.SetLayerOpacity(draftLayer, 0.25));
        Assert.Equal(0.25, project.Current.Scenes[idx].Layers[0].Opacity, 3);
        Assert.Equal(1.0, project.Current.Scenes[0].Layers[0].Opacity, 3);
        Assert.Equal(1.0, scenes.Layers[0].Opacity, 3);

        // TAKE: SwitchTo activates the scene and the preview falls back to
        // mirroring the program (editing focus follows the take).
        Assert.True(scenes.SwitchTo(idx));
        Assert.False(scenes.PreviewDiverges);
        Assert.Equal(idx, scenes.EditingSceneIndex);
        Assert.Equal(idx, scenes.ActiveSceneIndex);
    }

    [Fact]
    public void Audition_AddLayerDefaultsToEditingScene()
    {
        var (scenes, project) = Create();
        var idx = scenes.AddScene("draft");
        scenes.SetEditingScene(idx);

        var added = scenes.AddLayer();
        Assert.NotNull(added);
        Assert.Contains(added!, project.Current.Scenes[idx].Layers);
        Assert.DoesNotContain(added!, project.Current.Scenes[0].Layers);
        Assert.Single(scenes.EditingLayers);
        Assert.Empty(scenes.Layers);
    }

    [Fact]
    public void Audition_RemoveScene_KeepsEditingIndexValid()
    {
        var (scenes, _) = Create();
        scenes.AddScene("B");
        var c = scenes.AddScene("C");
        scenes.SetEditingScene(c);
        Assert.True(scenes.PreviewDiverges);

        // Removing a scene before the audition target shifts it down.
        Assert.True(scenes.RemoveScene(0));
        Assert.Equal(c - 1, scenes.EditingSceneIndex);
        Assert.True(scenes.PreviewDiverges);

        // Removing the auditioned scene itself drops back to follow-active.
        Assert.True(scenes.RemoveScene(scenes.EditingSceneIndex));
        Assert.False(scenes.PreviewDiverges);
        Assert.Equal(scenes.ActiveSceneIndex, scenes.EditingSceneIndex);
    }
}
