using System.Collections.Generic;

namespace Vj_S0le_0.Core;

public sealed class ModuleManager
{
    private readonly List<IModule> _modules = new();
    private readonly HashSet<IModule> _managerFaulted = new();
    private readonly HashSet<(IModule Module, string Operation)> _loggedFaults = new();
    private readonly ILogger _logger;

    public ModuleManager(ILogger logger)
    {
        _logger = logger;
    }

    public IReadOnlyList<IModule> Modules => _modules;

    /// <summary>Modules whose lifecycle call escaped with an exception.</summary>
    public IReadOnlyCollection<IModule> ManagerFaultedModules => _managerFaulted;

    public string? FaultSummary => _managerFaulted.Count == 0
        ? null
        : $"Falha em módulo: {string.Join(", ", _managerFaulted.Select(m => m.Name))} (detalhes no log)";

    public void Add(IModule module) => _modules.Add(module);

    public void InitializeAll()
    {
        foreach (var m in _modules)
        {
            if (_managerFaulted.Contains(m)) continue;
            try { m.Initialize(); _logger.Info($"[OK] {m.Name} initialized"); }
            catch (Exception ex) { RecordFault(m, "initialize", ex); }
        }
    }

    public void UpdateAll(double dt)
    {
        foreach (var m in _modules)
        {
            if (_managerFaulted.Contains(m) || m.Health == ModuleHealth.Faulted) continue;
            try { m.Update(dt); }
            catch (Exception ex) { RecordFault(m, "update", ex); }
        }
    }

    public void RenderAll()
    {
        foreach (var m in _modules)
        {
            if (_managerFaulted.Contains(m) || m.Health == ModuleHealth.Faulted) continue;
            try { m.Render(); }
            catch (Exception ex) { RecordFault(m, "render", ex); }
        }
    }

    public void ShutdownAll()
    {
        for (int i = _modules.Count - 1; i >= 0; i--)
        {
            var m = _modules[i];
            try { m.Shutdown(); _logger.Info($"[OK] {m.Name} shutdown"); }
            catch (Exception ex) { RecordFault(m, "shutdown", ex); }
        }
    }

    private void RecordFault(IModule module, string operation, Exception exception)
    {
        _managerFaulted.Add(module);
        if (_loggedFaults.Add((module, operation)))
            _logger.Error($"[FAIL] {module.Name} {operation}; module disabled for this session", exception);
    }
}
