using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Vj_S0le_0.Core;
using Vj_S0le_0.Media;
using Vj_S0le_0.Project;

namespace Vj_S0le_0.Scenes;

public enum TransitionPhase
{
    None = 0,
    Crossfade
}

public sealed record SceneLayer(IMediaSource Source, double Opacity, LayerData? Data = null);

/// <summary>
/// Owns the active scene: resolves its layers into media sources, runs the
/// crossfade transition on scene switches, and manages presets and the
/// media bank. The renderer pulls Layers/OutgoingLayers/TransitionProgress
/// every frame.
/// </summary>
public sealed class SceneModule : IModule
{
    /// <summary>True se o path tem extensão de mídia conhecida (imagem/vídeo).</summary>
    public static bool IsMediaFile(string? path)
        => !string.IsNullOrEmpty(path) && MediaExts.Contains(Path.GetExtension(path));

    // Subconjunto decodificável por BitmapImage (WPF) — usado para thumbnails
    // de clipes no deck. .wdp fica de fora (WPF não decodifica).
    private static readonly HashSet<string> ImageExts = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff", ".ico"
    };

    /// <summary>True se o path é imagem decodificável por WPF (thumbnail).</summary>
    public static bool IsImageFile(string? path)
        => !string.IsNullOrEmpty(path) && ImageExts.Contains(Path.GetExtension(path));

    // Imagens (decode WPF) + vídeos (Media Foundation). Formatos que o MF não
    // decodifica caem em MissingMediaSource/WPF fallback — a extensão só
    // controla se o arquivo ENTRA no banco/picker, não se toca.
    private static readonly HashSet<string> MediaExts = new(StringComparer.OrdinalIgnoreCase)
    {
        // imagens
        ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff", ".ico", ".wdp",
        // vídeo — todos os containers que o Media Foundation costuma abrir
        ".mp4", ".mov", ".m4v", ".mkv", ".webm", ".avi", ".wmv", ".wtv",
        ".ts", ".m2ts", ".mts", ".mpg", ".mpeg", ".mp2", ".vob", ".flv",
        ".f4v", ".3gp", ".3g2", ".ogv", ".mxf", ".divx", ".rm", ".rmvb",
        ".asf", ".m1v", ".mj2"
    };

    // Video-only subset of MediaExts — folder playlists advance on transport
    // end, which still images never reach.
    private static readonly HashSet<string> VideoExts = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".mov", ".avi", ".webm", ".mkv", ".m4v", ".wmv", ".wtv",
        ".ts", ".m2ts", ".mts", ".mpg", ".mpeg", ".mp2", ".vob", ".flv",
        ".f4v", ".3gp", ".3g2", ".ogv", ".mxf", ".divx", ".rm", ".rmvb",
        ".asf", ".m1v", ".mj2"
    };

    /// <summary>True se o path tem extensão de vídeo decodificável (playlist de pasta).</summary>
    public static bool IsVideoFile(string? path)
        => !string.IsNullOrEmpty(path) && VideoExts.Contains(Path.GetExtension(path));

    /// <summary>
    /// Video files under a playlist folder, sorted by full path
    /// (OrdinalIgnoreCase). Recursive like <see cref="ScanMediaBank"/>.
    /// Missing/inaccessible directories yield an empty list.
    /// </summary>
    public static List<string> PlaylistVideoFiles(string directory)
    {
        var files = new List<string>();
        try
        {
            if (Directory.Exists(directory))
            {
                foreach (var file in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
                {
                    if (VideoExts.Contains(Path.GetExtension(file))) files.Add(file);
                }
            }
        }
        catch { /* pasta inacessível = playlist vazia */ }
        files.Sort(StringComparer.OrdinalIgnoreCase);
        return files;
    }

    /// <summary>
    /// Full-path normalization for media comparisons: stored URIs may carry
    /// forward slashes (hand-edited projects, --media-file) while
    /// <see cref="Directory.EnumerateFiles"/> returns backslashes — without
    /// this the current file never matches the playlist ordering.
    /// </summary>
    private static string NormMediaPath(string path)
    {
        try { return Path.GetFullPath(path); }
        catch { return path; }
    }

    /// <summary>
    /// Next clip of a folder playlist: the file after <paramref name="currentUri"/>
    /// in <see cref="PlaylistVideoFiles"/> order, wrapping to the first. When the
    /// current file is not in the folder (or the playlist is empty) returns the
    /// first file — or null when the folder has no videos.
    /// </summary>
    public static string? NextPlaylistFile(string directory, string? currentUri)
    {
        var files = PlaylistVideoFiles(directory);
        if (files.Count == 0) return null;
        var current = NormMediaPath(ProjectStore.ResolveMediaPath(currentUri ?? ""));
        var index = files.FindIndex(f =>
            string.Equals(NormMediaPath(ProjectStore.ResolveMediaPath(f)), current, StringComparison.OrdinalIgnoreCase));
        return files[index < 0 ? 0 : (index + 1) % files.Count];
    }

    private readonly ProjectModule _project;
    private readonly MediaModule _media;
    private readonly ILogger _logger;
    private readonly object _gate = new();
    private readonly List<SceneLayer> _layers = new();
    private readonly List<SceneLayer> _outgoing = new();
    private readonly Dictionary<int, List<SceneLayer>> _wallLayers = new();
    private readonly Stopwatch _switchWatch = new();
    private double _crossfadeSeconds;

    private double _transitionElapsed;

    public string Name => "Scenes";
    public ModuleHealth Health { get; private set; } = ModuleHealth.Healthy;
    public string? LastError { get; private set; }

    public int ActiveSceneIndex { get; private set; }
    public int SceneCount => _project.Current.Scenes.Count;
    public TransitionPhase Phase { get; private set; } = TransitionPhase.None;
    public bool Transitioning => Phase != TransitionPhase.None;
    public double TransitionProgress { get; private set; } = 1.0;
    public IReadOnlyList<SceneLayer> Layers => _layers;
    public IReadOnlyList<SceneLayer> OutgoingLayers => _outgoing;

    // Arena-style audition ("on deck"): the operator can point PREVIEW + the
    // inspector at a non-active scene while COMPOSITION keeps the live scene.
    // TAKE is an explicit SwitchTo — never implicit. -1 = follow the active
    // scene (no divergence). Session state, not persisted.
    private int _editingSceneIndex = -1;

    // Per-layer drafts (OBS Studio Mode style): while auditioning, visual
    // edits (opacity/rect/gen_mode) go to a private LayerData clone keyed by
    // layer id, bound to the audition scene id. EditingLayers maps the drafts
    // on top of the committed resolution — wall cells and the program never
    // see them. TAKE commits the drafts into the real LayerData; DESCARTAR or
    // leaving the audition scene drops them. Structural ops (add/remove/
    // reorder layer, transport, visibility, media) stay committed directly.
    private readonly Dictionary<string, LayerData> _layerDrafts = new();
    private string? _draftSceneId;

    /// <summary>Scene shown in PREVIEW and targeted by inspector edits.</summary>
    public int EditingSceneIndex
    {
        get
        {
            lock (_gate)
            {
                var count = _project.Current.Scenes.Count;
                return _editingSceneIndex >= 0 && _editingSceneIndex < count
                    ? _editingSceneIndex : ActiveSceneIndex;
            }
        }
    }

    /// <summary>
    /// Resolved layers of the audition/edit scene with per-layer drafts
    /// applied on top (== Layers when following active). Drafts are mapped
    /// AFTER the shared <see cref="LayersForScene"/> cache so video-wall
    /// cells never see them — only the preview/inspector path does.
    /// </summary>
    public IReadOnlyList<SceneLayer> EditingLayers
    {
        get
        {
            var index = EditingSceneIndex;
            var layers = LayersForScene(index);
            if (_layerDrafts.Count == 0) return layers;
            var scenes = _project.Current.Scenes;
            var sceneId = index >= 0 && index < scenes.Count ? scenes[index].Id : null;
            if (sceneId == null || sceneId != _draftSceneId) return layers;
            var mapped = new List<SceneLayer>(layers.Count);
            foreach (var layer in layers)
            {
                if (layer.Data != null && _layerDrafts.TryGetValue(layer.Data.Id, out var draft))
                    mapped.Add(new SceneLayer(layer.Source, Math.Clamp(draft.Opacity, 0.0, 1.0), draft));
                else
                    mapped.Add(layer);
            }
            return mapped;
        }
    }

    /// <summary>Visual edits staged for the audition scene but not yet taken.</summary>
    public int PendingDraftCount
    {
        get { lock (_gate) return _layerDrafts.Count; }
    }

    /// <summary>True when the layer has staged (uncommitted) draft edits.</summary>
    public bool HasLayerDraft(string? layerId)
    {
        lock (_gate) return layerId != null && _layerDrafts.ContainsKey(layerId);
    }

    /// <summary>
    /// Drop all staged layer drafts (DESCARTAR). The audition scene returns
    /// to its committed state; the operator stays in audition.
    /// </summary>
    public bool DiscardLayerDrafts()
    {
        lock (_gate)
        {
            if (_layerDrafts.Count == 0) return false;
            var n = _layerDrafts.Count;
            _layerDrafts.Clear();
            _draftSceneId = null;
            _logger.Info($"[Scenes] discarded {n} layer draft(s)");
            return true;
        }
    }

    /// <summary>True while PREVIEW renders a scene different from the program.</summary>
    public bool PreviewDiverges => EditingSceneIndex != ActiveSceneIndex;

    /// <summary>Select the audition/edit scene; a negative index follows the active scene.</summary>
    public void SetEditingScene(int index)
    {
        lock (_gate)
        {
            var scenes = _project.Current.Scenes;
            if (index < 0 || index >= scenes.Count)
            {
                if (_editingSceneIndex == -1) return;
                _editingSceneIndex = -1;
            }
            else
            {
                if (_editingSceneIndex == index) return;
                _editingSceneIndex = index;
                _logger.Info($"[Scenes] audition -> {index} ({scenes[index].Name}) active={ActiveSceneIndex}");
            }
            // Drafts are bound to the audition scene: leaving it discards them.
            var effective = EditingSceneIndex;
            var sceneId = effective >= 0 && effective < scenes.Count ? scenes[effective].Id : null;
            if (_draftSceneId != null && _draftSceneId != sceneId)
            {
                _layerDrafts.Clear();
                _draftSceneId = null;
            }
            InvalidateWallCache();
        }
    }

    /// <summary>
    /// Return the draft clone for a committed layer, creating it on first
    /// edit. The clone carries every field; only the visual ones
    /// (opacity/rect/gen_mode) are ever mutated through the draft path.
    /// </summary>
    private LayerData EnsureDraft(LayerData real)
    {
        if (!_layerDrafts.TryGetValue(real.Id, out var draft))
        {
            draft = real.Clone();
            _layerDrafts[real.Id] = draft;
            var scenes = _project.Current.Scenes;
            var index = EditingSceneIndex;
            _draftSceneId = index >= 0 && index < scenes.Count ? scenes[index].Id : null;
        }
        return draft;
    }

    /// <summary>
    /// Resolve the mutation target for a visual layer edit: the draft clone
    /// while auditioning a different scene, the committed LayerData otherwise.
    /// </summary>
    private LayerData? ResolveVisualEditTarget(SceneLayer layer)
    {
        var real = FindLayerData(EditingSceneIndex, layer);
        if (real == null) return null;
        return PreviewDiverges ? EnsureDraft(real) : real;
    }

    /// <summary>
    /// Commit staged drafts into the real LayerData of the taken scene.
    /// Called from <see cref="SwitchTo"/>: a TAKE on the auditioned scene
    /// commits; a take anywhere else (or the scene being gone) drops the
    /// drafts — they are never silently committed to a different scene.
    /// </summary>
    private void CommitLayerDrafts(int sceneIndex)
    {
        if (_layerDrafts.Count == 0) return;
        var n = _layerDrafts.Count;
        var scenes = _project.Current.Scenes;
        var scene = sceneIndex >= 0 && sceneIndex < scenes.Count ? scenes[sceneIndex] : null;
        if (scene == null || scene.Id != _draftSceneId)
        {
            _layerDrafts.Clear();
            _draftSceneId = null;
            return;
        }
        foreach (var kv in _layerDrafts)
        {
            var real = scene.Layers.FirstOrDefault(l => l.Id == kv.Key);
            if (real == null) continue;
            real.Opacity = kv.Value.Opacity;
            real.RectX = kv.Value.RectX;
            real.RectY = kv.Value.RectY;
            real.RectW = kv.Value.RectW;
            real.RectH = kv.Value.RectH;
            real.TransformScaleX = kv.Value.TransformScaleX;
            real.TransformScaleY = kv.Value.TransformScaleY;
            real.TransformRotation = kv.Value.TransformRotation;
            real.GenMode = kv.Value.GenMode;
            real.GenScale = kv.Value.GenScale;
            real.GenOpacity = kv.Value.GenOpacity;
            real.Effects = kv.Value.Effects == null ? null : (LayerEffect[])kv.Value.Effects.Clone();
            real.FitMode = kv.Value.FitMode;
        }
        _layerDrafts.Clear();
        _draftSceneId = null;
        _project.MarkDirty("layer-draft-commit");
        _logger.Info($"[Scenes] committed {n} layer draft(s) -> scene {sceneIndex} ({scene.Name})");
    }

    /// <summary>
    /// Resolved layers for an arbitrary scene index, used by video-wall cells
    /// that show scenes other than the active one. Cached per index; call
    /// <see cref="InvalidateWallCache"/> after mutating scene data.
    /// </summary>
    public IReadOnlyList<SceneLayer> LayersForScene(int index)
    {
        lock (_gate)
        {
            if (_wallLayers.TryGetValue(index, out var cached)) return cached;
            var list = new List<SceneLayer>();
            var scenes = _project.Current.Scenes;
            if (index >= 0 && index < scenes.Count)
            {
                foreach (var layer in scenes[index].Layers)
                {
                    if (!layer.Visible) continue;
                    var source = ResolveLayerSource(layer, _media);
                    list.Add(new SceneLayer(source, Math.Clamp(layer.Opacity, 0.0, 1.0), layer));
                }
            }
            _wallLayers[index] = list;
            return list;
        }
    }

    /// <summary>
    /// Generative mode override stored on the scene (wall per-cell visuals).
    /// Returns the raw value — validity is enforced at project load and at
    /// the render call site; null means "inherit the global mode".
    /// </summary>
    public string? GenModeForScene(int index)
    {
        lock (_gate)
        {
            var scenes = _project.Current.Scenes;
            return index >= 0 && index < scenes.Count ? scenes[index].GenMode : null;
        }
    }

    public void InvalidateWallCache()
    {
        lock (_gate) _wallLayers.Clear();
    }
    public double LastSwitchMs { get; private set; }

    public SceneModule(
        ProjectModule project,
        MediaModule media,
        ILogger logger,
        double crossfadeSeconds = 0.20)
    {
        _project = project;
        _media = media;
        _logger = logger;
        _crossfadeSeconds = Math.Max(0, crossfadeSeconds);
    }

    public void Initialize()
    {
        try
        {
            var doc = _project.Current;
            if (doc.Scenes.Count == 0)
            {
                doc.Scenes.Add(new SceneData { Name = "Scene 1" });
                _project.MarkDirty("scene-bootstrap");
            }

            var index = Math.Clamp(doc.Settings.ActiveScene, 0, doc.Scenes.Count - 1);
            _crossfadeSeconds = Math.Max(0, doc.Settings.TransitionMs) / 1000.0;
            Commit(index);
            Health = ModuleHealth.Healthy;
            _logger.Info($"[Scenes] Ready: scenes={doc.Scenes.Count} active={index} layers={_layers.Count}");
        }
        catch (Exception ex)
        {
            Health = ModuleHealth.Faulted;
            LastError = ex.Message;
            _logger.Error("[Scenes] Initialize failed", ex);
        }
    }

    public void Update(double deltaTime)
    {
        ApplyTransport();
        AdvancePlaylists();
        lock (_gate)
        {
            if (Phase == TransitionPhase.None)
            {
                TransitionProgress = 1.0;
                return;
            }

            _transitionElapsed += Math.Max(0, deltaTime);
            TransitionProgress = _crossfadeSeconds <= 0
                ? 1.0
                : Math.Clamp(_transitionElapsed / _crossfadeSeconds, 0.0, 1.0);

            if (TransitionProgress >= 1.0)
            {
                Phase = TransitionPhase.None;
                _outgoing.Clear();
                TransitionProgress = 1.0;
            }
        }
    }

    public void Render() { }

    /// <summary>Current transition duration in ms (0 = cut). Persisted in project settings.</summary>
    public int TransitionMs => (int)Math.Round(_crossfadeSeconds * 1000.0);

    /// <summary>Transition effect for ms &gt; 0: "fade" or "wipe". Persisted in project settings.</summary>
    public string TransitionKind
    {
        get
        {
            var k = _project.Current.Settings.TransitionKind;
            return k is "fade" or "wipe" ? k : "fade";
        }
    }

    /// <summary>Deck control: pick the transition effect used when TransitionMs &gt; 0.</summary>
    public void SetTransitionKind(string kind)
    {
        if (kind is not ("fade" or "wipe")) return;
        var settings = _project.Current.Settings;
        if (settings.TransitionKind == kind) return;
        settings.TransitionKind = kind;
        _project.MarkDirty("transition-kind");
    }

    /// <summary>Deck control: 0 = hard cut, otherwise transition duration in ms (max 10s).</summary>
    public void SetTransitionMs(int ms)
    {
        ms = Math.Clamp(ms, 0, 10000);
        _crossfadeSeconds = ms / 1000.0;
        var settings = _project.Current.Settings;
        if (settings.TransitionMs == ms) return;
        settings.TransitionMs = ms;
        _project.MarkDirty("transition-ms");
    }

    // ---- A/B crossfader: manual blend between two arbitrary scenes ----
    // Mixer-style: slot A (left, pos 0) and slot B (right, pos 1); the
    // position slider holds any blend indefinitely. Session-only state.

    public int CrossfaderSceneA { get; private set; } = -1;
    public int CrossfaderSceneB { get; private set; } = -1;
    /// <summary>0 = full A, 1 = full B.</summary>
    public double CrossfaderPosition { get; private set; } = 1.0;
    /// <summary>Engaged only when both slots hold different valid scenes.</summary>
    public bool CrossfaderEngaged => CrossfaderSceneA >= 0 && CrossfaderSceneB >= 0
        && CrossfaderSceneA != CrossfaderSceneB;
    public IReadOnlyList<SceneLayer> CrossfaderLayersA => LayersForScene(CrossfaderSceneA);
    public IReadOnlyList<SceneLayer> CrossfaderLayersB => LayersForScene(CrossfaderSceneB);

    private bool ValidSceneIndex(int index) =>
        index >= 0 && index < _project.Current.Scenes.Count;

    public void SetCrossfaderSlotA(int index) =>
        CrossfaderSceneA = ValidSceneIndex(index) ? index : -1;

    public void SetCrossfaderSlotB(int index) =>
        CrossfaderSceneB = ValidSceneIndex(index) ? index : -1;

    public void SetCrossfaderPosition(double pos) =>
        CrossfaderPosition = Math.Clamp(pos, 0.0, 1.0);

    /// <summary>Disengage: park both slots on the active scene.</summary>
    public void ClearCrossfader()
    {
        var active = Math.Clamp(ActiveSceneIndex, 0, Math.Max(0, _project.Current.Scenes.Count - 1));
        CrossfaderSceneA = active;
        CrossfaderSceneB = active;
        CrossfaderPosition = 1.0;
    }

    /// <summary>Switch scenes with a crossfade from the outgoing to the incoming layers.</summary>
    public bool SwitchTo(int index)
    {
        lock (_gate)
        {
            var scenes = _project.Current.Scenes;
            if (index < 0 || index >= scenes.Count)
            {
                _logger.Warn($"[Scenes] switch target {index} out of range (scenes={scenes.Count})");
                return false;
            }
            if (index == ActiveSceneIndex && Phase == TransitionPhase.None) return true;

            // The media module keeps sources alive by URI, so the outgoing
            // scene can keep playing while the two frames are mixed.
            _outgoing.Clear();
            _outgoing.AddRange(_layers);

            _switchWatch.Restart();
            // Staged layer drafts must land in LayerData BEFORE Commit
            // rebuilds _layers, or the program would show the pre-draft
            // opacity for one rebuild cycle.
            CommitLayerDrafts(index);
            Commit(index);
            // TAKE semantics: activating a scene moves the audition focus with
            // it, so PREVIEW falls back to mirroring the program.
            _editingSceneIndex = index;
            _transitionElapsed = 0;

            if (_crossfadeSeconds <= 0)
            {
                Phase = TransitionPhase.None;
                TransitionProgress = 1.0;
                _outgoing.Clear();
            }
            else
            {
                Phase = TransitionPhase.Crossfade;
                TransitionProgress = 0.0;
            }

            _logger.Info($"[Scenes] switch -> {index} ({scenes[index].Name}) crossfade={_crossfadeSeconds:F2}s");
            return true;
        }
    }

    public int EnsureScenes(int count)
    {
        var scenes = _project.Current.Scenes;
        var target = Math.Max(1, count);
        var added = false;
        while (scenes.Count < target)
        {
            scenes.Add(new SceneData { Name = $"Scene {scenes.Count + 1}" });
            added = true;
        }
        if (added) _project.MarkDirty("scenes-ensure");
        return scenes.Count;
    }

    /// <summary>Add a new empty scene (append, or insert at index). Returns its index.</summary>
    public int AddScene(string? name = null, int at = -1)
    {
        lock (_gate)
        {
            var scenes = _project.Current.Scenes;
            var scene = new SceneData
            {
                Name = string.IsNullOrWhiteSpace(name)
                    ? $"Scene {scenes.Count + 1}"
                    : name.Trim()
            };
            if (at >= 0 && at < scenes.Count)
            {
                scenes.Insert(at, scene);
                if (_editingSceneIndex >= at) _editingSceneIndex++;
            }
            else scenes.Add(scene);
            var index = scenes.IndexOf(scene);
            InvalidateWallCache();
            _project.MarkDirty("scene-add");
            _logger.Info($"[Scenes] added '{scene.Name}' at {index} total={scenes.Count}");
            return index;
        }
    }

    /// <summary>Move a scene column and remap every persisted scene-index reference.</summary>
    public bool MoveScene(int index, int delta)
    {
        lock (_gate)
        {
            var doc = _project.Current;
            var scenes = doc.Scenes;
            var target = index + Math.Sign(delta);
            if (index < 0 || index >= scenes.Count || target < 0 || target >= scenes.Count || Transitioning) return false;
            int Remap(int value)
            {
                if (value == index) return target;
                if (index < target && value > index && value <= target) return value - 1;
                if (index > target && value >= target && value < index) return value + 1;
                return value;
            }
            var scene = scenes[index];
            scenes.RemoveAt(index);
            scenes.Insert(target, scene);
            ActiveSceneIndex = Remap(ActiveSceneIndex);
            if (_editingSceneIndex >= 0) _editingSceneIndex = Remap(_editingSceneIndex);
            CrossfaderSceneA = Remap(CrossfaderSceneA);
            CrossfaderSceneB = Remap(CrossfaderSceneB);
            doc.Settings.ActiveScene = ActiveSceneIndex;
            doc.Wall.Scenes = doc.Wall.Scenes.Select(Remap).ToList();
            foreach (var mapping in doc.Midi.Mappings)
                if (mapping.Action == "scene.switch" && int.TryParse(mapping.Target, out var mapped))
                    mapping.Target = Remap(mapped).ToString(System.Globalization.CultureInfo.InvariantCulture);
            foreach (var cue in doc.Cinema.Cues.Concat(doc.Cinema.Setlists.SelectMany(s => s.Cues)))
                if (cue.Action == "scene.switch" && int.TryParse(cue.Target, out var mapped))
                    cue.Target = Remap(mapped).ToString(System.Globalization.CultureInfo.InvariantCulture);
            foreach (var item in doc.Scheduler.Items)
                if (item.Action == "scene" && item.Scene >= 0) item.Scene = Remap(item.Scene);
            InvalidateWallCache();
            _project.MarkDirty("scene-reorder");
            return true;
        }
    }

    /// <summary>Rename a scene. Returns false when index is out of range or name is empty.</summary>
    public bool RenameScene(int index, string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        lock (_gate)
        {
            var scenes = _project.Current.Scenes;
            if (index < 0 || index >= scenes.Count) return false;
            scenes[index].Name = name.Trim();
            _project.MarkDirty("scene-rename");
            return true;
        }
    }

    /// <summary>
    /// Remove a scene. Refuses to remove the last one; keeps the active index
    /// valid and disengages the crossfader (slot indices would shift).
    /// </summary>
    public bool RemoveScene(int index)
    {
        lock (_gate)
        {
            var scenes = _project.Current.Scenes;
            if (index < 0 || index >= scenes.Count || scenes.Count <= 1) return false;

            var removedSceneId = scenes[index].Id;
            scenes.RemoveAt(index);
            if (index < ActiveSceneIndex) ActiveSceneIndex--;
            else if (index == ActiveSceneIndex && ActiveSceneIndex >= scenes.Count)
                ActiveSceneIndex = scenes.Count - 1;
            if (_editingSceneIndex == index) _editingSceneIndex = -1;
            else if (_editingSceneIndex > index) _editingSceneIndex--;
            if (_draftSceneId == removedSceneId)
            {
                _layerDrafts.Clear();
                _draftSceneId = null;
            }
            _project.Current.Settings.ActiveScene = ActiveSceneIndex;

            _outgoing.Clear();
            Phase = TransitionPhase.None;
            TransitionProgress = 1.0;
            ClearCrossfader();
            Commit(ActiveSceneIndex, markDirty: false);
            InvalidateWallCache();
            _project.MarkDirty("scene-remove");
            _logger.Info($"[Scenes] removed index={index} remaining={scenes.Count} active={ActiveSceneIndex}");
            return true;
        }
    }

    /// <summary>
    /// Re-commit the scene saved in the project document without a crossfade
    /// and without marking the document dirty. Used after reloading the project
    /// from disk so the layers on screen match the file that was just opened.
    /// </summary>
    public void Reapply()
    {
        lock (_gate)
        {
            var scenes = _project.Current.Scenes;
            if (scenes.Count == 0)
            {
                _logger.Warn("[Scenes] reapply skipped: no scenes");
                return;
            }
            var index = Math.Clamp(_project.Current.Settings.ActiveScene, 0, scenes.Count - 1);
            _outgoing.Clear();
            _editingSceneIndex = -1;
            _layerDrafts.Clear();
            _draftSceneId = null;
            Commit(index, markDirty: false);
            Phase = TransitionPhase.None;
            TransitionProgress = 1.0;
            InvalidateWallCache();
            _logger.Info($"[Scenes] reapply -> {index} ({scenes[index].Name}) layers={_layers.Count}");
        }
    }

    public bool CapturePreset(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        var scenes = _project.Current.Scenes;
        if (ActiveSceneIndex < 0 || ActiveSceneIndex >= scenes.Count) return false;

        var scene = scenes[ActiveSceneIndex];
        var preset = new PresetData { Name = name.Trim(), SceneId = scene.Id };
        foreach (var layer in scene.Layers)
            preset.Layers.Add(new PresetLayerData { LayerId = layer.Id, Opacity = layer.Opacity, Visible = layer.Visible });

        _project.Current.Presets.RemoveAll(p => string.Equals(p.Name, preset.Name, StringComparison.OrdinalIgnoreCase));
        _project.Current.Presets.Add(preset);
        _project.MarkDirty("preset-capture");
        _logger.Info($"[Scenes] preset captured '{preset.Name}' layers={preset.Layers.Count}");
        return true;
    }

    public bool ApplyPreset(string name)
    {
        var preset = _project.Current.Presets.Find(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        if (preset == null)
        {
            _logger.Warn($"[Scenes] preset '{name}' not found");
            return false;
        }

        var scenes = _project.Current.Scenes;
        var scene = scenes.Find(s => s.Id == preset.SceneId);
        if (scene == null && ActiveSceneIndex < scenes.Count) scene = scenes[ActiveSceneIndex];
        if (scene == null) return false;

        foreach (var state in preset.Layers)
        {
            var layer = scene.Layers.Find(l => l.Id == state.LayerId);
            if (layer == null) continue;
            layer.Opacity = Math.Clamp(state.Opacity, 0.0, 1.0);
            layer.Visible = state.Visible;
        }

        _wallLayers.Clear();
        _project.MarkDirty("preset-apply");
        if (scene == scenes[ActiveSceneIndex]) RebuildLayers(ActiveSceneIndex);
        _logger.Info($"[Scenes] preset applied '{preset.Name}'");
        return true;
    }

    /// <summary>Live layer opacity (MIDI faders). Indexes the audition/edit scene; staged as draft while auditioning. Caller decides when to mark the project dirty.</summary>
    public bool SetLayerOpacity(int layerIndex, double opacity)
    {
        lock (_gate)
        {
            var editIndex = EditingSceneIndex;
            var scenes = _project.Current.Scenes;
            if (editIndex < 0 || editIndex >= scenes.Count) return false;
            var layers = scenes[editIndex].Layers;
            if (layerIndex < 0 || layerIndex >= layers.Count) return false;
            var value = Math.Clamp(opacity, 0.0, 1.0);
            if (PreviewDiverges)
            {
                EnsureDraft(layers[layerIndex]).Opacity = value;
                return true;
            }
            layers[layerIndex].Opacity = value;
            RefreshAfterEdit(editIndex);
            return true;
        }
    }

    /// <summary>
    /// Resolve the raw <see cref="LayerData"/> behind a resolved
    /// <see cref="SceneLayer"/> in the given scene — immune to index drift
    /// when layers are filtered out of the resolved list. Call under _gate.
    /// </summary>
    private LayerData? FindLayerData(int sceneIndex, SceneLayer layer)
    {
        var data = layer.Data;
        if (data == null) return null;
        var scenes = _project.Current.Scenes;
        if (sceneIndex < 0 || sceneIndex >= scenes.Count) return null;
        return scenes[sceneIndex].Layers
            .FirstOrDefault(l => ReferenceEquals(l, data) || l.Id == data.Id);
    }

    /// <summary>
    /// Live layer opacity addressed by the resolved <see cref="SceneLayer"/> —
    /// immune to index drift when layers are filtered out of the resolved list
    /// (invisible or empty media URI). Caller decides when to mark dirty.
    /// </summary>
    public bool SetLayerOpacity(SceneLayer layer, double opacity)
    {
        lock (_gate)
        {
            var diverged = PreviewDiverges;
            var target = diverged ? DraftTarget(layer) : FindLayerData(EditingSceneIndex, layer);
            if (target == null) return false;
            target.Opacity = Math.Clamp(opacity, 0.0, 1.0);
            if (!diverged) RefreshAfterEdit(EditingSceneIndex);
            return true;
        }
    }

    /// <summary>Draft clone behind a resolved layer while auditioning; null when not found.</summary>
    private LayerData? DraftTarget(SceneLayer layer)
    {
        var real = FindLayerData(EditingSceneIndex, layer);
        return real == null ? null : EnsureDraft(real);
    }

    /// <summary>
    /// Reorder a layer in the active scene's raw list. Render order follows
    /// list order — the LAST layer draws on top — so positive delta moves the
    /// layer toward the top of the stack. Addressed by resolved
    /// <see cref="SceneLayer"/> for index-drift immunity. Caller marks dirty.
    /// </summary>
    public bool MoveLayer(SceneLayer layer, int delta)
    {
        lock (_gate)
        {
            var editIndex = EditingSceneIndex;
            var target = FindLayerData(editIndex, layer);
            if (target == null || delta == 0) return false;
            var scenes = _project.Current.Scenes;
            if (editIndex < 0 || editIndex >= scenes.Count) return false;
            var layers = scenes[editIndex].Layers;
            var from = layers.IndexOf(target);
            var to = Math.Clamp(from + delta, 0, layers.Count - 1);
            if (from < 0 || to == from) return false;
            layers.RemoveAt(from);
            layers.Insert(to, target);
            RefreshAfterEdit(editIndex);
            return true;
        }
    }

    /// <summary>
    /// Refresh resolved layers after mutating the audition scene: the live
    /// <see cref="Layers"/> list only needs a rebuild when the edited scene IS
    /// the active one (RebuildLayers also clears the wall/audition cache);
    /// otherwise only the cache is invalidated and EditingLayers re-resolves.
    /// </summary>
    private void RefreshAfterEdit(int sceneIndex)
    {
        if (sceneIndex == ActiveSceneIndex) RebuildLayers(ActiveSceneIndex);
        else InvalidateWallCache();
    }

    /// <summary>
    /// Live layer rectangle addressed by the resolved <see cref="SceneLayer"/>.
    /// Size is clamped first so position can never push the rect off-canvas.
    /// Caller decides when to mark the project dirty.
    /// </summary>
    public bool SetLayerRect(SceneLayer layer, double x, double y, double w, double h)
    {
        lock (_gate)
        {
            var diverged = PreviewDiverges;
            var target = diverged ? DraftTarget(layer) : FindLayerData(EditingSceneIndex, layer);
            if (target == null) return false;
            target.RectW = Math.Clamp(w, 0.02, 1.0);
            target.RectH = Math.Clamp(h, 0.02, 1.0);
            target.RectX = Math.Clamp(x, 0.0, 1.0 - target.RectW);
            target.RectY = Math.Clamp(y, 0.0, 1.0 - target.RectH);
            if (!diverged) RefreshAfterEdit(EditingSceneIndex);
            return true;
        }
    }

    /// <summary>
    /// Live layer rectangle (normalized 0..1, origin top-left). Size is
    /// clamped first so position can never push the rect off-canvas.
    /// Caller decides when to mark the project dirty.
    /// </summary>
    public bool SetLayerRect(int layerIndex, double x, double y, double w, double h)
    {
        lock (_gate)
        {
            var editIndex = EditingSceneIndex;
            var scenes = _project.Current.Scenes;
            if (editIndex < 0 || editIndex >= scenes.Count) return false;
            var layers = scenes[editIndex].Layers;
            if (layerIndex < 0 || layerIndex >= layers.Count) return false;
            var layer = layers[layerIndex];
            if (PreviewDiverges)
            {
                var draft = EnsureDraft(layer);
                draft.RectW = Math.Clamp(w, 0.02, 1.0);
                draft.RectH = Math.Clamp(h, 0.02, 1.0);
                draft.RectX = Math.Clamp(x, 0.0, 1.0 - draft.RectW);
                draft.RectY = Math.Clamp(y, 0.0, 1.0 - draft.RectH);
                return true;
            }
            layer.RectW = Math.Clamp(w, 0.02, 1.0);
            layer.RectH = Math.Clamp(h, 0.02, 1.0);
            layer.RectX = Math.Clamp(x, 0.0, 1.0 - layer.RectW);
            layer.RectY = Math.Clamp(y, 0.0, 1.0 - layer.RectH);
            RefreshAfterEdit(editIndex);
            return true;
        }
    }

    /// <summary>Set per-layer scale and rotation; center remains the layer rect center.</summary>
    public bool SetLayerTransform(SceneLayer layer, double scaleX, double scaleY, double rotation)
    {
        lock (_gate)
        {
            var diverged = PreviewDiverges;
            var target = diverged ? DraftTarget(layer) : FindLayerData(EditingSceneIndex, layer);
            if (target == null) return false;
            target.TransformScaleX = Math.Clamp(double.IsFinite(scaleX) ? scaleX : 1.0, 0.1, 4.0);
            target.TransformScaleY = Math.Clamp(double.IsFinite(scaleY) ? scaleY : 1.0, 0.1, 4.0);
            target.TransformRotation = Math.Clamp(double.IsFinite(rotation) ? rotation : 0.0, -180.0, 180.0);
            if (!diverged) RefreshAfterEdit(EditingSceneIndex);
            return true;
        }
    }

    /// <summary>
    /// Live layer generative shader override addressed by the resolved
    /// <see cref="SceneLayer"/> (schema v22). Null/empty clears the override;
    /// valid mode names are normalized (aliases resolved). Feedback modes are
    /// stored but skipped at render time — they need the shared ping-pong
    /// FBO pair and cannot be replicated per layer. The media URI is kept so
    /// clearing the mode restores the clip. Caller marks dirty.
    /// </summary>
    public bool SetLayerGenMode(SceneLayer layer, string? mode)
    {
        lock (_gate)
        {
            var target = ResolveVisualEditTarget(layer);
            if (target == null) return false;
            if (!string.IsNullOrWhiteSpace(mode) && !Generative.GenerativeModule.IsValidModeName(mode)) return false;
            var normalized = string.IsNullOrWhiteSpace(mode) ? null : Generative.GenerativeModule.NormalizeModeName(mode);
            if (target.Effects == null && target.GenMode == normalized) return false;
            target.Effects = null;
            target.GenMode = normalized;
            if (!PreviewDiverges) RefreshAfterEdit(EditingSceneIndex);
            return true;
        }
    }

    public bool SetLayerEffects(SceneLayer layer, IEnumerable<LayerEffect> effects)
    {
        lock (_gate)
        {
            var target = ResolveVisualEditTarget(layer);
            if (target == null) return false;
            target.Effects = LayerEffect.Normalize(effects);
            target.GenMode = null;
            if (!PreviewDiverges) RefreshAfterEdit(EditingSceneIndex);
            return true;
        }
    }

    /// <summary>Per-layer generative scale, draft-aware and clamped to the live control range.</summary>
    public bool SetLayerGenScale(SceneLayer layer, double scale)
    {
        lock (_gate)
        {
            var target = ResolveVisualEditTarget(layer);
            if (target == null) return false;
            target.GenScale = double.IsFinite(scale) ? Math.Clamp(scale, 0.1, 4.0) : 1.0;
            if (!PreviewDiverges) RefreshAfterEdit(EditingSceneIndex);
            return true;
        }
    }

    /// <summary>Per-layer shader/media mix, draft-aware and clamped to 0..1.</summary>
    public bool SetLayerGenOpacity(SceneLayer layer, double opacity)
    {
        lock (_gate)
        {
            var target = ResolveVisualEditTarget(layer);
            if (target == null) return false;
            target.GenOpacity = double.IsFinite(opacity) ? Math.Clamp(opacity, 0.0, 1.0) : 0.7;
            if (!PreviewDiverges) RefreshAfterEdit(EditingSceneIndex);
            return true;
        }
    }

    /// <summary>
    /// Layer visibility addressed by RAW index in the editing scene's layer
    /// list — unlike the resolved <see cref="EditingLayers"/>, hidden layers
    /// stay reachable so a pad can switch them back on. Visibility is a
    /// structural op (comment at the draft block): committed directly, no
    /// audition draft. Caller decides when to mark dirty. Returns the new
    /// visible state via <paramref name="visible"/>.
    /// </summary>
    public bool ToggleLayerVisible(int layerIndex, out bool visible)
    {
        lock (_gate)
        {
            visible = false;
            var editIndex = EditingSceneIndex;
            var scenes = _project.Current.Scenes;
            if (editIndex < 0 || editIndex >= scenes.Count) return false;
            var layers = scenes[editIndex].Layers;
            if (layerIndex < 0 || layerIndex >= layers.Count) return false;
            var layer = layers[layerIndex];
            layer.Visible = !layer.Visible;
            visible = layer.Visible;
            RefreshAfterEdit(editIndex);
            return true;
        }
    }

    /// <summary>
    /// Sets the deck accent color of the layer at RAW index in the editing
    /// scene ("#RRGGBB" or null = default state colors). Cosmetic UI only —
    /// committed directly like <see cref="ToggleLayerVisible"/>: it never
    /// touches the render path, so no audition draft is needed. Caller marks
    /// dirty. Returns false for an invalid index.
    /// </summary>
    public bool SetLayerAccent(int layerIndex, string? hex)
    {
        lock (_gate)
        {
            var editIndex = EditingSceneIndex;
            var scenes = _project.Current.Scenes;
            if (editIndex < 0 || editIndex >= scenes.Count) return false;
            var layers = scenes[editIndex].Layers;
            if (layerIndex < 0 || layerIndex >= layers.Count) return false;
            layers[layerIndex].AccentColor = string.IsNullOrWhiteSpace(hex) ? null : hex.Trim();
            RefreshAfterEdit(editIndex);
            return true;
        }
    }

    /// <summary>
    /// Advances the generative shader of the layer at RAW index in the
    /// editing scene to the next entry of
    /// <see cref="Generative.GenerativeModule.Modes"/> (wraps; a media layer
    /// with no gen_mode starts at the first mode). Visual edit — goes to the
    /// audition draft while <see cref="PreviewDiverges"/>. Returns the new
    /// normalized mode name, or null when the index is invalid.
    /// </summary>
    public string? CycleLayerGenMode(int layerIndex)
    {
        lock (_gate)
        {
            var editIndex = EditingSceneIndex;
            var scenes = _project.Current.Scenes;
            if (editIndex < 0 || editIndex >= scenes.Count) return null;
            var layers = scenes[editIndex].Layers;
            if (layerIndex < 0 || layerIndex >= layers.Count) return null;
            var modes = Generative.GenerativeModule.Modes;
            var target = PreviewDiverges ? EnsureDraft(layers[layerIndex]) : layers[layerIndex];
            var current = target.Effects?.FirstOrDefault()?.Mode ?? target.GenMode;
            var index = current == null ? -1
                : Array.IndexOf(modes, Generative.GenerativeModule.NormalizeModeName(current));
            var mode = modes[(index + 1) % modes.Length];
            target.Effects = null;
            target.GenMode = mode;
            if (!PreviewDiverges) RefreshAfterEdit(editIndex);
            return mode;
        }
    }

    /// <summary>
    /// Per-layer aspect mode (schema v23): "fit" letterboxes inside the rect,
    /// "cover" fills cropping overflow, "stretch" ignores aspect; null/empty
    /// inherits the global <c>RenderModule.MediaMode</c>. Visual edit — goes
    /// to the audition draft while <see cref="PreviewDiverges"/>.
    /// </summary>
    public bool SetLayerFitMode(SceneLayer layer, string? mode)
    {
        lock (_gate)
        {
            var normalized = LayerData.NormalizeFitMode(mode);
            if (!string.IsNullOrWhiteSpace(mode) && normalized == null) return false;
            var target = PreviewDiverges ? DraftTarget(layer) : FindLayerData(EditingSceneIndex, layer);
            if (target == null) return false;
            if (target.FitMode == normalized) return false;
            target.FitMode = normalized;
            return true;
        }
    }

    /// <summary>
    /// Add an empty layer to a scene (default: the audition/edit scene).
    /// The layer carries no
    /// MediaUri — it resolves to a transparent <see cref="EmptyMediaSource"/>
    /// so it shows up in the // LAYERS list and stays selectable until real
    /// content (media or generative shader) is assigned. Returns the new
    /// LayerData (null when the scene index is invalid). Caller marks dirty
    /// is NOT needed — this method marks it.
    /// </summary>
    public LayerData? AddLayer(int sceneIndex = -1)
    {
        lock (_gate)
        {
            var scenes = _project.Current.Scenes;
            var idx = sceneIndex >= 0 ? sceneIndex : EditingSceneIndex;
            if (idx < 0 || idx >= scenes.Count) return null;
            var layer = new LayerData
            {
                Name = $"layer {scenes[idx].Layers.Count + 1}",
                Opacity = 1.0,
                Visible = true,
                Loop = "loop",
                Speed = 1.0
            };
            scenes[idx].Layers.Add(layer);
            RefreshAfterEdit(idx);
            _project.MarkDirty("layer-add");
            _logger.Info($"[Scenes] added empty layer '{layer.Name}' scene={idx} total={scenes[idx].Layers.Count}");
            return layer;
        }
    }

    /// <summary>
    /// Remove a layer addressed by its resolved <see cref="SceneLayer"/> from
    /// the audition/edit scene. Device sources
    /// (webcam:/ndi:/kinect:) are released when no remaining layer in ANY
    /// scene still uses the URI — file sources stay cached like on a scene
    /// switch. Returns false when the layer is not found.
    /// </summary>
    public bool RemoveLayer(SceneLayer layer)
    {
        lock (_gate)
        {
            var sceneIndex = EditingSceneIndex;
            var target = FindLayerData(sceneIndex, layer);
            if (target == null) return false;
            var scenes = _project.Current.Scenes;
            if (sceneIndex < 0 || sceneIndex >= scenes.Count) return false;
            var layers = scenes[sceneIndex].Layers;
            if (!layers.Remove(target)) return false;
            _layerDrafts.Remove(target.Id);

            var uri = target.MediaUri;
            var releaseDevice = !string.IsNullOrWhiteSpace(uri) &&
                (uri.StartsWith("webcam:", StringComparison.OrdinalIgnoreCase) ||
                 uri.StartsWith("ndi:", StringComparison.OrdinalIgnoreCase) ||
                 uri.StartsWith("kinect:", StringComparison.OrdinalIgnoreCase)) &&
                !scenes.Any(s => s.Layers.Any(l =>
                    string.Equals(l.MediaUri, uri, StringComparison.OrdinalIgnoreCase)));

            RefreshAfterEdit(sceneIndex);
            _project.MarkDirty("layer-remove");
            _logger.Info($"[Scenes] removed layer '{target.Name}' scene={sceneIndex} remaining={layers.Count}");
            if (releaseDevice) _media.Release(uri!);
            return true;
        }
    }

    /// <summary>
    /// Eject the media of a layer addressed by its resolved
    /// <see cref="SceneLayer"/> — the clip is unloaded ("sair do vídeo")
    /// while the layer itself survives: rect, name, generative shader and
    /// visibility are preserved, so the row becomes an EMPTY/GEN layer that
    /// can take new media later. Audio follow is switched off. Device
    /// sources (webcam:/ndi:/kinect:) are released when no remaining layer
    /// in ANY scene still uses the URI — same rule as
    /// <see cref="RemoveLayer"/>. Structural op: commits directly even
    /// while auditioning (like add/remove layer), and any staged draft for
    /// the layer is dropped so the preview cannot resurrect the clip.
    /// Returns false when the layer has no media or is not found.
    /// </summary>
    public bool EjectLayerMedia(SceneLayer layer)
    {
        lock (_gate)
        {
            var sceneIndex = EditingSceneIndex;
            var target = FindLayerData(sceneIndex, layer);
            if (target == null || string.IsNullOrWhiteSpace(target.MediaUri)) return false;
            var scenes = _project.Current.Scenes;
            if (sceneIndex < 0 || sceneIndex >= scenes.Count) return false;

            var uri = target.MediaUri;
            target.MediaUri = "";
            target.AudioEnabled = false;
            _layerDrafts.Remove(target.Id);

            var releaseDevice = (uri.StartsWith("webcam:", StringComparison.OrdinalIgnoreCase) ||
                 uri.StartsWith("ndi:", StringComparison.OrdinalIgnoreCase) ||
                 uri.StartsWith("kinect:", StringComparison.OrdinalIgnoreCase)) &&
                !scenes.Any(s => s.Layers.Any(l =>
                    string.Equals(l.MediaUri, uri, StringComparison.OrdinalIgnoreCase)));

            RefreshAfterEdit(sceneIndex);
            _project.MarkDirty("layer-eject");
            _logger.Info($"[Scenes] ejected media '{Path.GetFileName(uri)}' layer='{target.Name}' scene={sceneIndex}");
            if (releaseDevice) _media.Release(uri);
            return true;
        }
    }

    /// <summary>
    /// Resolve the media source for a layer: empty MediaUri yields a
    /// transparent placeholder (the layer exists but draws nothing) instead
    /// of being filtered out — // LAYERS "+" creates such layers on purpose.
    /// </summary>
    private static IMediaSource ResolveLayerSource(LayerData layer, MediaModule media)
    {
        if (string.IsNullOrWhiteSpace(layer.MediaUri))
        {
            var empty = new EmptyMediaSource($"empty:{layer.Id}");
            empty.Open();
            return empty;
        }
        return media.Resolve(layer.MediaUri);
    }

    /// <summary>Update video transport (loop mode, in/out points, speed) for a layer of the audition/edit scene.</summary>
    public bool SetLayerTransport(int layerIndex, string loop, double inPoint, double outPoint, double speed)
    {
        lock (_gate)
        {
            var editIndex = EditingSceneIndex;
            var scenes = _project.Current.Scenes;
            if (editIndex < 0 || editIndex >= scenes.Count) return false;
            var layers = scenes[editIndex].Layers;
            if (layerIndex < 0 || layerIndex >= layers.Count) return false;
            var data = layers[layerIndex];
            data.Loop = loop;
            data.InPoint = Math.Max(0, inPoint);
            data.OutPoint = outPoint;
            data.Speed = Math.Clamp(speed, 0.1, 8.0);
            ApplyTransport();
            return true;
        }
    }

    /// <summary>Index media files under the bank directory into the project.</summary>
    public int ScanMediaBank(string? directory = null)
    {
        var dir = directory ?? Path.Combine(AppContext.BaseDirectory, "media", "bank");
        var entries = new List<MediaBankEntry>();
        try
        {
            if (Directory.Exists(dir))
            {
                foreach (var file in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
                {
                    if (!MediaExts.Contains(Path.GetExtension(file))) continue;
                    entries.Add(new MediaBankEntry { Uri = file, Name = Path.GetFileName(file) });
                }
            }

            entries.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            _project.Current.MediaBank = entries;
            _project.MarkDirty("media-bank-scan");
            Health = ModuleHealth.Healthy;
            LastError = null;
            _logger.Info($"[Scenes] media bank: {entries.Count} entries from {dir}");
            return entries.Count;
        }
        catch (Exception ex)
        {
            Health = ModuleHealth.Degraded;
            LastError = ex.Message;
            _logger.Error("[Scenes] media bank scan failed", ex);
            return 0;
        }
    }

    /// <summary>
    /// I9: adds media files to the project bank (dedup by resolved full path,
    /// media extensions only). Entries persist as absolute URIs — the bank is
    /// a palette, sending a clip to a scene goes through the layer path.
    /// Returns how many entries were actually added.
    /// </summary>
    public int AddMediaBankEntries(IEnumerable<string> paths)
    {
        var doc = _project.Current;
        var existing = new HashSet<string>(
            doc.MediaBank.Select(e => ProjectStore.ResolveMediaPath(e.Uri)),
            StringComparer.OrdinalIgnoreCase);
        var added = 0;
        foreach (var path in paths)
        {
            string full;
            try { full = Path.GetFullPath(path); }
            catch { continue; }
            if (!File.Exists(full)) continue;
            if (!MediaExts.Contains(Path.GetExtension(full))) continue;
            if (!existing.Add(full)) continue;
            doc.MediaBank.Add(new MediaBankEntry { Uri = full, Name = Path.GetFileName(full) });
            added++;
        }
        if (added > 0)
        {
            doc.MediaBank.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            _project.MarkDirty("media-bank-add");
            _logger.Info($"[Scenes] media bank: +{added} entries (total {doc.MediaBank.Count})");
        }
        return added;
    }

    /// <summary>
    /// I9: remove uma entrada do banco pela posição atual da lista. O banco é
    /// paleta — layers já enviadas à cena guardam o próprio MediaUri e NÃO são
    /// afetadas (mesmo modelo do Resolume: tirar do bin não ejecta o clip).
    /// Retorna false se o índice for inválido.
    /// </summary>
    public bool RemoveMediaBankEntry(int index)
    {
        var bank = _project.Current.MediaBank;
        if (index < 0 || index >= bank.Count) return false;
        var name = bank[index].Name;
        bank.RemoveAt(index);
        _project.MarkDirty("media-bank-remove");
        _logger.Info($"[Scenes] media bank: -'{name}' (total {bank.Count})");
        return true;
    }

    private void Commit(int index, bool markDirty = true)
    {
        var scenes = _project.Current.Scenes;
        if (index < 0 || index >= scenes.Count) return;

        ActiveSceneIndex = index;
        _project.Current.Settings.ActiveScene = index;
        RebuildLayers(index);

        if (_switchWatch.IsRunning)
        {
            _switchWatch.Stop();
            LastSwitchMs = _switchWatch.Elapsed.TotalMilliseconds;
        }

        if (markDirty) _project.MarkDirty("scene-switch");
        _logger.Info($"[Scenes] committed index={index} name={scenes[index].Name} layers={_layers.Count} switch_ms={LastSwitchMs:F1}");
    }

    // Push per-layer transport (loop region, ping-pong, speed) into video
    // sources. SetTransport is a cheap no-op when nothing changed.
    private void ApplyTransport()
    {
        foreach (var layer in _layers) ApplyLayerTransport(layer);
        foreach (var cell in _wallLayers.Values)
            foreach (var layer in cell) ApplyLayerTransport(layer);
    }

    private void ApplyLayerTransport(SceneLayer layer)
    {
        var data = layer.Data;
        if (data == null || layer.Source is not IVideoTransport transport) return;
        // Folder playlist (schema v29): each clip plays once through its
        // region, then AdvancePlaylists loads the next file — the playlist
        // itself is the loop, so the per-clip mode is forced to Once.
        var mode = !string.IsNullOrWhiteSpace(data.PlaylistDir)
            ? VideoLoopMode.Once
            : data.Loop.Equals("once", StringComparison.OrdinalIgnoreCase) ? VideoLoopMode.Once
            : data.Loop.Equals("pingpong", StringComparison.OrdinalIgnoreCase) ? VideoLoopMode.PingPong
            : VideoLoopMode.Loop;
        transport.SetTransport(mode, data.InPoint, data.OutPoint, data.Speed);
    }

    /// <summary>
    /// Folder playlist (schema v29, Resolume Auto Pilot style): when a layer
    /// with <see cref="LayerData.PlaylistDir"/> reports
    /// <see cref="IVideoTransport.EndReached"/>, its MediaUri advances to the
    /// next video file of the folder (sorted, wraps). Scans the live layers
    /// and every cached wall/audition resolution; the same LayerData can
    /// appear in both, so advances are deduped by reference before mutating.
    /// </summary>
    private void AdvancePlaylists()
    {
        List<(LayerData Data, IVideoTransport Transport, string Next)>? pending = null;
        var seen = new HashSet<LayerData>();
        lock (_gate)
        {
            foreach (var layer in _layers) QueuePlaylistAdvance(layer, seen, ref pending);
            foreach (var cell in _wallLayers.Values)
                foreach (var layer in cell) QueuePlaylistAdvance(layer, seen, ref pending);
            if (pending == null) return;

            var scenes = _project.Current.Scenes;
            var affected = new Dictionary<int, List<LayerData>>();
            var wrapped = false;
            foreach (var (data, transport, next) in pending)
            {
                // Single-file playlist (or current file gone from the folder
                // ordering): the "next" clip IS the current one — restart the
                // transport in place instead of a pointless rebuild.
                var sameFile = string.Equals(
                    NormMediaPath(ProjectStore.ResolveMediaPath(next)),
                    NormMediaPath(ProjectStore.ResolveMediaPath(data.MediaUri)),
                    StringComparison.OrdinalIgnoreCase);
                if (sameFile)
                {
                    transport.SeekTo(data.InPoint);
                    _logger.Info($"[Scenes] playlist wrap -> {next}");
                    wrapped = true;
                    continue;
                }
                data.MediaUri = next;
                data.Name = Path.GetFileNameWithoutExtension(next);
                _project.MarkDirty("playlist-advance");
                _logger.Info($"[Scenes] playlist advance -> {next}");
                for (var i = 0; i < scenes.Count; i++)
                {
                    if (!scenes[i].Layers.Contains(data)) continue;
                    if (!affected.TryGetValue(i, out var list))
                        affected[i] = list = new List<LayerData>();
                    list.Add(data);
                    break;
                }
            }
            if (affected.Count == 0)
            {
                if (wrapped) InvalidateWallCache();
                return;
            }
            // RebuildLayers also clears the wall/audition cache; non-active
            // scenes re-resolve lazily through LayersForScene.
            if (affected.ContainsKey(ActiveSceneIndex)) RebuildLayers(ActiveSceneIndex);
            else InvalidateWallCache();
            // media.Resolve caches sources by URI: advancing back to a clip
            // that already finished hands the SAME source with EndReached
            // still set — without this seek it would advance again next
            // frame (observed: a/b strobe every frame). Restart each
            // advanced transport at its in-point.
            foreach (var (sceneIndex, datas) in affected)
            {
                IReadOnlyList<SceneLayer> resolved = sceneIndex == ActiveSceneIndex
                    ? _layers
                    : LayersForScene(sceneIndex);
                foreach (var sl in resolved)
                {
                    if (sl.Data == null || !datas.Contains(sl.Data)) continue;
                    if (sl.Source is IVideoTransport t) t.SeekTo(sl.Data.InPoint);
                }
            }
        }
    }

    private void QueuePlaylistAdvance(SceneLayer layer, HashSet<LayerData> seen,
        ref List<(LayerData Data, IVideoTransport Transport, string Next)>? pending)
    {
        var data = layer.Data;
        if (data == null || string.IsNullOrWhiteSpace(data.PlaylistDir)) return;
        if (!seen.Add(data)) return;
        if (layer.Source is not IVideoTransport transport || !transport.EndReached) return;
        var next = NextPlaylistFile(data.PlaylistDir, data.MediaUri);
        if (next == null) return;
        (pending ??= new List<(LayerData, IVideoTransport, string)>()).Add((data, transport, next));
    }

    /// <summary>
    /// Set (or clear, with null/empty) the folder playlist of a layer of the
    /// audition/edit scene — schema v29. The directory must exist and contain
    /// at least one video file. When the layer has no media yet it starts on
    /// the first clip of the folder. Transport-like op: commits directly
    /// (no audition draft); caller marks dirty. Returns false on invalid
    /// layer/directory.
    /// </summary>
    public bool SetLayerPlaylist(SceneLayer layer, string? directory)
    {
        lock (_gate)
        {
            var target = FindLayerData(EditingSceneIndex, layer);
            if (target == null) return false;
            var dir = string.IsNullOrWhiteSpace(directory) ? "" : Path.GetFullPath(directory.Trim());
            string? first = null;
            if (dir.Length > 0)
            {
                if (!Directory.Exists(dir)) return false;
                var files = PlaylistVideoFiles(dir);
                if (files.Count == 0) return false;
                first = files[0];
            }
            if (string.Equals(target.PlaylistDir, dir, StringComparison.OrdinalIgnoreCase)) return false;
            target.PlaylistDir = dir;
            if (first != null && string.IsNullOrWhiteSpace(target.MediaUri))
            {
                target.MediaUri = first;
                target.Name = Path.GetFileNameWithoutExtension(first);
            }
            RefreshAfterEdit(EditingSceneIndex);
            return true;
        }
    }

    /// <summary>
    /// Picks the camera bus winner for a scene ONCE per rebuild: the
    /// topmost visible camera layer decides the class (kinect vs webcam —
    /// they share the USB budget and cannot stream together; NDI is
    /// network and never contends). The winner is declared to MediaModule,
    /// which gates losing-class resolves to a transparent placeholder —
    /// no device opens, no arbitration churn.
    /// </summary>
    private static string? CameraBusWinner(IReadOnlyList<LayerData> layers)
    {
        foreach (var layer in layers)
        {
            if (!layer.Visible) continue;
            var cls = MediaModule.CameraBusClass(layer.MediaUri);
            if (cls != null) return cls;
        }
        return null;
    }

    private void RebuildLayers(int index)
    {
        _layers.Clear();
        _wallLayers.Clear();
        var scenes = _project.Current.Scenes;
        if (index < 0 || index >= scenes.Count) return;

        // The committed (visible) scene owns the USB camera budget.
        _media.SetPreferredCameraBus(CameraBusWinner(scenes[index].Layers));
        foreach (var layer in scenes[index].Layers)
        {
            if (!layer.Visible) continue;
            var source = ResolveLayerSource(layer, _media);
            _layers.Add(new SceneLayer(source, Math.Clamp(layer.Opacity, 0.0, 1.0), layer));
        }
    }

    public void Shutdown()
    {
        _logger.Info("[Scenes] Shutdown");
    }
}
