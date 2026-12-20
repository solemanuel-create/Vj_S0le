using System;
using System.IO;
using System.Linq;
using System.Text;
using Vj_S0le_0.Core;
using Vj_S0le_0.Generative;

namespace Vj_S0le_0.Project;

public sealed class ProjectStore
{    private readonly ILogger _logger;
    private readonly object _gate = new();
    private readonly int _maxBackups;

    public ProjectStore(ILogger logger, int maxBackups = 5)
    {
        _logger = logger;
        _maxBackups = Math.Max(1, maxBackups);
    }

    public void Save(ProjectDocument doc, string path)
    {
        lock (_gate)
        {
            // Persist only canonical state so save/reopen compares the same values.
            ValidateAndSanitize(doc);
            doc.ModifiedAt = DateTimeOffset.UtcNow;
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);

            var json = doc.ToJson();
            ValidateJson(json, path);

            if (File.Exists(path))
            {
                Backup(path);
            }

            AtomicWrite(path, json);
            _logger.Info($"[Project] Saved {path} (schema={doc.SchemaVersion})");
        }
    }

    public ProjectDocument Load(string path)
    {
        lock (_gate)
        {
            if (!File.Exists(path))
                throw new FileNotFoundException("Project file not found", path);

            try
            {
                var json = File.ReadAllText(path, Encoding.UTF8);
                var doc = ParseAndMigrate(json, path);
                ValidateAndSanitize(doc);
                _logger.Info($"[Project] Loaded {path} (schema={doc.SchemaVersion})");
                return doc;
            }
            catch (Exception ex)
            {
                _logger.Error($"[Project] Load failed, attempting backup recovery: {path}", ex);
                var recovered = TryRecoverFromBackups(path);
                if (recovered != null)
                {
                    ValidateAndSanitize(recovered);
                    // Restore recovered backup as main file for safety.
                    AtomicWrite(path, recovered.ToJson());
                    _logger.Warn($"[Project] Recovered project from backup into {path}");
                    return recovered;
                }
                throw;
            }
        }
    }

    public ProjectDocument LoadOrCreate(string path, Func<ProjectDocument> factory)
    {
        if (File.Exists(path)) return Load(path);
        var doc = factory();
        Save(doc, path);
        return doc;
    }

    /// <summary>
    /// Save → reopen through a brand-new store (same as a fresh process
    /// reading the file) → compare state. Nothing from memory is reused, so
    /// a field that is not really written cannot pass this check.
    /// </summary>
    public ProjectRoundTripResult VerifyRoundTrip(ProjectDocument doc, string path)
    {
        Save(doc, path);
        var expected = doc.Fingerprint();
        var reopened = new ProjectStore(_logger, _maxBackups).Load(path);
        var actual = reopened.Fingerprint();
        var ok = string.Equals(expected, actual, StringComparison.Ordinal) && reopened.StateEquals(doc);
        return new ProjectRoundTripResult(ok, expected, actual, path);
    }

    private void Backup(string path)
    {
        var backupDir = GetBackupDir(path);
        Directory.CreateDirectory(backupDir);
        var name = Path.GetFileNameWithoutExtension(path);
        var ext = Path.GetExtension(path);
        var stamp = DateTimeOffset.UtcNow.ToString("yyyyMMdd-HHmmss-fff");
        var backupPath = Path.Combine(backupDir, $"{name}.{stamp}{ext}.bak");
        File.Copy(path, backupPath, overwrite: false);
        PruneBackups(backupDir, name, ext);
        _logger.Debug($"[Project] Backup created {backupPath}");
    }

    private void PruneBackups(string backupDir, string name, string ext)
    {
        var pattern = $"{name}.*{ext}.bak";
        var files = Directory.GetFiles(backupDir, pattern)
            .Select(f => new FileInfo(f))
            .OrderByDescending(f => f.LastWriteTimeUtc)
            .ToList();
        foreach (var old in files.Skip(_maxBackups))
        {
            try { old.Delete(); }
            catch (Exception ex) { _logger.Warn($"[Project] Failed to prune backup {old.FullName}: {ex.Message}"); }
        }
    }

    private ProjectDocument? TryRecoverFromBackups(string path)
    {
        var backupDir = GetBackupDir(path);
        if (!Directory.Exists(backupDir)) return null;
        var name = Path.GetFileNameWithoutExtension(path);
        var ext = Path.GetExtension(path);
        var pattern = $"{name}.*{ext}.bak";
        var files = Directory.GetFiles(backupDir, pattern)
            .OrderByDescending(File.GetLastWriteTimeUtc);

        foreach (var bak in files)
        {
            try
            {
                var json = File.ReadAllText(bak, Encoding.UTF8);
                var doc = ParseAndMigrate(json, bak);
                _logger.Warn($"[Project] Backup recovered: {bak}");
                return doc;
            }
            catch (Exception ex)
            {
                _logger.Warn($"[Project] Backup invalid {bak}: {ex.Message}");
            }
        }
        return null;
    }

    private static string GetBackupDir(string path)
    {
        var dir = Path.GetDirectoryName(path) ?? ".";
        return Path.Combine(dir, "backups");
    }

    private static void AtomicWrite(string path, string content)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        if (File.Exists(path))
        {
            // File.Replace is atomic on same volume; fallback to move.
            try
            {
                var bakReplace = path + ".replace.bak";
                File.Replace(tmp, path, bakReplace, ignoreMetadataErrors: true);
                if (File.Exists(bakReplace)) File.Delete(bakReplace);
            }
            catch
            {
                File.Copy(tmp, path, overwrite: true);
                File.Delete(tmp);
            }
        }
        else
        {
            File.Move(tmp, path);
        }
    }

    private static void ValidateJson(string json, string source)
    {
        using var _ = System.Text.Json.JsonDocument.Parse(json);
        if (string.IsNullOrWhiteSpace(json)) throw new InvalidDataException($"Empty JSON: {source}");
    }

    private ProjectDocument ParseAndMigrate(string json, string source)
    {
        ValidateJson(json, source);
        var doc = ProjectDocument.FromJson(json) ?? throw new InvalidDataException($"Invalid project JSON: {source}");
        if (doc.SchemaVersion <= 0) throw new InvalidDataException($"Invalid schema_version in {source}");
        if (doc.SchemaVersion > ProjectDocument.CurrentSchemaVersion)
            throw new InvalidDataException($"Project schema {doc.SchemaVersion} is newer than supported {ProjectDocument.CurrentSchemaVersion}: {source}");

        // Migration path: vN -> current.
        if (doc.SchemaVersion < ProjectDocument.CurrentSchemaVersion)
        {
            doc = Migrate(doc);
            _logger.Warn($"[Project] Migrated {source} to schema {doc.SchemaVersion}");
        }
        return doc;
    }

    private static ProjectDocument Migrate(ProjectDocument doc)
    {
        // Placeholder for future migrations. Keep deterministic.
        while (doc.SchemaVersion < ProjectDocument.CurrentSchemaVersion)
        {
            // v1 -> v2: scenes gain layers, presets/media_bank default to empty
            // lists through the deserializer, so nothing to backfill.
            // v2 -> v3: surfaces default to empty (mapping off) through the
            // deserializer, so nothing to backfill.
            // v3 -> v4: midi settings/mappings default to empty through the
            // deserializer, so nothing to backfill.
            // v4 -> v5: piano settings default through the deserializer
            // (disabled), so nothing to backfill.
            // v5 -> v6: audio settings default through the deserializer
            // (disabled), so nothing to backfill.
            // v6 -> v7: shader settings default through the deserializer
            // (disabled), so nothing to backfill.
            // v7 -> v8: generative settings default through the deserializer
            // (disabled), so nothing to backfill.
            // v8 -> v9: cinema settings/cues default through the deserializer
            // (disabled, empty cue list), so nothing to backfill.
            // v9 -> v10: layer transport fields (loop/in_point/out_point/speed)
            // default through the deserializer, so nothing to backfill.
            // v10 -> v11: wall settings default through the deserializer
            // (disabled, empty screen/scene lists), so nothing to backfill.
            // v11 -> v12: output_transform defaults through the deserializer
            // (scale=1, offsets=0), so nothing to backfill.
            // v12 -> v13: tracking settings default through the deserializer
            // (disabled, neutral), so nothing to backfill.
            // v13 -> v14: kinect.enabled defaults true through the deserializer
            // (device stays available), so nothing to backfill.
            // v14 -> v15: audio.output_*/eq_* default through the deserializer
            // (default device, vol 0.8, EQ flat), so nothing to backfill.
            // v15 -> v16: scheduler defaults through the deserializer
            // (disabled, empty items), so nothing to backfill.
            // v16 -> v17: lighting defaults through the deserializer
            // (disabled, no outputs/patches/pixel maps), so nothing to backfill.
            // v17 -> v18: osc defaults through the deserializer
            // (disabled, 127.0.0.1:9000 out / :9001 in @30Hz), so nothing to backfill.
            // v18 -> v19: layer audio_enabled defaults false through the
            // deserializer (silent clips stay silent), so nothing to backfill.
            // v19 -> v20: audio.output_driver defaults "wasapi" through the
            // deserializer (existing projects keep WASAPI endpoints), so
            // nothing to backfill.
            // v20 -> v21: lighting.dmx_input defaults through the
            // deserializer (disabled/neutral: a mesa externa nao invade o
            // projeto antigo), so nothing to backfill.
            // v21 -> v22: layer.gen_mode defaults null through the
            // deserializer (media layers render unchanged), so nothing
            // to backfill.
            // v22 -> v23: layer.fit_mode defaults null through the
            // deserializer (layers keep inheriting the global MediaMode),
            // so nothing to backfill.
            // v23 -> v24: ui.workspaces defaults through the deserializer
            // (empty list, no active workspace — old projects open with the
            // factory layout), so nothing to backfill.
            // v24 -> v25: layer.accent_color defaults null and
            // ui.floating_panels defaults empty through the deserializer
            // (standard state colors, all panels docked), so nothing to
            // backfill.
            // v25 -> v26: layer.sync_offset defaults 0 through the
            // deserializer (audio stays glued to the video position), so
            // nothing to backfill.
            // v26 -> v27: osc.timetag defaults false through the
            // deserializer (immediate OSC 1.0 messages preserved), so
            // nothing to backfill.
            // v27 -> v28: audio.input_driver defaults "mme" through the
            // deserializer (validated waveIn path preserved), so nothing
            // to backfill.
            // v28 -> v29: layer.playlist_dir defaults "" through the
            // deserializer (single-clip layers unchanged), so nothing
            // to backfill.
            doc.SchemaVersion++;
        }
        doc.AppVersion = "0.25.0-floating-panels";
        return doc;
    }

    /// <summary>
    /// Repairs null collections/sections before any module touches the
    /// document. System.Text.Json overwrites a `= new()` initializer with
    /// null when the JSON key is explicitly "null", and a hand-edited or
    /// corrupted project can also carry null *elements* inside a list.
    ///
    /// Without this pass a null <c>layers</c>/<c>surfaces</c>/<c>cues</c>/
    /// <c>mappings</c> kills the matching module at Initialize: the
    /// ModuleManager isolates the exception, so the app keeps running but
    /// that module is silently dead for the whole set. "Never throws — a bad
    /// field should not kill the load" only holds if the load leaves the
    /// document in a usable shape.
    ///
    /// Index-sensitive collections (scenes) keep their positions: a null
    /// scene becomes an empty default scene because cues, MIDI mappings and
    /// wall cells address scenes by index. Everything else is referenced by
    /// id/name/uri, so null elements are dropped instead.
    /// </summary>
    /// <summary>Abas do inspector que podem flutuar (espelha PanelsForTab do MainWindow).</summary>
    private static bool PanelsForTabKnown(string? tab)
        => tab is "fontes" or "mapa" or "luz" or "sistema" or "saida";

    private static void NormalizeCollections(ProjectDocument doc, List<string> fixes)
    {
        List<T> EnsureList<T>(List<T>? list, string name)
        {
            if (list is not null) return list;
            fixes.Add($"{name} null -> empty");
            return new List<T>();
        }

        T EnsureSection<T>(T? section, string name, Func<T> fallback) where T : class
        {
            if (section is not null) return section;
            fixes.Add($"{name} null -> default");
            return fallback();
        }

        // Sections.
        doc.Settings = EnsureSection(doc.Settings, "settings", () => new ProjectSettings());
        doc.Midi = EnsureSection(doc.Midi, "midi", () => new MidiSettings());
        doc.Piano = EnsureSection(doc.Piano, "piano", () => new PianoSettings());
        doc.Tracking = EnsureSection(doc.Tracking, "tracking", () => new TrackingSettings());
        doc.Audio = EnsureSection(doc.Audio, "audio", () => new AudioSettings());
        doc.Shader = EnsureSection(doc.Shader, "shader", () => new ShaderSettings());
        doc.Generative = EnsureSection(doc.Generative, "generative", () => new GenerativeSettings());
        doc.Cinema = EnsureSection(doc.Cinema, "cinema", () => new CinemaSettings());
        doc.Wall = EnsureSection(doc.Wall, "wall", () => new WallSettings());
        doc.OutputTransform = EnsureSection(doc.OutputTransform, "output_transform", () => new OutputTransformSettings());
        doc.Scheduler = EnsureSection(doc.Scheduler, "scheduler", () => new SchedulerSettings());
        doc.Lighting = EnsureSection(doc.Lighting, "lighting", () => new LightingSettings());
        doc.AdvancedOutput = EnsureSection(doc.AdvancedOutput, "advanced_output", () => new AdvancedOutputSettings());

        // Top-level collections.
        doc.Scenes = EnsureList(doc.Scenes, "scenes");
        doc.Presets = EnsureList(doc.Presets, "presets");
        doc.Surfaces = EnsureList(doc.Surfaces, "surfaces");
        doc.MappingRoutes = EnsureList(doc.MappingRoutes, "mapping_routes");
        doc.MediaBank = EnsureList(doc.MediaBank, "media_bank");
        if (doc.Metadata is null)
        {
            fixes.Add("metadata null -> empty");
            doc.Metadata = new Dictionary<string, string>();
        }

        // Nested collections.
        doc.Midi.Mappings = EnsureList(doc.Midi.Mappings, "midi.mappings");
        doc.Cinema.Cues = EnsureList(doc.Cinema.Cues, "cinema.cues");
        doc.Wall.Screens = EnsureList(doc.Wall.Screens, "wall.screens");
        doc.Wall.Scenes = EnsureList(doc.Wall.Scenes, "wall.scenes");
        doc.AdvancedOutput.Screens = EnsureList(doc.AdvancedOutput.Screens, "advanced_output.screens");
        doc.Lighting.Outputs = EnsureList(doc.Lighting.Outputs, "lighting.outputs");
        doc.Lighting.Patches = EnsureList(doc.Lighting.Patches, "lighting.patches");
        doc.Lighting.PixelMaps = EnsureList(doc.Lighting.PixelMaps, "lighting.pixel_maps");
        doc.Lighting.Fixtures = EnsureList(doc.Lighting.Fixtures, "lighting.fixtures");
        doc.Lighting.DmxInput = EnsureSection(doc.Lighting.DmxInput, "lighting.dmx_input", () => new DmxInputSettings());
        doc.Ui = EnsureSection(doc.Ui, "ui", () => new UiSettings());
        doc.Ui.Workspaces = EnsureList(doc.Ui.Workspaces, "ui.workspaces")
            .Where(ws => ws is not null)
            .Select(ws =>
            {
                ws!.Expanders ??= new Dictionary<string, bool>();
                return ws;
            })
            .ToList();
        doc.Ui.FloatingPanels = EnsureList(doc.Ui.FloatingPanels, "ui.floating_panels")
            .Where(f => f is not null && PanelsForTabKnown(f!.Tab))
            .ToList();

        // Scenes keep their index: replace null entries with an empty scene.
        for (int i = 0; i < doc.Scenes.Count; i++)
        {
            if (doc.Scenes[i] is not null) continue;
            fixes.Add($"scenes[{i}] null -> empty scene");
            doc.Scenes[i] = new SceneData();
        }

        foreach (var scene in doc.Scenes)
        {
            scene.Layers = EnsureList(scene.Layers, $"scene '{scene.Name}'.layers");
            scene.Layers.RemoveAll(layer => layer is null);
            if (!string.IsNullOrWhiteSpace(scene.GenMode) &&
                !Generative.GenerativeModule.IsValidModeName(scene.GenMode))
            {
                fixes.Add($"scene '{scene.Name}'.gen_mode '{scene.GenMode}' -> null");
                scene.GenMode = null;
            }
            else if (string.IsNullOrWhiteSpace(scene.GenMode))
            {
                scene.GenMode = null;
            }

            foreach (var layer in scene.Layers)
            {
                var genScale = Math.Clamp(double.IsFinite(layer.GenScale) ? layer.GenScale : 1.0, 0.1, 4.0);
                if (genScale != layer.GenScale) fixes.Add($"scene '{scene.Name}' layer '{layer.Name}'.gen_scale normalized");
                layer.GenScale = genScale;
                layer.GenOpacity = Math.Clamp(double.IsFinite(layer.GenOpacity) ? layer.GenOpacity : 0.7, 0.0, 1.0);
                if (layer.Effects != null) layer.Effects = LayerEffect.Normalize(layer.Effects);
                var fit = LayerData.NormalizeFitMode(layer.FitMode);
                if (fit != layer.FitMode)
                {
                    if (layer.FitMode != null)
                        fixes.Add($"scene '{scene.Name}' layer '{layer.Name}'.fit_mode '{layer.FitMode}' -> {(fit ?? "null")}");
                    layer.FitMode = fit;
                }

                if (string.IsNullOrWhiteSpace(layer.GenMode))
                {
                    layer.GenMode = null;
                    continue;
                }
                if (!Generative.GenerativeModule.IsValidModeName(layer.GenMode))
                {
                    fixes.Add($"scene '{scene.Name}' layer '{layer.Name}'.gen_mode '{layer.GenMode}' -> null");
                    layer.GenMode = null;
                }
                else
                {
                    layer.GenMode = Generative.GenerativeModule.NormalizeModeName(layer.GenMode);
                }
            }
        }

        foreach (var preset in doc.Presets)
        {
            if (preset is null) { fixes.Add("presets null entry removed"); continue; }
            preset.Layers = EnsureList(preset.Layers, $"preset '{preset.Name}'.layers");
            preset.Layers.RemoveAll(layer => layer is null);
        }
        doc.Presets.RemoveAll(preset => preset is null);

        foreach (var surface in doc.Surfaces)
        {
            if (surface is null) { fixes.Add("surfaces null entry removed"); continue; }
            // Corners drive the homography: an empty list would collapse the
            // quad, so a null set falls back to the full-screen square.
            if (surface.Corners is null)
            {
                fixes.Add($"surface '{surface.Name}'.corners null -> unit square");
                surface.Corners = SurfaceCorner.UnitSquare();
            }
        }
        doc.Surfaces.RemoveAll(surface => surface is null);

        doc.MappingRoutes.RemoveAll(route => route is null);
        doc.MediaBank.RemoveAll(entry => entry is null);
        doc.Midi.Mappings.RemoveAll(mapping => mapping is null);
        doc.Cinema.Cues.RemoveAll(cue => cue is null);
        doc.Lighting.Outputs.RemoveAll(o => o is null);
        doc.Lighting.Patches.RemoveAll(p => p is null);
        doc.Lighting.PixelMaps.RemoveAll(m => m is null);

        foreach (var screen in doc.AdvancedOutput.Screens)
        {
            if (screen is null) { fixes.Add("advanced_output.screens null entry removed"); continue; }
            screen.Slices = EnsureList(screen.Slices, $"advanced screen '{screen.Name}'.slices");
            foreach (var slice in screen.Slices)
            {
                if (slice is null) { fixes.Add("advanced_output slice null entry removed"); continue; }
                slice.InputPolygon = EnsureList(slice.InputPolygon, "advanced_output.slice.input_polygon");
                slice.OutputQuad = EnsureList(slice.OutputQuad, "advanced_output.slice.output_quad");
                slice.Mask = EnsureSection(slice.Mask, "advanced_output.slice.mask", () => new AdvancedMaskData());
                slice.Mask.Polygon = EnsureList(slice.Mask.Polygon, "advanced_output.slice.mask.polygon");
                slice.ColorCorrection = EnsureSection(slice.ColorCorrection, "advanced_output.slice.color_correction", () => new AdvancedColorCorrection());
            }
            screen.Slices.RemoveAll(slice => slice is null);
        }
        doc.AdvancedOutput.Screens.RemoveAll(screen => screen is null);
    }

    /// <summary>
    /// ProjectValidator: clamps out-of-range values that hand-edited or
    /// corrupted JSON could carry, and logs each fix. Never throws — a bad
    /// field should not kill the load.
    /// </summary>
    private void ValidateAndSanitize(ProjectDocument doc)
    {
        var fixes = new List<string>();
        NormalizeCollections(doc, fixes);
        NormalizeMediaPaths(doc, fixes);
        double ClampV(string name, double value, double min, double max, double fallback)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                fixes.Add($"{name} non-finite -> {fallback}");
                return fallback;
            }
            if (value < min || value > max)
            {
                fixes.Add($"{name} {value} -> clamped [{min}..{max}]");
                return Math.Clamp(value, min, max);
            }
            return value;
        }

        var g = doc.Generative ??= new GenerativeSettings();
        g.Speed = ClampV("generative.speed", g.Speed, 0.05, 8.0, 1.0);
        g.Scale = ClampV("generative.scale", g.Scale, 0.1, 16.0, 1.0);
        g.Trail = ClampV("generative.trail", g.Trail, 0.80, 0.985, 0.92);
        g.Alpha = ClampV("generative.alpha", g.Alpha, 0.0, 1.0, 1.0);
        if (!GenerativeModule.Modes.Contains(g.Mode, StringComparer.OrdinalIgnoreCase))
        {
            fixes.Add($"generative.mode '{g.Mode}' -> noise");
            g.Mode = "noise";
        }

        var tr = doc.Tracking ??= new TrackingSettings();
        doc.Kinect ??= new KinectSettings();

        var au = doc.Audio;
        au.OutputVolume = ClampV("audio.output_volume", au.OutputVolume, 0.0, 1.25, 0.8);
        au.EqLowDb = ClampV("audio.eq_low_db", au.EqLowDb, -15.0, 15.0, 0.0);
        au.EqMidDb = ClampV("audio.eq_mid_db", au.EqMidDb, -15.0, 15.0, 0.0);
        au.EqHiDb = ClampV("audio.eq_hi_db", au.EqHiDb, -15.0, 15.0, 0.0);
        tr.Smoothing = ClampV("tracking.smoothing", tr.Smoothing, 0.0, 0.95, 0.35);
        tr.MidiChannel = Math.Clamp(tr.MidiChannel, -1, 15);
        var trSource = (tr.Source ?? "").Trim().ToLowerInvariant();
        if (trSource is not ("kinect_skeleton" or "kinect_depth" or "webcam_motion" or "synthetic" or "hand_osc"))
        {
            fixes.Add($"tracking.source '{tr.Source}' -> kinect_skeleton");
            tr.Source = "kinect_skeleton";
        }
        var trFinger = (tr.FingerMode ?? "").Trim().ToLowerInvariant();
        if (trFinger is not ("glow" or "orb" or "portal"))
        {
            fixes.Add($"tracking.finger_mode '{tr.FingerMode}' -> glow");
            tr.FingerMode = "glow";
        }

        var ot = doc.OutputTransform ??= new OutputTransformSettings();
        ot.Scale = ClampV("output_transform.scale", ot.Scale, 0.05, 8.0, 1.0);
        ot.OffsetX = ClampV("output_transform.offset_x", ot.OffsetX, -1.0, 1.0, 0.0);
        ot.OffsetY = ClampV("output_transform.offset_y", ot.OffsetY, -1.0, 1.0, 0.0);
        ot.Rotation = ClampV("output_transform.rotation", ot.Rotation, -180.0, 180.0, 0.0);
        ot.CropLeft = ClampV("output_transform.crop_left", ot.CropLeft, 0.0, 0.45, 0.0);
        ot.CropTop = ClampV("output_transform.crop_top", ot.CropTop, 0.0, 0.45, 0.0);
        ot.CropRight = ClampV("output_transform.crop_right", ot.CropRight, 0.0, 0.45, 0.0);
        ot.CropBottom = ClampV("output_transform.crop_bottom", ot.CropBottom, 0.0, 0.45, 0.0);

        var wall = doc.Wall ??= new WallSettings();
        wall.Screens ??= new List<int>();
        wall.Scenes ??= new List<int>();
        wall.Screens.RemoveAll(s => s < 0);
        wall.Screens = wall.Screens.Distinct().OrderBy(s => s).ToList();
        if (wall.ConsoleScreen < -1) { fixes.Add($"wall.console_screen {wall.ConsoleScreen} -> -1"); wall.ConsoleScreen = -1; }
        wall.Shaders ??= new List<string>();
        wall.Calibrations ??= new();
        wall.Calibrations = wall.Calibrations.Take(4).Select(c => c?.Normalize() ?? new WallCalibration()).ToList();
        wall.Sources ??= new List<string>();
        wall.CellEnabled ??= new List<bool>();
        if (wall.SoloCell < -1 || wall.SoloCell > 3) wall.SoloCell = -1;
        if (wall.Screens.Count == 0 && wall.Enabled && !wall.Quadrants) { fixes.Add("wall.enabled with no screens -> disabled"); wall.Enabled = false; }

        var sched = doc.Scheduler ??= new SchedulerSettings();
        sched.Items ??= new List<SchedulerItem>();
        sched.Items.RemoveAll(i => i is null);
        foreach (var item in sched.Items)
        {
            if (item is null) continue;
            if (!System.Text.RegularExpressions.Regex.IsMatch(item.Time ?? "", @"^([01]\d|2[0-3]):[0-5]\d$"))
            {
                fixes.Add($"scheduler.time '{item.Time}' -> 08:00");
                item.Time = "08:00";
            }
            item.Days = Math.Clamp(item.Days, 1, 127);
            var act = (item.Action ?? "").Trim().ToLowerInvariant();
            if (act is not ("scene" or "next" or "prev" or "play" or "pause" or "stop"))
            {
                fixes.Add($"scheduler.action '{item.Action}' -> scene");
                item.Action = "scene";
            }
        }

        var light = doc.Lighting ??= new LightingSettings();
        light.Master = ClampV("lighting.master", light.Master, 0.0, 1.0, 1.0);
        light.Smoothing = ClampV("lighting.smoothing", light.Smoothing, 0.0, 0.95, 0.5);
        light.Sensitivity = ClampV("lighting.sensitivity", light.Sensitivity, 0.0, 4.0, 1.0);
        var profile = (light.InterfaceProfile ?? "").Trim().ToLowerInvariant();
        if (profile is not ("sl3000" or "lumikit_pro2_rdm" or "generic_dmx" or "artnet_node" or "sacn_node"))
        {
            fixes.Add($"lighting.interface_profile '{light.InterfaceProfile}' -> sl3000");
            light.InterfaceProfile = "sl3000";
            profile = "sl3000";
        }
        light.InterfaceName ??= "";
        light.Outputs ??= new List<LightingOutput>();
        light.Patches ??= new List<LightingPatch>();
        light.PixelMaps ??= new List<LightingPixelMap>();
        light.Fixtures ??= new List<LightingFixture>();
        foreach (var output in light.Outputs)
        {
            if (output is null) continue;
            var proto = (output.Protocol ?? "").Trim().ToLowerInvariant();
            if (proto is not ("artnet" or "sacn" or "serial" or "serial_raw" or "raw"
                              or "enttec_pro" or "enttec" or "sl3000"
                              or "lumikit" or "lumikit_pro2_rdm"))
            {
                fixes.Add($"lighting.output.protocol '{output.Protocol}' -> artnet");
                output.Protocol = "artnet";
                proto = "artnet";
            }
            else
            {
                // Aliases históricos → protocolos canônicos usados pelo LightingModule.
                proto = proto switch
                {
                    "serial_raw" or "raw" => "serial",
                    "enttec" or "sl3000" or "lumikit" or "lumikit_pro2_rdm" => "enttec_pro",
                    _ => proto
                };
                output.Protocol = proto;
            }

            // SL3000 (Sourlight) é Enttec Open DMX — serial raw 250k, não o
            // frame Enttec Pro. Migra projetos salvos antes dessa descoberta.
            if (profile == "sl3000" && proto == "enttec_pro")
            {
                fixes.Add("lighting.output.protocol 'enttec_pro' -> 'serial' (SL3000/Open DMX)");
                output.Protocol = "serial";
                proto = "serial";
            }

            output.SourceUniverse = Math.Clamp(output.SourceUniverse, 0, Vj_S0le_0.Lighting.DmxProtocol.MaxAppUniverses - 1);
            output.Fps = ClampV("lighting.output.fps", output.Fps, 1.0, 60.0, 40.0);
            output.Address = proto == "sacn"
                ? Math.Clamp(output.Address, 1, Vj_S0le_0.Lighting.DmxProtocol.SacnMaxUniverse)
                : Math.Clamp(output.Address, 0, Vj_S0le_0.Lighting.DmxProtocol.ArtNetMaxAddress);
        }
        light.Outputs.RemoveAll(o => o is null);
        foreach (var patch in light.Patches)
        {
            if (patch is null) continue;
            patch.Universe = Math.Clamp(patch.Universe, 0, Vj_S0le_0.Lighting.DmxProtocol.MaxAppUniverses - 1);
            patch.Channel = Math.Clamp(patch.Channel, 1, Vj_S0le_0.Lighting.DmxProtocol.UniverseSize);
            patch.InMin = ClampV("lighting.patch.in_min", patch.InMin, -10.0, 10.0, 0.0);
            patch.InMax = ClampV("lighting.patch.in_max", patch.InMax, -10.0, 10.0, 1.0);
            patch.OutMin = ClampV("lighting.patch.out_min", patch.OutMin, 0.0, 255.0, 0.0);
            patch.OutMax = ClampV("lighting.patch.out_max", patch.OutMax, 0.0, 255.0, 255.0);
            patch.Value = ClampV("lighting.patch.value", patch.Value, 0.0, 1.0, 0.5);
            var combine = (patch.Combine ?? "").Trim().ToLowerInvariant();
            patch.Combine = combine == "add" ? "add" : "replace";
        }
        light.Patches.RemoveAll(p => p is null);
        foreach (var map in light.PixelMaps)
        {
            if (map is null) continue;
            map.Universe = Math.Clamp(map.Universe, 0, Vj_S0le_0.Lighting.DmxProtocol.MaxAppUniverses - 1);
            map.Width = Math.Clamp(map.Width, 1, 1024);
            map.Height = Math.Clamp(map.Height, 1, 1024);
            map.Fps = ClampV("lighting.pixel_map.fps", map.Fps, 1.0, 60.0, 20.0);
        }
        light.PixelMaps.RemoveAll(m => m is null);
        foreach (var fx in light.Fixtures)
        {
            if (fx is null) continue;
            fx.Name = string.IsNullOrWhiteSpace(fx.Name) ? "Fixture" : fx.Name.Trim();
            var t = (fx.Type ?? "generic_dmx").Trim().ToLowerInvariant();
            fx.Type = t is ("par_rgb" or "par_dimmer" or "generic_dmx") ? t : "generic_dmx";
            fx.Mode = string.IsNullOrWhiteSpace(fx.Mode) ? "RGB" : fx.Mode.Trim();
            fx.Universe = Math.Clamp(fx.Universe, 0, Vj_S0le_0.Lighting.DmxProtocol.MaxAppUniverses - 1);
            fx.StartChannel = Math.Clamp(fx.StartChannel, 1, Vj_S0le_0.Lighting.DmxProtocol.UniverseSize);
            fx.Channels = Math.Clamp(fx.Channels, 1, 64);
            fx.Note ??= "";
        }
        light.Fixtures.RemoveAll(f => f is null);

        var advanced = doc.AdvancedOutput ??= new AdvancedOutputSettings();
        advanced.Screens ??= new List<AdvancedScreenData>();
        advanced.SnapDistance = ClampV("advanced_output.snap_distance", advanced.SnapDistance, 0.0, 0.25, 0.015);
        if (advanced.EditorMode != "input" && advanced.EditorMode != "output")
        {
            fixes.Add($"advanced_output.editor_mode '{advanced.EditorMode}' -> output");
            advanced.EditorMode = "output";
        }
        foreach (var screen in advanced.Screens)
        {
            if (screen is null) continue;
            screen.Width = Math.Clamp(screen.Width, 1, 16384);
            screen.Height = Math.Clamp(screen.Height, 1, 16384);
            screen.Slices ??= new List<AdvancedSliceData>();
            foreach (var slice in screen.Slices)
            {
                if (slice is null) continue;
                slice.InputRect ??= new AdvancedRect();
                slice.OutputQuad ??= AdvancedPoint.UnitSquare();
                if (slice.OutputQuad.Count != 4) slice.OutputQuad = AdvancedPoint.UnitSquare();
                slice.Mask ??= new AdvancedMaskData();
                slice.ColorCorrection ??= new AdvancedColorCorrection();
                slice.SourceSurfaceId ??= "";
                if (slice.SourceSurfaceId.Length > 128)
                {
                    fixes.Add("advanced_output.source_surface_id truncated");
                    slice.SourceSurfaceId = slice.SourceSurfaceId[..128];
                }
                if (slice.SourceMode != "program" && slice.SourceMode != "surface")
                {
                    fixes.Add($"advanced_output.source_mode '{slice.SourceMode}' -> program");
                    slice.SourceMode = "program";
                }
                slice.Opacity = ClampV("advanced_output.slice.opacity", slice.Opacity, 0.0, 1.0, 1.0);
                slice.InputRect.X = ClampV("advanced_output.input_rect.x", slice.InputRect.X, 0.0, 1.0, 0.0);
                slice.InputRect.Y = ClampV("advanced_output.input_rect.y", slice.InputRect.Y, 0.0, 1.0, 0.0);
                slice.InputRect.Width = ClampV("advanced_output.input_rect.width", slice.InputRect.Width, 0.0001, 1.0, 1.0);
                slice.InputRect.Height = ClampV("advanced_output.input_rect.height", slice.InputRect.Height, 0.0001, 1.0, 1.0);
                foreach (var point in slice.OutputQuad)
                {
                    point.X = ClampV("advanced_output.output_quad.x", point.X, 0.0, 1.0, 0.0);
                    point.Y = ClampV("advanced_output.output_quad.y", point.Y, 0.0, 1.0, 0.0);
                }
                if (slice.Mask?.Polygon is { } maskPoly)
                {
                    slice.Mask.Feather = ClampV("advanced_output.mask.feather", slice.Mask.Feather, 0.0, 1.0, 0.02);
                    foreach (var point in maskPoly)
                    {
                        if (point is null) continue;
                        point.X = ClampV("advanced_output.mask.polygon.x", point.X, 0.0, 1.0, 0.0);
                        point.Y = ClampV("advanced_output.mask.polygon.y", point.Y, 0.0, 1.0, 0.0);
                    }
                }
                if (slice.OutputMesh is { } mesh)
                {
                    mesh.Columns = (int)ClampV("advanced_output.mesh.columns", mesh.Columns, 2, 32, 2);
                    mesh.Rows = (int)ClampV("advanced_output.mesh.rows", mesh.Rows, 2, 32, 2);
                    mesh.Vertices ??= new List<AdvancedPoint>();
                    // Empty Vertices means "no mesh" (quad mode) — only a
                    // non-empty list with the wrong count is corrupt data.
                    if (mesh.Vertices.Count > 0 && mesh.Vertices.Count != mesh.Columns * mesh.Rows)
                    {
                        fixes.Add("advanced_output.mesh.vertices rebuilt");
                        mesh.Vertices = new List<AdvancedPoint>(mesh.Columns * mesh.Rows);
                        for (var row = 0; row < mesh.Rows; row++)
                        {
                            var y = row / (double)(mesh.Rows - 1);
                            for (var column = 0; column < mesh.Columns; column++)
                                mesh.Vertices.Add(new AdvancedPoint
                                {
                                    X = column / (double)(mesh.Columns - 1),
                                    Y = y
                                });
                        }
                    }
                    foreach (var vertex in mesh.Vertices)
                    {
                        vertex.X = ClampV("advanced_output.mesh.vertex.x", vertex.X, 0.0, 1.0, 0.0);
                        vertex.Y = ClampV("advanced_output.mesh.vertex.y", vertex.Y, 0.0, 1.0, 0.0);
                    }
                }
            }
        }

        doc.Scenes ??= new List<SceneData>();
        foreach (var scene in doc.Scenes)
        {
            if (scene?.Layers is not { } layers) continue;
            foreach (var layer in layers)
            {
                if (layer is null) continue;
                layer.Opacity = ClampV($"layer[{scene.Name}].opacity", layer.Opacity, 0.0, 1.0, 1.0);
            }
        }

        doc.MappingRoutes ??= new List<MappingRouteData>();
        doc.MappingRoutes.RemoveAll(route => route is null || string.IsNullOrWhiteSpace(route.LayerId));
        foreach (var route in doc.MappingRoutes)
        {
            route.SurfaceId ??= "";
            route.ScreenId ??= "";
            route.SliceId ??= "";
            if (route.LayerId.Length > 128) route.LayerId = route.LayerId[..128];
            if (route.SurfaceId.Length > 128) route.SurfaceId = route.SurfaceId[..128];
            if (route.ScreenId.Length > 128) route.ScreenId = route.ScreenId[..128];
            if (route.SliceId.Length > 128) route.SliceId = route.SliceId[..128];
        }

        var cinema = doc.Cinema ??= new CinemaSettings();
        // 0 means "free-running seconds" (see CinemaSettings.Bpm), so it is valid.
        if (cinema.Bpm is { } bpm) cinema.Bpm = ClampV("cinema.bpm", bpm, 0, 999, 0);

        if (fixes.Count > 0)
            _logger.Warn($"[Project] Sanitized {fixes.Count} field(s): {string.Join("; ", fixes)}");
    }
    /// <summary>
    /// Rewrites media paths that point inside the application directory to
    /// forward-slash paths relative to it. Without this a project file captures
    /// absolute build-directory paths (…/bin/Debug/…/media/clip.mp4), so the same
    /// project breaks when the build moves to Release, when the repo is cloned
    /// elsewhere, or when it is opened on another machine (video art projects are
    /// meant to travel). Relative paths resolve against
    /// <see cref="AppContext.BaseDirectory"/> through <see cref="ResolveMediaPath"/>.
    /// Only paths under the app directory are rewritten: media that lives elsewhere
    /// stays absolute, because it genuinely cannot be made portable.
    /// </summary>
    private static void NormalizeMediaPaths(ProjectDocument doc, List<string> fixes)
    {
        if (doc.Wall?.Sources != null)
            for (var i = 0; i < doc.Wall.Sources.Count; i++)
                doc.Wall.Sources[i] = ToPortableMediaPath(doc.Wall.Sources[i]);
        foreach (var scene in doc.Scenes ?? new List<SceneData>())
        {
            if (scene.Layers == null) continue;
            foreach (var layer in scene.Layers)
            {
                if (layer == null) continue;
                var before = layer.MediaUri;
                var after = ToPortableMediaPath(before);
                if (string.Equals(before, after, StringComparison.Ordinal)) continue;
                layer.MediaUri = after;
                fixes.Add($"layer.{layer.Name}.media_uri -> {after}");
            }
        }
    }

    /// <summary>Build-output path separators that precede a configuration directory.</summary>
    private static readonly string[] BinMarkers = { "\\bin\\", "/bin/" };

    /// <summary>Makes an absolute path under the app directory relative; returns it unchanged otherwise.</summary>
    public static string ToPortableMediaPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return path;
        if (!Path.IsPathFullyQualified(path)) return path;
        try
        {
            var full = Path.GetFullPath(path);

            // Current build: the path is directly under the app directory.
            var baseDir = Path.GetFullPath(AppContext.BaseDirectory);
            if (full.StartsWith(baseDir, StringComparison.OrdinalIgnoreCase))
            {
                var rel = Path.GetRelativePath(baseDir, full);
                if (!rel.StartsWith("..", StringComparison.Ordinal)) return rel.Replace('\\', '/');
            }

            // Sibling build: a project saved by Debug then opened from Release (or
            // the reverse) carries .../bin/<Config>/<TFM>/media/... Detach from the
            // app root above "bin" so the path becomes portable again instead of
            // silently surviving as an absolute path that only works on this box.
            foreach (var marker in BinMarkers)
            {
                var i = full.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
                if (i <= 0) continue;
                // The app root is the directory that owns "bin": the build output
                // lives below it, source folders beside it. Requiring that shape
                // keeps an unrelated .../bin/... path from being rewritten.
                var appRoot = full[..i];
                if (!Directory.Exists(Path.Combine(appRoot, "bin"))) continue;
                var rel = Path.GetRelativePath(appRoot, full).Replace('\\', '/');
                if (rel.StartsWith("..", StringComparison.Ordinal)) continue;
                // A sibling-build path still resolves correctly only if it
                // collapses to the shared media root — "bin/<Config>/..." would
                // re-anchor under the current build's BaseDirectory and break.
                var mi = rel.IndexOf("/media/", StringComparison.OrdinalIgnoreCase);
                return mi >= 0 ? rel[(mi + 1)..] : rel;
            }

            return path;
        }
        catch
        {
            return path;
        }
    }

    /// <summary>Resolves a stored media path: relative paths are anchored to the app directory.</summary>
    public static string ResolveMediaPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return path;
        return Path.IsPathFullyQualified(path)
            ? path
            : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, path));
    }
}

/// <summary>Result of a save → reopen → compare cycle.</summary>
public sealed record ProjectRoundTripResult(
    bool Ok,
    string ExpectedFingerprint,
    string ActualFingerprint,
    string Path);
