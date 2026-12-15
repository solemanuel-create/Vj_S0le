using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using Vj_S0le_0.Project;

namespace Vj_S0le_0.Lighting;

/// <summary>
/// Receptor de DMX de outra mesa (QLC+, GrandMA, Lumikit SHOW) - Art-Net
/// (UDP 6454) e/ou sACN/E1.31 (UDP 5568).
///
/// Por que existe: hoje o Vj_S0le_0 so ENVIA DMX. Com esta entrada, uma
/// mesa externa vira o "master" e o Vj passa a ser folha - o ParLED pode ser
/// comandado pela GrandMA enquanto a reatividade (audio/tracking) continua
/// misturando por patch, exatamente como o QLC+ faz com canais HTP/LTP.
///
/// Decisoes (REFERENCES.md 2026-12-15):
/// - Threads dedicadas e sockets com ReuseAddress: Art-Net e sACN sao
///   multicast/broadcast e o mesmo programa pode rodar duas instancias.
/// - Fail-safe: qualquer erro de socket derruba so o receptor (nunca o app);
///   desligado = neutro (todos os canais em 0) - coerente com a regra de
///   soberania do projeto.
/// - Parsers puros e estaticos (TryParseArtNet/TryParseSacn) para teste
///   sem hardware - o mesmo padrao usado em DmxProtocol.
/// </summary>
public sealed class DmxInput : IDisposable
{
    private readonly byte[][] _universes;
    private readonly object _lock = new();
    private CancellationTokenSource? _cts;
    private Thread? _artNetThread;
    private Thread? _sacnThread;
    private UdpClient? _artNet;
    private UdpClient? _sacn;
    private DmxInputSettings _settings = new();
    private bool _disposed;

    public DmxInput()
    {
        _universes = new byte[DmxProtocol.MaxAppUniverses][];
        for (var i = 0; i < _universes.Length; i++)
            _universes[i] = new byte[DmxProtocol.UniverseSize];
    }

    /// <summary>Ultimo pacote recebido (UTC). Zero = nunca recebeu.</summary>
    public DateTimeOffset LastPacket { get; private set; } = DateTimeOffset.MinValue;

    /// <summary>Total de pacotes validos recebidos.</summary>
    public long PacketCount { get; private set; }

    /// <summary>"artnet" | "sacn" | "" - protocolo do ultimo pacote valido.</summary>
    public string LastProtocol { get; private set; } = "";

    /// <summary>Universo do ultimo pacote valido (0-based).</summary>
    public int LastUniverse { get; private set; } = -1;

    /// <summary>
    /// Pacotes recebidos mas descartados por estarem fora da faixa de
    /// universos do app (0..MaxAppUniverses-1). Nao e' erro da mesa: e'
    /// aviso de que o universo pedido existe na rede mas nao cabe no app.
    /// </summary>
    public long DroppedOutOfRange { get; private set; }

    /// <summary>Erro do ultimo socket (ex.: porta ocupada). Vazio = ok.</summary>
    public string LastError { get; private set; } = "";

    public bool IsListening => _cts != null;

    /// <summary>
    /// Aplica a configuracao (Liga/Desliga/portas). Reinicia os sockets
    /// apenas quando o que importa mudou (protocolo/portas) - evita
    /// derrubar pacotes em show a cada refresh da UI.
    /// </summary>
    public void Apply(DmxInputSettings? settings)
    {
        if (_disposed) return;
        var s = settings ?? new DmxInputSettings();
        var protocol = (s.Protocol ?? "artnet").Trim().ToLowerInvariant();
        var artPort = Math.Clamp(s.ArtNetPort, 1, 65535);
        var sacnPort = Math.Clamp(s.SacnPort, 1, 65535);

        var restart = _cts != null
            && (_settings.Protocol != protocol
                || _settings.ArtNetPort != artPort
                || _settings.SacnPort != sacnPort);
        if (restart) Stop();

        _settings = s;
        _settings.Protocol = protocol;
        _settings.ArtNetPort = artPort;
        _settings.SacnPort = sacnPort;

        if (!s.Enabled) return;
        if (_cts != null) return;

        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        LastError = "";

        if (protocol is "artnet" or "both")
        {
            _artNet = new UdpClient();
            _artNet.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            try { _artNet.Client.Bind(new IPEndPoint(IPAddress.Any, artPort)); }
            catch (Exception ex)
            {
                LastError = $"artnet bind {artPort}: {ex.Message}";
                _artNet.Dispose();
                _artNet = null;
            }
            if (_artNet != null)
                _artNetThread = new Thread(() => ReceiveLoop(_artNet, "artnet", token))
                { IsBackground = true, Name = "Lighting-DMX-IN" };
            _artNetThread?.Start();
        }

        if (protocol is "sacn" or "both")
        {
            _sacn = new UdpClient();
            _sacn.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            try { _sacn.Client.Bind(new IPEndPoint(IPAddress.Any, sacnPort)); }
            catch (Exception ex)
            {
                LastError = string.IsNullOrEmpty(LastError) ? $"sacn bind {sacnPort}: {ex.Message}"
                    : $"{LastError} | sacn bind {sacnPort}: {ex.Message}";
                _sacn.Dispose();
                _sacn = null;
            }
            if (_sacn != null)
                _sacnThread = new Thread(() => ReceiveLoop(_sacn, "sacn", token))
                { IsBackground = true, Name = "Lighting-DMX-IN" };
            _sacnThread?.Start();
        }
    }

