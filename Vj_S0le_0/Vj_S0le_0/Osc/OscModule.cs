using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Vj_S0le_0.Audio;
using Vj_S0le_0.Cinema;
using Vj_S0le_0.Core;
using Vj_S0le_0.Generative;
using Vj_S0le_0.Project;
using Vj_S0le_0.Scenes;
using Vj_S0le_0.Tracking;

namespace Vj_S0le_0.Osc;

/// <summary>
/// Ponte OSC (Fase 19 — interoperabilidade): envia os sinais vivos do app
/// (áudio, tracking, cena, generative, transporte do cinema) como mensagens
/// OSC 1.0 para TouchDesigner/Ableton/Resolume/Blender/etc., e recebe
/// comandos OSC para controlar o app.
///
/// Endereços de saída (throttle por osc.out_hz, default 30):
///   /vj/audio/level|low|mid|high|peak|onset|bpm|rms|centroid|pitch  (f)
///   /vj/tracking/presence|motion|cx|cy|hand_l|hand_r|blobs         (f)
///   /vj/scene/index|count (i), /vj/scene/name (s, só na troca)
///   /vj/gen/enabled (i), /vj/gen/mode (s, só na troca)
///   /vj/cinema/playing (i)
///
/// Comandos de entrada são despachados via <see cref="CommandHandler"/> —
/// o shell liga aos módulos reais (scene.switch, gen.mode, transporte).
/// </summary>
public sealed class OscModule : IModule
{
    private readonly ProjectModule _project;
    private readonly ILogger _logger;
    private readonly AudioModule? _audio;
    private readonly TrackingModule? _tracking;
    private readonly SceneModule? _scenes;
    private readonly GenerativeModule? _generative;
    private readonly CinemaModule? _cinema;

    private readonly OscTimeQueue _scheduled = new();
    private UdpClient? _tx;
    private IPEndPoint? _txEnd;
    private string _txKey = "";
    private UdpClient? _rx;
    private CancellationTokenSource? _rxCts;
    private Thread? _rxThread;
    private volatile bool _stop;
    private double _accum;
    private string _lastGenMode = "";
    private int _lastGenEnabled = -1;
    private int _lastSceneIndex = -1;
    private string _lastSceneName = "";

    public OscModule(ProjectModule project, ILogger logger,
        AudioModule? audio = null, TrackingModule? tracking = null,
        SceneModule? scenes = null, GenerativeModule? generative = null,
        CinemaModule? cinema = null)
    {
        _project = project;
        _logger = logger;
        _audio = audio;
        _tracking = tracking;
        _scenes = scenes;
        _generative = generative;
        _cinema = cinema;
    }

    public OscSettings Settings => _project.Current.Osc;

    public int TxCount { get; private set; }
    public int RxCount { get; private set; }
    public string LastRxAddress { get; private set; } = "";
    public string LastRxInfo { get; private set; } = "";
    public string? LastErrorDetail { get; private set; }

    /// <summary>Despachante de comandos OSC de entrada — o shell implementa
    /// o roteamento (scene/gen/cinema). Retorna true se consumiu.</summary>
    public Func<string, IReadOnlyList<object>, bool>? CommandHandler { get; set; }

    /// <summary>Sinais extras somente-leitura registrados pelo shell
    /// (piano/mapping/wall — Fase 19 P1-6). Cada entrada vira um float
    /// /endereco no tick de saída; exceções do provider sao engolidas para
    /// nao derrubar o tick.</summary>
    public List<(string Address, Func<float> Read)> ExtraFloatSignals { get; } = new();

    /// <summary>Processa um comando recebido (público p/ testes e para o
    /// handler do shell reutilizar o mesmo caminho do socket).</summary>
    public bool Dispatch(string address, IReadOnlyList<object> args)
    {
        RxCount++;
        LastRxAddress = address ?? "";
        LastRxInfo = DescribeArgs(args);
        try
        {
            var handled = CommandHandler?.Invoke(LastRxAddress, args) == true;
            if (!handled)
                _logger.Info($"[OSC] rx {LastRxAddress} {LastRxInfo} (sem handler)");
            return handled;
        }
        catch (Exception ex)
        {
            _logger.Warn($"[OSC] command handler falhou em '{LastRxAddress}': {ex.Message}");
            return false;
        }
    }

    private static string DescribeArgs(IReadOnlyList<object> args)
    {
        if (args == null || args.Count == 0) return "";
        var sb = new StringBuilder();
        foreach (var a in args)
        {
            if (sb.Length > 0) sb.Append(' ');
            sb.Append(a switch
            {
                float f => f.ToString("0.###", CultureInfo.InvariantCulture),
                double d => d.ToString("0.###", CultureInfo.InvariantCulture),
                _ => a?.ToString() ?? "null"
            });
        }
        return sb.ToString();
    }

    public string Name => "Osc";
    public ModuleHealth Health { get; private set; } = ModuleHealth.Healthy;
    public string? LastError { get; private set; }

