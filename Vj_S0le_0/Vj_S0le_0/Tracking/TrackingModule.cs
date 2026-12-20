using System;
using System.Collections.Generic;
using System.IO.MemoryMappedFiles;
using System.Threading;
using Vj_S0le_0.Core;
using Vj_S0le_0.Kinect;
using Vj_S0le_0.Media;
using Vj_S0le_0.Midi;
using Vj_S0le_0.Project;

namespace Vj_S0le_0.Tracking;

/// <summary>
/// Fase 14 - Videodança. Módulo opcional: quando desligado, sinais neutros.
/// Fontes: "kinect_skeleton" (bridge Kinect v1, joints), "webcam_motion"
/// (frame-diff em baixa resolução sobre a câmera do palco — mesmo princípio
/// do blob tracking do TouchDesigner/PianoModule, sem OpenCV) e
/// "kinect_depth" (Fase 17: sinais absolutos de proximidade do stream
/// kinect:* já aberto na cena — rawdepth codifica 400–4000mm em luma).
/// Sinais normalizados alimentam uniforms u_tracking_* e, opcionalmente,
/// CCs MIDI (presence/motion/handL/handR -> CC 20-23).
/// </summary>
public sealed class TrackingModule : IModule
{
    /// <summary>Resolução da grade de análise webcam_motion (mesma ordem do PianoModule: 160x120; aqui menor para custo).</summary>
    public const int MotionWidth = 80;
    public const int MotionHeight = 60;
    private const double WebcamTickSeconds = 1.0 / 15.0;
    private const double MidiSendSeconds = 1.0 / 10.0;

    private readonly ProjectModule _project;
    private readonly ILogger _logger;
    private readonly KinectModule _kinect;
    private readonly MediaModule _media;
    private readonly MidiModule? _midi;
    private long _lastFrame = -1;
    private float _prevCx;
    private float _prevCy;
    private float _smoothedMotion;
    private float _smoothedPresence;
    private float _smoothedCx = 0.5f;
    private float _smoothedCy = 0.5f;
    private float _smoothedHandL;
    private float _smoothedHandR;

    // webcam_motion state
    private readonly byte[] _grey = new byte[MotionWidth * MotionHeight];
    private readonly BlobTrackerCore _blobCore = new(MotionWidth, MotionHeight);
    private readonly DepthSignalCore _depthCore = new(MotionWidth, MotionHeight);
    /// <summary>Fase 21 — barramento de sinais da silhueta (Ctrl-v-0):
    /// energia/densidade/velocidade/coerência/ambiente + zonas 3×2, cada um
    /// com envelope próprio. Alimenta uniforms u_sig_*, CCs MIDI 24-34 e OSC.</summary>
    private readonly SignalBusCore _bus = new();
    private readonly SignalItem[] _busItems = new SignalItem[BlobTrackerCore.MaxBlobs];
    private double _frameDt;
    private IMediaSource? _depthSource;
    private bool _webcamResolveFailed;
    private IMediaSource? _source;
    private byte[]? _lastPixels;
    private byte[]? _injected;
    private int _injectW, _injectH;
    private bool _injectedMode;
    private int _injectedEmptyTicks;
    private double _tickAccum;
    private double _midiAccum;
    private int[]? _lastMidiVals;

    // hand_osc (Fase 24): landmarks MediaPipe chegando via OSC /vj/hand/lm
    // na thread OscIn — guardados como referência imutável e lidos no Update.
    private float[]? _handFlat;
    private long _handStampMs;
    private long _lastHandSeenMs;
    private float _smoothedTipLX, _smoothedTipLY, _smoothedTipRX, _smoothedTipRY;
    private float _smoothedPinchL, _smoothedPinchR;
    private float _smoothedAngL, _smoothedAngR;
    // Gesto "punho" direcional: mao DIR = proximo shader/modo, mao ESQ =
    // anterior (Fase 24.3). ~300ms fechado + cooldown 1,5s.
    private double _fistMsL, _fistMsR;
    private long _gestureCooldownUntil;
    private int _gestureDir;
    // Gesto "girar a mao" (Fase 24.4): roll pulso->metacarpal medio sai da
    // baseline capturada quando a mao aparece; >~46° por ~120ms dispara o
    // ciclo (ESQ=anterior, DIR=proximo — mesma convencao do punho). Rearma
    // ao voltar a <~20° da baseline.
    private float _rollBaseL = float.NaN, _rollBaseR = float.NaN;
    private bool _rollArmedL = true, _rollArmedR = true;
    private double _rollMsL, _rollMsR;
    // Fase 24.3 — dados visuais por dedo p/ overlay GL: esqueleto completo
    // (21 landmarks mao, espaco GL y-up) e satelites dos dedos 1..3
    // (medio/anelar/minimo — o indicador ja' tem o retangulo principal).
    private readonly float[] _skelL = new float[HandLandmarkCore.LandmarkCount * 2];
    private readonly float[] _skelR = new float[HandLandmarkCore.LandmarkCount * 2];
    private readonly float[] _satL = new float[9];   // dedos 1..3: x,y,ang
    private readonly float[] _satR = new float[9];
    private bool _skelLValid, _skelRValid;
    private int _satMaskL, _satMaskR;

    // hand_osc frame forwarding: o app é dono da câmera (webcam:* já é
    // single-owner via MediaModule — a mesma fonte alimenta layers de
    // câmera). O sidecar Python NÃO abre a webcam (UVC é exclusivo): ele
    // lê frames prontos do MemoryMappedFile Local\VjSoleHandFrames —
    // header 16B (magic 'HSF1', w, h, seq int32) + payload BGR.
    // Fase 24.6: 320x240 -> 640x480 — a 320x240 o MediaPipe perdia a 2ª
    // mão (mãos pequenas/distantes); 640x480 melhora o recall de 2 mãos
    // com custo CPU equivalente (o downsample lê cada pixel da fonte 1x
    // independente da resolução de saída).
    private const int HandFwW = 640;
    private const int HandFwH = 480;
    private const int HandFwPayload = HandFwW * HandFwH * 3;
    private const int HandFwHeader = 16;
    // Nome versionado com as dimensoes: um mmap stale de outra resolucao
    // (processo antigo ainda vivo) tem tamanho diferente e o Windows nega
    // o open com WinError 5 — com o sufixo, versoes mistas nunca colidem.
    private const string HandFwMapName = @"Local\VjSoleHandFrames_640x480";
    private const double HandFwInterval = 1.0 / 30.0;
    private MemoryMappedFile? _handFwMmf;
    private MemoryMappedViewAccessor? _handFwView;
    private IMediaSource? _handFwSource;
    private byte[]? _handFwLastPixels;
    private bool _handFwFailed;
    private int _handFwSeq;
    private bool _handFwWarned;
    private int _fingerLogTick;
    private double _handFwAccum;
    private readonly byte[] _handFwBgr = new byte[HandFwPayload];

