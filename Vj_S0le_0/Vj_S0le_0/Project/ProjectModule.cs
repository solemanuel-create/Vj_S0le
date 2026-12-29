using System;
using System.IO;
using System.Threading;
using Vj_S0le_0.Core;

namespace Vj_S0le_0.Project;

public sealed class ProjectModule : IModule
{
    private readonly ILogger _logger;
    private readonly ProjectStore _store;
    private readonly TimeSpan _autosaveInterval;
    private readonly string? _recentPath;
    private string _projectPath;
    private DateTimeOffset _lastAutosave = DateTimeOffset.MinValue;
    private DateTimeOffset _lastChange = DateTimeOffset.MinValue;
    private volatile bool _dirty;
    private long _lastDirtyLogMs;
    private string _lastDirtyReason = "";
    private int _dirtyLogSuppressed;

    // ---- Autosave thread (avoid blocking render/UI thread on I/O) ----
    private readonly object _autosaveGate = new();
    private ProjectDocument? _pendingDocument;
    private string? _pendingPath;
    private Thread? _autosaveThread;
    private volatile bool _autosaveStop;
    private readonly ManualResetEventSlim _autosaveWake = new(false);
    private int _autosaveCount;

    public string Name => "Project";
    public ModuleHealth Health { get; private set; } = ModuleHealth.Healthy;
    public string? LastError { get; private set; }

    public ProjectDocument Current { get; private set; } = new();
    public string ProjectPath => _projectPath;
    public DateTimeOffset? LastSavedAt { get; private set; }
    public DateTimeOffset? LastAutosaveAt { get; private set; }
    public bool IsDirty => _dirty;

    // Monotonic mutation counter: lets the UI cache the SHA-256 fingerprint
    // (full JSON serialize + hash) instead of recomputing it every tick.
    private long _revision;
    public long Revision => Interlocked.Read(ref _revision);
    private void BumpRevision() => Interlocked.Increment(ref _revision);

    public ProjectModule(
        ILogger logger,
        string? projectPath = null,
        TimeSpan? autosaveInterval = null,
        int maxBackups = 5,
        bool rememberRecent = false)
    {
        _logger = logger;
        _store = new ProjectStore(logger, maxBackups);
        _projectPath = projectPath ?? Path.Combine(AppContext.BaseDirectory, "projects", "default.vjs0le.json");
        _autosaveInterval = autosaveInterval ?? TimeSpan.FromSeconds(30);
        var dir = Path.GetDirectoryName(_projectPath);
        _recentPath = rememberRecent && !string.IsNullOrWhiteSpace(dir)
            ? Path.Combine(dir, "recent.txt")
            : null;
    }

