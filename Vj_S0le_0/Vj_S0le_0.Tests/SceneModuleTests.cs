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
    public void MoveScene_RemapAllPersistedReferences()
    {
        var (scenes, project) = Create();
        project.Current.Scenes.Add(new SceneData { Name = "B" });
        project.Current.Scenes.Add(new SceneData { Name = "C" });
        project.Current.Midi.Mappings.Add(new MidiMappingData { Action = "scene.switch", Target = "2" });
        project.Current.Wall.Scenes.Add(2);
        project.Current.Scheduler.Items.Add(new SchedulerItem { Action = "scene", Scene = 2 });
        project.Current.Cinema.Cues.Add(new CinemaCueData { Action = "scene.switch", Target = "2" });

        Assert.True(scenes.MoveScene(1, 1));

        Assert.Equal(new[] { "Scene 1", "C", "B" }, project.Current.Scenes.Select(x => x.Name));
        Assert.Equal("1", project.Current.Midi.Mappings[0].Target);
        Assert.Equal(1, project.Current.Wall.Scenes[0]);
        Assert.Equal(1, project.Current.Scheduler.Items[0].Scene);
        Assert.Equal("1", project.Current.Cinema.Cues[0].Target);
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
    public void EjectLayerMedia_ClearsClip_KeepsLayer_AndDropsDraft()
    {
        var (scenes, project, _, data) = CreateAudition();
        data.AudioEnabled = true;

        // Estagia um draft visual antes do eject — o draft não pode
        // ressuscitar o clipe no preview (clone carrega MediaUri).
        var resolved = scenes.EditingLayers[0];
        Assert.True(scenes.SetLayerOpacity(resolved, 0.3));
        Assert.Equal(1, scenes.PendingDraftCount);

        Assert.True(scenes.EjectLayerMedia(resolved));
        Assert.Equal("", data.MediaUri);
        Assert.False(data.AudioEnabled);
        Assert.Equal(0, scenes.PendingDraftCount);
        Assert.False(scenes.HasLayerDraft(data.Id));

        // A layer continua existindo e resolvendo EMPTY (não some da lista).
        var after = scenes.EditingLayers.Single(l => ReferenceEquals(l.Data, data));
        Assert.IsType<EmptyMediaSource>(after.Source);

        // Segunda chamada é no-op: já não há mídia para ejetar.
        Assert.False(scenes.EjectLayerMedia(after));
    }

    [Fact]
    public void EjectLayerMedia_NoMedia_ReturnsFalse()
    {
        var (scenes, _) = Create();
        var empty = scenes.AddLayer()!;
        scenes.Reapply();
        var resolved = scenes.Layers.Single(l => ReferenceEquals(l.Data, empty));
        Assert.False(scenes.EjectLayerMedia(resolved));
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

    [Fact]
    public void SetLayerGenScale_IsClamped_AndDraftedPerLayer()
    {
        var (scenes, project, _, data) = CreateAudition();
        var resolved = scenes.EditingLayers[0];
        Assert.True(scenes.SetLayerGenScale(resolved, 2.35));
        Assert.Equal(2.35, scenes.EditingLayers[0].Data!.GenScale, 3);
        Assert.Equal(1.0, data.GenScale, 3);
        Assert.Equal(1, scenes.PendingDraftCount);
        Assert.True(scenes.SetLayerGenScale(resolved, 99));
        Assert.Equal(4.0, scenes.EditingLayers[0].Data!.GenScale, 3);
        Assert.True(scenes.SetLayerGenOpacity(resolved, 0.42));
        Assert.Equal(0.42, scenes.EditingLayers[0].Data!.GenOpacity, 3);
        Assert.True(scenes.SetLayerGenOpacity(resolved, double.NaN));
        Assert.Equal(0.7, scenes.EditingLayers[0].Data!.GenOpacity, 3);
        Assert.True(scenes.SwitchTo(scenes.EditingSceneIndex));
        Assert.Equal(4.0, data.GenScale, 3);
        Assert.Equal(0.7, data.GenOpacity, 3);
    }

    [Fact]
    public void SetLayerFitMode_SetsNormalizes_Clears_AndDrafts()
    {
        var (scenes, project, _, data) = CreateAudition();
        var resolved = scenes.EditingLayers[0];

        // fit_mode é visual → vai para o draft enquanto diverge.
        Assert.True(scenes.SetLayerFitMode(resolved, "COVER"));
        Assert.Equal("cover", scenes.EditingLayers[0].Data!.FitMode);
        Assert.Null(data.FitMode);
        Assert.Equal(1, scenes.PendingDraftCount);

        Assert.False(scenes.SetLayerFitMode(resolved, "bogus"));
        Assert.True(scenes.SetLayerFitMode(resolved, "stretch"));
        Assert.Equal("stretch", scenes.EditingLayers[0].Data!.FitMode);
        Assert.Equal(1, scenes.PendingDraftCount); // mesmo draft por layer

        // TAKE commita o fit_mode junto com os demais campos visuais.
        Assert.True(scenes.SwitchTo(scenes.EditingSceneIndex));
        Assert.Equal("stretch", data.FitMode);
        Assert.Equal(0, scenes.PendingDraftCount);

        // AUTO (null) herda o MediaMode global.
        Assert.True(scenes.SetLayerFitMode(scenes.EditingLayers[0], null));
        Assert.Null(data.FitMode);
    }

    // ---- Arena audition: PREVIEW/edit target a non-active scene until TAKE ----

    [Fact]
    public void SetLayerTransform_IsolatedFromOtherLayersAndOutput()
    {
        var (scenes, project, sceneIndex, firstData) = CreateAudition();
        var secondData = Layer("d2", "img:d2.png");
        project.Current.Scenes[sceneIndex].Layers.Add(secondData);
        project.Current.OutputTransform.Scale = 1.75;
        var surface = new SurfaceData { Name = "mapping" };
        project.Current.Surfaces.Add(surface);
        scenes.Reapply();
        scenes.SetEditingScene(sceneIndex);

        var first = scenes.EditingLayers.Single(layer => layer.Data?.Id == firstData.Id);
        Assert.True(scenes.SetLayerTransform(first, 2.0, 1.5, 35));

        Assert.Equal(2.0, scenes.EditingLayers.Single(layer => layer.Data?.Id == firstData.Id).Data!.TransformScaleX);
        Assert.Equal(1.0, firstData.TransformScaleX); // audition is still a draft
        Assert.Equal(1.0, secondData.TransformScaleX);
        Assert.Equal(0.0, secondData.TransformRotation);
        Assert.Equal(1.75, project.Current.OutputTransform.Scale);
        Assert.True(surface.CornersEqual(new SurfaceData()));
    }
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

        // Opacity edit is staged as a per-layer draft: the preview/edit path
        // sees it, the committed scene data stays untouched until TAKE.
        var draftLayer = scenes.EditingLayers[0];
        Assert.True(scenes.SetLayerOpacity(draftLayer, 0.25));
        Assert.Equal(0.25, scenes.EditingLayers[0].Opacity, 3);
        Assert.Equal(1.0, project.Current.Scenes[idx].Layers[0].Opacity, 3);
        Assert.Equal(1.0, scenes.Layers[0].Opacity, 3);

        // TAKE: SwitchTo activates the scene, commits the draft and the
        // preview falls back to mirroring the program.
        Assert.True(scenes.SwitchTo(idx));
        Assert.False(scenes.PreviewDiverges);
        Assert.Equal(idx, scenes.EditingSceneIndex);
        Assert.Equal(idx, scenes.ActiveSceneIndex);
        Assert.Equal(0.25, project.Current.Scenes[idx].Layers[0].Opacity, 3);
        Assert.Equal(0, scenes.PendingDraftCount);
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

    // ---- Per-layer drafts (OBS Studio Mode): staged on audition, TAKE commits, DESCARTAR drops ----

    private (SceneModule Scenes, ProjectModule Project, int Idx, LayerData Data) CreateAudition()
    {
        var (scenes, project) = Create();
        var idx = scenes.AddScene("draft");
        var data = Layer("d1", "img:d1.png");
        data.Opacity = 0.8;
        project.Current.Scenes[idx].Layers.Add(data);
        scenes.Reapply();
        scenes.SetEditingScene(idx);
        return (scenes, project, idx, data);
    }

    [Fact]
    public void Audition_DraftOpacity_ShowsInPreview_CommitsOnTake()
    {
        var (scenes, _, _, data) = CreateAudition();

        var resolved = scenes.EditingLayers[0];
        Assert.True(scenes.SetLayerOpacity(resolved, 0.3));

        // Preview/edit path sees the draft; committed data untouched.
        Assert.Equal(0.3, scenes.EditingLayers[0].Opacity, 3);
        Assert.Equal(0.8, data.Opacity, 3);
        Assert.Equal(1, scenes.PendingDraftCount);
        Assert.True(scenes.HasLayerDraft(data.Id));

        // TAKE commits the draft into the real layer.
        Assert.True(scenes.SwitchTo(scenes.EditingSceneIndex));
        Assert.Equal(0.3, data.Opacity, 3);
        Assert.Equal(0, scenes.PendingDraftCount);
        Assert.Equal(0.3, scenes.Layers[0].Opacity, 3);
    }

    [Fact]
    public void Audition_DraftRect_AndGenMode_DiscardDropsThem()
    {
        var (scenes, _, _, data) = CreateAudition();

        var resolved = scenes.EditingLayers[0];
        Assert.True(scenes.SetLayerRect(resolved, 0.1, 0.2, 0.5, 0.4));
        Assert.True(scenes.SetLayerGenMode(resolved, "noise"));
        Assert.Equal(1, scenes.PendingDraftCount); // draft é por layer, não por campo

        // Draft values visible through EditingLayers, real data untouched.
        var drafted = scenes.EditingLayers[0].Data!;
        Assert.Equal(0.1, drafted.RectX, 3);
        Assert.Equal("noise", drafted.GenMode);
        Assert.Equal(0.0, data.RectX, 3);
        Assert.Null(data.GenMode);

        Assert.True(scenes.DiscardLayerDrafts());
        Assert.Equal(0, scenes.PendingDraftCount);
        var restored = scenes.EditingLayers[0].Data!;
        Assert.Equal(0.0, restored.RectX, 3);
        Assert.Null(restored.GenMode);
        // Still auditioning — discard does not take the scene.
        Assert.True(scenes.PreviewDiverges);
    }

    [Fact]
    public void Audition_LeavingEditScene_DropsPendingDrafts()
    {
        var (scenes, project, _, data) = CreateAudition();
        var other = scenes.AddScene("other");
        Assert.True(scenes.SetLayerOpacity(scenes.EditingLayers[0], 0.2));
        Assert.Equal(1, scenes.PendingDraftCount);

        scenes.SetEditingScene(other);
        Assert.Equal(0, scenes.PendingDraftCount);
        Assert.Equal(0.8, data.Opacity, 3);
    }

    [Fact]
    public void ToggleLayerVisible_HidesAndReshows_ByRawIndex()
    {
        var (scenes, project) = Create();
        var scene = project.Current.Scenes[scenes.ActiveSceneIndex];
        var data = Layer("pad", "img:a.png");
        scene.Layers.Add(data);
        scenes.Reapply();

        // Índice raw inclui layers ocultas — EditingLayers as filtraria.
        Assert.True(scenes.ToggleLayerVisible(0, out var visible));
        Assert.False(visible);
        Assert.False(data.Visible);
        Assert.Empty(scenes.EditingLayers);

        Assert.True(scenes.ToggleLayerVisible(0, out visible));
        Assert.True(visible);
        Assert.True(data.Visible);
        Assert.Single(scenes.EditingLayers);

        Assert.False(scenes.ToggleLayerVisible(9, out _)); // fora do range
    }

    [Fact]
    public void CycleLayerGenMode_AdvancesWraps_AndStartsFromMedia()
    {
        var (scenes, project) = Create();
        var scene = project.Current.Scenes[scenes.ActiveSceneIndex];
        var data = Layer("fx", "");
        scene.Layers.Add(data);
        scenes.Reapply();

        // Sem gen_mode (mídia) o primeiro ciclo entra no modo 0.
        Assert.Equal("noise", scenes.CycleLayerGenMode(0));
        Assert.Equal("noise", data.GenMode);
        Assert.Equal("geometry", scenes.CycleLayerGenMode(0));
        Assert.Equal("geometry", data.GenMode);

        // Volta ao início depois do último modo.
        data.GenMode = Vj_S0le_0.Generative.GenerativeModule.Modes[^1];
        Assert.Equal("noise", scenes.CycleLayerGenMode(0));

        Assert.Null(scenes.CycleLayerGenMode(9)); // fora do range
    }

    [Fact]
    public void AddMediaBankEntries_AddsDedupesAndFilters()
    {
        var (scenes, project) = Create();
        var clip = Path.Combine(_dir, "clip.mp4");
        var img = Path.Combine(_dir, "still.png");
        var txt = Path.Combine(_dir, "notes.txt");
        File.WriteAllBytes(clip, new byte[] { 1 });
        File.WriteAllBytes(img, new byte[] { 1 });
        File.WriteAllBytes(txt, new byte[] { 1 });

        var added = scenes.AddMediaBankEntries(new[] { clip, img, txt, clip, Path.Combine(_dir, "ghost.mp4") });

        Assert.Equal(2, added);
        Assert.Equal(2, project.Current.MediaBank.Count);
        Assert.Contains(project.Current.MediaBank, e => e.Uri == clip && e.Name == "clip.mp4");
        Assert.Contains(project.Current.MediaBank, e => e.Uri == img);
        // ordenado por nome
        Assert.True(string.Compare(project.Current.MediaBank[0].Name, project.Current.MediaBank[1].Name, StringComparison.OrdinalIgnoreCase) <= 0);

        // reenvio dos mesmos paths não duplica
        Assert.Equal(0, scenes.AddMediaBankEntries(new[] { clip, img }));
        Assert.Equal(2, project.Current.MediaBank.Count);
    }

    // ---- PLAYLIST DE PASTA (schema v29) ----

    [Fact]
    public void PlaylistVideoFiles_ListsOnlyVideos_Sorted_Recursive()
    {
        var dir = Path.Combine(_dir, "pl");
        Directory.CreateDirectory(Path.Combine(dir, "sub"));
        File.WriteAllBytes(Path.Combine(dir, "b.mp4"), new byte[] { 1 });
        File.WriteAllBytes(Path.Combine(dir, "a.mov"), new byte[] { 1 });
        File.WriteAllBytes(Path.Combine(dir, "still.png"), new byte[] { 1 });
        File.WriteAllBytes(Path.Combine(dir, "sub", "c.webm"), new byte[] { 1 });

        var files = SceneModule.PlaylistVideoFiles(dir);

        Assert.Equal(3, files.Count);
        Assert.DoesNotContain(files, f => f.EndsWith(".png", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(Path.Combine(dir, "a.mov"), files[0]);
        Assert.Equal(Path.Combine(dir, "b.mp4"), files[1]);
        Assert.Equal(Path.Combine(dir, "sub", "c.webm"), files[2]);
        Assert.Empty(SceneModule.PlaylistVideoFiles(Path.Combine(_dir, "nope")));
    }

    [Fact]
    public void NextPlaylistFile_AdvancesInOrder_AndWraps()
    {
        var dir = Path.Combine(_dir, "pl2");
        Directory.CreateDirectory(dir);
        var a = Path.Combine(dir, "a.mp4");
        var b = Path.Combine(dir, "b.mp4");
        File.WriteAllBytes(a, new byte[] { 1 });
        File.WriteAllBytes(b, new byte[] { 1 });

        Assert.Equal(b, SceneModule.NextPlaylistFile(dir, a));
        Assert.Equal(a, SceneModule.NextPlaylistFile(dir, b)); // wrap
        Assert.Equal(a, SceneModule.NextPlaylistFile(dir, null)); // fora da pasta -> primeiro
        Assert.Null(SceneModule.NextPlaylistFile(Path.Combine(_dir, "empty"), a));
    }

    [Fact]
    public void SetLayerPlaylist_SetsClears_AndValidates()
    {
        var (scenes, project) = Create();
        var dir = Path.Combine(_dir, "pl3");
        Directory.CreateDirectory(dir);
        File.WriteAllBytes(Path.Combine(dir, "a.mp4"), new byte[] { 1 });
        var empty = Path.Combine(_dir, "pl-empty");
        Directory.CreateDirectory(empty);

        var scene = project.Current.Scenes[scenes.ActiveSceneIndex];
        scene.Layers.Add(Layer("deck", Path.Combine(dir, "a.mp4")));
        scenes.Reapply();
        var layer = scenes.Layers.Single(l => l.Data!.Name == "deck");

        Assert.False(scenes.SetLayerPlaylist(layer, Path.Combine(_dir, "missing"))); // pasta inexistente
        Assert.False(scenes.SetLayerPlaylist(layer, empty));                          // sem vídeos
        Assert.True(scenes.SetLayerPlaylist(layer, dir));
        Assert.Equal(dir, layer.Data!.PlaylistDir);

        Assert.True(scenes.SetLayerPlaylist(layer, null));
        Assert.Equal("", layer.Data!.PlaylistDir);
    }

    [Fact]
    public void SetLayerPlaylist_EmptyLayerStartsOnFirstClip()
    {
        var (scenes, project) = Create();
        var dir = Path.Combine(_dir, "pl4");
        Directory.CreateDirectory(dir);
        var first = Path.Combine(dir, "a.mp4");
        File.WriteAllBytes(first, new byte[] { 1 });
        File.WriteAllBytes(Path.Combine(dir, "b.mp4"), new byte[] { 1 });

        var added = scenes.AddLayer()!;
        scenes.Reapply();
        var layer = scenes.Layers.Single(l => ReferenceEquals(l.Data, added));

        Assert.True(scenes.SetLayerPlaylist(layer, dir));
        Assert.Equal(first, added.MediaUri);
        Assert.Equal("a", added.Name);
    }
}
