namespace Vj_S0le_0.Core;

public enum ModuleHealth
{
    Healthy,
    Degraded,
    Faulted
}

public interface IModule
{
    string Name { get; }
    ModuleHealth Health { get; }
    string? LastError { get; }
    void Initialize();
    void Update(double deltaTime);
    void Render();
    void Shutdown();
}
