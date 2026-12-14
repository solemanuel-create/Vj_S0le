using System;
using System.Collections.Generic;
using System.IO.Ports;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using Vj_S0le_0.Audio;
using Vj_S0le_0.Core;
using Vj_S0le_0.Project;
using Vj_S0le_0.Render;
using Vj_S0le_0.Scenes;
using Vj_S0le_0.Tracking;

namespace Vj_S0le_0.Lighting;

/// <summary>
/// Consolidador de iluminacao (Fase 16 — ADR em DECISIONS.md): mantem ate
/// <see cref="DmxProtocol.MaxAppUniverses"/> universos DMX de 512 canais em
/// runtime, aplica patches (fonte→canal com remap in/out), pixel maps do
/// program-out (packing "Multi RGB" p/ WLED) e transmite por Art-Net
/// (UDP 6454), sACN E1.31 (UDP 5568 uni/multicast) ou serial best-effort.
/// Canais sao estado vivo — nao persistem; patches/outputs/maps sim.
/// </summary>
public sealed class LightingModule : IModule
{
    private readonly ProjectModule _project;
    private readonly AudioModule? _audio;
    private readonly TrackingModule? _tracking;
    private readonly SceneModule? _scenes;
    private readonly RenderModule? _render;
    private readonly ILogger _logger;

    private readonly byte[][] _universes;
    private readonly object _sendLock = new();
    private readonly Dictionary<int, UdpClient> _udp = new();
    private readonly Dictionary<int, SerialPort> _serial = new();
    private readonly Dictionary<int, DateTimeOffset> _nextSend = new();
    private readonly byte[] _cid;
    private readonly byte[] _sacnName;
    private byte _sacnSeq;
    private byte[] _scratch = new byte[DmxProtocol.UniverseSize];

    private bool _blackout;
    private bool _breakWarned;
    private double _master = 1.0;
    private int _framesSent;
    private ProbeState? _probe;

    /// <summary>Sonda temporaria para descobrir endereco fisico na mesa.</summary>
    private readonly record struct ProbeState(int Universe, int Start, int Channels, DateTimeOffset Until);

    public LightingModule(ProjectModule project, ILogger logger,
        AudioModule? audio = null, TrackingModule? tracking = null,
        SceneModule? scenes = null, RenderModule? render = null)
    {
        _project = project;
        _logger = logger;
        _audio = audio;
        _tracking = tracking;
        _scenes = scenes;
        _render = render;
        _universes = new byte[DmxProtocol.MaxAppUniverses][];
        for (var i = 0; i < _universes.Length; i++)
            _universes[i] = new byte[DmxProtocol.UniverseSize];
        _cid = new byte[16];
        new Random().NextBytes(_cid);
        _sacnName = DmxProtocol.SacnSourceName("Vj_S0le_0");
    }

    public LightingSettings Settings => _project.Current.Lighting;
    public bool Blackout => _blackout;
    public int FramesSent => _framesSent;

    /// <summary>Le um canal do universo do app (0..511) — p/ UI/smoke.</summary>
    public int GetChannel(int universe, int channel01)
        => _universes[Math.Clamp(universe, 0, _universes.Length - 1)][Math.Clamp(channel01 - 1, 0, DmxProtocol.UniverseSize - 1)];

    /// <summary>Escreve um canal direto (manual/testes) — patches podem
    /// sobrescrever no proximo Update.</summary>
    public void SetChannel(int universe, int channel01, int value)
    {
        if (universe < 0 || universe >= _universes.Length) return;
        _universes[universe][Math.Clamp(channel01 - 1, 0, DmxProtocol.UniverseSize - 1)] =
            (byte)Math.Clamp(value, 0, 255);
    }

    public void SetBlackout(bool on) => _blackout = on;

    /// <summary>
    /// Acende apenas um bloco de canais por alguns segundos, por cima dos
    /// patches. Usado pela subjanela DMX para o usuario descobrir qual
    /// aparelho fisico responde a cada endereco (sem editar JSON).
    /// </summary>
    public void StartProbe(int universe, int startChannel01, int channels, double seconds)
    {
        if (universe < 0 || universe >= _universes.Length) return;
        var start = Math.Clamp(startChannel01, 1, DmxProtocol.UniverseSize);
        var count = Math.Clamp(channels, 1, 7);
        _probe = new ProbeState(universe, start, count,
            DateTimeOffset.UtcNow.AddSeconds(Math.Clamp(seconds, 0.2, 10.0)));
        _blackout = false; // sonda nunca fica invisivel por causa de blackout anterior
    }