    public void Initialize()
    {
        try
        {
            var startPath = ResolveStartupPath();
            var dir = Path.GetDirectoryName(startPath);
            if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);

            Current = _store.LoadOrCreate(startPath, CreateDefault);
            BumpRevision();
            _projectPath = startPath;
            _dirty = false;
            LastSavedAt = DateTimeOffset.UtcNow;
            _lastAutosave = DateTimeOffset.UtcNow;
            Health = ModuleHealth.Healthy;
            _logger.Info($"[Project] Ready: {_projectPath} fingerprint={Current.Fingerprint()}");

            // Start autosave thread (background, non-blocking)
            _autosaveThread = new Thread(AutosaveLoop)
            {
                IsBackground = true,
                Name = "Project-Autosave"
            };
            _autosaveThread.Start();
        }
        catch (Exception ex)
        {
            Health = ModuleHealth.Faulted;
            LastError = ex.Message;
            _logger.Error("[Project] Initialize failed", ex);
        }
    }

    /// <summary>
    /// Start with the last project the operator opened, like a VJ app does.
    /// Falls back to the default path when the remembered file is gone.
    /// </summary>
    private string ResolveStartupPath()
    {
        if (_recentPath == null || !File.Exists(_recentPath)) return _projectPath;
        try
        {
            var remembered = File.ReadAllText(_recentPath).Trim();
            if (remembered.Length > 0 && File.Exists(remembered)) return remembered;
            _logger.Warn($"[Project] remembered project not found: {remembered}");
        }
        catch (Exception ex)
        {
            _logger.Warn($"[Project] recent project unreadable: {ex.Message}");
        }
        return _projectPath;
    }

    public void Update(double deltaTime)
    {
        if (Health == ModuleHealth.Faulted) return;
        if (!_dirty) return;
        var now = DateTimeOffset.UtcNow;
        if (now - _lastAutosave < _autosaveInterval) return;
        if (now - _lastChange < TimeSpan.FromSeconds(1)) return; // debounce writes

        // Queue autosave to background thread (latest-wins)
        lock (_autosaveGate)
        {
            _pendingDocument = Current;
            _pendingPath = _projectPath;
        }
        _autosaveWake.Set();
        _lastAutosave = now;
    }

    /// <summary>Background thread: drains pending autosave requests and writes to disk.</summary>
    private void AutosaveLoop()
    {
        while (!_autosaveStop)
        {
            _autosaveWake.Wait();
            if (_autosaveStop) break;

            ProjectDocument? doc;
            string? path;
            lock (_autosaveGate)
            {
                if (_pendingDocument == null)
                {
                    _autosaveWake.Reset();
                    continue;
                }
                doc = _pendingDocument;
                path = _pendingPath;
                _pendingDocument = null;
                _pendingPath = null;
            }

            try
            {
                if (path != null)
                    _store.Save(doc, path);
                var now = DateTimeOffset.UtcNow;
                LastSavedAt = now;
                LastAutosaveAt = now;
                Health = ModuleHealth.Healthy;
                LastError = null;
                _autosaveCount++;
                _logger.Info($"[Project] Autosave complete (count={_autosaveCount})");
            }
            catch (Exception ex)
            {
                Health = ModuleHealth.Degraded;
                LastError = ex.Message;
                _logger.Error("[Project] Autosave failed", ex);
            }
        }
    }

    public void Render() { }

    public void Shutdown()
    {
        try
        {
            // Stop autosave thread
            _autosaveStop = true;
            _autosaveWake.Set();
            _autosaveThread?.Join(1000); // Wait up to 1s for pending save

            // Final save on shutdown (synchronous)
            if (_dirty)
            {
                _store.Save(Current, _projectPath);
                _dirty = false;
                LastSavedAt = DateTimeOffset.UtcNow;
                _logger.Info("[Project] Saved on shutdown");
            }
        }
        catch (Exception ex)
        {
            Health = ModuleHealth.Degraded;
            LastError = ex.Message;
            _logger.Error("[Project] Shutdown save failed", ex);
        }
    }

    public void MarkDirty(string reason = "change")
    {
        _dirty = true;
        _lastChange = DateTimeOffset.UtcNow;
        Current.ModifiedAt = _lastChange;
        BumpRevision();
        // Drag de canto dispara MarkDirty a cada move: logar+AutoFlush por
        // chamada gerava ~7.800 linhas em 27s e prendia a UI thread.
        var now = Environment.TickCount64;
        if (!string.Equals(reason, _lastDirtyReason, StringComparison.Ordinal) || now - _lastDirtyLogMs >= 500)
        {
            var extra = _dirtyLogSuppressed > 0 ? $" (+{_dirtyLogSuppressed} suprimidos)" : "";
            _logger.Debug($"[Project] Dirty: {reason}{extra}");
            _lastDirtyReason = reason;
            _lastDirtyLogMs = now;
            _dirtyLogSuppressed = 0;
        }
        else
        {
            _dirtyLogSuppressed++;
        }
    }

    public void SaveNow(string reason = "manual")
    {
        _store.Save(Current, _projectPath);
        _dirty = false;
        LastSavedAt = DateTimeOffset.UtcNow;
        _lastAutosave = LastSavedAt.Value;
        RememberPath();
        _logger.Info($"[Project] SaveNow: {reason} fingerprint={Current.Fingerprint()}");
    }

    /// <summary>Save to a new file and keep working on it ("Salvar como").</summary>
    public void SaveAs(string path, string reason = "save-as")
    {
        _store.Save(Current, path);
        _projectPath = path;
        _dirty = false;
        LastSavedAt = DateTimeOffset.UtcNow;
        _lastAutosave = LastSavedAt.Value;
        RememberPath();
        _logger.Info($"[Project] SaveAs: {reason} {path} fingerprint={Current.Fingerprint()}");
    }

    /// <summary>Open a project file chosen by the operator ("Abrir...").</summary>
    public void OpenFrom(string path)
    {
        Current = _store.Load(path);
        BumpRevision();
        _projectPath = path;
        _dirty = false;
        LastSavedAt = DateTimeOffset.UtcNow;
        _lastAutosave = DateTimeOffset.UtcNow;
        Health = ModuleHealth.Healthy;
        LastError = null;
        RememberPath();
        _logger.Info($"[Project] Opened: {path} fingerprint={Current.Fingerprint()}");
    }

    /// <summary>Start a fresh document ("Novo"). Not saved until the operator saves.</summary>
    public void NewProject(string reason = "new")
    {
        Current = CreateDefault();
        BumpRevision();
        _dirty = true;
        _lastChange = DateTimeOffset.UtcNow;
        LastSavedAt = null;
        LastAutosaveAt = null;
        Health = ModuleHealth.Healthy;
        LastError = null;
        _logger.Info($"[Project] New: {reason} fingerprint={Current.Fingerprint()}");
    }

    /// <summary>
    /// Save the current document, reopen it with a brand-new store and compare
    /// the state. Returns the two fingerprints so smoke/UI can report them.
    /// </summary>
    public ProjectRoundTripResult VerifyRoundTrip(string reason = "verify")
    {
        var result = _store.VerifyRoundTrip(Current, _projectPath);
        _dirty = false;
        LastSavedAt = DateTimeOffset.UtcNow;
        _lastAutosave = LastSavedAt.Value;
        _logger.Info($"[Project] VerifyRoundTrip: {reason} ok={result.Ok} expected={result.ExpectedFingerprint} actual={result.ActualFingerprint}");
        return result;
    }

    /// <summary>
    /// Swap the in-memory document (used by tests/smokes to build a known
    /// state and to restore the previous one). The caller decides when to save.
    /// </summary>
    public void Replace(ProjectDocument doc, string reason = "replace")
    {
        Current = doc;
        BumpRevision();
        _lastChange = DateTimeOffset.UtcNow;
        _dirty = true;
        _logger.Info($"[Project] Replace: {reason} fingerprint={Current.Fingerprint()}");
    }

    public void Reload()
    {
        Current = _store.Load(_projectPath);
        BumpRevision();
        _dirty = false;
        LastSavedAt = DateTimeOffset.UtcNow;
        _logger.Info($"[Project] Reloaded from disk fingerprint={Current.Fingerprint()}");
    }

    private void RememberPath()
    {
        if (_recentPath == null) return;
        try
        {
            var dir = Path.GetDirectoryName(_recentPath);
            if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(_recentPath, _projectPath);
        }
        catch (Exception ex)
        {
            _logger.Warn($"[Project] could not remember last project: {ex.Message}");
        }
    }

    public static ProjectDocument CreateDefault()
    {
        var doc = new ProjectDocument
        {
            Name = "Default Session",
            Metadata =
            {
                ["created_by"] = "Vj_S0le_0",
                ["phase"] = "2"
            }
        };
        doc.Scenes.Add(new SceneData { Name = "Scene 1" });
        return doc;
    }
}