    public TrackingModule(ProjectModule project, ILogger logger, KinectModule kinect,
        MediaModule media, MidiModule? midi = null)
    {
        _project = project;
        _logger = logger;
        _kinect = kinect;
        _media = media ?? throw new ArgumentNullException(nameof(media));
        _midi = midi;
    }

    public TrackingSettings Settings => _project.Current.Tracking;
    public bool Enabled => Settings.Enabled;
    public string Source => (Settings.Source ?? "kinect_skeleton").Trim().ToLowerInvariant();

    // Normalized signals (0..1). Neutral defaults.
    public float Presence { get; private set; }
    public float Motion { get; private set; }
    public float CenterX { get; private set; } = 0.5f;
    public float CenterY { get; private set; } = 0.5f;
    public float HandLeftUp { get; private set; }
    public float HandRightUp { get; private set; }
    public string Status { get; private set; } = "off";
    public long Frames { get; private set; }
    /// <summary>Blobs detectados no último frame webcam_motion (0 nas demais fontes).</summary>
    public int BlobCount { get; private set; }
    /// <summary>Fase 21 — barramento de sinais (envelopes prontos p/ consumo).</summary>
    /// <summary>Depth texture is available only for a raw-depth stream or injected test frame.</summary>
    public bool HasDepthTexture => Enabled && Source == "kinect_depth" && Status == "kinect_depth:tracking"
        && _depthCore.HasFrame && (_injectedMode || (_depthSource != null
            && KinectMediaSource.ParseMode(_depthSource.Uri) == "rawdepth"));
    public int DepthTextureWidth => _depthCore.Width;
    public int DepthTextureHeight => _depthCore.Height;
    public long DepthTextureRevision => _depthCore.Revision;
    public bool CopyDepthTexture(byte[] destination) => HasDepthTexture && _depthCore.CopyProximityBottomUp(destination);

    public SignalBusCore Bus => _bus;

    public string Name => "Tracking";
    public ModuleHealth Health { get; private set; } = ModuleHealth.Healthy;
    public string? LastError { get; private set; }

    public void Initialize()
    {
        try
        {
            ResetSignals();
            _logger.Info($"[Tracking] ready enabled={Enabled} source={Source} (neutral when off)");
        }
        catch (Exception ex)
        {
            Health = ModuleHealth.Faulted;
            LastError = ex.Message;
            _logger.Error("[Tracking] initialize failed", ex);
        }
    }

    public void Update(double deltaTime)
    {
        _frameDt = Math.Max(0, deltaTime);
        if (!Enabled)
        {
            if (Status != "off") ResetSignals();
            return;
        }

        switch (Source)
        {
            case "kinect_skeleton":
                UpdateFromKinectSkeleton();
                break;
            case "webcam_motion":
                UpdateFromWebcamMotion(deltaTime);
                break;
            case "kinect_depth":
                UpdateFromKinectDepth(deltaTime);
                break;
            case "synthetic":
                // Smoke/test: keep injected values (already smoothed).
                Status = "synthetic";
                break;
            case "hand_osc":
                UpdateFromHandOsc(deltaTime);
                break;
            default:
                Status = $"source-unavailable:{Source}";
                ApplySmoothed(0f, 0f, 0.5f, 0.5f, 0f, 0f);
                _bus.UpdateEmpty(_frameDt);
                break;
        }

        SendMidiIfDue(deltaTime);
    }

    private void UpdateFromKinectSkeleton()
    {
        var (joints, frame) = _kinect.GetJointsSnapshot();
        if (joints.Length == 0 || frame <= 0)
        {
            Status = _kinect.IsConnected ? "kinect:waiting-body" : "kinect:offline";
            ApplySmoothed(0f, 0f, 0.5f, 0.5f, 0f, 0f);
            _bus.UpdateEmpty(_frameDt);
            return;
        }

        if (frame == _lastFrame) { Status = "kinect:tracking"; return; }

        _lastFrame = frame;
        Frames++;

        // Kinect v1 ids: HipCenter=0, Spine=1, ShoulderCenter=2, Head=3,
        // ShoulderLeft=4, HandLeft=7, ShoulderRight=8, HandRight=11.
        bool hasHip = TryGet(joints, 0, out var hip);
        bool hasSpine = TryGet(joints, 1, out var spine);
        bool hasHead = TryGet(joints, 3, out var head);
        bool hasHandL = TryGet(joints, 7, out var handL);
        bool hasHandR = TryGet(joints, 11, out var handR);
        bool hasShoulderL = TryGet(joints, 4, out var shL);
        bool hasShoulderR = TryGet(joints, 8, out var shR);

        var center = hasSpine ? spine : (hasHip ? hip : joints[0]);
        // Normalize X/Y from typical Kinect skeleton space (meters, roughly -2.2..2.2 X, -1.2..1.2 Y)
        float cx = Clamp01((center.X + 2.2f) / 4.4f);
        float cy = Clamp01((center.Y + 1.2f) / 2.4f);
        float dx = cx - _prevCx;
        float dy = cy - _prevCy;
        float motion = Clamp01((float)Math.Sqrt(dx * dx + dy * dy) * 8f);
        _prevCx = cx; _prevCy = cy;

        float presence = 1f;
        float refYL = hasHead ? head.Y : (hasShoulderL ? shL.Y : center.Y + 0.2f);
        float refYR = hasHead ? head.Y : (hasShoulderR ? shR.Y : center.Y + 0.2f);
        float handLUp = hasHandL ? Clamp01((handL.Y - refYL + 0.1f) / 0.4f) : 0f;
        float handRUp = hasHandR ? Clamp01((handR.Y - refYR + 0.1f) / 0.4f) : 0f;

        ApplySmoothed(presence, motion, cx, cy, handLUp, handRUp);
        // Barramento (Fase 21): esqueleto vira um item de ocupação no
        // centróide do torso — aproximação deliberada (sem bounding box).
        _busItems[0] = new SignalItem { X = cx, Y = cy, Area = 0.15f };
        _bus.Update(_frameDt, presence, _busItems.AsSpan(0, 1), cx, cy, true);
        Status = "kinect:tracking";
    }

