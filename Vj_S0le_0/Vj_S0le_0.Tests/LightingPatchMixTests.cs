using System;
using System.IO;
using Vj_S0le_0.Core;
using Vj_S0le_0.Lighting;
using Vj_S0le_0.Project;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Regressao da mistura aditiva por canal DMX (combine="add"): varios patches
/// podem somar contribuicoes no mesmo canal — ex. ParLEDs reativos onde
/// low/mid/high alimentam R/G/B simultaneamente (vermelho + violeta +
/// branco/amarelo). Sem "add", o ultimo patch vencia e a mistura era
/// impossivel. O ponto critico: a soma e' recomputada do zero a cada
/// Update — nunca pode acumular entre frames.
/// </summary>
public class LightingPatchMixTests
{
    private static LightingModule NewModule(Action<LightingSettings> cfg)
    {
        var path = Path.Combine(Path.GetTempPath(), "vj-mix-" + Guid.NewGuid().ToString("N"), "t.vjs0le.json");
        var project = new ProjectModule(new NullLogger(), path);
        project.Current.Lighting.Enabled = true;
        cfg(project.Current.Lighting);
        return new LightingModule(project, new NullLogger());
    }

    private static LightingPatch Const(int channel, double value, double outMax,
        string combine = "replace") => new()
        {
            Enabled = true,
            Universe = 0,
            Channel = channel,
            Source = "const",
            InMin = 0,
            InMax = 1,
            OutMin = 0,
            OutMax = outMax,
            Value = value,
            Combine = combine,
            Label = $"ch{channel}"
        };

    [Fact]
    public void Add_Sums_Contributions_On_Same_Channel()
    {
        var lighting = NewModule(s =>
        {
            s.Patches.Add(Const(10, 1.0, 100, "add"));
            s.Patches.Add(Const(10, 1.0, 100, "add"));
        });
        lighting.Update(0.016);
        Assert.Equal(200, lighting.GetChannel(0, 10));
    }

    [Fact]
    public void Add_Does_Not_Accumulate_Across_Frames()
    {
        var lighting = NewModule(s =>
        {
            s.Patches.Add(Const(10, 1.0, 100, "add"));
            s.Patches.Add(Const(10, 1.0, 100, "add"));
        });
        lighting.Update(0.016);
        lighting.Update(0.016);
        lighting.Update(0.016);
        // Se acumulasse, satura em 255; o correto e' recomputar = 200 sempre.
        Assert.Equal(200, lighting.GetChannel(0, 10));
    }

    [Fact]
    public void Add_Sums_On_Top_Of_Replace_Base()
    {
        var lighting = NewModule(s =>
        {
            s.Patches.Add(Const(10, 1.0, 100));               // replace: base 100
            s.Patches.Add(Const(10, 1.0, 100, "add"));       // +100 = 200
            s.Patches.Add(Const(10, 1.0, 100, "add"));       // +100 -> clamp 255
        });
        lighting.Update(0.016);
        Assert.Equal(255, lighting.GetChannel(0, 10));
    }

    [Fact]
    public void Replace_Still_Last_Wins_On_Same_Channel()
    {
        var lighting = NewModule(s =>
        {
            s.Patches.Add(Const(10, 0.2, 255));  // -> 51
            s.Patches.Add(Const(10, 0.8, 255));  // -> 204 (ultimo vence)
        });
        lighting.Update(0.016);
        Assert.Equal(204, lighting.GetChannel(0, 10));
    }

    [Fact]
    public void Add_Is_Case_Insensitive_And_Invalid_Falls_Back_To_Replace()
    {
        var lighting = NewModule(s =>
        {
            s.Patches.Add(Const(10, 1.0, 100, "ADD"));   // case-insensitive
            s.Patches.Add(Const(10, 1.0, 50, "bogus")); // invalido = replace, vence
        });
        lighting.Update(0.016);
        // "ADD" e' aditivo (case-insensitive); "bogus" cai na fase replace.
        // Fases: replace escreve 50, add soma +100 por cima = 150.
        Assert.Equal(150, lighting.GetChannel(0, 10));
    }
}