    public void StopProbe() => _probe = null;

    public bool ProbeActive => _probe.HasValue;

    /// <summary>Valor vivo de um patch manual (UI/fader futuro).</summary>
    public void SetPatchValue(LightingPatch patch, double value01)
        => patch.Value = Math.Clamp(value01, 0.0, 1.0);

    public string Name => "Lighting";
    public ModuleHealth Health { get; private set; } = ModuleHealth.Healthy;
    public string? LastError { get; private set; }

    public void Initialize()
    {
        try
        {
            Settings.Outputs ??= new List<LightingOutput>();
            Settings.Patches ??= new List<LightingPatch>();
            Settings.PixelMaps ??= new List<LightingPixelMap>();
            if (_render != null)
                _render.ProgramFramesReady += OnProgramFrame;
            _logger.Info($"[Lighting] ready enabled={Settings.Enabled} outputs={Settings.Outputs.Count} patches={Settings.Patches.Count} pixelMaps={Settings.PixelMaps.Count}");
        }
        catch (Exception ex)
        {
            Health = ModuleHealth.Faulted;
            LastError = ex.Message;
            _logger.Error("[Lighting] initialize failed", ex);
        }
    }

    public void Update(double deltaTime)
    {
        if (Health == ModuleHealth.Faulted) return;
        if (!Settings.Enabled) return;
        _master = Math.Clamp(Settings.Master, 0.0, 1.0);

        foreach (var patch in Settings.Patches)
        {
            if (patch is null || !patch.Enabled) continue;
            var raw = SampleSource(patch.Source, patch);
            var value = LightingMath.Remap(raw, patch.InMin, patch.InMax, patch.OutMin, patch.OutMax);
            var uni = Math.Clamp(patch.Universe, 0, _universes.Length - 1);
            var ch = Math.Clamp(patch.Channel, 1, DmxProtocol.UniverseSize) - 1;
            _universes[uni][ch] = (byte)value;
        }

        // Sonda de endereco: sobrescreve os patches apenas no bloco escolhido.
        // Dim + RGB em 255, efeitos em 0 — mesmo padrao seguro do teste FIXO.
        if (_probe is { } probe)
        {
            if (DateTimeOffset.UtcNow >= probe.Until) _probe = null;
            else
            {
                var uni = Math.Clamp(probe.Universe, 0, _universes.Length - 1);
                for (var i = 0; i < probe.Channels; i++)
                {
                    var ch = probe.Start + i - 1;
                    if (ch < 0 || ch >= DmxProtocol.UniverseSize) continue;
                    _universes[uni][ch] = i < 4 ? (byte)255 : (byte)0;
                }
            }
        }

        SendOutputs();
    }

    public void Render() { }

    public void Shutdown()
    {
        if (_render != null)
            _render.ProgramFramesReady -= OnProgramFrame;
        lock (_sendLock)
        {
            foreach (var u in _udp.Values) { try { u.Dispose(); } catch { } }
            foreach (var s in _serial.Values) { try { s.Dispose(); } catch { } }
            _udp.Clear();
            _serial.Clear();
        }
    }

    // ---------- fontes ----------

    private float SampleSource(string? source, LightingPatch patch)
    {
        switch ((source ?? "const").Trim().ToLowerInvariant())
        {
            case "const":
            case "manual":
                return (float)Math.Clamp(patch.Value, 0.0, 1.0);
            case "audio.low": return _audio?.LowBand ?? 0f;
            case "audio.mid": return _audio?.MidBand ?? 0f;
            case "audio.high": return _audio?.HighBand ?? 0f;
            case "audio.level": return _audio?.Envelope ?? 0f;
            case "audio.onset": return _audio?.OnsetPulse ?? 0f;
            case "audio.peak": return _audio?.Peak ?? 0f;
            case "tracking.presence": return _tracking?.Presence ?? 0f;
            case "tracking.motion": return _tracking?.Motion ?? 0f;
            case "tracking.cx": return _tracking?.CenterX ?? 0.5f;
            case "tracking.cy": return _tracking?.CenterY ?? 0.5f;
            case "scene":
                var count = _scenes?.SceneCount ?? 0;
                return count > 0 ? (float)(_scenes!.ActiveSceneIndex + 1) / count : 0f;
            default:
                return 0f;
        }
    }