    public void Initialize()
    {
        try
        {
            Settings.OutHz = Math.Clamp(Settings.OutHz, 1.0, 60.0);
            if (Settings.InPort < 0 || Settings.InPort > 65535) Settings.InPort = 9001;
            if (Settings.OutPort < 0 || Settings.OutPort > 65535) Settings.OutPort = 9000;
            _logger.Info($"[OSC] ready enabled={Settings.Enabled} out={Settings.OutHost}:{Settings.OutPort}@{Settings.OutHz:0}Hz in=:{Settings.InPort}");
        }
        catch (Exception ex)
        {
            Health = ModuleHealth.Faulted;
            LastError = ex.Message;
            _logger.Error("[OSC] initialize failed", ex);
        }
    }

    public void Update(double deltaTime)
    {
        if (Health == ModuleHealth.Faulted) return;
        var s = Settings;
        if (!s.Enabled) { _scheduled.Clear(); return; }
        foreach (var message in _scheduled.TakeDue(DateTimeOffset.UtcNow))
            Dispatch(message.Address, message.Args);

        // ---- entrada: sobe o listener sob demanda (porta pode ter mudado)
        EnsureReceiver(s);

        // ---- saída: sinais vivos em osc.out_hz
        if (!s.OutEnabled) return;
        _accum += Math.Max(0, deltaTime);
        var interval = 1.0 / Math.Clamp(s.OutHz, 1.0, 60.0);
        if (_accum < interval) return;
        _accum = 0;
        SendSignals(s);
    }

    public void Render() { }

    public void Shutdown()
    {
        _stop = true;
        _scheduled.Clear();
        try { _rxCts?.Cancel(); } catch { }
        try { _rx?.Dispose(); } catch { }
        try { _tx?.Dispose(); } catch { }
        _rx = null; _tx = null; _rxThread = null;
        _logger.Info($"[OSC] shutdown tx={TxCount} rx={RxCount}");
    }

    // ---------- entrada ----------

    private void EnsureReceiver(OscSettings s)
    {
        if (s.InPort <= 0) return;
        if (_rx != null) return;
        try
        {
            _rx = new UdpClient(s.InPort);
            _rxCts = new CancellationTokenSource();
            _stop = false;
            _rxThread = new Thread(ReceiveLoop) { IsBackground = true, Name = "OscIn" };
            _rxThread.Start();
            _logger.Info($"[OSC] listening udp :{s.InPort}");
        }
        catch (Exception ex)
        {
            Health = ModuleHealth.Degraded;
            LastError = $"osc in :{s.InPort}: {ex.Message}";
            try { _rx?.Dispose(); } catch { }
            _rx = null;
            _logger.Warn($"[OSC] bind :{s.InPort} falhou: {ex.Message}");
        }
    }

    private async void ReceiveLoop()
    {
        var rx = _rx;
        var ct = _rxCts?.Token ?? CancellationToken.None;
        if (rx == null) return;
        while (!_stop && !ct.IsCancellationRequested)
        {
            try
            {
                var result = await rx.ReceiveAsync().WaitAsync(ct).ConfigureAwait(false);
                if (!Settings.Enabled) continue;
                var now = DateTimeOffset.UtcNow;
                foreach (var item in OscTimedPacket.Decode(result.Buffer, now))
                {
                    if (item.DueUtc is { } due && due > now)
                    {
                        if (!_scheduled.Enqueue(item.Message, due))
                            _logger.Warn("[OSC] fila de horários cheia; mensagem descartada");
                    }
                    else Dispatch(item.Message.Address, item.Message.Args);
                }
            }
            catch (OperationCanceledException) { break; }
            catch (ObjectDisposedException) { break; }
            catch (Exception ex)
            {
                if (!_stop) _logger.Warn($"[OSC] receive error: {ex.Message}");
            }
        }
    }

    /// <summary>Reabre o listener quando a porta muda (chamado pela UI).</summary>
    public void RestartReceiver()
    {
        try { _rx?.Dispose(); } catch { }
        _rx = null;
        EnsureReceiver(Settings);
    }

    // ---------- saída ----------

    private void EnsureTx(OscSettings s)
    {
        var host = string.IsNullOrWhiteSpace(s.OutHost) ? "127.0.0.1" : s.OutHost.Trim();
        var key = $"{host}:{s.OutPort}";
        if (key == _txKey && _tx != null) return;
        try { _tx?.Dispose(); } catch { }
        _txEnd = new IPEndPoint(IPAddress.Parse(host), Math.Clamp(s.OutPort, 1, 65535));
        _tx = new UdpClient();
        _txKey = key;
        _logger.Info($"[OSC] tx -> {key}");
    }

