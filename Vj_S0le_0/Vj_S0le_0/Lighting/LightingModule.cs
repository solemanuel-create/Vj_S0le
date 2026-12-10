using System;
using System.Collections.Generic;
using System.IO.Ports;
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
    private double _master = 1.0;
    private int _framesSent;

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
                    case "serial": SendSerial(output); break;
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
        var frame = new byte[DmxProtocol.UniverseSize + 1]; // start code 0x00 + 512ch
        frame[0] = 0x00;
        var snap = Snapshot(uni);
        Array.Copy(snap, 0, frame, 1, DmxProtocol.UniverseSize);
        var key = output.GetHashCode();
        lock (_sendLock)
        {
            if (!_serial.TryGetValue(key, out var port) || !port.IsOpen)
            {
                port?.Dispose();
                port = new SerialPort((output.Target ?? "").Trim(), 250000);
                port.Open();
                _serial[key] = port;
                _logger.Info($"[Lighting] serial DMX aberto {output.Target} @250000");
            }
            port.Write(frame, 0, frame.Length);
        }
        _framesSent++;
    }
}
