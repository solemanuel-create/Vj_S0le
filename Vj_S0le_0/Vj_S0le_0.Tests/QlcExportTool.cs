using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Vj_S0le_0.Lighting;
using Vj_S0le_0.Project;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Gera um .qxw/.qxf real (com os 5 ParLEDs do caso de uso) em disco para
/// inspecao manual no QLC+ instalado.
/// </summary>
public class QlcExportTool
{
    [Fact]
    public void Export_ForManualInspection()
    {
        var dir = Environment.GetEnvironmentVariable("VJ_QLC_EXPORT_DIR");
        if (string.IsNullOrWhiteSpace(dir)) return; // so roda quando pedido
        Export(dir);
    }

    private static void Export(string dir)
    {
        Directory.CreateDirectory(dir);
        var fixtures = new List<LightingFixture>
        {
            new() { Name = "Par LED 1", Mode = "RGB7", Channels = 7, Universe = 0, StartChannel = 1 },
            new() { Name = "Par LED 2", Mode = "RGB7", Channels = 7, Universe = 0, StartChannel = 17 },
            new() { Name = "Par LED 3", Mode = "RGB7", Channels = 7, Universe = 0, StartChannel = 33 },
            new() { Name = "Par LED 4", Mode = "Custom", Channels = 4, Universe = 0, StartChannel = 49 },
            new() { Name = "Par LED 5", Mode = "RGB7", Channels = 7, Universe = 0, StartChannel = 65 }
        };
        var outputs = new List<LightingOutput>
        {
            new() { Protocol = "artnet", Target = "192.168.0.30", SourceUniverse = 0, Address = 0, Enabled = true }
        };

        var qxw = QlcInterop.BuildWorkspace(fixtures, outputs);
        File.WriteAllText(Path.Combine(dir, "VjS0le0-show.qxw"), qxw, new UTF8Encoding(false));

        var qxf = QlcInterop.BuildFixtureDefinition(fixtures[0]);
        File.WriteAllText(Path.Combine(dir, "VjS0le0-ParLedRGB7.qxf"), qxf, new UTF8Encoding(false));

        Console.WriteLine(qxw);
    }
}
