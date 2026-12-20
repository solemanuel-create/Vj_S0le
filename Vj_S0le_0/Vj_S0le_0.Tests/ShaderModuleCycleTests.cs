using System;
using System.IO;
using Vj_S0le_0.Project;
using Vj_S0le_0.Shaders;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Contrato do ciclo da tecla S (ShaderModule.Cycle): rodada completa
/// shader1..N -> off -> shader1, pulando entradas com ParseError. Regressão
/// do bug "S só alternava video-pointcloud": ao desligar, o ciclo
/// reativava Settings.File — que por acaso era o último item da lista —
/// prendendo o gesto num único shader para sempre.
/// </summary>
public class ShaderModuleCycleTests : IDisposable
{
    private readonly string _dir;

    public ShaderModuleCycleTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "vjs0le_shadercycle_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    private ShaderModule Create(params (string File, string Source)[] files)
    {
        var lib = Path.Combine(_dir, "shaders");
        Directory.CreateDirectory(lib);
        foreach (var (file, source) in files)
            File.WriteAllText(Path.Combine(lib, file), source);

        var projectDir = Path.Combine(_dir, "proj");
        Directory.CreateDirectory(projectDir);
        var project = new ProjectModule(new NullLogger(), Path.Combine(projectDir, "t.vjs0le.json"));
        project.Initialize();
        var module = new ShaderModule(project, new NullLogger(), directoryOverride: lib);
        module.Initialize();
        return module;
    }

    private const string FsSource = "uniform float u_alpha;\nvoid main() { gl_FragColor = vec4(1.0, 0.0, 0.0, u_alpha); }\n";

    // ISF com input de imagem: ParseError por design (só escalar é suportado).
    private const string BadIsf = @"/*
{
""DESCRIPTION"": ""bad"",
""CATEGORY"": ""Generators"",
""INPUTS"": [ { ""NAME"": ""tex"", ""TYPE"": ""image"" } ]
}
*/
void main() {}
";

    [Fact]
    public void Cycle_RunsFullRound_IncludingOff_AndSkipsParseErrors()
    {
        var shader = Create(("a.fs", FsSource), ("b.fs", FsSource), ("bad.isf", BadIsf));
        Assert.Equal(3, shader.Entries.Count);
        Assert.False(shader.Enabled);

        // off -> primeiro válido
        Assert.StartsWith("shader on a.fs", shader.Cycle());
        Assert.True(shader.Enabled);
        Assert.Equal("a.fs", shader.ActiveFile);

        // a.fs -> b.fs (bad.isf ainda não é o próximo, mas será pulado adiante)
        Assert.Equal("shader b.fs", shader.Cycle());
        Assert.Equal("b.fs", shader.ActiveFile);

        // b.fs -> fim da lista (bad.isf tem ParseError) -> off
        Assert.Equal("shader off", shader.Cycle());
        Assert.False(shader.Enabled);
        Assert.Equal("b.fs", shader.ActiveFile); // ativo preservado p/ retomar contexto

        // off -> RECOMEÇA do primeiro válido (a.fs), não do Settings.File
        // persistido (b.fs) — regressão do ciclo preso no último item.
        Assert.StartsWith("shader on a.fs", shader.Cycle());
        Assert.Equal("a.fs", shader.ActiveFile);

        // E nunca ativa a entrada inválida em nenhuma posição do ciclo.
        var bad = Assert.Single(shader.Entries, e => e.FileName == "bad.isf");
        Assert.NotNull(bad.ParseError);
        Assert.NotEqual("bad.isf", shader.ActiveFile);
    }

    [Fact]
    public void Cycle_FromMiddle_ContinuesForward_WithoutRestart()
    {
        var shader = Create(("a.fs", FsSource), ("b.fs", FsSource), ("c.fs", FsSource));

        shader.SelectByFile("b.fs");
        Assert.Equal("shader c.fs", shader.Cycle());
        Assert.Equal("shader off", shader.Cycle());
        Assert.StartsWith("shader on a.fs", shader.Cycle());
    }

    [Fact]
    public void Cycle_Backward_RunsReverseRound()
    {
        // Fase 24.3 — gesto punho ESQ: direction < 0 percorre ao contrário.
        var shader = Create(("a.fs", FsSource), ("b.fs", FsSource), ("c.fs", FsSource));

        // off -> backward ativa o ÚLTIMO válido (c.fs), não o primeiro.
        Assert.StartsWith("shader on c.fs", shader.Cycle(-1));
        Assert.Equal("c.fs", shader.ActiveFile);

        Assert.Equal("shader b.fs", shader.Cycle(-1));
        Assert.Equal("shader a.fs", shader.Cycle(-1));
        Assert.Equal("shader off", shader.Cycle(-1));
        Assert.False(shader.Enabled);

        // off -> backward recomeça do último válido de novo.
        Assert.StartsWith("shader on c.fs", shader.Cycle(-1));
    }
}
