using System;
using System.Buffers.Binary;
using Vj_S0le_0.Lighting;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Fase 16 — protocolos DMX sobre IP: layout exato dos pacotes
/// (Art-Net OpDmx / sACN E1.31), endereçamento de universos, remap de
/// patch e packing "Multi RGB" do WLED. Sem socket — funções puras.
/// </summary>
public class LightingProtocolTests
{
    private static byte[] Ramp512()
    {
        var dmx = new byte[DmxProtocol.UniverseSize];
        for (var i = 0; i < dmx.Length; i++) dmx[i] = (byte)i;
        return dmx;
    }

    [Fact]
    public void ArtNetPacket_HasSpecHeaderAndPayload()
    {
        var dmx = Ramp512();
        var packet = DmxProtocol.BuildArtNetPacket(dmx, portAddress: 0x1234);

        Assert.Equal(18 + 512, packet.Length);
        Assert.Equal("Art-Net\0", System.Text.Encoding.ASCII.GetString(packet, 0, 8));
        Assert.Equal(0x5000, BinaryPrimitives.ReadUInt16LittleEndian(packet.AsSpan(8, 2)));
        Assert.Equal(14, BinaryPrimitives.ReadUInt16BigEndian(packet.AsSpan(10, 2)));
        Assert.Equal(0, packet[12]);           // sequence off
        Assert.Equal(0, packet[13]);           // physical
        Assert.Equal(0x1234, BinaryPrimitives.ReadUInt16LittleEndian(packet.AsSpan(14, 2)));
        Assert.Equal(512, BinaryPrimitives.ReadUInt16BigEndian(packet.AsSpan(16, 2)));
        Assert.Equal(dmx[0], packet[18]);
        Assert.Equal(dmx[511], packet[18 + 511]);
    }

    [Fact]
    public void ArtNetPortAddress_PacksNetSubNetUniverse()
    {
        // net=2, subnet=5, universe=11 → (2<<8)|(5<<4)|11 = 0x025B
        Assert.Equal(0x025B, DmxProtocol.ArtNetPortAddress(2, 5, 11));
        Assert.Equal(0, DmxProtocol.ArtNetPortAddress(0, 0, 0));
        Assert.Equal(0x7FFF, DmxProtocol.ArtNetPortAddress(127, 15, 15));
    }

    [Fact]
    public void SacnMulticastAddress_DerivesFromUniverse()
    {
        // 239.255.hi.lo onde hi/lo são os 16 bits do universo
        Assert.Equal(0xEFFF0001u, DmxProtocol.SacnMulticastAddress(1));
        Assert.Equal(0xEFFF1234u, DmxProtocol.SacnMulticastAddress(0x1234));
        Assert.Equal(0xEFFF0000u | 63999, DmxProtocol.SacnMulticastAddress(63999));
    }

