using System;
using System.IO;
using System.Linq;
using System.Text;
using Vj_S0le_0.Core;
using Vj_S0le_0.Generative;

namespace Vj_S0le_0.Project;


public sealed partial class ProjectStore
{
    private readonly ILogger _logger;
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
}
