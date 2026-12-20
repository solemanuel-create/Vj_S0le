using System.IO;
using Vj_S0le_0.Generative;
using Vj_S0le_0.Project;
using Vj_S0le_0.Shaders;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Pins the program-FX exclusivity contract: the shader .fs draws an opaque
/// fullscreen quad over the generative pass, so both being enabled at once
/// meant generative was never visible ("generative doesn't work" report).
/// The host wires <c>DisableExclusivePeer</c> both ways in MainWindow; these
/// tests freeze that wiring so enabling one layer always disables the other.
/// </summary>
public class FxExclusivityTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "vjfx_" + Path.GetRandomFileName());

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    private (ProjectModule project, GenerativeModule gen, ShaderModule shader) Create()
    {
        Directory.CreateDirectory(_dir);
        var project = new ProjectModule(new NullLogger(), Path.Combine(_dir, "t.vjs0le.json"));
        project.Initialize();
        var gen = new GenerativeModule(project, new NullLogger());
        var shader = new ShaderModule(project, new NullLogger(), Path.Combine(_dir, "shaders"));
        // Same wiring as MainWindow.xaml.cs.
        shader.DisableExclusivePeer = () => gen.SetEnabled(false);
        gen.DisableExclusivePeer = () => shader.SetEnabled(false);
        return (project, gen, shader);
    }

    [Fact]
    public void Enabling_shader_disables_generative()
    {
        var (_, gen, shader) = Create();
        gen.SelectMode("noise");
        Assert.True(gen.Enabled);

        shader.SetEnabled(true);

        Assert.True(shader.Enabled);
        Assert.False(gen.Enabled);
    }

    [Fact]
    public void Enabling_generative_disables_shader()
    {
        var (_, gen, shader) = Create();
        shader.SetEnabled(true);
        Assert.True(shader.Enabled);

        gen.SetEnabled(true);

        Assert.True(gen.Enabled);
        Assert.False(shader.Enabled);
    }

    [Fact]
    public void SelectMode_disables_shader_peer()
    {
        var (_, gen, shader) = Create();
        shader.SetEnabled(true);

        Assert.True(gen.SelectMode("geometry"));

        Assert.True(gen.Enabled);
        Assert.False(shader.Enabled);
    }

    [Fact]
    public void Disabling_one_never_touches_the_other()
    {
        var (_, gen, shader) = Create();
        gen.SetEnabled(true);
        shader.SetEnabled(false);

        gen.SetEnabled(false);

        Assert.False(gen.Enabled);
        Assert.False(shader.Enabled);
    }
}
