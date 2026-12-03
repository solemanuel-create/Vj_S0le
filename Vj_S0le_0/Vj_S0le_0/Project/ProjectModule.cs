using System;
using System.IO;
using Vj_S0le_0.Core;

namespace Vj_S0le_0.Project;

public sealed class ProjectModule : IModule
{
    private readonly ILogger _logger;
    private readonly ProjectStore _store;
    private readonly string _projectPath;
    private readonly TimeSpan _autosaveInterval;
    private DateTimeOffset _lastAutosave = DateTimeOffset.MinValue;
    private DateTimeOffset _lastChange = DateTimeOffset.MinValue;
    private bool _dirty;

    public string Name => "Project";
    public ModuleHealth Health { get; private set; } = ModuleHealth.Healthy;
    public string? LastError { get; private set; }

    public ProjectDocument Current { get; private set; } = new();
    public string ProjectPath => _projectPath;
    public DateTimeOffset? LastSavedAt { get; private set; }
    public DateTimeOffset? LastAutosaveAt { get; private set; }
    public bool IsDirty => _dirty;

    public ProjectModule(ILogger logger, string? projectPath = null, TimeSpan? autosaveInterval = null, int maxBackups = 5)
    {
        _logger = logger;
        _store = new ProjectStore(logger, maxBackups);
        _projectPath = projectPath ?? Path.Combine(AppContext.BaseDirectory, "projects", "default.vjs0le.json");
        _autosaveInterval = autosaveInterval ?? TimeSpan.FromSeconds(30);
    }

    public void Initialize()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_projectPath)!);
            Current = _store.LoadOrCreate(_projectPath, () => CreateDefault());
            _dirty = false;
            LastSavedAt = DateTimeOffset.UtcNow;
            _lastAutosave = DateTimeOffset.UtcNow;
            Health = ModuleHealth.Healthy;
            _logger.Info($"[Project] Ready: {_projectPath}");
        }
        catch (Exception ex)
        {
            Health = ModuleHealth.Faulted;
            LastError = ex.Message;
            _logger.Error("[Project] Initialize failed", ex);
        }
    }

    public void Update(double deltaTime)
    {
        if (Health == ModuleHealth.Faulted) return;
        if (!_dirty) return;
        var now = DateTimeOffset.UtcNow;
        if (now - _lastAutosave < _autosaveInterval) return;
        if (now - _lastChange < TimeSpan.FromSeconds(1)) return; // debounce writes

        try
        {
            _store.Save(Current, _projectPath);
            _dirty = false;
            LastSavedAt = now;
            LastAutosaveAt = now;
            _lastAutosave = now;
            Health = ModuleHealth.Healthy;
            LastError = null;
            _logger.Info("[Project] Autosave complete");
        }
        catch (Exception ex)
        {
            Health = ModuleHealth.Degraded;
            LastError = ex.Message;
            _logger.Error("[Project] Autosave failed", ex);
        }
    }

    public void Render() { }

    public void Shutdown()
    {
        try
        {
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
        _logger.Debug($"[Project] Dirty: {reason}");
    }

    public void SaveNow(string reason = "manual")
    {
        _store.Save(Current, _projectPath);
        _dirty = false;
        LastSavedAt = DateTimeOffset.UtcNow;
        _lastAutosave = LastSavedAt.Value;
        _logger.Info($"[Project] SaveNow: {reason}");
    }

    public void Reload()
    {
        Current = _store.Load(_projectPath);
        _dirty = false;
        LastSavedAt = DateTimeOffset.UtcNow;
        _logger.Info("[Project] Reloaded from disk");
    }

    private static ProjectDocument CreateDefault()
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
