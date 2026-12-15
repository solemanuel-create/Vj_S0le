using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Vj_S0le_0.Lighting;

/// <summary>
/// Descoberta de interfaces Art-Net na rede (ArtPoll / ArtPollReply).
///
/// Para que serve: o operador nao precisa saber o IP da interface. A
/// subjanela lista os nodes Art-Net que respondem - a Lumikit PRO 2 RDM
/// (192.168.0.30), uma DMXKing, um node de estudio etc. - e o IP pode ser
/// arrastado direto para o output. A Lumikit tambem e' o caminho do RDM
/// (Art-Net 4 tem RDM discovery), entao descobrir o node e o primeiro
/// passo do gate RDM.
///
/// Referencia: art-net.org.uk spec, secao "ArtPoll" / "ArtPollReply".
/// </summary>
public sealed class ArtNode
{
    public string Ip { get; set; } = "";
    public int Port { get; set; } = 6454;
    public string ShortName { get; set; } = "";
    public string LongName { get; set; } = "";
    public string NodeReport { get; set; } = "";
    public int NumPorts { get; set; }
    public string Oem { get; set; } = "";
    public string Mac { get; set; } = "";

    /// <summary>Universos DMX estimados a partir das portas (0-based).</summary>
    public int DmxUniverses { get; set; }

    public string Display
        => $"{Ip}:{Port} | {(string.IsNullOrWhiteSpace(ShortName) ? LongName : ShortName)}" +
           (DmxUniverses > 0 ? $" | {DmxUniverses} univ DMX" : "");

    public override string ToString() => Display;
}

public static class ArtNetDiscovery
{
    private static readonly byte[] ArtNetId =
        { (byte)'A', (byte)'r', (byte)'t', (byte)'-', (byte)'N', (byte)'e', (byte)'t', 0 };

    /// <summary>Monta o pacote ArtPoll (opcode 0x2000).</summary>
    public static byte[] BuildArtPoll(IPAddress? talkTo = null)
    {
        var packet = new byte[14];
        ArtNetId.CopyTo(packet.AsSpan(0, 8));
        packet[8] = 0x00;                 // OpCode lo
        packet[9] = 0x20;                 // OpCode hi -> 0x2000
        packet[10] = 0;                   // ProtVerHi
        packet[11] = 1;                   // ProtVerLo
        packet[12] = 0;                   // filler
        packet[13] = 0;                   // filler
        if (talkTo != null)
        {
            var ip = talkTo.GetAddressBytes();
            ip.CopyTo(packet.AsSpan(8, 4)); // talk-to IP (overrides talk-to)
        }
        return packet;
    }

    /// <summary>Le um ArtPollReply (opcode 0x2100).</summary>
    public static bool TryParsePollReply(ReadOnlySpan<byte> packet, out ArtNode node)
    {
        node = new ArtNode();
        if (packet.Length < 239) return false;
        if (packet[0] != (byte)'A' || packet[1] != (byte)'r' || packet[2] != (byte)'t' ||
            packet[3] != (byte)'-' || packet[4] != (byte)'N' || packet[5] != (byte)'e' ||
            packet[6] != (byte)'t' || packet[7] != 0)
            return false;
        var opCode = (ushort)(packet[8] | (packet[9] << 8));
        if (opCode != 0x2100) return false;

        node.Ip = $"{packet[10]}.{packet[11]}.{packet[12]}.{packet[13]}";
        node.Port = (packet[14] << 8) | packet[15];
        node.ShortName = ReadString(packet, 36, 18);
        node.LongName = ReadString(packet, 54, 64);
        node.NodeReport = ReadString(packet, 118, 64);
        node.Oem = $"{(packet[24] & 0xFF):X2}{(packet[25] & 0xFF):X2}";
        var numPorts = (packet[180] << 8) | packet[181];
        node.NumPorts = numPorts;
        node.Mac = $"{packet[200]:X2}:{packet[201]:X2}:{packet[202]:X2}:" +
                    $"{packet[203]:X2}:{packet[204]:X2}:{packet[205]:X2}";

        // Port types: 0x00 = DMX512, 0x01 = Art-Net, 0x02 = Art-Net2, 0x04 = Art-Net4.
        var dmx = 0;
        var ports = Math.Min(numPorts, 16);
        for (var p = 0; p < ports; p++)
        {
            var type = packet[182 + p];
            if (type == 0x00) dmx++;
        }
        node.DmxUniverses = dmx;
        return true;
    }

    private static string ReadString(ReadOnlySpan<byte> packet, int offset, int length)
    {
        if (offset + length > packet.Length) return "";
        var raw = packet.Slice(offset, length);
        var end = raw.IndexOf((byte)0);
        if (end < 0) end = raw.Length;
        return Encoding.ASCII.GetString(raw.Slice(0, end)).Trim();
    }

    /// <summary>
    /// Manda um ArtPoll e coleta as respostas por <paramref name="timeoutMs"/>.
    /// targetIp null/vazio = broadcast (255.255.255.255).
    /// </summary>
    public static List<ArtNode> Discover(string? targetIp, int timeoutMs = 1200)
    {
        var nodes = new List<ArtNode>();
        UdpClient? client = null;
        try
        {
            client = new UdpClient();
            client.EnableBroadcast = true;
            client.Client.Bind(new IPEndPoint(IPAddress.Any, 0));
            client.Client.ReceiveTimeout = 250;

            var packet = BuildArtPoll();
            var dest = IPAddress.Parse(string.IsNullOrWhiteSpace(targetIp) ? "255.255.255.255" : targetIp.Trim());
            client.Send(packet, packet.Length, new IPEndPoint(dest, 6454));

            var deadline = DateTime.UtcNow.AddMilliseconds(Math.Clamp(timeoutMs, 200, 8000));
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            while (DateTime.UtcNow < deadline)
            {
                IPEndPoint from = new IPEndPoint(IPAddress.Any, 0);
                byte[] data;
                try { data = client.Receive(ref from); }
                catch (SocketException) { break; }
                catch (ObjectDisposedException) { break; }
                if (data == null) break;
                if (!TryParsePollReply(data, out var node)) continue;
                if (seen.Add(node.Ip)) nodes.Add(node);
            }
        }
        catch (Exception)
        {
            // Descoberta e conveniencia: falha silenciosa (status na UI).
        }
        finally
        {
            try { client?.Dispose(); } catch { }
        }
        return nodes;
    }
}