    private void SendSignals(OscSettings s)
    {
        EnsureTx(s);
        var tx = _tx;
        var end = _txEnd;
        if (tx == null || end == null) return;

        // outbox: com osc.timetag o tick inteiro sai num #bundle OSC 1.1
        // (timetag NTP ~1 s no futuro); sem ele, cada mensagem vai solta.
        var outbox = new List<OscMessage>();
        void F(string addr, float v) => outbox.Add(OscMessage.Float(addr, v));

        var a = _audio;
        if (a != null)
        {
            F("/vj/audio/level", a.Envelope);
            F("/vj/audio/low", a.LowBand);
            F("/vj/audio/mid", a.MidBand);
            F("/vj/audio/high", a.HighBand);
            F("/vj/audio/peak", a.Peak);
            F("/vj/audio/onset", a.OnsetPulse);
            F("/vj/audio/bpm", (float)a.Bpm);
            F("/vj/audio/rms", a.Rms);
            F("/vj/audio/centroid", a.Centroid);
            F("/vj/audio/pitch", a.PitchHz);
        }
        var t = _tracking;
        if (t != null)
        {
            F("/vj/tracking/presence", t.Presence);
            F("/vj/tracking/motion", t.Motion);
            F("/vj/tracking/cx", t.CenterX);
            F("/vj/tracking/cy", t.CenterY);
            F("/vj/tracking/hand_l", t.HandLeftUp);
            F("/vj/tracking/hand_r", t.HandRightUp);
            F("/vj/tracking/blobs", t.BlobCount);
            // Fase 21 — barramento de sinais da silhueta (envelopes):
            var bus = t.Bus;
            F("/vj/signal/energy", bus.EnergyE.Value);
            F("/vj/signal/density", bus.DensityE.Value);
            F("/vj/signal/speed", bus.SpeedE.Value);
            F("/vj/signal/coherence", bus.CoherenceE.Value);
            F("/vj/signal/ambient", bus.AmbientE.Value);
            for (var zi = 0; zi < Tracking.SignalBusCore.Zones; zi++)
                F($"/vj/signal/zone{zi}", bus.ZoneE[zi].Value);
        }
        var sc = _scenes;
        if (sc != null)
        {
            outbox.Add(OscMessage.Int("/vj/scene/index", sc.ActiveSceneIndex));
            outbox.Add(OscMessage.Int("/vj/scene/count", sc.SceneCount));
            var idx = Math.Clamp(sc.ActiveSceneIndex, 0, Math.Max(0, sc.SceneCount - 1));
            var name = sc.SceneCount > 0 ? (_project.Current.Scenes[idx].Name ?? "") : "";
            if (idx != _lastSceneIndex || name != _lastSceneName)
            {
                _lastSceneIndex = idx; _lastSceneName = name;
                outbox.Add(OscMessage.Str("/vj/scene/name", name));
            }
        }
        var g = _generative;
        if (g != null)
        {
            var en = g.Enabled ? 1 : 0;
            if (en != _lastGenEnabled)
            {
                _lastGenEnabled = en;
                outbox.Add(OscMessage.Int("/vj/gen/enabled", en));
            }
            if (g.Mode != _lastGenMode)
            {
                _lastGenMode = g.Mode;
                outbox.Add(OscMessage.Str("/vj/gen/mode", g.Mode));
            }
        }
        var c = _cinema;
        if (c != null)
            F("/vj/cinema/playing", c.Playing ? 1f : 0f);
        // Sinais extras do shell (piano/mapping/wall) — leitura isolada.
        foreach (var (addr, read) in ExtraFloatSignals)
        {
            float v;
            try { v = read(); } catch { continue; }
            F(addr, v);
        }

        if (outbox.Count == 0) return;
        if (s.Timetag)
        {
            // OSC 1.1: um #bundle por tick, timetag ~1 s no futuro — o
            // destinatario (TouchDesigner OSC In CHOP etc.) executa no
            // timestamp, nao no recebimento do pacote.
            var bundle = new OscBundle();
            bundle.Messages.AddRange(outbox);
            var payload = bundle.EncodeTimetag(DateTime.UtcNow.AddSeconds(1.0));
            try
            {
                tx.Send(payload, payload.Length, end);
                TxCount += outbox.Count;
            }
            catch (Exception ex)
            {
                Health = ModuleHealth.Degraded;
                LastError = $"osc tx bundle: {ex.Message}";
                LastErrorDetail = ex.Message;
                _logger.Warn($"[OSC] send bundle falhou: {ex.Message}");
                HandleTxError();
            }
            return;
        }
        foreach (var m in outbox) Send(tx, end, m);
    }

    private void Send(UdpClient tx, IPEndPoint end, OscMessage msg)
    {
        try
        {
            var data = msg.Encode();
            tx.Send(data, data.Length, end);
            TxCount++;
        }
        catch (Exception ex)
        {
            Health = ModuleHealth.Degraded;
            LastError = $"osc tx: {ex.Message}";
            LastErrorDetail = ex.Message;
            _logger.Warn($"[OSC] send falhou ({msg.Address}): {ex.Message}");
            HandleTxError();
        }
    }

    private void HandleTxError()
    {
        try { _tx?.Dispose(); } catch { }
        _tx = null; _txKey = "";
    }
}