    // ---- webcam_motion: frame-diff em baixa resolução ---------------------
    // Mesmo princípio do blob tracking (TD Difference TOP / PianoModule):
    // downsample para grade pequena, absdiff contra o frame anterior,
    // energia por célula -> presença/movimento/centroide. Sem OpenCV.

    private void UpdateFromWebcamMotion(double deltaTime)
    {
        _tickAccum += Math.Max(0, deltaTime);
        if (_tickAccum < WebcamTickSeconds) return;
        _tickAccum = 0;

        byte[]? frame = null;
        var fw = 0;
        var fh = 0;

        if (_injected != null)
        {
            frame = _injected;
            fw = _injectW;
            fh = _injectH;
            _injected = null;
        }
        else if (!_injectedMode)
        {
            if (_source == null)
            {
                if (_webcamResolveFailed) { Status = "webcam:unavailable"; ApplySmoothed(0f,0f,0.5f,0.5f,0f,0f); _bus.UpdateEmpty(_frameDt); return; }
                var uri = ResolveWebcamUri();
                try { _source = _media.Resolve(uri); }
                catch (Exception ex)
                {
                    _source = null;
                    _webcamResolveFailed = true;
                    Health = ModuleHealth.Degraded;
                    LastError = ex.Message;
                    _logger.Error($"[Tracking] webcam resolve failed: {uri}", ex);
                }
            }
            if (_source is { State: MediaSourceState.Ready } src)
            {
                var pixels = src.PixelsBgra;
                if (pixels != null && !ReferenceEquals(pixels, _lastPixels))
                {
                    frame = pixels;
                    fw = src.Width;
                    fh = src.Height;
                    _lastPixels = pixels;
                }
            }
        }

        // Modo injeção (smoke/testes): sem frame novo, mantém os últimos
        // sinais e NUNCA resolve a câmera real — senão o smoke abriria o
        // device (e conflitaria com a webcam do palco). Auto-reset após ~2s
        // sem injeção para não travar o modo real se o app continuar aberto.
        if (frame == null && _injectedMode)
        {
            if (++_injectedEmptyTicks > 30)
            {
                _injectedMode = false;
                _injectedEmptyTicks = 0;
            }
            Status = _injectedMode ? "webcam:smoke" : "webcam:starting";
            return;
        }

        if (frame == null || fw <= 0 || fh <= 0)
        {
            Status = _source?.State == MediaSourceState.Ready ? "webcam:waiting-frame" : "webcam:starting";
            ApplySmoothed(0f, 0f, 0.5f, 0.5f, 0f, 0f);
            _bus.UpdateEmpty(_frameDt);
            return;
        }

        DownsampleToGrey(frame, fw, fh);
        var bf = _blobCore.Update(_grey);
        Frames++;
        BlobCount = bf.BlobCount;

        // Sinais derivados do núcleo de blobs (mesma semântica do diff-grid,
        // agora sobre máscara de componentes + fundo aprendido).
        float motionRaw = Clamp01((float)bf.DiffSum / (MotionWidth * MotionHeight * 255f) * 6f);
        float presenceRaw = Clamp01((float)bf.ChangedPixels / (MotionWidth * MotionHeight) * 4f);
        float cx = bf.ChangedPixels > 0 ? bf.CentroidX : 0.5f;
        float cy = bf.ChangedPixels > 0 ? bf.CentroidY : 0.5f;
        // "mãos" no modo webcam = energia nos quadrantes superiores E/D
        // (aproximação deliberada: sem esqueleto não há punho/cotovelo).
        float handScale = 1f / (MotionWidth * MotionHeight / 4f * 60f);
        float handL = Clamp01((float)bf.UpperLeftSum * handScale);
        float handR = Clamp01((float)bf.UpperRightSum * handScale);

        float dx = cx - _prevCx, dy = cy - _prevCy;
        _prevCx = cx; _prevCy = cy;
        // centroid já liso via ApplySmoothed; motion extra do deslocamento do centro
        float motion = Clamp01(motionRaw + (float)Math.Sqrt(dx * dx + dy * dy) * 2f);

        ApplySmoothed(presenceRaw, motion, cx, cy, handL, handR);
        // Barramento (Fase 21): blobs → itens de ocupação (mesma conta do
        // updateSignals do Ctrl-v-0); energia = fração de pixels mudados.
        var busN = Math.Min(bf.BlobCount, _busItems.Length);
        var invCount = 1f / (MotionWidth * MotionHeight);
        for (var i = 0; i < busN; i++)
        {
            var b = bf.Blobs[i];
            _busItems[i] = new SignalItem { X = b.X, Y = b.Y, Area = Math.Clamp(b.Area * invCount, 0f, 1f) };
        }
        _bus.Update(WebcamTickSeconds,
            Math.Clamp((float)bf.ChangedPixels * invCount, 0f, 1f),
            _busItems.AsSpan(0, busN), cx, cy, bf.ChangedPixels > 0);
        var newStatus = presenceRaw > 0.02f ? "webcam:motion" : "webcam:idle";
        if (newStatus != Status)
            _logger.Info($"[Tracking] {Status} -> {newStatus} p={Presence:F2} m={Motion:F2} b={BlobCount}");
        Status = newStatus;
    }

    // ---- kinect_depth: sinais absolutos do stream kinect:* ao vivo --------
    // Fase 17. Nunca abre hardware: reutiliza a fonte kinect:* que a cena já
    // resolveu (single-owner do SDK v1 — uma segunda Resolve abriria outro
    // bridge e disputaria o sensor/USB). Sem fonte kinect na cena = neutro.

