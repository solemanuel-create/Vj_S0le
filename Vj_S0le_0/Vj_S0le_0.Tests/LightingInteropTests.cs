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
    [Theory]
    [InlineData("sl3000", false)]
    [InlineData("serial", false)]
    [InlineData("enttec_pro", true)]
    [InlineData("lumikit_pro2_rdm", true)]
    public void SerialProtocolSelectsTheCorrectFraming(string protocol, bool expectedProFraming)
    {
        Assert.Equal(expectedProFraming, DmxProtocol.UsesEnttecProFraming(protocol));
    }

    [Fact]
    public void RawSerialDmxContainsStartCodeAndAllSlotsWithoutEnttecWrapper()
    {
        var frame = DmxProtocol.BuildRawDmxFrame(Ramp512());

        Assert.Equal(513, frame.Length);
        Assert.Equal(0x00, frame[0]);
        Assert.Equal(0, frame[1]);
        Assert.Equal(255, frame[^1]);
    }

    private static byte[] Ramp512()
    {
        var dmx = new byte[DmxProtocol.UniverseSize];
        for (var i = 0; i < dmx.Length; i++) dmx[i] = (byte)i;
        return dmx;
    }

    // ---------- receptor DMX ----------

    [Fact]
    public void Receiver_ReceivesArtNetOverRealSocket()
    {
        // Loopback real: socket + thread + filtro de universo.
        // Universo 2 (0-based) - o app trabalha com 0..MaxAppUniverses-1.
        const int port = 16455; // fora da faixa de uso (6454/5568)
        using var input = new DmxInput();
        input.Apply(new Project.DmxInputSettings
        {
            Enabled = true,
            Protocol = "artnet",
            ArtNetPort = port,
            SacnPort = 15669,
            Universe = 2
        });

        Assert.True(input.IsListening);
        Assert.True(string.IsNullOrWhiteSpace(input.LastError), input.LastError);

        var dmx = new byte[DmxProtocol.UniverseSize];
        dmx[0] = 200;
        dmx[16] = 42;
        var packet = DmxProtocol.BuildArtNetPacket(dmx, portAddress: 2);

        using var udp = new System.Net.Sockets.UdpClient();
        udp.Send(packet, packet.Length, new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, port));

        var deadline = DateTime.UtcNow.AddSeconds(3);
        while (DateTime.UtcNow < deadline && input.PacketCount == 0)
        {
            System.Threading.Thread.Sleep(20);
        }

        Assert.True(input.PacketCount > 0, "nenhum pacote recebido: " + input.LastError);
        Assert.Equal(2, input.LastUniverse);
        Assert.Equal(200, input.GetChannel(2, 1));
        Assert.Equal(42, input.GetChannel(2, 17));
        Assert.Equal(0, input.GetChannel(0, 1)); // nao vaza para outro universo
    }

    [Fact]
    public void Receiver_FiltersUniverseNotWanted()
    {
        const int port = 16456;
        using var input = new DmxInput();
        input.Apply(new Project.DmxInputSettings
        {
            Enabled = true,
            Protocol = "artnet",
            ArtNetPort = port,
            SacnPort = 15670,
            Universe = 2
        });

        var dmx = new byte[DmxProtocol.UniverseSize];
        dmx[0] = 255;
        var packet = DmxProtocol.BuildArtNetPacket(dmx, portAddress: 1); // universo nao pedido

        using var udp = new System.Net.Sockets.UdpClient();
        udp.Send(packet, packet.Length, new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, port));

        System.Threading.Thread.Sleep(300);

        Assert.Equal(0, input.PacketCount);
        Assert.False(input.UniverseHasData(1));
    }

    [Fact]
    public void Receiver_CountsUniverseOutOfAppRange()
    {
        // A mesa manda universo 9, que nao cabe em 0..MaxAppUniverses-1:
        // o pacote e' descartado mas CONTADO (nao some em silencio).
        const int port = 16457;
        using var input = new DmxInput();
        input.Apply(new Project.DmxInputSettings
        {
            Enabled = true,
            Protocol = "artnet",
            ArtNetPort = port,
            SacnPort = 15671,
            Universe = -1
        });

        var dmx = new byte[DmxProtocol.UniverseSize];
        dmx[0] = 255;
        var packet = DmxProtocol.BuildArtNetPacket(dmx, portAddress: 9);

        using var udp = new System.Net.Sockets.UdpClient();
        udp.Send(packet, packet.Length, new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, port));

        var deadline = DateTime.UtcNow.AddSeconds(3);
        while (DateTime.UtcNow < deadline && input.DroppedOutOfRange == 0)
        {
            System.Threading.Thread.Sleep(20);
        }

        Assert.Equal(1, input.DroppedOutOfRange);
        Assert.Equal(0, input.PacketCount);
    }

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
        Assert.Contains("Plugin=\"ArtNet\"", xml, StringComparison.Ordinal);
    }

    [Fact]
    public void Workspace_FollowsQlcRealFormat()
    {
        // Formato conferido contra o QLC+ 4.10.5b (C:\\QLC+\\000-000.qxw) e
        // contra o codigo-fonte (engine/src/doc.cpp, universe.cpp):
        // - <Fixture> e' filho direto de <Engine> (fora do Engine, o QLC+ ignora)
        // - o patch de saida usa Line= (nao Name=/Value=)
        // - os parametros do Art-Net vao em <PluginParameters>
        var fixtures = new System.Collections.Generic.List<Project.LightingFixture>
        {
            new() { Name = "Par LED 1", Mode = "RGB7", Channels = 7, Universe = 0, StartChannel = 1 }
        };
        var outputs = new System.Collections.Generic.List<Project.LightingOutput>
        {
            new() { Protocol = "artnet", Target = "192.168.0.30", SourceUniverse = 0, Address = 0 }
        };

        var xml = QlcInterop.BuildWorkspace(fixtures, outputs);
        var doc = System.Xml.Linq.XDocument.Parse(xml);
        var ns = System.Xml.Linq.XName.Get("Workspace", QlcInterop.WorkspaceNs);

        var engine = doc.Root!.Element(System.Xml.Linq.XName.Get("Engine", QlcInterop.WorkspaceNs));
        Assert.NotNull(engine);

        // <Fixture> dentro do <Engine>, como o QLC+ escreve.
        var fixture = engine!.Element(System.Xml.Linq.XName.Get("Fixture", QlcInterop.WorkspaceNs));
        Assert.NotNull(fixture);
        Assert.Equal("Par LED 1", fixture!.Element(System.Xml.Linq.XName.Get("Name", QlcInterop.WorkspaceNs))?.Value);
        Assert.Equal("0", fixture.Element(System.Xml.Linq.XName.Get("Address", QlcInterop.WorkspaceNs))?.Value);

        // <InputOutputMap> tambem dentro do <Engine>.
        var map = engine.Element(System.Xml.Linq.XName.Get("InputOutputMap", QlcInterop.WorkspaceNs));
        Assert.NotNull(map);
        var universe = map!.Element(System.Xml.Linq.XName.Get("Universe", QlcInterop.WorkspaceNs));
        Assert.NotNull(universe);
        Assert.Equal("Universe 1", universe!.Attribute("Name")?.Value);
        Assert.Equal("0", universe.Attribute("ID")?.Value);

        // Patch de saida: Line= e PluginParameters com outputIP.
        var output = universe.Element(System.Xml.Linq.XName.Get("Output", QlcInterop.WorkspaceNs));
        Assert.NotNull(output);
        Assert.Equal("ArtNet", output!.Attribute("Plugin")?.Value);
        Assert.Equal("0", output.Attribute("Line")?.Value);
        Assert.Null(output.Attribute("Name"));
        Assert.Null(output.Attribute("Value"));

        var parameters = output.Element(System.Xml.Linq.XName.Get("PluginParameters", QlcInterop.WorkspaceNs));
        Assert.NotNull(parameters);
        Assert.Equal("192.168.0.30", parameters!.Attribute("outputIP")?.Value);
        Assert.Equal("0", parameters.Attribute("outputUni")?.Value);
        Assert.Equal("512", parameters.Attribute("UniverseChannels")?.Value);
    }

    [Fact]
    public void Workspace_UniverseOutputs_AreParsedBack()
    {
        var fixtures = new System.Collections.Generic.List<Project.LightingFixture>
        {
            new() { Name = "Par LED 1", Mode = "RGB7", Channels = 7, Universe = 0, StartChannel = 1 }
        };
        var outputs = new System.Collections.Generic.List<Project.LightingOutput>
        {
            new() { Protocol = "artnet", Target = "192.168.0.30", SourceUniverse = 0, Address = 0 }
        };

        var xml = QlcInterop.BuildWorkspace(fixtures, outputs);
        var parsed = QlcInterop.ParseUniverseOutputs(xml);

        Assert.Contains(parsed, p => p.Plugin == "ArtNet" && p.Target == "192.168.0.30");
        Assert.Contains(parsed, p => p.Universe == 0);
    }

    [Fact]
    public void Workspace_MapsEachEnabledOutputToItsSourceAndDestinationUniverse()
    {
        var outputs = new System.Collections.Generic.List<Project.LightingOutput>
        {
            new() { Protocol = "artnet", Target = "192.168.0.30", SourceUniverse = 1, Address = 7 },
            new() { Protocol = "sacn", Multicast = true, SourceUniverse = 2, Address = 513 },
            new() { Protocol = "artnet", Target = "192.168.0.99", SourceUniverse = 0, Address = 2, Enabled = false },
            new() { Protocol = "serial", Target = "COM3", SourceUniverse = 0, Address = 0 }
        };

        var xml = QlcInterop.BuildWorkspace(new System.Collections.Generic.List<Project.LightingFixture>(), outputs, 1);
        var doc = System.Xml.Linq.XDocument.Parse(xml);
        var ns = System.Xml.Linq.XNamespace.Get(QlcInterop.WorkspaceNs);
        var universes = doc.Descendants(ns + "Universe").ToDictionary(u => (int)u.Attribute("ID")!);

        var art = universes[1].Element(ns + "Output")!;
        Assert.Equal("ArtNet", art.Attribute("Plugin")?.Value);
        Assert.Equal("192.168.0.30", art.Element(ns + "PluginParameters")?.Attribute("outputIP")?.Value);
        Assert.Equal("7", art.Element(ns + "PluginParameters")?.Attribute("outputUni")?.Value);
        var sacn = universes[2].Element(ns + "Output")!;
        Assert.Equal("E1.31", sacn.Attribute("Plugin")?.Value);
        Assert.Equal("239.255.2.1", sacn.Element(ns + "PluginParameters")?.Attribute("outputIP")?.Value);
        Assert.Equal("513", sacn.Element(ns + "PluginParameters")?.Attribute("outputUni")?.Value);
        Assert.Empty(universes[0].Elements(ns + "Output"));
    }

    [Fact]
    public void Workspace_DeclaresUtf8_NotUtf16()
    {
        // Bug pego ao gerar o arquivo real: o XDocument serializado por
        // StringWriter declara encoding="utf-16" e o QLC+ le o cabecalho.
        var fixtures = new System.Collections.Generic.List<Project.LightingFixture>
        {
            new() { Name = "Par LED 1", Mode = "RGB7", Channels = 7, Universe = 0, StartChannel = 1 }
        };

        var xml = QlcInterop.BuildWorkspace(fixtures, new System.Collections.Generic.List<Project.LightingOutput>());

        Assert.StartsWith("<?xml version=\"1.0\" encoding=\"utf-8\"", xml, StringComparison.Ordinal);
        Assert.DoesNotContain("utf-16", xml, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void FixtureDefinition_DeclaresUtf8_NotUtf16()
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

        Assert.StartsWith("<?xml version=\"1.0\" encoding=\"utf-8\"", xml, StringComparison.Ordinal);
        Assert.DoesNotContain("utf-16", xml, StringComparison.OrdinalIgnoreCase);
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