    [Fact]
    public void SacnPacket_HasE131ThreeLayerLayout()
    {
        var dmx = Ramp512();
        var cid = new byte[16];
        for (var i = 0; i < 16; i++) cid[i] = (byte)(i + 1);
        var name = DmxProtocol.SacnSourceName("Vj_S0le_0");

        var packet = DmxProtocol.BuildSacnPacket(dmx, universe: 7, cid, name, sequence: 42);

        Assert.Equal(638, packet.Length);

        // Root layer
        Assert.Equal(0x0010, BinaryPrimitives.ReadUInt16BigEndian(packet.AsSpan(0, 2)));
        Assert.Equal(0x0000, BinaryPrimitives.ReadUInt16BigEndian(packet.AsSpan(2, 2)));
        Assert.Equal("ASC-E1.31", System.Text.Encoding.ASCII.GetString(packet, 4, 9));
        Assert.Equal(0x726E, BinaryPrimitives.ReadUInt16BigEndian(packet.AsSpan(16, 2))); // 0x7000|622
        Assert.Equal(4u, BinaryPrimitives.ReadUInt32BigEndian(packet.AsSpan(18, 4)));
        Assert.Equal(cid, packet.AsSpan(22, 16).ToArray());

        // Framing layer
        Assert.Equal(0x7258, BinaryPrimitives.ReadUInt16BigEndian(packet.AsSpan(38, 2))); // 0x7000|600
        Assert.Equal(2u, BinaryPrimitives.ReadUInt32BigEndian(packet.AsSpan(40, 4)));
        Assert.Equal("Vj_S0le_0", System.Text.Encoding.UTF8.GetString(packet, 44, 9));
        Assert.Equal(100, packet[108]);                                     // priority
        Assert.Equal(42, packet[111]);                                      // sequence
        Assert.Equal(0, packet[112]);                                       // options
        Assert.Equal(7, BinaryPrimitives.ReadUInt16BigEndian(packet.AsSpan(113, 2)));

        // DMP layer
        Assert.Equal(0x720B, BinaryPrimitives.ReadUInt16BigEndian(packet.AsSpan(115, 2))); // 0x7000|523
        Assert.Equal(0x02, packet[117]);
        Assert.Equal(0xA1, packet[118]);
        Assert.Equal(0, BinaryPrimitives.ReadUInt16BigEndian(packet.AsSpan(119, 2)));
        Assert.Equal(1, BinaryPrimitives.ReadUInt16BigEndian(packet.AsSpan(121, 2)));
        Assert.Equal(513, BinaryPrimitives.ReadUInt16BigEndian(packet.AsSpan(123, 2)));
        Assert.Equal(0x00, packet[125]);                                    // start code
        Assert.Equal(dmx[0], packet[126]);
        Assert.Equal(dmx[511], packet[126 + 511]);
    }

    [Fact]
    public void Remap_NormalizesSourceWindowToDmx()
    {
        // Fonte 0..1 → DMX 0..255
        Assert.Equal(0, LightingMath.Remap(0.0, 0, 1, 0, 255));
        Assert.Equal(255, LightingMath.Remap(1.0, 0, 1, 0, 255));
        Assert.Equal(128, LightingMath.Remap(0.5, 0, 1, 0, 255));
        // Janela parcial: source 0.4..0.6 → 0..255
        Assert.Equal(0, LightingMath.Remap(0.4, 0.4, 0.6, 0, 255));
        Assert.Equal(255, LightingMath.Remap(0.6, 0.4, 0.6, 0, 255));
        // Fora da janela satura
        Assert.Equal(0, LightingMath.Remap(0.0, 0.4, 0.6, 0, 255));
        Assert.Equal(255, LightingMath.Remap(1.0, 0.4, 0.6, 0, 255));
        // Saida invertida (fade-out): in 0..1 → out 255..0
        Assert.Equal(255, LightingMath.Remap(0.0, 0, 1, 255, 0));
        Assert.Equal(0, LightingMath.Remap(1.0, 0, 1, 255, 0));
        // Janela degenerada
        Assert.Equal(255, LightingMath.Remap(0.5, 0.5, 0.5, 0, 255));
        Assert.Equal(0, LightingMath.Remap(0.4, 0.5, 0.5, 0, 255));
    }

    [Fact]
    public void PixelMapPack_WritesRgbTriplets170PerUniverse()
    {
        // Frame 4x2 todo vermelho; mapa 4x2 = 8 px → cabe em 1 universo
        var bgra = new byte[4 * 4 * 2];
        for (var i = 0; i < bgra.Length; i += 4) { bgra[i] = 0; bgra[i + 1] = 0; bgra[i + 2] = 255; bgra[i + 3] = 255; }
        var universes = new byte[DmxProtocol.MaxAppUniverses][];
        for (var u = 0; u < universes.Length; u++) universes[u] = new byte[512];

        var used = PixelMapPacker.Pack(bgra, srcW: 4, srcH: 2, mapW: 4, mapH: 2,
            flipV: false, universes, firstUniverse: 1, maxUniverses: 4);

        Assert.Equal(1, used);
        var uni = universes[1];
        // Pixel 0 → canais 0,1,2 = R,G,B
        Assert.Equal(255, uni[0]); Assert.Equal(0, uni[1]); Assert.Equal(0, uni[2]);
        // Pixel 7 → canais 21,22,23
        Assert.Equal(255, uni[21]); Assert.Equal(0, uni[22]); Assert.Equal(0, uni[23]);
        // Canal 510+ fica zerado (170px*3=510 usados)
        Assert.Equal(0, uni[510]); Assert.Equal(0, uni[511]);
        // Universo 0 intocado
        Assert.All(universes[0], b => Assert.Equal(0, b));
    }