    private void UpdateFromKinectDepth(double deltaTime)
    {
        _tickAccum += Math.Max(0, deltaTime);
        if (_tickAccum < WebcamTickSeconds) return;
        _tickAccum = 0;

        byte[]? frame = null;
        var fw = 0;
        var fh = 0;

        if (_injected != null)
        {
            frame = _injected;
            fw = _injectW;
            fh = _injectH;
            _injected = null;
        }
        else if (!_injectedMode)
        {
            var src = ResolveKinectDepthSource();
            _depthSource = src;
            if (src != null && src.PixelsBgra is { } px && px.Length > 0)
            {
                frame = px;
                fw = src.Width;
                fh = src.Height;
            }
        }

        // Mesmo contrato do webcam_motion: em modo injeção (smoke/testes) sem
        // frame novo mantém os últimos sinais e nunca resolve a câmera real.
        if (frame == null && _injectedMode)
        {
            if (++_injectedEmptyTicks > 30)
            {
                _injectedMode = false;
                _injectedEmptyTicks = 0;
            }
            Status = _injectedMode ? "kinect_depth:smoke" : "kinect_depth:starting";
            return;
        }

        if (frame == null || fw <= 0 || fh <= 0)
        {
            Status = _depthSource?.State == MediaSourceState.Ready
                ? "kinect_depth:waiting-frame"
                : "kinect_depth:no-source";
            ApplySmoothed(0f, 0f, 0.5f, 0.5f, 0f, 0f);
            _bus.UpdateEmpty(_frameDt);
            return;
        }

        var s = _depthCore.Update(frame, fw, fh);
        Frames++;
        BlobCount = 0;
        ApplySmoothed(s.Presence, s.Motion, s.CenterX, s.CenterY, s.HandLeftUp, s.HandRightUp);
        // Barramento (Fase 21): profundidade alimenta direto por zonas 3×2
        // (grade de retorno) — sem blobs, como no caminho buildDepth do
        // Ctrl-v-0. Densidade ≈ presença×3 (mesma escala do item-path).
        _bus.UpdateZones(WebcamTickSeconds, s.Presence, s.Presence * 3f,
            _depthCore.ZoneLevel, s.CenterX, s.CenterY, s.ValidCells > 0);
        Status = "kinect_depth:tracking";
    }

    /// <summary>Escolhe a fonte kinect:* viva na cena — prefere rawdepth
    /// (proximidade métrica), senão o primeiro stream pronto. Nunca chama
    /// Resolve: abrir uma segunda fonte kinect disputaria o sensor single-owner.</summary>
    private IMediaSource? ResolveKinectDepthSource()
    {
        IMediaSource? fallback = null;
        foreach (var s in _media.Sources.Values)
        {
            if (s.Uri == null ||
                !s.Uri.StartsWith("kinect:", StringComparison.OrdinalIgnoreCase))
                continue;
            if (s.State != MediaSourceState.Ready) continue;
            if (KinectMediaSource.ParseMode(s.Uri) == "rawdepth") return s;
            fallback ??= s;
        }
        return fallback;
    }

    private void DownsampleToGrey(byte[] pixels, int width, int height)
    {
        // Block-average BGRA -> grey (mesmo padrão do PianoModule.Analyze).
        if (width <= 0 || height <= 0 || pixels.Length < (long)width * height * 4) return;
        for (int y = 0; y < MotionHeight; y++)
        {
            int sy0 = y * height / MotionHeight;
            int sy1 = Math.Max(sy0 + 1, (y + 1) * height / MotionHeight);
            int row = y * MotionWidth;
            for (int x = 0; x < MotionWidth; x++)
            {
                int sx0 = x * width / MotionWidth;
                int sx1 = Math.Max(sx0 + 1, (x + 1) * width / MotionWidth);
                long sum = 0; int n = 0;
                for (int sy = sy0; sy < sy1 && sy < height; sy++)
                {
                    int srow = sy * width * 4;
                    for (int sx = sx0; sx < sx1 && sx < width; sx++)
                    {
                        int i = srow + sx * 4;
                        sum += (pixels[i + 2] * 2 + pixels[i + 1] * 3 + pixels[i]) / 6;
                        n++;
                    }
                }
                _grey[row + x] = (byte)(n > 0 ? sum / n : 0);
            }
        }
    }

    /// <summary>Which camera webcam_motion analyzes: persisted choice →
    /// first webcam/kinect layer of the project → default webcam.</summary>
    private string ResolveWebcamUri()
    {
        if (!string.IsNullOrWhiteSpace(Settings.Webcam)) return Settings.Webcam;
        try
        {
            var doc = _project.Current;
            if (doc.Scenes.Count > 0)
            {
                var active = Math.Clamp(doc.Settings.ActiveScene, 0, doc.Scenes.Count - 1);
                for (var pass = 0; pass < 2; pass++)
                {
                    for (var i = 0; i < doc.Scenes.Count; i++)
                    {
                        var idx = pass == 0 ? active : i;
                        if (pass == 1 && idx == active) continue;
                        foreach (var layer in doc.Scenes[idx].Layers)
                        {
                            if (!string.IsNullOrWhiteSpace(layer.MediaUri)
                                && (layer.MediaUri.StartsWith("webcam:", StringComparison.OrdinalIgnoreCase)
                                    || layer.MediaUri.StartsWith("kinect:", StringComparison.OrdinalIgnoreCase)))
                                return layer.MediaUri;
                        }
                    }
                }
            }
        }
        catch { /* fall through */ }
        return "webcam:default";
    }

    /// <summary>Chamado quando a câmera do palco muda (mesmo retarget do Piano).</summary>
    public void RetargetCamera(string? uri)
    {
        if (Source is not ("webcam_motion" or "kinect_depth")) return;
        _source = null;
        _lastPixels = null;
        _webcamResolveFailed = false;
        _injected = null;
        _injectedMode = false;
        _injectedEmptyTicks = 0;
        _blobCore.Reset();
        _depthCore.Reset();
        _depthSource = null;
        ResetSignals();
        _logger.Info($"[Tracking] webcam retarget uri='{uri ?? "auto"}'");
    }

