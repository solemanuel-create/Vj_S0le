using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using Vj_S0le_0.Lighting;
using Vj_S0le_0.Project;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Regressoes da extracao de PatchGenerator e LightingInteropController da
/// janela de configuracao de iluminacao (2027-01-01). Testam a geracao de
/// patches e o ciclo exportar/importar sem abrir janela WPF.
/// </summary>
public class LightingRefactorTests
{
    private static LightingSettings OneRgb7()
    {
        var s = new LightingSettings();
        s.Fixtures.Add(new LightingFixture
        {
            Name = "Par LED 1", Type = "par_rgb", Mode = "RGB7", Universe = 0,
            StartChannel = 17, Channels = 7, Enabled = true,
            ChannelMap = PatchGenerator.ProfileChannelSpecs("RGB7", 7)
        });
        return s;
    }

    [Fact]
    public void ApplyAudioPatches_PlacesPatchesAtFixtureChannels_AndIgnoresDisabled()
    {
        var s = OneRgb7();
        s.Fixtures.Add(new LightingFixture
        {
            Name = "Off", Type = "par_rgb", Mode = "RGB7", Universe = 0,
            StartChannel = 100, Channels = 7, Enabled = false
        });

        var count = PatchGenerator.ApplyAudioPatches(s);

        Assert.Equal(1, count);
        Assert.NotEmpty(s.Patches);
        Assert.All(s.Patches, p => Assert.InRange(p.Channel, 17, 23));
        Assert.Contains(s.Patches, p => p.Channel == 17 && p.Label.Contains("Par LED 1 CH1"));
        Assert.DoesNotContain(s.Patches, p => p.Channel >= 100);
    }

    [Fact]
    public void ApplyAudioPatches_IsIdempotent_ReplacesExistingPatch()
    {
        var s = OneRgb7();
        PatchGenerator.ApplyAudioPatches(s);
        var first = s.Patches.Count;
        PatchGenerator.ApplyAudioPatches(s);
        Assert.Equal(first, s.Patches.Count);
        var ch17 = s.Patches.Single(p => p.Universe == 0 && p.Channel == 17);
        Assert.True(ch17.Enabled);
    }

    [Fact]
    public void GenerateDimmerPatches_SetsAudioLevelOnStartChannel()
    {
        var s = OneRgb7();
        var count = PatchGenerator.GenerateDimmerPatches(s);
        Assert.Equal(1, count);
        var p = Assert.Single(s.Patches);
        Assert.Equal(17, p.Channel);
        Assert.Equal("audio.level", p.Source);
        Assert.Equal(0, p.OutMin);
        Assert.Equal(255, p.OutMax);
        Assert.Contains("Dim", p.Label);
    }

    [Fact]
    public void GenerateDimmerAndConst_ReturnZero_WithoutEnabledFixtures()
    {
        var s = new LightingSettings();
        Assert.Equal(0, PatchGenerator.GenerateDimmerPatches(s));
        Assert.Equal(0, PatchGenerator.GenerateConstPatches(s));
        Assert.Empty(s.Patches);
    }

    [Fact]
    public void GenerateConstPatches_UsesConstSource_AndReplacesPrevious()
    {
        var s = OneRgb7();
        PatchGenerator.GenerateDimmerPatches(s);
        var count = PatchGenerator.GenerateConstPatches(s);
        Assert.Equal(1, count);
        Assert.NotEmpty(s.Patches);
        Assert.All(s.Patches, p =>
        {
            Assert.Equal("const", p.Source);
            Assert.Equal(1.0, p.Value);
        });
        // Dimmer no CH17 foi substituido pelo const do mesmo canal.
        Assert.Single(s.Patches, p => p.Channel == 17);
    }

    [Fact]
    public void AddOrReplacePatch_UpdatesFieldsInPlace()
    {
        var patches = new List<LightingPatch>();
        PatchGenerator.AddOrReplacePatch(patches, 1, 10, "audio.level", 0, 1, 0, 255, "old");
        PatchGenerator.AddOrReplacePatch(patches, 1, 10, "const", 0, 1, 128, 128, "new");
        var p = Assert.Single(patches);
        Assert.Equal(128, p.OutMax);
        Assert.Equal("new", p.Label);
        Assert.Equal(1.0, p.Value);
    }

    private static string TempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "vjtest", "lighting_refactor_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    [Fact]
    public void InteropController_ExportQxf_WritesFile_AndBadPathReturnsMessage()
    {
        var dir = TempDir();
        try
        {
            var s = OneRgb7();
            var dirty = 0;
            var c = new LightingInteropController(() => s, () => dirty++);
            var fx = s.Fixtures[0];
            var file = Path.Combine(dir, "fx.qxf");
            var msg = c.ExportQxf(fx, file);
            Assert.StartsWith(".qxf gravado:", msg);
            Assert.True(File.Exists(file));
            var xml = File.ReadAllText(file);
            Assert.Contains(QlcInterop.ModelFor(fx.Mode, fx.Channels), xml);

            var bad = Path.Combine(dir, "no-such-dir", "fx.qxf");
            var err = c.ExportQxf(fx, bad);
            Assert.StartsWith("Falha ao gravar .qxf:", err);
            Assert.Equal(0, dirty);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void InteropController_CsvRoundtrip_ImportsAndMarksDirty()
    {
        var dir = TempDir();
        try
        {
            var src = OneRgb7();
            var csv = Path.Combine(dir, "fx.csv");
            var c1 = new LightingInteropController(() => src, () => { });
            Assert.StartsWith("CSV gravado:", c1.ExportMaCsv(csv));

            var dst = new LightingSettings();
            var dirty = 0;
            var c2 = new LightingInteropController(() => dst, () => dirty++);
            var msg = c2.ImportMaCsv(csv, out var count);
            Assert.Equal(1, count);
            Assert.Equal(1, dirty);
            Assert.Contains("importados", msg);
            Assert.Single(dst.Fixtures);
            Assert.Equal(src.Fixtures[0].StartChannel, dst.Fixtures[0].StartChannel);
            Assert.Equal(src.Fixtures[0].Channels, dst.Fixtures[0].Channels);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void InteropController_QxwRoundtrip_ImportsAndMarksDirty()
    {
        var dir = TempDir();
        try
        {
            var src = OneRgb7();
            var qxw = Path.Combine(dir, "show.qxw");
            var c1 = new LightingInteropController(() => src, () => { });
            Assert.StartsWith(".qxw gravado com 1 aparelho", c1.ExportQxw(qxw));

            var dst = new LightingSettings();
            var dirty = 0;
            var c2 = new LightingInteropController(() => dst, () => dirty++);
            var msg = c2.ImportQxw(qxw, out var count);
            Assert.Equal(1, count);
            Assert.Equal(1, dirty);
            Assert.Contains("importados do QLC+", msg);
            Assert.Single(dst.Fixtures);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void InteropController_MissingFile_ReturnsMessageInsteadOfThrowing()
    {
        var s = new LightingSettings();
        var c = new LightingInteropController(() => s, () => { });
        var missing = Path.Combine(Path.GetTempPath(), "vjtest", "nao_existe_" + Guid.NewGuid().ToString("N") + ".qxw");
        Assert.StartsWith("Falha ao ler .qxw:", c.ImportQxw(missing, out var n1));
        Assert.Equal(0, n1);
        Assert.StartsWith("Falha ao ler CSV:", c.ImportMaCsv(missing, out var n2));
        Assert.Equal(0, n2);
    }
}
