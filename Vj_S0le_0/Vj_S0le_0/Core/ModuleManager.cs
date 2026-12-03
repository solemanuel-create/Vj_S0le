using System.Collections.Generic;

namespace Vj_S0le_0.Core;

public sealed class ModuleManager
{
    private readonly List<IModule> _modules = new();
    private readonly ILogger _logger;

    public ModuleManager(ILogger logger)
    {
        _logger = logger;
    }

    public IReadOnlyList<IModule> Modules => _modules;

    public void Add(IModule module) => _modules.Add(module);

    public void InitializeAll()
    {
        foreach (var m in _modules)
        {
            try { m.Initialize(); _logger.Info($"[OK] {m.Name} initialized"); }
            catch (Exception ex) { _logger.Error($"[FAIL] {m.Name} initialize", ex); }
        }
    }

    public void UpdateAll(double dt)
    {
        foreach (var m in _modules)
        {
            if (m.Health == ModuleHealth.Faulted) continue;
            try { m.Update(dt); }
            catch (Exception ex) { _logger.Error($"[FAIL] {m.Name} update", ex); }
        }
    }

    public void RenderAll()
    {
        foreach (var m in _modules)
        {
            if (m.Health == ModuleHealth.Faulted) continue;
            try { m.Render(); }
            catch (Exception ex) { _logger.Error($"[FAIL] {m.Name} render", ex); }
        }
    }

    public void ShutdownAll()
    {
        for (int i = _modules.Count - 1; i >= 0; i--)
        {
            var m = _modules[i];
            try { m.Shutdown(); _logger.Info($"[OK] {m.Name} shutdown"); }
            catch (Exception ex) { _logger.Error($"[FAIL] {m.Name} shutdown", ex); }
        }
    }
}