    // ---------- pixel maps (ESP32/WLED) ----------

    /// <summary>Chamado na thread de render a cada frame do program-out.
    /// Amostra só W×H pixels — custo desprezível; throttle por mapa.</summary>
    private void OnProgramFrame(byte[] bgra, int w, int h)
    {
        if (!Settings.Enabled || bgra == null) return;
        var maps = Settings.PixelMaps;
        if (maps == null || maps.Count == 0) return;
        var now = DateTimeOffset.UtcNow;
        foreach (var map in maps)
        {
            if (map is null || !map.Enabled || map.Width <= 0 || map.Height <= 0) continue;
            var interval = TimeSpan.FromSeconds(1.0 / Math.Clamp(map.Fps, 1.0, 60.0));
            var key = map.GetHashCode();
            if (_nextSend.TryGetValue(-key, out var next) && now < next) continue;
            _nextSend[-key] = now + interval;
            PixelMapPacker.Pack(bgra, w, h, map.Width, map.Height, map.FlipV,
                _universes, Math.Clamp(map.Universe, 0, _universes.Length - 1), _universes.Length);
        }
    }

    // ---------- saida ----------

    private void SendOutputs()
    {
        var outputs = Settings.Outputs;
        if (outputs == null) return;
        var now = DateTimeOffset.UtcNow;
        foreach (var output in outputs)
        {
            if (output is null || !output.Enabled) continue;
            var proto = (output.Protocol ?? "").Trim().ToLowerInvariant();
            var fps = Math.Clamp(output.Fps, 1.0, 60.0);
            var key = output.GetHashCode();
            if (_nextSend.TryGetValue(key, out var next) && now < next) continue;
            _nextSend[key] = now + TimeSpan.FromSeconds(1.0 / fps);
            try
            {
                switch (proto)
                {
                    case "artnet": SendArtNet(output); break;
                    case "sacn": SendSacn(output); break;
                    case "serial":
                    case "serial_raw":
                    case "raw":
                    case "enttec_pro":
                    case "enttec":
                    case "sl3000":
                    case "lumikit":
                    case "lumikit_pro2_rdm":
                        SendSerial(output); break;
                    default:
                        _logger.Warn($"[Lighting] protocolo desconhecido '{proto}' (output ignorado)");
                        break;
                }
            }
            catch (Exception ex)
            {
                // Descarta cliente/porta cacheados — proximo frame recria.
                var cacheKey = output.GetHashCode();
                if (_udp.Remove(cacheKey, out var deadUdp)) { try { deadUdp.Dispose(); } catch { } }
                if (_serial.Remove(cacheKey, out var deadPort)) { try { deadPort.Dispose(); } catch { } }
                Health = ModuleHealth.Degraded;
                LastError = $"{proto}: {ex.Message}";
                _logger.Warn($"[Lighting] send {proto} falhou: {ex.Message}");
            }
        }
    }

    /// <summary>Copia o universo aplicando master + blackout p/ o scratch.</summary>
    private byte[] Snapshot(int sourceUniverse)
    {
        var src = _universes[Math.Clamp(sourceUniverse, 0, _universes.Length - 1)];
        var scale = _blackout ? 0.0 : _master;
        for (var i = 0; i < DmxProtocol.UniverseSize; i++)
            _scratch[i] = (byte)Math.Clamp(Math.Round(src[i] * scale), 0, 255);
        return _scratch;
    }

    private IPEndPoint ResolveTarget(LightingOutput output, int port)
    {
        var target = (output.Target ?? "").Trim();
        if (string.IsNullOrEmpty(target))
            target = output.Protocol == "sacn" && output.Multicast
                ? new IPAddress(DmxProtocol.SacnMulticastAddress(output.Address)).ToString()
                : "255.255.255.255";
        return new IPEndPoint(IPAddress.Parse(target), port);
    }

    private void SendArtNet(LightingOutput output)
    {
        var uni = Math.Clamp(output.SourceUniverse, 0, _universes.Length - 1);
        var packet = DmxProtocol.BuildArtNetPacket(Snapshot(uni), output.Address);
        var ep = ResolveTarget(output, DmxProtocol.ArtNetPort);
        lock (_sendLock)
        {
            if (!_udp.TryGetValue(output.GetHashCode(), out var udp))
            {
                udp = new UdpClient();
                udp.EnableBroadcast = true;
                _udp[output.GetHashCode()] = udp;
            }
            udp.Send(packet, packet.Length, ep);
        }
        _framesSent++;
    }

