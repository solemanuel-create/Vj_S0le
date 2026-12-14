using System;
using System.IO;
using Vj_S0le_0.Core;
using Vj_S0le_0.Lighting;
using Vj_S0le_0.Project;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Regressao do "distorcer" dos ParLEDs: o audio chega cru (smoothing baixo)
/// e os LEDs tremiam. A saida DMX agora tem fade attack/release por canal
/// (lighting.smoothing) — so na iluminacao, sem tocar as fontes de audio
/// que alimentam os shaders (isolamento video x luz). Tambem cobre o
/// residuo da sonda de endereco: canais do bloco nao podem ficar travados
/// depois que a sonda expira.
/// </summary>
public class LightingSmoothingTests
{
    private static LightingModule NewModule(Action<LightingSettings> cfg)
    {
        var path = Path.Combine(Path.GetTempPath(), "vj-smooth-" + Guid.NewGuid().ToString("N"), "t.vjs0le.json");
        var project = new ProjectModule(new NullLogger(), path);
        project.Current.Lighting.Enabled = true;
        cfg(project.Current.Lighting);
        return new LightingModule(project, new NullLogger());
    }

    [Fact]
    public void Smoothing_Ramps_Output_Instead_Of_Jumping()
    {
        var lighting = NewModule(s =>
        {
            s.Smoothing = 0.9;
            s.Patches.Add(new LightingPatch
            {
                Enabled = true, Universe = 0, Channel = 10, Source = "const",
                InMin = 0, InMax = 1, OutMin = 0, OutMax = 200,
                Value = 1, Combine = "replace", Label = "ch10"
            });
        });

        lighting.Update(0.016); // primeiro frame: snap (sem fade de entrada)
        Assert.Equal(200, lighting.GetOutputChannel(0, 10));

        // Zera o alvo via canal manual — a saida nao pode pular para 0.
        lighting.SetChannel(0, 10, 0);
        // Remove o patch para o alvo ficar 0 de verdade.
        var patches = lighting.Settings.Patches;
        patches.Clear();

        lighting.Update(0.016);
        var first = lighting.GetOutputChannel(0, 10);
        Assert.True(first > 0 && first < 200,
            $"release deveria iniciar o fade, veio {first}");

        // Avanca varios frames: deve convergir para 0 sem oscilar.
        var prev = first;
        for (var i = 0; i < 1500; i++)
        {
            lighting.Update(0.016);
            var cur = lighting.GetOutputChannel(0, 10);
            Assert.True(cur <= prev + 1, $"release oscilou: {prev} -> {cur}");
            prev = cur;
        }
        Assert.Equal(0, lighting.GetOutputChannel(0, 10));
    }

    [Fact]
    public void Smoothing_Zero_Is_Instant()
    {
        var lighting = NewModule(s =>
        {
            s.Smoothing = 0.0;
            s.Patches.Add(new LightingPatch
            {
                Enabled = true, Universe = 0, Channel = 10, Source = "const",
                InMin = 0, InMax = 1, OutMin = 0, OutMax = 200,
                Value = 1, Combine = "replace", Label = "ch10"
            });
        });
        lighting.Update(0.016);
        lighting.Settings.Patches.Clear();
        lighting.SetChannel(0, 10, 0);
        lighting.Update(0.016);
        Assert.Equal(0, lighting.GetOutputChannel(0, 10));
    }

    [Fact]
    public void Probe_Does_Not_Leave_Channel_Residue()
    {
        var lighting = NewModule(_ => { });
        lighting.StartProbe(0, 100, 7, 5.0);
        lighting.Update(0.016);
        Assert.Equal(255, lighting.GetChannel(0, 100)); // i<4 aceso
        lighting.StopProbe();
        lighting.Update(0.016);
        // Canal 103 (i=3) nao tem patch: o ALVO deve voltar a 0 na hora —
        // sem o footprint fix ficava travado em 255 para sempre.
        Assert.Equal(0, lighting.GetChannel(0, 103));
        // A saida suavizada decai pelo release (nao pula — e' o fade).
        for (var i = 0; i < 800; i++) lighting.Update(0.016);
        Assert.Equal(0, lighting.GetOutputChannel(0, 103));
    }
}
