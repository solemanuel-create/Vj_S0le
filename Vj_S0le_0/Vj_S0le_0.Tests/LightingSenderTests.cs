using System;
using System.IO;
using Vj_S0le_0.Core;
using Vj_S0le_0.Lighting;
using Vj_S0le_0.Project;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Regressao do conflito video x iluminacao: o envio DMX (serial/UDP) nao
/// pode rodar na thread de render. Com SL3000/Open DMX raw a 250000 8N2 cada
/// frame de 513 bytes bloqueia ~20 ms — na thread de engine isso derrubava
/// FPS e "estragava" os parametros dos shaders. Estes testes usam um alvo
/// serial invalido de proposito: o Update deve apenas publicar o frame para
/// a thread dedicada, sem tentar abrir a porta na thread chamadora.
/// </summary>
public class LightingSenderTests
{
    [Fact]
    public void Update_PublishesDmxFrameWithoutSerialIoOnCallerThread()
    {
        var path = Path.Combine(Path.GetTempPath(), "vj-lighting-" + Guid.NewGuid().ToString("N"), "t.vjs0le.json");
        var project = new ProjectModule(new NullLogger(), path);
        project.Current.Lighting.Enabled = true;
        project.Current.Lighting.Outputs.Add(new LightingOutput
        {
            Protocol = "serial",
            Target = "COM999", // inexistente: I/O real falharia se fosse sincrono
            Enabled = true,
            Fps = 40
        });

        var lighting = new LightingModule(project, new NullLogger());
        lighting.Update(0.016);

        Assert.Equal(ModuleHealth.Healthy, lighting.Health);
        Assert.Null(lighting.LastError);
        Assert.Equal(0, lighting.FramesSent);
    }

    [Fact]
    public void Update_DoesNotPublishWhenLightingDisabled()
    {
        var path = Path.Combine(Path.GetTempPath(), "vj-lighting-" + Guid.NewGuid().ToString("N"), "t.vjs0le.json");
        var project = new ProjectModule(new NullLogger(), path);
        project.Current.Lighting.Enabled = false;
        project.Current.Lighting.Outputs.Add(new LightingOutput
        {
            Protocol = "serial",
            Target = "COM999",
            Enabled = true
        });

        var lighting = new LightingModule(project, new NullLogger());
        lighting.Update(0.016);

        Assert.Equal(ModuleHealth.Healthy, lighting.Health);
        Assert.Equal(0, lighting.FramesSent);
    }
}
