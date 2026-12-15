using System;
using Vj_S0le_0.Lighting;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Interoperabilidade de iluminacao: receptor de DMX externo (Art-Net /
/// sACN) para o link de controle com QLC+/GrandMA/Lumikit SHOW, e os
/// formatos de dialogo (QLC+ .qxf/.qxw, grandMA CSV).
///
/// Referencias: art-net.org.uk (OpDmx), ANSI E1.31-2018 (framing layer),
/// docs.qlcplus.org/v5 (Fixture Definition + Workspace),
/// help.malighting.com/grandMA2 (fixture sheet).
/// </summary>
public class LightingInteropTests
{
    private static byte[] Ramp512()
    {
        var dmx = new byte[DmxProtocol.UniverseSize];
        for (var i = 0; i < dmx.Length; i++) dmx[i] = (byte)i;
        return dmx;
    }

    // ---------- receptor DMX ----------

    [Fact]
    public void ArtNetPacket_IsParsed_ByTheReceiver()
    {
        var dmx = Ramp512();
        var packet = DmxProtocol.BuildArtNetPacket(dmx, portAddress: 3);

        Assert.True(DmxInput.TryParseArtNet(packet, out var universe, out var data));
        Assert.Equal(3, universe);
        Assert.Equal(DmxProtocol.UniverseSize, data.Length);
        Assert.Equal(0, data[0]);
        Assert.Equal(255, data[255]);
    }

    [Fact]
    public void SacnPacket_IsParsed_ByTheReceiver()
    {
        var dmx = Ramp512();
        var cid = new byte[16];
        var packet = DmxProtocol.BuildSacnPacket(dmx, universe: 2, cid,
            DmxProtocol.SacnSourceName("Vj_S0le_0"), 0);

        Assert.True(DmxInput.TryParseSacn(packet, out var universe, out var data));
        Assert.Equal(2, universe);
        Assert.Equal(DmxProtocol.UniverseSize, data.Length);
        Assert.Equal(17, data[17]);
    }

    [Fact]
    public void Receiver_RejectsForeignPackets()
    {
        Assert.False(DmxInput.TryParseArtNet(new byte[64], out _, out _));
        Assert.False(DmxInput.TryParseSacn(new byte[64], out _, out _));

        // Pacote Art-Net com opcode errado (0x2100 = PollReply).
        var wrong = DmxProtocol.BuildArtNetPacket(Ramp512(), 1);
        wrong[8] = 0x00; wrong[9] = 0x21;
        Assert.False(DmxInput.TryParseArtNet(wrong, out _, out _));
    }

    [Fact]
    public void Receiver_IsNeutralWhenDisabled()
    {
        using var input = new DmxInput();
        input.Apply(new Project.DmxInputSettings { Enabled = false });

        Assert.Equal(0, input.GetChannel(0, 1));
        Assert.False(input.IsListening);
        Assert.False(input.UniverseHasData(0));
    }

    // ---------- QLC+ .qxf ----------

    [Fact]
    public void FixtureDefinition_HasManufacturerModelChannelsAndMode()
    {
        var fx = new Project.LightingFixture
        {
            Name = "Par LED 1",
            Mode = "RGB7",
            Channels = 7,
            StartChannel = 1,
            Universe = 0
        };

        var xml = QlcInterop.BuildFixtureDefinition(fx);

        Assert.Contains("<Manufacturer>Vj_S0le_0</Manufacturer>", xml, StringComparison.Ordinal);
        Assert.Contains("<Model>Par LED RGB7</Model>", xml, StringComparison.Ordinal);
        Assert.Contains("<Mode Name=\"RGB7\">", xml, StringComparison.Ordinal);
        // 7 canais no perfil + 7 no modo.
        Assert.Equal(14, CountOccurrences(xml, "<Channel "));
        Assert.Contains("<Channel Number=\"0\">Dim</Channel>", xml, StringComparison.Ordinal);
        Assert.Contains("<Channel Number=\"6\">Speed</Channel>", xml, StringComparison.Ordinal);
    }

    [Fact]
    public void FixtureDefinition_CustomMode_FollowsOperatorMap()
    {
        var fx = new Project.LightingFixture
        {
            Name = "Par RGBW",
            Mode = "Custom",
            Channels = 4,
            ChannelMap = new System.Collections.Generic.List<Project.LightingChannelSpec>
            {
                new() { Channel = 1, Function = "R" },
                new() { Channel = 2, Function = "G" },
                new() { Channel = 3, Function = "B" },
                new() { Channel = 4, Function = "Dim" }
            }
        };

        var xml = QlcInterop.BuildFixtureDefinition(fx);

        Assert.Contains("<Channel Number=\"0\">R</Channel>", xml, StringComparison.Ordinal);
        Assert.Contains("<Channel Number=\"3\">Dim</Channel>", xml, StringComparison.Ordinal);
    }

    // ---------- QLC+ .qxw ----------

    [Fact]
    public void Workspace_WritesFixturesWithZeroBasedAddress()
    {
        var fixtures = new System.Collections.Generic.List<Project.LightingFixture>
        {
            new() { Name = "Par LED 1", Mode = "RGB7", Channels = 7, Universe = 0, StartChannel = 1 },
            new() { Name = "Par LED 2", Mode = "RGB7", Channels = 7, Universe = 0, StartChannel = 17 }
        };
        var outputs = new System.Collections.Generic.List<Project.LightingOutput>
        {
            new() { Protocol = "artnet", Target = "192.168.0.30", SourceUniverse = 0, Address = 0 }
        };

        var xml = QlcInterop.BuildWorkspace(fixtures, outputs);

        // QLC+ grava o endereco com base 0 (endereco 17 na tela = 16 no arquivo).
        Assert.Contains("<Address>0</Address>", xml, StringComparison.Ordinal);
        Assert.Contains("<Address>16</Address>", xml, StringComparison.Ordinal);
        Assert.Contains("<Universe>0</Universe>", xml, StringComparison.Ordinal);
        Assert.Contains("Plugin=\"Art-Net\"", xml, StringComparison.Ordinal);
        Assert.Contains("Plugin=\"E1.31\"", xml, StringComparison.Ordinal);
    }

    [Fact]
    public void Workspace_RoundTrip_BringsPatchBackToVj()
    {
        var fixtures = new System.Collections.Generic.List<Project.LightingFixture>
        {
            new() { Name = "Par LED 1", Mode = "RGB7", Channels = 7, Universe = 1, StartChannel = 33 }
        };
        var xml = QlcInterop.BuildWorkspace(fixtures, new System.Collections.Generic.List<Project.LightingOutput>());

        var parsed = QlcInterop.ParseWorkspace(xml);
        Assert.Single(parsed);
        Assert.Equal("Par LED 1", parsed[0].Name);
        Assert.Equal(1, parsed[0].Universe);
        Assert.Equal(32, parsed[0].Address);
        Assert.Equal(7, parsed[0].Channels);

        var back = QlcInterop.ToLightingFixtures(parsed);
        Assert.Single(back);
        Assert.Equal(1, back[0].Universe);
        Assert.Equal(33, back[0].StartChannel); // volta a base 1 do Vj
        Assert.Equal(7, back[0].Channels);
    }

    [Fact]
    public void Workspace_IgnoresGarbage()
    {
        Assert.Empty(QlcInterop.ParseWorkspace("<nao-e-xml"));
        Assert.Empty(QlcInterop.ParseWorkspace(""));
    }

    // ---------- grandMA CSV ----------

    [Fact]
    public void GrandMaCsv_UsesOneBasedUniverseAndAddress()
    {
        var fixtures = new System.Collections.Generic.List<Project.LightingFixture>
        {
            new() { Name = "Par LED 1", Mode = "RGB7", Channels = 7, Universe = 0, StartChannel = 1 },
            new() { Name = "Par LED 2", Mode = "RGB7", Channels = 7, Universe = 0, StartChannel = 17 }
        };

        var csv = GrandMaInterop.BuildFixtureCsv(fixtures);

        Assert.Contains("DMX Universe", csv, StringComparison.Ordinal);
        Assert.Contains("Par LED 1,", csv, StringComparison.Ordinal);
        Assert.Contains(",1,1,7", csv, StringComparison.Ordinal);  // uni 1, addr 1, 7ch
        Assert.Contains(",1,17,7", csv, StringComparison.Ordinal); // uni 1, addr 17
    }

    [Fact]
    public void GrandMaCsv_RoundTrip_KeepsAddresses()
    {
        var fixtures = new System.Collections.Generic.List<Project.LightingFixture>
        {
            new() { Name = "Par LED 3", Mode = "RGB", Channels = 3, Universe = 1, StartChannel = 49 }
        };
        var csv = GrandMaInterop.BuildFixtureCsv(fixtures);

        var back = GrandMaInterop.ParseFixtureCsv(csv);
        Assert.Single(back);
        Assert.Equal("Par LED 3", back[0].Name);
        Assert.Equal(1, back[0].Universe);      // base 1 -> base 0
        Assert.Equal(49, back[0].StartChannel);  // base 1 -> base 1
    }

    [Fact]
    public void GrandMaCsv_AcceptsHeaderlessRows()
    {
        var csv = "1,Par LED 1,Generic RGB,1,17,7\n2,Par LED 2,Generic RGB,1,33,7\n";

        var back = GrandMaInterop.ParseFixtureCsv(csv);

        Assert.Equal(2, back.Count);
        Assert.Equal(17, back[0].StartChannel);
        Assert.Equal(33, back[1].StartChannel);
    }

    private static int CountOccurrences(string haystack, string needle)
    {
        var count = 0; var idx = 0;
        while ((idx = haystack.IndexOf(needle, idx, StringComparison.Ordinal)) >= 0)
        {
            count++; idx += needle.Length;
        }
        return count;
    }
}
