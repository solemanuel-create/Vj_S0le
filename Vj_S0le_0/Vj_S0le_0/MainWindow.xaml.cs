using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Button = System.Windows.Controls.Button;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using FontFamily = System.Windows.Media.FontFamily;
using Orientation = System.Windows.Controls.Orientation;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using SharpGL.WPF;
using Vj_S0le_0.Audio;
using Vj_S0le_0.Cinema;
using Vj_S0le_0.Core;
using Vj_S0le_0.Generative;
using Vj_S0le_0.Mapping;
using Vj_S0le_0.Media;
using Vj_S0le_0.Midi;
using Vj_S0le_0.Output;
using Vj_S0le_0.Piano;
using Vj_S0le_0.Project;
using Vj_S0le_0.Render;
using Vj_S0le_0.Scenes;
using Vj_S0le_0.Shaders;
using Forms = System.Windows.Forms;

namespace Vj_S0le_0;

public partial class MainWindow : System.Windows.Window
{
    private FileLogger? _logger;
    private ModuleManager? _modules;
    private RenderModule? _render;
    private ProjectModule? _project;
    private MediaModule? _media;
    private OutputModule? _output;
    private SceneModule? _scenes;
    private MappingModule? _mapping;
    private AdvancedOutputModule? _advancedOutput;
    private MidiModule? _midi;
    private PianoModule? _piano;
    private Media.NdiSender? _ndiSender;
    private AudioModule? _audio;
    private ShaderModule? _shader;
    private GenerativeModule? _generative;
    private CinemaModule? _cinema;
    private Scheduler.SchedulerModule? _scheduler;
    private Lighting.LightingModule? _lighting;
    private Osc.OscModule? _osc;
    private int _schedulerSelectedIndex = -1;
    private string _schedulerRowsSignature = "";
    private bool _syncingSchedulerUi;
    private bool _schedulerDaysBuilt;
    private bool _smokeCinema;
    private bool _smokeCinemaDone;
    private string? _smokeCinemaStatus;
    private string _cinemaSmokeOldJson = "";
    private bool _smokeGenerative;
    private bool _smokeGenerativeDone;
    private string? _smokeGenerativeStatus;
    private bool _generativeArg;
    private bool _cinemaArg;
    private bool _ltcDemo;
    private string? _pcmFileArg;
    private bool _smokeVideoArt;
    private bool _smokeVideoArtDone;
    private string? _smokeVideoArtStatus;
    private bool _videoArtSmokeStarted;
    private double _videoArtMinPos = double.MaxValue;
    private double _videoArtMaxPos;
    private bool _videoArtSawReverse;
    private double _videoArtPrevPos = -1;
    private string _videoArtSmokeOldJson = "";
    private int _videoArtSmokeScene = -1;
    private bool _smokeShader;
    private bool _smokeShaderDone;
    private int _shaderSmokeStage;
    private DateTimeOffset _shaderSmokeDeadline;
    private string? _smokeShaderStatus;
    private string? _shaderArg;
    private string? _shaderDirArg;
    private bool _shaderSmokeLibOk;
    private bool _shaderSmokePassOk;
    private bool _shaderSmokeIsfOk;
    private bool _shaderSmokeAliasOk;
    private bool _shaderSmokeHotOk;
    private bool _shaderSmokeFailOk;
    private bool _shaderSmokePersistOk;
    private string _shaderSmokeProbe = "na";
    private string _shaderSmokeIsfProbe = "na";
    private string _shaderSmokeAliasProbe = "na";
    private string _shaderSmokeHotProbe = "na";
    private string _shaderSmokeOldJson = "";
    private bool _smokeAudio;
    private bool _smokeAudioDone;
    private string? _smokeAudioStatus;
    private string? _audioInSpec;
    private bool _audioArg;
    private string? _audioDriverArg;
    private bool _smokePiano;
    private bool _smokePianoDone;
    private Vj_S0le_0.Kinect.KinectModule? _kinect;
    private Vj_S0le_0.Tracking.TrackingModule? _tracking;
    private bool _smokeKinect;
    private bool _smokeKinectDone;
    private string? _smokeKinectStatus;
    private bool _smokeKinectSource;
    private bool _smokeKinectSourceDone;
    private bool _smokeTracking;
    private bool _smokeTrackingDone;
    private string? _smokeTrackingStatus;
    private bool _probeArg;
    private DateTimeOffset _probeNextAt = DateTimeOffset.MinValue;
    private string? _startupKinectMode;
    private string? _smokePianoStatus;
    private bool _pianoArg;
    private string? _pianoWebcamSpec;
    private bool _smokeMidi;
    private bool _smokeMidiDone;
    private int _midiSmokeStage;
    private DateTimeOffset _midiSmokeDeadline;
    private string? _smokeMidiStatus;
    private readonly System.Collections.Generic.List<string> _midiSmokeMappingIds = new();
    private double _midiSmokeOpacity0;
    private double _midiSmokeOpacity1;
    private long _midiSmokeDispatchedStart;
    private long _midiSmokeLearnStart;
    private readonly System.Collections.Generic.List<System.Windows.Shapes.Ellipse> _mappingHandles = new();
    private readonly System.Collections.Generic.List<System.Windows.Shapes.Ellipse> _advancedOutputHandles = new();
    private readonly System.Collections.Generic.List<System.Windows.Shapes.Ellipse> _advancedMeshHandles = new();
    private readonly System.Collections.Generic.List<System.Windows.Shapes.Ellipse> _advancedMaskHandles = new();
    private readonly System.Collections.Generic.List<System.Windows.Shapes.Rectangle> _advancedBBoxHandles = new();
    private bool _mappingOverlayBuilt;
    private bool _advancedOutputOverlayBuilt;
    private bool _midiMapOpen;
    private int _midiMapSelected;
    private readonly System.Collections.Generic.List<(string Action, int Target, string Label)> _midiMapItems = new();
    private int _dragCorner = -1;
    private int _advancedDragPoint = -1;
    private int _advancedDragMeshPoint = -1;
    private int _advancedDragMaskPoint = -1;
    private int _selectedMaskPoint = -1;
    private string? _advancedDragBBox;
    private AdvancedSliceData? _advancedDragSlice;
    private System.Windows.Point _advancedBBoxGrabUV;
    private bool _advancedBBoxGrabInit;
    private System.Collections.Generic.List<AdvancedPoint>? _advancedMeshSnapshot;
    private bool _advancedPanning;
    private System.Windows.Point _advancedPanStart;
    private double _advancedZoom = 1.0;
    private System.Windows.Point _advancedPan;
    private readonly System.Collections.Generic.List<System.Windows.Shapes.Rectangle> _mappingHitRects = new();
    private readonly System.Collections.Generic.List<System.Windows.Shapes.Rectangle> _advancedHitRects = new();
    private double _mappingClipX, _mappingClipY, _advancedClipX, _advancedClipY;
    private readonly FrameTimer _timer = new(1.0);
    private readonly DispatcherTimer _smokeTimer = new(DispatcherPriority.Normal) { Interval = TimeSpan.FromSeconds(1) };
    // 120ms -> 300ms -> 500ms: RefreshConsoleUi dispara ~20 refreshers (listas,
    // status, faders) que invalidam a arvore WPF inteira — medido como a
    // maior fatia do "tempo invisivel" entre ticks (~40ms/tick de gap).
    // 2Hz continua responsivo para status; partes quentes (meters,
    // preview, overlays) tem caminho proprio por frame.
    private readonly DispatcherTimer _uiTimer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(500) };
    private bool _genModesBuilt;
    private readonly List<Button> _genModeButtons = new();
    private string _sceneSig = "";
    private string _layerSig = "";
    private string _matrixSig = "";
    private string _workspaceMode = "live";
    private int _selectedLayerIndex;
    private (SceneLayer Layer, double StartOpacity, double StartX, Border Track, Border Fill, TextBlock Val)? _layerOpDrag;
    private string? _cinemaDragCueId;
    private string? _cinemaSelectedCueId;
    private string _cueAction = "scene.switch";
    private readonly List<(string Id, double X0, double X1)> _cinemaCueRects = new();
    private bool _uiSync;
    private bool _initialized;
    private bool _renderLoopActive;
    private long _frameCount;
    private double _lastFpsLog;
    private DateTimeOffset _startedAt;
    private int _smokeSeconds;
    private int _simulateFailureAt = -1;
    private int _freezeAtSeconds;
    private bool _freezeDone;
    private bool _smokeExit;
    private byte[]? _smokeProjectSnapshot;
    private string? _smokeProjectSnapshotPath;
    private bool _failureSimulated;
    private double _fpsMin = double.MaxValue;
    private double _fpsMax = double.MinValue;
    private double _fpsSum;
    private double _renderMsSum;
    private double _renderMsMax;
    private int _renderMsCount;
    private int _fpsSamples;
    private int _resourceSamples;
    private long _handleFirst = -1;
    private long _handleLast;
    private long _handleMin = long.MaxValue;
    private long _handleMax = long.MinValue;
    private int _threadFirst = -1;
    private int _threadLast;
    private int _threadMin = int.MaxValue;
    private int _threadMax = int.MinValue;
    private bool _smokeSummaryLogged;
    private bool _smokeProjectRoundtrip;
    private bool _smokeProjectRoundtripDone;
    private bool _smokeRecord;
    private bool _smokeRecordDone;
    private string? _smokeRecordStatus;
    private int _smokeRecordStartElapsed = -1;
    private string? _recordArg;
    private bool _cliRecordStarted;
    private Vj_S0le_0.Media.VideoRecorder? _recorder;
    private bool _smokeAutosave;
    private bool _smokeAutosaveDone;
    private bool _smokeMedia;
    private bool _smokeMediaDone;
    private bool _smokeWebcam;
    private bool _smokeWebcamDone;
    private bool _smokeVideo;
    private bool _smokeVideoDone;
    private bool _smokeOutput;
    private bool _smokeOutputDone;
    private string? _smokeOutputStatus;
    private bool _smokeLatency;
    private string? _smokeLatencyStatus;
    private bool _smokeScenes;
    private bool _smokeScenesDone;
    private string? _smokeScenesStatus;
    private int _soakSwitchSeconds;
    private int _nextSoakSwitch;
    private bool _smokeMapping;
    private bool _uvRemapArg;
    private bool _smokeMappingDone;
    private int _mappingSmokeStage;
    private DateTimeOffset _mappingSmokeDeadline;
    private string? _smokeMappingStatus;
    private string _mappingSmokeProbe = "na";
    private bool _mappingProbeReset;
    private long _mappingSmokeStartFrames;
    private DateTimeOffset _mappingSmokeStart;
    private DateTimeOffset _scenesSmokeDeadline;
    private int _scenesSmokeStage;
    private string? _smokeProjectStatus;
    private string? _smokeAutosaveStatus;
    private string? _smokeMediaStatus;
    private string? _smokeWebcamStatus;
    private string? _smokeVideoStatus;
    private string? _mediaFile;
    private string? _midiInSpec;
    private string? _midiOutSpec;
    private string _webcamUri = "webcam:default";
    private bool _webcamStaged;
    private bool _webcamUriFromArgs;
    private bool _listCameras;
    private bool _listAudio;
    private Vj_S0le_0.Media.IMediaSource? _smokeVideoSource;
    private DateTimeOffset _smokeVideoDeadline;
    private Vj_S0le_0.Media.IMediaSource? _smokeWebcamSource;
    private DateTimeOffset _smokeWebcamDeadline;
    private Vj_S0le_0.Media.IMediaSource? _smokeMediaVideo;
    private Vj_S0le_0.Media.IMediaSource? _smokeMediaWebmSource;
    private DateTimeOffset _smokeMediaDeadline;
    private bool _smokeMediaMissingOk;
    private bool _smokeMediaPngOk;
    private bool _smokeMediaJpgOk;
    private bool _smokeMediaUhdOk;
    private bool _smokeWebcamStageShow;

    /// <summary>Puts the operator's scenes back after the webcam smoke staged a layer.</summary>
    private void RestoreWebcamScene()
    {
        if (_smokeWebcamOldScenes == null) return;
        try
        {
            var scenes = System.Text.Json.JsonSerializer.Deserialize<List<SceneData>>(
                _smokeWebcamOldScenes, ProjectDocument.JsonOptions);
            if (scenes != null)
            {
                _project!.Current.Scenes = scenes;
                ApplyProjectToRuntime();
            }
            if (_render != null && _smokeMediaModeOld.HasValue)
            {
                _render.MediaMode = _smokeMediaModeOld.Value;
                _smokeMediaModeOld = null;
            }
            _logger?.Info("[SMOKE] webcam scene restored");
        }
        catch (Exception ex)
        {
            _logger?.Warn($"[SMOKE] webcam scene restore failed: {ex.Message}");
        }
        finally
        {
            _smokeWebcamOldScenes = null;
        }
    }
    private string? _smokeWebcamOldScenes;
    private string? _smokeWebcamPixelProbe;
    private string? _smokeWebcamProbeOne;
    private Vj_S0le_0.Render.MediaFillMode? _smokeMediaModeOld;
    private int _smokeWebcamSamples;
    private double _smokeWebcamP50;
    private double _smokeWebcamP95;
    private string _smokeMediaMp4 = "no-sample";
    private string _smokeMediaWebm = "n/a";

    public MainWindow()
    {
        InitializeComponent();
        ParseArgs(App.StartupArgs);
        PreviewKeyDown += MainWindow_PreviewKeyDown;
        PreviewLayerOverlay.SizeChanged += (_, _) => RefreshLayerOverlays();
        // Ferramenta de performance ao vivo: se o usuário clica fora (IDE,
        // desktop, outro app), os atalhos morrem em silêncio. O hint no
        // StatusText deixa a causa óbvia em vez de "tecla quebrada".
        Deactivated += (_, _) => StatusText.Text =
            "Status: janela sem foco — atalhos (S/G/W/A/P…) exigem a janela ativa";
        Activated += (_, _) => StatusText.Text = "";
    }

    /// <summary>
    /// User-data root: exe dir by default (portable). --data-dir moves
    /// projects/ and logs/ elsewhere (e.g. %LOCALAPPDATA%\Vj_S0le_0) while
    /// app content (media/, shaders/) stays next to the exe.
    /// </summary>
    private string DataDir => string.IsNullOrWhiteSpace(_dataDirArg)
        ? AppContext.BaseDirectory
        : Path.GetFullPath(_dataDirArg);

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        var logDir = Path.Combine(DataDir, "logs");
        _logger = new FileLogger(logDir);
        // Hot-plug/resolution changes: OutputModule re-applies the console
        // window; this handler re-resolves the program-out target display.
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnSystemDisplaySettingsChanged;
        _startedAt = DateTimeOffset.Now;
        _logger.Info("=== Vj_S0le_0 Phase 12 startup ===");
        _logger.Info($"OS: {Environment.OSVersion}");
        _logger.Info($".NET: {Environment.Version}");
        _logger.Info($"Args: {string.Join(' ', App.StartupArgs)}");
        _logger.Info($"SmokeSeconds={_smokeSeconds} SimulateFailureAt={_simulateFailureAt} SmokeExit={_smokeExit} ProjectRoundtrip={_smokeProjectRoundtrip} Autosave={_smokeAutosave} Screen={_screenIndex} Fullscreen={_fullscreenRequested} Install={_installRequested} FreezeAt={_freezeAtSeconds} Latency={_smokeLatency} SoakSwitch={_soakSwitchSeconds}s");
        if (_soakSwitchSeconds > 0) _nextSoakSwitch = 10;

        // Written before any media source opens, so the scene smoke never
        // reads a stale copy of these files from the media cache.
        if (_smokeScenes) EnsureSmokeSceneAssets(out _, out _);

        BootstrapModules(_logger);
        BuildMappingOverlay();
        _logger.Info($"Startup screens={Forms.Screen.AllScreens.Length}");
        if (_listCameras) _ = LogCameraDevicesAsync();
        if (_listAudio)
        {
            var devices = AudioInterop.ListDevices();
            // Taxas + canais anunciados pelo device: e' o que permite
            // conferir se o app vai abrir na taxa nativa da interface (sem
            // resample do driver) — o ponto de sincronia do audio do Studio 24.
            var detail = devices.Count == 0
                ? "none"
                : string.Join(", ", devices.Select(d =>
                    $"{d.Index}:{d.Name} [ch{d.Channels} {Audio.AudioCaptureFormat.DescribeRates(d.Formats)}]"));
            _logger.Info($"[Audio] Input devices ({devices.Count}): {detail}");
        }

        _smokeTimer.Tick += SmokeTimer_Tick;
        _smokeTimer.Start();

        EnsureWindowOnPrimaryScreen();
        TryInitialize();
        StartShaderThumbnailSmoke();
    }

    /// <summary>
    /// WindowStartupLocation="CenterScreen" follows the monitor under the
    /// cursor, so the console can open on the output display. When no
    /// output arg owns the bounds, center the window on the primary screen
    /// so the operator always lands on their console display.
    /// </summary>
    private void EnsureWindowOnPrimaryScreen()
    {
        // Default: always open on the PRIMARY screen (main monitor). Only explicit
        // output args (--fullscreen/--wall/--wall-quads) move the main window.
        // --screen N em monitor nao-primario: redireciona para ProgramOut (feed limpo)
        // e mantem a UI na tela principal (coerencia de operacao).
        if (_fullscreenRequested || _wallRequested || _wallQuadsRequested)
            return;
        if (_screenIndex >= 0)
        {
            var screens = Forms.Screen.AllScreens;
            var target = (_screenIndex < screens.Length) ? _screenIndex : 0;
            var primaryIdx = Array.FindIndex(screens, s => s.Primary);
            if (primaryIdx < 0) primaryIdx = 0;
            if (target == primaryIdx) return; // fullscreen da janela principal no primario
            // nao-primario: ProgramOut no alvo, UI fica no primario (segue abaixo)
        }
        var primary = Forms.Screen.PrimaryScreen;
        if (primary == null) return;
        var wa = primary.WorkingArea;
        var w = Math.Min(Width, wa.Width);
        var h = Math.Min(Height, wa.Height);
        Width = w;
        Height = h;
        Left = wa.Left + Math.Max(0, (wa.Width - w) / 2.0);
        Top = wa.Top + Math.Max(0, (wa.Height - h) / 2.0);
        WindowStartupLocation = WindowStartupLocation.Manual;
        WindowState = WindowState.Normal;
        _logger?.Info($"[Output] console centered on primary {primary.DeviceName} {wa}");
    }


}
