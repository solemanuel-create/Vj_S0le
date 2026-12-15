using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO.Ports;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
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
    /// <summary>Universos suavizados (attack/release) — o que vai p/ saida.
    /// Separado de _universes (alvo vivo dos patches) p/ nao contaminar
    /// GetChannel/testes e manter a suavizacao so na iluminacao.</summary>
    private readonly float[][] _smoothed;
    private bool _smoothInit;
    /// <summary>Canais escritos pela sonda no frame anterior — zerados quando
    /// a sonda expira para nao deixar canais nao patchados travados.</summary>
    private readonly List<(int Uni, int Ch)> _probeFootprint = new();
    private readonly Dictionary<int, OutputState> _senderStates = new();
    private readonly HashSet<int> _seenOutputKeys = new();
    private readonly List<int> _pruneOutputKeys = new();
    private volatile SenderFrame? _senderFrame;
    private readonly ManualResetEventSlim _senderWake = new(false);
    private Thread? _senderThread;
    private volatile bool _senderStop;
    private bool _senderActive;
    private readonly byte[] _cid;
    private readonly byte[] _sacnName;
    private byte _sacnSeq;

    private bool _blackout;
    private bool _breakWarned;
    private double _master = 1.0;
    private double _sensitivity = 1.0;
    /// <summary>Bandas LOW/MID/HI calculadas localmente (densidade
    /// normalizada) — separacao limpa sem tocar as bandas dos shaders.</summary>
    private readonly float[] _musicBands = new float[3];
    private readonly float[] _bandScratch = new float[3];
    /// <summary>Nivel geral da iluminacao (fonte audio.slow) — soma
    /// ponderada das bandas LOW/MID/HI ja suavizadas, com attack/release
    /// curtos para o dimmer pulsar no ritmo do grave. NAO usa o Envelope
    /// do AudioModule (release ~2s, feito p/ shaders — isolamento).</summary>
    private float _slowLevel;
    private int _framesSent;
    private ProbeState? _probe;
    private readonly Dictionary<int, DateTimeOffset> _pixelNextSend = new();
    private readonly List<(int Uni, int Ch)> _addChannels = new();
    private readonly HashSet<(int Uni, int Ch)> _addChannelSet = new();

    /// <summary>Sonda temporaria para descobrir endereco fisico na mesa.</summary>
    private readonly record struct ProbeState(int Universe, int Start, int Channels, DateTimeOffset Until);

    /// <summary>Frame imutavel publicado pelo render thread para a thread de saida DMX.</summary>
    private sealed class SenderFrame
    {
        public bool Enabled;
        public OutputSnapshot[] Outputs = Array.Empty<OutputSnapshot>();
        /// <summary>Universos ja com master/blackout aplicados; null = nao copiado neste frame.</summary>
        public byte[][] Universes = Array.Empty<byte[]>();
    }

    private sealed class OutputSnapshot
    {
        public int Key;
        public string Protocol = "";
        public string Target = "";
        public int SourceUniverse;
        public int Address;
        public bool Multicast;
        public double Fps = 40.0;
        public bool Enabled = true;

        public static OutputSnapshot From(LightingOutput output, int key) => new()
        {
            Key = key,
            Protocol = (output.Protocol ?? "").Trim().ToLowerInvariant(),
            Target = (output.Target ?? "").Trim(),
            SourceUniverse = output.SourceUniverse,
            Address = output.Address,
            Multicast = output.Multicast,
            Fps = double.IsFinite(output.Fps) ? output.Fps : 40.0,
            Enabled = output.Enabled
        };
    }

    /// <summary>Estado de saida pertencente exclusivamente a thread DMX.</summary>
    private sealed class OutputState
    {
        public string Protocol = "";
        public string Target = "";
        public int SourceUniverse;
        public int Address;
        public bool Multicast;
        public DateTimeOffset NextSend;
        public UdpClient? Udp;
        public SerialPort? Serial;

        // So protocolo+destino definem a conexao: trocar universo/endereco/fps
        // nao pode derrubar a porta COM/cliente UDP aberta.
        public bool Matches(OutputSnapshot output) =>
            Protocol == output.Protocol
            && Target == output.Target;

        public void CopyConnection(OutputSnapshot output)
        {
            Protocol = output.Protocol;
            Target = output.Target;
            SourceUniverse = output.SourceUniverse;
            Address = output.Address;
            Multicast = output.Multicast;
        }

        public void DisposeResources()
        {
            try { Udp?.Dispose(); } catch { }
            try { Serial?.Dispose(); } catch { }
            Udp = null;
            Serial = null;
        }
    }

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
        _smoothed = new float[DmxProtocol.MaxAppUniverses][];
        for (var i = 0; i < _universes.Length; i++)
        {
            _universes[i] = new byte[DmxProtocol.UniverseSize];
            _smoothed[i] = new float[DmxProtocol.UniverseSize];
        }
        _cid = new byte[16];
        new Random().NextBytes(_cid);
        _sacnName = DmxProtocol.SacnSourceName("Vj_S0le_0");
    }

    /// <summary>
    /// Receptor de DMX de outra mesa (QLC+/GrandMA/Lumikit SHOW). Exposto
    /// para a subjanela (status do link, monitor de universo) e para a
    /// fonte "dmx.in" dos patches.
    /// </summary>
    public DmxInput DmxInput { get; } = new();

    /// <summary>
    /// Aplica (ou reaplica) o receptor de entrada. Idempotente: so
    /// reinicia os sockets quando protocolo/portas mudam.
    /// </summary>
    public void ApplyDmxInput()
    {
        try
        {
            DmxInput.Apply(Settings.DmxInput);
            var s = Settings.DmxInput;
            if (s.Enabled)
                _logger.Info($"[Lighting] DMX IN ligado: {s.Protocol} univ={s.Universe} artPort={s.ArtNetPort} sacnPort={s.SacnPort}");
        }
        catch (Exception ex)
        {
            Health = ModuleHealth.Degraded;
            LastError = $"dmx-in: {ex.Message}";
            _logger.Warn($"[Lighting] DMX IN falhou: {ex.Message}");
        }
    }

    public LightingSettings Settings => _project.Current.Lighting;
    public bool Blackout => _blackout;
    public int FramesSent => _framesSent;

    /// <summary>Le um canal do universo do app (0..511) — p/ UI/smoke.
    /// Retorna o ALVO dos patches (pre-suavizacao).</summary>
    public int GetChannel(int universe, int channel01)
        => _universes[Math.Clamp(universe, 0, _universes.Length - 1)][Math.Clamp(channel01 - 1, 0, DmxProtocol.UniverseSize - 1)];

    /// <summary>Valor suavizado que seria enviado (pos master/blackout) —
    /// p/ UI/testes verificarem o fade real da saida.</summary>
    public int GetOutputChannel(int universe, int channel01)
    {
        var u = Math.Clamp(universe, 0, _universes.Length - 1);
        var c = Math.Clamp(channel01 - 1, 0, DmxProtocol.UniverseSize - 1);
        var scale = _blackout ? 0.0 : _master;
        return (int)Math.Clamp(Math.Round(_smoothed[u][c] * scale), 0, 255);
    }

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
            Settings.Fixtures ??= new List<LightingFixture>();
            Settings.DmxInput ??= new DmxInputSettings();
            if (_render != null)
                _render.ProgramFramesReady += OnProgramFrame;
            _senderStop = false;
            _senderThread = new Thread(SenderLoop)
            {
                IsBackground = true,
                Name = "Lighting-DMX"
            };
            _senderThread.Start();
            // Receptor de mesa externa: so liga se o projeto pedir.
            ApplyDmxInput();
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
        if (!Settings.Enabled)
        {
            if (_senderActive)
            {
                PublishSenderFrame(false);
                _senderActive = false;
            }
            return;
        }
        _master = Math.Clamp(Settings.Master, 0.0, 1.0);
        _sensitivity = Math.Clamp(Settings.Sensitivity, 0.0, 4.0);
        UpdateMusicBands(deltaTime);

        // Canais alvo de patches aditivos sao zerados no inicio do frame:
        // a mistura e' recomputada do zero (base dos patches replace +
        // todas as contribuicoes "add"), nunca acumula entre Updates.
        _addChannels.Clear();
        _addChannelSet.Clear();
        foreach (var patch in Settings.Patches)
        {
            if (patch is null || !patch.Enabled || !IsAdditive(patch)) continue;
            var uni = Math.Clamp(patch.Universe, 0, _universes.Length - 1);
            var ch = Math.Clamp(patch.Channel, 1, DmxProtocol.UniverseSize) - 1;
            if (_addChannelSet.Add((uni, ch))) _addChannels.Add((uni, ch));
        }
        foreach (var (uni, ch) in _addChannels) _universes[uni][ch] = 0;

        // Resíduo da sonda: canais do bloco anterior que não têm patch
        // voltam a 0 — sem isso ficavam travados no último valor escrito.
        foreach (var (uni, ch) in _probeFootprint) _universes[uni][ch] = 0;
        _probeFootprint.Clear();

        // Fase 1 — patches "replace" (default): ultimo patch vence.
        foreach (var patch in Settings.Patches)
        {
            if (patch is null || !patch.Enabled || IsAdditive(patch)) continue;
            WritePatch(patch);
        }
        // Fase 2 — patches "add": somam sobre a base do frame (replace ou 0).
        foreach (var patch in Settings.Patches)
        {
            if (patch is null || !patch.Enabled || !IsAdditive(patch)) continue;
            var raw = SampleSource(patch.Source, patch);
            var value = LightingMath.Remap(raw, patch.InMin, patch.InMax, patch.OutMin, patch.OutMax);
            var uni = Math.Clamp(patch.Universe, 0, _universes.Length - 1);
            var ch = Math.Clamp(patch.Channel, 1, DmxProtocol.UniverseSize) - 1;
            _universes[uni][ch] = (byte)Math.Clamp(_universes[uni][ch] + value, 0, 255);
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
                    _probeFootprint.Add((uni, ch));
                }
            }
        }

        ApplyOutputSmoothing(deltaTime);

        var outputs = Settings.Outputs;
        var anyEnabled = outputs != null && outputs.Any(o => o is { Enabled: true });
        if (anyEnabled)
        {
            _senderActive = true;
            PublishSenderFrame(true);
        }
        else if (_senderActive)
        {
            PublishSenderFrame(false);
            _senderActive = false;
        }
    }

    public void Render() { }

    public void Shutdown()
    {
        if (_render != null)
            _render.ProgramFramesReady -= OnProgramFrame;
        _senderStop = true;
        _senderWake.Set();
        var thread = _senderThread;
        if (thread != null && thread.IsAlive && !thread.Join(1000))
            _logger.Warn("[Lighting] sender thread did not stop in 1s");
        foreach (var state in _senderStates.Values) state.DisposeResources();
        _senderStates.Clear();
        // Receptor de mesa externa: fecha sockets (nada de porta presa).
        try { DmxInput.Dispose(); } catch { }
    }

    // ---------- fontes ----------

    private static bool IsAdditive(LightingPatch patch)
        => string.Equals(patch.Combine, "add", StringComparison.OrdinalIgnoreCase);

    private void WritePatch(LightingPatch patch)
    {
        var raw = SampleSource(patch.Source, patch);
        var value = LightingMath.Remap(raw, patch.InMin, patch.InMax, patch.OutMin, patch.OutMax);
        var uni = Math.Clamp(patch.Universe, 0, _universes.Length - 1);
        var ch = Math.Clamp(patch.Channel, 1, DmxProtocol.UniverseSize) - 1;
        _universes[uni][ch] = (byte)value;
    }

    private float SampleSource(string? source, LightingPatch patch)
    {        switch ((source ?? "const").Trim().ToLowerInvariant())
        {
            case "const":
            case "manual":
                return (float)Math.Clamp(patch.Value, 0.0, 1.0);
            case "audio.low": return _musicBands[0] * (float)_sensitivity;
            case "audio.mid": return _musicBands[1] * (float)_sensitivity;
            case "audio.high": return _musicBands[2] * (float)_sensitivity;
            case "audio.level": return (_audio?.Envelope ?? 0f) * (float)_sensitivity;
            case "audio.slow": return _slowLevel * (float)_sensitivity;
            case "audio.onset": return (_audio?.OnsetPulse ?? 0f) * (float)_sensitivity;
            case "audio.peak": return (_audio?.Peak ?? 0f) * (float)_sensitivity;
            case "tracking.presence": return (_tracking?.Presence ?? 0f) * (float)_sensitivity;
            case "tracking.motion": return (_tracking?.Motion ?? 0f) * (float)_sensitivity;
            case "tracking.cx": return (_tracking?.CenterX ?? 0.5f) * (float)_sensitivity;
            case "tracking.cy": return (_tracking?.CenterY ?? 0.5f) * (float)_sensitivity;
            case "scene":
                var count = _scenes?.SceneCount ?? 0;
                return count > 0 ? (float)(_scenes!.ActiveSceneIndex + 1) / count : 0f;
            case var src when src.StartsWith("dmx.in", StringComparison.Ordinal):
                // Link de controle: valor recebido da mesa externa (QLC+/
                // GrandMA). Formato "dmx.in" (espelha o canal de destino) ou
                // "dmx.in.<universio>.<canal>" (0-based universo, 1-based
                // canal). O valor vem em 0..255: o patch usa in_min=0,
                // in_max=255, out_min=0, out_max=255 para passar 1:1.
                var (inUni, inCh) = ParseDmxInRef(src, patch);
                return DmxInput.GetChannel(inUni, inCh);
            default:
                return 0f;
        }
    }

    /// <summary>
    /// Resolve a referencia de canal de entrada "dmx.in[.universio.canal]".
    /// Sem indices explicitos espelha o canal de destino do patch.
    /// </summary>
    internal static (int Universe, int Channel) ParseDmxInRef(string source, LightingPatch patch)
    {
        var s = (source ?? "dmx.in").Trim().ToLowerInvariant();
        var parts = s.Split('.', StringSplitOptions.RemoveEmptyEntries);
        // parts[0] = "dmx", parts[1] = "in"
        if (parts.Length >= 4 &&
            int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var u) &&
            int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out var c))
            return (Math.Clamp(u, 0, DmxProtocol.MaxAppUniverses - 1),
                    Math.Clamp(c, 1, DmxProtocol.UniverseSize));
        return (Math.Clamp(patch?.Universe ?? 0, 0, DmxProtocol.MaxAppUniverses - 1),
                Math.Clamp(patch?.Channel ?? 1, 1, DmxProtocol.UniverseSize));
    }

    /// <summary>
    /// Fade attack/release por canal na saida DMX — referencia: DMX
    /// Smoothing das fixtures Aputure/Creamsource e "dimmer delay" ETC.
    /// So a iluminacao e' suavizada; as fontes (audio/tracking) ficam
    /// intocadas — isolamento video x luz. Attack e' mais rapido que o
    /// release para o LED "responder" ao beat sem tremular.
    /// </summary>
    private void ApplyOutputSmoothing(double deltaTime)
    {
        var s = Math.Clamp(Settings.Smoothing, 0.0, 0.95);
        var dt = Math.Max(0.0, deltaTime);
        if (!_smoothInit || s <= 0.001 || dt <= 0)
        {
            for (var u = 0; u < _universes.Length; u++)
                for (var i = 0; i < DmxProtocol.UniverseSize; i++)
                    _smoothed[u][i] = _universes[u][i];
            _smoothInit = true;
            return;
        }

        // stretch 1x (s=0) .. ~19x (s=0.95): taus curtos no base, longos no max.
        // Release ~0,17s no SMOOTH=0,7: o ultimo elo da cadeia tambem
        // fica ritmico — o DMX "segue" a nota em vez de suavizar o ritmo.
        // Attack continua curto; o expo por canal ainda evita flicker.
        var stretch = 1.0 + s * 19.0;
        var attackTau = 0.006 * stretch;
        var releaseTau = 0.012 * stretch;
        for (var u = 0; u < _universes.Length; u++)
        {
            var tgt = _universes[u];
            var cur = _smoothed[u];
            for (var i = 0; i < DmxProtocol.UniverseSize; i++)
            {
                var t = tgt[i];
                var c = cur[i];
                if (c == t) continue;
                var tau = t > c ? attackTau : releaseTau;
                var a = 1.0 - Math.Exp(-dt / tau);
                cur[i] = (float)(c + (t - c) * a);
            }
        }
    }

    /// <summary>Recalcula as bandas LOW/MID/HI do audio com densidade
    /// normalizada (ver LightingBandAnalyzer) e suaviza por deltaTime —
    /// attack/release exponencial em segundos, consistente em qualquer
    /// FPS (o smoothing por frame variava com a taxa de render).
    /// Roda na render thread junto do Update; custo ~3×N bins.</summary>
    private void UpdateMusicBands(double deltaTime)
    {
        var dt = Math.Max(0.0, deltaTime);
        var audio = _audio;
        var spec = audio?.Spectrum;

        if (spec == null || spec.Length == 0 || audio!.SampleRate <= 0 || audio.FftSize <= 0)
        {
            for (var i = 0; i < _musicBands.Length; i++)
                _musicBands[i] = (float)SmoothToward(_musicBands[i], 0.0, dt, 0.15, 0.6);
            // Sem espectro: o nivel de iluminacao tambem decai — LED apaga.
            _slowLevel = (float)SmoothToward(_slowLevel, 0.0, dt, 0.06, 0.20);
            return;
        }
        LightingBandAnalyzer.Compute(spec, audio.SampleRate, audio.FftSize, _bandScratch);
        // Bandas: attack ~0,07s e release ~0,20s — a cor "morde" o
        // transiente do baixo e solta junto com o decay da nota (ritmo).
        for (var i = 0; i < _musicBands.Length; i++)
            _musicBands[i] = (float)SmoothToward(_musicBands[i], _bandScratch[i], dt, 0.07, 0.20);

        // Nivel geral da iluminacao (fonte audio.slow): soma ponderada das
        // bandas JA suavizadas — grave pesa mais porque e' ele que marca o
        // ritmo. NAO usa AudioModule.Envelope: aquele release (~2s) existe
        // para os shaders e e' intocavel (isolamento video x luz). Assim o
        // dimmer e as cores pulsarem juntos, no mesmo clock das bandas.
        var lvl = _musicBands[0] * 0.5f + _musicBands[1] * 0.3f + _musicBands[2] * 0.2f;
        _slowLevel = (float)SmoothToward(_slowLevel, lvl, dt, 0.06, 0.20);
    }

    /// <summary>Suavizacao exponencial attack/release por tempo (segundos).</summary>
    private static double SmoothToward(double cur, double target, double dt,
        double attackTau, double releaseTau)
    {
        var tau = target > cur ? attackTau : releaseTau;
        var a = 1.0 - Math.Exp(-dt / tau);
        return cur + (target - cur) * a;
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
            if (_pixelNextSend.TryGetValue(key, out var next) && now < next) continue;
            _pixelNextSend[key] = now + interval;
            PixelMapPacker.Pack(bgra, w, h, map.Width, map.Height, map.FlipV,
                _universes, Math.Clamp(map.Universe, 0, _universes.Length - 1), _universes.Length);
        }
    }

    // ---------- saida (thread DMX dedicada) ----------

    /// <summary>
    /// Publica o estado vivo dos universos + os outputs habilitados para a
    /// thread de saida. Chamado no render thread: copia só os universos
    /// usados por outputs ligados e ja aplica master/blackout, entao a thread
    /// DMX nunca toca nos buffers vivos do video.
    /// </summary>
    private void PublishSenderFrame(bool enabled)
    {
        OutputSnapshot[] outputs = Array.Empty<OutputSnapshot>();
        byte[][] universes = Array.Empty<byte[]>();

        if (enabled)
        {
            var list = Settings.Outputs;
            if (list != null && list.Count > 0)
            {
                var snaps = new List<OutputSnapshot>(list.Count);
                var needed = new bool[_universes.Length];
                for (var i = 0; i < list.Count; i++)
                {
                    var output = list[i];
                    if (output is null) continue;
                    var snap = OutputSnapshot.From(output, i);
                    snaps.Add(snap);
                    if (snap.Enabled)
                        needed[Math.Clamp(snap.SourceUniverse, 0, _universes.Length - 1)] = true;
                }
                outputs = snaps.ToArray();
                if (outputs.Length > 0)
                {
                    universes = new byte[_universes.Length][];
                    for (var u = 0; u < universes.Length; u++)
                        if (needed[u]) universes[u] = SnapshotUniverse(u);
                }
            }
        }

        _senderFrame = new SenderFrame
        {
            Enabled = enabled,
            Outputs = outputs,
            Universes = universes
        };
        _senderWake.Set();
    }

    /// <summary>Copia um universo aplicando master + blackout (render thread).</summary>
    private byte[] SnapshotUniverse(int sourceUniverse)
    {
        var src = _smoothed[Math.Clamp(sourceUniverse, 0, _smoothed.Length - 1)];
        var dst = new byte[DmxProtocol.UniverseSize];
        var scale = _blackout ? 0.0 : _master;
        for (var i = 0; i < DmxProtocol.UniverseSize; i++)
            dst[i] = (byte)Math.Clamp(Math.Round(src[i] * scale), 0, 255);
        return dst;
    }

    /// <summary>
    /// Loop dedicado de saida DMX. Referencias: QLC+ rework "DMX USB plugin
    /// asynchronous transmission" e Open Lighting ThreadedUsbSender — I/O
    /// serial/USB bloqueante nao pode rodar na thread de engine/UI.
    /// </summary>
    private void SenderLoop()
    {
        while (!_senderStop)
        {
            var waitMs = 1000;
            try
            {
                waitMs = SendDueOutputs();
            }
            catch (Exception ex)
            {
                _logger.Error("[Lighting] sender loop failed", ex);
                waitMs = 250;
            }
            if (waitMs < 0) waitMs = 1000;
            _senderWake.Wait(waitMs);
            _senderWake.Reset();
        }
    }

    /// <summary>Envia os outputs vencidos; retorna ms ate o proximo vencimento (-1 = idle).</summary>
    private int SendDueOutputs()
    {
        var frame = _senderFrame;
        if (frame == null || !frame.Enabled || frame.Outputs.Length == 0) return -1;

        var nextMs = int.MaxValue;
        _seenOutputKeys.Clear();
        foreach (var output in frame.Outputs)
        {
            _seenOutputKeys.Add(output.Key);
            if (!output.Enabled) continue;

            var state = GetOutputState(output.Key);
            var now = DateTimeOffset.UtcNow;
            if (!state.Matches(output))
            {
                state.DisposeResources();
                state.CopyConnection(output);
                state.NextSend = now;
            }

            var intervalMs = 1000.0 / Math.Clamp(output.Fps, 1.0, 60.0);
            if (now < state.NextSend)
            {
                nextMs = Math.Min(nextMs, Math.Max(1, (int)Math.Ceiling((state.NextSend - now).TotalMilliseconds)));
                continue;
            }

            var dmx = output.SourceUniverse >= 0 && output.SourceUniverse < frame.Universes.Length
                ? frame.Universes[output.SourceUniverse]
                : null;
            if (dmx == null || dmx.Length != DmxProtocol.UniverseSize) continue;

            try
            {
                SendOutput(output, state, dmx);
                state.NextSend = now.AddMilliseconds(intervalMs);
                Interlocked.Increment(ref _framesSent);
            }
            catch (Exception ex)
            {
                // Descarta cliente/porta — a proxima tentativa recria.
                state.DisposeResources();
                state.NextSend = now.AddMilliseconds(intervalMs);
                Health = ModuleHealth.Degraded;
                LastError = $"{output.Protocol}: {ex.Message}";
                _logger.Warn($"[Lighting] send {output.Protocol} falhou: {ex.Message}");
            }
        }

        // Remove estados de outputs apagados do projeto (so quando ha frame ativo).
        _pruneOutputKeys.Clear();
        foreach (var key in _senderStates.Keys)
            if (!_seenOutputKeys.Contains(key)) _pruneOutputKeys.Add(key);
        foreach (var key in _pruneOutputKeys)
            if (_senderStates.Remove(key, out var dead)) dead.DisposeResources();

        return nextMs == int.MaxValue ? -1 : nextMs;
    }

    private OutputState GetOutputState(int key)
    {
        if (!_senderStates.TryGetValue(key, out var state))
        {
            state = new OutputState();
            _senderStates[key] = state;
        }
        return state;
    }

    private void SendOutput(OutputSnapshot output, OutputState state, byte[] dmx)
    {
        switch (output.Protocol)
        {
            case "artnet": SendArtNet(output, state, dmx); break;
            case "sacn": SendSacn(output, state, dmx); break;
            case "serial":
            case "serial_raw":
            case "raw":
            case "enttec_pro":
            case "enttec":
            case "sl3000":
            case "lumikit":
            case "lumikit_pro2_rdm":
                SendSerial(output, state, dmx); break;
            default:
                _logger.Warn($"[Lighting] protocolo desconhecido '{output.Protocol}' (output ignorado)");
                break;
        }
    }

    private IPEndPoint ResolveTarget(string protocol, string target, int address, bool multicast, int port)
    {
        var t = (target ?? "").Trim();
        if (string.IsNullOrEmpty(t))
            t = protocol == "sacn" && multicast
                ? new IPAddress(DmxProtocol.SacnMulticastAddress(address)).ToString()
                : "255.255.255.255";
        return new IPEndPoint(IPAddress.Parse(t), port);
    }

    private void SendArtNet(OutputSnapshot output, OutputState state, byte[] dmx)
    {
        var packet = DmxProtocol.BuildArtNetPacket(dmx, output.Address);
        var ep = ResolveTarget(output.Protocol, output.Target, output.Address, output.Multicast, DmxProtocol.ArtNetPort);
        state.Udp ??= new UdpClient { EnableBroadcast = true };
        state.Udp.Send(packet, packet.Length, ep);
    }

    private void SendSacn(OutputSnapshot output, OutputState state, byte[] dmx)
    {
        var packet = DmxProtocol.BuildSacnPacket(dmx, output.Address,
            _cid, _sacnName, _sacnSeq++);
        var ep = ResolveTarget(output.Protocol, output.Target, output.Address, output.Multicast, DmxProtocol.SacnPort);
        state.Udp ??= new UdpClient();
        state.Udp.Send(packet, packet.Length, ep);
    }

    private void SendSerial(OutputSnapshot output, OutputState state, byte[] dmx)
    {
        var proto = output.Protocol;
        var enttec = proto is "enttec_pro" or "enttec" or "sl3000" or "lumikit" or "lumikit_pro2_rdm";
        var payload = enttec ? DmxProtocol.BuildEnttecDmxPacket(dmx) : DmxProtocol.BuildRawDmxFrame(dmx);

        // Referencias (ver REFERENCES.md): SL3000/Sourlight declara compatibilidade
        // com Enttec Open DMX = serial cru 250000 8N2 + break/MAB. O frame
        // 0x7E/6/.../0xE7 e exclusivo do DMX USB Pro (Lumikit/generic Pro).
        var baud = enttec ? 115200 : 250000;
        var stopBits = enttec ? StopBits.One : StopBits.Two; // raw DMX: 8N2
        var portName = output.Target;

        SerialPort OpenPort(string name)
        {
            var p = new SerialPort(name, baud, Parity.None, 8, stopBits)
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

        var port = state.Serial;
        if (port == null || !port.IsOpen
            || !string.Equals(port.PortName, portName, StringComparison.OrdinalIgnoreCase)
            || port.BaudRate != baud || port.StopBits != stopBits)
        {
            try { port?.Dispose(); } catch { }
            port = OpenPort(portName);
            state.Serial = port;
            _logger.Info($"[Lighting] serial DMX aberto {portName} @{baud} mode={(enttec ? "enttec-pro" : "raw-open")}");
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

    public static string[] ListComPorts()
    {
        try { return SerialPort.GetPortNames().OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToArray(); }
        catch { return Array.Empty<string>(); }
    }
}