    // ---- hand_osc: landmarks MediaPipe via OSC ---------------------------
    // O sidecar tools/handtrack/hand_track_osc.py abre a câmera (HD User
    // Facing primeiro; Kinect depois) e envia /vj/hand/lm a ~30 Hz na porta
    // OSC in. Aqui só consumimos: presença/movimento/centroide/mãos/blobs
    // alimentam os mesmos uniforms u_tracking_* de sempre — todos os shaders
    // reagem sem nenhuma edição. Os extras de dedo viram u_finger_*.

    /// <summary>Frame máximo sem pacote OSC novo antes de considerar a mão
    /// perdida (sidecar travou/câmera tampada).</summary>
    private const long HandStaleMs = 750;

    /// <summary>Fase 24.7b — hold de presença: o MediaPipe oscila
    /// 0<->1 mão a cada ~2 s em condições limítrofes (mão pequena, perto
    /// do limite do frame, oclusão). Convenção TouchDesigner (Lag CHOP):
    /// segurar a última pose por ~250 ms cobre dropouts curtos sem
    /// "piscar" a esfera; mão que sai de vez some após a janela.</summary>
    private const long HandHoldMs = 250;

    /// <summary>Chamado pela thread OscIn quando chega /vj/hand/lm.
    /// Barato: parse + troca de referência; a matemática fica no Update.</summary>
    public void SetHandFrame(IReadOnlyList<object> args)
    {
        var flat = HandLandmarkCore.TryParse(args);
        if (flat == null) return;
        // Fase 24.5 — tracking.mirror: espelha X na ingestão (selfieMode do
        // MediaPipe) para o tracking inteiro casar com prévia espelhada.
        if (Settings.Mirror) HandLandmarkCore.MirrorX(flat);
        Interlocked.Exchange(ref _handFlat, flat);
        _handStampMs = Environment.TickCount64;
    }

    /// <summary>Fonte de câmera que o hand tracking consome (a mesma do
    /// frame forwarding — HD User Facing). O RenderModule usa para o
    /// snapshot u_finger_video: o vídeo da câmera de tracking dentro dos
    /// retângulos de dedo, independente da última layer desenhada.
    /// Null até a fonte resolver ou se o forwarding falhou.</summary>
    public IMediaSource? HandCameraSource =>
        Source == "hand_osc" && !_handFwFailed ? _handFwSource : null;

    public void UpdateFromHandOsc(double deltaTime)
    {
        UpdateHandFrameForward(deltaTime);
        var flat = Interlocked.CompareExchange(ref _handFlat, null, null);
        var age = Environment.TickCount64 - _handStampMs;
        var fresh = flat != null && _handStampMs != 0 && age <= HandStaleMs;
        if (!fresh)
        {
            FingerOnLeft = FingerOnRight = false;
            ApplySmoothed(0f, 0f, 0.5f, 0.5f, 0f, 0f);
            _bus.UpdateEmpty(_frameDt);
            var st = flat == null ? "hand_osc:waiting" : "hand_osc:stale";
            if (st != Status)
                _logger.Info($"[Tracking] {Status} -> {st}");
            Status = st;
            return;
        }

        var s = HandLandmarkCore.Compute(flat);
        // Hold de presença (ver HandHoldMs): frame com 0 mãos dentro da
        // janela mantém o estado anterior — não atualiza FingerOn,
        // esqueleto, gestos nem status.
        if (s.HandCount == 0)
        {
            if (Environment.TickCount64 - _lastHandSeenMs <= HandHoldMs)
                return;
        }
        else _lastHandSeenMs = Environment.TickCount64;
        FingerOnLeft = s.HasLeft;
        FingerOnRight = s.HasRight;
        Frames++;
        BlobCount = s.BlobCount;

        float dx = s.CenterX - _prevCx, dy = s.CenterY - _prevCy;
        _prevCx = s.CenterX; _prevCy = s.CenterY;
        var motion = Math.Clamp((float)Math.Sqrt(dx * dx + dy * dy) * 8f, 0f, 1f);

        ApplySmoothed(s.Presence, motion, s.CenterX, s.CenterY, s.HandLeft, s.HandRight);
        // Pontas dos dedos (k=0.72 — Fase 24.3: resposta mais agil que os
        // 0.6 anteriores; o smoothing global de settings nao cobre estes).
        const float k = 0.72f;
        _smoothedTipLX = Lerp(_smoothedTipLX, s.TipLX, k);
        _smoothedTipLY = Lerp(_smoothedTipLY, s.TipLY, k);
        _smoothedTipRX = Lerp(_smoothedTipRX, s.TipRX, k);
        _smoothedTipRY = Lerp(_smoothedTipRY, s.TipRY, k);
        _smoothedPinchL = Lerp(_smoothedPinchL, s.PinchLeft, k);
        _smoothedPinchR = Lerp(_smoothedPinchR, s.PinchRight, k);
        _smoothedAngL = Lerp(_smoothedAngL, s.IndexAngleL, k);
        _smoothedAngR = Lerp(_smoothedAngR, s.IndexAngleR, k);

        // Cache visual: esqueleto 21 lm + satelites dos dedos 1..3.
        CacheHandVisuals(flat, s.HasLeft, 3, _skelL, _satL, ref _skelLValid, ref _satMaskL, s.ExtMaskLeft);
        CacheHandVisuals(flat, s.HasRight, 3 + HandLandmarkCore.ArgsPerHand, _skelR, _satR, ref _skelRValid, ref _satMaskR, s.ExtMaskRight);

        // Gesto punho direcional: DIR = proximo, ESQ = anterior. ~300ms.
        var fistL = s.HasLeft && s.ExtLeft == 0;
        var fistR = s.HasRight && s.ExtRight == 0;
        _fistMsL = fistL ? _fistMsL + deltaTime * 1000.0 : 0;
        _fistMsR = fistR ? _fistMsR + deltaTime * 1000.0 : 0;
        if (Environment.TickCount64 > _gestureCooldownUntil)
        {
            if (_fistMsR > 300)
            {
                _gestureDir = 1;
                _gestureCooldownUntil = Environment.TickCount64 + 1500;
                _fistMsR = 0;
                _logger.Info("[Tracking] gesture: fist R -> next");
            }
            else if (_fistMsL > 300)
            {
                _gestureDir = -1;
                _gestureCooldownUntil = Environment.TickCount64 + 1500;
                _fistMsL = 0;
                _logger.Info("[Tracking] gesture: fist L -> prev");
            }
        }

        // Gesto roll (girar a mao) — mesmo barramento de _gestureDir.
        UpdateRollSide(s.HasLeft, 3, ref _rollBaseL, ref _rollArmedL, ref _rollMsL, -1, flat);
        UpdateRollSide(s.HasRight, 3 + HandLandmarkCore.ArgsPerHand, ref _rollBaseR, ref _rollArmedR, ref _rollMsR, 1, flat);

        // Barramento: centro de palma combinado como item de ocupação
        // (mesma aproximação do esqueleto kinect — sem bounding box).
        if (s.Presence > 0f)
        {
            _busItems[0] = new SignalItem { X = s.CenterX, Y = s.CenterY, Area = 0.15f };
            _bus.Update(_frameDt, s.Presence, _busItems.AsSpan(0, 1), s.CenterX, s.CenterY, true);
        }
        else _bus.UpdateEmpty(_frameDt);

        var newStatus = $"hand_osc:{s.HandCount}hand";
        if (newStatus != Status)
            _logger.Info($"[Tracking] {Status} -> {newStatus} p={Presence:F2} m={Motion:F2} b={BlobCount}");
        Status = newStatus;
        if ((FingerOnLeft || FingerOnRight) && _fingerLogTick++ % 60 == 0)
            _logger.Info($"[Tracking] finger L=({FingerTipLX:F2},{FingerTipLY:F2}) on={FingerOnLeft} " +
                         $"R=({FingerTipRX:F2},{FingerTipRY:F2}) on={FingerOnRight} pinch=({FingerPinchLeftSm:F2},{FingerPinchRightSm:F2})");
    }