    [Fact]
    public void PixelMapPack_FlowsAcrossUniverseBoundaryAt170Pixels()
    {
        // 200 px → 2 universos (170 + 30)
        var mapW = 20; var mapH = 10; // 200 px
        // bgra: B=30,G=20,R=10 → canais = R,G,B = 10,20,30
        var bgra = new byte[20 * 20 * 4];
        for (var i = 0; i < bgra.Length; i += 4) { bgra[i + 2] = 10; bgra[i + 1] = 20; bgra[i] = 30; }
        var universes = new byte[DmxProtocol.MaxAppUniverses][];
        for (var u = 0; u < universes.Length; u++) universes[u] = new byte[512];

        var used = PixelMapPacker.Pack(bgra, 20, 20, mapW, mapH, flipV: true,
            universes, firstUniverse: 0, maxUniverses: 4);

        Assert.Equal(2, used);
        // Pixel 169 (último do uni0) → ch 507,508,509 do uni0 = R,G,B
        Assert.Equal(10, universes[0][507]); Assert.Equal(20, universes[0][508]); Assert.Equal(30, universes[0][509]);
        // Pixel 170 (primeiro do uni1) → ch 0,1,2 do uni1
        Assert.Equal(10, universes[1][0]); Assert.Equal(20, universes[1][1]); Assert.Equal(30, universes[1][2]);
    }

    [Fact]
    public void PixelMapPack_RejectsWhenMapDoesNotFit()
    {
        var bgra = new byte[4 * 4];
        var universes = new byte[DmxProtocol.MaxAppUniverses][];
        for (var u = 0; u < universes.Length; u++) universes[u] = new byte[512];
        // 340px precisa de 2 universos; firstUniverse=3 → só cabe 1
        Assert.Equal(0, PixelMapPacker.Pack(bgra, 4, 4, 20, 17, false, universes, 3, 4));
    }

    [Fact]
    public void EnttecProPacket_HasStartLabelLenPayloadEnd()
    {
        var dmx = new byte[DmxProtocol.UniverseSize];
        for (var i = 0; i < dmx.Length; i++) dmx[i] = (byte)(i & 0xFF);
        var packet = DmxProtocol.BuildEnttecDmxPacket(dmx);

        Assert.Equal(5 + 1 + 512, packet.Length); // 0x7E,label,lenLSB,lenMSB,startCode+512,0xE7
        Assert.Equal(0x7E, packet[0]);
        Assert.Equal(6, packet[1]); // DMX output label
        Assert.Equal((byte)(513 & 0xFF), packet[2]);
        Assert.Equal((byte)((513 >> 8) & 0xFF), packet[3]);
        Assert.Equal(0x00, packet[4]); // DMX start code
        Assert.Equal(dmx[0], packet[5]);
        Assert.Equal(dmx[511], packet[5 + 511]);
        Assert.Equal(0xE7, packet[^1]);
    }

    [Fact]
    public void RawDmxFrame_HasStartCodeAnd512Slots()
    {
        // SL3000 / Enttec Open DMX: nao tem 0x7E/label/0xE7 — e so
        // start code 0x00 seguido dos 512 canais.
        var dmx = new byte[DmxProtocol.UniverseSize];
        for (var i = 0; i < dmx.Length; i++) dmx[i] = (byte)(i & 0xFF);

        var frame = DmxProtocol.BuildRawDmxFrame(dmx);

        Assert.Equal(513, frame.Length);
        Assert.Equal(0x00, frame[0]);
        Assert.Equal(dmx[0], frame[1]);
        Assert.Equal(dmx[511], frame[512]);
        Assert.NotEqual((byte)0x7E, frame[0]); // nao e frame Enttec Pro
    }
}
