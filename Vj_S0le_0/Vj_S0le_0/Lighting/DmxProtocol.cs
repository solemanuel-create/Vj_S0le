using System;
using System.Buffers.Binary;

namespace Vj_S0le_0.Lighting;

/// <summary>
/// Protocolos DMX sobre IP (Fase 16): Art-Net OpDmx (UDP 6454) e sACN
/// E1.31 (UDP 5568). Funções puras de montagem de pacote — testáveis sem
/// socket. Layouts conferidos em art-net.org.uk spec, ANSI E1.31-2018 e
/// libe131 (hhromic) / ESPHome e131.
/// </summary>
public static class DmxProtocol
{
    public const int UniverseSize = 512;
    public const int ArtNetPort = 6454;
    public const int SacnPort = 5568;
    public const int SacnMaxUniverse = 63999;
    public const int ArtNetMaxAddress = 32767;
    public const int MaxAppUniverses = 4;

    /// <summary>Framing do Enttec DMX USB Pro; Open DMX/SL3000 usa serial cru.</summary>
    public static bool UsesEnttecProFraming(string? protocol)
        => (protocol ?? "").Trim().ToLowerInvariant() is "enttec_pro" or "enttec" or "lumikit" or "lumikit_pro2_rdm";

    private static readonly byte[] ArtNetId = { (byte)'A', (byte)'r', (byte)'t', (byte)'-', (byte)'N', (byte)'e', (byte)'t', 0 };
    private static readonly byte[] SacnAcnPid = { 0x41, 0x53, 0x43, 0x2d, 0x45, 0x31, 0x2e, 0x33, 0x31, 0x00, 0x00, 0x00 };
    private const uint SacnRootVector = 4;
    private const uint SacnFrameVector = 2;
    private const byte SacnDmpVector = 0x02;
    private const byte SacnDmpType = 0xA1;
    private const byte SacnPriority = 100;

    /// <summary>Endereço de 15 bits do Art-Net: Net(7) | SubNet(4) | Universe(4).</summary>
    public static int ArtNetPortAddress(int net, int subNet, int universe)
        => ((net & 0x7F) << 8) | ((subNet & 0xF) << 4) | (universe & 0xF);

    /// <summary>IP multicast sACN do universo: 239.255.(uni>>8).(uni&0xff).</summary>
    public static uint SacnMulticastAddress(int universe)
        => 0xEFFF0000u | (uint)(universe & 0xFFFF);

    /// <summary>
    /// Pacote Art-Net OpDmx: 18 bytes de header + payload. Sequence=0
    /// (reorder desligado), Physical=0, length big-endian.
    /// </summary>
    public static byte[] BuildArtNetPacket(ReadOnlySpan<byte> dmx512, int portAddress)
    {
        var packet = new byte[18 + UniverseSize];
        ArtNetId.CopyTo(packet.AsSpan(0, 8));
        BinaryPrimitives.WriteUInt16LittleEndian(packet.AsSpan(8, 2), 0x5000); // OpDmx
        BinaryPrimitives.WriteUInt16BigEndian(packet.AsSpan(10, 2), 14);      // protVer
        packet[12] = 0;                                                     // sequence (off)
        packet[13] = 0;                                                     // physical
        BinaryPrimitives.WriteUInt16LittleEndian(packet.AsSpan(14, 2), (ushort)(portAddress & 0x7FFF));
        BinaryPrimitives.WriteUInt16BigEndian(packet.AsSpan(16, 2), UniverseSize);
        dmx512.Slice(0, UniverseSize).CopyTo(packet.AsSpan(18));
        return packet;
    }