    // ---- frame forwarding p/ o sidecar (app dono da câmera) ---------------

    private void UpdateHandFrameForward(double deltaTime)
    {
        if (_handFwFailed) return;
        _handFwAccum += Math.Max(0, deltaTime);
        if (_handFwAccum < HandFwInterval) return;
        _handFwAccum = 0;
        try
        {
            if (_handFwSource == null)
            {
                _handFwSource = _media.Resolve(ResolveWebcamUri());
                _handFwLastPixels = null;
                _logger.Info($"[Tracking] hand fw source={_handFwSource?.Uri} state={_handFwSource?.State}");
            }
            if (_handFwSource is not { State: MediaSourceState.Ready } src
                || src.PixelsBgra is not { } px || px.Length == 0)
            {
                if (!_handFwWarned && _handFwSource?.State == MediaSourceState.Ready
                    && _handFwSource.PixelsBgra == null)
                {
                    _handFwWarned = true;
                    _logger.Warn($"[Tracking] hand fw: fonte '{_handFwSource.Uri}' Ready mas PixelsBgra null");
                }
                return;
            }
            if (ReferenceEquals(px, _handFwLastPixels)) return;
            _handFwLastPixels = px;
            DownsampleBgraToBgr(px, src.Width, src.Height, _handFwBgr);
            var view = EnsureHandFwView();
            if (view == null) return;
            view.Write(0, 0x31465348);          // 'HSF1' little-endian
            view.Write(4, HandFwW);
            view.Write(8, HandFwH);
            view.Write(12, ++_handFwSeq);
            view.WriteArray(HandFwHeader, _handFwBgr, 0, HandFwPayload);
        }
        catch (Exception ex)
        {
            _handFwFailed = true;
            _logger.Warn($"[Tracking] hand frame forward failed: {ex.Message}");
        }
    }

    private MemoryMappedViewAccessor? EnsureHandFwView()
    {
        if (_handFwView != null) return _handFwView;
        _handFwMmf = MemoryMappedFile.CreateOrOpen(HandFwMapName,
            HandFwHeader + HandFwPayload);
        _handFwView = _handFwMmf.CreateViewAccessor(0,
            HandFwHeader + HandFwPayload, MemoryMappedFileAccess.ReadWrite);
        _logger.Info("[Tracking] hand frame mmap ready Local\\VjSoleHandFrames");
        return _handFwView;
    }

    /// <summary>BGRA -> BGR 640x480 por média de blocos (mesmo padrão do
    /// DownsampleToGrey, mas mantendo cor para o MediaPipe).</summary>
    private static void DownsampleBgraToBgr(byte[] px, int w, int h, byte[] dst)
    {
        if (w <= 0 || h <= 0 || px.Length < (long)w * h * 4) return;
        for (var y = 0; y < HandFwH; y++)
        {
            var sy0 = y * h / HandFwH;
            var sy1 = Math.Max(sy0 + 1, (y + 1) * h / HandFwH);
            for (var x = 0; x < HandFwW; x++)
            {
                var sx0 = x * w / HandFwW;
                var sx1 = Math.Max(sx0 + 1, (x + 1) * w / HandFwW);
                long b = 0, g = 0, r = 0; var n = 0;
                for (var sy = sy0; sy < sy1 && sy < h; sy++)
                {
                    var srow = sy * w * 4;
                    for (var sx = sx0; sx < sx1 && sx < w; sx++)
                    {
                        var i = srow + sx * 4;
                        b += px[i]; g += px[i + 1]; r += px[i + 2]; n++;
                    }
                }
                var o = (y * HandFwW + x) * 3;
                dst[o] = (byte)(b / n);
                dst[o + 1] = (byte)(g / n);
                dst[o + 2] = (byte)(r / n);
            }
        }
    }

    /// <summary>Ponta do indicador ESQ (espaço GL, y para cima). Uso com
    /// FingerOnLeft — coordenada inválida quando a mão não está presente.</summary>
    public float FingerTipLX => _smoothedTipLX;
    public float FingerTipLY => _smoothedTipLY;
    public float FingerTipRX => _smoothedTipRX;
    public float FingerTipRY => _smoothedTipRY;
    public float FingerPinchLeftSm => _smoothedPinchL;
    public float FingerPinchRightSm => _smoothedPinchR;
    public float FingerAngleLeft => _smoothedAngL;
    public float FingerAngleRight => _smoothedAngR;

    /// <summary>Consome o pulso do gesto punho/roll: +1 = proximo (mao DIR),
    /// -1 = anterior (mao ESQ), 0 = nenhum. Uma vez por disparo.</summary>
    public int ConsumeCycleGesture()
    {
        var d = _gestureDir;
        _gestureDir = 0;
        return d;
    }