    public void Stop()
    {
        try { _cts?.Cancel(); } catch { }
        try { _artNet?.Close(); } catch { }
        try { _sacn?.Close(); } catch { }
        try { _artNetThread?.Join(200); } catch { }
        try { _sacnThread?.Join(200); } catch { }
        _cts?.Dispose();
        _cts = null;
        _artNet = null;
        _sacn = null;
        _artNetThread = null;
        _sacnThread = null;
        Clear();
    }

    /// <summary>Zera os universos recebidos (neutro = tudo 0).</summary>
    public void Clear()
    {
        lock (_lock)
        {
            foreach (var u in _universes) Array.Clear(u);
        }
        LastPacket = DateTimeOffset.MinValue;
        LastUniverse = -1;
    }

    /// <summary>Valor de um canal recebido (0..255). Fora de faixa = 0.</summary>
    public int GetChannel(int universe, int channel01)
    {
        if (universe < 0 || universe >= _universes.Length) return 0;
        if (channel01 < 1 || channel01 > DmxProtocol.UniverseSize) return 0;
        lock (_lock) return _universes[universe][channel01 - 1];
    }

    /// <summary>Copia do universo recebido (para o monitor da UI).</summary>
    public byte[] Snapshot(int universe)
    {
        var buf = new byte[DmxProtocol.UniverseSize];
        if (universe < 0 || universe >= _universes.Length) return buf;
        lock (_lock) Array.Copy(_universes[universe], buf, DmxProtocol.UniverseSize);
        return buf;
    }