    private void SendSacn(LightingOutput output)
    {
        var uni = Math.Clamp(output.SourceUniverse, 0, _universes.Length - 1);
        var packet = DmxProtocol.BuildSacnPacket(Snapshot(uni), output.Address,
            _cid, _sacnName, _sacnSeq++);
        var ep = ResolveTarget(output, DmxProtocol.SacnPort);
        lock (_sendLock)
        {
            if (!_udp.TryGetValue(output.GetHashCode(), out var udp))
            {
                udp = new UdpClient();
                _udp[output.GetHashCode()] = udp;
            }
            udp.Send(packet, packet.Length, ep);
        }
        _framesSent++;
    }

    private void SendSerial(LightingOutput output)
    {
        var uni = Math.Clamp(output.SourceUniverse, 0, _universes.Length - 1);
        var snap = Snapshot(uni);
        var proto = (output.Protocol ?? "").Trim().ToLowerInvariant();
        var enttec = proto is "enttec_pro" or "enttec" or "sl3000" or "lumikit" or "lumikit_pro2_rdm";
        var payload = enttec ? DmxProtocol.BuildEnttecDmxPacket(snap) : DmxProtocol.BuildRawDmxFrame(snap);

        // Referencias (ver REFERENCES.md): SL3000/Sourlight declara compatibilidade
        // com Enttec Open DMX = serial cru 250000 8N2 + break/MAB. O frame
        // 0x7E/6/.../0xE7 e exclusivo do DMX USB Pro (Lumikit/generic Pro).
        var baud = enttec ? 115200 : 250000;
        var stopBits = enttec ? StopBits.One : StopBits.Two; // raw DMX: 8N2

        SerialPort OpenPort(string portName)
        {
            var p = new SerialPort(portName, baud, Parity.None, 8, stopBits)
            {
                WriteTimeout = 500,
                ReadTimeout = 200,
                Handshake = Handshake.None,
                DtrEnable = false,
                RtsEnable = false
            };
            p.Open();
            // Drivers FTDI ignoram DTR/RTS configurados antes do Open: limpar
            // depois e o que faz Freestyler/QLC+ funcionarem com Open DMX.
            try { p.DtrEnable = false; p.RtsEnable = false; } catch { }
            return p;
        }

        var key = output.GetHashCode();
        lock (_sendLock)
        {
            if (!_serial.TryGetValue(key, out var port) || !port.IsOpen)
            {
                port?.Dispose();
                var portName = (output.Target ?? "").Trim();
                port = OpenPort(portName);
                _serial[key] = port;
                _logger.Info($"[Lighting] serial DMX aberto {portName} @{baud} mode={(enttec ? "enttec-pro" : "raw-open")}");
            }
            // Se baud/modo mudou (troca de perfil), recria a porta.
            if (port.BaudRate != baud || port.StopBits != stopBits)
            {
                try { port.Dispose(); } catch { }
                var portName = (output.Target ?? "").Trim();
                port = OpenPort(portName);
                _serial[key] = port;
                _logger.Info($"[Lighting] serial DMX reaberto {portName} @{baud} mode={(enttec ? "enttec-pro" : "raw-open")}");
            }

            // Garante RTS/DTR limpos tambem em portas reaproveitadas.
            try { port.DtrEnable = false; port.RtsEnable = false; } catch { }

            if (enttec)
            {
                port.Write(payload, 0, payload.Length);
            }
            else
            {
                // Raw DMX512: break (>=88us) + MAB (>=8us) + start code + 512 canais.
                // Windows da BreakState com resolucao grossa (~1ms); dentro da spec.
                try
                {
                    port.BreakState = true; Thread.Sleep(1);
                    port.BreakState = false; Thread.Sleep(1);
                }
                catch
                {
                    if (!_breakWarned)
                    {
                        _breakWarned = true;
                        _logger.Warn("[Lighting] SerialPort.BreakState falhou: o driver pode nao gerar break DMX (SL3000/Open DMX).");
                    }
                }
                port.Write(payload, 0, payload.Length);
            }
        }
        _framesSent++;
    }

    public static string[] ListComPorts()
    {
        try { return SerialPort.GetPortNames().OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToArray(); }
        catch { return Array.Empty<string>(); }
    }
}