    /// <summary>Fase 24.4 — pinça polegar↔indicador vira controle de escala:
    /// mão neutra/aberta = 1.0× (nada muda), pinça progressiva aproxima de
    /// 2.0×. Multiplica u_scale nos .fs e no generativo. Sem mão = 1.0.</summary>
    public float FingerScaleFactor
    {
        get
        {
            if (!FingerOnLeft && !FingerOnRight) return 1f;
            var pinch = Math.Max(FingerOnLeft ? _smoothedPinchL : 0f,
                                 FingerOnRight ? _smoothedPinchR : 0f);
            return 1f + Math.Clamp(pinch, 0f, 1f);
        }
    }

    /// <summary>Detecta o gesto "girar" de um lado: captura a baseline de
    /// roll na entrada da mão e dispara quando o ângulo se afasta o bastante
    /// (com histerese de rearme). dir: -1 ESQ (anterior), +1 DIR (próximo).</summary>
    private void UpdateRollSide(bool present, int off, ref float rollBase, ref bool armed,
        ref double rollMs, int dir, ReadOnlySpan<float> flat)
    {
        if (!present)
        {
            rollBase = float.NaN; armed = true; rollMs = 0;
            return;
        }
        var roll = HandLandmarkCore.RollAngle(flat, off);
        if (float.IsNaN(rollBase)) { rollBase = roll; return; }
        var ad = MathF.Abs(AngDiff(roll, rollBase));
        if (!armed)
        {
            if (ad < 0.35f) armed = true;
            rollMs = 0;
            return;
        }
        if (ad > 0.8f)
        {
            rollMs += _frameDt * 1000.0;
            if (rollMs > 120 && Environment.TickCount64 > _gestureCooldownUntil)
            {
                _gestureDir = dir;
                _gestureCooldownUntil = Environment.TickCount64 + 1500;
                armed = false;
                rollMs = 0;
                _logger.Info($"[Tracking] gesture: roll {(dir > 0 ? "R" : "L")} -> {(dir > 0 ? "next" : "prev")}");
            }
        }
        else rollMs = 0;
    }

    private static float AngDiff(float a, float b)
    {
        var d = a - b;
        const float twoPi = MathF.PI * 2f;
        while (d > MathF.PI) d -= twoPi;
        while (d < -MathF.PI) d += twoPi;
        return d;
    }
    public bool FingerOnLeft { get; private set; }
    public bool FingerOnRight { get; private set; }

    /// <summary>Esqueleto da mao ESQ: 42 floats (21 landmarks × x,y em
    /// espaço GL, y para cima) ou null sem mao presente/stale. Consumido
    /// pelo overlay GL quando tracking.show_skeleton está ligado.</summary>
    public float[]? SkeletonLeft => _skelLValid ? _skelL : null;
    public float[]? SkeletonRight => _skelRValid ? _skelR : null;

    /// <summary>Satelites por dedo (Fase 24.3): 9 floats por mao — dedos
    /// 1..3 (medio, anelar, minimo) × (x, y, angulo rad y-up). O indicador
    /// fica de fora: já é o retângulo principal. SatelliteMask* diz quais
    /// dos 3 dedos estão estendidos (bit i = dedo i+1).</summary>
    public float[]? SatelliteTipsLeft => _skelLValid ? _satL : null;
    public float[]? SatelliteTipsRight => _skelRValid ? _satR : null;
    public int SatelliteMaskLeft => _skelLValid ? _satMaskL : 0;
    public int SatelliteMaskRight => _skelRValid ? _satMaskR : 0;

    /// <summary>Preenche esqueleto (21 lm GL) + satelites (dedos 1..3) de
    /// uma mão a partir do flat OSC. off = 3 (ESQ) ou 3+ArgsPerHand (DIR).</summary>
    private static void CacheHandVisuals(ReadOnlySpan<float> flat, bool present, int off,
        float[] skel, float[] sat, ref bool valid, ref int mask, int extMask)
    {
        if (!present)
        {
            valid = false; mask = 0;
            return;
        }
        valid = true;
        mask = 0;
        for (var lm = 0; lm < HandLandmarkCore.LandmarkCount; lm++)
        {
            skel[lm * 2] = flat[off + lm * 2];
            skel[lm * 2 + 1] = 1f - flat[off + lm * 2 + 1];
        }
        for (var f = 1; f <= 3; f++)
        {
            var si = (f - 1) * 3;
            HandLandmarkCore.FingerTipGL(flat, off, f, out var tx, out var ty);
            sat[si] = tx; sat[si + 1] = ty;
            sat[si + 2] = HandLandmarkCore.FingerAngle(flat, off, f);
            if (((extMask >> f) & 1) != 0) mask |= 1 << (f - 1);
        }
    }

    private void SendMidiIfDue(double deltaTime)
    {
        var ch = Settings.MidiChannel;
        if (ch < 0 || _midi == null || !_midi.OutputOpen) return;
        _midiAccum += Math.Max(0, deltaTime);
        if (_midiAccum < MidiSendSeconds) return;
        _midiAccum = 0;
        // CC 20-23: presença, movimento, mão esq., mão dir. (documentado no README)
        // CC 24-29: zonas 3×2 do barramento (Fase 21) · CC 30-34: energyE,
        // densityE, speedE, coherenceE, ambientE — o barramento inteiro sai
        // pelo mesmo canal, mesmo instante dos uniforms/OSC.
        var vals = new int[15];
        vals[0] = ToMidi(Presence); vals[1] = ToMidi(Motion);
        vals[2] = ToMidi(HandLeftUp); vals[3] = ToMidi(HandRightUp);
        for (var i = 0; i < SignalBusCore.Zones; i++) vals[4 + i] = ToMidi(_bus.ZoneE[i].Value);
        vals[10] = ToMidi(_bus.EnergyE.Value); vals[11] = ToMidi(_bus.DensityE.Value);
        vals[12] = ToMidi(_bus.SpeedE.Value); vals[13] = ToMidi(_bus.CoherenceE.Value);
        vals[14] = ToMidi(_bus.AmbientE.Value);
        if (_lastMidiVals != null && vals.AsSpan().SequenceEqual(_lastMidiVals)) return;
        _lastMidiVals = vals;
        for (var i = 0; i < vals.Length; i++)
            _midi.SendControlChange(ch, 20 + i, vals[i]);
    }