    /// <summary>
    /// Pacote sACN E1.31 completo (638 bytes p/ 512 slots): root(38) +
    /// framing(77) + DMP(523), big-endian em tudo. flength de cada camada
    /// = bytes do próprio campo flength até o fim do pacote (convenção
    /// libe131: root 0x726E, frame 0x7258, dmp 0x720B p/ universo cheio).
    /// </summary>
    public static byte[] BuildSacnPacket(ReadOnlySpan<byte> dmx512, int universe,
        ReadOnlySpan<byte> cid, ReadOnlySpan<byte> sourceNameUtf8, byte sequence)
    {
        const int propValCnt = UniverseSize + 1; // start code + 512 slots
        const int dmpLength = propValCnt + 10;   // dmp header (flength..prop_val_cnt) = 10B
        const int frameLength = 77 + dmpLength;
        const int rootLength = 2 + 4 + 16 + frameLength;

        var packet = new byte[638];

        // Root layer (0..37)
        BinaryPrimitives.WriteUInt16BigEndian(packet.AsSpan(0, 2), 0x0010); // preamble_size
        BinaryPrimitives.WriteUInt16BigEndian(packet.AsSpan(2, 2), 0x0000); // postamble_size
        SacnAcnPid.CopyTo(packet.AsSpan(4, 12));
        BinaryPrimitives.WriteUInt16BigEndian(packet.AsSpan(16, 2), (ushort)(0x7000 | rootLength));
        BinaryPrimitives.WriteUInt32BigEndian(packet.AsSpan(18, 4), SacnRootVector);
        if (cid.Length >= 16) cid.Slice(0, 16).CopyTo(packet.AsSpan(22, 16));

        // Framing layer (38..114)
        BinaryPrimitives.WriteUInt16BigEndian(packet.AsSpan(38, 2), (ushort)(0x7000 | frameLength));
        BinaryPrimitives.WriteUInt32BigEndian(packet.AsSpan(40, 4), SacnFrameVector);
        var nameLen = Math.Min(sourceNameUtf8.Length, 64);
        sourceNameUtf8.Slice(0, nameLen).CopyTo(packet.AsSpan(44, nameLen));
        packet[108] = SacnPriority;
        packet[111] = sequence;
        // reserved(109-110)=0, options(112)=0 já zerados
        BinaryPrimitives.WriteUInt16BigEndian(packet.AsSpan(113, 2), (ushort)(universe & 0xFFFF));

        // DMP layer (115..637)
        BinaryPrimitives.WriteUInt16BigEndian(packet.AsSpan(115, 2), (ushort)(0x7000 | dmpLength));
        packet[117] = SacnDmpVector;
        packet[118] = SacnDmpType;
        BinaryPrimitives.WriteUInt16BigEndian(packet.AsSpan(119, 2), 0x0000); // first_addr
        BinaryPrimitives.WriteUInt16BigEndian(packet.AsSpan(121, 2), 0x0001); // addr_inc
        BinaryPrimitives.WriteUInt16BigEndian(packet.AsSpan(123, 2), (ushort)propValCnt);
        packet[125] = 0x00; // start code
        dmx512.Slice(0, UniverseSize).CopyTo(packet.AsSpan(126, UniverseSize));
        return packet;
    }

    /// <summary>Nome de fonte sACN em UTF-8, sempre 64 bytes (zero-padded).</summary>
    public static byte[] SacnSourceName(string name)
    {
        var buf = new byte[64];
        var bytes = System.Text.Encoding.UTF8.GetBytes(name ?? "Vj_S0le_0");
        Array.Copy(bytes, buf, Math.Min(bytes.Length, 64));
        return buf;
    }

    /// <summary>
    /// Enttec DMX USB Pro e Lumikit Pro2 em modo serial
    /// frame: 0x7E | label | lenLSB | lenMSB | payload | 0xE7.
    /// Label 6 = "Output Only Send DMX Packet Request": payload = [startCode=0] + 512 DMX bytes.
    /// Referencia: Enttec DMX USB Pro API / OpenLighting USB Protocol Extensions.
    /// </summary>
    public static byte[] BuildEnttecDmxPacket(ReadOnlySpan<byte> dmx512)
    {
        const byte start = 0x7E;
        const byte end = 0xE7;
        const byte labelDmx = 6;
        const int dataLen = 1 + UniverseSize; // start code + 512
        var packet = new byte[5 + dataLen];
        packet[0] = start;
        packet[1] = labelDmx;
        packet[2] = (byte)(dataLen & 0xFF);
        packet[3] = (byte)((dataLen >> 8) & 0xFF);
        packet[4] = 0x00; // DMX start code
        dmx512.Slice(0, UniverseSize).CopyTo(packet.AsSpan(5));
        packet[^1] = end;
        return packet;
    }

    /// <summary>
    /// DMX512 cru (Enttec Open DMX / SL3000): 1 byte de start code 0x00
    /// seguido dos 512 slots. O break/MAB é gerado na porta serial pelo
    /// chamador — aqui apenas o payload bytes é montado (testável).
    /// </summary>
    public static byte[] BuildRawDmxFrame(ReadOnlySpan<byte> dmx512)
    {
        var frame = new byte[1 + UniverseSize];
        frame[0] = 0x00; // DMX start code
        dmx512.Slice(0, UniverseSize).CopyTo(frame.AsSpan(1));
        return frame;
    }
}
