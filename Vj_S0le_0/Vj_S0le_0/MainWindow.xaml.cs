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
    private readonly DispatcherTimer _uiTimer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(120) };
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
    }

    private void MainWindow_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.F11 && _project != null)
        {
            if (!e.IsRepeat)
            {
                if ((System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Shift) != 0)
                    _output?.ToggleFullscreen();
                else ToggleProjectorFullscreen();
            }
            e.Handled = true;
            return;
        }

        if (e.Key == System.Windows.Input.Key.W && _project != null
            && System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.None
            && System.Windows.Input.Keyboard.FocusedElement is not System.Windows.Controls.Primitives.TextBoxBase
            && System.Windows.Input.Keyboard.FocusedElement is not System.Windows.Controls.ComboBox)
        {
            if (!e.IsRepeat) ToggleWallQuick();
            e.Handled = true;
            return;
        }

        var ctrl = (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Control) != 0;
        if (ctrl && e.Key == System.Windows.Input.Key.R)
        {
            if (!e.IsRepeat) ToggleRecording();
            e.Handled = true;
            return;
        }
        if (_scenes != null && _mapping is not { Editing: true } && !ctrl && !e.IsRepeat && HandleVideoTransportKey(e.Key))
        {
            e.Handled = true;
            return;
        }

        if (_midi != null && ctrl && e.Key == System.Windows.Input.Key.M)
        {
            ToggleMidiMap();
            e.Handled = true;
            return;
        }

        if (_midiMapOpen)
        {
            HandleMidiMapKey(e.Key);
            e.Handled = true;
            return;
        }

        if (_midi != null && ctrl
            && e.Key >= System.Windows.Input.Key.D1 && e.Key <= System.Windows.Input.Key.D8)
        {
            if (!e.IsRepeat)
            {
                var scene = (int)e.Key - (int)System.Windows.Input.Key.D1;
                _midi.ArmLearnSceneSwitch(scene);
                StatusText.Text = _midi.LearnHint;
            }
            e.Handled = true;
            return;
        }

        if (_midi != null && e.Key == System.Windows.Input.Key.L && !ctrl)
        {
            if (!e.IsRepeat)
            {
                _midi.ArmLearnLayerOpacity(0);
                StatusText.Text = _midi.LearnHint;
            }
            e.Handled = true;
            return;
        }

        if (_midi is { Learn: not MidiLearnTarget.None } && e.Key == System.Windows.Input.Key.Escape)
        {
            _midi.CancelLearn();
            StatusText.Text = "Status: MIDI learn cancelado";
            e.Handled = true;
            return;
        }

        if (e.Key == System.Windows.Input.Key.M && _mapping != null)
        {
            ToggleMappingEditor();
            e.Handled = true;
            return;
        }

        if (_advancedOutput != null && e.Key == System.Windows.Input.Key.Tab)
        {
            _advancedOutput.ToggleEditorMode();
            ToggleAdvancedOutputOverlay(true);
            StatusText.Text = $"Status: Advanced Output {_advancedOutput.EditorMode}";
            e.Handled = true;
            return;
        }

        if (_advancedOutput != null && e.Key == System.Windows.Input.Key.T && !ctrl)
        {
            ToggleTestCard();
            e.Handled = true;
            return;
        }

        if (_advancedOutput != null && e.Key == System.Windows.Input.Key.R && !ctrl)
        {
            _advancedOutput.SetUseUvRemap(!_advancedOutput.UseUvRemap);
            StatusText.Text = $"Status: UV remap {(_advancedOutput.UseUvRemap ? "on" : "off")} (R)";
            e.Handled = true;
            return;
        }

        if (_mapping is { Editing: true } mapping)
        {
            if (HandleMappingEditKey(e.Key, mapping))
            {
                e.Handled = true;
                return;
            }
        }

        if (_advancedOutput != null && !ctrl
            && AdvancedOutputOverlay.Visibility == Visibility.Visible
            && e.Key == System.Windows.Input.Key.Escape)
        {
            CloseAdvancedOutputOverlay();
            e.Handled = true;
            return;
        }

        if (HelpOverlay != null && HelpOverlay.Visibility == Visibility.Visible
            && e.Key == System.Windows.Input.Key.Escape)
        {
            HelpOverlay.Visibility = Visibility.Collapsed;
            e.Handled = true;
            return;
        }

        if (!ctrl && e.Key == System.Windows.Input.Key.Escape
            && string.Equals(_workspaceMode, "mapping", StringComparison.OrdinalIgnoreCase))
        {
            _workspaceMode = "live";
            RefreshWorkspaceMode();
            StatusText.Text = "Status: Live Output ativo";
            e.Handled = true;
            return;
        }

        if (!ctrl && e.Key == System.Windows.Input.Key.Escape && _output?.WallActive == true)
        {
            ToggleWall();
            e.Handled = true;
            return;
        }

        if (_piano != null && !ctrl && e.Key == System.Windows.Input.Key.P && !e.IsRepeat)
        {
            var on = _piano.Toggle();
            StatusText.Text = on
                ? $"Status: piano {_piano.GridX}x{_piano.GridY} {_piano.ScaleName} root {_piano.Settings.RootNote} ch{_piano.Settings.Channel + 1} (P sai)"
                : "Status: piano off";
            e.Handled = true;
            return;
        }

        if (_audio != null && !ctrl && e.Key == System.Windows.Input.Key.A && !e.IsRepeat)
        {
            var on = _audio.Toggle();
            StatusText.Text = on
                ? $"Status: audio {_audio.SampleRate} Hz fft {_audio.FftSize} ({_audio.DeviceState}) (A sai)"
                : "Status: audio off";
            e.Handled = true;
            return;
        }

        if (_shader != null && !ctrl && e.Key == System.Windows.Input.Key.S && !e.IsRepeat)
        {
            StatusText.Text = "Status: " + _shader.Cycle();
            e.Handled = true;
            return;
        }

        if (!ctrl && e.Key == System.Windows.Input.Key.V && !e.IsRepeat)
        {
            ToggleVideoOnly();
            e.Handled = true;
            return;
        }

        if (_generative != null && !ctrl && e.Key == System.Windows.Input.Key.G && !e.IsRepeat)
        {
            StatusText.Text = "Status: " + _generative.Cycle();
            e.Handled = true;
            return;
        }

        if (_cinema != null && !ctrl && e.Key == System.Windows.Input.Key.C && !e.IsRepeat)
        {
            _cinema.TogglePlay();
            StatusText.Text = $"Status: cinema {(_cinema.Playing ? "play" : "pause")} @{_cinema.Position:F1}s";
            e.Handled = true;
            return;
        }

        if (_cinema != null && !ctrl && e.Key == System.Windows.Input.Key.N && !e.IsRepeat)
        {
            var fired = _cinema.FireNextCue();
            StatusText.Text = fired != null
                ? $"Status: cinema GO -> {fired.Action}:{fired.Target}"
                : "Status: cinema sem cue pendente";
            e.Handled = true;
            return;
        }

        if (_cinema != null && !ctrl && !e.IsRepeat)
        {
            if (e.Key == System.Windows.Input.Key.OemComma)
            {
                _cinema.CycleSpeed(-1);
                StatusText.Text = $"Status: cinema speed {_cinema.Settings.Speed:0.##}x";
                e.Handled = true; return;
            }
            if (e.Key == System.Windows.Input.Key.OemPeriod)
            {
                _cinema.CycleSpeed(1);
                StatusText.Text = $"Status: cinema speed {_cinema.Settings.Speed:0.##}x";
                e.Handled = true; return;
            }
            if (e.Key == System.Windows.Input.Key.PageUp || e.Key == System.Windows.Input.Key.PageDown)
            {
                var dir = e.Key == System.Windows.Input.Key.PageDown ? 1 : -1;
                var name = _cinema.StepSetlist(dir);
                StatusText.Text = name != null
                    ? $"Status: setlist -> {name} ({_cinema.Settings.Cues.Count} cues)"
                    : "Status: sem setlists salvas";
                e.Handled = true; return;
            }
            if (e.Key == System.Windows.Input.Key.Oem1)
            {
                _cinema.ToggleClockSync();
                StatusText.Text = $"Status: cinema clock {( _cinema.Settings.ClockSync ? "sync ON (MIDI clock)" : "internal")}";
                e.Handled = true; return;
            }

            if (e.Key == System.Windows.Input.Key.Oem7)
            {
                _cinema.ToggleMtcSync();
                StatusText.Text = $"Status: cinema MTC {( _cinema.Settings.MtcSync ? "sync ON (MTC)" : "off")}";
                e.Handled = true; return;
            }
        }

        if (_piano is { Enabled: true } piano && !ctrl && !e.IsRepeat)
        {
            var changed = false;
            if (e.Key == System.Windows.Input.Key.OemOpenBrackets) changed = piano.CycleScale(-1);
            else if (e.Key == System.Windows.Input.Key.OemCloseBrackets) changed = piano.CycleScale(1);
            else if (e.Key == System.Windows.Input.Key.OemMinus) changed = piano.ShiftRootOctave(-1);
            else if (e.Key == System.Windows.Input.Key.OemPlus) changed = piano.ShiftRootOctave(1);
            if (changed)
            {
                StatusText.Text = $"Status: piano {piano.GridX}x{piano.GridY} {piano.ScaleName} root {piano.Settings.RootNote}";
                e.Handled = true;
                return;
            }
        }

        // Delete/Backspace remove a layer selecionada — mesmo caminho do
        // botão "−" do // LAYERS. Ignorado com foco em TextBox (digitação)
        // e com o editor de mapping aberto (que já tem seu próprio Delete).
        if (!ctrl && !e.IsRepeat
            && (e.Key == System.Windows.Input.Key.Delete || e.Key == System.Windows.Input.Key.Back)
            && _scenes != null
            && System.Windows.Input.Keyboard.FocusedElement is not System.Windows.Controls.TextBox)
        {
            DeleteSelectedLayer();
            e.Handled = true;
            return;
        }

        if (_scenes != null && e.Key >= System.Windows.Input.Key.D1 && e.Key <= System.Windows.Input.Key.D9)
        {
            _scenes.SwitchTo((int)e.Key - (int)System.Windows.Input.Key.D1);
            e.Handled = true;
        }
        else if (_scenes != null && e.Key >= System.Windows.Input.Key.NumPad1 && e.Key <= System.Windows.Input.Key.NumPad9)
        {
            _scenes.SwitchTo((int)e.Key - (int)System.Windows.Input.Key.NumPad1);
            e.Handled = true;
        }
    }

    private bool HandleMappingEditKey(System.Windows.Input.Key key, MappingModule mapping)
    {
        switch (key)
        {
            case System.Windows.Input.Key.Escape:
                ToggleMappingEditor();
                return true;
            case System.Windows.Input.Key.A:
                AddSurfaceFromContext(mapping);
                return true;
            case System.Windows.Input.Key.Delete:
            case System.Windows.Input.Key.Back:
                if (mapping.RemoveSurface(mapping.SelectedIndex))
                    RefreshMappingOverlay();
                return true;
            case System.Windows.Input.Key.K:
                CycleMask(mapping);
                return true;
        }

        if (key >= System.Windows.Input.Key.D1 && key <= System.Windows.Input.Key.D8)
        {
            var index = (int)key - (int)System.Windows.Input.Key.D1;
            if (index < mapping.Surfaces.Count)
            {
                mapping.SelectedIndex = index;
                RefreshMappingOverlay();
            }
            return true;
        }
        return false;
    }

    private bool HandleVideoTransportKey(System.Windows.Input.Key key)
    {
        var found = FindVideoLayer();
        if (found == null || found.Value.Layer.Source is not IVideoTransport transport) return false;
        var (_, data, _) = found.Value;
        var position = transport.PositionSeconds;
        switch (key)
        {
            case System.Windows.Input.Key.Left:
                transport.SeekTo(Math.Max(data.InPoint, position - 1.0));
                break;
            case System.Windows.Input.Key.Right:
                transport.SeekTo(data.OutPoint > 0 ? Math.Min(data.OutPoint, position + 1.0) : position + 1.0);
                break;
            case System.Windows.Input.Key.Home:
                transport.SeekTo(data.InPoint);
                break;
            case System.Windows.Input.Key.End:
                if (data.OutPoint > 0) transport.SeekTo(data.OutPoint);
                else return false;
                break;
            case System.Windows.Input.Key.I:
                _scenes!.SetLayerTransport(found.Value.DataIndex, data.Loop, position, data.OutPoint, data.Speed);
                break;
            case System.Windows.Input.Key.O:
                _scenes!.SetLayerTransport(found.Value.DataIndex, data.Loop, data.InPoint, position, data.Speed);
                break;
            default:
                return false;
        }
        StatusText.Text = $"Status: video {FmtTc(transport.PositionSeconds)} (←/→ ±1s, I/O in/out)";
        RefreshTransport();
        return true;
    }

    private void AddSurfaceFromContext(MappingModule mapping)
    {
        var active = _project?.Current.Settings.ActiveScene ?? 0;
        var uri = _project?.Current.Scenes.ElementAtOrDefault(active)?.Layers.FirstOrDefault()?.MediaUri
                  ?? _media?.PrimarySource?.Uri
                  ?? "";
        if (string.IsNullOrWhiteSpace(uri))
        {
            StatusText.Text = "Status: sem mídia para nova superfície";
            return;
        }
        mapping.AddSurface($"Surface {mapping.Surfaces.Count + 1}", uri);
        RefreshMappingOverlay();
        _logger?.Info($"[Mapping] surface added from editor uri={uri}");
    }

    private void CycleMask(MappingModule mapping)
    {
        if (mapping.Surfaces.Count == 0) return;
        var index = Math.Clamp(mapping.SelectedIndex, 0, mapping.Surfaces.Count - 1);
        var next = mapping.Surfaces[index].MaskMode switch
        {
            "rect" => "ellipse",
            "ellipse" => "none",
            _ => "rect"
        };
        mapping.SetMaskMode(index, next);
        RefreshMappingOverlay();
        _logger?.Info($"[Mapping] surface {index} mask={next}");
    }

    private void ToggleMappingEditor()
    {
        if (_mapping == null) return;
        _mapping.Editing = !_mapping.Editing;
        BuildMappingOverlay();
        MappingOverlay.Visibility = _mapping.Editing ? Visibility.Visible : Visibility.Collapsed;
        if (_mapping.Editing)
        {
            SyncOverlayHitRects();
            RefreshMappingOverlay();
            StatusText.Text = "Status: mapping editor (M sai)";
        }
        else
        {
            _dragCorner = -1;
            MappingOverlay.ReleaseMouseCapture();
            StatusText.Text = "Status: rodando";
        }
        _logger?.Info($"[Mapping] editor {(_mapping.Editing ? "on" : "off")} surfaces={_mapping.Surfaces.Count}");
    }

    private void ToggleMidiMap()
    {
        if (_midi == null) return;
        _midiMapOpen = !_midiMapOpen;
        MidiMapOverlay.Visibility = _midiMapOpen ? Visibility.Visible : Visibility.Collapsed;
        if (_midi.Learn != MidiLearnTarget.None) _midi.CancelLearn();

        if (_midiMapOpen)
        {
            _midiMapSelected = 0;
            MidiMapHintText.Text = "Selecione um parâmetro (↑↓) e Enter; depois mova o controle. Ctrl+M ou Esc sai.";
            BuildMidiMapRows();
            StatusText.Text = "Status: MIDI map (Ctrl+M sai)";
        }
        else
        {
            MidiMapHintText.Text = "";
            StatusText.Text = "Status: rodando";
        }
        _logger?.Info($"[MIDI] map editor {(_midiMapOpen ? "on" : "off")}");
    }

    private void BuildMidiMapRows()
    {
        if (_midi == null || _project == null || _scenes == null) return;
        MidiMapRows.Children.Clear();
        _midiMapItems.Clear();

        var doc = _project.Current;
        for (var i = 0; i < doc.Scenes.Count; i++)
            _midiMapItems.Add(("scene.switch", i, $"Cena {i + 1} — {doc.Scenes[i].Name}"));

        if (doc.Scenes.Count > 0)
        {
            var active = Math.Clamp(_scenes.ActiveSceneIndex, 0, doc.Scenes.Count - 1);
            var layers = doc.Scenes[active].Layers;
            for (var i = 0; i < layers.Count; i++)
            {
                _midiMapItems.Add(("layer.opacity", i, $"Opacidade camada {i + 1} ({doc.Scenes[active].Name})"));
                _midiMapItems.Add(("layer.visible", i, $"Camada {i + 1} — liga/desliga ({layers[i].Name})"));
                _midiMapItems.Add(("layer.select", i, $"Camada {i + 1} — selecionar no inspector"));
                _midiMapItems.Add(("layer.genmode.cycle", i, $"Camada {i + 1} — shader (próximo)"));
            }
        }

        if (_midiMapItems.Count == 0)
        {
            MidiMapRows.Children.Add(new System.Windows.Controls.TextBlock
            {
                Text = "Nenhum parâmetro mapeável (crie cenas/camadas).",
                Foreground = System.Windows.Media.Brushes.Gray
            });
            return;
        }

        _midiMapSelected = Math.Clamp(_midiMapSelected, 0, _midiMapItems.Count - 1);
        for (var i = 0; i < _midiMapItems.Count; i++)
            AddMidiMapRow(_midiMapItems[i], i);
    }

    private void HandleMidiMapKey(System.Windows.Input.Key key)
    {
        switch (key)
        {
            case System.Windows.Input.Key.Escape:
                ToggleMidiMap();
                return;
            case System.Windows.Input.Key.Up:
                if (_midiMapItems.Count > 0) _midiMapSelected = Math.Max(0, _midiMapSelected - 1);
                BuildMidiMapRows();
                return;
            case System.Windows.Input.Key.Down:
                if (_midiMapItems.Count > 0) _midiMapSelected = Math.Min(_midiMapItems.Count - 1, _midiMapSelected + 1);
                BuildMidiMapRows();
                return;
            case System.Windows.Input.Key.Enter:
            case System.Windows.Input.Key.Space:
                ArmSelectedMidiMapRow();
                return;
            case System.Windows.Input.Key.Delete:
            case System.Windows.Input.Key.Back:
                RemoveSelectedMidiMapRow();
                return;
        }
    }

    private void ArmSelectedMidiMapRow()
    {
        if (_midi == null || _midiMapItems.Count == 0) return;
        var item = _midiMapItems[Math.Clamp(_midiMapSelected, 0, _midiMapItems.Count - 1)];
        _midi.ArmLearnParameter(item.Action, item.Target, item.Label);
        MidiMapHintText.Text = _midi.LearnHint + " — mova o controle agora";
        StatusText.Text = _midi.LearnHint;
        _logger?.Info($"[MIDI] map arm {item.Action} {item.Target} ({item.Label})");
        BuildMidiMapRows();
    }

    private void RemoveSelectedMidiMapRow()
    {
        if (_midi == null || _midiMapItems.Count == 0) return;
        var item = _midiMapItems[Math.Clamp(_midiMapSelected, 0, _midiMapItems.Count - 1)];
        if (_midi.RemoveMappingsFor(item.Action, item.Target) > 0) BuildMidiMapRows();
    }

    private void AddMidiMapRow((string Action, int Target, string Label) item, int index)
    {
        var mappings = _midi!.MappingsFor(item.Action, item.Target);
        var armed = _midi.Learn == MidiLearnTarget.Parameter
                    && _midi.LearnAction == item.Action
                    && _midi.LearnTarget == item.Target;
        var selected = index == _midiMapSelected;

        var grid = new System.Windows.Controls.Grid();
        grid.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition());
        grid.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition { Width = GridLength.Auto });

        var nameText = new System.Windows.Controls.TextBlock
        {
            Text = (selected ? "> " : "  ") + item.Label,
            VerticalAlignment = System.Windows.VerticalAlignment.Center,
            Foreground = System.Windows.Media.Brushes.White
        };
        System.Windows.Controls.Grid.SetColumn(nameText, 0);
        grid.Children.Add(nameText);

        var mapText = new System.Windows.Controls.TextBlock
        {
            Text = mappings.Count == 0 ? "—" : string.Join(" / ", mappings.Select(m => _midi?.DescribeMapping(m) ?? MidiModule.DescribeControl(m))),
            FontFamily = new System.Windows.Media.FontFamily("Consolas"),
            VerticalAlignment = System.Windows.VerticalAlignment.Center,
            Foreground = mappings.Count == 0
                ? System.Windows.Media.Brushes.Gray
                : new SolidColorBrush(System.Windows.Media.Color.FromRgb(124, 252, 0)),
            Margin = new Thickness(8, 0, 8, 0)
        };
        System.Windows.Controls.Grid.SetColumn(mapText, 1);
        grid.Children.Add(mapText);

        var removeBtn = new System.Windows.Controls.Button
        {
            Content = "×",
            Padding = new Thickness(6, 0, 6, 0),
            Margin = new Thickness(4, 0, 0, 0),
            IsEnabled = mappings.Count > 0,
            Focusable = false,
            ToolTip = "remover mapeamentos deste parâmetro"
        };
        removeBtn.Click += (_, _) =>
        {
            if (_midi.RemoveMappingsFor(item.Action, item.Target) > 0) BuildMidiMapRows();
        };
        System.Windows.Controls.Grid.SetColumn(removeBtn, 2);
        grid.Children.Add(removeBtn);

        var background = armed
            ? new SolidColorBrush(System.Windows.Media.Color.FromArgb(90, 255, 235, 59))
            : selected
                ? new SolidColorBrush(System.Windows.Media.Color.FromArgb(60, 33, 150, 243))
                : System.Windows.Media.Brushes.Transparent;

        var row = new System.Windows.Controls.Border
        {
            Background = background,
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(6, 4, 6, 4),
            Margin = new Thickness(0, 0, 0, 2),
            Cursor = System.Windows.Input.Cursors.Hand,
            Child = grid
        };
        row.MouseLeftButtonDown += (_, _) =>
        {
            _midiMapSelected = index;
            _logger?.Info($"[MIDI] map row click {item.Action} {item.Target}");
            ArmSelectedMidiMapRow();
        };
        MidiMapRows.Children.Add(row);
    }

    private void OnMidiMappingsChanged(string message)
    {
        StatusText.Text = "Status: " + message;
        if (_midiMapOpen) BuildMidiMapRows();
        RefreshLayerPads(); // badge "M" das pads acompanha learn/unmap
    }

    private void BuildMappingOverlay()
    {
        if (_mappingOverlayBuilt) return;
        _mappingOverlayBuilt = true;
        for (var i = 0; i < 4; i++)
        {
            var handle = new System.Windows.Shapes.Ellipse
            {
                Width = 22,
                Height = 22,
                Fill = new SolidColorBrush(System.Windows.Media.Color.FromArgb(240, 255, 235, 59)),
                Stroke = System.Windows.Media.Brushes.Black,
                StrokeThickness = 2,
                Tag = i,
                Cursor = System.Windows.Input.Cursors.SizeAll,
                Visibility = Visibility.Collapsed,
                ToolTip = $"Canto {i + 1}"
            };
            handle.MouseLeftButtonDown += MappingHandle_MouseLeftButtonDown;
            _mappingHandles.Add(handle);
            MappingHandles.Children.Add(handle);
        }
    }

    private void MappingHandle_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (sender is System.Windows.Shapes.Ellipse { Tag: int corner })
        {
            _dragCorner = corner;
            MappingOverlay.CaptureMouse();
            e.Handled = true;
        }
    }

    private void MappingOverlay_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (_dragCorner < 0 || _mapping == null) return;
        var cw = MappingClip.Width;
        var ch = MappingClip.Height;
        if (cw <= 0 || ch <= 0) return;
        var pos = e.GetPosition(MappingOverlay);
        // Coordenadas normalizadas dentro da area de saida (Live Output),
        // nao da janela inteira ? evita quad/pontos fora do LIVE OUTPUT.
        var nx = (pos.X - _mappingClipX) / cw;
        var ny = (pos.Y - _mappingClipY) / ch;
        _mapping.SetCorner(_mapping.SelectedIndex, _dragCorner, nx, ny);
        RefreshMappingOverlay();
    }

    private void MappingOverlay_MouseLeftButtonUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_dragCorner < 0) return;
        _dragCorner = -1;
        MappingOverlay.ReleaseMouseCapture();
        e.Handled = true;
    }

    private void MappingOverlay_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        SyncOverlayHitRects();
        RefreshMappingOverlay();
    }

    private void MappingOverlayExitBtn_Click(object sender, RoutedEventArgs e) => ToggleMappingEditor();

    private void SyncOverlayHitRects()
    {
        var regions = GetOverlayRegions();
        ApplyHitRects(MappingOverlay, _mappingHitRects, regions);
        ApplyHitRects(AdvancedOutputOverlay, _advancedHitRects, regions);

        // Visual clip: confined to the live output area in windowed mode so
        // wireframes/handles never draw over the chrome panels. Wall and
        // fullscreen keep the whole window since video spans every screen.
        var w = ActualWidth;
        var h = ActualHeight;
        var clipRect = _output?.WallCells is { Count: > 0 } || _output?.IsFullscreen == true
            ? new System.Windows.Rect(0, 0, w, h)
            : regions.Count > 0 ? regions[0] : new System.Windows.Rect(0, 0, w, h);
        PositionClip(MappingClip, clipRect, out _mappingClipX, out _mappingClipY);
        PositionClip(AdvancedClip, clipRect, out _advancedClipX, out _advancedClipY);
    }

    private static void PositionClip(System.Windows.Controls.Canvas clip, System.Windows.Rect r,
        out double originX, out double originY)
    {
        System.Windows.Controls.Canvas.SetLeft(clip, r.X);
        System.Windows.Controls.Canvas.SetTop(clip, r.Y);
        clip.Width = r.Width;
        clip.Height = r.Height;
        originX = r.X;
        originY = r.Y;
    }

    private System.Collections.Generic.List<System.Windows.Rect> GetOverlayRegions()
    {
        var regions = new System.Collections.Generic.List<System.Windows.Rect>();
        var w = ActualWidth;
        var h = ActualHeight;
        if (w <= 0 || h <= 0) return regions;

        if (_output?.IsFullscreen != true && LiveOutputArea is { ActualWidth: > 0, ActualHeight: > 0 })
        {
            var origin = LiveOutputArea.TranslatePoint(new System.Windows.Point(0, 0), this);
            regions.Add(new System.Windows.Rect(origin.X, origin.Y,
                LiveOutputArea.ActualWidth, LiveOutputArea.ActualHeight));
        }

        var cells = _output?.WallCells;
        if (cells is { Count: > 0 })
        {
            var consoleIndex = _project?.Current.Wall?.ConsoleScreen ?? -1;
            foreach (var cell in cells)
            {
                if (consoleIndex >= 0 && cell.ScreenIndex == consoleIndex) continue;
                regions.Add(new System.Windows.Rect(cell.X, cell.Y, cell.Width, cell.Height));
            }
        }

        if (regions.Count == 0) regions.Add(new System.Windows.Rect(0, 0, w, h));
        return regions;
    }

    private static void ApplyHitRects(System.Windows.Controls.Canvas overlay,
        System.Collections.Generic.List<System.Windows.Shapes.Rectangle> pool,
        System.Collections.Generic.List<System.Windows.Rect> regions)
    {
        while (pool.Count > regions.Count)
        {
            overlay.Children.Remove(pool[^1]);
            pool.RemoveAt(pool.Count - 1);
        }
        for (var i = 0; i < regions.Count; i++)
        {
            if (i >= pool.Count)
            {
                var rect = new System.Windows.Shapes.Rectangle
                {
                    Fill = System.Windows.Media.Brushes.Transparent,
                    IsHitTestVisible = true
                };
                pool.Add(rect);
                overlay.Children.Insert(0, rect);
            }
            var region = regions[i];
            var element = pool[i];
            System.Windows.Controls.Canvas.SetLeft(element, region.X);
            System.Windows.Controls.Canvas.SetTop(element, region.Y);
            element.Width = region.Width;
            element.Height = region.Height;
        }
    }

    private void RefreshMappingOverlay()
    {
        if (_mapping == null || MappingOverlay.Visibility != Visibility.Visible) return;
        // Usar a area real do LIVE OUTPUT (clip), nao a janela inteira.
        // Handles/quad ficam dentro do LIVE OUTPUT e coerentes com o render.
        var w = MappingClip.Width;
        var h = MappingClip.Height;
        if (w <= 0 || h <= 0) { w = MappingOverlay.ActualWidth; h = MappingOverlay.ActualHeight; }
        if (w <= 0 || h <= 0) return;

        var surfaces = _mapping.Surfaces;
        if (surfaces.Count == 0)
        {
            MappingWireframe.Points = new PointCollection();
            foreach (var handle in _mappingHandles) handle.Visibility = Visibility.Collapsed;
            MappingHintText.Text = "Sem superfícies. A adiciona uma com a mídia da cena ativa.";
            return;
        }

        var index = Math.Clamp(_mapping.SelectedIndex, 0, surfaces.Count - 1);
        var surface = surfaces[index];
        var remapFeed = _advancedOutput is { Enabled: true, UseUvRemap: true, HasRenderableSlices: true }
            && (_scenes?.Layers.Count ?? 0) > 0;
        // Shoelace area: warn when the quad collapses toward a line/point —
        // the surface would render (almost) nothing and look like a bug.
        var c0 = surface.Corners;
        var quadArea = c0.Count >= 4
            ? Math.Abs((c0[0].X * c0[1].Y + c0[1].X * c0[2].Y + c0[2].X * c0[3].Y + c0[3].X * c0[0].Y)
                     - (c0[1].X * c0[0].Y + c0[2].X * c0[1].Y + c0[3].X * c0[2].Y + c0[0].X * c0[3].Y)) / 2.0
            : 0.0;
        var degenerate = quadArea < 0.002;
        MappingHintText.Text =
            $"Superfície {index + 1}/{surfaces.Count}: {surface.Name} | mask={surface.MaskMode}\n" +
            "Arraste os cantos. A nova | Del remove | K máscara | Esc sai\n" +
            (degenerate ? "ATENÇÃO: quad degenerada (área ~0) — a superfície mal renderiza.\n" : "") +
            (remapFeed
                ? "NOTA: UV remap ativo — o feed é o programa da cena; cantos/máscara de surface só valem no modo legado. Use Tab para editar slices."
                : "");

        var points = new PointCollection();
        var corners = surface.Corners;
        for (var i = 0; i < 4 && i < corners.Count; i++)
        {
            var x = corners[i].X * w;
            var y = corners[i].Y * h;
            points.Add(new System.Windows.Point(x, y));
            System.Windows.Controls.Canvas.SetLeft(_mappingHandles[i], x - 11);
            System.Windows.Controls.Canvas.SetTop(_mappingHandles[i], y - 11);
            _mappingHandles[i].Visibility = Visibility.Visible;
        }
        MappingWireframe.Points = points;
    }

    private void BuildAdvancedOutputOverlay()
    {
        if (_advancedOutputOverlayBuilt) return;
        _advancedOutputOverlayBuilt = true;
        for (var i = 0; i < 4; i++)
        {
            var handle = new System.Windows.Shapes.Ellipse
            {
                Width = 18,
                Height = 18,
                Fill = new SolidColorBrush(System.Windows.Media.Color.FromArgb(235, 64, 224, 208)),
                Stroke = System.Windows.Media.Brushes.Black,
                StrokeThickness = 1,
                Tag = i,
                Cursor = System.Windows.Input.Cursors.SizeAll,
                Visibility = Visibility.Collapsed
            };
            handle.MouseLeftButtonDown += AdvancedOutputHandle_MouseLeftButtonDown;
            _advancedOutputHandles.Add(handle);
            AdvancedOutputHandles.Children.Add(handle);
        }
    }

    private void ToggleAdvancedOutputOverlay(bool visible)
    {
        if (_advancedOutput == null) return;
        BuildAdvancedOutputOverlay();
        if (visible && _advancedOutput.Settings.Screens.Count == 0)
            _advancedOutput.AddScreen("Screen", "", 1920, 1080);
        if (visible && _advancedOutput.SelectedScreen?.Slices.Count == 0)
            _advancedOutput.AddSlice();
        AdvancedOutputOverlay.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        if (!visible)
        {
            // Never leave a stale drag/pan armed — the next overlay open must
            // not write to a slice that is no longer selected.
            _advancedDragPoint = -1;
            _advancedDragMeshPoint = -1;
            _advancedDragMaskPoint = -1;
            _advancedDragBBox = null;
            _advancedDragSlice = null;
            _advancedMeshSnapshot = null;
            _advancedBBoxGrabInit = false;
            _advancedPanning = false;
            AdvancedOutputOverlay.ReleaseMouseCapture();
        }
        if (visible)
        {
            SyncOverlayHitRects();
            RefreshAdvancedOutputOverlay();
        }
    }

    private void AdvancedOutputHandle_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (sender is System.Windows.Shapes.Rectangle { Tag: BBoxHandleTag bbox })
        {
            var slice = _advancedOutput?.SelectedSlice;
            var mesh = slice?.OutputMesh;
            if (slice == null || mesh == null || mesh.Vertices.Count < mesh.Columns * mesh.Rows) return;
            _advancedDragBBox = bbox.Kind;
            _advancedDragSlice = slice;
            _advancedMeshSnapshot = mesh.Vertices
                .Take(mesh.Columns * mesh.Rows)
                .Select(v => new AdvancedPoint { X = v.X, Y = v.Y })
                .ToList();
            _advancedBBoxGrabInit = false;
            AdvancedOutputOverlay.CaptureMouse();
            e.Handled = true;
            return;
        }
        if (sender is System.Windows.Shapes.Ellipse { Tag: MeshHandleTag meshHandle })
        {
            _advancedDragMeshPoint = meshHandle.Index;
            AdvancedOutputOverlay.CaptureMouse();
            e.Handled = true;
            return;
        }
        if (sender is System.Windows.Shapes.Ellipse { Tag: MaskHandleTag maskHandle })
        {
            _advancedDragMaskPoint = maskHandle.Index;
            _selectedMaskPoint = maskHandle.Index;
            AdvancedOutputOverlay.CaptureMouse();
            e.Handled = true;
            return;
        }
        if (sender is System.Windows.Shapes.Ellipse { Tag: int point })
        {
            _advancedDragPoint = point;
            AdvancedOutputOverlay.CaptureMouse();
            e.Handled = true;
        }
    }

    private void AdvancedOutputOverlay_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (_advancedPanning)
        {
            var current = e.GetPosition(AdvancedOutputOverlay);
            _advancedPan += current - _advancedPanStart;
            _advancedPanStart = current;
            RefreshAdvancedOutputOverlay();
            return;
        }
        if (_advancedDragBBox != null)
        {
            HandleAdvancedBBoxDrag(e);
            return;
        }
        if (_advancedOutput == null ||
            (_advancedDragPoint < 0 && _advancedDragMeshPoint < 0 && _advancedDragMaskPoint < 0)) return;
        var slice = _advancedOutput.SelectedSlice;
        var w = AdvancedOutputOverlay.ActualWidth;
        var h = AdvancedOutputOverlay.ActualHeight;
        if (slice == null || w <= 0 || h <= 0) return;
        var pos = e.GetPosition(AdvancedOutputOverlay);
        var x = Math.Clamp((pos.X - _advancedPan.X) / w / _advancedZoom, 0, 1);
        var y = Math.Clamp((pos.Y - _advancedPan.Y) / h / _advancedZoom, 0, 1);
        if (_advancedDragMaskPoint >= 0 && slice.Mask?.Polygon is { Count: > 0 } maskPoly &&
            slice.OutputQuad.Count == 4)
        {
            var mLeft = slice.OutputQuad.Min(point => point.X);
            var mRight = slice.OutputQuad.Max(point => point.X);
            var mTop = slice.OutputQuad.Min(point => point.Y);
            var mBottom = slice.OutputQuad.Max(point => point.Y);
            var mu = Math.Abs(mRight - mLeft) < 1e-6 ? 0.0 : (x - mLeft) / (mRight - mLeft);
            var mv = Math.Abs(mBottom - mTop) < 1e-6 ? 0.0 : (y - mTop) / (mBottom - mTop);
            _advancedOutput.SetSliceMaskPoint(slice, _advancedDragMaskPoint, mu, mv);
            RefreshAdvancedOutputOverlay();
            return;
        }
        if (_advancedDragMeshPoint >= 0 && slice.OutputMesh is { } mesh && slice.OutputQuad.Count == 4)
        {
            var left = slice.OutputQuad.Min(point => point.X);
            var right = slice.OutputQuad.Max(point => point.X);
            var top = slice.OutputQuad.Min(point => point.Y);
            var bottom = slice.OutputQuad.Max(point => point.Y);
            var u = Math.Abs(right - left) < 1e-6 ? 0.0 : (x - left) / (right - left);
            var v = Math.Abs(bottom - top) < 1e-6 ? 0.0 : (y - top) / (bottom - top);
            _advancedOutput.SetMeshPoint(slice, _advancedDragMeshPoint, u, v);
            RefreshAdvancedOutputOverlay();
            return;
        }
        if (_advancedOutput.EditorMode == AdvancedOutputEditorMode.OutputTransformation)
        {
            _advancedOutput.SetOutputPoint(slice, _advancedDragPoint, x, y);
        }
        else
        {
            var rect = slice.InputRect;
            var left = rect.X;
            var top = rect.Y;
            var right = rect.X + rect.Width;
            var bottom = rect.Y + rect.Height;
            switch (_advancedDragPoint)
            {
                case 0: left = x; top = y; break;
                case 1: right = x; top = y; break;
                case 2: right = x; bottom = y; break;
                case 3: left = x; bottom = y; break;
            }
            _advancedOutput.SetInputRect(slice, Math.Min(left, right), Math.Min(top, bottom),
                Math.Abs(right - left), Math.Abs(bottom - top));
        }
        RefreshAdvancedOutputOverlay();
    }

    private void AdvancedOutputOverlay_MouseLeftButtonUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_advancedDragPoint < 0 && _advancedDragMeshPoint < 0 &&
            _advancedDragMaskPoint < 0 && _advancedDragBBox == null) return;
        _advancedDragPoint = -1;
        _advancedDragMeshPoint = -1;
        _advancedDragMaskPoint = -1;
        _advancedDragBBox = null;
        _advancedDragSlice = null;
        _advancedMeshSnapshot = null;
        _advancedBBoxGrabInit = false;
        AdvancedOutputOverlay.ReleaseMouseCapture();
        e.Handled = true;
    }

    /// <summary>
    /// Bounding-box handles shown in mesh mode: the center handle translates the
    /// whole grid and the four edge midpoints scale it along one axis (anchored
    /// at the opposite edge). Each move restores the drag-start snapshot and
    /// re-applies the transform, so scale factors never compound.
    /// </summary>
    private void HandleAdvancedBBoxDrag(System.Windows.Input.MouseEventArgs e)
    {
        var slice = _advancedDragSlice ?? _advancedOutput?.SelectedSlice;
        var mesh = slice?.OutputMesh;
        var snap = _advancedMeshSnapshot;
        var w = AdvancedOutputOverlay.ActualWidth;
        var h = AdvancedOutputOverlay.ActualHeight;
        if (_advancedOutput == null || slice == null || mesh == null || snap == null ||
            snap.Count < mesh.Columns * mesh.Rows || slice.OutputQuad.Count != 4 ||
            w <= 0 || h <= 0) return;

        var pos = e.GetPosition(AdvancedOutputOverlay);
        var x = Math.Clamp((pos.X - _advancedPan.X) / w / _advancedZoom, 0, 1);
        var y = Math.Clamp((pos.Y - _advancedPan.Y) / h / _advancedZoom, 0, 1);
        var quad = slice.OutputQuad;
        var left = quad.Min(p => p.X);
        var right = quad.Max(p => p.X);
        var top = quad.Min(p => p.Y);
        var bottom = quad.Max(p => p.Y);
        var u = Math.Abs(right - left) < 1e-6 ? 0.0 : (x - left) / (right - left);
        var v = Math.Abs(bottom - top) < 1e-6 ? 0.0 : (y - top) / (bottom - top);
        if (!_advancedBBoxGrabInit)
        {
            _advancedBBoxGrabUV = new System.Windows.Point(u, v);
            _advancedBBoxGrabInit = true;
            return;
        }

        var count = mesh.Columns * mesh.Rows;
        var minX = snap.Min(p => p.X); var maxX = snap.Max(p => p.X);
        var minY = snap.Min(p => p.Y); var maxY = snap.Max(p => p.Y);
        var kind = _advancedDragBBox!;
        bool skip;
        if (kind == "center")
        {
            var du = Math.Clamp(u - _advancedBBoxGrabUV.X, -minX, 1.0 - maxX);
            var dv = Math.Clamp(v - _advancedBBoxGrabUV.Y, -minY, 1.0 - maxY);
            skip = Math.Abs(du) < 1e-9 && Math.Abs(dv) < 1e-9;
        }
        else
        {
            var xAxis = kind is "left" or "right";
            var cur = xAxis ? u : v;
            var edge = kind switch
            {
                "left" => minX, "right" => maxX, "top" => minY, _ => maxY
            };
            var anchor = kind switch
            {
                "left" => maxX, "right" => minX, "top" => maxY, _ => minY
            };
            var denom = edge - anchor;
            if (Math.Abs(denom) < 1e-6) return;
            // The grabbed edge follows the cursor; the mesh scales proportionally
            // around the opposite edge (anchor).
            var factor = (cur - anchor) / (edge - anchor);
            skip = Math.Abs(factor - 1.0) < 1e-6 || factor <= 0.001;
            if (!skip)
            {
                for (var i = 0; i < count; i++)
                {
                    mesh.Vertices[i].X = snap[i].X;
                    mesh.Vertices[i].Y = snap[i].Y;
                }
                _advancedOutput.ScaleMesh(slice, xAxis, anchor, factor);
                RefreshAdvancedOutputOverlay();
            }
            return;
        }

        if (skip) return;
        for (var i = 0; i < count; i++)
        {
            mesh.Vertices[i].X = snap[i].X;
            mesh.Vertices[i].Y = snap[i].Y;
        }
        _advancedOutput.TranslateMesh(slice, u - _advancedBBoxGrabUV.X, v - _advancedBBoxGrabUV.Y);
        RefreshAdvancedOutputOverlay();
    }

    private void AdvancedOutputOverlay_MouseRightButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        _advancedPanning = true;
        _advancedPanStart = e.GetPosition(AdvancedOutputOverlay);
        AdvancedOutputOverlay.CaptureMouse();
        e.Handled = true;
    }

    private void AdvancedOutputOverlay_MouseRightButtonUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        _advancedPanning = false;
        AdvancedOutputOverlay.ReleaseMouseCapture();
        e.Handled = true;
    }

    private void AdvancedOutputOverlay_MouseWheel(object sender, System.Windows.Input.MouseWheelEventArgs e)
    {
        var oldZoom = _advancedZoom;
        _advancedZoom = Math.Clamp(_advancedZoom * (e.Delta > 0 ? 1.1 : 1.0 / 1.1), 0.5, 4.0);
        var cursor = e.GetPosition(AdvancedOutputOverlay);
        _advancedPan = new System.Windows.Point(
            cursor.X - (cursor.X - _advancedPan.X) * _advancedZoom / oldZoom,
            cursor.Y - (cursor.Y - _advancedPan.Y) * _advancedZoom / oldZoom);
        RefreshAdvancedOutputOverlay();
        e.Handled = true;
    }

    private void AdvancedOutputOverlay_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        SyncOverlayHitRects();
        RefreshAdvancedOutputOverlay();
    }

    private void AdvancedOutputOverlayExitBtn_Click(object sender, RoutedEventArgs e) => CloseAdvancedOutputOverlay();

    private void CloseAdvancedOutputOverlay()
    {
        ToggleAdvancedOutputOverlay(false);
        if (string.Equals(_workspaceMode, "mapping", StringComparison.OrdinalIgnoreCase))
        {
            _workspaceMode = "live";
            RefreshWorkspaceMode();
        }
        StatusText.Text = "Status: Live Output ativo";
        _logger?.Info("[Mapping] advanced output editor closed");
    }

    private void RefreshAdvancedOutputOverlay()
    {
        if (_advancedOutput == null || AdvancedOutputOverlay.Visibility != Visibility.Visible) return;
        var slice = _advancedOutput.SelectedSlice;
        var w = AdvancedOutputOverlay.ActualWidth;
        var h = AdvancedOutputOverlay.ActualHeight;
        if (slice == null || w <= 0 || h <= 0)
        {
            AdvancedOutputWireframe.Points = new PointCollection();
            AdvancedOutputMaskWire.Points = new PointCollection();
            foreach (var handle in _advancedOutputHandles) handle.Visibility = Visibility.Collapsed;
            foreach (var handle in _advancedMeshHandles) handle.Visibility = Visibility.Collapsed;
            foreach (var handle in _advancedMaskHandles) handle.Visibility = Visibility.Collapsed;
            foreach (var handle in _advancedBBoxHandles) handle.Visibility = Visibility.Collapsed;
            AdvancedOutputHintText.Text = "Sem slice. Use + em SLICES no painel // MAPPING CONTEXT ou pressione Tab novamente.";
            return;
        }

        RefreshAdvancedMaskOverlay(slice);

        var mesh = slice.OutputMesh;
        var hasMesh = mesh?.Columns >= 2 && mesh.Rows >= 2 &&
                      mesh.Vertices.Count >= mesh.Columns * mesh.Rows;
        EnsureAdvancedMeshHandles(hasMesh ? mesh!.Columns * mesh.Rows : 0);
        EnsureAdvancedBBoxHandles();
        foreach (var handle in _advancedOutputHandles) handle.Visibility = hasMesh ? Visibility.Collapsed : Visibility.Visible;
        foreach (var handle in _advancedMeshHandles) handle.Visibility = Visibility.Collapsed;
        foreach (var handle in _advancedBBoxHandles) handle.Visibility = hasMesh ? Visibility.Visible : Visibility.Collapsed;

        if (hasMesh)
        {
            var cols = mesh!.Columns;
            var rows = mesh.Rows;
            var boundary = new PointCollection();
            var minX = double.MaxValue; var maxX = double.MinValue;
            var minY = double.MaxValue; var maxY = double.MinValue;
            for (var index = 0; index < cols * rows; index++)
            {
                var vertex = mesh.Vertices[index];
                minX = Math.Min(minX, vertex.X); maxX = Math.Max(maxX, vertex.X);
                minY = Math.Min(minY, vertex.Y); maxY = Math.Max(maxY, vertex.Y);
                var point = BilinearOutputPoint(slice.OutputQuad, vertex.X, vertex.Y);
                var x = point.X * w * _advancedZoom + _advancedPan.X - _advancedClipX;
                var y = point.Y * h * _advancedZoom + _advancedPan.Y - _advancedClipY;
                Canvas.SetLeft(_advancedMeshHandles[index], x - 5);
                Canvas.SetTop(_advancedMeshHandles[index], y - 5);
                _advancedMeshHandles[index].Visibility = Visibility.Visible;
            }
            // Boundary loop (top row L→R, right col, bottom row R→L, left col)
            // gives the operator the deformed outline; interior vertices show
            // as handles. Smooth mode still renders the patch boundary through
            // the same edge vertices, so this outline stays accurate.
            for (var c = 0; c < cols; c++) boundary.Add(MeshHandleScreenPoint(slice, 0, c));
            for (var r = 1; r < rows; r++) boundary.Add(MeshHandleScreenPoint(slice, r, cols - 1));
            for (var c = cols - 2; c >= 0; c--) boundary.Add(MeshHandleScreenPoint(slice, rows - 1, c));
            for (var r = rows - 2; r >= 1; r--) boundary.Add(MeshHandleScreenPoint(slice, r, 0));
            boundary.Add(boundary[0]);
            AdvancedOutputWireframe.Points = boundary;
            // Bounding-box handles: center translates, edge midpoints scale.
            var midX = (minX + maxX) * 0.5;
            var midY = (minY + maxY) * 0.5;
            var bboxUV = new (string Kind, double U, double V)[]
            {
                ("center", midX, midY), ("left", minX, midY), ("right", maxX, midY),
                ("top", midX, minY), ("bottom", midX, maxY)
            };
            for (var i = 0; i < _advancedBBoxHandles.Count && i < bboxUV.Length; i++)
            {
                var p = MeshHandleScreenPoint(slice, bboxUV[i].U, bboxUV[i].V);
                Canvas.SetLeft(_advancedBBoxHandles[i], p.X - 5);
                Canvas.SetTop(_advancedBBoxHandles[i], p.Y - 5);
            }
            AdvancedOutputHintText.Text =
                $"Tela {_advancedOutput.SelectedScreenIndex + 1} | Slice {_advancedOutput.SelectedSliceIndex + 1} | " +
                $"mesh={cols}×{rows}{(mesh.Smooth ? " smooth" : "")} | modo={_advancedOutput.EditorMode}\n" +
                "Pontos = vértices | quadrados azuis: centro move, bordas escalam | roda = zoom | botão direito = pan" +
                (slice.Mask is { Enabled: true } && slice.Mask.Polygon is { Count: >= 3 }
                    ? " | rosa = máscara" : "");
            return;
        }

        var source = _advancedOutput.EditorMode == AdvancedOutputEditorMode.OutputTransformation
            ? slice.OutputQuad
            : new List<AdvancedPoint>
            {
                new() { X = slice.InputRect.X, Y = slice.InputRect.Y },
                new() { X = slice.InputRect.X + slice.InputRect.Width, Y = slice.InputRect.Y },
                new() { X = slice.InputRect.X + slice.InputRect.Width, Y = slice.InputRect.Y + slice.InputRect.Height },
                new() { X = slice.InputRect.X, Y = slice.InputRect.Y + slice.InputRect.Height }
            };
        var points = new PointCollection();
        for (var i = 0; i < 4; i++)
        {
            var x = source[i].X * w * _advancedZoom + _advancedPan.X - _advancedClipX;
            var y = source[i].Y * h * _advancedZoom + _advancedPan.Y - _advancedClipY;
            points.Add(new System.Windows.Point(x, y));
            System.Windows.Controls.Canvas.SetLeft(_advancedOutputHandles[i], x - 9);
            System.Windows.Controls.Canvas.SetTop(_advancedOutputHandles[i], y - 9);
            _advancedOutputHandles[i].Visibility = Visibility.Visible;
        }
        AdvancedOutputWireframe.Points = points;
        AdvancedOutputHintText.Text =
            $"Tela {_advancedOutput.SelectedScreenIndex + 1} | Slice {_advancedOutput.SelectedSliceIndex + 1} | " +
            $"modo={_advancedOutput.EditorMode} | zoom={_advancedZoom:0.00}\n" +
            "Arraste os vértices. Roda do mouse = zoom | botão direito = pan | Tab alterna modo" +
            (slice.Mask is { Enabled: true } && slice.Mask.Polygon is { Count: >= 3 }
                ? " | rosa = máscara" : "");
    }

    private sealed class MeshHandleTag
    {
        public int Index { get; init; }
    }

    private sealed class MaskHandleTag
    {
        public int Index { get; init; }
    }

    private sealed class BBoxHandleTag
    {
        public string Kind { get; init; } = "";
    }

    /// <summary>
    /// Draws the slice mask polygon (magenta dashed) through the output quad and
    /// positions one draggable handle per vertex. Only the first 32 vertices are
    /// editable — the shaders truncate the uniform array at the same limit.
    /// </summary>
    private void RefreshAdvancedMaskOverlay(AdvancedSliceData slice)
    {
        var polygon = slice.Mask is { Enabled: true } ? slice.Mask.Polygon : null;
        var editable = polygon is { Count: >= 3 }
            ? Math.Min(polygon.Count, 32)
            : 0;
        var points = new PointCollection();
        if (editable > 0)
        {
            for (var i = 0; i < editable; i++)
                points.Add(MeshHandleScreenPoint(slice, polygon![i].X, polygon[i].Y));
            points.Add(points[0]);
        }
        AdvancedOutputMaskWire.Points = points;
        EnsureAdvancedMaskHandles(editable);
        for (var i = 0; i < _advancedMaskHandles.Count; i++)
        {
            var visible = i < editable;
            _advancedMaskHandles[i].Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            if (!visible) continue;
            var p = MeshHandleScreenPoint(slice, polygon![i].X, polygon[i].Y);
            Canvas.SetLeft(_advancedMaskHandles[i], p.X - 5);
            Canvas.SetTop(_advancedMaskHandles[i], p.Y - 5);
        }
    }

    private void EnsureAdvancedMaskHandles(int count)
    {
        while (_advancedMaskHandles.Count < count)
        {
            var index = _advancedMaskHandles.Count;
            var handle = new System.Windows.Shapes.Ellipse
            {
                Width = 9,
                Height = 9,
                Fill = new SolidColorBrush(Color.FromArgb(230, 255, 64, 208)),
                Stroke = Brushes.Black,
                StrokeThickness = 1,
                Tag = new MaskHandleTag { Index = index },
                Cursor = System.Windows.Input.Cursors.SizeAll,
                Visibility = Visibility.Collapsed
            };
            handle.MouseLeftButtonDown += AdvancedOutputHandle_MouseLeftButtonDown;
            _advancedMaskHandles.Add(handle);
            AdvancedOutputHandles.Children.Add(handle);
        }
    }

    private void EnsureAdvancedMeshHandles(int count)
    {
        while (_advancedMeshHandles.Count < count)
        {
            var index = _advancedMeshHandles.Count;
            var handle = new System.Windows.Shapes.Ellipse
            {
                Width = 10,
                Height = 10,
                Fill = new SolidColorBrush(Color.FromArgb(230, 255, 190, 64)),
                Stroke = Brushes.Black,
                StrokeThickness = 1,
                Tag = new MeshHandleTag { Index = index },
                Cursor = System.Windows.Input.Cursors.SizeAll,
                Visibility = Visibility.Collapsed
            };
            handle.MouseLeftButtonDown += AdvancedOutputHandle_MouseLeftButtonDown;
            _advancedMeshHandles.Add(handle);
            AdvancedOutputHandles.Children.Add(handle);
        }
    }

    private static readonly string[] BBoxHandleKinds = { "center", "left", "right", "top", "bottom" };

    private void EnsureAdvancedBBoxHandles()
    {
        while (_advancedBBoxHandles.Count < BBoxHandleKinds.Length)
        {
            var handle = new System.Windows.Shapes.Rectangle
            {
                Width = 10,
                Height = 10,
                Fill = new SolidColorBrush(Color.FromArgb(230, 120, 220, 255)),
                Stroke = Brushes.Black,
                StrokeThickness = 1,
                Tag = new BBoxHandleTag { Kind = BBoxHandleKinds[_advancedBBoxHandles.Count] },
                Cursor = System.Windows.Input.Cursors.SizeAll,
                Visibility = Visibility.Collapsed
            };
            handle.MouseLeftButtonDown += AdvancedOutputHandle_MouseLeftButtonDown;
            _advancedBBoxHandles.Add(handle);
            AdvancedOutputHandles.Children.Add(handle);
        }
    }

    private System.Windows.Point MeshHandleScreenPoint(AdvancedSliceData slice, double u, double v)
    {
        var w = AdvancedOutputOverlay.ActualWidth;
        var h = AdvancedOutputOverlay.ActualHeight;
        var point = BilinearOutputPoint(slice.OutputQuad, u, v);
        return new System.Windows.Point(
            point.X * w * _advancedZoom + _advancedPan.X - _advancedClipX,
            point.Y * h * _advancedZoom + _advancedPan.Y - _advancedClipY);
    }

    private static AdvancedPoint BilinearOutputPoint(IReadOnlyList<AdvancedPoint> quad, double u, double v)
    {
        var topX = quad[0].X + (quad[1].X - quad[0].X) * u;
        var topY = quad[0].Y + (quad[1].Y - quad[0].Y) * u;
        var bottomX = quad[3].X + (quad[2].X - quad[3].X) * u;
        var bottomY = quad[3].Y + (quad[2].Y - quad[3].Y) * u;
        return new AdvancedPoint
        {
            X = topX + (bottomX - topX) * v,
            Y = topY + (bottomY - topY) * v
        };
    }

    private int _screenIndex = -1;
    private bool _fullscreenRequested;
    private bool _wallRequested;
    private bool _wallQuadsRequested;
    private string? _dataDirArg;
    private string? _projectFileArg;
    private List<int>? _wallScreensArg;
    private int? _wallConsoleArg;
    private float? _renderScaleArg;
    private List<int>? _wallScenesArg;
    private bool _wallMirrorArg;
    private bool _programOutRequested;
    private bool _installRequested;
    private int? _outScreenArg;
    private string? _outResArg;
    private bool _smokeWall;
    private bool _smokeWallDone;
    private string _smokeWallStatus = "na";
    private string? _smokeWallOldJson;
    private bool _smokeWallMirrorSet;

    private void ParseArgs(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            var a = args[i];
            if (a.Equals("--smoke-seconds", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                int.TryParse(args[++i], NumberStyles.Integer, CultureInfo.InvariantCulture, out _smokeSeconds);
            else if (a.StartsWith("--smoke-seconds=", StringComparison.OrdinalIgnoreCase))
                int.TryParse(a.Split('=', 2)[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out _smokeSeconds);
            else if (a.Equals("--simulate-failure-at", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                int.TryParse(args[++i], NumberStyles.Integer, CultureInfo.InvariantCulture, out _simulateFailureAt);
            else if (a.StartsWith("--simulate-failure-at=", StringComparison.OrdinalIgnoreCase))
                int.TryParse(a.Split('=', 2)[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out _simulateFailureAt);
            else if (a.Equals("--freeze-at", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                int.TryParse(args[++i], NumberStyles.Integer, CultureInfo.InvariantCulture, out _freezeAtSeconds);
            else if (a.StartsWith("--freeze-at=", StringComparison.OrdinalIgnoreCase))
                int.TryParse(a.Split('=', 2)[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out _freezeAtSeconds);
            else if (a.Equals("--smoke-exit", StringComparison.OrdinalIgnoreCase))
                _smokeExit = true;
            else if (a.Equals("--smoke-project-roundtrip", StringComparison.OrdinalIgnoreCase))
                _smokeProjectRoundtrip = true;
            else if (a.Equals("--smoke-record", StringComparison.OrdinalIgnoreCase))
                _smokeRecord = true;
            else if (a.Equals("--record", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                _recordArg = args[++i];
            else if (a.StartsWith("--record=", StringComparison.OrdinalIgnoreCase))
                _recordArg = a.Split('=', 2)[1];
            else if (a.Equals("--smoke-autosave", StringComparison.OrdinalIgnoreCase))
                _smokeAutosave = true;
            else if (a.Equals("--smoke-media", StringComparison.OrdinalIgnoreCase))
                _smokeMedia = true;
            else if (a.Equals("--smoke-webcam", StringComparison.OrdinalIgnoreCase))
                _smokeWebcam = true;
            else if (a.Equals("--smoke-video", StringComparison.OrdinalIgnoreCase))
                _smokeVideo = true;
            else if (a.Equals("--smoke-output", StringComparison.OrdinalIgnoreCase))
                _smokeOutput = true;
            else if (a.Equals("--smoke-latency", StringComparison.OrdinalIgnoreCase))
                _smokeLatency = true;
            else if (a.Equals("--smoke-scenes", StringComparison.OrdinalIgnoreCase))
                _smokeScenes = true;
            else if (a.Equals("--smoke-mapping", StringComparison.OrdinalIgnoreCase))
                _smokeMapping = true;
            else if (a.Equals("--uv-remap", StringComparison.OrdinalIgnoreCase))
                _uvRemapArg = true;
            else if (a.Equals("--smoke-midi", StringComparison.OrdinalIgnoreCase))
                _smokeMidi = true;
            else if (a.Equals("--smoke-piano", StringComparison.OrdinalIgnoreCase))
                _smokePiano = true;
            else if (a.Equals("--smoke-kinect", StringComparison.OrdinalIgnoreCase))
                _smokeKinect = true;
            else if (a.Equals("--smoke-kinect-source", StringComparison.OrdinalIgnoreCase))
                _smokeKinectSource = true;
            else if (a.Equals("--smoke-tracking", StringComparison.OrdinalIgnoreCase))
                _smokeTracking = true;
            else if (a.Equals("--probe", StringComparison.OrdinalIgnoreCase))
                _probeArg = true;
            else if (a.Equals("--kinect", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                _startupKinectMode = args[++i].Trim().ToLowerInvariant();
            else if (a.Equals("--smoke-audio", StringComparison.OrdinalIgnoreCase))
                _smokeAudio = true;
            else if (a.Equals("--smoke-shader", StringComparison.OrdinalIgnoreCase))
                _smokeShader = true;
            else if (a.Equals("--smoke-generative", StringComparison.OrdinalIgnoreCase))
                _smokeGenerative = true;
            else if (a.Equals("--generative", StringComparison.OrdinalIgnoreCase))
                _generativeArg = true;
            else if (a.Equals("--smoke-cinema", StringComparison.OrdinalIgnoreCase))
                _smokeCinema = true;
            else if (a.Equals("--smoke-videoart", StringComparison.OrdinalIgnoreCase))
                _smokeVideoArt = true;
            else if (a.Equals("--cinema", StringComparison.OrdinalIgnoreCase))
                _cinemaArg = true;
            else if (a.Equals("--ltc-demo", StringComparison.OrdinalIgnoreCase))
                _ltcDemo = true;
            else if (a.Equals("--pcm-file", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                _pcmFileArg = args[++i];
            else if (a.StartsWith("--pcm-file=", StringComparison.OrdinalIgnoreCase))
                _pcmFileArg = a.Split('=', 2)[1];
            else if (a.Equals("--shader", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                _shaderArg = args[++i];
            else if (a.StartsWith("--shader=", StringComparison.OrdinalIgnoreCase))
                _shaderArg = a.Split('=', 2)[1];
            else if (a.Equals("--shader-dir", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                _shaderDirArg = args[++i];
            else if (a.StartsWith("--shader-dir=", StringComparison.OrdinalIgnoreCase))
                _shaderDirArg = a.Split('=', 2)[1];
            else if (a.Equals("--audio-driver", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                _audioDriverArg = args[++i].Trim().ToLowerInvariant();
            else if (a.StartsWith("--audio-driver=", StringComparison.OrdinalIgnoreCase))
                _audioDriverArg = a.Split('=', 2)[1].Trim().ToLowerInvariant();
            else if (a.Equals("--audio", StringComparison.OrdinalIgnoreCase))
                _audioArg = true;
            else if (a.Equals("--audio-in", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                _audioInSpec = args[++i];
                _audioArg = true;
            }
            else if (a.StartsWith("--audio-in=", StringComparison.OrdinalIgnoreCase))
            {
                _audioInSpec = a.Split('=', 2)[1];
                _audioArg = true;
            }
            else if (a.Equals("--piano", StringComparison.OrdinalIgnoreCase))
                _pianoArg = true;
            else if (a.Equals("--piano-webcam", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                _pianoWebcamSpec = args[++i];
            else if (a.StartsWith("--piano-webcam=", StringComparison.OrdinalIgnoreCase))
                _pianoWebcamSpec = a.Split('=', 2)[1];
            else if (a.Equals("--midi-in", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                _midiInSpec = args[++i];
            else if (a.StartsWith("--midi-in=", StringComparison.OrdinalIgnoreCase))
                _midiInSpec = a.Split('=', 2)[1];
            else if (a.Equals("--midi-out", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                _midiOutSpec = args[++i];
            else if (a.StartsWith("--midi-out=", StringComparison.OrdinalIgnoreCase))
                _midiOutSpec = a.Split('=', 2)[1];
            else if (a.Equals("--soak-switch-seconds", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                int.TryParse(args[++i], NumberStyles.Integer, CultureInfo.InvariantCulture, out _soakSwitchSeconds);
            else if (a.StartsWith("--soak-switch-seconds=", StringComparison.OrdinalIgnoreCase))
                int.TryParse(a.Split('=', 2)[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out _soakSwitchSeconds);
            else if (a.Equals("--list-cameras", StringComparison.OrdinalIgnoreCase))
                _listCameras = true;
            else if (a.Equals("--list-audio", StringComparison.OrdinalIgnoreCase))
                _listAudio = true;
            else if ((a.Equals("--webcam", StringComparison.OrdinalIgnoreCase)) && i + 1 < args.Length)
            {
                var spec = args[++i];
                _webcamUri = spec.StartsWith("webcam:", StringComparison.OrdinalIgnoreCase) ? spec : "webcam:" + spec;
                _webcamUriFromArgs = true;
            }
            else if (a.StartsWith("--webcam=", StringComparison.OrdinalIgnoreCase))
            {
                var spec = a.Split('=', 2)[1];
                _webcamUri = spec.StartsWith("webcam:", StringComparison.OrdinalIgnoreCase) ? spec : "webcam:" + spec;
                _webcamUriFromArgs = true;
            }
            else if (a.Equals("--screen", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                int.TryParse(args[++i], NumberStyles.Integer, CultureInfo.InvariantCulture, out _screenIndex);
            else if (a.StartsWith("--screen=", StringComparison.OrdinalIgnoreCase))
                int.TryParse(a.Split('=', 2)[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out _screenIndex);
            else if (a.Equals("--fullscreen", StringComparison.OrdinalIgnoreCase))
                _fullscreenRequested = true;
            else if (a.Equals("--wall", StringComparison.OrdinalIgnoreCase))
                _wallRequested = true;
            else if (a.Equals("--wall-quads", StringComparison.OrdinalIgnoreCase))
            {
                _wallRequested = true;
                _wallQuadsRequested = true;
            }
            else if (a.Equals("--wall-screens", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                _wallScreensArg = ParseIntList(args[++i]);
            else if (a.StartsWith("--wall-screens=", StringComparison.OrdinalIgnoreCase))
                _wallScreensArg = ParseIntList(a.Split('=', 2)[1]);
            else if (a.Equals("--wall-scenes", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                _wallScenesArg = ParseIntList(args[++i]);
            else if (a.StartsWith("--wall-scenes=", StringComparison.OrdinalIgnoreCase))
                _wallScenesArg = ParseIntList(a.Split('=', 2)[1]);
            else if (a.Equals("--wall-mirror", StringComparison.OrdinalIgnoreCase))
                _wallMirrorArg = true;
            else if (a.Equals("--wall-console", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                if (int.TryParse(args[++i], NumberStyles.Integer, CultureInfo.InvariantCulture, out var wc)) _wallConsoleArg = wc;
            }
            else if (a.StartsWith("--wall-console=", StringComparison.OrdinalIgnoreCase))
            {
                if (int.TryParse(a.Split('=', 2)[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var wc)) _wallConsoleArg = wc;
            }
            else if (a.Equals("--program-out", StringComparison.OrdinalIgnoreCase))
                _programOutRequested = true;
            else if (a.Equals("--install", StringComparison.OrdinalIgnoreCase))
            {
                // Modo instalacao (Fase 15): saida limpa fullscreen no display
                // alvo sem dialogs — o console fica no monitor principal.
                _installRequested = true;
                _programOutRequested = true;
            }
            else if (a.StartsWith("--out-screen=", StringComparison.OrdinalIgnoreCase))
            {
                if (int.TryParse(a.Split('=', 2)[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var os)) _outScreenArg = os;
            }
            else if (a.StartsWith("--out-res=", StringComparison.OrdinalIgnoreCase))
                _outResArg = a.Split('=', 2)[1].Trim().ToLowerInvariant();
            else if (a.StartsWith("--render-scale=", StringComparison.OrdinalIgnoreCase))
            {
                if (float.TryParse(a.Split('=', 2)[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var rs))
                    _renderScaleArg = rs;
            }
            else if (a.Equals("--data-dir", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                _dataDirArg = args[++i];
            else if (a.StartsWith("--data-dir=", StringComparison.OrdinalIgnoreCase))
                _dataDirArg = a.Split('=', 2)[1];
            else if (a.Equals("--project", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                _projectFileArg = args[++i];
            else if (a.StartsWith("--project=", StringComparison.OrdinalIgnoreCase))
                _projectFileArg = a.Split('=', 2)[1];
            else if (a.Equals("--smoke-wall", StringComparison.OrdinalIgnoreCase))
            {
                _smokeWall = true;
                _smokeWallDone = false;
                _smokeWallMirrorSet = false;
            }
            else if ((a.Equals("--media", StringComparison.OrdinalIgnoreCase) || a.Equals("--media-file", StringComparison.OrdinalIgnoreCase)) && i + 1 < args.Length)
                _mediaFile = args[++i];
            else if (a.StartsWith("--media=", StringComparison.OrdinalIgnoreCase))
                _mediaFile = a.Split('=', 2)[1];
            else if (a.StartsWith("--media-file=", StringComparison.OrdinalIgnoreCase))
                _mediaFile = a.Split('=', 2)[1];
            else if (a.Equals("--no-dialog", StringComparison.OrdinalIgnoreCase))
            { /* handled in App */ }
        }
    }

    private static List<int> ParseIntList(string text)
    {
        var list = new List<int>();
        foreach (var part in (text ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            if (int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v))
                list.Add(v);
        return list;
    }

    /// <summary>Screens other than the primary one, in AllScreens order.</summary>
    private List<int> DefaultWallScreens()
    {
        var list = new List<int>();
        var count = _output?.ScreensCount ?? 0;
        for (var i = 1; i < count; i++) list.Add(i);
        return list;
    }

    /// <summary>W key / wall toggle: quadrants off->on->off, or screens wall.</summary>
    private void ToggleWall()
    {
        var wall = _project!.Current.Wall;
        var programOutActive = _programOutWindow != null;
        if (wall.Quadrants || _output!.WallActive || (wall.Enabled && programOutActive))
        {
            wall.Quadrants = false;
            wall.Enabled = false;
            _output!.SetWall(Array.Empty<int>());
            if (programOutActive) CloseProgramOut();
            _scenes?.InvalidateWallCache();
            _project.MarkDirty("wall");
            _logger?.Info("[Wall] off");
            StatusText.Text = "Status: wall off";
            return;
        }

        var screens = wall.Screens.Count > 0 ? wall.Screens : DefaultWallScreens();
        if (screens.Count == 0)
        {
            StatusText.Text = "Status: wall precisa de 2+ telas";
            return;
        }

        // Coerencia de operacao (sempre): UI na tela principal, fullscreen limpo
        // no display de saida. Para 1 tela de saida (caso comum: projetor/Display 2)
        // usa ProgramOut dedicado (clean feed) e mantem a UI na tela 1.
        // Para 2+ telas de saida, usa o modo wall span (multi-tela real).
        var primaryIdx = 0;
        try
        {
            var all = Forms.Screen.AllScreens;
            primaryIdx = Array.FindIndex(all, s => s.Primary);
            if (primaryIdx < 0) primaryIdx = 0;
        }
        catch { }

        var outputScreens = screens.Where(s => s != primaryIdx).Distinct().ToList();
        if (outputScreens.Count == 0) outputScreens = screens;

        wall.Enabled = true;
        wall.Screens = outputScreens;
        wall.ConsoleScreen = primaryIdx;
        _project.MarkDirty("wall");

        if (outputScreens.Count == 1)
        {
            // UI na tela 1 + fullscreen limpo no display 2 (ProgramOut).
            OpenProgramOut(outputScreens[0],
                _project.Current.ProgramOut.Width, _project.Current.ProgramOut.Height);
            _logger?.Info($"[Wall] on (program-out) ui=primary output={outputScreens[0]}");
            StatusText.Text = $"Status: wall (OUT) -> tela {outputScreens[0] + 1}";
        }
        else
        {
            _output.SetWall(outputScreens);
            _logger?.Info($"[Wall] on screens=[{string.Join(",", outputScreens)}] console={primaryIdx}");
            StatusText.Text = $"Status: wall {outputScreens.Count} telas";
        }
    }

    /// <summary>Apply --wall args and the persisted wall config at startup.</summary>
    private void ApplyWallConfig()
    {
        if (_output == null || _project == null) return;
        var wall = _project.Current.Wall;
        if (_wallRequested)
        {
            wall.Enabled = true;
            wall.Quadrants = _wallQuadsRequested;
            if (_wallScreensArg is { Count: > 0 }) wall.Screens = _wallScreensArg;
            else if (wall.Screens.Count == 0) wall.Screens = DefaultWallScreens();
            if (_wallScenesArg is { Count: > 0 }) wall.Scenes = _wallScenesArg;
            if (_wallMirrorArg) wall.Mirror = true;
            if (_wallConsoleArg is { } wc) wall.ConsoleScreen = wc;
            _project.MarkDirty("wall");
        }
        else
        {
            // MadMapper-style: fullscreen/wall is a manual toggle (W key,
            // WALL button or --wall args) — always boot into the windowed
            // console so the operator UI is visible on launch.
            wall.Enabled = false;
            wall.Quadrants = false;
            return;
        }
        if (!wall.Enabled) return;
        if (wall.Quadrants)
        {
            _logger?.Info("[Wall] quadrants mode on");
            return;
        }
        if (wall.Screens.Count > 0)
        {
            // Coerencia de operacao: UI na tela principal, fullscreen limpo no display.
            // 1 tela de saida -> ProgramOut (clean feed) mantendo UI na tela 1.
            // 2+ telas de saida -> wall span multi-tela.
            var primaryIdx = 0;
            try { var all = Forms.Screen.AllScreens; primaryIdx = Array.FindIndex(all, s => s.Primary); if (primaryIdx < 0) primaryIdx = 0; } catch { }
            var outputScreens = wall.Screens.Where(s => s != primaryIdx).Distinct().ToList();
            if (outputScreens.Count == 0) outputScreens = wall.Screens;
            wall.Screens = outputScreens;
            if (wall.ConsoleScreen < 0) wall.ConsoleScreen = primaryIdx;
            if (outputScreens.Count == 1)
            {
                _programOutRequested = true;
                _outScreenArg = outputScreens[0];
                _logger?.Info($"[Wall] --wall => program-out on {outputScreens[0]}, UI on primary");
            }
            else
            {
                _output.SetWall(outputScreens);
            }
        }
    }

    private static int NormSceneIndex(int scene, int sceneCount)
        => sceneCount <= 0 ? 0 : ((scene % sceneCount) + sceneCount) % sceneCount;

    /// <summary>
    /// Push wall cells into the renderer every frame: quadrants of the current
    /// viewport, or one cell per wall screen mapped to its scene index.
    /// </summary>
    private void SyncWallCells()
    {
        if (_render == null || _project == null || _output == null)
        {
            _render?.SetWallCells(null);
            return;
        }

        var wall = _project.Current.Wall;
        SyncWallSources(wall.Enabled && wall.Quadrants ? wall : null);
        if (!wall.Enabled)
        {
            _render.SetWallCells(null);
            _render.WallMirror = false;
            return;
        }
        _render.WallMirror = wall.Mirror;
        // Console-screen mode (Resolume/MadMapper style): one program across
        // the whole window union — no per-screen cells — with chrome confined
        // to the console screen. Mapping and overlays work across both screens.
        if (wall.ConsoleScreen >= 0)
        {
            _render.SetWallCells(null);
            return;
        }
        var sceneCount = Math.Max(1, _project.Current.Scenes.Count);
        var list = new List<RenderModule.WallCell>();

        if (wall.Quadrants)
        {
            var w = _render.ProgramOutEnabled ? _render.ProgramOutWidth : _render.ViewportWidth;
            var h = _render.ProgramOutEnabled ? _render.ProgramOutHeight : _render.ViewportHeight;
            if (w > 8 && h > 8)
            {
                var hw = w / 2;
                var hh = h / 2;
                for (var i = 0; i < 4; i++)
                {
                    // cell coords are top-down (window space); GL viewport is bottom-up
                    var tx = i % 2 == 0 ? 0 : hw;
                    var ty = i < 2 ? 0 : hh;
                    var tw = i % 2 == 0 ? hw : w - hw;
                    var th = i < 2 ? hh : h - hh;
                    var gx = tx;
                    var gy = h - ty - th;
                    var scene = wall.Scenes.Count > i ? wall.Scenes[i] : i;
                    var shader = wall.Shaders != null && i < wall.Shaders.Count ? wall.Shaders[i] : "";
                    var enabled = wall.IsCellVisible(i);
                    var uri = wall.Sources != null && i < wall.Sources.Count ? wall.Sources[i] : "";
                    var overrideSource = !string.IsNullOrEmpty(uri);
                    var source = overrideSource && _wallSources.TryGetValue(uri, out var lease) ? lease.Source : null;
                    var calibration = wall.Calibrations != null && i < wall.Calibrations.Count ? wall.Calibrations[i] : null;
                    list.Add(new RenderModule.WallCell(gx, gy, tw, th, NormSceneIndex(scene, sceneCount), shader, enabled, source, overrideSource, calibration));
                }
            }
        }
        else if (_output.WallActive)
        {
            var vh = _render.ViewportHeight;
            // WallCellRect arrives in WPF DIPs relative to the union origin;
            // the GL viewport works in physical pixels.
            var px = _render.DipToPixelScale;
            var i = 0;
            foreach (var c in _output.WallCells)
            {
                var scene = wall.Scenes.Count > i ? wall.Scenes[i] : i;
                var gx = (int)Math.Round(c.X * px);
                var gy = vh - (int)Math.Round((c.Y + c.Height) * px);
                var gw = Math.Max(1, (int)Math.Round(c.Width * px));
                var gh = Math.Max(1, (int)Math.Round(c.Height * px));
                var shader = wall.Shaders != null && i < wall.Shaders.Count ? wall.Shaders[i] : "";
                var calibration = wall.Calibrations != null && i < wall.Calibrations.Count ? wall.Calibrations[i] : null;
                list.Add(new RenderModule.WallCell(gx, gy, gw, gh,
                    NormSceneIndex(scene, sceneCount), shader, Calibration: calibration));
                i++;
            }
        }

        _render.SetWallCells(list.Count > 0 ? list : null);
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

        _modules = new ModuleManager(_logger);
        var defaultProjectPath = Path.Combine(DataDir, "projects", "default.vjs0le.json");
        _project = new ProjectModule(_logger, _projectFileArg ?? defaultProjectPath,
            rememberRecent: _projectFileArg == null);
        _logger.Info($"[Project] Requested path: {_projectFileArg ?? defaultProjectPath} remember={_projectFileArg == null}");
        _media = new MediaModule(_logger);
        _render = new RenderModule(GlControl, _logger);
         _render.MonitorFramesReady += OnMonitorFramesReady;
        _render.ProgramFramesReady += OnProgramFramesReady;
        // glFinish-based: measures submit->GPU-complete, stalls the pipeline,
        // so it only runs for the dedicated latency smoke.
        _render.MeasureLatency = _smokeLatency;
        if (_renderScaleArg is { } rs) _render.RenderScale = rs;
        _output = new OutputModule(this, _logger, _ => UpdateChromeVisibility());
        _scenes = new SceneModule(_project, _media, _logger);
        _midi = new MidiModule(_project, _scenes, _logger, _midiInSpec, _midiOutSpec);
        _midi.MappingsChanged += OnMidiMappingsChanged;
        _midi.SelectLayerRequested += OnMidiSelectLayer;
        var pianoWebcam = string.IsNullOrWhiteSpace(_pianoWebcamSpec) ? _webcamUri : _pianoWebcamSpec;
        _piano = new PianoModule(_project, _media, _midi, _logger, pianoWebcam,
            autoEnable: !_smokePiano, forceEnable: _pianoArg);
        _audio = new AudioModule(_project, _logger, _audioInSpec, forceEnable: _audioArg);
        // NDI audio -> analyzer: first ndi:// source with sound feeds the
        // band/onset pipeline (meters, generative, shader uniforms).
        _media.PcmSink = (pcm, rate) =>
        {
            var a = _audio;
            if (a is { Active: true }) a.InjectExternalPcm(pcm, rate);
        };
        var shaderDir = _smokeShader
            ? PrepareShaderSmokeDir()
            : _shaderDirArg;
        _shader = new ShaderModule(_project, _logger, shaderDir, _shaderArg, forceEnable: _shaderArg != null);
        _generative = new GenerativeModule(_project, _logger, forceEnable: _generativeArg || _smokeGenerative);
        // FX exclusivity: o shader .fs cobre a tela com quad opaco — o
        // generativo ligado junto nunca aparece. Ligar um desliga o outro
        // (DrawProgramEffects tambem pula o passe generativo nesse caso).
        _shader.DisableExclusivePeer = () => _generative?.SetEnabled(false);
        _generative.DisableExclusivePeer = () => _shader?.SetEnabled(false);
        _cinema = new CinemaModule(_project, _scenes, _generative, _logger);
        _midi.ClockPulse += () => _cinema?.OnMidiClock();
        _midi.MtcFrame += sec => _cinema?.OnMtc(sec);
        if (_audio != null) _audio.LtcFrameReady += f => _cinema?.OnLtc(f);
        if (_cinemaArg && !_smokeCinema)
        {
            _project.Current.Cinema.Enabled = true;
            _project.Current.Cinema.Playing = true;
            _project.MarkDirty("cinema-arg");
        }
        _mapping = new MappingModule(_project, _media, _logger);
        _advancedOutput = new AdvancedOutputModule(_project, _logger);
        _kinect = new Vj_S0le_0.Kinect.KinectModule(_logger);
        _tracking = new Vj_S0le_0.Tracking.TrackingModule(_project, _logger, _kinect, _media, _midi);
        // USB arbitration: webcam:* yields the budget to the Kinect skeleton
        // bridge BEFORE opening (DeviceClaimed), and the skeleton polls
        // HasCameraDeviceSources to stay suspended while any camera source
        // is cached — they cannot stream simultaneously (E_NUI_NOTPOWERED).
        _media.DeviceClaimed = uri =>
        {
            if (uri.StartsWith("webcam:", StringComparison.OrdinalIgnoreCase))
                _kinect?.SuspendForUsbCompetitor();
        };
        _kinect.UsbCompetitorActive = () => _media.HasCameraDeviceSources();
        // Master power: kinect.enabled=false blocks kinect:* resolves (layers
        // saved in the project show placeholder instead of opening the sensor).
        _media.KinectAllowed = () => _project?.Current?.Kinect?.Enabled != false;
        _render.SetMediaModule(_media);
        _render.SetSceneModule(_scenes);
        _render.SetMappingModule(_mapping);
        _render.SetAdvancedOutputModule(_advancedOutput);
        _render.SetPianoModule(_piano);
        _render.SetAudioModule(_audio!);
        _render.SetShaderModule(_shader);
        _render.SetGenerativeModule(_generative);
        _render.SetTrackingModule(_tracking);
        _ndiSender = new Media.NdiSender(_logger);
        _render.NdiSender = _ndiSender;
        _render.SceneThumbnailReady += OnSceneThumbnailReady;
        StartEffectPreviewSmoke();
        _modules.Add(_output);
        _modules.Add(_project);
        // Kinect degrades to "no-sdk"/"no-sensor" on its own: it never blocks
        // startup and never faults the app when the sensor is absent.
        _modules.Add(_kinect);
        _modules.Add(_tracking);
        _modules.Add(_media);
        // Render initializes before Scenes so PreferNv12 is set before any
        // persisted scene opens a video file. MIDI runs on the UI thread and
        // dispatches into Scenes.
        _modules.Add(_render);
        _modules.Add(_scenes);
        _scheduler = new Scheduler.SchedulerModule(_project, _scenes, _logger, _cinema);
        _modules.Add(_scheduler);
        _lighting = new Lighting.LightingModule(_project, _logger, _audio, _tracking, _scenes, _render);
        _modules.Add(_lighting);
        _modules.Add(_midi);
        _modules.Add(_audio!);
        _modules.Add(_shader);
        _modules.Add(_generative);
        _modules.Add(_cinema);
        _modules.Add(_piano);
        _modules.Add(_mapping);
        _modules.Add(_advancedOutput);
        // OSC (Fase 19): ponte UDP bidirecional — depois de todos os módulos
        // que ele lê/comanda (audio/tracking/scenes/gen/cinema).
        _osc = new Osc.OscModule(_project, _logger, _audio, _tracking, _scenes, _generative, _cinema);
        _osc.CommandHandler = HandleOscCommand;
        // Fase 19 P1-6 — sinais somente-leitura de piano/mapping/wall no
        // tick /vj/* (mesmo throttle osc.out_hz). Providers sao avaliados a
        // cada envio; estado indisponivel devolve 0.
        _osc.ExtraFloatSignals.Add(("/vj/piano/enabled", () => _piano is { Enabled: true } ? 1f : 0f));
        _osc.ExtraFloatSignals.Add(("/vj/piano/active", () => (float)(_piano?.ActiveNoteCount ?? 0)));
        _osc.ExtraFloatSignals.Add(("/vj/piano/notes", () => (float)(_piano?.NoteOnCount ?? 0)));
        _osc.ExtraFloatSignals.Add(("/vj/mapping/surfaces", () => (float)(_mapping?.Surfaces.Count ?? 0)));
        _osc.ExtraFloatSignals.Add(("/vj/mapping/visible", () => _mapping?.HasVisibleSurfaces == true ? 1f : 0f));
        _osc.ExtraFloatSignals.Add(("/vj/mapping/editing", () => _mapping is { Editing: true } ? 1f : 0f));
        _osc.ExtraFloatSignals.Add(("/vj/wall/active", () => _project?.Current.Wall.Enabled == true || _output?.WallActive == true ? 1f : 0f));
        _osc.ExtraFloatSignals.Add(("/vj/wall/cells", () => _project?.Current.Wall is { Enabled: true, Quadrants: true } ? 4f : (float)(_output?.WallCells.Count ?? 0)));
        _modules.Add(_osc);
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

    private void SmokeTimer_Tick(object? sender, EventArgs e)
    {
        if (!_initialized) return;
        var elapsed = (int)(DateTimeOffset.Now - _startedAt).TotalSeconds;

        TickCliRecord();

        if (!_failureSimulated && _simulateFailureAt >= 0 && elapsed >= _simulateFailureAt)
        {
            _failureSimulated = true;
            if (_render != null) _render.SimulateFailure = true;
            _logger?.Warn($"[SMOKE] simulated failure triggered at {elapsed}s");
        }

        // Freeze real da UI thread (Fase 15 — stress do watchdog): bloqueia
        // o dispatcher como o decode de MP3 gigante fez no soak — heartbeat
        // e frames param, e o watchdog externo deve detectar stall e matar.
        if (_freezeAtSeconds > 0 && !_freezeDone && elapsed >= _freezeAtSeconds)
        {
            _freezeDone = true;
            _logger?.Error($"[SMOKE] FREEZE simulado aos {elapsed}s — UI thread bloqueada de proposito");
            while (true) System.Threading.Thread.Sleep(60000);
        }

        // Record first when both smokes are on: the project roundtrip restores
        // the operator document, and the recording should capture the visible
        // media, not the smoke's temporary blank state.
        if (_smokeRecord && !_smokeRecordDone) TickRecordSmoke(elapsed);

        if (_smokeProjectRoundtrip && !_smokeProjectRoundtripDone && elapsed >= 2
            && (!_smokeRecord || _smokeRecordDone))
        {
            RunProjectSmokeRoundtrip();
        }

        if (_smokeAutosave && !_smokeAutosaveDone && elapsed >= 2)
        {
            RunAutosaveSmoke();
        }

        if (_smokeMedia && !_smokeMediaDone && elapsed >= 2)
        {
            RunMediaSmoke();
        }

        if (StageWebcamOnLaunch && !_smokeWebcam && !_webcamStaged && elapsed >= 2)
        {
            _webcamStaged = true;
            StageWebcamIntoScene();
        }

        if (!string.IsNullOrWhiteSpace(_startupKinectMode) && _project != null && _scenes != null)
        {
            var mode = _startupKinectMode!;
            _startupKinectMode = null;
            AddKinectLayer(mode);
        }

        if (_smokeWebcam && !_smokeWebcamDone && elapsed >= 2)
        {
            RunWebcamSmoke();
        }

        if (_smokeKinect && !_smokeKinectDone && elapsed >= 3)
        {
            RunKinectSmoke();
        }

        if (_smokeTracking && !_smokeTrackingDone && elapsed >= 2)
        {
            RunTrackingSmoke();
        }

        if (_smokeKinectSource && !_smokeKinectSourceDone && elapsed >= 2)
        {
            _smokeKinectSourceDone = true;
            try
            {
                AddKinectLayer("test");
                _smokeKinectStatus = "kinect-source=test";
                _logger?.Info("[SMOKE] kinect-source synthetic layer added");
            }
            catch (Exception ex)
            {
                _smokeKinectStatus = "kinect-source-error:" + ex.Message;
                _logger?.Warn("[SMOKE] kinect-source failed: " + ex.Message);
            }
        }

        // Second phase: the camera opened and is staged on a layer, now check the
        // image really lands on screen before restoring the scene.
        if (_smokeWebcamStageShow && elapsed >= 5)
        {
            // Two reads ~1s apart. A still image cannot move: only a live
            // camera produces a different block on the second read. This is the
            // difference between "something drew" and "the camera is on screen".
            if (_smokeWebcamProbeOne == null)
            {
                _render?.RequestFrameProbe();
                _smokeWebcamProbeOne = _render?.LastFrameProbe;
                if (_smokeWebcamProbeOne != null)
                    _logger?.Info($"[SMOKE] webcam probe #1 {_smokeWebcamProbeOne}");
            }
            else if (elapsed >= 6.5)
            {
                _render?.RequestFrameProbe();
                var two = _render?.LastFrameProbe;
                if (two != null && !ReferenceEquals(two, _smokeWebcamProbeOne))
                {
                    _smokeWebcamPixelProbe = $"probe1=[{_smokeWebcamProbeOne}] probe2=[{two}]";
                    var changed = _smokeWebcamProbeOne != two;
                    // A real camera scene is never 100% lit: clothes, shadow and
                    // background leave part of a 16x16 block dark. Requiring
                    // "nonblack=100" reported a working feed as black. What
                    // separates "image on screen" from "nothing drew" is a
                    // measurable amount of light that also changes between reads.
                    var sawImage = ParseNonBlack(_smokeWebcamProbeOne) >= 0.15;
                    _smokeWebcamStatus = $"{_smokeWebcamStatus}:img={(changed ? "live" : "static")}:probe1=[{_smokeWebcamProbeOne}]:probe2=[{two}]";
                    _logger?.Info($"[SMOKE] webcam framebuffer {_smokeWebcamStatus.Split(":img=").Last()}");
                    if (!changed)
                        _logger?.Warn("[SMOKE] webcam output did not change between reads: not a live image");
                    if (!sawImage)
                        _logger?.Warn("[SMOKE] webcam center block is black: image did not reach the output");
                    _smokeWebcamStageShow = false;
                    RestoreWebcamScene();
                }
            }
        }

        if (_smokeVideo && !_smokeVideoDone && elapsed >= 2)
        {
            RunVideoSmoke();
        }

        if (_smokeOutput && !_smokeOutputDone && elapsed >= 2)
        {
            RunOutputSmoke();
        }

        if (_smokeScenes && !_smokeScenesDone && elapsed >= 3)
        {
            RunSceneSmoke();
        }
        PollSceneSmoke();

        if (_smokeMapping && !_smokeMappingDone && _mappingSmokeStage == 0 && elapsed >= 3)
        {
            RunMappingSmoke();
        }
        PollMappingSmoke();

        if (_smokeMidi && !_smokeMidiDone && _midiSmokeStage == 0 && elapsed >= 3)
        {
            RunMidiSmoke();
        }
        PollMidiSmoke();

        if (_smokePiano && !_smokePianoDone && elapsed >= 3)
        {
            RunPianoSmoke();
        }

        if (_smokeAudio && !_smokeAudioDone && elapsed >= 3)
        {
            RunAudioSmoke();
        }

        if (_smokeShader && !_smokeShaderDone)
        {
            if (_shaderSmokeStage == 0 && elapsed >= 3) RunShaderSmoke();
            else PollShaderSmoke();
        }

        if (_smokeGenerative && !_smokeGenerativeDone)
        {
            PollGenerativeSmoke(elapsed);
        }

        if (_smokeCinema && !_smokeCinemaDone)
        {
            PollCinemaSmoke(elapsed);
        }

        if (_smokeVideoArt && !_smokeVideoArtDone)
        {
            PollVideoArtSmoke(elapsed);
        }

        if (_smokeWall && !_smokeWallDone)
        {
            PollWallSmoke(elapsed);
        }

        // Long-run soak: keep cycling scenes so transitions stay under load.
        if (_soakSwitchSeconds > 0 && _scenes != null && elapsed >= _nextSoakSwitch)
        {
            _nextSoakSwitch = elapsed + _soakSwitchSeconds;
            var count = _project?.Current.Scenes.Count ?? 0;
            if (count > 1)
            {
                var target = (_scenes.ActiveSceneIndex + 1) % count;
                _logger?.Info($"[SMOKE] soak switch -> {target} at {elapsed}s");
                _scenes.SwitchTo(target);
            }
        }

        // Finish deferred media smoke checks without blocking the render loop.
        PollVideoSmoke();
        PollWebcamSmoke();
        PollMediaSmoke();

        if (_smokeSeconds > 0 && elapsed >= _smokeSeconds)
        {
            _logger?.Info($"[SMOKE] reached {elapsed}s; finishing smoke run");
            LogSmokeSummary();
            _smokeTimer.Stop();
            if (_smokeExit)
            {
                Close();
            }
        }
    }

    /// <summary>
    /// Phase 2 gate: "create -> save -> close -> open = identical state".
    /// Two paths, both compared by state fingerprint:
    /// 1) deep: every persisted section is mutated, saved and reopened by a
    ///    brand-new store (the same thing a new process reading the file does);
    /// 2) UI: the real slider handler dirties the project, then the Salvar and
    ///    Abrir button handlers save/reopen it.
    /// The original document is restored (and saved) at the end.
    /// </summary>
    private void RunProjectSmokeRoundtrip()
    {
        _smokeProjectRoundtripDone = true;
        if (_project == null)
        {
            _smokeProjectStatus = "no-project-module";
            _logger?.Error("[SMOKE] project roundtrip: project module missing");
            return;
        }

        ProjectDocument? original = null;
        var threads0 = System.Diagnostics.Process.GetCurrentProcess().Threads.Count;
        try
        {
            original = _project.Current.Clone();
            var stamp = DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss");
            var doc = _project.Current;

            // 1 settings + 2 scenes/layers
            doc.Name = $"Smoke_{stamp}";
            var scene = new SceneData { Name = $"Smoke scene {stamp}" };
            scene.Layers.Add(new LayerData
            {
                Name = "smoke-fg",
                MediaUri = "smoke-fg.png",
                Opacity = 0.42,
                Loop = "pingpong",
                InPoint = 0.5,
                OutPoint = 2.5,
                Speed = 1.5
            });
            scene.Layers.Add(new LayerData { Name = "smoke-bg", MediaUri = "smoke-bg.png", Opacity = 0.75, Visible = false });
            doc.Scenes.Add(scene);
            doc.Settings.ActiveScene = doc.Scenes.Count - 1;

            // 3 presets
            var preset = new PresetData { Name = $"Smoke preset {stamp}", SceneId = scene.Id };
            preset.Layers.Add(new PresetLayerData { LayerId = scene.Layers[0].Id, Opacity = 0.33, Visible = true });
            doc.Presets.Add(preset);

            // 4 surfaces
            doc.Surfaces.Add(new SurfaceData
            {
                Name = "smoke-surface",
                MediaUri = "smoke-surface.png",
                Opacity = 0.9,
                Corners = SurfaceCorner.Inset(0.1, 0.2, 0.9, 0.8),
                MaskMode = "feather",
                MaskFeather = 0.11
            });

            // 5 midi
            doc.Midi.InputDevice = "smoke-midi-in";
            doc.Midi.Mappings.Add(new MidiMappingData { Control = "cc", Number = 77, Channel = 3, Action = "layer.opacity", Target = "0" });

            // 6 piano
            doc.Piano.Enabled = true;
            doc.Piano.GridX = 5;
            doc.Piano.RootNote = 48;
            doc.Piano.Decay = 0.3;

            // 7 audio
            doc.Audio.Enabled = true;
            doc.Audio.InputDevice = "smoke-audio";
            doc.Audio.Gain = 1.7;
            doc.Audio.FftSize = 1024;

            // 8 shader
            doc.Shader.Enabled = true;
            doc.Shader.File = "smoke.frag";
            doc.Shader.Alpha = 0.6;

            // 9 generative
            doc.Generative.Enabled = true;
            doc.Generative.Mode = "feedback";
            doc.Generative.Speed = 2.5;
            doc.Generative.Seed = 4242;

            // 10 cinema
            doc.Cinema.Enabled = true;
            doc.Cinema.Position = 12.5;
            doc.Cinema.Bpm = 128;
            doc.Cinema.Cues.Add(new CinemaCueData { Time = 2, Action = "layer.opacity", Target = "0", Value = 0.25, Lead = 0.1 });

            // 11 wall
            doc.Wall.Screens = new System.Collections.Generic.List<int> { 0, 1 };
            doc.Wall.Scenes = new System.Collections.Generic.List<int> { 1, 0 };
            doc.Wall.ConsoleScreen = 0;

            // 12 output transform
            doc.OutputTransform.Scale = 0.87;
            doc.OutputTransform.OffsetX = 0.11;
            doc.OutputTransform.OffsetY = -0.07;

            // 13 advanced output
            doc.AdvancedOutput.Enabled = true;
            doc.AdvancedOutput.EditorMode = "input";
            doc.AdvancedOutput.TestCard = true;
            var screen = new AdvancedScreenData { Name = "smoke-out", Width = 1280, Height = 720 };
            screen.Slices.Add(new AdvancedSliceData
            {
                Name = "smoke-slice",
                Opacity = 0.66,
                SourceSurfaceId = "smoke-surface",
                InputRect = new AdvancedRect { X = 0.1, Y = 0.2, Width = 0.6, Height = 0.5 }
            });
            doc.AdvancedOutput.Screens.Add(screen);

            // 14 media bank + 15 metadata
            doc.MediaBank.Add(new MediaBankEntry { Uri = "smoke-bank.png", Name = "smoke-bank" });
            doc.Metadata["smoke_roundtrip"] = stamp;

            // Deep path: save, reopen with a fresh store (new process equivalent), compare.
            var deep = _project.VerifyRoundTrip("smoke-roundtrip-deep");
            _logger?.Info($"[SMOKE] project roundtrip deep={(deep.Ok ? "ok" : "mismatch")} expected={deep.ExpectedFingerprint} actual={deep.ActualFingerprint} sections=15 path={deep.Path}");
            _logger?.Debug($"[SMOKE] threads after deep: {threads0} -> {System.Diagnostics.Process.GetCurrentProcess().Threads.Count}");

            // UI path: the same handlers a person triggers with the mouse.
            OutScaleSlider_ValueChanged(OutScaleSlider, new RoutedPropertyChangedEventArgs<double>(0.87, 0.93));
            var uiBefore = _project.Current.Fingerprint();
            SaveProjectBtn_Click(this, new RoutedEventArgs());
            ReopenProjectBtn_Click(this, new RoutedEventArgs());
            var uiAfter = _project.Current.Fingerprint();
            var uiOk = string.Equals(uiBefore, uiAfter, StringComparison.Ordinal);
            _logger?.Info($"[SMOKE] project roundtrip ui={(uiOk ? "ok" : "mismatch")} before={uiBefore} after={uiAfter} (slider->Salvar->Abrir)");
            _logger?.Debug($"[SMOKE] threads after ui: {threads0} -> {System.Diagnostics.Process.GetCurrentProcess().Threads.Count}");

            // Restore the document the user had before the smoke.
            _project.Replace(original, "smoke-roundtrip-restore");
            _project.SaveNow("smoke-roundtrip-restore");
            var reopened = new ProjectStore(_logger!).Load(_project.ProjectPath);
            var restoreOk = reopened.StateEquals(original);
            _logger?.Info($"[SMOKE] project roundtrip restore={(restoreOk ? "ok" : "mismatch")} fp={reopened.Fingerprint()}");
            _logger?.Debug($"[SMOKE] threads after restore: {threads0} -> {System.Diagnostics.Process.GetCurrentProcess().Threads.Count}");

            var ok = deep.Ok && uiOk && restoreOk;
            _smokeProjectStatus = ok
                ? $"ok:fp={reopened.Fingerprint()}:sections=15:ui=ok"
                : $"mismatch:deep={deep.ExpectedFingerprint}/{deep.ActualFingerprint}:ui={uiBefore}/{uiAfter}:restore={restoreOk}";
            _logger?.Info($"[SMOKE] project roundtrip {_smokeProjectStatus} path={_project.ProjectPath}");
        }
        catch (Exception ex)
        {
            _smokeProjectStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] project roundtrip failed", ex);
            if (original != null)
            {
                try
                {
                    _project.Replace(original, "smoke-roundtrip-restore-error");
                    _project.SaveNow("smoke-roundtrip-restore-error");
                }
                catch (Exception restoreEx)
                {
                    _logger?.Error("[SMOKE] project roundtrip restore failed", restoreEx);
                }
            }
        }
    }


    private void RunVideoSmoke()
    {
        _smokeVideoDone = true;
        if (_media == null) { _smokeVideoStatus = "no-media-module"; return; }
        try
        {
            var video = _mediaFile ?? FindSmokeVideo();
            if (video == null)
            {
                _smokeVideoStatus = "no-sample";
                _logger?.Warn("[SMOKE] video: no local mp4/webm sample found");
                return;
            }
            // Never block the UI thread: the render loop feeds Media Foundation.
            _smokeVideoSource = _media.Resolve(video);
            _smokeVideoDeadline = DateTimeOffset.UtcNow.AddSeconds(12);
            PollVideoSmoke();
        }
        catch (Exception ex)
        {
            _smokeVideoStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] video smoke failed", ex);
        }
    }

    private void PollVideoSmoke()
    {
        var src = _smokeVideoSource;
        if (src == null) return;
        try
        {
            if (src.State == Vj_S0le_0.Media.MediaSourceState.Ready && src.HasFrame)
            {
                var backend = src.GetType().Name;
                _smokeVideoStatus = $"ok:{src.Width}x{src.Height}:{backend}";
                _logger?.Info($"[SMOKE] video ok {src.Width}x{src.Height} backend={backend} uri={src.Uri}");
                _smokeVideoSource = null;
                return;
            }
            if (src.State == Vj_S0le_0.Media.MediaSourceState.Faulted || src.State == Vj_S0le_0.Media.MediaSourceState.Missing)
            {
                _smokeVideoStatus = $"unavailable:{src.State}:{src.LastError}";
                _logger?.Warn($"[SMOKE] video unavailable {src.State} {src.LastError}");
                _smokeVideoSource = null;
                return;
            }
            if (DateTimeOffset.UtcNow >= _smokeVideoDeadline)
            {
                _smokeVideoStatus = $"timeout:{src.State}:{src.LastError}";
                _logger?.Warn($"[SMOKE] video timeout state={src.State} err={src.LastError}");
                _smokeVideoSource = null;
            }
        }
        catch (Exception ex)
        {
            _smokeVideoStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] video smoke failed", ex);
            _smokeVideoSource = null;
        }
    }

    // A camera is chosen by clicking a device, not by remembering a command
    // line. The old --webcam argument needed the exact device name and a
    // restart to change it; here the devices are enumerated and switching is
    // one click, which is also the only way to tell which camera is live.
    private bool _cameraListBusy;

    private async void CameraRefresh_Click(object sender, RoutedEventArgs e)
    {
        await RefreshCameraListAsync();
    }

    // OFF: takes the webcam layer(s) out of the active scene AND truly stops
    // the device (MediaModule.Release closes the capture, so the camera light
    // goes off and other apps can use it). The rest of the composition is
    // untouched. Naming the device again in the list above reopens it
    // (UseCamera -> Resolve creates a fresh source).
    private void CameraOff_Click(object sender, RoutedEventArgs e)
    {
        if (_project == null || _scenes == null)
        {
            CameraHint.Text = "projeto ainda carregando";
            return;
        }
        try
        {
            var scenes = _project.Current.Scenes;
            var index = _scenes.ActiveSceneIndex;
            var uris = new List<string>();
            var wallSources = _project.Current.Wall.Sources;
            for (var i = 0; i < wallSources.Count; i++)
                if (wallSources[i]?.StartsWith("webcam:", StringComparison.OrdinalIgnoreCase) == true)
                {
                    uris.Add(wallSources[i]);
                    wallSources[i] = WallSettings.EmptySource;
                }

            if (index >= 0 && index < scenes.Count)
            {
                uris.AddRange(scenes[index].Layers
                    .Where(l => !string.IsNullOrWhiteSpace(l.MediaUri)
                        && (l.MediaUri.StartsWith("webcam:", StringComparison.OrdinalIgnoreCase)
                            || l.MediaUri.StartsWith("ndi:", StringComparison.OrdinalIgnoreCase)
                            || l.MediaUri.StartsWith("kinect:", StringComparison.OrdinalIgnoreCase)))
                    .Select(l => l.MediaUri));
                scenes[index].Layers.RemoveAll(l => uris.Contains(l.MediaUri));
            }
            if (!string.IsNullOrWhiteSpace(_webcamUri)) uris.Add(_webcamUri);
            _piano?.RetargetCamera(null);
            _tracking?.RetargetCamera(null);
            _scenes.Reapply();
            _project.MarkDirty("camera-off");
            var released = 0;
            if (_media != null)
            {
                foreach (var uri in uris.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    if (_media.Release(uri)) released++;
                }
            }
            if (CameraActive != null) CameraActive.Text = "nenhuma";
            _kinect?.ResumeAfterVisual();
            if (CameraLed != null) CameraLed.Fill = (Brush)FindResource("Faint");
            CameraHint.Text = released > 0
                ? "camera/Kinect desligado (OFF) - aparelho liberado"
                : "nenhuma camera ligada";
            _logger?.Info($"[Camera] off: layers_removed_uris={uris.Count} released={released} scene={index}");
            StatusText.Text = "Status: câmera OFF (aparelho desligado)";
        }
        catch (Exception ex)
        {
            _logger?.Warn($"[Camera] off failed: {ex.Message}");
            CameraHint.Text = "falha: " + ex.Message;
        }
    }

    private async System.Threading.Tasks.Task RefreshCameraListAsync()
    {
        if (_cameraListBusy) return;
        _cameraListBusy = true;
        try
        {
            var panel = CameraListPanel;
            if (panel == null) return;
            panel.Children.Clear();
            CameraHint.Text = "procurando...";
            string[] devices;
            try { devices = await Media.WebcamMediaSource.ListDevicesAsync(); }
            catch (Exception ex)
            {
                CameraHint.Text = "falha ao listar: " + ex.Message;
                return;
            }
            if (devices.Length == 0)
            {
                CameraHint.Text = "nenhuma camera encontrada";
                return;
            }
            foreach (var entry in devices)
            {
                // ListDevicesAsync returns "index:name" for logging. Showing the
                // index here would read as part of the device name, and the index
                // shifts when a device is plugged in, so only the name is kept.
                var colon = entry.IndexOf(':');
                var name = colon >= 0 ? entry.Substring(colon + 1) : entry;
                var btn = new Button
                {
                    Content = name,
                    Style = (Style)FindResource("PanelBtn"),
                    Padding = new Thickness(6, 3, 6, 3),
                    Margin = new Thickness(0, 0, 0, 2),
                    HorizontalContentAlignment = System.Windows.HorizontalAlignment.Left,
                    ToolTip = "colocar " + name + " na cena"
                };
                var captured = name;
                btn.Click += (_, __) => UseCamera(captured);
                panel.Children.Add(btn);
            }
            CameraHint.Text = $"{devices.Length} camera(s)";
        }
        finally
        {
            _cameraListBusy = false;
        }
    }

    // Adding a camera ADDS a layer — it never removes the others, so the EOS
    // and the HD cam can run side by side. Each new camera layer gets the
    // next slot rect (full frame, then halves, then quarters) so two live
    // feeds do not stack; the // LAYER RECT sliders fine-tune afterwards.
    private void UseCamera(string name)
    {
        if (_project == null || _scenes == null || _media == null)
        {
            CameraHint.Text = "projeto ainda carregando";
            return;
        }
        try
        {
            _webcamUri = "webcam:" + name;
            _scenes.EnsureScenes(1);
            var scene = _project.Current.Scenes[_scenes.ActiveSceneIndex];
            var uri = "webcam:" + name;
            var existing = scene.Layers.FindIndex(
                l => string.Equals(l.MediaUri, uri, StringComparison.OrdinalIgnoreCase));
            if (existing >= 0)
            {
                _scenes.Reapply();
                SelectLayerByDataId(scene.Layers[existing].Id);
                if (CameraActive != null) CameraActive.Text = name;
                CameraHint.Text = "já na cena: " + name;
                RefreshMappingContext();
                RefreshLayers();
                return;
            }
            var slot = scene.Layers.Count(l =>
                l.MediaUri != null && l.MediaUri.StartsWith("webcam:", StringComparison.OrdinalIgnoreCase));
            var (rx, ry, rw, rh) = CameraSlotRect(slot);
            scene.Layers.Add(new LayerData
            {
                Name = "cam:" + name,
                MediaUri = uri,
                Opacity = 1.0,
                Visible = true,
                Loop = "loop",
                Speed = 1.0,
                RectX = rx,
                RectY = ry,
                RectW = rw,
                RectH = rh
            });
            _scenes.Reapply();
            SelectLayerByDataId(scene.Layers[^1].Id);
            // The piano watches the same camera the operator just picked —
            // otherwise it analyzes the default device and never fires.
            _piano?.RetargetCamera(uri);
            _tracking?.RetargetCamera(uri);
            if (_render != null)
                _render.MediaMode = Vj_S0le_0.Render.MediaFillMode.Fit;
            if (CameraActive != null) CameraActive.Text = name;
            if (CameraLed != null) CameraLed.Fill = (Brush)FindResource("Green");
            _project.MarkDirty("camera-add");
            _logger?.Info($"[Camera] added '{name}' -> scene '{scene.Name}' slot={slot} rect=({rx:0.##},{ry:0.##},{rw:0.##}x{rh:0.##}) layers={_scenes.Layers.Count}");
            CameraHint.Text = "ao vivo: " + name + (slot > 0 ? $" (slot {slot + 1})" : "");
            RefreshMappingContext();
            RefreshLayers();
        }
        catch (Exception ex)
        {
            _logger?.Warn($"[Camera] select '{name}' failed: {ex.Message}");
            CameraHint.Text = "falha: " + ex.Message;
        }
    }

}