    private static int ToMidi(float v) => (int)Math.Clamp(Math.Round(v * 127f), 0, 127);

    private void ApplySmoothed(float presence, float motion, float cx, float cy, float handL, float handR)
    {
        float s = (float)Math.Clamp(Settings.Smoothing, 0, 0.95);
        _smoothedPresence = Lerp(_smoothedPresence, presence, 1 - s);
        _smoothedMotion = Lerp(_smoothedMotion, motion, 1 - s);
        _smoothedCx = Lerp(_smoothedCx, cx, 1 - s);
        _smoothedCy = Lerp(_smoothedCy, cy, 1 - s);
        _smoothedHandL = Lerp(_smoothedHandL, handL, 1 - s);
        _smoothedHandR = Lerp(_smoothedHandR, handR, 1 - s);
        Presence = _smoothedPresence;
        Motion = _smoothedMotion;
        CenterX = _smoothedCx;
        CenterY = _smoothedCy;
        HandLeftUp = _smoothedHandL;
        HandRightUp = _smoothedHandR;
    }

    private static bool TryGet(KinectSensorAccess.Joint[] joints, int id, out KinectSensorAccess.Joint joint)
    {
        for (int i = 0; i < joints.Length; i++)
            if (joints[i].Id == id) { joint = joints[i]; return true; }
        joint = default;
        return false;
    }

    private void ResetSignals()
    {
        Presence = Motion = HandLeftUp = HandRightUp = 0f;
        CenterX = CenterY = 0.5f;
        _smoothedPresence = _smoothedMotion = _smoothedHandL = _smoothedHandR = 0f;
        _smoothedCx = _smoothedCy = 0.5f;
        _prevCx = 0.5f; _prevCy = 0.5f;
        FingerOnLeft = FingerOnRight = false;
        _skelLValid = _skelRValid = false;
        _satMaskL = _satMaskR = 0;
        _fistMsL = _fistMsR = 0;
        _gestureDir = 0;
        _smoothedPinchL = _smoothedPinchR = 0f;
        _smoothedTipLX = _smoothedTipLY = _smoothedTipRX = _smoothedTipRY = 0.5f;
        _bus.Reset();
        BlobCount = 0;
        Status = Enabled ? "waiting" : "off";
    }

    public void Render() { }

    public void Shutdown()
    {
        ResetSignals();
        _logger.Info($"[Tracking] shutdown frames={Frames}");
    }

    /// <summary>Smoke/test hook: inject a synthetic skeleton frame (no hardware).</summary>
    public void InjectSyntheticForSmoke()
    {
        Settings.Enabled = true;
        Settings.Source = "synthetic";
        Settings.Smoothing = 0f; // deterministic
        var joints = new[]
        {
            new KinectSensorAccess.Joint(0, 0f, 0.0f, 2.0f),   // HipCenter
            new KinectSensorAccess.Joint(1, 0f, 0.2f, 2.0f),   // Spine
            new KinectSensorAccess.Joint(2, 0f, 0.4f, 2.0f),   // ShoulderCenter
            new KinectSensorAccess.Joint(3, 0f, 0.6f, 2.0f),   // Head
            new KinectSensorAccess.Joint(4, -0.2f, 0.4f, 2.0f),// ShoulderLeft
            new KinectSensorAccess.Joint(7, -0.2f, 0.1f, 2.0f),// HandLeft (down)
            new KinectSensorAccess.Joint(8, 0.2f, 0.4f, 2.0f), // ShoulderRight
            new KinectSensorAccess.Joint(11, 0.2f, 0.9f, 2.0f) // HandRight (up)
        };
        // Two frames to establish motion/settle values deterministically.
        ComputeFromJoints(joints, Frames + 1);
        ComputeFromJoints(joints, Frames + 1);
    }

    /// <summary>Test hook: next webcam_motion tick analyzes this BGRA frame
    /// instead of the camera (same contract as PianoModule.InjectFrameForSmoke).</summary>
    public void InjectFrameForSmoke(byte[] bgra, int width, int height)
    {
        _injected = bgra;
        _injectW = width;
        _injectH = height;
        _injectedMode = true;
        _injectedEmptyTicks = 0;
    }

    private void ComputeFromJoints(KinectSensorAccess.Joint[] joints, long frame)
    {
        _lastFrame = frame;
        Frames++;
        bool hasHead = TryGet(joints, 3, out var head);
        bool hasSpine = TryGet(joints, 1, out var spine);
        bool hasHip = TryGet(joints, 0, out var hip);
        bool hasHandL = TryGet(joints, 7, out var handL);
        bool hasHandR = TryGet(joints, 11, out var handR);
        bool hasShoulderL = TryGet(joints, 4, out var shL);
        bool hasShoulderR = TryGet(joints, 8, out var shR);
        var center = hasSpine ? spine : (hasHip ? hip : joints[0]);
        float cx = Clamp01((center.X + 2.2f) / 4.4f);
        float cy = Clamp01((center.Y + 1.2f) / 2.4f);
        float dx = cx - _prevCx; float dy = cy - _prevCy;
        float motion = Clamp01((float)Math.Sqrt(dx * dx + dy * dy) * 8f);
        _prevCx = cx; _prevCy = cy;
        float refYL = hasHead ? head.Y : (hasShoulderL ? shL.Y : center.Y + 0.2f);
        float refYR = hasHead ? head.Y : (hasShoulderR ? shR.Y : center.Y + 0.2f);
        float handLUp = hasHandL ? Clamp01((handL.Y - refYL + 0.1f) / 0.4f) : 0f;
        float handRUp = hasHandR ? Clamp01((handR.Y - refYR + 0.1f) / 0.4f) : 0f;
        ApplySmoothed(1f, motion, cx, cy, handLUp, handRUp);
        Status = "synthetic";
    }

    private static float Clamp01(float v) => v < 0 ? 0 : (v > 1 ? 1 : v);
    private static float Lerp(float a, float b, float t) => a + (b - a) * t;
}