    /// <summary>Universos que ja receberam algum pacote.</summary>
    public bool UniverseHasData(int universe)
    {
        if (universe < 0 || universe >= _universes.Length) return false;
        lock (_lock)
        {
            foreach (var b in _universes[universe]) if (b != 0) return true;
            return false;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Stop();
    }

    // ---------- rede ----------

    private void ReceiveLoop(UdpClient client, string protocol, CancellationToken token)
    {
        var endpoint = new IPEndPoint(IPAddress.Any, 0);
        try
        {
            while (!token.IsCancellationRequested)
            {
                byte[] packet;
                try
                {
                    packet = client.Receive(ref endpoint);
                }
                catch (ObjectDisposedException) { return; }
                catch (SocketException ex)
                {
                    // Socket died (porta ocupada/fechada): registra e para a
                    // thread - o app continua vivo (fail-safe).
                    LastError = $"{protocol} receive: {ex.SocketErrorCode} ({ex.Message})";
                    return;
                }
                if (packet == null || packet.Length == 0) continue;
                int universe;
                byte[] data;
                if (protocol == "artnet")
                {
                    if (!TryParseArtNet(packet, out universe, out data)) continue;
                }
                else
                {
                    if (!TryParseSacn(packet, out universe, out data)) continue;
                }

                // Filtro de universo: -1 = aceita todos.
                var wanted = _settings.Universe;
                if (wanted >= 0 && universe != wanted) continue;
                if (universe < 0 || universe >= _universes.Length)
                {
                    // O app so trabalha com 0..MaxAppUniverses-1. A mesa pode
                    // estar mandando outro universo: conta em vez de sumir.
                    DroppedOutOfRange++;
                    continue;
                }

                lock (_lock)
                {
                    var dst = _universes[universe];
                    var n = Math.Min(dst.Length, data.Length);
                    Array.Copy(data, 0, dst, 0, n);
                }
                LastPacket = DateTimeOffset.UtcNow;
                LastUniverse = universe;
                LastProtocol = protocol;
                PacketCount++;
            }
        }
        catch (ObjectDisposedException) { }
        catch (SocketException ex) { LastError = $"{protocol} receive: {ex.Message}"; }
        catch (Exception ex) { LastError = $"{protocol} receive: {ex.Message}"; }
    }

    // ---------- parsers puros ----------

    /// <summary>
    /// Art-Net OpDmx (opcode 0x5000). O universo e' o Port-Address de 15 bits
    /// (Net&lt;&lt;8 | SubNet&lt;&lt;4 | Universe); o header traz Net/SubUni.
    /// Referencia: art-net.org.uk spec, secao "OpDmx".
    /// </summary>
    public static bool TryParseArtNet(ReadOnlySpan<byte> packet, out int universe, out byte[] data)
    {
        universe = -1;
        data = Array.Empty<byte>();
        if (packet.Length < 18) return false;
        if (packet[0] != (byte)'A' || packet[1] != (byte)'r' || packet[2] != (byte)'t' ||
            packet[3] != (byte)'-' || packet[4] != (byte)'N' || packet[5] != (byte)'e' ||
            packet[6] != (byte)'t' || packet[7] != 0)
            return false;

        var opCode = (ushort)(packet[8] | (packet[9] << 8));
        if (opCode != 0x5000) return false;

        // Net/SubUni: byte 14 = Sub-Net (bits 4-7) | Universe (bits 0-3);
        // byte 15 = Net (bits 0-6). Port-Address = Net<<8 | SubNet<<4 | Uni.
        // (byte 13 e' Physical e nao participa do enderecamento).
        var net = packet[15] & 0x7F;
        var subNet = (packet[14] >> 4) & 0x0F;
        var uni = packet[14] & 0x0F;
        universe = (net << 8) | (subNet << 4) | uni;

        var length = (packet[16] << 8) | packet[17];
        var available = packet.Length - 18;
        if (length > available) length = available;
        if (length <= 0) return false;

        data = new byte[length];
        packet.Slice(18, length).CopyTo(data);
        return true;
    }

    /// <summary>
    /// sACN / E1.31: valida o ACN PID, o vetor de framing e le o universo
    /// do campo "universe" (framing layer, offset 113). O DMP traz o
    /// start code 0x00 seguido dos slots.
    /// Referencia: ANSI E1.31-2018 / libe131.
    /// </summary>
    public static bool TryParseSacn(ReadOnlySpan<byte> packet, out int universe, out byte[] data)
    {
        universe = -1;
        data = Array.Empty<byte>();
        if (packet.Length < 126) return false;
        // ACN PID: 0x41 0x53 0x43 0x2D 0x45 0x31 0x2E 0x33 0x31 ...
        if (packet[4] != 0x41 || packet[5] != 0x53 || packet[6] != 0x43 || packet[7] != 0x2D ||
            packet[8] != 0x45 || packet[9] != 0x31 || packet[10] != 0x2E || packet[11] != 0x33 ||
            packet[12] != 0x31)
            return false;

        // Framing layer: flength (38..39) + vector (40..43) = 0x00000002
        var frameVector = (uint)((packet[40] << 24) | (packet[41] << 16) | (packet[42] << 8) | packet[43]);
        if (frameVector != 0x00000002) return false;

        universe = (packet[113] << 8) | packet[114];

        // DMP: flength(115..116) + vector(117)=0x02 + type(118)=0xa1 +
        // address(119..120) + increment(121..122) + count(123..124) +
        // start code(125) + slots.
        if (packet[117] != 0x02 || packet[118] != 0xA1) return false;
        var count = (packet[123] << 8) | packet[124];
        var slots = count - 1;
        if (slots <= 0) return false;
        var available = packet.Length - 126;
        if (slots > available) slots = available;
        data = new byte[slots];
        packet.Slice(126, slots).CopyTo(data);
        return true;
    }
}
