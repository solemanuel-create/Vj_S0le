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
    private bool _syncingOscUi;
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
        if (e.Key == System.Windows.Input.Key.F11 && _output != null)
        {
            _output.ToggleFullscreen();
            e.Handled = true;
            return;
        }

        if (e.Key == System.Windows.Input.Key.W && _output != null && _project != null)
        {
            ToggleWall();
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
                _midiMapItems.Add(("layer.opacity", i, $"Opacidade camada {i + 1} ({doc.Scenes[active].Name})"));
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
            var w = _render.ViewportWidth;
            var h = _render.ViewportHeight;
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
                    list.Add(new RenderModule.WallCell(gx, gy, tw, th, NormSceneIndex(scene, sceneCount)));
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
                list.Add(new RenderModule.WallCell(gx, gy, gw, gh,
                    NormSceneIndex(scene, sceneCount)));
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
        _modules.Add(_osc);
        BuildMappingOverlay();
        _logger.Info($"Startup screens={Forms.Screen.AllScreens.Length}");
        if (_listCameras) _ = LogCameraDevicesAsync();
        if (_listAudio)
        {
            var devices = AudioInterop.ListDevices();
            _logger.Info($"[Audio] Input devices ({devices.Count}): {(devices.Count == 0 ? "none" : string.Join(", ", devices.Select(d => $"{d.Index}:{d.Name}")))}");
        }

        _smokeTimer.Tick += SmokeTimer_Tick;
        _smokeTimer.Start();

        EnsureWindowOnPrimaryScreen();
        TryInitialize();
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

    // ---- NDI ----

    private bool _ndiListBusy;

    private async void NdiRefresh_Click(object sender, RoutedEventArgs e)
    {
        await RefreshNdiListAsync();
    }

    private async System.Threading.Tasks.Task RefreshNdiListAsync()
    {
        if (_ndiListBusy || NdiListPanel == null) return;
        _ndiListBusy = true;
        try
        {
            NdiListPanel.Children.Clear();
            NdiHint.Text = "procurando fontes NDI...";
            var sources = await System.Threading.Tasks.Task.Run(
                () => Media.NdiInterop.FindSources(3000));
            if (sources.Count == 0)
            {
                NdiHint.Text = "nenhuma fonte NDI (abra o NDI Test Patterns ou Studio Monitor)";
                return;
            }
            if (NdiSectionExp is { IsExpanded: false })
                NdiSectionExp.IsExpanded = true;
            foreach (var (name, url) in sources)
            {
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
                btn.Click += (_, __) => UseNdiSource(captured);
                NdiListPanel.Children.Add(btn);
            }
            NdiHint.Text = $"{sources.Count} fonte(s) NDI";
        }
        catch (Exception ex)
        {
            NdiHint.Text = "falha: " + ex.Message;
        }
        finally
        {
            _ndiListBusy = false;
        }
    }

    // Same add-a-layer semantics as UseCamera, but the uri is ndi:// so the
    // MediaModule routes it to NdiMediaSource instead of a webcam.
    private void UseNdiSource(string name)
    {
        if (_project == null || _scenes == null || _media == null)
        {
            NdiHint.Text = "projeto ainda carregando";
            return;
        }
        try
        {
            _scenes.EnsureScenes(1);
            var scene = _project.Current.Scenes[_scenes.ActiveSceneIndex];
            var uri = "ndi://" + Uri.EscapeDataString(name);
            var existing = scene.Layers.FindIndex(
                l => string.Equals(l.MediaUri, uri, StringComparison.OrdinalIgnoreCase));
            if (existing >= 0)
            {
                _scenes.Reapply();
                SelectLayerByDataId(scene.Layers[existing].Id);
                NdiHint.Text = "já na cena: " + name;
                RefreshLayers();
                return;
            }
            var slot = scene.Layers.Count(l =>
                l.MediaUri != null &&
                (l.MediaUri.StartsWith("webcam:", StringComparison.OrdinalIgnoreCase) ||
                 l.MediaUri.StartsWith("ndi:", StringComparison.OrdinalIgnoreCase)));
            var (rx, ry, rw, rh) = CameraSlotRect(slot);
            scene.Layers.Add(new LayerData
            {
                Name = "ndi:" + name,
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
            _project.MarkDirty("ndi-add");
            _logger?.Info($"[NDI] added '{name}' -> scene '{scene.Name}' slot={slot}");
            NdiHint.Text = "ao vivo: " + name + (slot > 0 ? $" (slot {slot + 1})" : "");
            if (CameraActive != null) CameraActive.Text = "NDI: " + name;
            RefreshMappingContext();
            RefreshLayers();
        }
        catch (Exception ex)
        {
            _logger?.Warn($"[NDI] select '{name}' failed: {ex.Message}");
            NdiHint.Text = "falha: " + ex.Message;
        }
    }

    // ---- VIDEO LOCAL (arquivos de pasta) ----

    private static readonly HashSet<string> VideoExts = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".mov", ".avi", ".webm", ".mkv", ".m4v", ".wmv", ".ts", ".mpg", ".mpeg"
    };

    private static bool IsVideoFileUri(string? uri) =>
        uri != null && VideoExts.Contains(Path.GetExtension(uri));

    private void VideoPick_Click(object sender, RoutedEventArgs e)
    {
        if (_project == null || _scenes == null)
        {
            VideoHint.Text = "projeto ainda carregando";
            return;
        }
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Abrir vídeo(s) locais",
            Filter = "Vídeo (*.mp4;*.mov;*.avi;*.webm;*.mkv;*.m4v;*.wmv;*.ts)|*.mp4;*.mov;*.avi;*.webm;*.mkv;*.m4v;*.wmv;*.ts|Todos (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = true
        };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            _scenes.EnsureScenes(1);
            var scene = _project.Current.Scenes[_scenes.ActiveSceneIndex];
            var added = 0;
            foreach (var path in dlg.FileNames)
            {
                var full = Path.GetFullPath(path);
                var dup = scene.Layers.Any(l =>
                    string.Equals(ProjectStore.ResolveMediaPath(l.MediaUri), full, StringComparison.OrdinalIgnoreCase));
                if (dup) continue;
                var slot = scene.Layers.Count(l => l.MediaUri != null &&
                    (l.MediaUri.StartsWith("webcam:", StringComparison.OrdinalIgnoreCase) ||
                     l.MediaUri.StartsWith("ndi:", StringComparison.OrdinalIgnoreCase) ||
                     IsVideoFileUri(l.MediaUri)));
                var (rx, ry, rw, rh) = CameraSlotRect(slot);
                scene.Layers.Add(new LayerData
                {
                    Name = Path.GetFileNameWithoutExtension(full),
                    MediaUri = full,
                    Opacity = 1.0,
                    Visible = true,
                    Loop = "loop",
                    Speed = 1.0,
                    RectX = rx,
                    RectY = ry,
                    RectW = rw,
                    RectH = rh,
                    AudioEnabled = true
                });
                added++;
            }
            if (added == 0)
            {
                VideoHint.Text = "nada novo — arquivo(s) já estão na cena";
                return;
            }
            _scenes.Reapply();
            SelectLayerByDataId(scene.Layers[^1].Id);
            // Same rule as webcam/kinect adds: file video keeps its aspect
            // (Fit) instead of stretching to the slot under the default Fill.
            if (_render != null)
                _render.MediaMode = Vj_S0le_0.Render.MediaFillMode.Fit;
            _project.MarkDirty("video-add");
            _logger?.Info($"[Video] added {added} file(s) -> scene '{scene.Name}'");
            VideoHint.Text = $"{added} vídeo(s) na cena — áudio ON (botão AUDIO do transport desliga)";
            RefreshMappingContext();
            RefreshLayers();
        }
        catch (Exception ex)
        {
            _logger?.Warn($"[Video] add failed: {ex.Message}");
            VideoHint.Text = "falha: " + ex.Message;
        }
    }

    private void DevNdiOut_Click(object sender, RoutedEventArgs e)
    {
        if (_ndiSender == null) return;
        _ndiSender.SetEnabled(!_ndiSender.Enabled);
        RefreshDeviceButtons();
        StatusText.Text = _ndiSender.Enabled
            ? $"Status: NDI OUT ON — '{_ndiSender.SenderName}' visível na rede"
            : "Status: NDI OUT OFF";
    }

    // Normalized slot presets (origin top-left): first camera keeps the
    // historical full frame; later cameras cascade into halves, then
    // quarters, so simultaneous feeds are immediately distinguishable.
    private static (double X, double Y, double W, double H) CameraSlotRect(int slot) => slot switch
    {
        0 => (0.0, 0.0, 1.0, 1.0),
        1 => (0.5, 0.0, 0.5, 1.0),
        2 => (0.0, 0.0, 0.5, 1.0),
        3 => (0.0, 0.0, 0.5, 0.5),
        4 => (0.5, 0.0, 0.5, 0.5),
        5 => (0.0, 0.5, 0.5, 0.5),
        _ => (0.5, 0.5, 0.5, 0.5)
    };

    private void KinectMode_Click(object sender, RoutedEventArgs e)
    {
        var mode = (sender as FrameworkElement)?.Tag as string;
        if (string.IsNullOrWhiteSpace(mode)) return;
        AddKinectLayer(mode);
    }

    private void AddKinectLayer(string mode)
    {
        if (_project == null || _scenes == null)
        {
            if (KinectHint != null) KinectHint.Text = "projeto ainda carregando";
            return;
        }
        if (!_project.Current.Kinect.Enabled)
        {
            if (KinectHint != null) KinectHint.Text = "Kinect desligado — ligue o botão ON/OFF do painel";
            return;
        }
        try
        {
            _scenes.EnsureScenes(1);
            var scene = _project.Current.Scenes[_scenes.ActiveSceneIndex];
            var uri = "kinect:" + mode;
            var label = Vj_S0le_0.Media.KinectMediaSource.LabelForMode(mode);
            var existing = scene.Layers.FindIndex(
                l => string.Equals(l.MediaUri, uri, StringComparison.OrdinalIgnoreCase));
            if (existing >= 0)
            {
                _scenes.Reapply();
                SelectLayerByDataId(scene.Layers[existing].Id);
                _piano?.RetargetCamera(uri);
                _tracking?.RetargetCamera(uri);
                if (KinectHint != null) KinectHint.Text = "ja na cena: " + label;
                RefreshMappingContext();
                RefreshLayers();
                return;
            }

            // Kinect v1 SDK ? single-owner e o USB aguenta 1 stream est?vel por vez.
            // Trocar modo = substituir camada/modo anterior (upcycle realista do 1473).
            var oldKinectUris = scene.Layers
                .Where(l => !string.IsNullOrWhiteSpace(l.MediaUri)
                    && l.MediaUri.StartsWith("kinect:", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(l.MediaUri, uri, StringComparison.OrdinalIgnoreCase))
                .Select(l => l.MediaUri)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            scene.Layers.RemoveAll(l => oldKinectUris.Contains(l.MediaUri));
            if (_media != null)
            {
                foreach (var old in oldKinectUris)
                    _media.Release(old);
            }

            var slot = scene.Layers.Count(l =>
                l.MediaUri != null && l.MediaUri.StartsWith("kinect:", StringComparison.OrdinalIgnoreCase));
            var (rx, ry, rw, rh) = CameraSlotRect(slot);
            scene.Layers.Add(new LayerData
            {
                Name = "kinect:" + label,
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
            // Kinect v1 SDK is single-owner: skeleton bridge must release device.
            _kinect?.SuspendForVisual();
            // Piano watches the same kinect mode the operator just picked —
            // player index and rawdepth both feed the motion-diff pads.
            _piano?.RetargetCamera(uri);
            _tracking?.RetargetCamera(uri);
            if (_render != null)
                _render.MediaMode = Vj_S0le_0.Render.MediaFillMode.Fit;
            _project.MarkDirty("kinect-add");
            _logger?.Info($"[Kinect] added mode={mode} uri={uri} scene='{scene.Name}' slot={slot}");
            if (KinectHint != null) KinectHint.Text = "ao vivo: " + label + " (Kinect 1473 / SDK v1.8)";
            RefreshMappingContext();
            RefreshLayers();
        }
        catch (Exception ex)
        {
            _logger?.Warn($"[Kinect] add failed: {ex.Message}");
            if (KinectHint != null) KinectHint.Text = "falhou: " + ex.Message;
        }
    }

    /// <summary>Toggles the Kinect microphone array on the active kinect
    /// layer: appends/strips the ":mic" URI suffix, which respawns the bridge
    /// with --mic (KFB1 mode=8 PCM packets -> audio bus -> bands/onsets/shaders).</summary>
    private void KinectMic_Click(object sender, RoutedEventArgs e)
    {
        if (_project == null || _scenes == null || _media == null)
        {
            if (KinectHint != null) KinectHint.Text = "projeto ainda carregando";
            return;
        }
        try
        {
            var scene = _project.Current.Scenes[_scenes.EditingSceneIndex];
            // Prefer the selected layer when it is a kinect source; else the
            // first kinect layer in the scene (single-owner: normally one).
            LayerData? target = null;
            var sel = _scenes.EditingLayers.ElementAtOrDefault(_selectedLayerIndex)?.Data;
            if (sel?.MediaUri?.StartsWith("kinect:", StringComparison.OrdinalIgnoreCase) == true)
                target = sel;
            else
                target = scene.Layers.FirstOrDefault(
                    l => l.MediaUri?.StartsWith("kinect:", StringComparison.OrdinalIgnoreCase) == true);
            if (target == null)
            {
                if (KinectHint != null) KinectHint.Text = "adicione um modo Kinect antes de ligar o MIC";
                return;
            }
            var oldUri = target.MediaUri!;
            var hasMic = oldUri.EndsWith(":mic", StringComparison.OrdinalIgnoreCase)
                || oldUri.EndsWith("+mic", StringComparison.OrdinalIgnoreCase)
                || oldUri.EndsWith("-mic", StringComparison.OrdinalIgnoreCase);
            var newUri = hasMic
                ? oldUri.Substring(0, oldUri.Length - 4)
                : oldUri + ":mic";
            _media.Release(oldUri);
            target.MediaUri = newUri;
            _scenes.Reapply();
            _project.MarkDirty("kinect-mic");
            _logger?.Info($"[Kinect] mic {(hasMic ? "off" : "on")} uri={newUri}");
            if (KinectHint != null)
                KinectHint.Text = hasMic
                    ? "MIC desligado — so video"
                    : "MIC ligado — array 4 vias + AEC, PCM 16kHz no barramento de audio";
            UpdateKinectMicButton();
            RefreshLayers();
        }
        catch (Exception ex)
        {
            _logger?.Warn($"[Kinect] mic toggle failed: {ex.Message}");
            if (KinectHint != null) KinectHint.Text = "mic falhou: " + ex.Message;
        }
    }

    /// <summary>
    /// REC button: launches tools/kinect-recover.ps1 elevated (UAC). The
    /// script restarts VID_045E devices and re-enumerates USB — the fix for
    /// "Kinect plugged but not recognized / local drivers stuck". Driver
    /// restarts need admin (pnputil CM_* return access-denied unelevated),
    /// so the app can only offer the elevated helper, never do it silently.
    /// </summary>
    /// <summary>
    /// Master power for the whole Kinect path: OFF stops the skeleton bridge
    /// (no retries/USB use) and blocks kinect:* sources — the app hands the
    /// sensor back to Windows so the webcam/local drivers get the budget.
    /// </summary>
    private void KinectPower_Click(object sender, RoutedEventArgs e)
    {
        if (_project == null) return;
        var en = !_project.Current.Kinect.Enabled;
        _project.Current.Kinect.Enabled = en;
        _kinect?.SetEnabled(en);
        if (!en) _media?.ReleaseKinectSources();
        _project.MarkDirty("kinect");
        RefreshKinectPanel();
        StatusText.Text = $"Status: kinect {(en ? "on" : "off")}";
        if (KinectHint != null)
            KinectHint.Text = en
                ? "Kinect ligado — skeleton + fontes kinect:* disponiveis"
                : "Kinect desligado — sensor devolvido ao Windows (USB livre)";
    }

    private void RefreshKinectPanel()
    {
        if (KinectPowerBtn == null) return;
        var en = _project?.Current?.Kinect?.Enabled ?? true;
        KinectPowerBtn.Content = en ? "ON" : "OFF";
        KinectPowerBtn.Opacity = en ? 1.0 : 0.55;
    }

    private void KinectRecover_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var script = FindRepoFile("kinect-recover.ps1");
            if (script == null)
            {
                if (KinectHint != null) KinectHint.Text = "kinect-recover.ps1 nao encontrado (tools/)";
                return;
            }
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -File \"{script}\"",
                Verb = "RunAs",
                UseShellExecute = true
            });
            if (KinectHint != null)
                KinectHint.Text = "REC: recuperacao de drivers solicitada — aceite o UAC na janela do PowerShell";
            _logger?.Info($"[Kinect] recover launched: {script}");
        }
        catch (Exception ex)
        {
            _logger?.Warn($"[Kinect] recover failed: {ex.Message}");
            if (KinectHint != null) KinectHint.Text = "REC falhou: " + ex.Message;
        }
    }

    /// <summary>Walks up from the exe dir looking for tools/&lt;name&gt; (dev layout).</summary>
    private static string? FindRepoFile(string name)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (var i = 0; i < 8 && dir != null; i++, dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "tools", name);
            if (File.Exists(candidate)) return candidate;
        }
        return null;
    }

    private void UpdateKinectMicButton()
    {
        if (KinectMicBtn == null || _project == null || _scenes == null) return;
        if (KinectSectionExp is { IsExpanded: false } && _project.Current.Kinect.Enabled)
            KinectSectionExp.IsExpanded = true;
        var scene = _project.Current.Scenes[_scenes.ActiveSceneIndex];
        var on = scene.Layers.Any(l =>
            l.MediaUri != null
            && l.MediaUri.StartsWith("kinect:", StringComparison.OrdinalIgnoreCase)
            && (l.MediaUri.EndsWith(":mic", StringComparison.OrdinalIgnoreCase)
                || l.MediaUri.EndsWith("+mic", StringComparison.OrdinalIgnoreCase)
                || l.MediaUri.EndsWith("-mic", StringComparison.OrdinalIgnoreCase)));
        KinectMicBtn.Content = on ? "MIC ON" : "MIC";
    }

    private async System.Threading.Tasks.Task LogCameraDevicesAsync()
    {
        try
        {
            var devices = await Media.WebcamMediaSource.ListDevicesAsync();
            _logger?.Info($"[Media] Cameras ({devices.Length}): {(devices.Length == 0 ? "none" : string.Join(", ", devices))}");
        }
        catch (Exception ex)
        {
            _logger?.Warn($"[Media] Camera list failed: {ex.Message}");
        }
    }

    private void RunOutputSmoke()
    {
        _smokeOutputDone = true;
        if (_output == null) { _smokeOutputStatus = "no-output-module"; return; }
        try
        {
            var screens = Forms.Screen.AllScreens;
            var parts = new System.Collections.Generic.List<string>();

            _output.Apply(0, fullscreen: false);
            parts.Add($"preview={_output.CurrentBounds}");

            if (screens.Length > 1)
            {
                _output.Apply(1, fullscreen: true);
                parts.Add($"second={_output.CurrentScreen}:{_output.CurrentBounds}");
                if (_output.Health != ModuleHealth.Healthy)
                {
                    _smokeOutputStatus = "second-faulted:" + _output.LastError;
                    _logger?.Warn($"[SMOKE] output second screen failed: {_output.LastError}");
                    return;
                }
            }

            // Unplug simulation: request a screen that does not exist.
            _output.Apply(screens.Length + 3, fullscreen: true);
            if (!_output.TargetMissing)
            {
                _smokeOutputStatus = "missing-not-detected";
                _logger?.Warn("[SMOKE] output missing screen was not detected");
                return;
            }
            parts.Add($"fallback={_output.CurrentScreen}");

            _output.Apply(0, fullscreen: false);
            _smokeOutputStatus = $"ok:screens={screens.Length}:{string.Join(';', parts)}";
            _logger?.Info($"[SMOKE] output ok screens={screens.Length} {string.Join(' ', parts)}");
        }
        catch (Exception ex)
        {
            _smokeOutputStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] output smoke failed", ex);
        }
    }

    private void RunSceneSmoke()
    {
        _smokeScenesDone = true;
        try
        {
            if (_scenes == null || _project == null)
            {
                _smokeScenesStatus = "no-scene-module";
                return;
            }

            EnsureSmokeSceneAssets(out var png, out var jpg);

            var doc = _project.Current;
            _scenes.EnsureScenes(2);
            if (doc.Scenes[0].Layers.Count == 0)
                doc.Scenes[0].Layers.Add(new LayerData { Name = "Layer A", MediaUri = png, Opacity = 1 });
            else
                doc.Scenes[0].Layers[0].MediaUri = png;
            if (doc.Scenes[1].Layers.Count == 0)
                doc.Scenes[1].Layers.Add(new LayerData { Name = "Layer B", MediaUri = jpg, Opacity = 1 });
            else
                doc.Scenes[1].Layers[0].MediaUri = jpg;

            var bankDir = Path.Combine(AppContext.BaseDirectory, "media", "bank");
            Directory.CreateDirectory(bankDir);
            File.Copy(png, Path.Combine(bankDir, "bank-a.png"), overwrite: true);
            _scenes.ScanMediaBank(bankDir);

            _scenesSmokeDeadline = DateTimeOffset.UtcNow.AddSeconds(2);
            _smokeScenesStatus = "pending";
            if (_scenes.ActiveSceneIndex != 0)
            {
                // A previous run left an active scene persisted; reset first so
                // the measured switch always starts from scene 0.
                _scenesSmokeStage = 1;
                _logger?.Info($"[SMOKE] scenes: reset active {_scenes.ActiveSceneIndex}->0");
                _scenes.SwitchTo(0);
            }
            else
            {
                StartSceneSwitchSmoke();
            }
        }
        catch (Exception ex)
        {
            _smokeScenesStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] scenes smoke failed", ex);
        }
    }

    private void StartSceneSwitchSmoke()
    {
        _scenesSmokeStage = 2;
        _scenesSmokeDeadline = DateTimeOffset.UtcNow.AddSeconds(2);
        _smokeScenesStatus = "pending";
        _render?.ResetCrossfadeProbe();
        _scenes?.SwitchTo(1);
        _logger?.Info("[SMOKE] scenes: switch requested 0->1");
    }

    private void PollSceneSmoke()
    {
        if (_scenesSmokeStage <= 0) return;
        if (_scenes == null || _project == null)
        {
            _scenesSmokeStage = 0;
            return;
        }

        try
        {
            if (_scenesSmokeStage == 1)
            {
                if (_scenes.ActiveSceneIndex == 0 && !_scenes.Transitioning)
                {
                    StartSceneSwitchSmoke();
                }
                else if (DateTimeOffset.UtcNow >= _scenesSmokeDeadline)
                {
                    _smokeScenesStatus = $"timeout:reset:active={_scenes.ActiveSceneIndex}";
                    _scenesSmokeStage = 0;
                    _logger?.Warn($"[SMOKE] scenes {_smokeScenesStatus}");
                }
                return;
            }

            if (_scenesSmokeStage == 2)
            {
                if (_scenes.ActiveSceneIndex == 1 && !_scenes.Transitioning)
                {
                    var switchMs = _scenes.LastSwitchMs;
                    var layers = _project.Current.Scenes[1].Layers;
                    var presetCaptured = _scenes.CapturePreset("smoke-preset") && layers.Count > 0;
                    var presetRestored = false;
                    if (presetCaptured)
                    {
                        var before = layers[0].Opacity;
                        layers[0].Opacity = 0.25;
                        presetRestored = _scenes.ApplyPreset("smoke-preset") && Math.Abs(layers[0].Opacity - before) < 0.001;
                    }
                    var bank = _project.Current.MediaBank.Count;
                    var probe = _render?.LastCrossfadeProbe ?? "na";
                    _smokeScenesStatus = $"ok:scenes={_project.Current.Scenes.Count}:switch_ms={switchMs:F1}:preset={(presetCaptured && presetRestored ? "ok" : "fail")}:bank={bank}:crossfade={probe}";
                    _smokeScenesDone = true;
                    _scenesSmokeStage = 0;
                    _logger?.Info($"[SMOKE] scenes {_smokeScenesStatus}");
                }
                else if (DateTimeOffset.UtcNow >= _scenesSmokeDeadline)
                {
                    _smokeScenesStatus = $"timeout:active={_scenes.ActiveSceneIndex}:phase={_scenes.Phase}";
                    _scenesSmokeStage = 0;
                    _logger?.Warn($"[SMOKE] scenes {_smokeScenesStatus}");
                }
            }
        }
        catch (Exception ex)
        {
            _smokeScenesStatus = "error:" + ex.GetType().Name;
            _scenesSmokeStage = 0;
            _logger?.Error("[SMOKE] scenes poll failed", ex);
        }
    }

    /// <summary>
    /// MIDI smoke: persists two mappings, validates scene switch + fader
    /// through the same queue the winmm callback feeds, captures a learn
    /// mapping, sends on the output device when one exists, then cleans up.
    /// Physical keys/pads are still a hardware gate.
    /// </summary>
    private void RunMidiSmoke()
    {
        if (_midi == null || _scenes == null || _project == null)
        {
            _smokeMidiDone = true;
            _smokeMidiStatus = "no-midi-module";
            return;
        }

        try
        {
            EnsureSmokeSceneAssets(out var png, out var jpg);
            var doc = _project.Current;
            _scenes.EnsureScenes(2);
            if (doc.Scenes[0].Layers.Count == 0)
                doc.Scenes[0].Layers.Add(new LayerData { Name = "Layer A", MediaUri = png, Opacity = 1 });
            else
                doc.Scenes[0].Layers[0].MediaUri = png;
            if (doc.Scenes[1].Layers.Count == 0)
                doc.Scenes[1].Layers.Add(new LayerData { Name = "Layer B", MediaUri = jpg, Opacity = 1 });
            else
                doc.Scenes[1].Layers[0].MediaUri = jpg;

            _scenes.SwitchTo(0);
            _midiSmokeOpacity0 = doc.Scenes[0].Layers[0].Opacity;
            _midiSmokeOpacity1 = doc.Scenes[1].Layers[0].Opacity;

            _midiSmokeMappingIds.Clear();
            var sceneMap = new MidiMappingData
            {
                Control = "note", Number = 60, Channel = 0, Action = "scene.switch", Target = "1"
            };
            var faderMap = new MidiMappingData
            {
                Control = "cc", Number = 7, Channel = 0, Action = "layer.opacity", Target = "0"
            };
            doc.Midi.Mappings.Add(sceneMap);
            doc.Midi.Mappings.Add(faderMap);
            _midiSmokeMappingIds.Add(sceneMap.Id);
            _midiSmokeMappingIds.Add(faderMap.Id);

            _project.MarkDirty("midi-smoke");
            _project.SaveNow("midi-smoke");
            _project.Reload();

            _midiSmokeDispatchedStart = _midi.DispatchedCount;
            _midi.InjectForSmoke(0x90, 60, 100); // note-on 60 -> scene 1
            _midi.InjectForSmoke(0xB0, 7, 64);   // CC7 -> layer opacity 64/127

            _midiSmokeStage = 1;
            _midiSmokeDeadline = DateTimeOffset.UtcNow.AddSeconds(3);
            _smokeMidiStatus = "pending";
            _logger?.Info($"[SMOKE] midi: mappings persisted and injected in={_midi.InputDevices.Count} out={_midi.OutputDevices.Count}");
        }
        catch (Exception ex)
        {
            _smokeMidiDone = true;
            _smokeMidiStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] midi smoke failed", ex);
        }
    }

    private void PollMidiSmoke()
    {
        if (_midiSmokeStage <= 0 || _midi == null || _scenes == null || _project == null) return;

        try
        {
            var dispatched = _midi.DispatchedCount - _midiSmokeDispatchedStart;

            if (_midiSmokeStage == 1)
            {
                if (dispatched < 2)
                {
                    if (DateTimeOffset.UtcNow >= _midiSmokeDeadline)
                    {
                        _smokeMidiStatus = $"timeout:dispatch:{dispatched}";
                        _smokeMidiDone = true;
                        _midiSmokeStage = 0;
                        _logger?.Warn($"[SMOKE] midi {_smokeMidiStatus}");
                    }
                    return;
                }

                var doc = _project.Current;
                var persisted = doc.Midi.Mappings.Count(m => _midiSmokeMappingIds.Contains(m.Id));
                var sceneOk = _scenes.ActiveSceneIndex == 1;
                var faderOk = doc.Scenes.Count > 1 && doc.Scenes[1].Layers.Count > 0
                    && Math.Abs(doc.Scenes[1].Layers[0].Opacity - 64 / 127.0) < 0.01;

                _midiSmokeLearnStart = _midi.DispatchedCount;
                _midi.ArmLearnLayerOpacity(0);
                _midi.InjectForSmoke(0xB0, 74, 100);
                _midiSmokeStage = 2;
                _midiSmokeDeadline = DateTimeOffset.UtcNow.AddSeconds(2);
                _logger?.Info($"[SMOKE] midi: dispatch ok persisted={persisted} scene={sceneOk} fader={faderOk}; learn armed");
                return;
            }

            if (_midiSmokeStage == 2)
            {
                var learned = _midi.Settings.Mappings.FirstOrDefault(
                    m => m.Control == "cc" && m.Number == 74 && m.Action == "layer.opacity");
                if (_midi.DispatchedCount - _midiSmokeLearnStart < 1 || learned == null)
                {
                    if (DateTimeOffset.UtcNow >= _midiSmokeDeadline)
                    {
                        _smokeMidiStatus = "timeout:learn";
                        _smokeMidiDone = true;
                        _midiSmokeStage = 0;
                        _logger?.Warn($"[SMOKE] midi {_smokeMidiStatus}");
                    }
                    return;
                }

                // MIDI MAP path: generic parameter learn through ArmLearnParameter.
                _midiSmokeLearnStart = _midi.DispatchedCount;
                _midi.ArmLearnParameter("scene.switch", 0, "smoke param");
                _midi.InjectForSmoke(0xB0, 75, 100);
                _midiSmokeStage = 3;
                _midiSmokeDeadline = DateTimeOffset.UtcNow.AddSeconds(2);
                _logger?.Info("[SMOKE] midi: legacy learn ok; parameter learn armed");
                return;
            }

            if (_midiSmokeStage == 3)
            {
                var paramMap = _midi.Settings.Mappings.FirstOrDefault(
                    m => m.Control == "cc" && m.Number == 75 && m.Action == "scene.switch" && m.Target == "0");
                if (_midi.DispatchedCount - _midiSmokeLearnStart < 1 || paramMap == null)
                {
                    if (DateTimeOffset.UtcNow >= _midiSmokeDeadline)
                    {
                        _smokeMidiStatus = "timeout:param";
                        _smokeMidiDone = true;
                        _midiSmokeStage = 0;
                        _logger?.Warn($"[SMOKE] midi {_smokeMidiStatus}");
                    }
                    return;
                }

                var removedParam = _midi.RemoveMappingsFor("scene.switch", 0);
                var doc = _project.Current;
                var persisted = doc.Midi.Mappings.Count(m => _midiSmokeMappingIds.Contains(m.Id));
                var sceneOk = _scenes.ActiveSceneIndex == 1;
                var faderOk = doc.Scenes.Count > 1 && doc.Scenes[1].Layers.Count > 0
                    && Math.Abs(doc.Scenes[1].Layers[0].Opacity - 64 / 127.0) < 0.01;

                string send = "na";
                if (_midi.OutputOpen) send = _midi.SendControlChange(0, 20, 64) ? "ok" : "fail";

                var nameOk = MidiModule.NoteNameForDevice("Akai APC40", 53, 1) == "clip 1 track 1"
                    && MidiModule.NoteNameForDevice("Akai APC40", 82, 1) == "scene 1"
                    && MidiModule.NoteNameForDevice("APC Key 25", 0, 1) == "pad r1c1"
                    && MidiModule.NoteNameForDevice("APC Key 25", 39, 1) == "pad r5c8";

                var ok = persisted == 2 && sceneOk && faderOk && removedParam == 1 && send != "fail" && nameOk;
                _smokeMidiStatus = $"{(ok ? "ok" : "fail")}:in={_midi.InputDevices.Count}:out={_midi.OutputDevices.Count}"
                    + $":maps=2:persist={(persisted == 2 ? "ok" : "fail")}:scene={(sceneOk ? "ok" : "fail")}"
                    + $":fader={(faderOk ? "ok" : "fail")}:learn=ok:map={(removedParam == 1 ? "ok" : "fail")}"
                    + $":name={(nameOk ? "ok" : "fail")}:send={send}:lat_ms={_midi.AverageDispatchLatencyMs:F3}";

                // Cleanup: drop the smoke mappings and restore opacities.
                doc.Midi.Mappings.RemoveAll(m => _midiSmokeMappingIds.Contains(m.Id)
                    || (m.Control == "cc" && m.Number == 74));
                if (doc.Scenes[0].Layers.Count > 0) doc.Scenes[0].Layers[0].Opacity = _midiSmokeOpacity0;
                if (doc.Scenes[1].Layers.Count > 0) doc.Scenes[1].Layers[0].Opacity = _midiSmokeOpacity1;
                _scenes.SwitchTo(0);
                _scenes.SetLayerOpacity(0, _midiSmokeOpacity0);
                _project.MarkDirty("midi-smoke-cleanup");
                _project.SaveNow("midi-smoke-cleanup");

                _smokeMidiDone = true;
                _midiSmokeStage = 0;
                _logger?.Info($"[SMOKE] midi {_smokeMidiStatus}");
            }
        }
        catch (Exception ex)
        {
            _smokeMidiStatus = "error:" + ex.GetType().Name;
            _smokeMidiDone = true;
            _midiSmokeStage = 0;
            _logger?.Error("[SMOKE] midi poll failed", ex);
        }
    }

    /// <summary>
    /// Piano smoke: synthetic frames (black then one bright bottom-left cell)
    /// prove frame differencing, note on/off, decay, all-notes-off and
    /// persistence without a camera. Physical camera/synth remain the gate.
    /// </summary>
    private void RunPianoSmoke()
    {
        _smokePianoDone = true;
        if (_piano == null || _project == null || _midi == null)
        {
            _smokePianoStatus = "no-piano-module";
            return;
        }

        try
        {
            var doc = _project.Current;
            var oldJson = System.Text.Json.JsonSerializer.Serialize(doc.Piano, ProjectDocument.JsonOptions);

            var s = doc.Piano;
            s.GridX = 8;
            s.GridY = 6;
            s.RootNote = 36;
            s.Scale = "pentatonic";
            s.Threshold = 0.02;
            s.Decay = 0.5;
            s.VelocityMult = 20;
            s.Channel = 0;
            s.FlipHorizontal = false;

            _piano.EnableForSmoke();

            var black = new byte[64 * 48 * 4];
            var white = new byte[64 * 48 * 4];
            for (var y = 40; y < 48; y++)
            {
                for (var x = 0; x < 8; x++)
                {
                    var i = (y * 64 + x) * 4;
                    white[i] = white[i + 1] = white[i + 2] = white[i + 3] = 255;
                }
            }

            const double step = 0.1;
            _piano.InjectFrameForSmoke(black, 64, 48);
            _piano.Update(step);

            var onBefore = _piano.NoteOnCount;
            _piano.InjectFrameForSmoke(white, 64, 48);
            _piano.Update(step);

            var noteOn = _piano.NoteOnCount - onBefore >= 1
                && _piano.PadOn.Length > 0 && _piano.PadOn[0]
                && _piano.PadNotes[0] == 36;

            var ticks = 0;
            while (ticks < 12 && _piano.PadOn[0])
            {
                _piano.Update(step);
                ticks++;
            }
            var noteOff = !_piano.PadOn[0] && _piano.NoteOffCount > 0;

            _piano.InjectFrameForSmoke(black, 64, 48);
            _piano.Update(step);
            _piano.InjectFrameForSmoke(white, 64, 48);
            _piano.Update(step);
            var retrigger = _piano.ActiveNoteCount > 0;

            _piano.DisableForSmoke();
            var allOff = _piano.ActiveNoteCount == 0;

            s.Scale = "major";
            _project.SaveNow("piano-smoke");
            _project.Reload();
            var persistedDoc = _project.Current;
            var persisted = string.Equals(persistedDoc.Piano.Scale, "major", StringComparison.OrdinalIgnoreCase)
                && persistedDoc.Piano.GridX == 8
                && persistedDoc.Piano.RootNote == 36
                && !persistedDoc.Piano.Enabled;

            var restored = System.Text.Json.JsonSerializer.Deserialize<PianoSettings>(
                oldJson, ProjectDocument.JsonOptions) ?? new PianoSettings();
            _project.Current.Piano = restored;
            _project.SaveNow("piano-smoke-restore");

            var send = !_midi.OutputOpen ? "off" : _piano.SendFailures == 0 ? "ok" : "fail";
            var ok = noteOn && noteOff && retrigger && allOff && persisted && send != "fail";
            _smokePianoStatus = $"{(ok ? "ok" : "fail")}:grid=8x6:scale=pentatonic:note=36"
                + $":on={(noteOn ? "ok" : "fail")}:off={(noteOff ? "ok" : "fail")}"
                + $":retrigger={(retrigger ? "ok" : "fail")}:alloff={(allOff ? "ok" : "fail")}"
                + $":persist={(persisted ? "ok" : "fail")}:send={send}"
                + $":on_count={_piano.NoteOnCount}:off_count={_piano.NoteOffCount}:decay_ticks={ticks}";
            _logger?.Info($"[SMOKE] piano {_smokePianoStatus}");
        }
        catch (Exception ex)
        {
            _smokePianoStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] piano failed", ex);
        }
    }

    private void RunAudioSmoke()
    {
        _smokeAudioDone = true;
        if (_audio == null || _project == null)
        {
            _smokeAudioStatus = "no-audio-module";
            return;
        }

        try
        {
            var doc = _project.Current;
            var oldJson = System.Text.Json.JsonSerializer.Serialize(doc.Audio, ProjectDocument.JsonOptions);

            var s = doc.Audio;
            var enabledBefore = s.Enabled;
            s.FftSize = 2048;
            s.Gain = 1.0;
            s.Smoothing = 0.0;
            s.ShowOverlay = true;

            _audio.EnableForSmoke();

            // 120 BPM: 24 000 samples per beat at 48 kHz. Each beat has a
            // 100 ms 80 Hz burst; even beats add a 40 ms 3 kHz accent.
            const int rate = 48000;
            const int beatSamples = rate / 2;
            const int chunk = 2400;
            var buffer = new float[chunk];
            var beats = 8;
            for (var beat = 0; beat < beats; beat++)
            {
                for (var offset = 0; offset < beatSamples; offset += chunk)
                {
                    Array.Clear(buffer, 0, chunk);
                    for (var i = 0; i < chunk; i++)
                    {
                        var pos = offset + i;
                        if (pos < 4800)
                        {
                            var env = Math.Min(1.0, Math.Min(pos / 480.0, (4800 - pos) / 480.0));
                            buffer[i] += (float)(0.5 * env * Math.Sin(2 * Math.PI * 80.0 * pos / rate));
                            if (beat % 2 == 0 && pos < 1920)
                            {
                                var env2 = Math.Min(1.0, Math.Min(pos / 240.0, (1920 - pos) / 240.0));
                                buffer[i] += (float)(0.3 * env2 * Math.Sin(2 * Math.PI * 3000.0 * pos / rate));
                            }
                        }
                    }
                    _audio.InjectSamplesForSmoke(buffer);
                    _audio.Update(chunk / (double)rate);
                }
            }

            var onsets = _audio.OnsetCount;
            var bpm = _audio.Bpm;
            var beatOk = onsets >= 6 && onsets <= 12 && bpm >= 100 && bpm <= 140;

            // End on a continuous 200 ms bass tone so the last FFT window is 80 Hz only.
            var tailLength = 4 * chunk;
            var tailPos = 0;
            for (var c = 0; c < 4; c++)
            {
                for (var i = 0; i < chunk; i++)
                {
                    var pos = tailPos++;
                    var env = Math.Min(1.0, Math.Min(pos / 480.0, (tailLength - pos) / 480.0));
                    buffer[i] = (float)(0.5 * Math.Max(0, env) * Math.Sin(2 * Math.PI * 80.0 * pos / rate));
                }
                _audio.InjectSamplesForSmoke(buffer);
                _audio.Update(chunk / (double)rate);
            }

            var low = _audio.LowBand;
            var mid = _audio.MidBand;
            var high = _audio.HighBand;
            var rms = _audio.Rms;
            var devState = _audio.SourceState;
            var bandsOk = low > 0.05 && low > high * 5 && rms > 0.05;
            var spectrumOk = _audio.Spectrum.Length == 1024 && low > 0;

            _audio.DisableForSmoke();

            s.Gain = 2.5;
            s.ShowOverlay = false;
            _project.SaveNow("audio-smoke");
            _project.Reload();
            var reloaded = _project.Current;
            var persisted = Math.Abs(reloaded.Audio.Gain - 2.5) < 1e-9
                && !reloaded.Audio.ShowOverlay
                && reloaded.Audio.FftSize == 2048
                && reloaded.Audio.Enabled == enabledBefore
                && reloaded.SchemaVersion == ProjectDocument.CurrentSchemaVersion;

            var restored = System.Text.Json.JsonSerializer.Deserialize<AudioSettings>(
                oldJson, ProjectDocument.JsonOptions) ?? new AudioSettings();
            _project.Current.Audio = restored;
            _project.SaveNow("audio-smoke-restore");

            var ok = beatOk && bandsOk && spectrumOk && persisted;
            _smokeAudioStatus = $"{(ok ? "ok" : "fail")}:rate={_audio.SampleRate}"
                + $":fft={_audio.FftSize}:onsets={onsets}:bpm={bpm:F1}"
                + $":low={low:F3}:mid={mid:F3}:high={high:F3}:rms={rms:F3}"
                + $":persist={(persisted ? "ok" : "fail")}:dev={devState}";
            _logger?.Info($"[SMOKE] audio {_smokeAudioStatus}");
        }
        catch (Exception ex)
        {
            _smokeAudioStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] audio failed", ex);
        }
    }

    private string PrepareShaderSmokeDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "vj-shader-smoke");
        if (System.IO.Directory.Exists(dir)) System.IO.Directory.Delete(dir, true);
        System.IO.Directory.CreateDirectory(dir);

        File.WriteAllText(Path.Combine(dir, "smoke-pass.fs"),
@"uniform float u_time;
uniform vec2 u_resolution;
uniform float u_alpha;
uniform float u_audio_low;
uniform float u_audio_mid;
uniform float u_audio_high;
void main()
{
    vec2 uv = gl_FragCoord.xy / u_resolution;
    vec3 c = vec3(0.2, 0.8, 0.4)
        + vec3(uv.x * 0.0 + u_time * 0.0 + u_audio_low * 0.0
        + u_audio_mid * 0.0 + u_audio_high * 0.0);
    gl_FragColor = vec4(c, u_alpha);
}");

        File.WriteAllText(Path.Combine(dir, "smoke-fail.fs"),
@"uniform float u_time;
void main()
{
    gl_FragColor = vec4(1.0, 0.0, 0.0;
}");

        File.WriteAllText(Path.Combine(dir, "smoke-isf.isf"),
@"/*{
    ""DESCRIPTION"": ""Smoke ISF"",
    ""CATEGORY"": ""Generator"",
    ""INPUTS"": [
        { ""NAME"": ""speed"", ""TYPE"": ""float"", ""DEFAULT"": 1.0, ""MIN"": 0.0, ""MAX"": 4.0 }
    ]
}*/
void main()
{
    vec2 uv = gl_FragCoord.xy / RENDERSIZE;
    gl_FragColor = vec4(0.1, 0.2, 0.9 + 0.0 * speed * TIME + 0.0 * uv.x, u_alpha);
}");

        // Shadertoy-style aliases: the probe is white only if the renderer really
        // pushed values into iResolution, iTime and iFrame (unset -> black).
        var pack = Path.Combine(dir, "pack");
        System.IO.Directory.CreateDirectory(pack);
        File.WriteAllText(Path.Combine(pack, "alias.fs"),
@"uniform vec2 iResolution;
uniform float iTime;
uniform float iFrame;
uniform float u_delta;
void main()
{
    float r = step(100.0, iResolution.x);
    float g = step(0.001, iTime) * step(0.001, u_delta);
    float b = step(0.5, iFrame);
    gl_FragColor = vec4(r, g, b, 1.0);
}");

        _logger?.Info($"[Shader] smoke dir {dir}");
        return dir;
    }

    private void RunShaderSmoke()
    {
        if (_shader == null || _project == null || _render == null)
        {
            _smokeShaderStatus = "no-shader-module";
            _smokeShaderDone = true;
            return;
        }

        try
        {
            _shaderSmokeOldJson = System.Text.Json.JsonSerializer.Serialize(
                _project.Current.Shader, ProjectDocument.JsonOptions);
            _shaderSmokeLibOk = _shader.Entries.Count >= 4
                && _shader.Entries.Any(e => e.FileName.Contains('/'));

            if (!_shader.SelectByFile("smoke-pass.fs"))
            {
                _smokeShaderStatus = "fail:missing-pass";
                _smokeShaderDone = true;
                return;
            }
            _render.ResetShaderProbe();
            _shaderSmokeStage = 1;
            _shaderSmokeDeadline = DateTimeOffset.Now.AddSeconds(2);
            _logger?.Info($"[SMOKE] shader stage=pass lib={_shader.Entries.Count}");
        }
        catch (Exception ex)
        {
            _smokeShaderStatus = "error:" + ex.GetType().Name;
            _smokeShaderDone = true;
            _logger?.Error("[SMOKE] shader failed", ex);
        }
    }

    private void PollShaderSmoke()
    {
        if (_smokeShaderDone || _shaderSmokeStage == 0 || _shader == null || _project == null || _render == null)
            return;
        if (DateTimeOffset.Now < _shaderSmokeDeadline) return;

        try
        {
            switch (_shaderSmokeStage)
            {
                case 1:
                    _shaderSmokeProbe = _render.LastShaderProbe ?? "na";
                    _shaderSmokePassOk = _shader.ActiveCompiled
                        && ProbeIs(_shaderSmokeProbe, 51, 204, 102);
                    _shader.SelectByFile("smoke-isf.isf");
                    _render.ResetShaderProbe();
                    _shaderSmokeStage = 2;
                    _shaderSmokeDeadline = DateTimeOffset.Now.AddSeconds(2);
                    _logger?.Info($"[SMOKE] shader stage=isf probe={_shaderSmokeProbe} compiled={_shader.ActiveCompiled}");
                    break;

                case 2:
                    _shaderSmokeIsfProbe = _render.LastShaderProbe ?? "na";
                    _shaderSmokeIsfOk = _shader.ActiveCompiled
                        && ProbeIs(_shaderSmokeIsfProbe, 26, 51, 230);
                    _shader.SelectByFile("pack/alias.fs");
                    _render.ResetShaderProbe();
                    _shaderSmokeStage = 3;
                    _shaderSmokeDeadline = DateTimeOffset.Now.AddSeconds(2);
                    _logger?.Info($"[SMOKE] shader stage=alias isf_probe={_shaderSmokeIsfProbe} compiled={_shader.ActiveCompiled}");
                    break;

                case 3:
                    _shaderSmokeAliasProbe = _render.LastShaderProbe ?? "na";
                    _shaderSmokeAliasOk = _shader.ActiveCompiled
                        && ProbeIs(_shaderSmokeAliasProbe, 255, 255, 255);
                    // Hot reload: swap the file under the active shader and let the
                    // ~1 s library poll pick it up without restarting.
                    _shader.SelectByFile("smoke-pass.fs");
                    _render.ResetShaderProbe(_shader.Revision + 1);
                    File.WriteAllText(Path.Combine(_shader.Directory, "smoke-pass.fs"),
@"uniform float u_alpha;
void main()
{
    gl_FragColor = vec4(0.9, 0.2, 0.1, u_alpha);
}");
                    _shaderSmokeStage = 4;
                    _shaderSmokeDeadline = DateTimeOffset.Now.AddSeconds(4);
                    _logger?.Info($"[SMOKE] shader stage=hot alias_probe={_shaderSmokeAliasProbe} revision={_shader.Revision}");
                    break;

                case 4:
                    _shaderSmokeHotProbe = _render.LastShaderProbe ?? "na";
                    _shaderSmokeHotOk = _shader.ActiveCompiled
                        && ProbeIs(_shaderSmokeHotProbe, 230, 51, 26);
                    _shader.SelectByFile("smoke-fail.fs");
                    _shaderSmokeStage = 5;
                    _shaderSmokeDeadline = DateTimeOffset.Now.AddSeconds(2);
                    _logger?.Info($"[SMOKE] shader stage=fail hot_probe={_shaderSmokeHotProbe} compiled={_shader.ActiveCompiled} revision={_shader.Revision}");
                    break;

                case 5:
                    _shaderSmokeFailOk = !_shader.ActiveCompiled
                        && !string.IsNullOrEmpty(_shader.ActiveLog);

                    var s = _project.Current.Shader;
                    s.Alpha = 0.333;
                    _shader.SetEnabled(false);
                    _project.SaveNow("shader-smoke");
                    _project.Reload();
                    var reloaded = _project.Current;
                    _shaderSmokePersistOk = reloaded.SchemaVersion == ProjectDocument.CurrentSchemaVersion
                        && Math.Abs(reloaded.Shader.Alpha - 0.333) < 1e-9
                        && !reloaded.Shader.Enabled;

                    var restored = System.Text.Json.JsonSerializer.Deserialize<ShaderSettings>(
                        _shaderSmokeOldJson, ProjectDocument.JsonOptions) ?? new ShaderSettings();
                    _project.Current.Shader = restored;
                    _project.SaveNow("shader-smoke-restore");

                    var ok = _shaderSmokeLibOk && _shaderSmokePassOk && _shaderSmokeIsfOk
                        && _shaderSmokeAliasOk && _shaderSmokeHotOk
                        && _shaderSmokeFailOk && _shaderSmokePersistOk;
                    _smokeShaderStatus = $"{(ok ? "ok" : "fail")}:lib={_shader.Entries.Count}"
                        + $":pass={(_shaderSmokePassOk ? "ok" : "fail")}:probe={_shaderSmokeProbe}"
                        + $":isf={(_shaderSmokeIsfOk ? "ok" : "fail")}:isf_probe={_shaderSmokeIsfProbe}"
                        + $":alias={(_shaderSmokeAliasOk ? "ok" : "fail")}:alias_probe={_shaderSmokeAliasProbe}"
                        + $":hot={(_shaderSmokeHotOk ? "ok" : "fail")}:hot_probe={_shaderSmokeHotProbe}"
                        + $":fail={(_shaderSmokeFailOk ? "ok" : "fail")}"
                        + $":persist={(_shaderSmokePersistOk ? "ok" : "fail")}"
                        + $":log={(_shader.ActiveLog.Length > 60 ? _shader.ActiveLog.Substring(0, 60) : _shader.ActiveLog).Replace('\n', ' ')}";
                    _logger?.Info($"[SMOKE] shader {_smokeShaderStatus}");
                    _smokeShaderDone = true;
                    break;
            }
        }
        catch (Exception ex)
        {
            _smokeShaderStatus = "error:" + ex.GetType().Name;
            _smokeShaderDone = true;
            _logger?.Error("[SMOKE] shader failed", ex);
        }
    }

    private static bool ProbeIs(string probe, int r, int g, int b)
    {
        if (!probe.StartsWith("px=", StringComparison.Ordinal)) return false;
        var parts = probe.Substring(3).Split(',');
        if (parts.Length < 3) return false;
        return int.TryParse(parts[0], out var pr)
            && int.TryParse(parts[1], out var pg)
            && int.TryParse(parts[2], out var pb)
            && Math.Abs(pr - r) <= 8 && Math.Abs(pg - g) <= 8 && Math.Abs(pb - b) <= 8;
    }

    private int _genSmokeStage;
    private DateTimeOffset _genSmokeDeadline;
    private readonly System.Collections.Generic.List<string> _genSmokeProbes = new();
    private readonly System.Collections.Generic.List<bool> _genSmokeCompiled = new();

    private void PollGenerativeSmoke(int elapsed)
    {
        if (_generative == null || _project == null || _render == null) return;
        if (_genSmokeStage == 0)
        {
            if (elapsed < 3) return;
            _generative.SelectMode("noise");
            _render.ResetGenerativeProbe();
            _genSmokeStage = 1;
            _genSmokeDeadline = DateTimeOffset.Now.AddSeconds(2);
            return;
        }
        if (DateTimeOffset.Now < _genSmokeDeadline) return;

        _genSmokeProbes.Add(_render.LastGenerativeProbe ?? "na");
        _genSmokeCompiled.Add(_generative.ActiveCompiled);
        var modes = GenerativeModule.Modes;
        if (_genSmokeStage < modes.Length)
        {
            _generative.SelectMode(modes[_genSmokeStage]);
            _render.ResetGenerativeProbe();
            _genSmokeStage++;
            _genSmokeDeadline = DateTimeOffset.Now.AddSeconds(2);
            return;
        }

        var ok = _genSmokeCompiled.Count == modes.Length
            && _genSmokeCompiled.All(c => c)
            && _genSmokeProbes.All(ProbeNonBlack);

        // Persist check: schema v8 must round-trip the generative block.
        var g = _project.Current.Generative;
        g.Mode = "feedback";
        g.Speed = 1.5;
        g.Alpha = 0.8;
        _project.SaveNow("generative-smoke");
        _project.Reload();
        var reloaded = _project.Current;
        var persisted = reloaded.SchemaVersion == ProjectDocument.CurrentSchemaVersion
            && reloaded.Generative.Mode == "feedback"
            && Math.Abs(reloaded.Generative.Speed - 1.5) < 1e-9
            && Math.Abs(reloaded.Generative.Alpha - 0.8) < 1e-9;

        _generative.SetEnabled(false);
        _project.SaveNow("generative-smoke-off");

        _smokeGenerativeStatus = $"{(ok && persisted ? "ok" : "fail")}:modes={string.Join(',', modes)}"
            + $":probes={string.Join('|', _genSmokeProbes)}:persist={(persisted ? "ok" : "fail")}";
        _logger?.Info($"[SMOKE] generative {_smokeGenerativeStatus}");
        _smokeGenerativeDone = true;
    }

    private bool _cinemaSmokeStarted;

    private void PollCinemaSmoke(int elapsed)
    {
        if (_cinema == null || _project == null || _scenes == null) return;

        if (!_cinemaSmokeStarted)
        {
            if (elapsed < 3) return;
            _cinemaSmokeStarted = true;
            _cinemaSmokeOldJson = System.Text.Json.JsonSerializer.Serialize(
                _project.Current.Cinema, ProjectDocument.JsonOptions);
            try
            {
                _scenes.EnsureScenes(2);
                var c = _project.Current.Cinema;
                c.Cues.Clear();
                c.Position = 0;
                c.Playing = false;
                c.Loop = false;
                c.Bpm = 0;
                _cinema.AddCue(1.0, "scene.switch", "1");
                _cinema.AddCue(2.0, "generative.mode", "particles");
                _cinema.AddCue(3.0, "scene.switch", "0");
                _cinema.AddCue(3.5, "generative.mode", "off");
                _cinema.Play();
                _logger?.Info("[SMOKE] cinema stage=play cues=4");
            }
            catch (Exception ex)
            {
                _smokeCinemaStatus = "error:" + ex.GetType().Name;
                _smokeCinemaDone = true;
                _logger?.Error("[SMOKE] cinema failed", ex);
            }
            return;
        }

        if (elapsed < 9) return;

        try
        {
            var firedOk = _cinema.FiredCount >= 3
                && _cinema.LastFired != null
                && _scenes.ActiveSceneIndex == 0; // cue 3 voltou para a cena 0
            var genOk = _generative != null && !_generative.Enabled; // cue 4 desligou
            var posOk = _cinema.Position > 3.0;

            // Persist check: cues + transport round-trip through schema v9.
            _project.SaveNow("cinema-smoke");
            _project.Reload();
            var reloaded = _project.Current;
            var persisted = reloaded.SchemaVersion == ProjectDocument.CurrentSchemaVersion
                && reloaded.Cinema.Cues.Count == 4
                && reloaded.Cinema.Cues.Any(c => c.Action == "generative.mode" && c.Target == "particles")
                && reloaded.Cinema.Cues.Any(c => c.Action == "scene.switch" && c.Target == "1");

            // Phase 12 coverage: setlist swap, speed clamp and MIDI-clock advance.
            var setlistOk = false;
            var speedOk = false;
            var clockOk = false;
            var autoNextOk = false;
            var ltcOk = false;
            try
            {
                var live = _project.Current.Cinema;
                live.Setlists.Clear();
                live.ActiveSetlist = "";
                live.Speed = 1.0;
                live.ClockSync = false;
                _cinema.SaveSetlist("smoke-song");
                live.Cues.Clear();
                _cinema.AddCue(9.9, "scene.switch", "0");
                setlistOk = live.Setlists.Count == 1
                    && _cinema.LoadSetlist("smoke-song")
                    && live.Cues.Count == 4
                    && live.Position == 0;
                _cinema.SetSpeed(2.0);
                _cinema.SetSpeed(99);
                speedOk = Math.Abs(live.Speed - 4.0) < 0.001;
                live.Enabled = true;
                live.Playing = true;
                live.ClockSync = true;
                live.Position = 0;
                for (var i = 0; i < 8; i++)
                {
                    _cinema.OnMidiClock();
                    System.Threading.Thread.Sleep(25); // realistic 40ms pulse spacing
                }
                clockOk = live.Position > 0.05;
                live.ClockSync = false;
                live.Playing = false;
                live.Enabled = false;

                // Auto-next: end of timeline with an active setlist must load
                // the next one and keep playing (QLab playlist semantics).
                try
                {
                    live.AutoNext = true;
                    _cinema.SaveSetlist("smoke-song-2");
                    _cinema.LoadSetlist("smoke-song");
                    live.Position = _cinema.Duration - 0.02;
                    live.Playing = true;
                    live.Enabled = true;
                    _cinema.Update(0.1);
                    autoNextOk = string.Equals(live.ActiveSetlist, "smoke-song-2", StringComparison.OrdinalIgnoreCase)
                        && live.Position == 0
                        && live.Playing;
                    live.AutoNext = false;
                    live.Playing = false;
                    live.Enabled = false;
                }
                catch { }

                // LTC end-to-end: synthetic SMPTE audio -> AudioModule decoder
                // -> LtcFrameReady -> CinemaModule.OnLtc -> playhead snap.
                try
                {
                    if (_audio != null)
                    {
                        _audio.EnableForSmoke();
                        // 30 frames from ff=0 keeps every BCD digit valid
                        // (tens-of-frames is only 2 bits — no carry logic).
                        var pcm = Vj_S0le_0.Audio.LtcEncoder.Render(
                            _audio.SampleRate, 30, 0, 0, 30, 0, 30);
                        var chunk = 8192;
                        for (var off = 0; off + chunk <= pcm.Length; off += chunk)
                        {
                            var part = new float[chunk];
                            Array.Copy(pcm, off, part, 0, chunk);
                            _audio.InjectSamplesForSmoke(part);
                            _audio.Update(chunk / (double)_audio.SampleRate);
                        }
                        live.LtcSync = true;
                        live.LtcFps = 30;
                        var lastLtc = _audio.LastLtc;
                        if (lastLtc != null) _cinema.OnLtc(lastLtc);
                        ltcOk = lastLtc != null
                            && lastLtc.TimelineSeconds > 30.0 && lastLtc.TimelineSeconds < 31.0
                            && _cinema.LastLtcSeconds > 29.5
                            && Math.Abs(live.Position - Math.Min(lastLtc.TimelineSeconds, _cinema.Duration)) < 0.01;
                        live.LtcSync = false;
                        _audio.DisableForSmoke();
                    }
                }
                catch { }
            }
            catch { }

            var restored = System.Text.Json.JsonSerializer.Deserialize<CinemaSettings>(
                _cinemaSmokeOldJson, ProjectDocument.JsonOptions) ?? new CinemaSettings();
            _project.Current.Cinema = restored;
            _project.SaveNow("cinema-smoke-restore");
            _cinema.Stop();

            var ok = firedOk && genOk && posOk && persisted && setlistOk && speedOk && clockOk && autoNextOk && ltcOk;
            _smokeCinemaStatus = $"{(ok ? "ok" : "fail")}:pos={_cinema.Position:F1}s"
                + $":fired={_cinema.FiredCount}:last={_cinema.LastFired}"
                + $":scene={_scenes.ActiveSceneIndex}:gen={(_generative?.Enabled == true)}"
                + $":persist={(persisted ? "ok" : "fail")}"
                + $":setlist={(setlistOk ? "ok" : "fail")}:speed={(speedOk ? "ok" : "fail")}:clock={(clockOk ? "ok" : "fail")}"
                + $":autonext={(autoNextOk ? "ok" : "fail")}:ltc={(ltcOk ? "ok" : "fail")}";
            _logger?.Info($"[SMOKE] cinema {_smokeCinemaStatus}");
        }
        catch (Exception ex)
        {
            _smokeCinemaStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] cinema failed", ex);
        }
        _smokeCinemaDone = true;
    }

    private void PollVideoArtSmoke(int elapsed)
    {
        if (_media == null || _project == null || _scenes == null) return;

        if (!_videoArtSmokeStarted)
        {
            if (elapsed < 3) return;
            _videoArtSmokeStarted = true;
            var video = FindSmokeVideo();
            if (video == null)
            {
                _smokeVideoArtStatus = "no-sample";
                _smokeVideoArtDone = true;
                _logger?.Warn("[SMOKE] videoart: no local mp4 sample found");
                return;
            }
            try
            {
                _videoArtSmokeOldJson = System.Text.Json.JsonSerializer.Serialize(
                    _project.Current.Scenes, ProjectDocument.JsonOptions);

                _scenes.EnsureScenes(2);
                var active = _scenes.ActiveSceneIndex;
                _videoArtSmokeScene = active;
                var scene = _project.Current.Scenes[active];
                scene.Layers.Clear();
                var layer = new LayerData
                {
                    Name = "videoart-smoke",
                    MediaUri = video,
                    Opacity = 1.0,
                    Visible = true,
                    Loop = "pingpong",
                    InPoint = 0.0,
                    OutPoint = 2.0,
                    Speed = 1.0
                };
                scene.Layers.Add(layer);
                // Rebuild the active scene in place (no crossfade) to isolate
                // whether NV12-in-scene crashes outside transitions.
                _scenes.SetLayerOpacity(0, 1.0);
                _videoArtMinPos = double.MaxValue;
                _videoArtMaxPos = 0;
                _videoArtSawReverse = false;
                _videoArtPrevPos = -1;
                _logger?.Info($"[SMOKE] videoart stage=pingpong in=0 out=2 uri={Path.GetFileName(video)}");
            }
            catch (Exception ex)
            {
                _smokeVideoArtStatus = "error:" + ex.GetType().Name;
                _smokeVideoArtDone = true;
                _logger?.Error("[SMOKE] videoart failed", ex);
            }
            return;
        }

        // Track position bounds and direction reversals while the clip runs.
        var transport = _scenes.Layers
            .Select(l => l.Source)
            .OfType<IVideoTransport>()
            .FirstOrDefault();
        if (transport != null)
        {
            var pos = transport.PositionSeconds;
            if (pos > 0)
            {
                if (pos < _videoArtMinPos) _videoArtMinPos = pos;
                if (pos > _videoArtMaxPos) _videoArtMaxPos = pos;
                if (_videoArtPrevPos >= 0 && pos < _videoArtPrevPos - 0.15) _videoArtSawReverse = true;
                _videoArtPrevPos = pos;
            }
        }

        if (elapsed < 12) return;

        try
        {
            var scenesJson = System.Text.Json.JsonSerializer.Serialize(
                _project.Current.Scenes, ProjectDocument.JsonOptions);
            var si = _videoArtSmokeScene >= 0 ? _videoArtSmokeScene : 0;
            var persisted = _project.Current.Scenes[si].Layers.Any(l => l.Loop == "pingpong" && l.OutPoint == 2.0);
            _project.SaveNow("videoart-smoke");
            _project.Reload();
            persisted = persisted && _project.Current.Scenes[si].Layers.Any(l => l.Loop == "pingpong" && l.OutPoint == 2.0);

            var old = System.Text.Json.JsonSerializer.Deserialize<List<SceneData>>(
                _videoArtSmokeOldJson, ProjectDocument.JsonOptions);
            if (old != null) _project.Current.Scenes = old;
            _project.SaveNow("videoart-smoke-restore");

            if (transport == null)
            {
                _smokeVideoArtStatus = "fail:no-transport";
                _smokeVideoArtDone = true;
                _logger?.Info("[SMOKE] videoart fail:no-transport");
                return;
            }
            var minPos = _videoArtMinPos == double.MaxValue ? 0 : _videoArtMinPos;
            var regionOk = _videoArtSawReverse
                && _videoArtMaxPos <= 2.6
                && minPos <= 1.2;
            var ok = persisted && regionOk;
            _smokeVideoArtStatus = $"{(ok ? "ok" : "fail")}:pos={minPos:F1}..{_videoArtMaxPos:F1}s"
                + $":reverse={_videoArtSawReverse}:persist={(persisted ? "ok" : "fail")}";
            _logger?.Info($"[SMOKE] videoart {_smokeVideoArtStatus}");
        }
        catch (Exception ex)
        {
            _smokeVideoArtStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] videoart failed", ex);
        }
        _smokeVideoArtDone = true;
    }

    /// <summary>
    /// Wall smoke: forces quadrant mode (4 cells, 2 scenes) for a few seconds,
    /// verifies the renderer stays healthy, then restores wall settings.
    /// Deterministic on any screen count.
    /// </summary>
    private void PollWallSmoke(int elapsed)
    {
        if (_project == null || _render == null) { _smokeWallDone = true; return; }

        if (_smokeWallOldJson == null)
        {
            _smokeWallOldJson = System.Text.Json.JsonSerializer.Serialize(
                _project.Current.Wall, ProjectDocument.JsonOptions);
            var wall = _project.Current.Wall;
            wall.Enabled = true;
            wall.Quadrants = true;
            wall.ConsoleScreen = -1; // cells mode: console_screen>=0 yields zero cells
            wall.Scenes = new List<int> { 0, 1, 0, 1 };
            _scenes?.EnsureScenes(2);
            _scenes?.InvalidateWallCache();
            // Exercise the per-cell gen_mode path: scene 1 overrides to
            // 'geometry' while the global mode stays 'noise'.
            _project.Current.Scenes[1].GenMode = "geometry";
            _generative?.SetEnabled(true, markDirty: false);
            _project.MarkDirty("wall-smoke");
            _logger?.Info($"[SMOKE] wall stage=quads scenes=2 cells=4 gen=on scene1=geometry " +
                          $"dbg genmode1='{_scenes?.GenModeForScene(1)}' count={_project.Current.Scenes.Count}");
        }

        // Second stage: mirror on — every cell must follow the active scene.
        if (elapsed >= 4 && !_smokeWallMirrorSet)
        {
            _smokeWallMirrorSet = true;
            _project.Current.Wall.Mirror = true;
            _project.MarkDirty("wall-smoke-mirror");
            _logger?.Info("[SMOKE] wall stage=mirror on");
        }

        if (elapsed < 12) return;

        var health = _render.Health;
        var cellsNow = _render.WallCellCount;
        var ok = health == ModuleHealth.Healthy && cellsNow == 4;
        _smokeWallStatus = $"{(ok ? "ok" : "fail")}:cells={cellsNow}:mirror={(_smokeWallMirrorSet ? "on" : "off")}:health={health}";
        try
        {
            var old = System.Text.Json.JsonSerializer.Deserialize<WallSettings>(
                _smokeWallOldJson, ProjectDocument.JsonOptions) ?? new WallSettings();
            _project.Current.Wall = old;
            _scenes?.InvalidateWallCache();
            _project.SaveNow("wall-smoke-restore");
        }
        catch (Exception ex)
        {
            _logger?.Warn($"[SMOKE] wall restore failed: {ex.Message}");
        }
        _smokeWallDone = true;
        _logger?.Info($"[SMOKE] wall {_smokeWallStatus}");
    }

    private static bool ProbeNonBlack(string probe)
    {
        if (!probe.StartsWith("px=", StringComparison.Ordinal)) return false;
        var parts = probe.Substring(3).Split(',');
        if (parts.Length < 3) return false;
        return int.TryParse(parts[0], out var r)
            && int.TryParse(parts[1], out var g)
            && int.TryParse(parts[2], out var b)
            && r + g + b > 15;
    }

    private void RunMappingSmoke()
    {
        if (_mapping == null)
        {
            _smokeMappingDone = true;
            _smokeMappingStatus = "no-mapping-module";
            return;
        }
        try
        {
            // Stage 1: one full-frame surface so the center probe must read the
            // solid red asset through the homography.
            EnsureSmokeSceneAssets(out var png, out _);
            _mapping.ClearSurfaces();
            _mapping.AddSurface("Smoke Full", png, SurfaceCorner.UnitSquare());
            _render?.ResetMappingProbe();
            _mappingSmokeStage = 1;
            _mappingSmokeDeadline = DateTimeOffset.UtcNow.AddSeconds(3);
            _smokeMappingStatus = "pending";
            _logger?.Info("[SMOKE] mapping: probe stage (1 full-frame surface)");
        }
        catch (Exception ex)
        {
            _smokeMappingDone = true;
            _smokeMappingStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] mapping smoke failed", ex);
        }
    }

    private void PollMappingSmoke()
    {
        if (_mappingSmokeStage == 0 || _mapping == null || _project == null) return;
        try
        {
            if (_mappingSmokeStage == 1)
            {
                var probe = _render?.LastMappingProbe;
                if (probe != null)
                {
                    _mappingSmokeProbe = probe;
                    StartMappingFpsStage();
                }
                else if (DateTimeOffset.UtcNow >= _mappingSmokeDeadline)
                {
                    _smokeMappingStatus = "timeout:probe";
                    _mappingSmokeStage = 0;
                    _smokeMappingDone = true;
                    _logger?.Warn("[SMOKE] mapping probe timeout");
                }
                return;
            }

            if (_mappingSmokeStage == 2)
            {
                if (DateTimeOffset.UtcNow < _mappingSmokeDeadline) return;

                var seconds = (DateTimeOffset.UtcNow - _mappingSmokeStart).TotalSeconds;
                var fps8 = seconds > 0 ? (_frameCount - _mappingSmokeStartFrames) / seconds : 0;

                // Save/reload must reproduce the same corners (schema v3).
                var expected = _mapping.Surfaces.ToList();
                _project.SaveNow("mapping-smoke");
                _project.Reload();
                _mapping.Rebuild();
                var actual = _mapping.Surfaces;
                var persist = expected.Count == actual.Count;
                for (var i = 0; i < actual.Count && persist; i++)
                    persist = actual[i].CornersEqual(expected[i]);

                _smokeMappingStatus =
                    $"ok:surfaces={actual.Count}:persist={(persist ? "ok" : "fail")}:probe={_mappingSmokeProbe}:fps8={fps8:F1}";
                _logger?.Info($"[SMOKE] mapping {_smokeMappingStatus}");

                // Do not leave the smoke surfaces behind for the next run.
                _mapping.ClearSurfaces();
                _mappingSmokeStage = 0;

                // Stage 3: the same shader must accept an NV12 video surface.
                var video = _mediaFile ?? FindSmokeVideo();
                if (video != null && _media != null)
                {
                    _mapping.AddSurface("Smoke NV12", video, SurfaceCorner.UnitSquare());
                    _mappingProbeReset = false;
                    _mappingSmokeStage = 3;
                    _mappingSmokeDeadline = DateTimeOffset.UtcNow.AddSeconds(6);
                    _logger?.Info($"[SMOKE] mapping: nv12 surface stage uri={video}");
                }
                else
                {
                    _smokeMappingStatus += ":nv12=na";
                    _smokeMappingDone = true;
                    _project.SaveNow("mapping-smoke-cleanup");
                    _logger?.Info($"[SMOKE] mapping {_smokeMappingStatus}");
                }
                return;
            }

            if (_mappingSmokeStage == 3)
            {
                if (!_mappingProbeReset)
                {
                    var source = _mapping.Layers.FirstOrDefault()?.Source;
                    if (source != null && source.Width > 0 && source.Height > 0 && source.HasFrame)
                    {
                        _render?.ResetMappingProbe();
                        _mappingProbeReset = true;
                        _mappingSmokeDeadline = DateTimeOffset.UtcNow.AddSeconds(4);
                    }
                    else if (DateTimeOffset.UtcNow >= _mappingSmokeDeadline)
                    {
                        _smokeMappingStatus += $":nv12=timeout:{source?.State}";
                        _mappingSmokeStage = 0;
                        _smokeMappingDone = true;
                        _mapping.ClearSurfaces();
                        _project.SaveNow("mapping-smoke-cleanup");
                        _logger?.Warn($"[SMOKE] mapping {_smokeMappingStatus}");
                    }
                    return;
                }

                var probe = _render?.LastMappingProbe;
                if (probe == null && DateTimeOffset.UtcNow < _mappingSmokeDeadline) return;

                _smokeMappingStatus += $":nv12={probe ?? "timeout"}";
                _mappingSmokeStage = 0;
                _smokeMappingDone = true;
                _mapping.ClearSurfaces();
                _project.SaveNow("mapping-smoke-cleanup");
                _logger?.Info($"[SMOKE] mapping {_smokeMappingStatus}");
            }
        }
        catch (Exception ex)
        {
            _smokeMappingStatus = "error:" + ex.GetType().Name;
            _mappingSmokeStage = 0;
            _smokeMappingDone = true;
            _logger?.Error("[SMOKE] mapping poll failed", ex);
        }
    }

    private void StartMappingFpsStage()
    {
        if (_mapping == null) return;
        _mapping.ClearSurfaces();
        EnsureSmokeSceneAssets(out var png, out _);
        for (var row = 0; row < 2; row++)
        {
            for (var col = 0; col < 4; col++)
            {
                var x0 = 0.01 + col * 0.245;
                var y0 = 0.02 + row * 0.48;
                _mapping.AddSurface($"Smoke {row * 4 + col + 1}", png,
                    SurfaceCorner.Inset(x0, y0, x0 + 0.235, y0 + 0.46));
            }
        }
        _mappingSmokeStartFrames = _frameCount;
        _mappingSmokeStart = DateTimeOffset.UtcNow;
        _mappingSmokeDeadline = _mappingSmokeStart.AddSeconds(4);
        _mappingSmokeStage = 2;
        _logger?.Info("[SMOKE] mapping: fps stage (8 surfaces)");
    }

    private static string? FindSmokeVideo()    {
        var candidates = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "blobtrack-invert-20261120-234909.mp4"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "rotroscop-20261129-180714.mp4"),
        };
        foreach (var c in candidates) if (File.Exists(c)) return c;
        var downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        if (Directory.Exists(downloads))
        {
            var f = Directory.EnumerateFiles(downloads, "*.mp4").FirstOrDefault();
            if (f != null) return f;
        }
        return null;
    }

    // The probe reports "nonblack=46%". A real camera scene never fills a
    // block completely: clothes and shadow leave part of it dark, so demanding
    // 100% reported a working feed as black. Anything unparseable counts as
    // "not measured" and must never pass as an image.
    private static double ParseNonBlack(string? probe)
    {
        if (probe == null) return 0;
        var i = probe.IndexOf("nonblack=", StringComparison.Ordinal);
        if (i < 0) return 0;
        var span = probe.Substring(i + "nonblack=".Length);
        var end = span.IndexOf(':');
        if (end >= 0) span = span.Substring(0, end);
        return double.TryParse(span.TrimEnd('%'),
            System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var v)
            ? v / 100.0
            : 0;
    }

    // --webcam names a device, but naming a device does not put it on screen:
    // the renderer draws the compiled scene, and the default scene holds a
    // shader. Passing --webcam used to open the camera and still show the
    // shader, which reads as "the camera is broken". So a camera given on the
    // command line is staged as a layer, the same path a saved cue takes.
    private bool StageWebcamOnLaunch => _webcamUriFromArgs && !_smokeWebcam;

    private void StageWebcamIntoScene()
    {
        if (_project == null || _scenes == null || _media == null) return;
        try
        {
            _scenes.EnsureScenes(1);
            var scene = _project.Current.Scenes[_scenes.ActiveSceneIndex];
            if (scene.Layers.Count == 1 &&
                string.Equals(scene.Layers[0].MediaUri, _webcamUri, StringComparison.OrdinalIgnoreCase))
                return;
            scene.Layers.Clear();
            scene.Layers.Add(new LayerData
            {
                Name = "webcam",
                MediaUri = _webcamUri,
                Opacity = 1.0,
                Visible = true,
                Loop = "loop",
                Speed = 1.0
            });
            // Reapply compiles the document into what the renderer draws.
            _scenes.Reapply();
            if (_render != null)
                _render.MediaMode = Vj_S0le_0.Render.MediaFillMode.Fit;
            _logger?.Info($"[Webcam] staged '{_webcamUri}' on scene '{scene.Name}' " +
                          $"(compiled layers={_scenes.Layers.Count}, MediaMode=Fit)");
        }
        catch (Exception ex)
        {
            _logger?.Warn($"[Webcam] staging failed: {ex.Message}");
        }
    }

    private void RunWebcamSmoke()
    {
        _smokeWebcamDone = true;
        if (_media == null)
        {
            _smokeWebcamStatus = "no-media-module";
            return;
        }
        try
        {
            // Never block the UI thread here: the render loop is what advances
            // MediaCapture. The smoke timer polls PollWebcamSmoke() every tick.
            _smokeWebcamSource = _media.Resolve(_webcamUri);

            // Opening the camera proves the driver works, nothing more. To verify
            // that an image actually reaches the screen, put the camera on a layer
            // of the active scene (same path a real cue uses) and probe the
            // framebuffer afterwards.
            try
            {
                _smokeWebcamOldScenes = System.Text.Json.JsonSerializer.Serialize(
                    _project!.Current.Scenes, ProjectDocument.JsonOptions);
                _scenes!.EnsureScenes(1);
                var scene = _project.Current.Scenes[_scenes.ActiveSceneIndex];
                scene.Layers.Clear();
                scene.Layers.Add(new LayerData
                {
                    Name = "webcam-smoke",
                    MediaUri = _webcamUri,
                    Opacity = 1.0,
                    Visible = true,
                    Loop = "loop",
                    Speed = 1.0
                });
                // The renderer draws SceneModule.Layers, not the document. Editing
                // the document alone changes nothing on screen (a probe would then
                // read an empty composition and look "fine"). Reapply compiles the
                // scene before we claim the image is on the output.
                _scenes.Reapply();
                var staged = _scenes.Layers.Count;
                // The operator reported the camera picture looking stretched
                // off-center; Fit keeps the source aspect and crops the overflow.
                if (_render != null && _render.MediaMode == Vj_S0le_0.Render.MediaFillMode.Fill)
                {
                    _smokeMediaModeOld = _render.MediaMode;
                    _render.MediaMode = Vj_S0le_0.Render.MediaFillMode.Fit;
                    _logger?.Info("[SMOKE] webcam staged with MediaMode=Fit (aspect honoured)");
                }
                _smokeWebcamStageShow = true;
                _logger?.Info($"[SMOKE] webcam staged on layer 0 of scene '{scene.Name}' (compiled layers={staged})");
                if (staged == 0)
                    _logger?.Warn("[SMOKE] webcam staging compiled to zero layers: the image cannot reach the output");
            }
            catch (Exception ex)
            {
                _logger?.Warn($"[SMOKE] webcam staging failed: {ex.Message}");
            }

            _smokeWebcamDeadline = DateTimeOffset.UtcNow.AddSeconds(10);
            PollWebcamSmoke();
        }
        catch (Exception ex)
        {
            _smokeWebcamStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] webcam smoke failed", ex);
        }
    }

    /// <summary>
    /// Reports what the Kinect actually delivers: connection, skeleton frames
    /// received and joints tracked. "Connected" alone proves nothing — a sensor
    /// with no one in front of it still connects, and that is exactly the state
    /// that fools an operator.
    /// </summary>
    private void RunKinectSmoke()
    {
        _smokeKinectDone = true;
        var k = _kinect;
        if (k == null)
        {
            _smokeKinectStatus = "no-module";
            return;
        }
        try
        {
            var since = k.SecondsSinceSkeleton;
            _smokeKinectStatus = k.IsConnected
                ? $"ok:bridge=live:frames={k.SkeletonFrames}:joints={k.TrackedJoints}" +
                  $":since_s={(since < 0 ? "none" : since.ToString("F1"))}" +
                  (k.SkeletonFrames == 0 ? ":NO-BODY(ninguem em frente ao sensor)" : "")
                : $"unavailable:{(k.LastError ?? "unknown")}";
            _logger?.Info($"[SMOKE] kinect {_smokeKinectStatus}");
        }
        catch (Exception ex)
        {
            _smokeKinectStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] kinect failed", ex);
        }
    }

    private void RunTrackingSmoke()
    {
        _smokeTrackingDone = true;
        var t = _tracking;
        if (t == null)
        {
            _smokeTrackingStatus = "no-module";
            return;
        }
        try
        {
            var wasEnabled = t.Enabled;
            var oldSource = t.Settings.Source;
            var oldSmoothing = t.Settings.Smoothing;
            t.InjectSyntheticForSmoke();
            // allow smoothing to settle deterministically
            for (int i = 0; i < 4; i++) t.Update(1.0 / 30.0);
            var ok = t.Enabled
                && t.Presence > 0.5f
                && t.HandRightUp > 0.5f
                && t.HandLeftUp < 0.5f
                && t.CenterX > 0.3f && t.CenterX < 0.7f
                && t.Status == "synthetic";
            _smokeTrackingStatus = (ok ? "ok" : "fail")
                + $":presence={t.Presence:F2}:motion={t.Motion:F2}:cx={t.CenterX:F2}:cy={t.CenterY:F2}"
                + $":handL={t.HandLeftUp:F2}:handR={t.HandRightUp:F2}:status={t.Status}";

            // webcam_motion: frame-diff path without a camera — inject two
            // synthetic BGRA frames (static, then a bright block on the right)
            // and verify motion/presence/centroid respond.
            var wc = SmokeWebcamMotion(t);
            _smokeTrackingStatus += $":webcam={(wc ? "ok" : "fail")}";
            // kinect_depth: absolute proximity signals — inject frames and
            // verify presence holds even with a STATIC subject (the whole
            // point vs. the diff-based webcam path), no hardware needed.
            var kd = SmokeKinectDepth(t);
            _smokeTrackingStatus += $":kinectdepth={(kd ? "ok" : "fail")}";
            // restore neutral/off (no side effects)
            t.Settings.Enabled = wasEnabled;
            t.Settings.Source = oldSource;
            t.Settings.Smoothing = oldSmoothing;
            if (!wasEnabled)
            {
                t.Settings.Enabled = false;
                t.Update(0);
            }
            _logger?.Info($"[SMOKE] tracking {_smokeTrackingStatus}");
        }
        catch (Exception ex)
        {
            _smokeTrackingStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] tracking failed", ex);
        }
    }

    /// <summary>
    /// Smoke do caminho webcam_motion sem câmera: injeta dois frames BGRA
    /// (campo escuro → campo escuro + bloco claro à direita) e confere se
    /// presença/movimento/centroide respondem. Determinístico: smoothing=0.
    /// </summary>
    private bool SmokeWebcamMotion(Vj_S0le_0.Tracking.TrackingModule t)
    {
        const int w = 160, h = 120;
        var frameA = new byte[w * h * 4];
        var frameB = new byte[w * h * 4];
        for (int i = 0; i < w * h; i++)
        {
            frameA[i * 4 + 0] = 30; frameA[i * 4 + 1] = 30; frameA[i * 4 + 2] = 30; frameA[i * 4 + 3] = 255;
            frameB[i * 4 + 0] = 30; frameB[i * 4 + 1] = 30; frameB[i * 4 + 2] = 30; frameB[i * 4 + 3] = 255;
        }
        // bloco claro na metade direita (quadrante superior direito inclusos)
        for (int y = 0; y < h / 2; y++)
            for (int x = w / 2; x < w; x++)
            {
                int i = (y * w + x) * 4;
                frameB[i + 0] = 220; frameB[i + 1] = 220; frameB[i + 2] = 220;
            }
        // Variante com bloco mais claro: alternar B/C gera diff no MESMO
        // lugar a cada tick (o fundo não aprende pixels mudados) — assim o
        // barramento recebe vários updates e os envelopes convergem.
        var frameC = (byte[])frameB.Clone();
        for (int y = 0; y < h / 2; y++)
            for (int x = w / 2; x < w; x++)
            {
                int i = (y * w + x) * 4;
                frameC[i + 0] = 250; frameC[i + 1] = 250; frameC[i + 2] = 250;
            }

        var oldSource = t.Settings.Source;
        var oldSmoothing = t.Settings.Smoothing;
        try
        {
            t.Settings.Source = "webcam_motion";
            t.Settings.Smoothing = 0.0;
            t.RetargetCamera(null);

            t.InjectFrameForSmoke(frameA, w, h);
            for (int i = 0; i < 3; i++) t.Update(1.0 / 30.0); // establish prev frame
            // Alterna B/C (bloco 220↔250): cada tick de 15Hz consome um frame
            // e gera diff no mesmo lugar — o barramento (Fase 21) precisa de
            // vários updates para os envelopes de ataque convergirem.
            for (int i = 0; i < 10; i++)
            {
                t.InjectFrameForSmoke(i % 2 == 0 ? frameB : frameC, w, h);
                t.Update(1.0 / 30.0);
                t.Update(1.0 / 30.0);
            }

            var ok = t.Motion > 0.05f
                && t.Presence > 0.05f
                && t.CenterX > 0.55f   // bloco à direita puxa o centroide
                && t.HandRightUp > 0.01f // quadrante superior direito aceso
                && t.BlobCount >= 1;    // núcleo de blobs detecta o bloco
            // Fase 21 — barramento: energia sobe e as zonas direitas (1,2)
            // da grade 3×2 acendem com o bloco injetado.
            var bus = t.Bus;
            var busOk = bus.EnergyE.Value > 0.2f
                && (bus.ZoneE[1].Value + bus.ZoneE[2].Value) > 0.2f
                && bus.AmbientE.Value > 0f;
            ok = ok && busOk;
            _logger?.Info($"[SMOKE] tracking webcam p={t.Presence:F2} m={t.Motion:F2} cx={t.CenterX:F2} hR={t.HandRightUp:F2} b={t.BlobCount} sig e={bus.EnergyE.Value:F2} z=[{string.Join(',', bus.ZoneE.Select(z => z.Value.ToString("F2")))}] status={t.Status}");
            return ok;
        }
        catch (Exception ex)
        {
            _logger?.Error("[SMOKE] tracking webcam failed", ex);
            return false;
        }
        finally
        {
            t.Settings.Source = oldSource;
            t.Settings.Smoothing = oldSmoothing;
        }
    }

    /// <summary>
    /// Smoke do caminho kinect_depth sem hardware: injeta frames BGRA
    /// (rawdepth-like: campo escuro + bloco claro à direita) e confere os
    /// sinais absolutos — presença se mantém com o sujeito PARADO (sem diff),
    /// centroide puxa para o bloco e status = kinect_depth:tracking.
    /// </summary>
    private bool SmokeKinectDepth(Vj_S0le_0.Tracking.TrackingModule t)
    {
        const int w = 160, h = 120;
        var frameA = new byte[w * h * 4];
        var frameB = new byte[w * h * 4];
        for (int i = 0; i < w * h; i++)
        {
            frameA[i * 4 + 0] = 20; frameA[i * 4 + 1] = 20; frameA[i * 4 + 2] = 20; frameA[i * 4 + 3] = 255;
            frameB[i * 4 + 0] = 20; frameB[i * 4 + 1] = 20; frameB[i * 4 + 2] = 20; frameB[i * 4 + 3] = 255;
        }
        for (int y = 0; y < h / 2; y++)
            for (int x = w / 2; x < w; x++)
            {
                int i = (y * w + x) * 4;
                frameB[i + 0] = 240; frameB[i + 1] = 240; frameB[i + 2] = 240;
            }

        var oldSource = t.Settings.Source;
        var oldSmoothing = t.Settings.Smoothing;
        try
        {
            t.Settings.Source = "kinect_depth";
            t.Settings.Smoothing = 0.0;
            t.RetargetCamera(null);

            t.InjectFrameForSmoke(frameA, w, h);
            for (int i = 0; i < 3; i++) { t.InjectFrameForSmoke(frameA, w, h); t.Update(0.1); }
            // sujeito PARADO por vários frames: presença absoluta deve
            // persistir (no webcam_motion o diff tenderia a zero conforme o
            // fundo aprende). Re-injeta a cada tick — o core só processa
            // quando há frame novo.
            for (int i = 0; i < 10; i++) { t.InjectFrameForSmoke(frameB, w, h); t.Update(0.1); }

            var ok = t.Presence > 0.05f
                && t.CenterX > 0.55f
                && t.HandRightUp > 0.01f
                && t.Status == "kinect_depth:tracking";
            _logger?.Info($"[SMOKE] tracking kinect_depth p={t.Presence:F2} m={t.Motion:F2} cx={t.CenterX:F2} hR={t.HandRightUp:F2} status={t.Status}");
            return ok;
        }
        catch (Exception ex)
        {
            _logger?.Error("[SMOKE] tracking kinect_depth failed", ex);
            return false;
        }
        finally
        {
            t.Settings.Source = oldSource;
            t.Settings.Smoothing = oldSmoothing;
        }
    }

    private void PollWebcamSmoke()
    {
        var src = _smokeWebcamSource;
        if (src == null) return;
        try
        {
            // Nothing else consumes the camera during a smoke run, so drain frames
            // here: this is exactly the render-loop path (capture -> consume). The
            // gate is about how long the operator waits, not that frames exist.
            if (src.State == Vj_S0le_0.Media.MediaSourceState.Ready && src.HasNewFrame)
                src.ConsumeFrame();

            if (src.State == Vj_S0le_0.Media.MediaSourceState.Ready && src.Width > 0 && src.Height > 0 && src.HasFrame)
            {
                var (p50, p95, samples) = src is Vj_S0le_0.Media.WebcamMediaSource cam
                    ? cam.GetConsumeLatencyStats()
                    : (0d, 0d, 0);
                _smokeWebcamSamples = samples;
                _smokeWebcamP50 = p50;
                _smokeWebcamP95 = p95;
                if (samples < 20 && DateTimeOffset.UtcNow < _smokeWebcamDeadline)
                    return;

                _smokeWebcamStatus = samples == 0
                    ? $"ok:{src.Width}x{src.Height}:lat=na"
                    : $"ok:{src.Width}x{src.Height}:p50_ms={p50:F1}:p95_ms={p95:F1}:n={samples}"
                         + $":gate={(p95 < 100 ? "pass" : "fail")}";
                // Physical disconnect/reconnect evidence: the operator can unplug
                // the camera mid-run; these counters say whether we survived it.
                if (src is Vj_S0le_0.Media.WebcamMediaSource camStats)
                    _smokeWebcamStatus += $":faults={camStats.FaultCount}:recoveries={camStats.RecoveryCount}" +
                                          $":downtime_s={camStats.DowntimeSeconds:F1}";
                _logger?.Info($"[SMOKE] webcam {_smokeWebcamStatus}");
                // Ask the renderer for a center pixel of the composition; the
                // answer arrives on a later tick (see the framed probe below).
                _render?.RequestFrameProbe();
                _smokeWebcamSource = null;
                return;
            }
            if (src.State == Vj_S0le_0.Media.MediaSourceState.Faulted || src.State == Vj_S0le_0.Media.MediaSourceState.Missing)
            {
                _smokeWebcamStatus = $"unavailable:{src.State}:{src.LastError}";
                _logger?.Warn($"[SMOKE] webcam unavailable {src.State} {src.LastError}");
                _smokeWebcamSource = null;
                return;
            }
            if (DateTimeOffset.UtcNow >= _smokeWebcamDeadline)
            {
                // Distinguish "nothing ever arrived" from "the ok: result was
                // already recorded and this stale timer kept ticking": a timeout
                // must never overwrite a measured success.
                if (_smokeWebcamStatus != null && _smokeWebcamStatus.StartsWith("ok:", StringComparison.Ordinal))
                {
                    _smokeWebcamSource = null;
                    return;
                }
                _smokeWebcamStatus = $"timeout:{src.State}";
                _logger?.Warn($"[SMOKE] webcam timeout state={src.State} err={src.LastError}");
                _smokeWebcamSource = null;
            }
        }
        catch (Exception ex)
        {
            _smokeWebcamStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] webcam smoke failed", ex);
            _smokeWebcamSource = null;
        }
    }

    private void RunMediaSmoke()
    {
        _smokeMediaDone = true;
        if (_media == null)
        {
            _smokeMediaStatus = "no-media-module";
            _logger?.Error("[SMOKE] media: module missing");
            return;
        }
        try
        {
            var baseDir = Path.Combine(AppContext.BaseDirectory, "media");
            Directory.CreateDirectory(baseDir);

            var missing = _media.Resolve(Path.Combine(baseDir, "missing.png"));
            _smokeMediaMissingOk = missing.State == Vj_S0le_0.Media.MediaSourceState.Missing;

            var pngPath = Path.Combine(baseDir, "smoke-test.png");
            CreateSmokePng(pngPath, 64, 64);
            var png = _media.Resolve(pngPath);
            _smokeMediaPngOk = png.State == Vj_S0le_0.Media.MediaSourceState.Ready && png.PixelsBgra != null;

            var jpgPath = Path.Combine(baseDir, "smoke-test.jpg");
            CreateSmokeJpeg(jpgPath, 64, 64);
            var jpg = _media.Resolve(jpgPath);
            _smokeMediaJpgOk = jpg.State == Vj_S0le_0.Media.MediaSourceState.Ready && jpg.PixelsBgra != null;

            // 4K gate: generated here so it never depends on a sample being
            // present on the machine. Catches texture-size limits and the
            // 3840*2160*4 = 31 MB copy path, which 64x64 assets cannot.
            var uhdPath = Path.Combine(baseDir, "smoke-uhd.png");
            try
            {
                CreateSmokePng(uhdPath, 3840, 2160);
                var uhd = _media.Resolve(uhdPath);
                _smokeMediaUhdOk = uhd.State == Vj_S0le_0.Media.MediaSourceState.Ready &&
                                   uhd.PixelsBgra != null && uhd.Width == 3840 && uhd.Height == 2160;
                if (!_smokeMediaUhdOk)
                    _logger?.Warn($"[SMOKE] uhd: state={uhd.State} {uhd.Width}x{uhd.Height} err={uhd.LastError}");
            }
            catch (Exception ex)
            {
                _smokeMediaUhdOk = false;
                _logger?.Warn($"[SMOKE] uhd probe failed: {ex.Message}");
            }

            // Video and WebM need the render loop to pump frames, so check them
            // from the smoke timer instead of blocking the UI thread here.
            var mp4 = _mediaFile ?? FindSmokeVideo();
            _smokeMediaMp4 = mp4 == null ? "no-sample" : "pending";
            _smokeMediaVideo = mp4 == null ? null : _media.Resolve(mp4);

            var webmPath = Path.Combine(baseDir, "sample.webm");
            _smokeMediaWebm = "n/a";
            _smokeMediaWebmSource = null;
            if (File.Exists(webmPath))
            {
                _smokeMediaWebm = "pending";
                _smokeMediaWebmSource = _media.Resolve(webmPath);
            }

            _smokeMediaDeadline = DateTimeOffset.UtcNow.AddSeconds(12);
            PollMediaSmoke();
        }
        catch (Exception ex)
        {
            _smokeMediaStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] media smoke failed", ex);
        }
    }

    private void PollMediaSmoke()
    {
        if (_smokeMediaVideo == null && _smokeMediaWebmSource == null) return;
        try
        {
            if (_smokeMediaVideo != null && _smokeMediaMp4 == "pending")
            {
                _smokeMediaMp4 = EvaluateVideoSource(_smokeMediaVideo);
                if (_smokeMediaMp4 != "pending") _smokeMediaVideo = null;
            }
            if (_smokeMediaWebmSource != null && _smokeMediaWebm == "pending")
            {
                _smokeMediaWebm = EvaluateVideoSource(_smokeMediaWebmSource);
                if (_smokeMediaWebm != "pending") _smokeMediaWebmSource = null;
            }

            if (_smokeMediaMp4 == "pending" || _smokeMediaWebm == "pending")
            {
                if (DateTimeOffset.UtcNow < _smokeMediaDeadline) return;
                if (_smokeMediaMp4 == "pending") _smokeMediaMp4 = "timeout";
                if (_smokeMediaWebm == "pending") _smokeMediaWebm = "timeout";
            }

            var ok = _smokeMediaMissingOk && _smokeMediaPngOk && _smokeMediaJpgOk && _smokeMediaUhdOk &&
                     (_smokeMediaMp4 == "ok" || _smokeMediaMp4 == "no-sample");
            var detail = $"png={_smokeMediaPngOk} jpg={_smokeMediaJpgOk} uhd={_smokeMediaUhdOk} " +
                         $"mp4={_smokeMediaMp4} webm={_smokeMediaWebm} missing={_smokeMediaMissingOk}";
            _smokeMediaStatus = ok ? $"ok {detail}" : $"fail {detail}";
            _logger?.Info($"[SMOKE] media {_smokeMediaStatus}");
        }
        catch (Exception ex)
        {
            _smokeMediaStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] media smoke failed", ex);
            _smokeMediaVideo = null;
            _smokeMediaWebmSource = null;
        }
    }

    private static string EvaluateVideoSource(Vj_S0le_0.Media.IMediaSource src)
    {
        if (src.State == Vj_S0le_0.Media.MediaSourceState.Ready && src.HasFrame) return "ok";
        if (src.State == Vj_S0le_0.Media.MediaSourceState.Faulted || src.State == Vj_S0le_0.Media.MediaSourceState.Missing)
            return src.State.ToString();
        return "pending";
    }

    /// <summary>
    /// Solid red (scene 0) and blue (scene 1) assets: the crossfade probe can
    /// validate the mix by reading the center pixel mid-transition.
    /// </summary>
    private static void EnsureSmokeSceneAssets(out string png, out string jpg)
    {
        var baseDir = Path.Combine(AppContext.BaseDirectory, "media");
        Directory.CreateDirectory(baseDir);
        png = Path.Combine(baseDir, "scene-a.png");
        jpg = Path.Combine(baseDir, "scene-b.jpg");
        CreateSolidPng(png, 320, 180, 0, 0, 255);
        CreateSolidJpeg(jpg, 320, 180, 255, 0, 0);
    }

    private static void CreateSmokePng(string path, int w, int h) => CreateSmokeImage(path, w, h, new System.Windows.Media.Imaging.PngBitmapEncoder());

    private static void CreateSmokeJpeg(string path, int w, int h) => CreateSmokeImage(path, w, h, new System.Windows.Media.Imaging.JpegBitmapEncoder { QualityLevel = 90 });

    private static void CreateSolidPng(string path, int w, int h, byte b, byte g, byte r) =>
        CreateSolidImage(path, w, h, b, g, r, new System.Windows.Media.Imaging.PngBitmapEncoder());

    private static void CreateSolidJpeg(string path, int w, int h, byte b, byte g, byte r) =>
        CreateSolidImage(path, w, h, b, g, r, new System.Windows.Media.Imaging.JpegBitmapEncoder { QualityLevel = 90 });

    private static void CreateSolidImage(string path, int w, int h, byte b, byte g, byte r, System.Windows.Media.Imaging.BitmapEncoder enc)
    {
        var pixels = new byte[w * h * 4];
        for (var i = 0; i < pixels.Length; i += 4)
        {
            pixels[i + 0] = b;
            pixels[i + 1] = g;
            pixels[i + 2] = r;
            pixels[i + 3] = 255;
        }
        var bmp = System.Windows.Media.Imaging.BitmapSource.Create(w, h, 96, 96,
            System.Windows.Media.PixelFormats.Bgra32, null, pixels, w * 4);
        enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
        using var fs = File.Create(path);
        enc.Save(fs);
    }

    private static void CreateSmokeImage(string path, int w, int h, System.Windows.Media.Imaging.BitmapEncoder enc)
    {
        var pixels = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            var i = (y * w + x) * 4;
            pixels[i + 0] = (byte)(x * 4);     // B
            pixels[i + 1] = (byte)(y * 4);     // G
            pixels[i + 2] = 80;                // R
            pixels[i + 3] = 255;               // A
        }
        var bmp = System.Windows.Media.Imaging.BitmapSource.Create(w, h, 96, 96,
            System.Windows.Media.PixelFormats.Bgra32, null, pixels, w * 4);
        enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
        using var fs = File.Create(path);
        enc.Save(fs);
    }

    private async void RunAutosaveSmoke()
    {
        _smokeAutosaveDone = true;
        if (_project == null)
        {
            _smokeAutosaveStatus = "no-project-module";
            _logger?.Error("[SMOKE] autosave: project module missing");
            return;
        }

        try
        {
            var marker = $"autosave_{DateTimeOffset.UtcNow:yyyyMMddHHmmssfff}";
            _project.Current.Metadata["autosave_marker"] = marker;
            _project.MarkDirty("smoke-autosave");
            var deadline = DateTimeOffset.UtcNow.AddSeconds(45);
            while (DateTimeOffset.UtcNow < deadline)
            {
                await Task.Delay(250).ConfigureAwait(false);
                _project.Update(0);
                var onDisk = File.ReadAllText(_project.ProjectPath);
                if (onDisk.Contains(marker, StringComparison.Ordinal))
                {
                    _smokeAutosaveStatus = "ok";
                    _logger?.Info($"[SMOKE] autosave ok marker={marker}");
                    return;
                }
            }
            _smokeAutosaveStatus = "timeout";
            _logger?.Error($"[SMOKE] autosave timeout marker={marker}");
        }
        catch (Exception ex)
        {
            _smokeAutosaveStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] autosave failed", ex);
        }
    }

    private void SampleResourceUsage()
    {
        try
        {
            using var proc = System.Diagnostics.Process.GetCurrentProcess();
            proc.Refresh();
            var handles = proc.HandleCount;
            var threads = proc.Threads.Count;
            _resourceSamples++;
            if (_handleFirst < 0) _handleFirst = handles;
            if (_threadFirst < 0) _threadFirst = threads;
            _handleLast = handles;
            _threadLast = threads;
            if (handles < _handleMin) _handleMin = handles;
            if (handles > _handleMax) _handleMax = handles;
            if (threads < _threadMin) _threadMin = threads;
            if (threads > _threadMax) _threadMax = threads;
        }
        catch
        {
            // resource sampling is diagnostic only; never fail the render loop
        }
    }

    private void LogSmokeSummary()
    {
        if (_smokeSummaryLogged) return;
        _smokeSummaryLogged = true;
        var elapsed = (DateTimeOffset.Now - _startedAt).TotalSeconds;
        var avg = _fpsSamples > 0 ? _fpsSum / _fpsSamples : 0;
        var min = _fpsSamples > 0 ? _fpsMin : 0;
        var max = _fpsSamples > 0 ? _fpsMax : 0;
        var renderMsAvg = _renderMsCount > 0 ? _renderMsSum / _renderMsCount : 0;
        var renderMsMax = _renderMsCount > 0 ? _renderMsMax : 0;
        if (_smokeLatency && _render != null)
        {
            var (p50, p95, samples) = _render.GetLatencyStats();
            _smokeLatencyStatus = samples > 0 ? $"p50_ms={p50:F2}:p95_ms={p95:F2}:samples={samples}" : "no-samples";
            _logger?.Info($"[SMOKE] gpu pipeline latency {_smokeLatencyStatus} (submit->glFinish, excludes present/scanout)");
        }
        _logger?.Info($"[SMOKE] resources samples={_resourceSamples} handles first={_handleFirst} last={_handleLast} min={_handleMin} max={_handleMax} delta={_handleLast - _handleFirst} threads first={_threadFirst} last={_threadLast} min={_threadMin} max={_threadMax}");
        _logger?.Info($"[SMOKE-SUMMARY] elapsed_s={elapsed:F1} frames={_frameCount} fps_avg={avg:F2} fps_min={min:F2} fps_max={max:F2} render_ms_avg={renderMsAvg:F2} render_ms_max={renderMsMax:F2} samples={_fpsSamples} handles={_handleLast}:{_handleFirst}:{_handleLast - _handleFirst} threads={_threadLast}:{_threadFirst} render_health={_render?.Health} project_health={_project?.Health} project_roundtrip={_smokeProjectStatus ?? "na"} record={_smokeRecordStatus ?? "na"} autosave={_smokeAutosaveStatus ?? "na"} media={_smokeMediaStatus ?? "na"} webcam={_smokeWebcamStatus ?? "na"} video={_smokeVideoStatus ?? "na"} output={_smokeOutputStatus ?? "na"} latency={_smokeLatencyStatus ?? "na"} scenes={_smokeScenesStatus ?? "na"} mapping={_smokeMappingStatus ?? "na"} midi={_smokeMidiStatus ?? "na"} audio={_smokeAudioStatus ?? "na"} shader={_smokeShaderStatus ?? "na"} generative={_smokeGenerativeStatus ?? "na"} cinema={_smokeCinemaStatus ?? "na"} videoart={_smokeVideoArtStatus ?? "na"} wall={_smokeWallStatus ?? "na"} piano={_smokePianoStatus ?? "na"} tracking={_smokeTrackingStatus ?? "na"} gl={_render?.GlVersion}");
    }

    private void TryLoadDefaultMedia()
    {
        if (_media == null) return;
        try
        {
            var mediaDir = Path.Combine(AppContext.BaseDirectory, "media");
            Directory.CreateDirectory(mediaDir);
            var sample = _mediaFile ?? Path.Combine(mediaDir, "sample.png");
            if (_mediaFile == null && !File.Exists(sample)) CreateSmokePng(sample, 320, 180);
            _media.SetPrimary(sample);
            _logger?.Info($"[Media] Default sample loaded: {sample}");
        }
        catch (Exception ex)
        {
            _logger?.Warn($"[Media] Default sample failed: {ex.Message}");
        }
    }

    private void GlControl_OpenGLInitialized(object sender, OpenGLRoutedEventArgs args)
    {
        TryInitialize();
    }

    private void TryInitialize()
    {
        if (_initialized || _modules == null || _render == null) return;
        try
        {
            _modules.InitializeAll();
            CaptureSmokeProjectSnapshot();
            if (_uvRemapArg && _advancedOutput != null)
            {
                _advancedOutput.AddScreen("UV Remap", "", 1920, 1080);
                _advancedOutput.AddSlice("UV Remap Full");
                _advancedOutput.SetEnabled(true);
                _advancedOutput.SetUseUvRemap(true);
            }
            _initialized = true;
            if (_output != null)
            {
                if (_screenIndex >= 0)
                {
                    // Coerente para VJ: UI de operacao fica na tela principal;
                    // a saida fullscreen limpa vai para a tela escolhida (--screen).
                    // Assim a operacao nunca some atras do projetor.
                    var screens = Forms.Screen.AllScreens;
                    var target = (_screenIndex < screens.Length) ? _screenIndex : 0;
                    var primaryIdx = Array.FindIndex(screens, s => s.Primary);
                    if (primaryIdx < 0) primaryIdx = 0;
                    if (target != primaryIdx)
                    {
                        _programOutRequested = true;
                        _outScreenArg = target;
                        _logger?.Info($"[Output] --screen {target} => program-out on display, UI stays on primary");
                    }
                    else
                    {
                        _output.Apply(target, fullscreen: true);
                    }
                }
                else if (_fullscreenRequested) _output.Apply(0, fullscreen: true);
            }
            ApplyWallConfig();
            ApplyProgramOutConfig();
            ApplyOutputTransform();
            GlText.Text = $"OpenGL: {_render.GlVersion}{(_render.GlVersionOk ? "" : " (!<4.5)")} | {_render.GlRenderer}";
            StatusText.Text = "Status: rodando";
            _logger?.Info("Initialization complete");
            SyncAudioUi();
            TryLoadDefaultMedia();
            StartRenderLoop();
            _uiTimer.Tick += (_, _) => RefreshConsoleUi();
            _uiTimer.Start();
            UpdateRecordUi();
        }
        catch (Exception ex)
        {
            _logger?.Error("Initialization failed", ex);
            StatusText.Text = "Status: falha na inicializacao";
        }
    }

    private void StartRenderLoop()
    {
        if (_renderLoopActive) return;
        CompositionTarget.Rendering += OnCompositionTargetRendering;
        _renderLoopActive = true;
        _logger?.Info("Render loop: CompositionTarget.Rendering + OpenGLControl.DoRender (Manual)");
    }

    private void StopRenderLoop()
    {
        if (!_renderLoopActive) return;
        CompositionTarget.Rendering -= OnCompositionTargetRendering;
        _renderLoopActive = false;
    }

    private void OnCompositionTargetRendering(object? sender, EventArgs e)
    {
        if (!_initialized || _modules == null) return;
        // Drives SharpGL manual render; this will raise OpenGLDraw.
        GlControl.DoRender();
    }

    // ---- // AUDIO strip: LOW/MID/HIGH/RMS meters from AudioModule bands ----

    private int _meterTick;

    /// <summary>
    /// Kinect v1 SDK is single-owner: whenever a resolved scene layer uses a
    /// kinect:* visual stream, the skeleton bridge must stay suspended — and
    /// vice-versa. Runs every ~15 frames so project loads, scene switches and
    /// crossfades all converge without hooking every Reapply call site.
    /// </summary>
    private int _kinectSyncTick;

    private void SyncKinectVisualState()
    {
        if (_kinect == null || _scenes == null || (_kinectSyncTick++ & 15) != 0) return;
        var hasVisual = false;
        foreach (var layer in _scenes.Layers)
            if (layer.Data?.MediaUri?.StartsWith("kinect:", StringComparison.OrdinalIgnoreCase) == true)
            { hasVisual = true; break; }
        if (!hasVisual)
            foreach (var layer in _scenes.OutgoingLayers)
                if (layer.Data?.MediaUri?.StartsWith("kinect:", StringComparison.OrdinalIgnoreCase) == true)
                { hasVisual = true; break; }
        if (hasVisual) _kinect.SuspendForVisual(); else _kinect.ResumeAfterVisual();
    }

    private void UpdateAudioMeters()
    {
        if ((_meterTick++ & 3) != 0) return; // ~15-20 Hz is plenty for meters
        var a = _audio;
        if (MeterLowFill == null) return;
        // Band energies are unbounded FFT sums; gain+clamp gives a usable 0..1.
        SetMeter(MeterLowFill, a?.LowBand ?? 0f);
        SetMeter(MeterMidFill, a?.MidBand ?? 0f);
        SetMeter(MeterHighFill, a?.HighBand ?? 0f);
        SetMeter(MeterRmsFill, a?.Rms ?? 0f);
    }

    private static void SetMeter(System.Windows.Controls.Border fill, float v)
    {
        var level = Math.Clamp(v * 5f, 0f, 1f);
        fill.Height = level * 28.0;
    }

    // --ltc-demo: injecta LTC sintetico (LtcEncoder) no funil de PCM do
    // AudioModule — valida decoder+cinema sem hardware de timecode.
    private float[]? _ltcDemoPcm;
    private int _ltcDemoPos;

    private void FeedLtcDemo(double dt)
    {
        if (!_ltcDemo || _audio == null) return;
        if (_ltcDemoPcm == null)
        {
            // PCM sintetico = mesmo caminho do smoke: Active via _smokeActive,
            // sem captura waveIn — senao ruido do mic corrompe o sinal LTC.
            _audio.EnableForSmoke();
            var rate = _audio.SampleRate;
            _ltcDemoPcm = Vj_S0le_0.Audio.LtcEncoder.Render(rate, 30, 0, 0, 0, 0, 30 * 30);
            _logger?.Info($"[LTC] demo feed started rate={rate} frames={_ltcDemoPcm.Length}");
        }
        var need = Math.Max(64, (int)(_audio.SampleRate * dt) + 32);
        if (_ltcDemoPos + need > _ltcDemoPcm.Length) _ltcDemoPos = 0;
        var chunk = new float[need];
        Array.Copy(_ltcDemoPcm, _ltcDemoPos, chunk, 0, need);
        _ltcDemoPos += need;
        _audio.InjectExternalPcm(chunk, _audio.SampleRate);
    }

    // Player local (mp3/wav): decode completo via AudioFileDecoder e feed
    // chunked pelo funil do AudioModule — shaders reagem como se fosse mic.
    private readonly LocalAudioPlayer _player = new();
    private bool _playerArgBooted;

    // Audio das trilhas de video locais (camadas com audio_enabled): decode
    // PCM uma vez por arquivo e mix por frame seguindo o PositionSeconds do
    // transporte — seek/loop/in-out/ping-pong ficam em sync de graca.
    private Media.VideoAudioBus? _videoAudioBus;
    private Media.VideoAudioBus VideoAudioBus => _videoAudioBus ??= new Media.VideoAudioBus(_logger);

    private void FeedVideoAudio(double dt)
    {
        if (_audio == null || _scenes == null) return;
        List<Media.VideoAudioBus.FeedItem>? items = null;
        foreach (var sl in _scenes.Layers.Concat(_scenes.OutgoingLayers))
        {
            if (sl.Data?.AudioEnabled != true || sl.Data.MediaUri.Length == 0) continue;
            if (sl.Source is not Media.IVideoTransport tv) continue;
            var uri = sl.Data.MediaUri;
            VideoAudioBus.Ensure(uri);
            (items ??= new List<Media.VideoAudioBus.FeedItem>()).Add(new Media.VideoAudioBus.FeedItem
            {
                Key = sl.Data.Id,
                MediaUri = uri,
                Transport = tv
            });
        }
        if (items == null) return;
        VideoAudioBus.Feed(dt, _audio, _audioOut, items);
    }

    private void FeedLocalAudio(double dt)
    {
        if (_audio == null) return;
        if (!_playerArgBooted)
        {
            _playerArgBooted = true;
            if (!string.IsNullOrEmpty(_pcmFileArg))
                _ = BootPcmFileAsync(_pcmFileArg);
        }
        // Saida monitorada: ApplyProjectToRuntime so' roda em open/new/reopen
        // de projeto — no boot o wiring acontece aqui, na primeira vez que ha'
        // PCM para tocar (cria o device lazy e aplica as settings salvas).
        if (_player.Output == null)
            ApplyAudioOutputSettings();
        _player.Feed(dt, _audio);
        FeedVideoAudio(dt);
        if (AudioTrackText != null)
            AudioTrackText.Text = _player.StatusText;
    }

    private async Task BootPcmFileAsync(string path)
    {
        var err = await _player.AddFileAsync(path);
        if (err == null) { _player.Play(); _logger?.Info($"[PCM] file feed '{path}'"); }
        else _logger?.Warn($"[PCM] cannot load '{path}': {err}");
    }

    private async void AudioFile_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Abrir audio local (analise reativa)",
            Filter = "Audio (*.mp3;*.wav;*.wma;*.m4a;*.aac;*.ogg)|*.mp3;*.wav;*.wma;*.m4a;*.aac;*.ogg|Todos (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = true
        };
        if (dlg.ShowDialog(this) != true) return;
        var lastErr = "";
        var added = 0;
        foreach (var f in dlg.FileNames)
        {
            // Decode is heavy (whole file -> PCM): keep it off the UI thread
            // and show progress — a full song used to freeze the app for
            // minutes (soak 2026-12-10).
            StatusText.Text = $"Status: decodificando {Path.GetFileName(f)}...";
            var err = await _player.AddFileAsync(f);
            if (err == null) added++;
            else { lastErr = $"{Path.GetFileName(f)}: {err}"; _logger?.Warn($"[PCM] {lastErr}"); }
        }
        if (added > 0)
        {
            _player.Play();
            StatusText.Text = $"Status: audio local '{_player.Current?.Name}'";
        }
        else if (lastErr.Length > 0)
            StatusText.Text = $"Status: audio invalido — {lastErr}";
    }

    private void AudioPlay_Click(object sender, RoutedEventArgs e)
    {
        if (_player.Current == null)
        {
            AudioFile_Click(sender, e);
            return;
        }
        _player.PlayPause();
        StatusText.Text = $"Status: {_player.StatusText}";
    }

    private void AudioCal_Click(object sender, RoutedEventArgs e)
    {
        _audio?.Calibrate();
        StatusText.Text = "Status: calibrando noise gate — 1.5s de silencio";
    }

    // ---- AUDIO OUTPUT (WASAPI monitor) -------------------------------------

    private Audio.AudioOutputDevice? _audioOut;
    private bool _audioOutDevicesLoaded;
    private string _audioOutDevicesBackend = "";

    /// <summary>Lazy: WASAPI so' sobe quando ha settings/midia para tocar.</summary>
    private Audio.AudioOutputDevice AudioOut
    {
        get
        {
            if (_audioOut == null)
            {
                _audioOut = new Audio.AudioOutputDevice(_logger);
                _player.Output = _audioOut;
            }
            return _audioOut;
        }
    }

    private void ApplyAudioOutputSettings()
    {
        var s = _project?.Current?.Audio;
        if (s == null) return;
        var o = AudioOut;
        o.SetBackend(s.OutputDriver ?? "wasapi");
        o.SetDevice(s.OutputDevice ?? "");
        o.Volume = (float)s.OutputVolume;
        o.EqLowDb = (float)s.EqLowDb;
        o.EqMidDb = (float)s.EqMidDb;
        o.EqHiDb = (float)s.EqHiDb;
    }

    private string CurrentAudioBackend =>
        Audio.AudioOutputDevice.IsValidBackend(_project?.Current?.Audio?.OutputDriver)
            ? _project!.Current.Audio.OutputDriver! : "wasapi";

    private void RefreshAudioOutDevices()
    {
        if (AudioOutCombo == null) return;
        var backend = CurrentAudioBackend;
        var selected = AudioOutCombo.SelectedItem is ComboBoxItem ci ? ci.Tag as string : "";
        AudioOutCombo.Items.Clear();
        var defLabel = backend switch
        {
            "asio" => "(primeiro driver ASIO)",
            "mme" => "(padrao do Windows)",
            _ => "(padrao do Windows)"
        };
        AudioOutCombo.Items.Add(new ComboBoxItem { Content = defLabel, Tag = "" });
        foreach (var ep in Audio.AudioOutputDevice.EnumerateDevices(backend))
        {
            var name = ep.Name.Length > 44 ? ep.Name[..44] + "…" : ep.Name;
            AudioOutCombo.Items.Add(new ComboBoxItem { Content = name, Tag = ep.Id, ToolTip = ep.Name });
        }
        foreach (ComboBoxItem item in AudioOutCombo.Items)
            if (string.Equals(item.Tag as string, selected, StringComparison.Ordinal))
            { item.IsSelected = true; break; }
        _audioOutDevicesBackend = backend;
        _audioOutDevicesLoaded = true;
    }

    private void AudioDriverCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingAudioUi || _project == null || AudioDriverCombo.SelectedItem is not ComboBoxItem item) return;
        var driver = item.Tag as string ?? "wasapi";
        var audio = _project.Current.Audio;
        if (string.Equals(audio.OutputDriver, driver, StringComparison.Ordinal)) return;
        audio.OutputDriver = driver;
        audio.OutputDevice = ""; // id do backend anterior nao vale no novo
        _project.MarkDirty("audio-out");
        AudioOut.SetBackend(driver);
        AudioOut.SetDevice("");
        AudioOut.EnsureStarted(); // abre ja' — feedback imediato se o driver falhar
        _audioOutDevicesLoaded = false;
        RefreshAudioOutDevices();
        if (AudioOutCombo != null)
            foreach (ComboBoxItem ci in AudioOutCombo.Items)
                if (string.Equals(ci.Tag as string, "", StringComparison.Ordinal)) { ci.IsSelected = true; break; }
        StatusText.Text = $"Status: driver de saida '{item.Content}' — dispositivo: padrao";
    }

    private void AudioOutRefresh_Click(object sender, RoutedEventArgs e)
    {
        _audioOutDevicesLoaded = false;
        RefreshAudioOutDevices();
    }

    private void AudioOutCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingAudioUi || _project == null || AudioOutCombo.SelectedItem is not ComboBoxItem item) return;
        var id = item.Tag as string ?? "";
        if (string.Equals(_project.Current.Audio.OutputDevice, id, StringComparison.Ordinal)) return;
        _project.Current.Audio.OutputDevice = id;
        _project.MarkDirty("audio-out");
        AudioOut.SetDevice(id);
        AudioOut.EnsureStarted(); // reabre no device novo na hora
        StatusText.Text = $"Status: saida '{(id.Length == 0 ? "padrao" : item.Content)}'";
    }

    private void AudioOutVol_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_syncingAudioUi || _project == null || AudioOutVolSlider == null) return;
        _project.Current.Audio.OutputVolume = AudioOutVolSlider.Value / 100.0;
        if (AudioOutVolText != null) AudioOutVolText.Text = $"{AudioOutVolSlider.Value:F0}%";
        _project.MarkDirty("audio-out");
        AudioOut.Volume = (float)(AudioOutVolSlider.Value / 100.0);
    }

    private void AudioEqLow_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        => AudioEqChanged("eq_low_db", AudioEqLowSlider, AudioEqLowText, v => AudioOut.EqLowDb = v);
    private void AudioEqMid_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        => AudioEqChanged("eq_mid_db", AudioEqMidSlider, AudioEqMidText, v => AudioOut.EqMidDb = v);
    private void AudioEqHi_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        => AudioEqChanged("eq_hi_db", AudioEqHiSlider, AudioEqHiText, v => AudioOut.EqHiDb = v);

    private void AudioEqChanged(string field, Slider slider, TextBlock? text, Action<float> apply)
    {
        if (_syncingAudioUi || _project == null || slider == null) return;
        var v = (float)slider.Value;
        var s = _project.Current.Audio;
        if (field == "eq_low_db") s.EqLowDb = v;
        else if (field == "eq_mid_db") s.EqMidDb = v;
        else s.EqHiDb = v;
        if (text != null) text.Text = $"{v:+0;-0;0}dB";
        _project.MarkDirty("audio-out");
        apply(v);
    }

    private bool _syncingAudioUi;

    private void AudioReact_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingAudioUi || _audio == null || AudioReactCombo.SelectedItem is not ComboBoxItem item) return;
        if (double.TryParse(item.Tag as string, NumberStyles.Float, CultureInfo.InvariantCulture, out var v))
            _audio.SetReactivity(v);
    }

    private void SyncAudioUi()
    {
        var s = _audio?.Settings;
        if (s == null) return;
        _syncingAudioUi = true;
        try
        {
            if (AudioPresetCombo != null)
                foreach (var item in AudioPresetCombo.Items.OfType<ComboBoxItem>())
                    item.IsSelected = string.Equals(item.Tag as string, s.Preset, StringComparison.OrdinalIgnoreCase)
                        || (s.Preset.Length == 0 && item.Tag as string == "");
            if (AudioReactCombo != null)
                foreach (var item in AudioReactCombo.Items.OfType<ComboBoxItem>())
                    if (double.TryParse(item.Tag as string, NumberStyles.Float, CultureInfo.InvariantCulture, out var v)
                        && Math.Abs(v - s.Reactivity) < 0.01)
                        item.IsSelected = true;
        }
        finally { _syncingAudioUi = false; }

        // Monitor OUT: devices + sliders do projeto.
        var ps = _project?.Current?.Audio;
        if (ps != null)
        {
            if (!_audioOutDevicesLoaded || _audioOutDevicesBackend != CurrentAudioBackend)
                RefreshAudioOutDevices();
            _syncingAudioUi = true;
            try
            {
                if (AudioDriverCombo != null)
                    foreach (ComboBoxItem item in AudioDriverCombo.Items)
                        if (string.Equals(item.Tag as string, ps.OutputDriver ?? "wasapi", StringComparison.Ordinal))
                        { item.IsSelected = true; break; }
                if (AudioOutCombo != null)
                    foreach (ComboBoxItem item in AudioOutCombo.Items)
                        if (string.Equals(item.Tag as string, ps.OutputDevice ?? "", StringComparison.Ordinal))
                        { item.IsSelected = true; break; }
                if (AudioOutVolSlider != null)
                {
                    AudioOutVolSlider.Value = Math.Clamp(ps.OutputVolume * 100.0, 0, 125);
                    if (AudioOutVolText != null) AudioOutVolText.Text = $"{AudioOutVolSlider.Value:F0}%";
                }
                SetEqSlider(AudioEqLowSlider, AudioEqLowText, ps.EqLowDb);
                SetEqSlider(AudioEqMidSlider, AudioEqMidText, ps.EqMidDb);
                SetEqSlider(AudioEqHiSlider, AudioEqHiText, ps.EqHiDb);
            }
            finally { _syncingAudioUi = false; }
            ApplyAudioOutputSettings();
        }
    }

    private static void SetEqSlider(Slider? slider, TextBlock? text, double db)
    {
        if (slider == null) return;
        slider.Value = Math.Clamp(db, -15.0, 15.0);
        if (text != null) text.Text = $"{slider.Value:+0;-0;0}dB";
    }

    private void AudioPreset_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingAudioUi || _audio == null || AudioPresetCombo.SelectedItem is not ComboBoxItem item) return;
        var name = item.Tag as string ?? item.Content?.ToString() ?? "";
        if (name.Length > 0) _audio.ApplyPreset(name);
    }

    // ---- TRACKING (Fase 14) -------------------------------------------------

    private bool _syncingTrackingUi;

    private void TrackingBtn_Click(object sender, RoutedEventArgs e)
    {
        var t = _tracking;
        if (t == null) return;
        t.Settings.Enabled = !t.Settings.Enabled;
        _project?.MarkDirty("tracking");
        StatusText.Text = $"Status: tracking {(t.Settings.Enabled ? "on" : "off")} ({t.Source})";
        RefreshTrackingPanel();
    }

    private void TrackingSource_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingTrackingUi || _tracking == null || TrackingSourceCombo.SelectedItem is not ComboBoxItem item) return;
        var src = item.Tag as string ?? "kinect_skeleton";
        if (string.Equals(_tracking.Settings.Source, src, StringComparison.OrdinalIgnoreCase)) return;
        _tracking.Settings.Source = src;
        _tracking.RetargetCamera(null);
        _project?.MarkDirty("tracking");
        RefreshTrackingPanel();
    }

    private void TrackingMidi_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingTrackingUi || _tracking == null || TrackingMidiCombo.SelectedItem is not ComboBoxItem item) return;
        if (int.TryParse(item.Tag as string, out var ch))
        {
            _tracking.Settings.MidiChannel = ch;
            _project?.MarkDirty("tracking");
        }
    }

    private void TrackingSmooth_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_syncingTrackingUi || _tracking == null || TrackingSmoothSlider == null) return;
        _tracking.Settings.Smoothing = TrackingSmoothSlider.Value;
        if (TrackingSmoothText != null)
            TrackingSmoothText.Text = TrackingSmoothSlider.Value.ToString("0.00", CultureInfo.InvariantCulture);
        _project?.MarkDirty("tracking");
    }

    private void SyncTrackingUi()
    {
        var s = _tracking?.Settings;
        if (s == null) return;
        _syncingTrackingUi = true;
        try
        {
            if (TrackingSourceCombo != null)
                foreach (var item in TrackingSourceCombo.Items.OfType<ComboBoxItem>())
                    item.IsSelected = string.Equals(item.Tag as string, s.Source, StringComparison.OrdinalIgnoreCase);
            if (TrackingMidiCombo != null)
                foreach (var item in TrackingMidiCombo.Items.OfType<ComboBoxItem>())
                    if (int.TryParse(item.Tag as string, out var ch) && ch == s.MidiChannel)
                        item.IsSelected = true;
            if (TrackingSmoothSlider != null)
            {
                TrackingSmoothSlider.Value = Math.Clamp(s.Smoothing, 0.0, 0.95);
                if (TrackingSmoothText != null)
                    TrackingSmoothText.Text = TrackingSmoothSlider.Value.ToString("0.00", CultureInfo.InvariantCulture);
            }
        }
        finally { _syncingTrackingUi = false; }
        RefreshTrackingPanel();
    }

    private void RefreshTrackingPanel()
    {
        var t = _tracking;
        if (t == null) return;
        var on = t.Settings.Enabled;
        if (TrackingBtn != null)
            TrackingBtn.Style = (Style)FindResource(on ? "SegBtnOn" : "SegBtn");
        if (TrackingBtnText != null) TrackingBtnText.Text = on ? "ON" : "OFF";
        if (TrackingInfoText != null)
            TrackingInfoText.Text = on ? $"{t.Source} · {t.Status}" : "off";
        if (TrackingStatusText != null)
        {
            if (!on)
            {
                TrackingStatusText.Text = "sinais neutros — uniforms u_tracking_* em 0";
            }
            else
            {
                var bus = t.Bus;
                TrackingStatusText.Text =
                    $"p={t.Presence:F2} m={t.Motion:F2} c=({t.CenterX:F2},{t.CenterY:F2}) hL={t.HandLeftUp:F2} hR={t.HandRightUp:F2} b={t.BlobCount}\n" +
                    $"sig e={bus.EnergyE.Value:F2} d={bus.DensityE.Value:F2} s={bus.SpeedE.Value:F2} coh={bus.CoherenceE.Value:F2} amb={bus.AmbientE.Value:F2} z=[{string.Join(' ', bus.ZoneE.Select(z => z.Value.ToString("F2")))}]";
            }
        }
    }

    // ---------- // SCHEDULE (Fase 15) ----------

    private static string SchedulerActionTarget(SchedulerItem item, int sceneCount)
    {
        var act = (item.Action ?? "scene").Trim().ToLowerInvariant();
        return act switch
        {
            "scene" => item.Scene >= 0 ? $"scene {item.Scene}" : "scene auto",
            "next" or "prev" => $"{act} ({sceneCount} cenas)",
            _ => act
        };
    }

    private static string SchedulerDaysText(int days)
    {
        if (days == 127) return "todos";
        var names = new[] { "seg", "ter", "qua", "qui", "sex", "sab", "dom" };
        var parts = new List<string>();
        for (var i = 0; i < 7; i++)
            if ((days & (1 << i)) != 0) parts.Add(names[i]);
        return parts.Count == 0 ? "?" : string.Join(',', parts);
    }

    private void SchedulerBtn_Click(object sender, RoutedEventArgs e)
    {
        var s = _project?.Current.Scheduler;
        if (s == null) return;
        s.Enabled = !s.Enabled;
        _project?.MarkDirty("scheduler");
        StatusText.Text = $"Status: scheduler {(s.Enabled ? "on" : "off")}";
        RefreshSchedulerPanel();
    }

    private void SchedulerAddBtn_Click(object sender, RoutedEventArgs e)
    {
        var s = _project?.Current.Scheduler;
        if (s == null) return;
        s.Items ??= new List<SchedulerItem>();
        s.Items.Add(new SchedulerItem { Time = "08:00", Days = 127, Action = "scene", Scene = -1, Label = "" });
        _schedulerSelectedIndex = s.Items.Count - 1;
        _project?.MarkDirty("scheduler");
        _schedulerRowsSignature = "";
        RefreshSchedulerPanel();
    }

    private void SchedulerRow_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: int idx })
        {
            _schedulerSelectedIndex = idx;
            _schedulerRowsSignature = "";
            RefreshSchedulerPanel();
        }
    }

    private void SchedulerDelete_Click(object sender, RoutedEventArgs e)
    {
        var s = _project?.Current.Scheduler;
        if (s == null || sender is not FrameworkElement { Tag: int idx } || idx < 0 || idx >= s.Items.Count) return;
        s.Items.RemoveAt(idx);
        if (_schedulerSelectedIndex >= s.Items.Count) _schedulerSelectedIndex = s.Items.Count - 1;
        if (_schedulerSelectedIndex < 0 && s.Items.Count > 0) _schedulerSelectedIndex = 0;
        _project?.MarkDirty("scheduler");
        _schedulerRowsSignature = "";
        RefreshSchedulerPanel();
    }

    private void SchedulerTime_Commit(object sender, RoutedEventArgs e)
    {
        var item = SelectedSchedulerItem();
        if (item == null || SchedulerTimeBox?.Text is not { } text) return;
        text = text.Trim();
        if (System.Text.RegularExpressions.Regex.IsMatch(text, @"^([01]\d|2[0-3]):[0-5]\d$"))
        {
            if (item.Time != text) { item.Time = text; _project?.MarkDirty("scheduler"); }
        }
        else StatusText.Text = "Status: scheduler time invalido (use HH:mm)";
    }

    private void SchedulerScene_Commit(object sender, RoutedEventArgs e)
    {
        var item = SelectedSchedulerItem();
        if (item == null || SchedulerSceneBox?.Text is not { } text) return;
        if (int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v))
        {
            if (item.Scene != v) { item.Scene = v; _project?.MarkDirty("scheduler"); }
        }
    }

    private void SchedulerLabel_Commit(object sender, RoutedEventArgs e)
    {
        var item = SelectedSchedulerItem();
        if (item == null || SchedulerLabelBox?.Text is not { } text) return;
        if (item.Label != text) { item.Label = text; _project?.MarkDirty("scheduler"); }
    }

    private void SchedulerEditor_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Enter)
            (sender as UIElement)?.MoveFocus(new System.Windows.Input.TraversalRequest(System.Windows.Input.FocusNavigationDirection.Next));
    }

    private void SchedulerAction_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingSchedulerUi) return;
        var item = SelectedSchedulerItem();
        if (item == null || SchedulerActionCombo?.SelectedItem is not ComboBoxItem ci) return;
        var act = ci.Tag as string ?? "scene";
        if (!string.Equals(item.Action, act, StringComparison.OrdinalIgnoreCase))
        {
            item.Action = act;
            _project?.MarkDirty("scheduler");
            _schedulerRowsSignature = "";
            RefreshSchedulerPanel();
        }
    }

    private void SchedulerDay_Click(object sender, RoutedEventArgs e)
    {
        var item = SelectedSchedulerItem();
        if (item == null || sender is not Button { Tag: int bit }) return;
        item.Days ^= bit;
        if (item.Days == 0) item.Days = bit; // nunca zera: 0 dias = nunca dispara
        _project?.MarkDirty("scheduler");
        _schedulerRowsSignature = "";
        RefreshSchedulerPanel();
    }

    private SchedulerItem? SelectedSchedulerItem()
    {
        var items = _project?.Current.Scheduler.Items;
        if (items == null || _schedulerSelectedIndex < 0 || _schedulerSelectedIndex >= items.Count) return null;
        return items[_schedulerSelectedIndex];
    }

    /// <summary>Popula os 7 toggles de dia (seg..dom) uma unica vez.</summary>
    private void EnsureSchedulerDaysBuilt()
    {
        if (_schedulerDaysBuilt || SchedulerDaysPanel == null) return;
        _schedulerDaysBuilt = true;
        var labels = new[] { "SE", "TE", "QA", "QU", "SX", "SA", "DO" };
        for (var i = 0; i < 7; i++)
        {
            var bit = 1 << i;
            var btn = new Button
            {
                Content = labels[i],
                Tag = bit,
                FontSize = 8,
                FontWeight = FontWeights.Bold,
                Padding = new Thickness(4, 1, 4, 1),
                Margin = new Thickness(0, 0, 3, 3),
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = $"Dia {labels[i]}: inclui/exclui este dia da semana no agendamento"
            };
            btn.Style = (Style)FindResource("SegBtn");
            btn.Click += SchedulerDay_Click;
            SchedulerDaysPanel.Children.Add(btn);
        }
    }

    private void SyncSchedulerEditor(SchedulerItem? item)
    {
        _syncingSchedulerUi = true;
        try
        {
            if (SchedulerEditorPanel != null)
                SchedulerEditorPanel.Visibility = item != null ? Visibility.Visible : Visibility.Collapsed;
            if (item == null) return;
            if (SchedulerTimeBox != null) SchedulerTimeBox.Text = item.Time ?? "";
            if (SchedulerSceneBox != null) SchedulerSceneBox.Text = item.Scene.ToString(CultureInfo.InvariantCulture);
            if (SchedulerLabelBox != null) SchedulerLabelBox.Text = item.Label ?? "";
            if (SchedulerActionCombo != null)
                foreach (var ci in SchedulerActionCombo.Items.OfType<ComboBoxItem>())
                    ci.IsSelected = string.Equals(ci.Tag as string, item.Action, StringComparison.OrdinalIgnoreCase);
            var act = (item.Action ?? "").Trim().ToLowerInvariant();
            if (SchedulerSceneBox != null) SchedulerSceneBox.IsEnabled = act == "scene";
            // Day toggles reflect the bitmask (bit i = seg..dom).
            if (SchedulerDaysPanel != null)
                foreach (var child in SchedulerDaysPanel.Children.OfType<Button>())
                    if (child.Tag is int bit)
                    {
                        var on = (item.Days & bit) != 0;
                        child.Style = (Style)FindResource(on ? "SegBtnOn" : "SegBtn");
                    }
        }
        finally { _syncingSchedulerUi = false; }
    }

    private void RefreshSchedulerPanel()
    {
        var s = _project?.Current.Scheduler;
        if (s == null || SchedulerItemsPanel == null) return;
        var items = s.Items ??= new List<SchedulerItem>();
        var sceneCount = _scenes?.SceneCount ?? 0;

        if (SchedulerBtn != null)
        {
            SchedulerBtn.Style = (Style)FindResource(s.Enabled ? "SegBtnOn" : "SegBtn");
            if (SchedulerBtnText != null) SchedulerBtnText.Text = s.Enabled ? "ON" : "OFF";
        }

        // Rebuild rows only when the item set actually changed — preserves
        // TextBox focus while the operator types in the editor.
        var sig = string.Join("|", items.Select(i => $"{i.Time};{i.Days};{i.Action};{i.Scene};{i.Label}"));
        if (sig != _schedulerRowsSignature)
        {
            _schedulerRowsSignature = sig;
            SchedulerItemsPanel.Children.Clear();
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                var idx = i;
                var dock = new DockPanel { Margin = new Thickness(0, 1, 0, 1) };
                var del = new Button
                {
                    Content = "×", FontSize = 9, Padding = new Thickness(4, 0, 4, 0),
                    Tag = idx, Cursor = System.Windows.Input.Cursors.Hand,
                    ToolTip = "Remove este agendamento"
                };
                del.Style = (Style)FindResource("PanelBtn");
                del.Click += SchedulerDelete_Click;
                DockPanel.SetDock(del, Dock.Right);
                dock.Children.Add(del);
                var txt = new TextBlock
                {
                    Text = $"{item.Time}  {SchedulerActionTarget(item, sceneCount)}  {SchedulerDaysText(item.Days)}  {item.Label}",
                    FontSize = 9,
                    Foreground = (Brush)FindResource("Muted"),
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                dock.Children.Add(txt);
                var row = new Border
                {
                    Child = dock,
                    Padding = new Thickness(4, 2, 4, 2),
                    CornerRadius = new CornerRadius(2),
                    Cursor = System.Windows.Input.Cursors.Hand,
                    Tag = idx
                };
                row.Background = (Brush)FindResource("Raised");
                row.MouseLeftButtonUp += (_, ev) => { if (ev.ClickCount == 1) SchedulerRow_Click(row, ev); };
                SchedulerItemsPanel.Children.Add(row);
            }
        }

        // Selection highlight + editor sync (cheap; runs every tick).
        EnsureSchedulerDaysBuilt();
        for (var i = 0; i < SchedulerItemsPanel.Children.Count; i++)
            if (SchedulerItemsPanel.Children[i] is Border b && b.Tag is int bi)
                b.Background = (Brush)FindResource(bi == _schedulerSelectedIndex ? "AccDim" : "Raised");
        var sel = SelectedSchedulerItem();
        if (sel == null && items.Count > 0 && _schedulerSelectedIndex < 0) _schedulerSelectedIndex = 0;
        SyncSchedulerEditor(sel ?? (items.Count > 0 ? items[Math.Clamp(_schedulerSelectedIndex, 0, items.Count - 1)] : null));

        if (SchedulerInfoText != null)
        {
            var next = items.Where(i => i != null)
                .Select(i => (Item: i, At: Scheduler.SchedulerModule.NextFire(i, DateTimeOffset.Now)))
                .Where(x => x.At != null)
                .OrderBy(x => x.At)
                .FirstOrDefault();
            SchedulerInfoText.Text = s.Enabled
                ? $"on · {items.Count} itens · próx {(next.At?.ToString("ddd HH:mm") ?? "-")}"
                : "off";
            if (s.Enabled && ScheduleSectionExp is { IsExpanded: false })
                ScheduleSectionExp.IsExpanded = true;
        }
        if (SchedulerStatusText != null && _scheduler != null)
            SchedulerStatusText.Text = _scheduler.FiredCount > 0
                ? $"disparos={_scheduler.FiredCount} · último: {_scheduler.LastFired}"
                : "nenhum disparo ainda — relógio de parede, 1x/min";
    }

    private void SyncSchedulerUi() => RefreshSchedulerPanel();

    // ---------- // LIGHT (Fase 16) ----------

    private int _lightingSelectedOutput = -1;
    private int _lightingSelectedPatch = -1;
    private string _lightingOutputsSignature = "";
    private string _lightingPatchesSignature = "";
    private bool _syncingLightingUi;
    private string _lightingEditorKind = "";

    private LightingSettings? LightingSettingsOrNull => _project?.Current.Lighting;

    private LightingPatch? SelectedLightingPatch()
    {
        var patches = LightingSettingsOrNull?.Patches;
        if (patches == null || _lightingSelectedPatch < 0 || _lightingSelectedPatch >= patches.Count) return null;
        return patches[_lightingSelectedPatch];
    }

    private LightingOutput? SelectedLightingOutput()
    {
        var outputs = LightingSettingsOrNull?.Outputs;
        if (outputs == null || _lightingSelectedOutput < 0 || _lightingSelectedOutput >= outputs.Count) return null;
        return outputs[_lightingSelectedOutput];
    }

    private void LightingBtn_Click(object sender, RoutedEventArgs e)
    {
        var s = LightingSettingsOrNull;
        if (s == null) return;
        s.Enabled = !s.Enabled;
        _project?.MarkDirty("lighting");
        StatusText.Text = $"Status: lighting {(s.Enabled ? "on" : "off")}";
        _lightingOutputsSignature = "";
        _lightingPatchesSignature = "";
        RefreshLightingPanel();
    }

    private void LightingBlackout_Click(object sender, RoutedEventArgs e)
    {
        if (_lighting == null) return;
        _lighting.SetBlackout(!_lighting.Blackout);
        if (LightingBlackoutText != null)
            LightingBlackoutText.Text = _lighting.Blackout ? "LIVE" : "BLACKOUT";
        if (LightingBlackoutBtn != null)
            LightingBlackoutBtn.Style = (Style)FindResource(_lighting.Blackout ? "SegBtnOn" : "PanelBtn");
        StatusText.Text = $"Status: lighting {(_lighting.Blackout ? "BLACKOUT" : "live")}";
    }

    private void LightingMaster_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        var s = LightingSettingsOrNull;
        if (s == null || _syncingLightingUi) return;
        s.Master = Math.Clamp(e.NewValue, 0.0, 1.0);
        _project?.MarkDirty("lighting");
        if (LightingMasterText != null)
            LightingMasterText.Text = $"{(int)Math.Round(s.Master * 100)}%";
    }

    private void LightingSmooth_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        var s = LightingSettingsOrNull;
        if (s == null || _syncingLightingUi) return;
        s.Smoothing = Math.Clamp(e.NewValue, 0.0, 0.95);
        _project?.MarkDirty("lighting");
        if (LightingSmoothText != null)
            LightingSmoothText.Text = $"{(int)Math.Round(s.Smoothing * 100)}%";
    }

    private void LightingSens_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        var s = LightingSettingsOrNull;
        if (s == null || _syncingLightingUi) return;
        s.Sensitivity = Math.Clamp(e.NewValue, 0.0, 4.0);
        _project?.MarkDirty("lighting");
        if (LightingSensText != null)
            LightingSensText.Text = $"{(int)Math.Round(s.Sensitivity * 100)}%";
    }

    private void LightingOutputAdd_Click(object sender, RoutedEventArgs e)
    {
        var s = LightingSettingsOrNull;
        if (s == null) return;
        s.Outputs ??= new List<LightingOutput>();
        s.Outputs.Add(new LightingOutput
        {
            Protocol = "artnet", Enabled = true, Target = "",
            SourceUniverse = 0, Address = 0, Multicast = false, Fps = 40
        });
        _lightingSelectedOutput = s.Outputs.Count - 1;
        _lightingEditorKind = "out";
        _project?.MarkDirty("lighting");
        _lightingOutputsSignature = "";
        RefreshLightingPanel();
    }

    private void LightingPatchAdd_Click(object sender, RoutedEventArgs e)
    {
        var s = LightingSettingsOrNull;
        if (s == null) return;
        s.Patches ??= new List<LightingPatch>();
        s.Patches.Add(new LightingPatch
        {
            Enabled = true, Universe = 0, Channel = 1, Source = "const",
            InMin = 0, InMax = 1, OutMin = 0, OutMax = 255, Value = 0.5, Label = ""
        });
        _lightingSelectedPatch = s.Patches.Count - 1;
        _lightingEditorKind = "patch";
        _project?.MarkDirty("lighting");
        _lightingPatchesSignature = "";
        RefreshLightingPanel();
    }

    private void LightingRow_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string tag })
        {
            var parts = tag.Split(':');
            if (parts.Length != 2 || !int.TryParse(parts[1], out var idx)) return;
            if (parts[0] == "out") { _lightingSelectedOutput = idx; _lightingEditorKind = "out"; }
            else { _lightingSelectedPatch = idx; _lightingEditorKind = "patch"; }
            RefreshLightingPanel();
        }
    }

    private void LightingDelete_Click(object sender, RoutedEventArgs e)
    {
        var s = LightingSettingsOrNull;
        if (s == null || sender is not FrameworkElement { Tag: string tag }) return;
        var parts = tag.Split(':');
        if (parts.Length != 2 || !int.TryParse(parts[1], out var idx)) return;
        if (parts[0] == "out" && idx >= 0 && idx < (s.Outputs?.Count ?? 0))
        {
            s.Outputs!.RemoveAt(idx);
            if (_lightingSelectedOutput >= s.Outputs.Count) _lightingSelectedOutput = s.Outputs.Count - 1;
            _lightingOutputsSignature = "";
        }
        else if (parts[0] == "patch" && idx >= 0 && idx < (s.Patches?.Count ?? 0))
        {
            s.Patches!.RemoveAt(idx);
            if (_lightingSelectedPatch >= s.Patches.Count) _lightingSelectedPatch = s.Patches.Count - 1;
            _lightingPatchesSignature = "";
        }
        _project?.MarkDirty("lighting");
        RefreshLightingPanel();
    }

    private static bool ParseNum(string? text, out double value)
        => double.TryParse((text ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value);

    private void LightingOutProto_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingLightingUi) return;
        var output = SelectedLightingOutput();
        if (output == null || LightingOutProtoCombo?.SelectedItem is not ComboBoxItem ci) return;
        var proto = ci.Tag as string ?? "artnet";
        if (!string.Equals(output.Protocol, proto, StringComparison.OrdinalIgnoreCase))
        {
            output.Protocol = proto;
            _project?.MarkDirty("lighting");
            _lightingOutputsSignature = "";
            RefreshLightingPanel();
        }
    }

    private void LightingOutTarget_Commit(object sender, RoutedEventArgs e)
    {
        var output = SelectedLightingOutput();
        if (output == null || LightingOutTargetBox?.Text is not { } text) return;
        if (output.Target != text) { output.Target = text.Trim(); _project?.MarkDirty("lighting"); }
    }

    private void LightingOutAddr_Commit(object sender, RoutedEventArgs e)
    {
        var output = SelectedLightingOutput();
        if (output == null || LightingOutAddrBox?.Text is not { } text) return;
        if (ParseNum(text, out var v))
        {
            var max = output.Protocol == "sacn" ? Lighting.DmxProtocol.SacnMaxUniverse : Lighting.DmxProtocol.ArtNetMaxAddress;
            var min = output.Protocol == "sacn" ? 1 : 0;
            var iv = (int)Math.Clamp(Math.Round(v), min, max);
            if (output.Address != iv) { output.Address = iv; _project?.MarkDirty("lighting"); }
        }
        else StatusText.Text = "Status: lighting address invalido";
    }

    private void LightingOutSrcUni_Commit(object sender, RoutedEventArgs e)
    {
        var output = SelectedLightingOutput();
        if (output == null || LightingOutSrcUniBox?.Text is not { } text) return;
        if (ParseNum(text, out var v))
        {
            var iv = (int)Math.Clamp(Math.Round(v), 0, Lighting.DmxProtocol.MaxAppUniverses - 1);
            if (output.SourceUniverse != iv) { output.SourceUniverse = iv; _project?.MarkDirty("lighting"); }
        }
    }

    private void LightingOutFps_Commit(object sender, RoutedEventArgs e)
    {
        var output = SelectedLightingOutput();
        if (output == null || LightingOutFpsBox?.Text is not { } text) return;
        if (ParseNum(text, out var v))
        {
            var fv = Math.Clamp(v, 1.0, 60.0);
            if (Math.Abs(output.Fps - fv) > 0.001) { output.Fps = fv; _project?.MarkDirty("lighting"); }
        }
    }

    private void LightingOutMcast_Changed(object sender, RoutedEventArgs e)
    {
        if (_syncingLightingUi) return;
        var output = SelectedLightingOutput();
        if (output == null || LightingOutMcastBox == null) return;
        if (output.Multicast != LightingOutMcastBox.IsChecked == true)
        {
            output.Multicast = LightingOutMcastBox.IsChecked == true;
            _project?.MarkDirty("lighting");
        }
    }

    private void LightingPatchSrc_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingLightingUi) return;
        var patch = SelectedLightingPatch();
        if (patch == null || LightingPatchSrcCombo?.SelectedItem is not ComboBoxItem ci) return;
        var src = ci.Tag as string ?? "const";
        if (!string.Equals(patch.Source, src, StringComparison.OrdinalIgnoreCase))
        {
            patch.Source = src;
            _project?.MarkDirty("lighting");
            _lightingPatchesSignature = "";
            RefreshLightingPanel();
        }
    }

    private void LightingPatchCh_Commit(object sender, RoutedEventArgs e)
    {
        var patch = SelectedLightingPatch();
        if (patch == null || LightingPatchChBox?.Text is not { } text) return;
        if (ParseNum(text, out var v))
        {
            var iv = (int)Math.Clamp(Math.Round(v), 1, Lighting.DmxProtocol.UniverseSize);
            if (patch.Channel != iv) { patch.Channel = iv; _project?.MarkDirty("lighting"); }
        }
    }

    private void LightingPatchValue_Commit(object sender, RoutedEventArgs e)
    {
        var patch = SelectedLightingPatch();
        if (patch == null || LightingPatchValueBox?.Text is not { } text) return;
        if (ParseNum(text, out var v))
        {
            var fv = Math.Clamp(v, 0.0, 1.0);
            if (Math.Abs(patch.Value - fv) > 0.0001) { patch.Value = fv; _project?.MarkDirty("lighting"); }
        }
    }

    private void LightingPatchLabel_Commit(object sender, RoutedEventArgs e)
    {
        var patch = SelectedLightingPatch();
        if (patch == null || LightingPatchLabelBox?.Text is not { } text) return;
        if (patch.Label != text) { patch.Label = text; _project?.MarkDirty("lighting"); }
    }

    private void LightingPatchInMin_Commit(object sender, RoutedEventArgs e)
    {
        var patch = SelectedLightingPatch();
        if (patch == null || LightingPatchInMinBox?.Text is not { } text || !ParseNum(text, out var v)) return;
        patch.InMin = v; _project?.MarkDirty("lighting");
    }

    private void LightingPatchInMax_Commit(object sender, RoutedEventArgs e)
    {
        var patch = SelectedLightingPatch();
        if (patch == null || LightingPatchInMaxBox?.Text is not { } text || !ParseNum(text, out var v)) return;
        patch.InMax = v; _project?.MarkDirty("lighting");
    }

    private void LightingPatchOutMin_Commit(object sender, RoutedEventArgs e)
    {
        var patch = SelectedLightingPatch();
        if (patch == null || LightingPatchOutMinBox?.Text is not { } text || !ParseNum(text, out var v)) return;
        patch.OutMin = Math.Clamp(v, 0, 255); _project?.MarkDirty("lighting");
    }

    private void LightingPatchOutMax_Commit(object sender, RoutedEventArgs e)
    {
        var patch = SelectedLightingPatch();
        if (patch == null || LightingPatchOutMaxBox?.Text is not { } text || !ParseNum(text, out var v)) return;
        patch.OutMax = Math.Clamp(v, 0, 255); _project?.MarkDirty("lighting");
    }

    private void LightingPatchUni_Commit(object sender, RoutedEventArgs e)
    {
        var patch = SelectedLightingPatch();
        if (patch == null || LightingPatchUniBox?.Text is not { } text) return;
        if (ParseNum(text, out var v))
        {
            var iv = (int)Math.Clamp(Math.Round(v), 0, Lighting.DmxProtocol.MaxAppUniverses - 1);
            if (patch.Universe != iv) { patch.Universe = iv; _project?.MarkDirty("lighting"); }
        }
    }

    private void LightingPatchEnabled_Changed(object sender, RoutedEventArgs e)
    {
        if (_syncingLightingUi) return;
        var patch = SelectedLightingPatch();
        if (patch == null || LightingPatchEnabledBox == null) return;
        patch.Enabled = LightingPatchEnabledBox.IsChecked == true;
        _project?.MarkDirty("lighting");
    }

    private void LightingEditor_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Enter)
            (sender as UIElement)?.MoveFocus(new System.Windows.Input.TraversalRequest(System.Windows.Input.FocusNavigationDirection.Next));
    }

    private void SyncLightingEditor(LightingPatch? patch, LightingOutput? output, string kind)
    {
        _syncingLightingUi = true;
        try
        {
            if (LightingPatchEditorPanel != null)
                LightingPatchEditorPanel.Visibility = kind == "patch" && patch != null ? Visibility.Visible : Visibility.Collapsed;
            if (LightingOutEditorPanel != null)
                LightingOutEditorPanel.Visibility = kind == "out" && output != null ? Visibility.Visible : Visibility.Collapsed;
            if (patch != null && kind == "patch")
            {
                if (LightingPatchChBox != null) LightingPatchChBox.Text = patch.Channel.ToString(CultureInfo.InvariantCulture);
                if (LightingPatchValueBox != null) LightingPatchValueBox.Text = patch.Value.ToString("0.###", CultureInfo.InvariantCulture);
                if (LightingPatchLabelBox != null) LightingPatchLabelBox.Text = patch.Label ?? "";
                if (LightingPatchInMinBox != null) LightingPatchInMinBox.Text = patch.InMin.ToString("0.###", CultureInfo.InvariantCulture);
                if (LightingPatchInMaxBox != null) LightingPatchInMaxBox.Text = patch.InMax.ToString("0.###", CultureInfo.InvariantCulture);
                if (LightingPatchOutMinBox != null) LightingPatchOutMinBox.Text = patch.OutMin.ToString("0.#", CultureInfo.InvariantCulture);
                if (LightingPatchOutMaxBox != null) LightingPatchOutMaxBox.Text = patch.OutMax.ToString("0.#", CultureInfo.InvariantCulture);
                if (LightingPatchUniBox != null) LightingPatchUniBox.Text = patch.Universe.ToString(CultureInfo.InvariantCulture);
                if (LightingPatchEnabledBox != null) LightingPatchEnabledBox.IsChecked = patch.Enabled;
                if (LightingPatchSrcCombo != null)
                    foreach (var ci in LightingPatchSrcCombo.Items.OfType<ComboBoxItem>())
                        ci.IsSelected = string.Equals(ci.Tag as string, patch.Source, StringComparison.OrdinalIgnoreCase);
                if (LightingPatchValueBox != null)
                    LightingPatchValueBox.IsEnabled = (patch.Source ?? "") is "const" or "manual";
            }
            if (output != null && kind == "out")
            {
                if (LightingOutTargetBox != null) LightingOutTargetBox.Text = output.Target ?? "";
                if (LightingOutAddrBox != null) LightingOutAddrBox.Text = output.Address.ToString(CultureInfo.InvariantCulture);
                if (LightingOutSrcUniBox != null) LightingOutSrcUniBox.Text = output.SourceUniverse.ToString(CultureInfo.InvariantCulture);
                if (LightingOutFpsBox != null) LightingOutFpsBox.Text = output.Fps.ToString("0.#", CultureInfo.InvariantCulture);
                if (LightingOutMcastBox != null) LightingOutMcastBox.IsChecked = output.Multicast;
                if (LightingOutMcastBox != null) LightingOutMcastBox.IsEnabled = output.Protocol == "sacn";
                if (LightingOutProtoCombo != null)
                    foreach (var ci in LightingOutProtoCombo.Items.OfType<ComboBoxItem>())
                        ci.IsSelected = string.Equals(ci.Tag as string, output.Protocol, StringComparison.OrdinalIgnoreCase);
                if (LightingOutAddrBox != null)
                    LightingOutAddrBox.ToolTip = output.Protocol == "sacn"
                        ? "Universe sACN 1-63999"
                        : output.Protocol == "serial" ? "(serial não usa address)" : "Port-Address Art-Net 0-32767 (net<<8|subnet<<4|uni)";
            }
        }
        finally { _syncingLightingUi = false; }
    }

    private void RefreshLightingPanel()
    {
        var s = LightingSettingsOrNull;
        if (s == null || LightingOutputsPanel == null) return;
        s.Outputs ??= new List<LightingOutput>();
        s.Patches ??= new List<LightingPatch>();
        s.PixelMaps ??= new List<LightingPixelMap>();
        var outputs = s.Outputs;
        var patches = s.Patches;

        if (LightingBtn != null)
        {
            LightingBtn.Style = (Style)FindResource(s.Enabled ? "SegBtnOn" : "SegBtn");
            if (LightingBtnText != null) LightingBtnText.Text = s.Enabled ? "ON" : "OFF";
        }
        if (LightingBlackoutBtn != null && LightingBlackoutText != null && _lighting != null)
        {
            LightingBlackoutBtn.Style = (Style)FindResource(_lighting.Blackout ? "SegBtnOn" : "PanelBtn");
            LightingBlackoutText.Text = _lighting.Blackout ? "LIVE" : "BLACKOUT";
        }
        if (LightingMasterSlider != null && !_syncingLightingUi)
        {
            _syncingLightingUi = true;
            LightingMasterSlider.Value = Math.Clamp(s.Master, 0.0, 1.0);
            _syncingLightingUi = false;
            if (LightingMasterText != null) LightingMasterText.Text = $"{(int)Math.Round(s.Master * 100)}%";
        }
        if (LightingSmoothSlider != null && !_syncingLightingUi)
        {
            _syncingLightingUi = true;
            LightingSmoothSlider.Value = Math.Clamp(s.Smoothing, 0.0, 0.95);
            _syncingLightingUi = false;
            if (LightingSmoothText != null) LightingSmoothText.Text = $"{(int)Math.Round(s.Smoothing * 100)}%";
        }
        if (LightingSensSlider != null && !_syncingLightingUi)
        {
            _syncingLightingUi = true;
            LightingSensSlider.Value = Math.Clamp(s.Sensitivity, 0.0, 4.0);
            _syncingLightingUi = false;
            if (LightingSensText != null) LightingSensText.Text = $"{(int)Math.Round(s.Sensitivity * 100)}%";
        }

        var outSig = string.Join("|", outputs.Select(o => $"{o.Protocol};{o.Enabled};{o.Target};{o.SourceUniverse};{o.Address};{o.Multicast};{o.Fps}"));
        if (outSig != _lightingOutputsSignature)
        {
            _lightingOutputsSignature = outSig;
            LightingOutputsPanel.Children.Clear();
            for (var i = 0; i < outputs.Count; i++)
            {
                var output = outputs[i];
                var idx = i;
                var dock = new DockPanel { Margin = new Thickness(0, 1, 0, 1) };
                var del = new Button
                {
                    Content = "×", FontSize = 9, Padding = new Thickness(4, 0, 4, 0),
                    Tag = $"out:{idx}", Cursor = System.Windows.Input.Cursors.Hand,
                    ToolTip = "Remove esta saída DMX"
                };
                del.Style = (Style)FindResource("PanelBtn");
                del.Click += LightingDelete_Click;
                DockPanel.SetDock(del, Dock.Right);
                dock.Children.Add(del);
                var txt = new TextBlock
                {
                    Text = $"{output.Protocol}  {(output.Enabled ? "" : "off ")}{(string.IsNullOrWhiteSpace(output.Target) ? "(broadcast/auto)" : output.Target)}  addr={output.Address}  uni={output.SourceUniverse}  {output.Fps:0}Hz",
                    FontSize = 9,
                    Foreground = (Brush)FindResource("Muted"),
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                dock.Children.Add(txt);
                var row = new Border
                {
                    Child = dock,
                    Padding = new Thickness(4, 2, 4, 2),
                    CornerRadius = new CornerRadius(2),
                    Cursor = System.Windows.Input.Cursors.Hand,
                    Tag = $"out:{idx}"
                };
                row.Background = (Brush)FindResource("Raised");
                row.MouseLeftButtonUp += (_, ev) => { if (ev.ClickCount == 1) LightingRow_Click(row, ev); };
                LightingOutputsPanel.Children.Add(row);
            }
        }

        var patchSig = string.Join("|", patches.Select(p => $"{p.Enabled};{p.Universe};{p.Channel};{p.Source};{p.InMin};{p.InMax};{p.OutMin};{p.OutMax};{p.Value};{p.Label}"));
        if (patchSig != _lightingPatchesSignature)
        {
            _lightingPatchesSignature = patchSig;
            LightingPatchesPanel.Children.Clear();
            for (var i = 0; i < patches.Count; i++)
            {
                var patch = patches[i];
                var idx = i;
                var dock = new DockPanel { Margin = new Thickness(0, 1, 0, 1) };
                var del = new Button
                {
                    Content = "×", FontSize = 9, Padding = new Thickness(4, 0, 4, 0),
                    Tag = $"patch:{idx}", Cursor = System.Windows.Input.Cursors.Hand,
                    ToolTip = "Remove este patch DMX"
                };
                del.Style = (Style)FindResource("PanelBtn");
                del.Click += LightingDelete_Click;
                DockPanel.SetDock(del, Dock.Right);
                dock.Children.Add(del);
                var txt = new TextBlock
                {
                    Text = $"u{patch.Universe} ch{patch.Channel}  {patch.Source}  → {patch.OutMin:0}-{patch.OutMax:0}  {patch.Label}",
                    FontSize = 9,
                    Foreground = (Brush)FindResource("Muted"),
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                dock.Children.Add(txt);
                var row = new Border
                {
                    Child = dock,
                    Padding = new Thickness(4, 2, 4, 2),
                    CornerRadius = new CornerRadius(2),
                    Cursor = System.Windows.Input.Cursors.Hand,
                    Tag = $"patch:{idx}"
                };
                row.Background = (Brush)FindResource("Raised");
                row.MouseLeftButtonUp += (_, ev) => { if (ev.ClickCount == 1) LightingRow_Click(row, ev); };
                LightingPatchesPanel.Children.Add(row);
            }
        }

        // Selection highlight + editor sync.
        for (var i = 0; i < LightingOutputsPanel.Children.Count; i++)
            if (LightingOutputsPanel.Children[i] is Border b && b.Tag is string t && t.StartsWith("out:"))
            {
                var bi = int.Parse(t.AsSpan(4));
                b.Background = (Brush)FindResource(bi == _lightingSelectedOutput ? "AccDim" : "Raised");
            }
        for (var i = 0; i < LightingPatchesPanel.Children.Count; i++)
            if (LightingPatchesPanel.Children[i] is Border b && b.Tag is string t && t.StartsWith("patch:"))
            {
                var bi = int.Parse(t.AsSpan(6));
                var patch = bi >= 0 && bi < patches.Count ? patches[bi] : null;
                b.Opacity = patch is { Enabled: false } ? 0.45 : 1.0;
                b.Background = (Brush)FindResource(bi == _lightingSelectedPatch ? "AccDim" : "Raised");
            }

        var selPatch = SelectedLightingPatch();
        var selOut = SelectedLightingOutput();
        if (selPatch == null && patches.Count > 0 && _lightingSelectedPatch < 0) _lightingSelectedPatch = 0;
        if (selOut == null && outputs.Count > 0 && _lightingSelectedOutput < 0) _lightingSelectedOutput = 0;
        selPatch = SelectedLightingPatch();
        selOut = SelectedLightingOutput();
        SyncLightingEditor(selPatch, selOut, _lightingEditorKind);

        if (LightingInfoText != null)
        {
            LightingInfoText.Text = s.Enabled
                ? $"on · {outputs.Count} out · {patches.Count} patches · {_lighting?.FramesSent ?? 0} pkt"
                : "off";
            if (s.Enabled && LightSectionExp is { IsExpanded: false })
                LightSectionExp.IsExpanded = true;
        }
        if (LightingStatusText != null)
        {
            var mapInfo = s.PixelMaps.Count > 0
                ? $" · {s.PixelMaps.Count} pixel map(s) ({string.Join(", ", s.PixelMaps.Select(m => $"{m.Width}x{m.Height}@{m.Fps:0}Hz"))})"
                : "";
            LightingStatusText.Text = _lighting?.Health == ModuleHealth.Degraded
                ? $"degraded: {_lighting.LastError}{mapInfo}"
                : $"artnet UDP {Lighting.DmxProtocol.ArtNetPort} · sacn UDP {Lighting.DmxProtocol.SacnPort} · ~40Hz{mapInfo}";
        }
    }

    private void SyncLightingUi()
    {
        RefreshLightingPanel();
        if (LightingBlackoutBtn != null && LightingBlackoutText != null && _lighting != null)
        {
            LightingBlackoutBtn.Style = (Style)FindResource(_lighting.Blackout ? "SegBtnOn" : "PanelBtn");
            LightingBlackoutText.Text = _lighting.Blackout ? "LIVE" : "BLACKOUT";
        }
    }

    // ---------- // OSC (Fase 19) ----------

    /// <summary>Roteia comandos OSC de entrada para os módulos reais.
    /// Endereços: /vj/scene/switch (f|i = índice), /vj/gen/mode (s),
    /// /vj/gen/enabled (f|i), /vj/cinema/play|pause|stop|toggle (bang).</summary>
    private bool HandleOscCommand(string address, IReadOnlyList<object> args)
    {
        var a = (address ?? "").Trim().ToLowerInvariant();
        switch (a)
        {
            case "/vj/scene/switch" or "/vj/scene/goto":
            {
                var scenes = _scenes;
                var proj = _project;
                if (scenes == null || proj == null || args.Count == 0) return false;
                int idx = args[0] switch
                {
                    float f => (int)MathF.Round(f),
                    double d => (int)Math.Round(d),
                    int i => i,
                    _ => -1
                };
                if (idx < 0 || idx >= scenes.SceneCount) return false;
                Dispatcher.Invoke(() =>
                {
                    scenes.SwitchTo(idx);
                    StatusText.Text = $"Status: osc scene → {proj.Current.Scenes[idx].Name}";
                });
                return true;
            }
            case "/vj/gen/mode":
            {
                var gen = _generative;
                if (gen == null || args.Count == 0) return false;
                var mode = args[0]?.ToString();
                if (!Generative.GenerativeModule.IsValidModeName(mode)) return false;
                Dispatcher.Invoke(() =>
                {
                    gen.SelectMode(mode!);
                    StatusText.Text = $"Status: osc gen → {mode}";
                });
                return true;
            }
            case "/vj/gen/enabled":
            {
                var gen = _generative;
                if (gen == null || args.Count == 0) return false;
                var v = args[0] switch
                {
                    float f => f,
                    double d => (float)d,
                    int i => i,
                    string s when float.TryParse(s, System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out var p) => p,
                    _ => -1f
                };
                if (v < 0f) return false;
                var on = v > 0.5f;
                Dispatcher.Invoke(() => gen.SetEnabled(on));
                return true;
            }
            case "/vj/cinema/play":
            case "/vj/cinema/pause":
            case "/vj/cinema/stop":
            case "/vj/cinema/toggle":
            {
                var cinema = _cinema;
                if (cinema == null) return false;
                Dispatcher.Invoke(() =>
                {
                    switch (a)
                    {
                        case "/vj/cinema/play": cinema.Play(); break;
                        case "/vj/cinema/pause": cinema.Pause(); break;
                        case "/vj/cinema/stop": cinema.Stop(); break;
                        default: cinema.TogglePlay(); break;
                    }
                });
                return true;
            }
        }
        return false;
    }

    private void OscBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_osc == null) return;
        var s = _osc.Settings;
        s.Enabled = !s.Enabled;
        _project?.MarkDirty();
        RefreshOscPanel();
        StatusText.Text = $"Status: osc {(s.Enabled ? "on" : "off")}";
    }

    private void OscOutHost_Commit(object sender, RoutedEventArgs e)
    {
        if (_osc == null || _syncingOscUi) return;
        var s = _osc.Settings;
        var v = OscOutHostBox.Text.Trim();
        if (v.Length == 0) v = "127.0.0.1";
        if (s.OutHost == v) return;
        s.OutHost = v;
        _project?.MarkDirty();
    }

    private void OscOutPort_Commit(object sender, RoutedEventArgs e)
    {
        if (_osc == null || _syncingOscUi) return;
        var s = _osc.Settings;
        if (int.TryParse(OscOutPortBox.Text.Trim(), out var p) && p >= 1 && p <= 65535 && p != s.OutPort)
        {
            s.OutPort = p;
            _project?.MarkDirty();
        }
    }

    private void OscInPort_Commit(object sender, RoutedEventArgs e)
    {
        if (_osc == null || _syncingOscUi) return;
        var s = _osc.Settings;
        if (int.TryParse(OscInPortBox.Text.Trim(), out var p) && p >= 0 && p <= 65535 && p != s.InPort)
        {
            s.InPort = p;
            _project?.MarkDirty();
            _osc.RestartReceiver();
        }
    }

    private void OscHz_Commit(object sender, RoutedEventArgs e)
    {
        if (_osc == null || _syncingOscUi) return;
        var s = _osc.Settings;
        if (double.TryParse(OscHzBox.Text.Trim(), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var hz)
            && hz >= 1 && hz <= 60 && Math.Abs(hz - s.OutHz) > 0.01)
        {
            s.OutHz = hz;
            _project?.MarkDirty();
        }
    }

    private void OscEditor_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Enter)
            (sender as UIElement)?.MoveFocus(new System.Windows.Input.TraversalRequest(System.Windows.Input.FocusNavigationDirection.Next));
    }

    private void RefreshOscPanel()
    {
        var s = _osc?.Settings;
        _syncingOscUi = true;
        try
        {
            if (OscBtn != null && OscBtnText != null && s != null)
            {
                OscBtn.Style = (Style)FindResource(s.Enabled ? "SegBtnOn" : "SegBtn");
                OscBtnText.Text = s.Enabled ? "ON" : "OFF";
            }
            if (OscOutHostBox != null && s != null && OscOutHostBox.Text != s.OutHost)
                OscOutHostBox.Text = s.OutHost;
            if (OscOutPortBox != null && s != null)
            {
                var t = s.OutPort.ToString();
                if (OscOutPortBox.Text != t) OscOutPortBox.Text = t;
            }
            if (OscInPortBox != null && s != null)
            {
                var t = s.InPort.ToString();
                if (OscInPortBox.Text != t) OscInPortBox.Text = t;
            }
            if (OscHzBox != null && s != null)
            {
                var t = s.OutHz.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
                if (OscHzBox.Text != t) OscHzBox.Text = t;
            }
            if (OscInfoText != null && s != null)
            {
                var dir = $"→{s.OutHost}:{s.OutPort} @{s.OutHz:0}Hz";
                var inn = s.InPort > 0 ? $" ←:{s.InPort}" : "";
                OscInfoText.Text = s.Enabled ? dir + inn : "off";
                if (s.Enabled && OscSectionExp is { IsExpanded: false })
                    OscSectionExp.IsExpanded = true;
            }
            if (OscStatusText != null)
            {
                if (_osc == null || s == null || !s.Enabled)
                    OscStatusText.Text = "";
                else
                {
                    var rx = _osc.RxCount > 0 ? $" · rx {_osc.RxCount} ({_osc.LastRxAddress})" : "";
                    var err = _osc.Health == ModuleHealth.Degraded ? $"degraded: {_osc.LastError}" : "";
                    OscStatusText.Text = $"tx {_osc.TxCount} · udp{rx}{err}";
                }
            }
        }
        finally { _syncingOscUi = false; }
    }

    private long _lastFrameTimestamp = -1;

    private void GlControl_OpenGLDraw(object sender, OpenGLRoutedEventArgs args)
    {
        if (!_initialized || _modules == null) return;

        // FPS cap (settings.target_fps): pula frames excedentes — o timer
        // mede tempo real, entao dt/análise seguem corretos no frame que roda.
        var targetFps = _project?.Current.Settings.TargetFps ?? 0;
        if (targetFps > 0)
        {
            var now = Environment.TickCount64;
            var minInterval = 1000.0 / targetFps;
            if (_lastFrameTimestamp >= 0 && now - _lastFrameTimestamp < minInterval) return;
            _lastFrameTimestamp = now;
        }

        var report = _timer.Tick();
        var dt = _timer.DeltaTime;
        _frameCount++;

        SyncWallCells();
        SyncKinectVisualState();
        FeedLtcDemo(dt);
        FeedLocalAudio(dt);
        _modules.UpdateAll(dt);
        var renderSw = System.Diagnostics.Stopwatch.StartNew();
        _modules.RenderAll();
        renderSw.Stop();
        UpdateAudioMeters();
        _renderMsSum += renderSw.Elapsed.TotalMilliseconds;
        _renderMsCount++;
        if (renderSw.Elapsed.TotalMilliseconds > _renderMsMax) _renderMsMax = renderSw.Elapsed.TotalMilliseconds;

        if (report)
        {
            _lastFpsLog = _timer.Fps;
            _fpsSamples++;
            _fpsSum += _lastFpsLog;
            if (_lastFpsLog < _fpsMin) _fpsMin = _lastFpsLog;
            if (_lastFpsLog > _fpsMax) _fpsMax = _lastFpsLog;

            SampleResourceUsage();

            Dispatcher.BeginInvoke(() =>
            {
                FpsText.Text = $"FPS: {_lastFpsLog:F1}";
                FrameText.Text = $"dt: {dt * 1000.0:F2} ms | frames: {_frameCount}";
                var elapsed = (int)(DateTimeOffset.Now - _startedAt).TotalSeconds;
                var smoke = _smokeSeconds > 0 ? $" | smoke {elapsed}/{_smokeSeconds}s" : "";
                var proj = _project != null ? $" | proj {(_project.IsDirty ? "dirty" : "saved")}" : "";
                var rec = _recorder is { IsRecording: true } recording ? $" | REC {recording.Seconds:F0}s" : "";
                StatusText.Text = (_render?.Health == ModuleHealth.Healthy ? "Status: rodando" : $"Status: {_render?.Health} {_render?.LastError}") + rec + smoke + proj;
                // Transport strip: aparece/some conforme ha clip de video na
                // cena ativa (RefreshTransport nao e' chamado a cada frame).
                var hasVt = FindVideoLayer() != null;
                if (hasVt != _vtStripVisible) RefreshTransport();
                if (MidiText != null)
                {
                    var learn = _midi is { Learn: not MidiLearnTarget.None } ? " | LEARN" : "";
                    var last = string.IsNullOrEmpty(_midi?.LastMessageText) ? "-" : _midi.LastMessageText;
                    MidiText.Text = _midi != null
                        ? $"MIDI: in {_midi.InputDevices.Count} out {_midi.OutputDevices.Count} | rx {_midi.ReceivedCount}"
                          + $" | out {(_midi.OutputOpen ? "'" + _midi.OutputDeviceName + "'" : "OFF")}"
                          + $" | last {last} | {_midi.AverageDispatchLatencyMs:F2} ms | maps {_midi.Settings.Mappings.Count}{learn}"
                        : "MIDI: --";
                }
                if (PianoText != null)
                {
                    var p = _piano;
                    if (p == null)
                        PianoText.Text = "PIANO: --";
                    else if (!p.Enabled)
                        PianoText.Text = "PIANO: off (P liga)";
                    else
                    {
                        if (PianoSectionExp is { IsExpanded: false })
                            PianoSectionExp.IsExpanded = true;
                        var eventText = string.IsNullOrEmpty(p.LastEvent) ? "" : $" | {p.LastEvent}";
                        var active = p.ActiveNoteCount > 0 ? $" | ativos {p.ActiveNoteCount}" : "";
                        PianoText.Text = $"PIANO: on {p.GridX}x{p.GridY} {p.ScaleName} root {p.Settings.RootNote}"
                            + $" ch{p.Settings.Channel + 1} | {p.SourceState} cam {p.SourceUri} | on {p.NoteOnCount} off {p.NoteOffCount}"
                            + active + eventText;
                        if (PianoThresholdSlider != null)
                        {
                            _uiSync = true;
                            var thr = Math.Clamp(p.Settings.Threshold, 0.002, 0.15);
                            PianoThresholdSlider.Value = Math.Log(thr / 0.002) / Math.Log(75.0);
                            if (PianoThresholdText != null) PianoThresholdText.Text = $"{thr:F3}";
                            if (PianoDecaySlider != null)
                            {
                                PianoDecaySlider.Value = Math.Clamp(p.Settings.Decay, 0, 0.95);
                                if (PianoDecayText != null) PianoDecayText.Text = $"{p.Settings.Decay:F2}";
                            }
                            if (PianoVelocitySlider != null)
                            {
                                PianoVelocitySlider.Value = Math.Clamp(p.Settings.VelocityMult, 1, 100);
                                if (PianoVelocityText != null) PianoVelocityText.Text = $"{p.Settings.VelocityMult:F0}";
                            }
                            if (PianoRootSlider != null)
                            {
                                PianoRootSlider.Value = Math.Clamp(p.Settings.RootNote, 0, 96);
                                if (PianoRootText != null) PianoRootText.Text = $"{p.Settings.RootNote} {PianoNoteName(p.Settings.RootNote)}";
                            }
                            _uiSync = false;
                        }
                    }
                    if (p != null)
                    {
                        if (PianoGridText != null) PianoGridText.Text = $"{p.Settings.GridX}x{p.Settings.GridY}";
                        if (PianoScaleBtn != null) PianoScaleBtn.Content = $"ESCALA: {p.Settings.Scale}";
                    }
                }
                if (AudioText != null)
                {
                    var a = _audio;
                    if (a == null)
                        AudioText.Text = "AUDIO: --";
                    else if (!a.Active)
                        AudioText.Text = "AUDIO: off (A liga)";
                    else
                    {
                        var bpmText = a.Bpm > 0 ? $"{a.Bpm:F0} BPM" : "-- BPM";
                        AudioText.Text = $"AUDIO: on {a.SampleRate} Hz fft {a.FftSize} | {a.DeviceState}"
                            + $" | rms {a.Rms:F3} low {a.LowBand:F2} mid {a.MidBand:F2} high {a.HighBand:F2}"
                            + $" | onsets {a.OnsetCount} {bpmText}";
                    }
                }
                if (ShaderText != null)
                {
                    var s = _shader;
                    if (s == null)
                        ShaderText.Text = "SHADER: --";
                    else if (!s.Enabled || s.Active == null)
                        ShaderText.Text = $"SHADER: off (S liga) | lib {s.Entries.Count}";
                    else
                    {
                        var state = s.ActiveCompiled ? "ok"
                            : s.ActiveLog.Length > 0 ? "erro" : "compilando";
                        ShaderText.Text = $"SHADER: {s.ActiveFile} ({(s.Active.IsIsf ? "ISF" : "GLSL")})"
                            + $" | {state} | lib {s.Entries.Count} | alpha {s.Settings.Alpha:F2}";
                    }
                }
                if (GenerativeText != null)
                {
                    var g = _generative;
                    if (GenParamsBox != null && g != null)
                        GenParamsBox.Visibility = g.Enabled ? Visibility.Visible : Visibility.Collapsed;
                    if (g == null)
                        GenerativeText.Text = "GENERATIVE: --";
                    else if (!g.Enabled)
                        GenerativeText.Text = "GENERATIVE: off (G liga)";
                    else
                    {
                        var state = g.ActiveCompiled ? "ok" : g.ActiveLog.Length > 0 ? "erro" : "compilando";
                        GenerativeText.Text = $"GENERATIVE: {g.Mode}{(g.RequiresFeedback ? " (feedback)" : "")}"
                            + $" | {state} | alpha {g.Settings.Alpha:F2} | speed {g.Settings.Speed:F2}";
                    }
                }
                if (CinemaText != null)
                {
                    var c = _cinema;
                    if (c == null)
                        CinemaText.Text = "CINEMA: --";
                    else if (c.Settings.Cues.Count == 0)
                        CinemaText.Text = "CINEMA: sem cues (C play/pause, N = GO)";
                    else
                    {
                        var next = c.NextCue();
                        var nextText = next != null ? $"prox {next.Action}:{next.Target}@{CinemaModule.FireTime(next):F1}s" : "fim";
                        var setName = string.IsNullOrWhiteSpace(c.Settings.ActiveSetlist) ? "live" : c.Settings.ActiveSetlist;
                        CinemaText.Text = $"CINEMA: {(c.Playing ? "play" : c.Settings.Enabled ? "pause" : "off")}"
                            + $" @{c.Position:F1}/{c.Duration:F1}s | {setName} {c.Settings.Speed:0.##}x{(c.Settings.ClockSync ? " CLK" : "")}"
                            + $" | cues {c.Settings.Cues.Count} fired {c.FiredCount}"
                            + $" | {nextText}";
                    }
                }
            });
            var prof = "";
            if (_media?.PrimarySource is MediaFoundationVideoSource mf)
                prof = $" mf_ms {mf.LastReadMs:F2}/{mf.LastCopyMs:F2}";
            if (_render != null) prof += $" up_ms {_render.LastUploadMs:F2}";
            _logger?.Debug($"FPS {_lastFpsLog:F1} dt_ms {(dt * 1000.0):F2} frames {_frameCount} health {_render?.Health} proj {_project?.Health}/{_project?.IsDirty}{prof}");
            // Heartbeat p/ watchdog de instalacao (Fase 15): ~1 Hz, custo
            // desprezivel, nunca derruba o show se o IO falhar.
            Install.Heartbeat.Tick(DataDir, _frameCount, _lastFpsLog,
                _render?.Health.ToString() ?? "na",
                _project?.Current.Settings.ActiveScene ?? 0);
            if (_probeArg)
            {
                var now = DateTimeOffset.UtcNow;
                if (now >= _probeNextAt)
                {
                    _probeNextAt = now.AddSeconds(2);
                    _render?.RequestFrameProbe();
                    var probe = _render?.LastFrameProbe;
                    if (probe != null)
                        _logger?.Info($"[PROBE] {probe}");
                }
            }
        }
    }

    private void GlControl_Resized(object sender, OpenGLRoutedEventArgs args) { }

    private bool _projectUntitled;

    private void NewProjectBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_project == null) return;
        _project.NewProject("ui-new");
        _projectUntitled = true;
        ApplyProjectToRuntime();
        StatusText.Text = "Status: projeto novo (sem titulo) - Salvar pede o nome";
    }

    private void OpenProjectBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_project == null) return;
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Abrir projeto Vj_S0le_0",
            Filter = "Projeto Vj_S0le_0 (*.vjs0le.json)|*.vjs0le.json|JSON (*.json)|*.json|Todos (*.*)|*.*",
            CheckFileExists = true,
            InitialDirectory = Path.GetDirectoryName(_project.ProjectPath) ?? DataDir
        };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            _project.OpenFrom(dlg.FileName);
            _projectUntitled = false;
            ApplyProjectToRuntime();
            StatusText.Text = $"Status: aberto {Path.GetFileName(dlg.FileName)} | fp {_project.Current.Fingerprint()}";
        }
        catch (Exception ex)
        {
            _logger?.Error("Open project failed", ex);
            StatusText.Text = "Status: erro ao abrir projeto";
        }
    }

    private void SaveProjectAsBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_project == null) return;
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Salvar projeto como",
            Filter = "Projeto Vj_S0le_0 (*.vjs0le.json)|*.vjs0le.json|JSON (*.json)|*.json",
            FileName = SafeFileName(_project.Current.Name),
            DefaultExt = ".vjs0le.json",
            AddExtension = true,
            InitialDirectory = Path.GetDirectoryName(_project.ProjectPath) ?? DataDir
        };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            _project.SaveAs(dlg.FileName, "ui-save-as");
            _projectUntitled = false;
            UpdateProjectFingerprint();
            StatusText.Text = $"Status: salvo como {Path.GetFileName(dlg.FileName)} | fp {_project.Current.Fingerprint()}";
        }
        catch (Exception ex)
        {
            _logger?.Error("Save project as failed", ex);
            StatusText.Text = "Status: erro ao salvar como";
        }
    }

    private static string SafeFileName(string? name)
    {
        var fallback = "projeto";
        if (string.IsNullOrWhiteSpace(name)) return fallback;
        var cleaned = new string(name.Trim().Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray());
        return cleaned.Length == 0 ? fallback : cleaned;
    }

    private void SaveProjectBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_project == null) return;
        if (_projectUntitled)
        {
            SaveProjectAsBtn_Click(sender, e);
            return;
        }
        try
        {
            _project.SaveNow("ui-button");
            UpdateProjectFingerprint();
            StatusText.Text = $"Status: projeto salvo | fp {_project.Current.Fingerprint()}";
        }
        catch (Exception ex)
        {
            _logger?.Error("Manual save failed", ex);
            StatusText.Text = "Status: erro ao salvar projeto";
        }
    }

    /// <summary>
    /// "Reverter": reload the project from disk (discarding unsaved changes)
    /// and re-apply it to the running modules.
    /// </summary>
    private void ReopenProjectBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_project == null) return;
        try
        {
            _project.Reload();
            _projectUntitled = false;
            ApplyProjectToRuntime();
            var fp = _project.Current.Fingerprint();
            _logger?.Info($"[Project] Reopen ui fingerprint={fp} path={_project.ProjectPath}");
            StatusText.Text = $"Status: projeto revertido do disco | fp {fp}";
        }
        catch (Exception ex)
        {
            _logger?.Error("Manual reopen failed", ex);
            StatusText.Text = "Status: erro ao abrir projeto";
        }
    }

    // ---- Menu bar + devices panel ----

    private void ExitMenu_Click(object sender, RoutedEventArgs e) => Close();

    private void EffectsMenu_SubmenuOpened(object sender, RoutedEventArgs e)
    {
        if (FxShaderItem != null) FxShaderItem.IsChecked = _shader?.Enabled == true;
        if (FxGenItem != null) FxGenItem.IsChecked = _generative?.Enabled == true;
        if (FxWallItem != null) FxWallItem.IsChecked = _output?.WallActive == true;
    }

    private void FxToggle_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem item) return;
        switch (item.Tag as string)
        {
            case "shader": _shader?.SetEnabled(_shader.Enabled != true); break;
            case "generative": _generative?.SetEnabled(_generative.Enabled != true); break;
            case "piano": _piano?.SetEnabled(_piano.Enabled != true); break;
            case "audio": _audio?.SetEnabled(_audio.Enabled != true); break;
            case "wall": ToggleWall(); break;
        }
        EffectsMenu_SubmenuOpened(sender, e);
    }

    private bool _devicesPopulating;

    private void DevicesMenu_Click(object sender, RoutedEventArgs e)
    {
        _devicesPopulating = true;
        try
        {
            MidiInCombo.ItemsSource = new[] { "(auto)" }.Concat(_midi?.InputDevices ?? Array.Empty<string>()).ToList();
            MidiOutCombo.ItemsSource = new[] { "(auto)" }.Concat(_midi?.OutputDevices ?? Array.Empty<string>()).ToList();
            AudioInCombo.ItemsSource = new[] { "(padrão)" }.Concat(_audio?.InputDeviceNames ?? (IReadOnlyList<string>)Array.Empty<string>()).ToList();
            MidiInCombo.SelectedItem = string.IsNullOrWhiteSpace(_midi?.Settings.InputDevice) ? "(auto)" : _midi.Settings.InputDevice;
            MidiOutCombo.SelectedItem = string.IsNullOrWhiteSpace(_midi?.Settings.OutputDevice) ? "(auto)" : _midi.Settings.OutputDevice;
            AudioInCombo.SelectedItem = string.IsNullOrWhiteSpace(_audio?.Settings.InputDevice) ? "(padrão)" : _audio.Settings.InputDevice;
        }
        finally { _devicesPopulating = false; }
        RefreshDeviceButtons();
        DevicesOverlay.Visibility = Visibility.Visible;
        _logger?.Info("[UI] devices panel opened");
    }

    private void DevicesClose_Click(object sender, RoutedEventArgs e) => DevicesOverlay.Visibility = Visibility.Collapsed;

    private void RefreshDeviceButtons()
    {
        DevPianoBtn.Content = $"PIANO {(_piano?.Enabled == true ? "ON" : "OFF")}";
        DevAudioBtn.Content = $"AUDIO {(_audio?.Enabled == true ? "ON" : "OFF")}";
        if (DevNdiOutBtn != null)
            DevNdiOutBtn.Content = new TextBlock
            {
                Text = $"NDI OUT {( _ndiSender?.Enabled == true ? "ON" : "OFF")} — '{_ndiSender?.SenderName}'",
                TextWrapping = TextWrapping.Wrap
            };
    }

    private void DevPiano_Click(object sender, RoutedEventArgs e)
    {
        _piano?.SetEnabled(_piano.Enabled != true);
        RefreshDeviceButtons();
    }

    private void DevAudio_Click(object sender, RoutedEventArgs e)
    {
        _audio?.SetEnabled(_audio.Enabled != true);
        RefreshDeviceButtons();
    }

    private void MidiInCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_devicesPopulating || MidiInCombo.SelectedItem is not string name) return;
        _midi?.SetInputDevice(name == "(auto)" ? "" : name);
    }

    private void MidiOutCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_devicesPopulating || MidiOutCombo.SelectedItem is not string name) return;
        _midi?.SetOutputDevice(name == "(auto)" ? "" : name);
    }

    private void AudioInCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_devicesPopulating || AudioInCombo.SelectedItem is not string name) return;
        _audio?.SetInputDevice(name == "(padrão)" ? "" : name);
    }

    /// <summary>
    /// Abre o guia didático e salta para a seção pedida pelo menu. Antes os
    /// três itens (Ajuda/Atalhos/DMX) abriam o mesmo topo do overlay, então o
    /// usuário tinha de rolar ~600 px e não encontrava a explicação.
    /// </summary>
    private void ShowHelp(FrameworkElement? section = null)
    {
        if (HelpOverlay == null) return;
        HelpOverlay.Visibility = Visibility.Visible;
        if (section == null) return;
        HelpOverlay.UpdateLayout();
        section.BringIntoView();
    }

    private void ShortcutsMenu_Click(object sender, RoutedEventArgs e) => ShowHelp(HelpSecShortcuts);

    private void HelpMenu_Click(object sender, RoutedEventArgs e) => ShowHelp(HelpSecIntro);

    private void DmxHelpMenu_Click(object sender, RoutedEventArgs e) => ShowHelp(HelpSecDmx);

    // ---- Opções menu: supersampling, media aspect, monitor size, devices ----

    private void OptionsMenu_SubmenuOpened(object sender, RoutedEventArgs e) => SyncOptionsMenu();

    private void SyncOptionsMenu()
    {
        if (OptionsMenuRoot == null) return;
        var scale = _render?.RenderScale ?? 1f;
        var mode = _render?.MediaMode ?? Vj_S0le_0.Render.MediaFillMode.Fill;
        foreach (var item in OptionsMenuRoot.Items.OfType<MenuItem>())
            SyncOptionItem(item, scale, mode);
    }

    private void SyncOptionItem(MenuItem item, float scale, Vj_S0le_0.Render.MediaFillMode mode)
    {
        if (item.Tag is string tag)
        {
            if (tag.StartsWith("scale:", StringComparison.Ordinal)
                && float.TryParse(tag[6..], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var s))
                item.IsChecked = Math.Abs(scale - s) < 0.01f;
            else if (tag == "media:fill") item.IsChecked = mode == Vj_S0le_0.Render.MediaFillMode.Fill;
            else if (tag == "media:fit") item.IsChecked = mode == Vj_S0le_0.Render.MediaFillMode.Fit;
            else if (tag == "out:record") item.IsChecked = _recorder is { IsRecording: true };
            else if (tag == "out:testcard") item.IsChecked = _advancedOutput?.TestCardEnabled == true;
            else if (tag == "wall" || tag == "wallcfg") item.IsChecked = _output?.WallActive == true;        }
        foreach (var sub in item.Items.OfType<MenuItem>()) SyncOptionItem(sub, scale, mode);
    }

    private void OptScale_Click(object sender, RoutedEventArgs e)
    {
        if (_render == null || sender is not MenuItem { Tag: string tag } || !tag.StartsWith("scale:", StringComparison.Ordinal)) return;
        if (!float.TryParse(tag[6..], System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var s)) return;
        _render.RenderScale = Math.Clamp(s, 1f, 4f);
        SyncOptionsMenu();
        StatusText.Text = $"Status: supersampling {_render.RenderScale:0.##}x";
    }

    private void OptMediaMode_Click(object sender, RoutedEventArgs e)
    {
        if (_render == null || sender is not MenuItem { Tag: string tag }) return;
        _render.MediaMode = tag == "media:fit"
            ? Vj_S0le_0.Render.MediaFillMode.Fit
            : Vj_S0le_0.Render.MediaFillMode.Fill;
        SyncOptionsMenu();
        StatusText.Text = $"Status: mídia {_render.MediaMode}";
    }

    private void OptFullscreen_Click(object sender, RoutedEventArgs e)
    {
        if (_output != null) _output.ToggleFullscreen();
    }

    private void OptRecord_Click(object sender, RoutedEventArgs e) => ToggleRecording();

    private void ToggleTestCard()
    {
        if (_advancedOutput == null) return;
        _advancedOutput.SetTestCard(!_advancedOutput.TestCardEnabled);
        StatusText.Text = $"Status: test card {(_advancedOutput.TestCardEnabled ? "on" : "off")}";
    }

    private void OptTestCard_Click(object sender, RoutedEventArgs e)
    {
        if (_advancedOutput != null) ToggleTestCard();
        SyncOptionsMenu();
    }

    // ---- Menu Configuracoes: abre/foca o painel certo (drivers/hardware/protocolos) ----

    /// <summary>
    /// Abas contextuais do inspector (I1): alternam a visibilidade dos grupos
    /// de paineis sem mover nenhum x:Name — handlers/bindings intactos.
    /// "sistema" reune schedule + OSC + wall + program out + audio/saida.
    /// </summary>
    // Aba lembrada por workspace (LIVE/MAP): trocar de workspace restaura a
    // aba que o operador usava naquele contexto — default "mapa" nos dois.
    private string _inspectorTabLive = "mapa";
    private string _inspectorTabMapping = "mapa";

    private void ShowInspectorTab(string tab)
    {
        var visible = new Dictionary<string, bool>
        {
            ["fontes"] = tab == "fontes",
            ["mapa"] = tab == "mapa",
            ["luz"] = tab == "luz",
            ["schedule"] = tab == "sistema",
            ["sistemaa"] = tab == "sistema",
            ["saida"] = tab == "saida",
        };
        if (TabPanelFontes != null) TabPanelFontes.Visibility = visible["fontes"] ? Visibility.Visible : Visibility.Collapsed;
        if (TabPanelMapa != null) TabPanelMapa.Visibility = visible["mapa"] ? Visibility.Visible : Visibility.Collapsed;
        if (TabPanelLuz != null) TabPanelLuz.Visibility = visible["luz"] ? Visibility.Visible : Visibility.Collapsed;
        if (TabPanelSchedule != null) TabPanelSchedule.Visibility = visible["schedule"] ? Visibility.Visible : Visibility.Collapsed;
        if (TabPanelSistemaA != null) TabPanelSistemaA.Visibility = visible["sistemaa"] ? Visibility.Visible : Visibility.Collapsed;
        if (TabPanelSaida != null) TabPanelSaida.Visibility = visible["saida"] ? Visibility.Visible : Visibility.Collapsed;

        void Style(Button? b, bool on)
        {
            if (b != null) b.Style = (Style)FindResource(on ? "SegBtnOn" : "SegBtn");
        }
        Style(TabFontesBtn, tab == "fontes");
        Style(TabMapaBtn, tab == "mapa");
        Style(TabLuzBtn, tab == "luz");
        Style(TabSistemaBtn, tab == "sistema");
        Style(TabSaidaBtn, tab == "saida");

        // Memoriza a aba por workspace sem reentrar na troca de workspace.
        if (string.Equals(_workspaceMode, "mapping", StringComparison.OrdinalIgnoreCase))
            _inspectorTabMapping = tab;
        else
            _inspectorTabLive = tab;
    }

    /// <summary>Troca LIVE/MAP: o inspector volta para a aba usada naquele
    /// workspace (mapping abre em MAPA por default — é a tarefa do estágio).</summary>
    private void ApplyWorkspaceInspectorTab()
    {
        var mapping = string.Equals(_workspaceMode, "mapping", StringComparison.OrdinalIgnoreCase);
        ShowInspectorTab(mapping ? _inspectorTabMapping : _inspectorTabLive);
    }

    private void InspectorTab_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tab }) ShowInspectorTab(tab);
    }

    private void OpenInspectorExpander(Expander? exp, string? tab = null)
    {
        if (tab != null) ShowInspectorTab(tab);
        if (exp != null)
        {
            exp.IsExpanded = true;
            exp.BringIntoView();
        }
    }

    private void CfgAudio_Click(object sender, RoutedEventArgs e)
    {
        ShowInspectorTab("saida");
        OpenInspectorExpander(null);
        if (AudioDriverCombo != null) AudioDriverCombo.BringIntoView();
        StatusText.Text = "Status: configuracao de audio / drivers (painel direito)";
    }

    private void CfgCamera_Click(object sender, RoutedEventArgs e)
    {
        ShowInspectorTab("fontes");
        OpenInspectorExpander(null);
        if (CameraRefreshBtn != null) CameraRefreshBtn.BringIntoView();
        StatusText.Text = "Status: camera / sensores (painel direito)";
    }

    private void CfgKinect_Click(object sender, RoutedEventArgs e)
    {
        ShowInspectorTab("fontes");
        OpenInspectorExpander(KinectSectionExp);
        StatusText.Text = "Status: Kinect (painel direito)";
    }

    private void CfgMidi_Click(object sender, RoutedEventArgs e)
    {
        if (!_midiMapOpen) ToggleMidiMap();
        else { MidiMapOverlay.Visibility = Visibility.Visible; }
        StatusText.Text = "Status: MIDI learn/map (Ctrl+M)";
    }

    private void CfgOsc_Click(object sender, RoutedEventArgs e) => OpenInspectorExpander(OscSectionExp, "sistema");
    private void CfgLight_Click(object sender, RoutedEventArgs e)
    {
        if (_project == null || _lighting == null) { OpenInspectorExpander(LightSectionExp, "luz"); return; }
        try
        {
            var win = new Lighting.LightingConfigWindow(_project, _lighting) { Owner = this };
            win.ShowDialog();
            RefreshLightingPanel();
            StatusText.Text = "Status: configuracao de iluminacao atualizada.";
        }
        catch (Exception ex)
        {
            _logger?.Warn($"[Lighting] config window falhou: {ex.Message}");
            OpenInspectorExpander(LightSectionExp, "luz");
        }
    }
    private void CfgProgramOut_Click(object sender, RoutedEventArgs e) => OpenInspectorExpander(ProgramOutSectionExp, "sistema");

    private void HelpClose_Click(object sender, RoutedEventArgs e)
    {
        if (HelpOverlay != null) HelpOverlay.Visibility = Visibility.Collapsed;
    }

    private void AboutMenu_Click(object sender, RoutedEventArgs e)
    {
        var v = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
        System.Windows.MessageBox.Show(
            $"Vj_S0le_0 — console VJ audiovisual\n\n" +
            $"WPF / .NET {System.Environment.Version.Major}.{System.Environment.Version.Minor} · OpenGL (SharpGL)\n" +
            $"MIDI · OSC · DMX/Art-Net/sACN · NDI · Kinect\n\n" +
            $"Versão {v?.Major}.{v?.Minor}.{v?.Build}",
            "Sobre o Vj_S0le_0", System.Windows.MessageBoxButton.OK,
            System.Windows.MessageBoxImage.Information);
    }

    /// <summary>Push the project document into the running modules and UI.</summary>
    private void ApplyProjectToRuntime()
    {
        if (_project == null) return;
        // Kinect power first: OFF stops the skeleton bridge and frees cached
        // kinect:* sources BEFORE scenes re-resolve their layers.
        _kinect?.SetEnabled(_project.Current.Kinect.Enabled);
        if (!_project.Current.Kinect.Enabled) _media?.ReleaseKinectSources();
        _scenes?.Reapply();
        _mapping?.Rebuild();
        ApplyWallConfig();
        ApplyProgramOutConfig();
        ApplyOutputTransform();
        _generative?.SetEnabled(_project.Current.Generative.Enabled, markDirty: false);
        SyncOutputTransformUi();
        SyncAudioUi();
        SyncTrackingUi();
        SyncSchedulerUi();
        SyncLightingUi();
        RefreshKinectPanel();
        RefreshConsoleUi();
        RefreshWorkspaceCombo();
        RestoreUiWorkspace();
        UpdateProjectFingerprint();
    }

    /// <summary>Footer chip: fingerprint (12 hex) + "*" while there are unsaved changes.</summary>
    private void UpdateProjectFingerprint()
    {
        if (ProjectFpText == null) return;
        if (_project?.Current == null)
        {
            ProjectFpText.Text = "fp --";
            return;
        }
        ProjectFpText.Text = $"fp {_project.Current.Fingerprint()}{(_project.IsDirty ? "*" : "")}";
        ProjectFpText.ToolTip = _project.IsDirty
            ? "Estado atual (nao salvo). O * some depois de Salvar."
            : "Impressao digital do estado salvo. Igual antes e depois de Abrir = roundtrip identico.";
    }

    // ================= Recording (saida em H.264 MP4) =================

    private void RecordBtn_Click(object sender, RoutedEventArgs e) => ToggleRecording();

    private void ToggleRecording()
    {
        if (_recorder is { IsRecording: true } active)
        {
            var seconds = active.Seconds;
            active.Stop();
            UpdateRecordUi();
            _logger?.Info($"[Recorder] ui stop seconds={seconds:F2} bytes={active.Bytes} path={active.Path}");
            StatusText.Text = $"Status: gravacao salva ({seconds:F1}s, {active.Bytes / 1024 / 1024} MB) | {Path.GetFileName(active.Path)}";
            return;
        }

        var name = SafeFileName(_project?.Current.Name ?? "vj");
        var path = Path.Combine(DataDir, "recordings", $"{name}_{DateTimeOffset.Now:yyyyMMdd-HHmmss}.mp4");
        if (StartRecording(path, "ui"))
            StatusText.Text = $"Status: gravando {Path.GetFileName(path)} (Ctrl+R ou REC para parar)";
        else
            StatusText.Text = $"Status: falha ao gravar: {_recorder?.LastError ?? "sem viewport"}";
    }

    /// <summary>Start recording the composited GL viewport (Ctrl+R / REC / --record).</summary>
    private bool StartRecording(string path, string reason)
    {
        if (_render == null)
        {
            _logger?.Warn("[Recorder] no render module");
            return false;
        }
        if (_recorder is { IsRecording: true }) return false;

        var w = _render.ViewportWidth;
        var h = _render.ViewportHeight;
        if (w < 16 || h < 16)
        {
            _logger?.Warn($"[Recorder] viewport too small: {w}x{h}");
            return false;
        }

        _recorder ??= new VideoRecorder(_logger!);
        _render.Recorder = _recorder;
        if (!_recorder.Start(path, w, h, 60))
        {
            _logger?.Error($"[Recorder] start failed ({reason}): {_recorder.LastError}");
            return false;
        }

        _logger?.Info($"[Recorder] start ({reason}) {path}");
        UpdateRecordUi();
        return true;
    }

    /// <summary>
    /// --record <arquivo>: start as soon as the GL viewport has a real size.
    /// The CLI path cannot start in TryInitialize because the control is still
    /// 0x0 there; waiting for the first frames also avoids a black opening.
    /// </summary>
    private void TickCliRecord()
    {
        if (_recordArg == null || _cliRecordStarted || _smokeRecord) return;
        if (_render == null || _render.ViewportWidth < 16 || _render.ViewportHeight < 16) return;
        _cliRecordStarted = true;
        if (!StartRecording(_recordArg, "cli"))
            _logger?.Error($"[Recorder] CLI record failed: {_recorder?.LastError ?? "unknown"}");
        else
            _logger?.Info($"[Recorder] CLI recording -> {_recordArg}");
    }

    private void UpdateRecordUi()
    {
        if (RecordBtn == null) return;
        var recording = _recorder is { IsRecording: true };
        RecordBtn.Content = recording ? "PARAR" : "REC";
        RecordBtn.Foreground = recording
            ? Brushes.OrangeRed
            : (Brush)(TryFindResource("Acc") ?? Brushes.White);
        RecordBtn.ToolTip = recording
            ? "Parar e salvar o MP4"
            : "Gravar a saida em MP4 H.264 (Ctrl+R)";
    }

    /// <summary>
    /// Non-blocking smoke: starts a 4 s recording on the render loop, then
    /// finalizes, decodes the file with the app's own Media Foundation reader
    /// and compares the top-left/bottom-left pixels with the live framebuffer.
    /// That proves the MP4 is readable and upright, not just that a file exists.
    /// </summary>
    private void TickRecordSmoke(int elapsed)
    {
        if (_render == null || !_initialized) return;
        if (_smokeRecordStartElapsed < 0)
        {
            if (elapsed < 3) return;
            var path = Path.Combine(DataDir, "recordings", $"smoke_{DateTimeOffset.UtcNow:yyyyMMddHHmmss}.mp4");
            if (!StartRecording(path, "smoke"))
            {
                _smokeRecordDone = true;
                _smokeRecordStatus = "start-fail:" + (_recorder?.LastError ?? "unknown");
                return;
            }
            _smokeRecordStartElapsed = elapsed;
            _logger?.Info($"[SMOKE] record start {path} {_render.ViewportWidth}x{_render.ViewportHeight}");
            return;
        }

        if (elapsed - _smokeRecordStartElapsed < 4) return;
        FinishSmokeRecording();
    }

    private void FinishSmokeRecording()
    {
        _smokeRecordDone = true;
        var recorder = _recorder;
        if (recorder == null)
        {
            _smokeRecordStatus = "no-recorder";
            return;
        }

        var expectedTop = recorder.LastTopCenter;
        var expectedBottom = recorder.LastBottomCenter;
        var expectedW = recorder.Width;
        var expectedH = recorder.Height;
        var path = recorder.Path;
        var submitted = recorder.FramesSubmitted;
        recorder.Stop();
        var bytes = recorder.Bytes;
        var frames = recorder.FramesWritten;
        var dropped = recorder.FramesDropped;
        var skipped = recorder.FramesSkipped;
        var encodeError = recorder.LastError;

        if (encodeError != null)
        {
            _smokeRecordStatus = "encode-fail:" + encodeError;
            _logger?.Error($"[SMOKE] record encode failed: {encodeError}");
            return;
        }
        if (!File.Exists(path) || bytes < 50_000)
        {
            _smokeRecordStatus = $"no-file:bytes={bytes}";
            _logger?.Error($"[SMOKE] record file missing or too small: {path} bytes={bytes}");
            return;
        }

        try
        {
            var handles0 = System.Diagnostics.Process.GetCurrentProcess().HandleCount;
            var first = DecodeCheck(path, expectedTop, expectedBottom, expectedW, expectedH);
            if (first.Fail != null)
            {
                _smokeRecordStatus = first.Fail;
                _logger?.Error($"[SMOKE] record {first.Fail}");
                return;
            }
            var handles1 = System.Diagnostics.Process.GetCurrentProcess().HandleCount;

            // Second pass: opening and closing a clip twice must not grow the
            // process by a fixed amount each time, i.e. no leak per playback.
            var second = DecodeCheck(path, expectedTop, expectedBottom, expectedW, expectedH);
            var handles2 = System.Diagnostics.Process.GetCurrentProcess().HandleCount;
            _logger?.Info($"[SMOKE] record decode cycles: first={(first.Ok ? "ok" : "fail")} second={(second.Ok ? "ok" : "fail")}"
                          + $" handles={handles0}->{handles1}->{handles2} (per cycle: {handles1 - handles0}, {handles2 - handles1})");

            var orientOk = first.Ok && second.Ok;
            _smokeRecordStatus = $"{(orientOk ? "ok" : "orient-fail")}:bytes={bytes}:frames={frames}/{submitted}:dropped={dropped}:skipped={skipped}"
                                 + $":size={first.Width}x{first.Height}:orient={(orientOk ? "ok" : $"top={first.TopDiff},bottom={first.BottomDiff}")}:signal={first.Signal}";
            _logger?.Info($"[SMOKE] record {_smokeRecordStatus} path={path}"
                          + $" top_gl=({expectedTop.B},{expectedTop.G},{expectedTop.R}) top_mp4=({first.Top.B},{first.Top.G},{first.Top.R})"
                          + $" bottom_gl=({expectedBottom.B},{expectedBottom.G},{expectedBottom.R}) bottom_mp4=({first.Bottom.B},{first.Bottom.G},{first.Bottom.R})");
            if (!orientOk) _logger?.Error("[SMOKE] recorded video is not upright or colors are off");
        }
        catch (Exception ex)
        {
            _smokeRecordStatus = "decode-error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] record verify failed", ex);
        }
    }

    /// <summary>
    /// Open the recorded MP4 with the app's own reader and compare the top and
    /// bottom center pixels with the live framebuffer sample. Returns the diffs
    /// so a flip (top/bottom swapped) shows up as a mismatch, not a guess.
    /// </summary>
    private (bool Ok, string? Fail, int Width, int Height, int Signal, int TopDiff, int BottomDiff,
        Vj_S0le_0.Media.VideoRecorder.PixelSample Top, Vj_S0le_0.Media.VideoRecorder.PixelSample Bottom)
        DecodeCheck(string path, Vj_S0le_0.Media.VideoRecorder.PixelSample expectedTop,
            Vj_S0le_0.Media.VideoRecorder.PixelSample expectedBottom, int expectedW, int expectedH)
    {
        try
        {
            using var source = new MediaFoundationVideoSource("smoke-record", path, _logger!, preferNv12: false);
            source.Open();
            var px = source.PixelsBgra;
            if (source.State != MediaSourceState.Ready || px == null)
                return (false, "decode-fail:" + (source.LastError ?? source.State.ToString()), 0, 0, 0, 0, 0, default, default);

            var w = source.Width;
            var h = source.Height;
            if (w != expectedW || h != expectedH)
                return (false, $"size-fail:{w}x{h}!={expectedW}x{expectedH}", w, h, 0, 0, 0, default, default);

            var topIndex = (w / 2) * 4;
            var bottomIndex = ((h - 1) * w + w / 2) * 4;
            if (px.Length < bottomIndex + 4)
                return (false, $"buffer-fail:{px.Length}", w, h, 0, 0, 0, default, default);

            static int Diff(int a, int b) => Math.Abs(a - b);
            var topDiff = Math.Max(Diff(expectedTop.B, px[topIndex]), Math.Max(Diff(expectedTop.G, px[topIndex + 1]), Diff(expectedTop.R, px[topIndex + 2])));
            var bottomDiff = Math.Max(Diff(expectedBottom.B, px[bottomIndex]),
                Math.Max(Diff(expectedBottom.G, px[bottomIndex + 1]), Diff(expectedBottom.R, px[bottomIndex + 2])));
            var orientOk = topDiff <= 56 && bottomDiff <= 56;
            var signal = Math.Max(Diff(expectedTop.G, expectedBottom.G), Diff(expectedTop.B, expectedBottom.B));
            var top = new Vj_S0le_0.Media.VideoRecorder.PixelSample(px[topIndex], px[topIndex + 1], px[topIndex + 2]);
            var bottom = new Vj_S0le_0.Media.VideoRecorder.PixelSample(px[bottomIndex], px[bottomIndex + 1], px[bottomIndex + 2]);
            return (orientOk, null, w, h, signal, topDiff, bottomDiff, top, bottom);
        }
        catch (Exception ex)
        {
            _logger?.Error("[SMOKE] record verify failed", ex);
            return (false, "decode-error:" + ex.GetType().Name, 0, 0, 0, 0, 0, default, default);
        }
    }

    // ================= Console UI (mockup vj-console-ui) =================

    private void UpdateChromeVisibility()
    {
        var show = _output?.IsFullscreen != true;
        var v = show ? Visibility.Visible : Visibility.Collapsed;
        ChromeTop.Visibility = v;
        ChromeLeft.Visibility = v;
        ChromeRight.Visibility = v;
        ChromeVt.Visibility = v;
        ChromeStrips.Visibility = v;
        ChromeFooter.Visibility = v;
        ChromeVf.Visibility = v;
    }

    private string _wallPanelSig = "";

    /// <summary>Wall cell → scene assignment rows in the inspector (// WALL).</summary>
    private void RefreshWallPanel()
    {
        if (WallCellsPanel == null || _project == null) return;
        var wall = _project.Current.Wall;
        var sceneCount = _project.Current.Scenes.Count;
        var cells = WallCellCount(wall);
        var sig = $"{wall.Enabled}|{wall.Quadrants}|{wall.ConsoleScreen}|{wall.Mirror}|{cells}|{sceneCount}|" +
                  string.Join(',', wall.Scenes) + "|" +
                  string.Join(',', _project.Current.Scenes.Select(s => s.Name)) + "|" +
                  string.Join(',', _project.Current.Scenes.Select(s => s.GenMode));
        if (sig == _wallPanelSig) return;
        _wallPanelSig = sig;

        WallCellsPanel.Children.Clear();
        // Secao // WALL e colapsavel por padrao; ligada, ela se abre sozinha
        // para as celulas/modo ficarem visiveis sem clique extra.
        if (wall.Enabled && WallSectionExp is { IsExpanded: false })
            WallSectionExp.IsExpanded = true;
        if (!wall.Enabled)
        {
            WallInfoText.Text = "off — W ou WALL liga";
            return;
        }

        var consoleMode = wall.ConsoleScreen >= 0;
        var modeBtn = new Button
        {
            Content = consoleMode ? "MODO: CONSOLE+OUTPUT" : "MODO: CÉLULAS",
            Style = (Style)FindResource("PanelBtn"), Padding = new Thickness(8, 3, 8, 3),
            FontSize = 9, HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
            Margin = new Thickness(0, 0, 0, 5),
            ToolTip = consoleMode
                ? "Console+output: um programa na união das telas, UI confinada à tela de console"
                : "Células: cada tela mostra uma cena própria (sem UI)"
        };
        modeBtn.Click += (_, _) =>
        {
            var w3 = _project!.Current.Wall;
            w3.ConsoleScreen = w3.ConsoleScreen >= 0 ? -1 : (w3.Screens.Count > 0 ? w3.Screens[0] : 0);
            _project.MarkDirty("wall-mode");
            SyncChromeBounds();
            _wallPanelSig = "";
            RefreshWallPanel();
        };
        WallCellsPanel.Children.Add(modeBtn);

        if (consoleMode)
        {
            WallInfoText.Text = "console+output";
            WallCellsPanel.Children.Add(new TextBlock
            {
                Text = "programa único na união das telas — sem células por tela",
                Style = (Style)FindResource("Mono"), FontSize = 9,
                Foreground = (Brush)FindResource("Faint"), TextWrapping = TextWrapping.Wrap
            });
            return;
        }
        WallInfoText.Text = wall.Quadrants ? "quadrantes 2x2" : $"telas={cells}";

        var mirrorBtn = new Button
        {
            Content = wall.Mirror ? "MIRROR: ON (cena ativa em todas)" : "MIRROR: OFF (cena por célula)",
            Style = (Style)FindResource(wall.Mirror ? "SegBtnOn" : "PanelBtn"),
            Padding = new Thickness(8, 3, 8, 3), FontSize = 9,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
            Margin = new Thickness(0, 0, 0, 5),
            ToolTip = "Mirror: todas as células mostram a cena ativa (programa único); " +
                      "OFF volta à atribuição por célula abaixo"
        };
        mirrorBtn.Click += (_, _) =>
        {
            var w4 = _project!.Current.Wall;
            w4.Mirror = !w4.Mirror;
            _project.MarkDirty("wall-mirror");
            _wallPanelSig = "";
            RefreshWallPanel();
        };
        WallCellsPanel.Children.Add(mirrorBtn);

        if (cells <= 0)
        {
            WallCellsPanel.Children.Add(new TextBlock
            {
                Text = "sem células — verifique as telas",
                Style = (Style)FindResource("Mono"), FontSize = 9,
                Foreground = (Brush)FindResource("Faint")
            });
            return;
        }

        if (wall.Mirror)
        {
            WallCellsPanel.Children.Add(new TextBlock
            {
                Text = "cena ativa replicada em todas as células — troque de cena no deck",
                Style = (Style)FindResource("Mono"), FontSize = 9,
                Foreground = (Brush)FindResource("Faint"), TextWrapping = TextWrapping.Wrap
            });
            return;
        }

        while (wall.Scenes.Count < cells) wall.Scenes.Add(wall.Scenes.Count);
        for (var i = 0; i < cells; i++)
        {
            var cellIndex = i;
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            row.Children.Add(new TextBlock
            {
                Text = $"C{i + 1:D2}", Style = (Style)FindResource("Mono"), FontSize = 9,
                Foreground = (Brush)FindResource("Amber"), Width = 26, VerticalAlignment = VerticalAlignment.Center
            });
            var btns = new StackPanel { Orientation = Orientation.Horizontal };
            for (var s = 0; s < sceneCount; s++)
            {
                var sceneIdx = s;
                var active = NormSceneIndex(wall.Scenes[i], sceneCount) == s;
                var btn = new Button
                {
                    Content = $"{s + 1:D2}", Style = (Style)FindResource(active ? "SegBtnOn" : "SegBtn"),
                    Padding = new Thickness(6, 2, 6, 2), FontSize = 9, Margin = new Thickness(0, 0, 3, 0),
                    ToolTip = $"Atribui a cena {s + 1:D2} a esta célula do video wall"
                };
                btn.Click += (_, _) =>
                {
                    var w2 = _project.Current.Wall;
                    while (w2.Scenes.Count < cells) w2.Scenes.Add(w2.Scenes.Count);
                    w2.Scenes[cellIndex] = sceneIdx;
                    _project.MarkDirty("wall-scene");
                    _scenes?.InvalidateWallCache();
                    _wallPanelSig = "";
                    RefreshWallPanel();
                };
                btns.Children.Add(btn);
            }
            // Per-cell generative override: edits the assigned scene's
            // gen_mode (null = inherit global). Cycle: inherit -> mode1..N.
            var assignedScene = NormSceneIndex(wall.Scenes[i], sceneCount);
            var sceneData = _project.Current.Scenes[assignedScene];
            var genBtn = new Button
            {
                Content = "G:" + (string.IsNullOrWhiteSpace(sceneData.GenMode) ? "·" : sceneData.GenMode),
                Style = (Style)FindResource(string.IsNullOrWhiteSpace(sceneData.GenMode) ? "PanelBtn" : "SegBtnOn"),
                Padding = new Thickness(6, 2, 6, 2), FontSize = 9, Margin = new Thickness(4, 0, 0, 0),
                ToolTip = $"generative mode da cena {assignedScene + 1:D2} nesta célula — " +
                          "cicla: herdar global → modos → herdar"
            };
            genBtn.Click += (_, _) =>
            {
                var sd = _project.Current.Scenes[assignedScene];
                var modes = Generative.GenerativeModule.Modes;
                var cur = Array.IndexOf(modes, sd.GenMode ?? "");
                sd.GenMode = cur < 0 ? modes[0]
                    : cur + 1 >= modes.Length ? null : modes[cur + 1];
                _project.MarkDirty("scene-genmode");
                _wallPanelSig = "";
                RefreshWallPanel();
            };
            btns.Children.Add(genBtn);
            DockPanel.SetDock(row.Children[0], Dock.Left);
            row.Children.Add(btns);
            WallCellsPanel.Children.Add(row);
        }
    }

    private int WallCellCount(WallSettings wall)
    {
        if (wall.ConsoleScreen >= 0) return 0;
        if (wall.Quadrants) return 4;
        return _output?.WallCells?.Count ?? 0;
    }

    private void RefreshConsoleUi()
    {
        UpdateChromeVisibility();
        RefreshWorkspaceMode();
        if (_project?.Current != null)
            ProjectNameText.Text = _project.Current.Name;

        UpdateProjectFingerprint();
        UpdateRecordUi();
        RefreshSceneList();
        RefreshLayers();
        RefreshLayerMatrix();
        RefreshMappingContext();
        RefreshWallPanel();
        RefreshProgramOutPanel();
        RefreshTransport();
        RefreshGenerativePanel();
        RefreshCinemaPanel();
        RefreshAudioPanel();
        RefreshTrackingPanel();
        RefreshSchedulerPanel();
        RefreshLightingPanel();
        RefreshOscPanel();
        RefreshTopReadouts();
        RefreshDualMonitors();
        SyncChromeBounds();
        SyncOutputTransformUi();
        RefreshGoLiveBtn();
    }

    private void WorkspaceModeBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string mode }) return;
        SetWorkspaceMode(mode);
    }

    private void SetWorkspaceMode(string mode)
    {
        _workspaceMode = string.Equals(mode, "mapping", StringComparison.OrdinalIgnoreCase)
            ? "mapping"
            : "live";
        if (_workspaceMode == "mapping")
        {
            ToggleAdvancedOutputOverlay(true);
            StatusText.Text = "Status: Mapping Stage ativo";
        }
        else
        {
            ToggleAdvancedOutputOverlay(false);
            StatusText.Text = "Status: Live Output ativo";
        }
        RefreshWorkspaceMode();
        ApplyWorkspaceInspectorTab();
        RefreshMappingContext();
    }

    // ================= I5 — Workspaces de layout (schema v24) =================
    // Presets embutidos + arranjos salvos em project.ui.workspaces. O arranjo
    // captura: modo console (live/mapping), aba do inspector por modo e o
    // IsExpanded de cada Expander nomeado do inspector.

    private bool _workspaceUiSyncing;

    private static readonly string[] WorkspaceTabNames = { "fontes", "mapa", "luz", "sistema", "saida" };

    private static string ValidWorkspaceTab(string? tab)
        => tab is not null && WorkspaceTabNames.Contains(tab) ? tab : "mapa";

    /// <summary>Expanders persistidos por workspace: chave estável → controle.</summary>
    private IEnumerable<(string Key, Expander? Exp)> WorkspaceExpanders()
    {
        yield return ("ndi", NdiSectionExp);
        yield return ("kinect", KinectSectionExp);
        yield return ("schedule", ScheduleSectionExp);
        yield return ("light", LightSectionExp);
        yield return ("osc", OscSectionExp);
        yield return ("wall", WallSectionExp);
        yield return ("program_out", ProgramOutSectionExp);
        yield return ("color_correct", ColorCorrectExp);
        yield return ("audio_monitor", AudioMonitorExp);
        yield return ("out_transform", OutTransformExp);
        yield return ("piano", PianoSectionExp);
    }

    /// <summary>Presets embutidos (não persistem — são o "factory layout" do I5).</summary>
    private static UiWorkspaceData BuiltInWorkspace(string key)
    {
        var ws = new UiWorkspaceData();
        switch (key)
        {
            case "setup":
                ws.Name = "SETUP"; ws.Mode = "live"; ws.TabLive = "fontes";
                ws.Expanders["ndi"] = true; ws.Expanders["kinect"] = true;
                break;
            case "mix":
                ws.Name = "MIX"; ws.Mode = "live"; ws.TabLive = "saida";
                ws.Expanders["audio_monitor"] = true;
                break;
            case "minimal":
                ws.Name = "MINIMAL"; ws.Mode = "mapping"; ws.TabLive = "mapa"; ws.TabMapping = "mapa";
                break;
            default:
                ws.Name = "PERFORMANCE"; ws.Mode = "live"; ws.TabLive = "mapa"; ws.TabMapping = "mapa";
                break;
        }
        return ws;
    }

    private UiWorkspaceData? FindWorkspace(string? name)
    {
        if (string.IsNullOrEmpty(name) || _project == null) return null;
        var saved = (_project.Current.Ui ??= new UiSettings()).Workspaces.FirstOrDefault(ws =>
            string.Equals(ws.Name, name, StringComparison.OrdinalIgnoreCase));
        if (saved != null) return saved;
        foreach (var key in new[] { "performance", "setup", "mix", "minimal" })
        {
            var builtIn = BuiltInWorkspace(key);
            if (string.Equals(builtIn.Name, name, StringComparison.OrdinalIgnoreCase)) return builtIn;
        }
        return null;
    }

    private UiWorkspaceData CaptureWorkspace(string name)
    {
        var ws = new UiWorkspaceData
        {
            Name = name,
            Mode = _workspaceMode,
            TabLive = _inspectorTabLive,
            TabMapping = _inspectorTabMapping,
        };
        foreach (var (key, exp) in WorkspaceExpanders())
            if (exp != null) ws.Expanders[key] = exp.IsExpanded;
        return ws;
    }

    private void ApplyWorkspaceLayout(UiWorkspaceData ws, bool persistActive)
    {
        _workspaceUiSyncing = true;
        try
        {
            SetWorkspaceMode(ws.Mode);
            _inspectorTabLive = ValidWorkspaceTab(ws.TabLive);
            _inspectorTabMapping = ValidWorkspaceTab(ws.TabMapping);
            ApplyWorkspaceInspectorTab();
            foreach (var (key, exp) in WorkspaceExpanders())
                if (exp != null) exp.IsExpanded = ws.Expanders.TryGetValue(key, out var open) && open;
            if (persistActive && _project != null)
            {
                (_project.Current.Ui ??= new UiSettings()).ActiveWorkspace = ws.Name;
                _project.MarkDirty("ui workspace");
            }
        }
        finally
        {
            _workspaceUiSyncing = false;
        }
        RefreshWorkspaceCombo();
        StatusText.Text = $"Status: layout '{ws.Name}' aplicado";
    }

    private void RefreshWorkspaceCombo()
    {
        if (WorkspaceCombo == null || _project == null) return;
        var active = (_project.Current.Ui ??= new UiSettings()).ActiveWorkspace;
        _workspaceUiSyncing = true;
        try
        {
            WorkspaceCombo.Items.Clear();
            foreach (var key in new[] { "performance", "setup", "mix", "minimal" })
            {
                var builtIn = BuiltInWorkspace(key);
                WorkspaceCombo.Items.Add(new ComboBoxItem { Content = builtIn.Name, Tag = builtIn.Name });
            }
            foreach (var ws in _project.Current.Ui.Workspaces)
                WorkspaceCombo.Items.Add(new ComboBoxItem { Content = ws.Name, Tag = ws.Name });
            foreach (ComboBoxItem item in WorkspaceCombo.Items)
            {
                if (string.Equals(item.Tag as string, active, StringComparison.OrdinalIgnoreCase))
                {
                    WorkspaceCombo.SelectedItem = item;
                    break;
                }
            }
        }
        finally
        {
            _workspaceUiSyncing = false;
        }
    }

    private void WorkspaceCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_workspaceUiSyncing || WorkspaceCombo?.SelectedItem is not ComboBoxItem item) return;
        var ws = FindWorkspace(item.Tag as string);
        if (ws != null) ApplyWorkspaceLayout(ws, persistActive: true);
    }

    private void WorkspaceSaveBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_project == null) return;
        var ui = _project.Current.Ui ??= new UiSettings();
        var selected = WorkspaceCombo?.SelectedItem as ComboBoxItem;
        var existing = ui.Workspaces.FirstOrDefault(ws =>
            string.Equals(ws.Name, selected?.Tag as string, StringComparison.OrdinalIgnoreCase));
        var name = existing?.Name ?? NextWorkspaceName(ui.Workspaces);
        var ws = CaptureWorkspace(name);
        if (existing != null) ui.Workspaces.Remove(existing);
        ui.Workspaces.Add(ws);
        _project.MarkDirty("ui workspace save");
        ApplyWorkspaceLayout(ws, persistActive: true);
        StatusText.Text = $"Status: layout '{name}' salvo no projeto";
    }

    private static string NextWorkspaceName(IEnumerable<UiWorkspaceData> workspaces)
    {
        var names = new HashSet<string>(workspaces.Select(ws => ws.Name), StringComparer.OrdinalIgnoreCase);
        for (var i = 1; ; i++)
        {
            var candidate = $"WS{i}";
            if (!names.Contains(candidate)) return candidate;
        }
    }

    private void WorkspaceDeleteBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_project == null) return;
        var ui = _project.Current.Ui ??= new UiSettings();
        var selected = WorkspaceCombo?.SelectedItem as ComboBoxItem;
        var ws = ui.Workspaces.FirstOrDefault(w =>
            string.Equals(w.Name, selected?.Tag as string, StringComparison.OrdinalIgnoreCase));
        if (ws == null)
        {
            StatusText.Text = "Status: só workspaces salvos podem ser removidos (presets são fixos)";
            return;
        }
        ui.Workspaces.Remove(ws);
        if (string.Equals(ui.ActiveWorkspace, ws.Name, StringComparison.OrdinalIgnoreCase))
            ui.ActiveWorkspace = null;
        _project.MarkDirty("ui workspace delete");
        RefreshWorkspaceCombo();
        StatusText.Text = $"Status: layout '{ws.Name}' removido";
    }

    /// <summary>Reaplica o workspace salvo ao abrir/carregar o projeto.</summary>
    private void RestoreUiWorkspace()
    {
        if (_project == null || WorkspaceCombo == null) return;
        var ws = FindWorkspace((_project.Current.Ui ??= new UiSettings()).ActiveWorkspace);
        if (ws != null) ApplyWorkspaceLayout(ws, persistActive: false);
        else RefreshWorkspaceCombo();
    }

    private void RefreshWorkspaceMode()
    {
        var mapping = string.Equals(_workspaceMode, "mapping", StringComparison.OrdinalIgnoreCase);
        if (LiveWorkspaceBtn == null || MappingWorkspaceBtn == null) return;
        LiveWorkspaceBtn.Style = (Style)FindResource(mapping ? "SegBtn" : "SegBtnOn");
        MappingWorkspaceBtn.Style = (Style)FindResource(mapping ? "SegBtnOn" : "SegBtn");
        if (WorkspaceModeText != null)
            WorkspaceModeText.Text = mapping ? "MAPPING STAGE" : "COMPOSITION / PROGRAMA";
        if (OutInfoText != null)
            OutInfoText.Text = mapping
                ? "source → slice → mesh → output"
                : "O QUE VAI À SAÍDA";
        RefreshDualMonitors();
    }

    private void RefreshDualMonitors()
    {
        if (PreviewMonitorCard == null) return;
        var mapping = string.Equals(_workspaceMode, "mapping", StringComparison.OrdinalIgnoreCase);
        // Live Deck: no mapping stage o PREVIEW sai de cena e o PROGRAM
        // (canvas GL) fica — o operador precisa ver o output enquanto mapeia.
        PreviewMonitorCard.Visibility = mapping ? Visibility.Collapsed : Visibility.Visible;
        if (mapping) return;

        // PREVIEW is a non-committed projection of the same render graph that
        // feeds the COMPOSITION below it — or, while auditioning a non-active
        // scene, the audition scene's own render (Arena on-deck). The label
        // says which contract it honours so the operator never has to guess
        // whether the two monitors can disagree.
        var diverged = _scenes?.PreviewDiverges == true;
        var editIndex = _scenes?.EditingSceneIndex ?? -1;
        if (PreviewModeTag != null)
            PreviewModeTag.Text = diverged ? "CENA EM AUDIÇÃO" : "ESPELHO DA COMPOSITION";
        var draftCount = _scenes?.PendingDraftCount ?? 0;
        if (TakeSceneBtn != null)
        {
            TakeSceneBtn.Visibility = diverged ? Visibility.Visible : Visibility.Collapsed;
            TakeSceneBtn.Content = draftCount > 0
                ? $"TAKE → C{editIndex + 1:D2} (+{draftCount}✎)"
                : $"TAKE → C{editIndex + 1:D2}";
        }
        if (DiscardDraftBtn != null)
            DiscardDraftBtn.Visibility = diverged && draftCount > 0
                ? Visibility.Visible : Visibility.Collapsed;
        var advanced = _advancedOutput;
        var compositionState = advanced?.UseUvRemap == true
            ? "UV remap"
            : advanced?.Enabled == true
                ? "advanced output"
                : "live composition";
        var compositionFboState = _render?.CompositionOutputReady == true ? "FBO ready" : "FBO standby";
        if (ProgramStatusText != null)
            ProgramStatusText.Text = $"programa · {compositionState} · {compositionFboState}";

        var previewSynced = _render?.IsPreviewSynchronized == true;
        var previewState = !previewSynced
            ? "desatualizado"
            : _render?.MasterCompositionReady == true
                ? diverged ? "audição ativa" : "cópia sincronizada"
                : "FBO standby";
        var sceneIndex = diverged ? editIndex : (_scenes?.ActiveSceneIndex ?? -1);
        var scene = _project?.Current.Scenes.ElementAtOrDefault(sceneIndex);
        var source = scene == null
            ? "scene --"
            : scene.Layers.Count == 0
                ? $"{scene.Name} · no source"
                : $"{scene.Name} · {scene.Layers.Count} layer(s)";
        PreviewMonitorText.Text = diverged
            ? $"{source} · em edição — TAKE leva ao programa{(draftCount > 0 ? $" · {draftCount} layer(s) em rascunho" : "")} · {previewState}"
            : $"{source} · espelho da composition · {previewState}";

        // Global FX badge: generative (G) and shader (S) post-passes cover the
        // WHOLE frame on top of the layers — if the picture looks "processed"
        // beyond recognition, this tag says why. Amber = attention.
        var fxParts = new List<string>(2);
        if (_generative is { Enabled: true }) fxParts.Add($"GEN:{_generative.Mode}");
        if (_shader is { Enabled: true }) fxParts.Add($"SHADER:{_shader.ActiveFile ?? "on"}");
        var fxText = fxParts.Count > 0 ? "FX " + string.Join("+", fxParts) : "";
        if (PreviewFxBadge != null)
        {
            PreviewFxBadge.Text = fxText;
            PreviewFxBadge.Visibility = fxParts.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        if (ProgramFxBadge != null)
        {
            ProgramFxBadge.Text = fxText;
            ProgramFxBadge.Visibility = fxParts.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        RefreshLayerOverlays();
    }

    private void OnMonitorFramesReady(byte[] preview, byte[] composition, int width, int height)
    {
        PreviewMonitorImage.Source = CreateMonitorBitmap(preview, width, height);
        if (width != _monitorFrameW || height != _monitorFrameH)
        {
            _monitorFrameW = width;
            _monitorFrameH = height;
            RefreshLayerOverlays();
        }
    }

    private int _monitorFrameW;
    private int _monitorFrameH;

    /// <summary>
    /// OBS-style scene-item bounds (ver REFERENCES: OBS sources guide —
    /// selected source gets a bounding box in the preview): every visible
    /// layer of the audition/editing scene gets a thin outline so the
    /// operator can see WHERE each source lives; the selected layer gets the
    /// bright outline + label and is draggable/resizable (draft-aware).
    /// The PROGRAM monitor is the GL canvas itself (HwndHost) — WPF cannot
    /// overlay it, so bounds live on PREVIEW only.
    /// Pure WPF overlay — never touches GL/FBOs, so it cannot leak into
    /// program-out, recording or NDI.
    /// </summary>
    private void RefreshLayerOverlays()
    {
        if (_layerBoundsDragging) return; // drag em curso — o grupo se move sozinho
        if (_scenes == null)
        {
            PreviewLayerOverlay?.Children.Clear();
            return;
        }
        var editLayers = _scenes.EditingLayers;
        BuildLayerOverlay(PreviewLayerOverlay, editLayers, _selectedLayerIndex, isPreview: true, interactive: true);
    }

    /// <summary>Shared UniformToFill transform: normalized frame coords → control px.</summary>
    private bool TryGetOverlayTransform(Canvas canvas, out double scale, out double ox, out double oy)
    {
        scale = ox = oy = 0;
        var cw = canvas.ActualWidth;
        var ch = canvas.ActualHeight;
        if (cw <= 1 || ch <= 1 || _monitorFrameW <= 0 || _monitorFrameH <= 0) return false;
        var fw = (double)_monitorFrameW;
        var fh = (double)_monitorFrameH;
        scale = Math.Max(cw / fw, ch / fh);
        ox = (cw - fw * scale) / 2.0;
        oy = (ch - fh * scale) / 2.0;
        return true;
    }

    /// <summary>
    /// Mirror of RenderModule.GetLayerQuad in overlay pixel space: returns the
    /// quad the renderer actually draws for the layer. "fit" letterboxes the
    /// source inside the rect (aspect-preserved, centered); "cover"/"stretch"
    /// and generative clips fill the whole rect.
    /// </summary>
    private void GetOverlayQuadPx(SceneLayer layer, double rx, double ry, double rw, double rh,
        double dispW, double dispH,
        out double qx, out double qy, out double qw, out double qh)
    {
        qx = rx * dispW; qy = ry * dispH; qw = rw * dispW; qh = rh * dispH;
        var data = layer.Data;
        if (data == null || !string.IsNullOrEmpty(data.GenMode)) return;
        if (!OverlayFitLocksAspect(layer)) return;
        var sw = layer.Source?.Width ?? 0;
        var sh = layer.Source?.Height ?? 0;
        if (sw <= 0 || sh <= 0 || qw <= 0 || qh <= 0) return;
        var srcAspect = (double)sw / sh;
        var rectAspect = qw / qh;
        double aw, ah;
        if (srcAspect > rectAspect) { aw = qw; ah = qw / srcAspect; }
        else { ah = qh; aw = qh * srcAspect; }
        qx += (qw - aw) / 2.0;
        qy += (qh - ah) / 2.0;
        qw = aw; qh = ah;
    }

    /// <summary>
    /// True when the layer's effective fit mode letterboxes the source inside
    /// its rect — same rule as RenderModule.EffectiveFitMode (per-layer
    /// fit_mode wins; null inherits the global MediaMode).
    /// </summary>
    private bool OverlayFitLocksAspect(SceneLayer layer)
    {
        var fit = LayerData.NormalizeFitMode(layer.Data?.FitMode);
        var mode = fit ?? (_render?.MediaMode == Vj_S0le_0.Render.MediaFillMode.Fit ? "cover" : "fit");
        return mode == "fit";
    }

    private void BuildLayerOverlay(Canvas canvas, IReadOnlyList<SceneLayer> layers, int selectedIndex, bool isPreview, bool interactive)
    {
        if (canvas == null) return;
        canvas.Children.Clear();
        if (!TryGetOverlayTransform(canvas, out var scale, out var ox, out var oy) || layers.Count == 0) return;
        var dispW = _monitorFrameW * scale;
        var dispH = _monitorFrameH * scale;

        var dimStroke = new SolidColorBrush(Color.FromArgb(0x59, 0x45, 0xD2, 0xFF));
        dimStroke.Freeze();
        var selStroke = new SolidColorBrush(Color.FromArgb(0xE6, 0x45, 0xD2, 0xFF));
        selStroke.Freeze();

        for (var i = 0; i < layers.Count; i++)
        {
            var data = layers[i].Data;
            if (data == null || !data.Visible) continue;
            var rx = Math.Clamp(data.RectX, 0.0, 1.0);
            var ry = Math.Clamp(data.RectY, 0.0, 1.0);
            var rw = Math.Clamp(data.RectW, 0.0, 1.0);
            var rh = Math.Clamp(data.RectH, 0.0, 1.0);
            if (rw <= 0.001 || rh <= 0.001) continue;

            // Bounds = o quad VISÍVEL (o que o RenderModule desenha), não o
            // rect cru: em modo "fit" a mídia é letterboxed DENTRO do rect e
            // os handles fora do quad ficavam "fora do vídeo" (queixa real).
            GetOverlayQuadPx(layers[i], rx, ry, rw, rh, dispW, dispH,
                out var qfx, out var qfy, out var qfw, out var qfh);
            var x = ox + qfx;
            var y = oy + qfy;
            var w = qfw;
            var h = qfh;
            var x0 = Math.Max(0, x);
            var y0 = Math.Max(0, y);
            var x1 = Math.Min(canvas.ActualWidth, x + w);
            var y1 = Math.Min(canvas.ActualHeight, y + h);
            if (x1 - x0 < 2 || y1 - y0 < 2) continue;

            var selected = i == selectedIndex;
            var hasDraft = isPreview && _scenes != null && _scenes.HasLayerDraft(data.Id);

            if (!selected || !interactive)
            {
                var rect = new System.Windows.Shapes.Rectangle
                {
                    Width = x1 - x0,
                    Height = y1 - y0,
                    Stroke = selected ? selStroke : dimStroke,
                    StrokeThickness = selected ? 2 : 1,
                    Opacity = selected ? 1.0 : 0.8,
                    IsHitTestVisible = false
                };
                if (hasDraft)
                    rect.StrokeDashArray = new DoubleCollection { 4, 3 };
                Canvas.SetLeft(rect, x0);
                Canvas.SetTop(rect, y0);
                canvas.Children.Add(rect);
                if (interactive)
                {
                    // OBS-style: clicking another layer's bounds selects it.
                    var hit = new System.Windows.Shapes.Rectangle
                    {
                        Width = x1 - x0,
                        Height = y1 - y0,
                        Fill = Brushes.Transparent,
                        Tag = i,
                        Cursor = System.Windows.Input.Cursors.Hand
                    };
                    hit.MouseLeftButtonDown += LayerBoundsHit_Down;
                    Canvas.SetLeft(hit, x0);
                    Canvas.SetTop(hit, y0);
                    canvas.Children.Add(hit);
                }
                continue;
            }

            // Selected layer on the editing surface: interactive group —
            // drag inside moves the rect, edge/corner handles resize it.
            // Grid stretches outline+hit to the group rect; handles align to
            // the 8 anchor points fully inside the bounds.
            var group = new Grid
            {
                Width = x1 - x0,
                Height = y1 - y0,
                Tag = i
            };
            var outline = new System.Windows.Shapes.Rectangle
            {
                Stroke = selStroke,
                StrokeThickness = 2,
                IsHitTestVisible = false
            };
            if (hasDraft)
                outline.StrokeDashArray = new DoubleCollection { 4, 3 };
            var hitArea = new System.Windows.Shapes.Rectangle
            {
                Fill = Brushes.Transparent,
                Cursor = System.Windows.Input.Cursors.SizeAll,
                Tag = "move"
            };
            hitArea.MouseLeftButtonDown += LayerBoundsHit_Down;
            group.Children.Add(outline);
            group.Children.Add(hitArea);

            var handleCursor = new (string Kind, System.Windows.HorizontalAlignment HA,
                System.Windows.VerticalAlignment VA, System.Windows.Input.Cursor Cursor)[]
            {
                ("nw", System.Windows.HorizontalAlignment.Left,   System.Windows.VerticalAlignment.Top,    System.Windows.Input.Cursors.SizeNWSE),
                ("n",  System.Windows.HorizontalAlignment.Center, System.Windows.VerticalAlignment.Top,    System.Windows.Input.Cursors.SizeNS),
                ("ne", System.Windows.HorizontalAlignment.Right,  System.Windows.VerticalAlignment.Top,    System.Windows.Input.Cursors.SizeNESW),
                ("e",  System.Windows.HorizontalAlignment.Right,  System.Windows.VerticalAlignment.Center, System.Windows.Input.Cursors.SizeWE),
                ("se", System.Windows.HorizontalAlignment.Right,  System.Windows.VerticalAlignment.Bottom, System.Windows.Input.Cursors.SizeNWSE),
                ("s",  System.Windows.HorizontalAlignment.Center, System.Windows.VerticalAlignment.Bottom, System.Windows.Input.Cursors.SizeNS),
                ("sw", System.Windows.HorizontalAlignment.Left,   System.Windows.VerticalAlignment.Bottom, System.Windows.Input.Cursors.SizeNESW),
                ("w",  System.Windows.HorizontalAlignment.Left,   System.Windows.VerticalAlignment.Center, System.Windows.Input.Cursors.SizeWE),
            };
            foreach (var hd in handleCursor)
            {
                var handle = new System.Windows.Shapes.Rectangle
                {
                    Width = 9,
                    Height = 9,
                    Fill = selStroke,
                    Stroke = new SolidColorBrush(Color.FromArgb(0xFF, 0x0E, 0x12, 0x18)),
                    StrokeThickness = 1,
                    HorizontalAlignment = hd.HA,
                    VerticalAlignment = hd.VA,
                    Cursor = hd.Cursor,
                    Tag = hd.Kind
                };
                handle.MouseLeftButtonDown += LayerBoundsHit_Down;
                group.Children.Add(handle);
            }

            var label = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(0xCC, 0x0E, 0x12, 0x18)),
                CornerRadius = new CornerRadius(2),
                Padding = new Thickness(4, 1, 4, 1),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
                VerticalAlignment = System.Windows.VerticalAlignment.Top,
                Margin = new Thickness(3, 3, 0, 0),
                IsHitTestVisible = false
            };
            label.Child = new TextBlock
            {
                Text = $"L{i + 1:D2} {data.Name}",
                FontSize = 9,
                FontFamily = new FontFamily("Consolas"),
                Foreground = selStroke,
                IsHitTestVisible = false
            };
            group.Children.Add(label);

            Canvas.SetLeft(group, x0);
            Canvas.SetTop(group, y0);
            canvas.Children.Add(group);
        }
    }

    // ---- Direct manipulation: drag/resize layer bounds on the PREVIEW ----

    private sealed class LayerBoundsDrag
    {
        public required Grid Group;
        public required int LayerIndex;
        public required string Kind;
        public bool FitLocked;          // "fit" letterbox → resize keeps aspect
        public double StartX, StartY;   // pointer, control px
        public double OrigX, OrigY, OrigW, OrigH; // normalized rect at drag start
    }

    private LayerBoundsDrag? _layerBoundsDrag;
    private bool _layerBoundsDragging;

    private void LayerBoundsHit_Down(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_scenes == null || PreviewLayerOverlay == null) return;
        if (sender is not FrameworkElement el) return;
        var kind = el.Tag as string ?? "move";
        if (kind == "move" && el is System.Windows.Shapes.Rectangle { Tag: int idx })
        {
            // Non-selected outline hit: click selects that layer (OBS-style).
            if (idx != _selectedLayerIndex)
            {
                _selectedLayerIndex = idx;
                RefreshMappingContext();
                RefreshLayers();
                e.Handled = true;
            }
            return;
        }
        if (_layerBoundsDragging) return;
        var layerIndex = el.Tag is int ti ? ti : (el.Parent as FrameworkElement)?.Tag is int pi ? pi : -1;
        // The selected group carries Tag=i on the Grid; handles/hit carry the kind.
        if (el.Parent is Grid g && g.Tag is int gi) layerIndex = gi;
        if (layerIndex < 0 || layerIndex != _selectedLayerIndex) return;
        var sl = _scenes.EditingLayers.ElementAtOrDefault(layerIndex);
        var d = sl?.Data;
        if (d == null) return;

        _layerBoundsDragging = true;
        var pos = e.GetPosition(PreviewLayerOverlay);
        _layerBoundsDrag = new LayerBoundsDrag
        {
            Group = el.Parent as Grid ?? new Grid(),
            LayerIndex = layerIndex,
            Kind = kind,
            StartX = pos.X,
            StartY = pos.Y,
            OrigX = Math.Clamp(d.RectX, 0.0, 1.0),
            OrigY = Math.Clamp(d.RectY, 0.0, 1.0),
            OrigW = Math.Clamp(d.RectW, 0.001, 1.0),
            OrigH = Math.Clamp(d.RectH, 0.001, 1.0),
            FitLocked = sl != null && string.IsNullOrEmpty(d.GenMode)
                && OverlayFitLocksAspect(sl)
                && (sl.Source?.Width ?? 0) > 0 && (sl.Source?.Height ?? 0) > 0
        };
        PreviewLayerOverlay.CaptureMouse();
        _project?.MarkDirty("layer-rect-drag");
        e.Handled = true;
    }

    private void PreviewLayerOverlay_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        var drag = _layerBoundsDrag;
        if (drag == null || _scenes == null || PreviewLayerOverlay == null) return;
        if (!TryGetOverlayTransform(PreviewLayerOverlay, out var scale, out var ox, out var oy)) return;
        var dispW = _monitorFrameW * scale;
        var dispH = _monitorFrameH * scale;
        var pos = e.GetPosition(PreviewLayerOverlay);
        var dx = (pos.X - drag.StartX) / dispW;
        var dy = (pos.Y - drag.StartY) / dispH;

        var sl = _scenes.EditingLayers.ElementAtOrDefault(drag.LayerIndex);
        double nx = drag.OrigX, ny = drag.OrigY, nw = drag.OrigW, nh = drag.OrigH;
        // "fit" letterbox: o aspecto do quad é travado na fonte — resize livre
        // por eixo não faria sentido (a letra muda, não o vídeo). Escala
        // uniforme sobre o centro; Shift+drag libera o resize livre do rect.
        var freeResize = (System.Windows.Input.Keyboard.Modifiers
            & System.Windows.Input.ModifierKeys.Shift) != 0;
        if (drag.FitLocked && drag.Kind != "move" && !freeResize)
        {
            var cfx = drag.OrigX + drag.OrigW / 2.0;
            var cfy = drag.OrigY + drag.OrigH / 2.0;
            var ccx = ox + cfx * dispW;
            var ccy = oy + cfy * dispH;
            var d0x = drag.StartX - ccx;
            var d0y = drag.StartY - ccy;
            var d0 = Math.Sqrt(d0x * d0x + d0y * d0y);
            if (d0 > 4)
            {
                var d1x = pos.X - ccx;
                var d1y = pos.Y - ccy;
                var k = Math.Clamp(Math.Sqrt(d1x * d1x + d1y * d1y) / d0, 0.02, 10.0);
                nw = Math.Clamp(drag.OrigW * k, 0.02, 1.0);
                nh = Math.Clamp(drag.OrigH * k, 0.02, 1.0);
                nx = Math.Clamp(cfx - nw / 2.0, 0.0, Math.Max(0.0, 1.0 - nw));
                ny = Math.Clamp(cfy - nh / 2.0, 0.0, Math.Max(0.0, 1.0 - nh));
            }
        }
        else switch (drag.Kind)
        {
            case "move":
                nx = Math.Clamp(drag.OrigX + dx, 0.0, 1.0 - drag.OrigW);
                ny = Math.Clamp(drag.OrigY + dy, 0.0, 1.0 - drag.OrigH);
                break;
            default:
                var left = drag.Kind.Contains('w') ? drag.OrigX + dx : drag.OrigX;
                var right = drag.Kind.Contains('e') ? drag.OrigX + drag.OrigW + dx : drag.OrigX + drag.OrigW;
                var top = drag.Kind.Contains('n') ? drag.OrigY + dy : drag.OrigY;
                var bottom = drag.Kind.Contains('s') ? drag.OrigY + drag.OrigH + dy : drag.OrigY + drag.OrigH;
                left = Math.Clamp(left, 0.0, right - 0.02);
                top = Math.Clamp(top, 0.0, bottom - 0.02);
                right = Math.Clamp(right, left + 0.02, 1.0);
                bottom = Math.Clamp(bottom, top + 0.02, 1.0);
                nx = left; ny = top; nw = right - left; nh = bottom - top;
                break;
        }

        if (sl != null) _scenes.SetLayerRect(sl, nx, ny, nw, nh);
        // Track the video live: move/resize the overlay group manually —
        // RefreshLayerOverlays stays suppressed until MouseUp. O grupo segue
        // o QUAD visível (letterbox), não o rect cru.
        if (sl != null)
        {
            GetOverlayQuadPx(sl, nx, ny, nw, nh, dispW, dispH,
                out var gqx, out var gqy, out var gqw, out var gqh);
            Canvas.SetLeft(drag.Group, ox + gqx);
            Canvas.SetTop(drag.Group, oy + gqy);
            drag.Group.Width = Math.Max(2, gqw);
            drag.Group.Height = Math.Max(2, gqh);
        }
        else
        {
            Canvas.SetLeft(drag.Group, ox + nx * dispW);
            Canvas.SetTop(drag.Group, oy + ny * dispH);
            drag.Group.Width = Math.Max(2, nw * dispW);
            drag.Group.Height = Math.Max(2, nh * dispH);
        }
        e.Handled = true;
    }

    private void PreviewLayerOverlay_MouseUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_layerBoundsDrag == null) return;
        _layerBoundsDragging = false;
        _layerBoundsDrag = null;
        PreviewLayerOverlay.ReleaseMouseCapture();
        _project?.MarkDirty("layer-rect");
        RefreshLayerOverlays();
        RefreshLayers();
        e.Handled = true;
    }

    private static BitmapSource CreateMonitorBitmap(byte[] bottomUpBgra, int width, int height)
    {
        var stride = width * 4;
        var topDown = new byte[bottomUpBgra.Length];
        for (var y = 0; y < height; y++)
            Buffer.BlockCopy(bottomUpBgra, (height - 1 - y) * stride, topDown, y * stride, stride);

        var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, topDown, stride);
        bitmap.Freeze();
        return bitmap;
    }

    /// <summary>
    /// Resolume-style console screen: when wall.ConsoleScreen is set, the
    /// chrome (top bar, scene/inspector columns, strips, footer) is confined
    /// to that screen's rect inside the window — the other wall screens show
    /// clean fullscreen output while the operator keeps full control.
    /// </summary>
    private void SyncChromeBounds()
    {
        var wall = _project?.Current.Wall;
        OutputModule.WallCellRect? rect = null;
        if (wall != null && wall.ConsoleScreen >= 0 && _output?.WallCells != null)
            foreach (var c in _output.WallCells)
                if (c.ScreenIndex == wall.ConsoleScreen) { rect = c; break; }
        var has = rect != null;
        var x = has ? rect!.X : 0;
        var w = has ? (double)rect!.Width : double.NaN;

        foreach (var el in new FrameworkElement?[] { ChromeTop, ChromeApp, ChromeFooter })
        {
            if (el == null) continue;
            el.Margin = has ? new Thickness(x, 0, 0, 0) : new Thickness(0);
            el.Width = has ? w : double.NaN;
            el.HorizontalAlignment = has ? System.Windows.HorizontalAlignment.Left : System.Windows.HorizontalAlignment.Stretch;
        }
        SyncOverlayHitRects();
    }

    private void RefreshSceneList()
    {
        if (_scenes == null || _project == null) return;
        var scenes = _project.Current.Scenes;
        var sig = $"{scenes.Count}|{_scenes.ActiveSceneIndex}|{_scenes.EditingSceneIndex}|{(int)_scenes.Phase}|"
            + string.Join(',', scenes.Select(s => s.Name + ":" + s.Layers.Count));
        if (sig == _sceneSig) return;
        _sceneSig = sig;
        SceneListPanel.Children.Clear();
        _sceneThumbs.Clear();
        for (var i = 0; i < scenes.Count && i < 9; i++)
        {
            var idx = i;
            var scene = scenes[i];
            var active = idx == _scenes.ActiveSceneIndex;
            var audition = _scenes.PreviewDiverges && idx == _scenes.EditingSceneIndex;
            var xf = _scenes.Transitioning;
            var bar = new Border
            {
                Width = 2,
                Background = active ? (Brush)FindResource("Acc")
                    : audition ? (Brush)FindResource("AccDim") : Brushes.Transparent,
                CornerRadius = new CornerRadius(1),
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = System.Windows.VerticalAlignment.Stretch
            };
            var nameBlock = new TextBlock
            {
                Text = (audition ? "▸ " : "") + scene.Name,
                FontSize = 12,
                FontWeight = active || audition ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = active ? (Brush)FindResource("Acc") : (Brush)FindResource("Text"),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            var countBlock = new TextBlock
            {
                Text = $"{scene.Layers.Count}L" + (audition ? " · PV" : "") + (xf && active ? " · xf" : ""),
                Style = (Style)FindResource("Mono"),
                FontSize = 9,
                Foreground = (Brush)FindResource("Faint"),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Right
            };
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bar.SetValue(Grid.RowSpanProperty, 1);
            Grid.SetColumn(bar, 0);
            var idxText = new TextBlock
            {
                Text = (idx + 1).ToString("D2"),
                Style = (Style)FindResource("Mono"),
                FontSize = 10,
                Foreground = (Brush)FindResource("Muted"),
                VerticalAlignment = System.Windows.VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            };
            Grid.SetColumn(idxText, 1);
            var thumb = new System.Windows.Controls.Image
            {
                Width = 42,
                Height = 24,
                Stretch = Stretch.UniformToFill,
                VerticalAlignment = System.Windows.VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            };
            _sceneThumbs[idx] = thumb;
            Grid.SetColumn(thumb, 2);
            Grid.SetColumn(nameBlock, 3);
            Grid.SetColumn(countBlock, 4);
            grid.Children.Add(bar);
            grid.Children.Add(idxText);
            grid.Children.Add(thumb);
            grid.Children.Add(nameBlock);
            grid.Children.Add(countBlock);
            var btn = new Button { Style = (Style)FindResource("SceneBtn"), Content = grid, Tag = idx };
            btn.Click += SceneBtn_Click;
            btn.MouseDoubleClick += SceneCell_MouseDoubleClick;
            btn.ContextMenu = BuildSceneContextMenu(idx);
            btn.ToolTip = audition
                ? $"{scene.Name} — em audição no PREVIEW (clique mantém; TAKE ativa)"
                : scene.Name;
            SceneListPanel.Children.Add(btn);
        }
        // Deck cells: compact fire buttons mirroring the scene list — same
        // SceneBtn_Click handler (Tag carries the index). Each cell carries a
        // live thumbnail fed by RenderModule.SceneThumbnailReady.
        _deckThumbs.Clear();
        if (DeckScenePanel != null)
        {
            DeckScenePanel.Children.Clear();
            for (var i = 0; i < scenes.Count && i < 9; i++)
            {
                var idx = i;
                var active = idx == _scenes.ActiveSceneIndex;
                var audition = _scenes.PreviewDiverges && idx == _scenes.EditingSceneIndex;
                var cell = new Button
                {
                    Style = (Style)FindResource("PanelBtn"),
                    Padding = new Thickness(4, 3, 8, 3),
                    Margin = new Thickness(0, 0, 4, 0),
                    Tag = idx,
                    Background = active
                        ? new SolidColorBrush(Color.FromArgb(0x26, 0x45, 0xC8, 0xF0))
                        : audition
                            ? new SolidColorBrush(Color.FromArgb(0x1E, 0x8A, 0x9A, 0xB5))
                            : Brushes.Transparent,
                    ToolTip = audition
                        ? scenes[i].Name + $"  [{idx + 1}]  ·  em audição — TAKE ativa"
                        : scenes[i].Name + "  [" + (idx + 1) + "]"
                };
                var thumb = new System.Windows.Controls.Image
                {
                    Width = 34,
                    Height = 20,
                    Stretch = Stretch.UniformToFill,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 6, 0)
                };
                _deckThumbs[idx] = thumb;
                var label = new TextBlock
                {
                    Text = $"{idx + 1:D2} {(audition ? "▸ " : "")}{scenes[i].Name}",
                    FontSize = 10,
                    FontWeight = active || audition ? FontWeights.Bold : FontWeights.Normal,
                    Foreground = active ? (Brush)FindResource("Acc") : (Brush)FindResource("Text"),
                    VerticalAlignment = VerticalAlignment.Center
                };
                var cellGrid = new StackPanel { Orientation = Orientation.Horizontal };
                cellGrid.Children.Add(thumb);
                cellGrid.Children.Add(label);
                cell.Content = cellGrid;
                cell.Click += SceneBtn_Click;
                DeckScenePanel.Children.Add(cell);
            }
        }
        RefreshDeckTransUi();
        RefreshXfaderUi(scenes);
        SceneBankText.Text = $"{scenes.Count} scenes · bank {_project.Current.MediaBank.Count}";
        if (_scenes.ActiveSceneIndex >= 0 && _scenes.ActiveSceneIndex < scenes.Count)
        {
            var sc = scenes[_scenes.ActiveSceneIndex];
            VpTagText.Text = $"SCENE {_scenes.ActiveSceneIndex + 1:D2} · {sc.Name.ToUpperInvariant()}";
        }
    }

    private void SceneBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: int idx } && _scenes != null)
        {
            // Arena model: click selects the scene for PREVIEW + edit (audição).
            // The program keeps the active scene until an explicit TAKE.
            _scenes.SetEditingScene(idx);
            _selectedLayerIndex = 0;
            _sceneSig = "";
            _layerSig = "";
            _matrixSig = "";
            _deckFaderSig = "";
            var scenes = _project?.Current.Scenes;
            var name = scenes != null && idx >= 0 && idx < scenes.Count ? scenes[idx].Name : $"#{idx + 1}";
            StatusText.Text = _scenes.PreviewDiverges
                ? $"Status: '{name}' em audição no PREVIEW — TAKE ativa no programa"
                : $"Status: '{name}' no programa";
            RefreshConsoleUi();
        }
    }

    /// <summary>TAKE: activate the auditioned scene on the program output.</summary>
    private void TakeSceneBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_scenes == null) return;
        var idx = _scenes.EditingSceneIndex;
        if (!_scenes.SwitchTo(idx)) return;
        _sceneSig = "";
        _layerSig = "";
        _matrixSig = "";
        _deckFaderSig = "";
        var scenes = _project?.Current.Scenes;
        var name = scenes != null && idx >= 0 && idx < scenes.Count ? scenes[idx].Name : $"#{idx + 1}";
        StatusText.Text = $"Status: TAKE — '{name}' agora no programa";
        RefreshConsoleUi();
    }

    /// <summary>DESCARTAR: drop staged layer drafts; stay in audition.</summary>
    private void DiscardDraftBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_scenes == null) return;
        if (_scenes.DiscardLayerDrafts())
        {
            _layerSig = "";
            _matrixSig = "";
            _deckFaderSig = "";
            StatusText.Text = "Status: rascunhos de layer descartados — cena voltou ao estado commitado";
            RefreshConsoleUi();
        }
    }

    // _selectedLayerIndex indexes the RESOLVED audition/edit list
    // (_scenes.EditingLayers — the scene shown in PREVIEW), which filters
    // invisible layers. Raw SceneData.Layers indices (matrix, transport
    // DataIndex) must be converted through LayerData.Id.
    private void SelectLayerByDataId(string? layerId)
    {
        if (_scenes == null) return;
        if (!string.IsNullOrEmpty(layerId))
        {
            var layers = _scenes.EditingLayers;
            for (var i = 0; i < layers.Count; i++)
            {
                if (layers[i].Data?.Id == layerId)
                {
                    _selectedLayerIndex = i;
                    RefreshLayerOverlays();
                    return;
                }
            }
        }
        _selectedLayerIndex = 0;
        RefreshLayerOverlays();
    }

    // ---- Scene management: add (+), rename (double-click), delete (context menu) ----
    // Cap of 9 matches the keyboard fire range (keys 1-9) and the deck cells.

    private void AddSceneBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_scenes == null || _project == null) return;
        if (_project.Current.Scenes.Count >= 9)
        {
            StatusText.Text = "Status: maximo de 9 cenas (teclas 1-9)";
            return;
        }
        var idx = _scenes.AddScene();
        _scenes.SwitchTo(idx);
        _selectedLayerIndex = 0;
        _sceneSig = "";
        RefreshSceneList();
        StatusText.Text = $"Status: cena {idx + 1} criada";
    }

    // ---- // LAYERS: add/remove de layers na cena ativa ----

    private void LayerAddBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_scenes == null || _project == null) return;
        var layer = _scenes.AddLayer();
        if (layer == null)
        {
            StatusText.Text = "Status: nenhuma cena ativa para receber layer";
            return;
        }
        SelectLayerByDataId(layer.Id);
        _sceneSig = "";
        RefreshLayers();
        RefreshLayerMatrix();
        RefreshMappingContext();
        StatusText.Text = "Status: layer vazia criada — selecione-a e atribua mídia ou shader";
    }

    private void LayerDelBtn_Click(object sender, RoutedEventArgs e) => DeleteSelectedLayer();

    /// <summary>
    /// Remove a layer selecionada da cena em edição — mesmo caminho do
    /// botão "−" do // LAYERS e da tecla Delete/Backspace (guardada contra
    /// foco em TextBox para não apagar texto digitado).
    /// </summary>
    private void DeleteSelectedLayer()
    {
        if (_scenes == null || _project == null) return;
        var resolved = _scenes.EditingLayers;
        if (_selectedLayerIndex < 0 || _selectedLayerIndex >= resolved.Count)
        {
            StatusText.Text = "Status: nenhuma layer selecionada";
            return;
        }
        var layer = resolved[_selectedLayerIndex];
        var name = layer.Data?.Name ?? layer.Source.Uri;
        var r = System.Windows.MessageBox.Show(
            $"Remover a layer \"{name}\" da cena em edição?\nEsta acao nao pode ser desfeita.",
            "Remover layer", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (r != MessageBoxResult.Yes) return;
        if (_scenes.RemoveLayer(layer))
        {
            _selectedLayerIndex = 0;
            _sceneSig = "";
            RefreshLayers();
            RefreshLayerMatrix();
            RefreshMappingContext();
            StatusText.Text = $"Status: layer \"{name}\" removida";
        }
    }

    private void SceneCell_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (sender is Button { Tag: int idx }) BeginSceneRename(idx);
    }

    private ContextMenu BuildSceneContextMenu(int idx)
    {
        var menu = new ContextMenu();
        var rename = new MenuItem { Header = "Renomear" };
        rename.Click += (_, _) => BeginSceneRename(idx);
        var del = new MenuItem { Header = "Excluir cena" };
        del.Click += (_, _) => DeleteScene(idx);
        menu.Items.Add(rename);
        menu.Items.Add(del);
        return menu;
    }

    private void DeleteScene(int idx)
    {
        if (_scenes == null || _project == null) return;
        var scenes = _project.Current.Scenes;
        if (idx < 0 || idx >= scenes.Count) return;
        var name = scenes[idx].Name;
        var r = System.Windows.MessageBox.Show(
            $"Excluir a cena \"{name}\" e todas as suas layers?\nEsta acao nao pode ser desfeita.",
            "Excluir cena", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (r != MessageBoxResult.Yes) return;
        if (_scenes.RemoveScene(idx))
        {
            _selectedLayerIndex = 0;
            _sceneSig = "";
            RefreshSceneList();
            StatusText.Text = $"Status: cena \"{name}\" excluida";
        }
    }

    // Inline rename: swaps the name TextBlock for a TextBox inside the cell
    // grid; Enter/LostFocus commits, Esc cancels. RefreshSceneList rebuilds.
    private void BeginSceneRename(int idx)
    {
        if (SceneListPanel == null || idx < 0 || idx >= SceneListPanel.Children.Count) return;
        if (SceneListPanel.Children[idx] is not Button btn || btn.Content is not Grid grid) return;
        if (grid.Children.Count < 4 || grid.Children[3] is not TextBlock nameBlock) return;

        var tb = new System.Windows.Controls.TextBox
        {
            Text = nameBlock.Text,
            FontSize = nameBlock.FontSize,
            FontWeight = nameBlock.FontWeight,
            Foreground = nameBlock.Foreground,
            Background = new SolidColorBrush(Color.FromRgb(0x16, 0x1B, 0x24)),
            BorderThickness = new Thickness(0),
            Padding = new Thickness(2, 0, 2, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = nameBlock.Margin
        };
        var col = Grid.GetColumn(nameBlock);
        grid.Children.Remove(nameBlock);
        Grid.SetColumn(tb, col);
        grid.Children.Add(tb);
        tb.Focus();
        tb.SelectAll();

        var done = false;
        void Finish(bool commit)
        {
            if (done) return;
            done = true;
            if (commit && _scenes != null) _scenes.RenameScene(idx, tb.Text);
            _sceneSig = "";
            RefreshSceneList();
        }
        tb.KeyDown += (_, ev) =>
        {
            if (ev.Key == System.Windows.Input.Key.Enter) { Finish(true); ev.Handled = true; }
            else if (ev.Key == System.Windows.Input.Key.Escape) { Finish(false); ev.Handled = true; }
        };
        tb.LostFocus += (_, _) => Finish(true);
    }

    // ---- DECK strip: transition mode + duration (persisted via Settings.TransitionMs) ----

    private bool _deckUiSuspend;
    private readonly Dictionary<int, System.Windows.Controls.Image> _deckThumbs = new();
    private readonly Dictionary<int, System.Windows.Controls.Image> _sceneThumbs = new();

    // RenderModule fires this on the UI thread (CompositionTarget.Rendering).
    private void OnSceneThumbnailReady(int index, byte[] bgra, int w, int h)
    {
        var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, bgra, w * 4);
        bmp.Freeze();
        if (_deckThumbs.TryGetValue(index, out var deckImg)) deckImg.Source = bmp;
        if (_sceneThumbs.TryGetValue(index, out var sceneImg)) sceneImg.Source = bmp;
    }

    private void DeckCutBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_scenes == null) return;
        _deckUiSuspend = true;
        _scenes.SetTransitionMs(0);
        if (DeckTransSlider != null) DeckTransSlider.Value = 0;
        _deckUiSuspend = false;
        RefreshDeckTransUi();
    }

    private void DeckFadeBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_scenes == null) return;
        var ms = Math.Max(50, (int)Math.Round(DeckTransSlider?.Value ?? 200));
        _deckUiSuspend = true;
        _scenes.SetTransitionKind("fade");
        _scenes.SetTransitionMs(ms);
        if (DeckTransSlider != null) DeckTransSlider.Value = ms;
        _deckUiSuspend = false;
        RefreshDeckTransUi();
    }

    private void DeckWipeBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_scenes == null) return;
        var ms = Math.Max(50, (int)Math.Round(DeckTransSlider?.Value ?? 200));
        _deckUiSuspend = true;
        _scenes.SetTransitionKind("wipe");
        _scenes.SetTransitionMs(ms);
        if (DeckTransSlider != null) DeckTransSlider.Value = ms;
        _deckUiSuspend = false;
        RefreshDeckTransUi();
    }

    private void DeckTransSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_deckUiSuspend || _scenes == null || DeckTransVal == null) return;
        _scenes.SetTransitionMs((int)Math.Round(e.NewValue));
        DeckTransVal.Text = $"{(int)Math.Round(e.NewValue)}ms";
        RefreshDeckTransUi();
    }

    private void DeckMasterSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_render == null || DeckMasterVal == null) return;
        _render.MasterDimmer = (float)e.NewValue;
        DeckMasterVal.Text = $"{(int)Math.Round(e.NewValue * 100)}%";
    }

    // ---- DECK row 2: A/B crossfader (manual blend between two scenes) ----

    private bool _xfaderUiSuspend;

    private void RefreshXfaderUi(IReadOnlyList<SceneData> scenes)
    {
        if (DeckXfaderA == null || _scenes == null) return;
        _xfaderUiSuspend = true;
        try
        {
            FillXfaderCombo(DeckXfaderA, scenes, _scenes.CrossfaderSceneA);
            FillXfaderCombo(DeckXfaderB, scenes, _scenes.CrossfaderSceneB);
            var pos = _scenes.CrossfaderPosition;
            if (DeckXfaderSlider != null) DeckXfaderSlider.Value = pos;
            if (DeckXfaderVal != null)
                DeckXfaderVal.Text = pos >= 0.999 ? "B" : pos <= 0.001 ? "A" : $"{pos * 100:F0}%";
        }
        finally { _xfaderUiSuspend = false; }
    }

    private static void FillXfaderCombo(System.Windows.Controls.ComboBox combo, IReadOnlyList<SceneData> scenes, int select)
    {
        combo.Items.Clear();
        for (var i = 0; i < scenes.Count; i++)
        {
            combo.Items.Add(new ComboBoxItem
            {
                Content = $"{i + 1:D2} {scenes[i].Name}",
                Tag = i
            });
        }
        combo.SelectedIndex = select >= 0 && select < scenes.Count ? select : 0;
    }

    private int XfaderSlotFromCombo(System.Windows.Controls.ComboBox combo)
    {
        if (combo.SelectedItem is ComboBoxItem { Tag: int idx }) return idx;
        return combo.SelectedIndex >= 0 ? combo.SelectedIndex : -1;
    }

    private void DeckXfaderA_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_xfaderUiSuspend || _scenes == null) return;
        _scenes.SetCrossfaderSlotA(XfaderSlotFromCombo(DeckXfaderA));
    }

    private void DeckXfaderB_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_xfaderUiSuspend || _scenes == null) return;
        _scenes.SetCrossfaderSlotB(XfaderSlotFromCombo(DeckXfaderB));
    }

    private void DeckXfaderSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_xfaderUiSuspend || _scenes == null) return;
        _scenes.SetCrossfaderPosition(e.NewValue);
        if (DeckXfaderVal != null)
            DeckXfaderVal.Text = e.NewValue >= 0.999 ? "B" : e.NewValue <= 0.001 ? "A" : $"{e.NewValue * 100:F0}%";
    }

    private void DeckXfaderOff_Click(object sender, RoutedEventArgs e)
    {
        if (_scenes == null) return;
        _scenes.ClearCrossfader();
        if (_project?.Current.Scenes is { } scenes) RefreshXfaderUi(scenes);
    }

    // ---- DECK row 3: per-layer opacity faders (active scene) ----
    // Structure rebuilds only when the layer set changes; values sync every
    // RefreshLayers tick under _uiSync so external edits (inspector, MIDI,
    // cinema cues) are reflected without fighting an in-progress drag.

    private string _deckFaderSig = "";
    private readonly List<Slider> _deckFaders = new();
    private readonly List<TextBlock> _deckFaderVals = new();

    private void RefreshDeckFaders()
    {
        if (DeckLayerRow == null || DeckLayerPanel == null || _scenes == null) return;
        var layers = _scenes.EditingLayers;
        var sig = $"{_scenes.EditingSceneIndex}|{layers.Count}|" + string.Join(',',
            layers.Select(l => l.Data?.Name ?? l.Source.Uri));
        if (sig != _deckFaderSig)
        {
            _deckFaderSig = sig;
            DeckLayerPanel.Children.Clear();
            _deckFaders.Clear();
            _deckFaderVals.Clear();
            var i = 0;
            foreach (var layer in layers)
            {
                var li = i;
                var data = layer.Data;
                var uri = data?.MediaUri ?? layer.Source.Uri;
                var name = data?.Name ?? System.IO.Path.GetFileName(uri);
                if (name.Length > 14) name = name[..14];
                var strip = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Margin = new Thickness(0, 0, 12, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                strip.Children.Add(new TextBlock
                {
                    Text = $"L{li + 1} {name}",
                    FontSize = 8,
                    Foreground = (Brush)FindResource("Muted"),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 5, 0),
                    ToolTip = uri
                });
                var slider = new Slider
                {
                    Style = (Style)FindResource("ThinSlider"),
                    Width = 80,
                    Minimum = 0,
                    Maximum = 1,
                    Value = layer.Opacity,
                    VerticalAlignment = VerticalAlignment.Center,
                    Tag = li,
                    ToolTip = $"Opacidade da layer L{li + 1} no deck (mesmo controle do inspector)"
                };
                slider.ValueChanged += DeckLayerSlider_ValueChanged;
                slider.PreviewMouseLeftButtonDown += (_, _) =>
                {
                    _selectedLayerIndex = li;
                    RefreshMappingContext();
                    RefreshLayerOverlays();
                };
                var val = new TextBlock
                {
                    Text = $"{layer.Opacity * 100:F0}%",
                    Style = (Style)FindResource("Mono"),
                    FontSize = 8,
                    Foreground = (Brush)FindResource("Muted"),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(4, 0, 0, 0),
                    Width = 30
                };
                strip.Children.Add(slider);
                strip.Children.Add(val);
                DeckLayerPanel.Children.Add(strip);
                _deckFaders.Add(slider);
                _deckFaderVals.Add(val);
                i++;
            }
            DeckLayerRow.Visibility = layers.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        _uiSync = true;
        try
        {
            for (var i = 0; i < _deckFaders.Count && i < layers.Count; i++)
            {
                var op = layers[i].Opacity;
                if (Math.Abs(_deckFaders[i].Value - op) > 0.001) _deckFaders[i].Value = op;
                _deckFaderVals[i].Text = $"{op * 100:F0}%";
            }
        }
        finally { _uiSync = false; }
    }

    private void DeckLayerSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_uiSync || _scenes == null || _project == null) return;
        if (sender is not Slider { Tag: int idx }) return;
        var sl = _scenes.EditingLayers.ElementAtOrDefault(idx);
        if (sl == null) return;
        if (_scenes.SetLayerOpacity(sl, e.NewValue))
        {
            _project.MarkDirty("layer-opacity");
            if (idx < _deckFaderVals.Count)
                _deckFaderVals[idx].Text = $"{e.NewValue * 100:F0}%";
        }
    }

    private void RefreshDeckTransUi()
    {
        if (DeckCutBtn == null || _scenes == null) return;
        var ms = _scenes.TransitionMs;
        var trans = ms > 0;
        var wipe = trans && _scenes.TransitionKind == "wipe";
        var seg = (Style)FindResource("SegBtn");
        var segOn = (Style)FindResource("SegBtnOn");
        DeckCutBtn.Style = trans ? seg : segOn;
        DeckFadeBtn.Style = trans && !wipe ? segOn : seg;
        if (DeckWipeBtn != null) DeckWipeBtn.Style = wipe ? segOn : seg;
        _deckUiSuspend = true;
        if (DeckTransSlider != null)
        {
            var shown = Math.Clamp(ms, 0, (int)DeckTransSlider.Maximum);
            if (Math.Abs(DeckTransSlider.Value - shown) > 0.5) DeckTransSlider.Value = shown;
        }
        if (DeckTransVal != null) DeckTransVal.Text = $"{ms}ms";
        _deckUiSuspend = false;
    }

    private sealed class MatrixCellSelection
    {
        public int SceneIndex { get; init; }
        public int LayerIndex { get; init; }
    }

    private void MatrixCell_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: MatrixCellSelection selection } || _scenes == null) return;
        // Matrix click auditions the scene (preview + edit target); TAKE is
        // the separate gesture that activates it on the program.
        _scenes.SetEditingScene(selection.SceneIndex);
        // Matrix LayerIndex is a RAW SceneData.Layers slot; convert to the
        // resolved index via LayerData.Id (filtered layers shift positions).
        var rawLayer = _project?.Current.Scenes.ElementAtOrDefault(selection.SceneIndex)
            ?.Layers.ElementAtOrDefault(selection.LayerIndex);
        SelectLayerByDataId(rawLayer?.Id);
        _sceneSig = "";
        _layerSig = "";
        _matrixSig = "";
        _deckFaderSig = "";
        StatusText.Text = $"Status: cena {selection.SceneIndex + 1:D2} em audição — TAKE ativa";
        RefreshConsoleUi();
    }

    /// <summary>
    /// I2 — column trigger: clicking a matrix column header fires the whole
    /// "look" (all layers of that scene) straight to the program, same TAKE
    /// path as the number keys. Cell clicks still audition; scene list/deck
    /// keep audition semantics.
    /// </summary>
    private void MatrixColumnHeader_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: int idx } || _scenes == null) return;
        if (!_scenes.SwitchTo(idx)) return;
        _sceneSig = "";
        _layerSig = "";
        _matrixSig = "";
        _deckFaderSig = "";
        var scenes = _project?.Current.Scenes;
        var name = scenes != null && idx >= 0 && idx < scenes.Count ? scenes[idx].Name : $"#{idx + 1}";
        StatusText.Text = $"Status: TAKE — '{name}' agora no programa";
        RefreshConsoleUi();
    }

    private void RefreshMappingContext()
    {
        if (_project == null || _scenes == null) return;
        var scenes = _project.Current.Scenes;
        var sceneIndex = _scenes.EditingSceneIndex;
        var scene = sceneIndex >= 0 && sceneIndex < scenes.Count ? scenes[sceneIndex] : null;
        if (scene == null)
        {
            MappingSelectionText.Text = "Layer -- · Surface -- · Slice --";
            SurfaceSelectionPanel.Children.Clear();
            ScreenSelectionPanel.Children.Clear();
            SliceSelectionPanel.Children.Clear();
            if (LayerOpacitySlider != null) LayerOpacitySlider.IsEnabled = false;
            if (LayerOpacityText != null) LayerOpacityText.Text = "--";
            if (LayerRectXSlider != null) LayerRectXSlider.IsEnabled = false;
            if (LayerRectYSlider != null) LayerRectYSlider.IsEnabled = false;
            if (LayerRectWSlider != null) LayerRectWSlider.IsEnabled = false;
            if (LayerRectHSlider != null) LayerRectHSlider.IsEnabled = false;
            if (LayerRectText != null) LayerRectText.Text = "--";
            RefreshMappingRoute();
            return;
        }

        var resolvedLayers = _scenes.EditingLayers;
        if (resolvedLayers.Count == 0) _selectedLayerIndex = 0;
        else _selectedLayerIndex = Math.Clamp(_selectedLayerIndex, 0, resolvedLayers.Count - 1);
        RestorePersistedMappingRoute(resolvedLayers.ElementAtOrDefault(_selectedLayerIndex)?.Data);

        SurfaceSelectionPanel.Children.Clear();
        if (_mapping != null && _mapping.Surfaces.Count > 0)
        {
            for (var index = 0; index < _mapping.Surfaces.Count; index++)
            {
                var surface = _mapping.Surfaces[index];
                var button = new Button
                {
                    Content = (index + 1).ToString("D2"),
                    Width = 34,
                    Height = 20,
                    Padding = new Thickness(0),
                    Margin = new Thickness(1),
                    Tag = index,
                    ToolTip = surface.Name,
                    Style = (Style)FindResource(index == _mapping.SelectedIndex ? "SegBtnOn" : "SegBtn")
                };
                button.Click += SurfaceSelectionBtn_Click;
                SurfaceSelectionPanel.Children.Add(button);
            }
        }
        else
        {
            SurfaceSelectionPanel.Children.Add(new TextBlock
            {
                Text = "sem surfaces",
                Style = (Style)FindResource("Mono"),
                FontSize = 8,
                Foreground = (Brush)FindResource("Faint")
            });
        }

        ScreenSelectionPanel.Children.Clear();
        var screens = _advancedOutput?.Settings.Screens;
        if (screens is { Count: > 0 })
        {
            for (var index = 0; index < screens.Count; index++)
            {
                var button = new Button
                {
                    Content = (index + 1).ToString("D2"),
                    Width = 34,
                    Height = 20,
                    Padding = new Thickness(0),
                    Margin = new Thickness(1),
                    Tag = index,
                    ToolTip = $"{screens[index].Name} · {screens[index].Width}×{screens[index].Height} · {screens[index].Slices.Count} slice(s)",
                    Style = (Style)FindResource(index == _advancedOutput!.SelectedScreenIndex ? "SegBtnOn" : "SegBtn")
                };
                button.Click += ScreenSelectionBtn_Click;
                ScreenSelectionPanel.Children.Add(button);
            }
        }
        else
        {
            ScreenSelectionPanel.Children.Add(new TextBlock
            {
                Text = "sem telas",
                Style = (Style)FindResource("Mono"),
                FontSize = 8,
                Foreground = (Brush)FindResource("Faint")
            });
        }

        SliceSelectionPanel.Children.Clear();
        var slices = _advancedOutput?.SelectedScreen?.Slices;
        if (slices is { Count: > 0 })
        {
            for (var index = 0; index < slices.Count; index++)
            {
                var button = new Button
                {
                    Content = (index + 1).ToString("D2"),
                    Width = 34,
                    Height = 20,
                    Padding = new Thickness(0),
                    Margin = new Thickness(1),
                    Tag = index,
                    ToolTip = slices[index].Name,
                    Style = (Style)FindResource(index == _advancedOutput!.SelectedSliceIndex ? "SegBtnOn" : "SegBtn")
                };
                button.Click += SliceSelectionBtn_Click;
                SliceSelectionPanel.Children.Add(button);
            }
        }
        else
        {
            SliceSelectionPanel.Children.Add(new TextBlock
            {
                Text = "sem slices",
                Style = (Style)FindResource("Mono"),
                FontSize = 8,
                Foreground = (Brush)FindResource("Faint")
            });
        }

        var editLayers = _scenes?.EditingLayers;
        var layerName = editLayers is { Count: > 0 }
            ? (editLayers[_selectedLayerIndex].Data?.Name ?? "--")
            : "--";
        var surfaceName = _mapping?.Surfaces.ElementAtOrDefault(_mapping.SelectedIndex)?.Name ?? "--";
        var sliceName = _advancedOutput?.SelectedSlice?.Name ?? "--";
        var noSurfaces = _mapping == null || _mapping.Surfaces.Count == 0;
        MappingSelectionText.Text = $"L{_selectedLayerIndex + 1:D2} {layerName} · {surfaceName} · {sliceName}" +
            (noSurfaces ? "  ·  sem surfaces — M para mapear" : "");
        RefreshMappingRoute();
        RefreshMappingInspector();
    }

    private string _sliceSourceSig = "";

    /// <summary>
    /// Fills the SLICE SOURCE combo: PROGRAM (scene feed through the UV
    /// lookup) plus one entry per mapping surface (independent media source).
    /// Rebuilt only when the surface list or selected slice changes — this
    /// runs inside RefreshMappingInspector which fires on every slider tick.
    /// </summary>
    private void PopulateSliceSourceCombo(AdvancedSliceData? slice)
    {
        var surfaces = _mapping?.Surfaces ?? (IReadOnlyList<SurfaceData>)Array.Empty<SurfaceData>();
        var sig = string.Join("|", surfaces.Select(s => s.Id + ":" + s.Name)) +
                  "##" + (slice?.Id ?? "-") + "##" + (_advancedOutput?.SelectedSliceIndex.ToString() ?? "-");
        if (sig == _sliceSourceSig) return;
        _sliceSourceSig = sig;

        SliceSourceCombo.Items.Clear();
        SliceSourceCombo.Items.Add(new ComboBoxItem { Content = "PROGRAM — feed da cena", Tag = "program" });
        foreach (var surface in surfaces)
            SliceSourceCombo.Items.Add(new ComboBoxItem { Content = $"SURFACE — {surface.Name}", Tag = surface.Id });

        var selected = 0;
        if (AdvancedOutputModule.SliceUsesIndependentSource(slice) &&
            !string.IsNullOrEmpty(slice?.SourceSurfaceId))
        {
            for (var i = 0; i < surfaces.Count; i++)
            {
                if (surfaces[i].Id != slice!.SourceSurfaceId) continue;
                selected = i + 1;
                break;
            }
        }
        SliceSourceCombo.SelectedIndex = selected;
    }

    private void SliceSourceCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_uiSync || _advancedOutput?.SelectedSlice is not { } slice) return;
        if (SliceSourceCombo.SelectedItem is not ComboBoxItem { Tag: string tag }) return;
        _advancedOutput.SetSliceSource(slice,
            tag == "program" ? "program" : "surface",
            tag == "program" ? null : tag);
        RefreshMappingContext();
        if (AdvancedOutputOverlay.Visibility == Visibility.Visible) RefreshAdvancedOutputOverlay();
    }

    private void RefreshMappingInspector()
    {
        var surface = _mapping?.Surfaces.ElementAtOrDefault(_mapping.SelectedIndex);
        var slice = _advancedOutput?.SelectedSlice;
        var hasSurface = surface != null;
        var hasSlice = slice != null;

        // When the UV remap feed is the scene program, surface feeds are
        // bypassed entirely — disable their controls instead of letting the
        // user drag dead sliders.
        var remapFeedActive = _advancedOutput is { Enabled: true, UseUvRemap: true, HasRenderableSlices: true }
            && _mapping != null && (_scenes?.Layers.Count ?? 0) > 0;
        var surfaceEffective = hasSurface && !remapFeedActive;

        var layerData = _scenes?.EditingLayers.ElementAtOrDefault(_selectedLayerIndex)?.Data;
        var hasLayer = layerData != null;

        if (LayerShaderCombo.Items.Count == 0)
        {
            LayerShaderCombo.Items.Add(new ComboBoxItem { Content = "— mídia —", Tag = "" });
            foreach (var m in GenerativeModule.Modes)
                LayerShaderCombo.Items.Add(new ComboBoxItem { Content = $"gen: {m}", Tag = m });
        }
        if (LayerFitCombo.Items.Count == 0)
        {
            LayerFitCombo.Items.Add(new ComboBoxItem { Content = "auto (global)", Tag = "" });
            LayerFitCombo.Items.Add(new ComboBoxItem { Content = "fit — letterbox", Tag = "fit" });
            LayerFitCombo.Items.Add(new ComboBoxItem { Content = "cover — preenche", Tag = "cover" });
            LayerFitCombo.Items.Add(new ComboBoxItem { Content = "stretch — estica", Tag = "stretch" });
        }

        _uiSync = true;
        try
        {
            LayerOpacitySlider.IsEnabled = hasLayer;
            LayerOpacitySlider.Value = layerData?.Opacity ?? 1.0;
            LayerOpacityText.Text = hasLayer ? $"{layerData!.Opacity:0%}" : "--";

            LayerShaderCombo.IsEnabled = hasLayer;
            var shaderIndex = 0;
            if (!string.IsNullOrEmpty(layerData?.GenMode))
            {
                var normalized = GenerativeModule.NormalizeModeName(layerData!.GenMode);
                for (var i = 1; i < LayerShaderCombo.Items.Count; i++)
                {
                    if (string.Equals((LayerShaderCombo.Items[i] as ComboBoxItem)?.Tag as string,
                            normalized, StringComparison.Ordinal))
                    {
                        shaderIndex = i;
                        break;
                    }
                }
            }
            LayerShaderCombo.SelectedIndex = shaderIndex;

            LayerFitCombo.IsEnabled = hasLayer;
            var fitTag = LayerData.NormalizeFitMode(layerData?.FitMode) ?? "";
            for (var i = 0; i < LayerFitCombo.Items.Count; i++)
                if (string.Equals((LayerFitCombo.Items[i] as ComboBoxItem)?.Tag as string,
                        fitTag, StringComparison.Ordinal))
                {
                    LayerFitCombo.SelectedIndex = i;
                    break;
                }

            var rectEnabled = hasLayer;
            LayerRectXSlider.IsEnabled = rectEnabled;
            LayerRectYSlider.IsEnabled = rectEnabled;
            LayerRectWSlider.IsEnabled = rectEnabled;
            LayerRectHSlider.IsEnabled = rectEnabled;
            if (hasLayer)
            {
                LayerRectXSlider.Value = layerData!.RectX;
                LayerRectYSlider.Value = layerData.RectY;
                LayerRectWSlider.Value = layerData.RectW;
                LayerRectHSlider.Value = layerData.RectH;
                LayerRectText.Text = $"x{layerData.RectX:0%} y{layerData.RectY:0%} · {layerData.RectW:0%}×{layerData.RectH:0%}";
            }
            else LayerRectText.Text = "--";
            PositionLayerXYDot();

            SurfaceOpacitySlider.IsEnabled = surfaceEffective;
            SurfaceVisibleBtn.IsEnabled = surfaceEffective;
            SurfaceMaskBtn.IsEnabled = surfaceEffective;
            SurfaceOpacitySlider.Value = surface?.Opacity ?? 0;
            SurfaceOpacityText.Text = hasSurface ? $"{surface!.Opacity:0%}" : "--";
            SurfaceVisibleBtn.Style = (Style)FindResource(hasSurface && surface!.Visible ? "SegBtnOn" : "SegBtn");
            SurfaceMaskBtn.Style = (Style)FindResource(hasSurface && !string.Equals(surface!.MaskMode, "none", StringComparison.OrdinalIgnoreCase)
                ? "SegBtnOn" : "SegBtn");

            SliceOpacitySlider.IsEnabled = hasSlice;
            SliceVisibleBtn.IsEnabled = hasSlice;
            SliceMaskBtn.IsEnabled = hasSlice;
            InputModeBtn.IsEnabled = hasSlice;
            OutputModeBtn.IsEnabled = hasSlice;
            GridColumnsSlider.IsEnabled = hasSlice;
            GridRowsSlider.IsEnabled = hasSlice;
            MeshSmoothBtn.IsEnabled = hasSlice;
            var maskOn = hasSlice && slice!.Mask?.Enabled == true && slice.Mask.Polygon is { Count: >= 3 };
            var maskCount = slice?.Mask?.Polygon?.Count ?? 0;
            MaskAddBtn.IsEnabled = maskOn;
            MaskDelBtn.IsEnabled = maskOn && maskCount > 3;
            MaskFeatherSlider.IsEnabled = hasSlice;
            MaskFeatherSlider.Value = slice?.Mask?.Feather ?? 0.02;
            MaskFeatherText.Text = hasSlice ? $"{slice!.Mask?.Feather ?? 0.02:0%}" : "--";
            SliceSourceCombo.IsEnabled = hasSlice;
            PopulateSliceSourceCombo(slice);
            SliceOpacitySlider.Value = slice?.Opacity ?? 0;
            SliceOpacityText.Text = hasSlice ? $"{slice!.Opacity:0%}" : "--";
            GridColumnsSlider.Value = slice?.OutputMesh?.Columns ?? 2;
            GridRowsSlider.Value = slice?.OutputMesh?.Rows ?? 2;
            GridMeshText.Text = hasSlice ? $"{slice!.OutputMesh?.Columns ?? 2} × {slice.OutputMesh?.Rows ?? 2}" : "-- × --";
            SliceVisibleBtn.Style = (Style)FindResource(hasSlice && slice!.Visible ? "SegBtnOn" : "SegBtn");
            SliceMaskBtn.Style = (Style)FindResource(hasSlice && slice!.Mask?.Enabled == true ? "SegBtnOn" : "SegBtn");
            InputModeBtn.Style = (Style)FindResource(hasSlice && _advancedOutput!.EditorMode == AdvancedOutputEditorMode.InputSelection
                ? "SegBtnOn" : "SegBtn");
            OutputModeBtn.Style = (Style)FindResource(hasSlice && _advancedOutput!.EditorMode == AdvancedOutputEditorMode.OutputTransformation
                ? "SegBtnOn" : "SegBtn");
            MeshSmoothBtn.Style = (Style)FindResource(hasSlice && slice!.OutputMesh?.Smooth == true
                ? "SegBtnOn" : "SegBtn");

            ScreenAddBtn.IsEnabled = _advancedOutput != null;
            ScreenDelBtn.IsEnabled = (_advancedOutput?.Settings.Screens.Count ?? 0) > 0;
            SliceAddBtn.IsEnabled = _advancedOutput != null;
            SliceDelBtn.IsEnabled = hasSlice;

            var cc = slice?.ColorCorrection;
            CcBrightnessSlider.IsEnabled = hasSlice;
            CcContrastSlider.IsEnabled = hasSlice;
            CcRedSlider.IsEnabled = hasSlice;
            CcGreenSlider.IsEnabled = hasSlice;
            CcBlueSlider.IsEnabled = hasSlice;
            CcBrightnessSlider.Value = cc?.Brightness ?? 1.0;
            CcContrastSlider.Value = cc?.Contrast ?? 1.0;
            CcRedSlider.Value = cc?.Red ?? 1.0;
            CcGreenSlider.Value = cc?.Green ?? 1.0;
            CcBlueSlider.Value = cc?.Blue ?? 1.0;
        }
        finally
        {
            _uiSync = false;
        }
    }

    private void LayerShaderCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_uiSync || _scenes == null || _project == null) return;
        var sl = _scenes.EditingLayers.ElementAtOrDefault(_selectedLayerIndex);
        if (sl == null) return;
        var mode = (LayerShaderCombo.SelectedItem as ComboBoxItem)?.Tag as string;
        if (!_scenes.SetLayerGenMode(sl, string.IsNullOrEmpty(mode) ? null : mode)) return;
        _project.MarkDirty("layer-gen-mode");
        _layerSig = "";
        RefreshLayers();
        StatusText.Text = string.IsNullOrEmpty(mode)
            ? "Status: shader da layer removido — volta a exibir a mídia"
            : $"Status: layer com shader '{GenerativeModule.NormalizeModeName(mode)}'";
    }

    private void LayerFitCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_uiSync || _scenes == null || _project == null) return;
        var sl = _scenes.EditingLayers.ElementAtOrDefault(_selectedLayerIndex);
        if (sl == null) return;
        var mode = (LayerFitCombo.SelectedItem as ComboBoxItem)?.Tag as string;
        if (!_scenes.SetLayerFitMode(sl, string.IsNullOrEmpty(mode) ? null : mode)) return;
        _project.MarkDirty("layer-fit-mode");
        _layerSig = "";
        RefreshLayers();
        StatusText.Text = string.IsNullOrEmpty(mode)
            ? "Status: layer fit = auto (herda o modo global)"
            : $"Status: layer fit = {mode}";
    }

    private void MappingInspectorSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_uiSync || _project == null || sender is not Slider { Tag: string target }) return;
        if (target == "layer-opacity" && _scenes != null && _project != null)
        {
            var sl = _scenes.EditingLayers.ElementAtOrDefault(_selectedLayerIndex);
            if (sl != null && _scenes.SetLayerOpacity(sl, e.NewValue))
                _project.MarkDirty("layer-opacity");
        }
        else if (target is "layer-rect-x" or "layer-rect-y" or "layer-rect-w" or "layer-rect-h" && _scenes != null)
        {
            var sl = _scenes.EditingLayers.ElementAtOrDefault(_selectedLayerIndex);
            var layer = sl?.Data;
            if (sl != null && layer != null)
            {
                var x = target == "layer-rect-x" ? e.NewValue : layer.RectX;
                var y = target == "layer-rect-y" ? e.NewValue : layer.RectY;
                var w = target == "layer-rect-w" ? e.NewValue : layer.RectW;
                var h = target == "layer-rect-h" ? e.NewValue : layer.RectH;
                if (_scenes.SetLayerRect(sl, x, y, w, h))
                {
                    _project!.MarkDirty("layer-rect");
                    RefreshLayerOverlays();
                }
            }
        }
        else if (target == "surface-opacity" && _mapping != null)
            _mapping.SetOpacity(_mapping.SelectedIndex, e.NewValue);
        else if (target == "slice-opacity" && _advancedOutput?.SelectedSlice is { } slice)
            _advancedOutput.SetSliceOpacity(slice, e.NewValue);
        else if (target == "mask-feather" && _advancedOutput?.SelectedSlice is { Mask: not null } maskSlice)
            _advancedOutput.SetSliceMaskFeather(maskSlice, e.NewValue);
        else if (target.StartsWith("cc-", StringComparison.Ordinal) && _advancedOutput?.SelectedSlice is { } ccSlice)
            _advancedOutput.SetSliceColorCorrection(ccSlice, target[3..], e.NewValue);
        else if (target is "grid-columns" or "grid-rows" && _advancedOutput?.SelectedSlice is { } meshSlice)
        {
            var columns = target == "grid-columns"
                ? (int)Math.Round(e.NewValue)
                : meshSlice.OutputMesh?.Columns ?? 2;
            var rows = target == "grid-rows"
                ? (int)Math.Round(e.NewValue)
                : meshSlice.OutputMesh?.Rows ?? 2;
            _advancedOutput.SetMeshGrid(meshSlice, columns, rows);
        }
        RefreshMappingContext();
    }

    // ---- LAYER XY pad: 2D position of the selected layer's rect (center-mapped) ----

    private bool _xyPadDragging;

    private SceneLayer? SelectedSceneLayer() =>
        _scenes?.EditingLayers.ElementAtOrDefault(_selectedLayerIndex);

    private LayerData? SelectedLayerData() => SelectedSceneLayer()?.Data;

    private void PositionLayerXYDot()
    {
        if (LayerXYDot == null || LayerXYPad == null) return;
        var layer = SelectedLayerData();
        if (layer == null || LayerXYPad.ActualWidth <= 0 || LayerXYPad.ActualHeight <= 0)
        {
            LayerXYDot.Opacity = 0;
            return;
        }
        LayerXYDot.Opacity = 1;
        var cx = (layer.RectX + layer.RectW * 0.5) * LayerXYPad.ActualWidth;
        var cy = (layer.RectY + layer.RectH * 0.5) * LayerXYPad.ActualHeight;
        LayerXYDot.Margin = new Thickness(cx - 4.5, cy - 4.5, 0, 0);
    }

    private void LayerXYPad_Down(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        _xyPadDragging = true;
        LayerXYPad.CaptureMouse();
        ApplyLayerXYPad(e.GetPosition(LayerXYPad));
    }

    private void LayerXYPad_Move(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (_xyPadDragging) ApplyLayerXYPad(e.GetPosition(LayerXYPad));
    }

    private void LayerXYPad_Up(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        _xyPadDragging = false;
        LayerXYPad.ReleaseMouseCapture();
    }

    private void ApplyLayerXYPad(System.Windows.Point pos)
    {
        if (_scenes == null || _project == null || LayerXYPad.ActualWidth <= 0 || LayerXYPad.ActualHeight <= 0) return;
        var sl = SelectedSceneLayer();
        var layer = sl?.Data;
        if (sl == null || layer == null) return;
        var px = Math.Clamp(pos.X / LayerXYPad.ActualWidth, 0.0, 1.0);
        var py = Math.Clamp(pos.Y / LayerXYPad.ActualHeight, 0.0, 1.0);
        var w = layer.RectW;
        var h = layer.RectH;
        var x = Math.Clamp(px - w * 0.5, 0.0, 1.0 - w);
        var y = Math.Clamp(py - h * 0.5, 0.0, 1.0 - h);
        if (_scenes.SetLayerRect(sl, x, y, w, h))
        {
            _project.MarkDirty("layer-rect");
            PositionLayerXYDot();
            RefreshMappingContext();
        }
    }

    private void MappingInspectorBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string target }) return;
        var surface = _mapping?.Surfaces.ElementAtOrDefault(_mapping.SelectedIndex);
        var slice = _advancedOutput?.SelectedSlice;
        switch (target)
        {
            case "surface-visible" when surface != null && _mapping != null:
                _mapping.SetVisible(_mapping.SelectedIndex, !surface.Visible);
                break;
            case "surface-mask" when surface != null && _mapping != null:
                var nextMask = surface.MaskMode switch
                {
                    "none" => "rect",
                    "rect" => "ellipse",
                    "ellipse" => "none",
                    _ => "rect"
                };
                _mapping.SetMaskMode(_mapping.SelectedIndex, nextMask);
                break;
            case "slice-visible" when slice != null && _advancedOutput != null:
                _advancedOutput.SetSliceVisible(slice, !slice.Visible);
                break;
            case "slice-mask" when slice != null && _advancedOutput != null:
                _advancedOutput.SetSliceMaskEnabled(slice, !(slice.Mask?.Enabled == true));
                break;
            case "input-mode" when _advancedOutput != null:
                _advancedOutput.EditorMode = AdvancedOutputEditorMode.InputSelection;
                ToggleAdvancedOutputOverlay(true);
                break;
            case "output-mode" when _advancedOutput != null:
                _advancedOutput.EditorMode = AdvancedOutputEditorMode.OutputTransformation;
                ToggleAdvancedOutputOverlay(true);
                break;
            case "mesh-smooth" when slice != null && _advancedOutput != null:
                _advancedOutput.SetMeshSmooth(slice, !(slice.OutputMesh?.Smooth == true));
                ToggleAdvancedOutputOverlay(true);
                break;
            case "mask-add" when slice?.Mask?.Polygon is { Count: >= 3 } poly && _advancedOutput != null:
            {
                // Insert the midpoint of the longest edge — deterministic and
                // usually exactly where the operator wants more resolution.
                var bestLen = -1.0;
                var bestIndex = 0;
                for (var i = 0; i < poly.Count; i++)
                {
                    var a = poly[i];
                    var b = poly[(i + 1) % poly.Count];
                    var len = (b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y);
                    if (len > bestLen) { bestLen = len; bestIndex = i; }
                }
                var a2 = poly[bestIndex];
                var b2 = poly[(bestIndex + 1) % poly.Count];
                _advancedOutput.InsertSliceMaskPoint(slice, bestIndex + 1,
                    (a2.X + b2.X) * 0.5, (a2.Y + b2.Y) * 0.5);
                break;
            }
            case "mask-del" when slice?.Mask?.Polygon is { Count: > 3 } && _advancedOutput != null:
            {
                var index = _selectedMaskPoint >= 0 && _selectedMaskPoint < slice.Mask.Polygon.Count
                    ? _selectedMaskPoint
                    : slice.Mask.Polygon.Count - 1;
                _advancedOutput.RemoveSliceMaskPoint(slice, index);
                _selectedMaskPoint = -1;
                break;
            }
        }
        RefreshMappingContext();
    }

    private void RestorePersistedMappingRoute(LayerData? layer)
    {
        if (layer == null || _project == null) return;
        var route = _project.Current.MappingRoutes.FirstOrDefault(item => item.LayerId == layer.Id);
        if (route == null) return;

        if (_mapping != null && !string.IsNullOrWhiteSpace(route.SurfaceId))
        {
            var surfaceIndex = -1;
            for (var index = 0; index < _mapping.Surfaces.Count; index++)
            {
                if (_mapping.Surfaces[index].Id != route.SurfaceId) continue;
                surfaceIndex = index;
                break;
            }
            if (surfaceIndex >= 0) _mapping.SelectedIndex = surfaceIndex;
        }

        if (_advancedOutput != null && !string.IsNullOrWhiteSpace(route.SliceId))
        {
            for (var screenIndex = 0; screenIndex < _advancedOutput.Settings.Screens.Count; screenIndex++)
            {
                var sliceIndex = _advancedOutput.Settings.Screens[screenIndex].Slices
                    .FindIndex(slice => slice.Id == route.SliceId);
                if (sliceIndex < 0) continue;
                _advancedOutput.SelectedScreenIndex = screenIndex;
                _advancedOutput.SelectedSliceIndex = sliceIndex;
                break;
            }
        }
    }

    private void PersistMappingRoute()
    {
        if (_project == null || _scenes == null) return;
        var layer = _scenes?.EditingLayers.ElementAtOrDefault(_selectedLayerIndex)?.Data;
        if (layer == null) return;

        var route = _project.Current.MappingRoutes.FirstOrDefault(item => item.LayerId == layer.Id);
        if (route == null)
        {
            route = new MappingRouteData { LayerId = layer.Id };
            _project.Current.MappingRoutes.Add(route);
        }

        route.SurfaceId = _mapping?.Surfaces.ElementAtOrDefault(_mapping.SelectedIndex)?.Id ?? "";
        route.ScreenId = _advancedOutput?.SelectedScreen?.Id ?? "";
        route.SliceId = _advancedOutput?.SelectedSlice?.Id ?? "";
        _project.MarkDirty("mapping-route");
    }

    private void SurfaceSelectionBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_mapping == null || sender is not Button { Tag: int index }) return;
        _mapping.SelectedIndex = Math.Clamp(index, 0, Math.Max(0, _mapping.Surfaces.Count - 1));
        PersistMappingRoute();
        if (_mapping.Editing) RefreshMappingOverlay();
        RefreshMappingContext();
    }

    private void SliceSelectionBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_advancedOutput == null || sender is not Button { Tag: int index }) return;
        _advancedOutput.SelectedSliceIndex = Math.Clamp(index, 0,
            Math.Max(0, _advancedOutput.SelectedScreen?.Slices.Count - 1 ?? 0));
        PersistMappingRoute();
        ToggleAdvancedOutputOverlay(true);
        RefreshMappingContext();
    }

    private void ScreenSelectionBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_advancedOutput == null || sender is not Button { Tag: int index }) return;
        _advancedOutput.SelectScreen(index);
        PersistMappingRoute();
        ToggleAdvancedOutputOverlay(true);
        RefreshMappingContext();
    }

    private void ScreenAddBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_advancedOutput == null) return;
        var count = _advancedOutput.Settings.Screens.Count;
        _advancedOutput.AddScreen($"Screen {count + 1}", "", 1920, 1080);
        ToggleAdvancedOutputOverlay(true);
        RefreshMappingContext();
        StatusText.Text = $"Status: tela {count + 1} adicionada ({_advancedOutput.Settings.Screens.Count} total)";
    }

    private void ScreenDelBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_advancedOutput == null) return;
        var index = _advancedOutput.SelectedScreenIndex;
        if (!_advancedOutput.RemoveScreen(index)) return;
        ToggleAdvancedOutputOverlay(true);
        RefreshMappingContext();
        StatusText.Text = $"Status: tela {index + 1} removida ({_advancedOutput.Settings.Screens.Count} restantes)";
    }

    private void SliceAddBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_advancedOutput == null) return;
        if (_advancedOutput.SelectedScreen == null)
        {
            _advancedOutput.AddScreen("Screen", "", 1920, 1080);
        }
        var screen = _advancedOutput.SelectedScreen!;
        var slice = _advancedOutput.AddSlice($"Slice {screen.Slices.Count + 1}");
        ToggleAdvancedOutputOverlay(true);
        RefreshMappingContext();
        StatusText.Text = $"Status: slice {slice.Name} adicionado (tela {_advancedOutput.SelectedScreenIndex + 1})";
    }

    private void SliceDelBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_advancedOutput == null) return;
        var screenIndex = _advancedOutput.SelectedScreenIndex;
        var sliceIndex = _advancedOutput.SelectedSliceIndex;
        if (!_advancedOutput.RemoveSlice(screenIndex, sliceIndex)) return;
        ToggleAdvancedOutputOverlay(true);
        RefreshMappingContext();
        StatusText.Text = $"Status: slice {sliceIndex + 1} removido";
    }

    private void RefreshLayerMatrix()
    {
        if (_scenes == null || _project == null) return;
        var scenes = _project.Current.Scenes;
        var maxLayers = scenes.Count == 0 ? 0 : scenes.Max(scene => scene.Layers.Count);
        var sig = $"{_scenes.ActiveSceneIndex}|{_scenes.EditingSceneIndex}|{_selectedLayerIndex}|{scenes.Count}|{maxLayers}|" +
            string.Join('|', scenes.Select(scene => string.Join(',', scene.Layers.Select(layer =>
                $"{layer.Name}:{layer.MediaUri}:{layer.Opacity:F2}:{layer.Visible}"))));
        MatrixInfoText.Text = $"{scenes.Count}×{maxLayers}";
        if (sig == _matrixSig) return;
        _matrixSig = sig;
        LayerMatrixPanel.Children.Clear();
        if (scenes.Count == 0 || maxLayers == 0)
        {
            LayerMatrixPanel.Children.Add(new TextBlock
            {
                Text = "sem cenas ou layers",
                Style = (Style)FindResource("Mono"),
                FontSize = 8,
                Foreground = (Brush)FindResource("Faint")
            });
            RefreshMappingRoute();
            return;
        }

        var header = new StackPanel { Orientation = Orientation.Horizontal };
        header.Children.Add(new TextBlock
        {
            Text = "LAYER ↓",
            Width = 42,
            Style = (Style)FindResource("Mono"),
            FontSize = 8,
            Foreground = (Brush)FindResource("Faint"),
            VerticalAlignment = VerticalAlignment.Center
        });
        for (var sceneIndex = 0; sceneIndex < scenes.Count; sceneIndex++)
        {
            var sceneButton = new Button
            {
                Content = (sceneIndex + 1).ToString("D2"),
                Width = 38,
                Height = 20,
                Padding = new Thickness(0),
                Margin = new Thickness(1, 0, 1, 2),
                Tag = sceneIndex,
                Style = (Style)FindResource(sceneIndex == _scenes.EditingSceneIndex ? "SegBtnOn" : "SegBtn"),
                ToolTip = $"Cena {sceneIndex + 1:D2}: {scenes[sceneIndex].Name} — clique = TAKE (dispara o look na saída); células = audição"
            };
            sceneButton.Click += MatrixColumnHeader_Click;
            header.Children.Add(sceneButton);
        }
        LayerMatrixPanel.Children.Add(header);

        // Cells carry RAW SceneData.Layers indices; _selectedLayerIndex is a
        // RESOLVED index — map raw->resolved for the audition scene so the
        // highlight lands on the right cell when layers are filtered.
        int[]? activeRawToResolved = null;
        var activeIdx = _scenes.EditingSceneIndex;
        if (activeIdx >= 0 && activeIdx < scenes.Count)
        {
            var rawLayers = scenes[activeIdx].Layers;
            var resolved = _scenes.EditingLayers;
            activeRawToResolved = new int[rawLayers.Count];
            for (var r = 0; r < rawLayers.Count; r++)
            {
                activeRawToResolved[r] = -1;
                for (var q = 0; q < resolved.Count; q++)
                {
                    if (resolved[q].Data?.Id == rawLayers[r].Id)
                    {
                        activeRawToResolved[r] = q;
                        break;
                    }
                }
            }
        }

        for (var layerIndex = 0; layerIndex < maxLayers; layerIndex++)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(new TextBlock
            {
                Text = $"L{layerIndex + 1:D2}",
                Width = 42,
                Style = (Style)FindResource("Mono"),
                FontSize = 8,
                Foreground = (Brush)FindResource("Muted"),
                VerticalAlignment = VerticalAlignment.Center
            });
            for (var sceneIndex = 0; sceneIndex < scenes.Count; sceneIndex++)
            {
                var exists = layerIndex < scenes[sceneIndex].Layers.Count;
                var cell = new Button
                {
                    Content = exists ? "●" : "·",
                    Width = 38,
                    Height = 20,
                    Padding = new Thickness(0),
                    Margin = new Thickness(1),
                    Tag = new MatrixCellSelection { SceneIndex = sceneIndex, LayerIndex = layerIndex },
                    IsEnabled = exists,
                    Style = (Style)FindResource(sceneIndex == _scenes.EditingSceneIndex && exists &&
                        activeRawToResolved != null && layerIndex < activeRawToResolved.Length &&
                        activeRawToResolved[layerIndex] == _selectedLayerIndex ? "SegBtnOn" : "SegBtn"),
                    ToolTip = exists
                        ? $"Cena {sceneIndex + 1:D2} · Layer {layerIndex + 1:D2}: {scenes[sceneIndex].Layers[layerIndex].Name} — clique coloca em audição"
                        : $"Cena {sceneIndex + 1:D2} · Layer {layerIndex + 1:D2}: slot vazio"
                };
                cell.Click += MatrixCell_Click;
                row.Children.Add(cell);
            }
            LayerMatrixPanel.Children.Add(row);
        }
        RefreshMappingRoute();
    }

    private void RefreshMappingRoute()
    {
        if (_scenes == null || _project == null || _scenes.EditingSceneIndex < 0 ||
            _scenes.EditingSceneIndex >= _project.Current.Scenes.Count)
        {
            MappingRouteText.Text = "Layer → Surface → Slice: --";
            return;
        }

        var editLayers = _scenes.EditingLayers;
        var layerName = editLayers.Count > 0
            ? (editLayers[0].Data?.Name ?? Path.GetFileName(editLayers[0].Data?.MediaUri ?? ""))
            : "sem layer";
        var slice = _advancedOutput?.SelectedSlice;
        var sliceName = slice?.Name ?? "sem slice";
        var surface = string.IsNullOrWhiteSpace(slice?.SourceSurfaceId) ? "surface --" : slice.SourceSurfaceId;
        MappingRouteText.Text = $"{layerName} → {surface} → {sliceName}";
    }

    private void RefreshLayers()
    {
        if (_scenes == null || _project == null) return;
        var scenes = _project.Current.Scenes;
        var active = _scenes.EditingSceneIndex;
        var sig = $"{active}|{_scenes.ActiveSceneIndex}|{_selectedLayerIndex}|{_scenes.PendingDraftCount}|" + string.Join(',', _scenes.EditingLayers.Select(l =>
            (l.Data?.Name ?? l.Source.Uri) + ":" + l.Opacity.ToString("F2")
            + (l.Data?.AudioEnabled == true ? ":A" : "")
            + (!string.IsNullOrEmpty(l.Data?.GenMode) ? ":G" + l.Data!.GenMode : "")));
        LayerSceneText.Text = active >= 0 && active < scenes.Count ? $"scene {active + 1:D2}" : "scene --";
        RefreshDeckFaders();
        UpdateKinectMicButton();
        RefreshLayerOverlays();
        // While an opacity-bar drag is captured, rebuilding rows would kill the
        // mouse capture — skip the rebuild; drag-end calls RefreshLayers.
        if (_layerOpDrag != null) return;
        if (sig == _layerSig) return;
        _layerSig = sig;
        LayerListPanel.Children.Clear();
        var resolved = _scenes.EditingLayers;
        var i = 0;
        // Display top-of-stack first: the LAST resolved layer draws on top,
        // so iterating backwards shows the front layer at the top of the list.
        for (var layerIndex = resolved.Count - 1; layerIndex >= 0; layerIndex--)
        {
            var layer = resolved[layerIndex];
            var data = layer.Data;
            var uri = data?.MediaUri ?? layer.Source.Uri;
            var name = data?.Name ?? Path.GetFileName(uri);
            var tag = !string.IsNullOrEmpty(data?.GenMode)
                ? "GEN"
                : string.IsNullOrEmpty(uri) ? "EMPTY" : UriPrefix(uri);
            var selected = layerIndex == _selectedLayerIndex;
            var row = new Grid
            {
                Margin = new Thickness(0, 3, 0, 3),
                Background = selected
                    ? new SolidColorBrush(Color.FromArgb(0x26, 0x45, 0xC8, 0xF0))
                    : Brushes.Transparent,
                Cursor = System.Windows.Input.Cursors.Hand
            };
            row.MouseLeftButtonDown += (_, _) =>
            {
                _selectedLayerIndex = layerIndex;
                RefreshMappingContext();
                RefreshLayers();
            };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(58) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            var tagBlock = new Border
            {
                BorderBrush = (Brush)FindResource("Hairline"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(2),
                Padding = new Thickness(0, 1, 0, 1),
                Child = new TextBlock
                {
                    Text = tag,
                    FontFamily = new FontFamily("Consolas"),
                    FontSize = 8,
                    Foreground = (Brush)FindResource("AccDim"),
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Center
                }
            };
            var drafted = _scenes.HasLayerDraft(data?.Id);
            var nameText = new TextBlock
            {
                Text = (drafted ? "✎ " : "") + name,
                FontSize = 11,
                Foreground = drafted ? (Brush)FindResource("Acc") : (Brush)FindResource("Text"),
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = System.Windows.VerticalAlignment.Center
            };
            const double opTrackW = 42;
            var opFill = new Border
            {
                HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
                Width = opTrackW * layer.Opacity,
                Height = 3,
                Background = (Brush)FindResource("AccDim"),
                CornerRadius = new CornerRadius(1)
            };
            var opTrack = new Border
            {
                Width = opTrackW,
                Height = 8,
                Background = new SolidColorBrush(Color.FromRgb(0x24, 0x2E, 0x3D)),
                CornerRadius = new CornerRadius(1),
                VerticalAlignment = System.Windows.VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 5, 0),
                Cursor = System.Windows.Input.Cursors.SizeWE,
                ToolTip = "Arraste para ajustar a opacidade desta layer",
                Child = opFill
            };
            var opVal = new TextBlock
            {
                Text = ((int)Math.Round(layer.Opacity * 100)).ToString(),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 9,
                Foreground = (Brush)FindResource("Muted"),
                VerticalAlignment = System.Windows.VerticalAlignment.Center
            };
            var dragLayer = layer;
            var dragFill = opFill;
            var dragVal = opVal;
            opTrack.PreviewMouseLeftButtonDown += (_, e) =>
            {
                opTrack.CaptureMouse();
                _layerOpDrag = (dragLayer, dragLayer.Opacity, e.GetPosition(opTrack).X,
                    opTrack, dragFill, dragVal);
                e.Handled = true;
            };
            opTrack.MouseMove += (_, e) =>
            {
                if (_layerOpDrag is not { } d || !ReferenceEquals(d.Track, opTrack)) return;
                var dx = e.GetPosition(opTrack).X - d.StartX;
                var op = Math.Clamp(d.StartOpacity + dx / opTrackW, 0.0, 1.0);
                if (_scenes != null && _project != null && _scenes.SetLayerOpacity(d.Layer, op))
                {
                    _project.MarkDirty("layer-opacity");
                    dragFill.Width = opTrackW * op;
                    dragVal.Text = ((int)Math.Round(op * 100)).ToString();
                }
            };
            opTrack.MouseLeftButtonUp += (_, _) =>
            {
                if (_layerOpDrag != null)
                {
                    _layerOpDrag = null;
                    RefreshLayers();
                }
                opTrack.ReleaseMouseCapture();
            };
            var opPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = System.Windows.VerticalAlignment.Center };
            opPanel.Children.Add(opTrack);
            opPanel.Children.Add(opVal);
            var zPanel = new StackPanel { VerticalAlignment = System.Windows.VerticalAlignment.Center };
            var zUp = new TextBlock
            {
                Text = "▲",
                FontSize = 8,
                Foreground = (Brush)FindResource("Faint"),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = "Trazer pra frente (desenha por cima)"
            };
            var zDown = new TextBlock
            {
                Text = "▼",
                FontSize = 8,
                Foreground = (Brush)FindResource("Faint"),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = "Mandar pra trás"
            };
            zUp.MouseLeftButtonDown += (_, e) =>
            {
                e.Handled = true;
                if (_scenes != null && _project != null && _scenes.MoveLayer(layer, +1))
                {
                    _project.MarkDirty("layer-order");
                    if (layer.Data?.Id != null) SelectLayerByDataId(layer.Data.Id);
                    RefreshLayers();
                }
            };
            zDown.MouseLeftButtonDown += (_, e) =>
            {
                e.Handled = true;
                if (_scenes != null && _project != null && _scenes.MoveLayer(layer, -1))
                {
                    _project.MarkDirty("layer-order");
                    if (layer.Data?.Id != null) SelectLayerByDataId(layer.Data.Id);
                    RefreshLayers();
                }
            };
            zPanel.Children.Add(zUp);
            zPanel.Children.Add(zDown);
            // × por linha: remove a layer direto da lista (mesma confirmação
            // do botão − / Delete — cobre "tirar layers" sem caçar o painel).
            var rowDel = new TextBlock
            {
                Text = "×",
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                Foreground = (Brush)FindResource("Faint"),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = System.Windows.VerticalAlignment.Center,
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = "Remover esta layer (pede confirmação)"
            };
            var rowDelIndex = layerIndex;
            rowDel.MouseLeftButtonDown += (_, e) =>
            {
                e.Handled = true;
                _selectedLayerIndex = rowDelIndex;
                DeleteSelectedLayer();
            };
            // Per-layer audio toggle: so' em layers de video com transporte
            // (arquivo local). "A" aceso = trilha entra na mix (VideoAudioBus).
            var audioPanel = new StackPanel { VerticalAlignment = System.Windows.VerticalAlignment.Center };
            if (layer.Source is IVideoTransport && data?.MediaUri.Length > 0)
            {
                var audioOn = data.AudioEnabled;
                var audioToggle = new TextBlock
                {
                    Text = "A",
                    FontSize = 9,
                    FontWeight = FontWeights.Bold,
                    Foreground = (Brush)FindResource(audioOn ? "Acc" : "Faint"),
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                    Cursor = System.Windows.Input.Cursors.Hand,
                    ToolTip = audioOn
                        ? "Audio do clipe: ON — entra na mix e alimenta os shaders. Clique para mutar."
                        : "Audio do clipe: OFF — clique para ligar na mix"
                };
                var toggleData = data;
                audioToggle.MouseLeftButtonDown += (_, e) =>
                {
                    e.Handled = true;
                    toggleData.AudioEnabled = !toggleData.AudioEnabled;
                    _project?.MarkDirty("ui-layer-audio");
                    _layerSig = "";
                    RefreshLayers();
                    RefreshTransport();
                    StatusText.Text = toggleData.AudioEnabled
                        ? $"Status: audio ON — {Path.GetFileName(toggleData.MediaUri)}"
                        : "Status: audio OFF";
                };
                audioPanel.Children.Add(audioToggle);
            }
            Grid.SetColumn(tagBlock, 0);
            Grid.SetColumn(nameText, 1);
            Grid.SetColumn(opPanel, 2);
            Grid.SetColumn(audioPanel, 3);
            Grid.SetColumn(zPanel, 4);
            Grid.SetColumn(rowDel, 5);
            row.Children.Add(tagBlock);
            row.Children.Add(nameText);
            row.Children.Add(opPanel);
            row.Children.Add(audioPanel);
            row.Children.Add(zPanel);
            row.Children.Add(rowDel);
            LayerListPanel.Children.Add(row);
            i++;
        }
        if (i == 0)
        {
            LayerListPanel.Children.Add(new TextBlock
            {
                Text = "sem layers — cena vazia",
                Style = (Style)FindResource("Mono"),
                FontSize = 9,
                Foreground = (Brush)FindResource("Faint"),
                Margin = new Thickness(0, 4, 0, 4)
            });
        }
        RefreshLayerChips(resolved);
    }

    /// <summary>
    /// LAYER CHIPS sobre o PREVIEW (deck estilo Resolume): uma chip por layer
    /// da cena em edição — clique seleciona, × remove (com confirmação), +
    /// adiciona. Espelha a lista // LAYERS mas no alcance do monitor.
    /// </summary>
    private void RefreshLayerChips(IReadOnlyList<SceneLayer> resolved)
    {
        if (LayerChipsPanel == null) return;
        LayerChipsPanel.Children.Clear();
        for (var i = 0; i < resolved.Count; i++)
        {
            var layer = resolved[i];
            var data = layer.Data;
            var name = data?.Name
                ?? Path.GetFileName(data?.MediaUri ?? layer.Source.Uri);
            if (string.IsNullOrEmpty(name)) name = "layer";
            var drafted = _scenes?.HasLayerDraft(data?.Id) == true;
            var selected = i == _selectedLayerIndex;
            var chipIndex = i;

            var chip = new Border
            {
                Background = selected
                    ? new SolidColorBrush(Color.FromArgb(0x33, 0x45, 0xC8, 0xF0))
                    : new SolidColorBrush(Color.FromArgb(0x14, 0x45, 0xC8, 0xF0)),
                BorderBrush = selected ? (Brush)FindResource("Acc") : (Brush)FindResource("Hairline"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(6, 1, 3, 1),
                Margin = new Thickness(0, 0, 4, 3),
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = $"Layer {i + 1}: {name} — clique para selecionar; use os contornos no PREVIEW para mover/redimensionar"
            };
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(new TextBlock
            {
                Text = $"{(drafted ? "✎ " : "")}L{i + 1:D2} {name}",
                FontFamily = new FontFamily("Consolas"),
                FontSize = 9,
                Foreground = drafted ? (Brush)FindResource("Acc") : (Brush)FindResource("Text"),
                VerticalAlignment = System.Windows.VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 140
            });
            var del = new TextBlock
            {
                Text = " ×",
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = (Brush)FindResource("Faint"),
                VerticalAlignment = System.Windows.VerticalAlignment.Center,
                Margin = new Thickness(4, 0, 0, 0),
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = "Remover esta layer (pede confirmação)"
            };
            del.MouseLeftButtonDown += (_, e) =>
            {
                e.Handled = true;
                _selectedLayerIndex = chipIndex;
                DeleteSelectedLayer();
            };
            sp.Children.Add(del);
            chip.Child = sp;
            chip.MouseLeftButtonDown += (_, _) =>
            {
                _selectedLayerIndex = chipIndex;
                RefreshMappingContext();
                RefreshLayers();
            };
            LayerChipsPanel.Children.Add(chip);
        }
    }

    private static string UriPrefix(string uri)
    {
        if (uri.StartsWith("webcam:", StringComparison.OrdinalIgnoreCase)) return "CAM";
        var ext = Path.GetExtension(uri).ToLowerInvariant();
        return ext is ".mp4" or ".mov" or ".avi" or ".webm" or ".mkv" or ".m4v" ? "VID"
            : ext is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".gif" or ".webp" ? "IMG"
            : "GEN";
    }

    // Finds the first video-transport layer of the audition/edit scene.
    private (int DataIndex, LayerData Data, SceneLayer Layer)? FindVideoLayer()
    {
        if (_scenes == null || _project == null) return null;
        var scenes = _project.Current.Scenes;
        var editIndex = _scenes.EditingSceneIndex;
        if (editIndex < 0 || editIndex >= scenes.Count) return null;
        var dataLayers = scenes[editIndex].Layers;
        foreach (var sl in _scenes.EditingLayers)
        {
            if (sl.Source is not IVideoTransport || sl.Data == null) continue;
            var di = dataLayers.IndexOf(sl.Data);
            if (di >= 0) return (di, sl.Data, sl);
        }
        return null;
    }

    private bool _vtStripVisible;

    private void RefreshTransport()
    {
        var found = FindVideoLayer();
        // A faixa de transporte so existe para clips de video — sem nenhum,
        // ela some e devolve ~70px de altura para o canvas.
        var wantVisible = found != null;
        if (ChromeVt != null && ChromeVt.Visibility != (wantVisible ? Visibility.Visible : Visibility.Collapsed))
            ChromeVt.Visibility = wantVisible ? Visibility.Visible : Visibility.Collapsed;
        _vtStripVisible = wantVisible;
        if (found == null)
        {
            VtStateText.Text = "sem video";
            VtLabel.Text = "L? · MEDIA";
            if (VtAudioBtn != null)
            {
                VtAudioBtn.IsEnabled = false;
                VtAudioBtn.Style = (Style)VtAudioBtn.FindResource("SegBtn");
            }
            return;
        }
        var (di, data, sl) = found.Value;
        VtStateText.Text = sl.Source.State.ToString();
        VtLabel.Text = $"L{di + 1} · {data.Name}";
        VtNameText.Text = Path.GetFileName(data.MediaUri);
        VtInText.Text = FmtTc(data.InPoint);
        VtOutText.Text = data.OutPoint > 0 ? FmtTc(data.OutPoint) : "--:--";
        var pos = sl.Source is IVideoTransport t ? t.PositionSeconds : 0;
        VtPosText.Text = FmtTc(pos);
        SetSegMode(VtOnceBtn, VtLoopBtn, VtPingBtn, data.Loop);
        if (VtAudioBtn != null)
        {
            VtAudioBtn.IsEnabled = true;
            VtAudioBtn.Style = (Style)VtAudioBtn.FindResource(data.AudioEnabled ? "SegBtnOn" : "SegBtn");
            var audioStatus = data.AudioEnabled ? VideoAudioBus.StatusOf(data.MediaUri) : "";
            VtAudioBtn.ToolTip = (data.AudioEnabled
                ? $"áudio do clipe ON — {audioStatus} (clique para desligar)"
                : "áudio do clipe OFF — clique para ligar na mix")
                + " — por layer: botão 'A' na lista // LAYERS";
        }
        _uiSync = true;
        VtSpeedSlider.Value = Math.Clamp(data.Speed, 0.25, 4);
        VtSpeedText.Text = $"{data.Speed:F2}x";
        _uiSync = false;
    }

    private static void SetSegMode(params object[] args)
    {
        // args: btnOnce, btnLoop, btnPing, currentMode
        var once = (Button)args[0]; var loop = (Button)args[1]; var ping = (Button)args[2];
        var mode = (string)args[3];
        once.Style = (Style)once.FindResource(mode.Equals("once", StringComparison.OrdinalIgnoreCase) ? "SegBtnOn" : "SegBtn");
        loop.Style = (Style)loop.FindResource(mode.Equals("loop", StringComparison.OrdinalIgnoreCase) || mode.Length == 0 ? "SegBtnOn" : "SegBtn");
        ping.Style = (Style)ping.FindResource(mode.Equals("pingpong", StringComparison.OrdinalIgnoreCase) ? "SegBtnOn" : "SegBtn");
    }

    private void RefreshGenerativePanel()
    {
        var g = _generative;
        if (g == null) { GenStateText.Text = "--"; return; }
        // Os 9 sliders de parametros so interessam com o generativo ligado —
        // desligado, a faixa encolhe e devolve espaco ao canvas.
        if (GenParamsBox != null)
            GenParamsBox.Visibility = g.Enabled ? Visibility.Visible : Visibility.Collapsed;
        var s = g.Settings;
        GenStateText.Text = g.Enabled ? $"{g.Mode} · {(g.ActiveCompiled ? "ok" : "...")}" : "off";
        if (!_genModesBuilt)
        {
            _genModesBuilt = true;
            _genModeButtons.Clear();
            // Chips aparecem em DOIS lugares: strip EFEITOS VISUAIS (com os
            // parâmetros) e o card // GENERATIVE MODE do inspector — os dois
            // conjuntos compartilham _genModeButtons para o highlight de modo.
            var panels = new List<WrapPanel>();
            if (GenModePanel != null) panels.Add(GenModePanel);
            if (InspectorGenPanel != null) panels.Add(InspectorGenPanel);
            foreach (var panel in panels)
            {
                panel.Children.Clear();
                foreach (var mode in GenerativeModule.Modes)
                {
                    var m = mode;
                    var btn = new Button
                    {
                        Content = new TextBlock { Text = mode.ToUpperInvariant(), FontSize = 9, FontWeight = FontWeights.SemiBold },
                        Style = (Style)FindResource("SegBtn"),
                        Margin = new Thickness(0, 0, 3, 3),
                        Tag = m,
                        ToolTip = $"{mode} — FX global (frame inteiro). Para uma layer só, use LAYER SHADER."
                    };
                    btn.Click += GenModeBtn_Click;
                    panel.Children.Add(btn);
                    _genModeButtons.Add(btn);
                }
            }
        }
        foreach (var b in _genModeButtons)
        {
            var on = g.Enabled && string.Equals((string)b.Tag!, g.Mode, StringComparison.OrdinalIgnoreCase);
            b.Style = (Style)FindResource(on ? "SegBtnOn" : "SegBtn");
        }
        _uiSync = true;
        GenSpeedSlider.Value = Math.Clamp(s.Speed, 0.05, 4);
        GenScaleSlider.Value = Math.Clamp(s.Scale, 0.1, 4);
        GenTrailSlider.Value = Math.Clamp(s.Trail, 0.8, 0.985);
        GenSeedSlider.Value = Math.Clamp(s.Seed, 0, 999);
        GenAlphaSlider.Value = Math.Clamp(s.Alpha, 0, 1);
        GenDetailSlider.Value = Math.Clamp(s.Detail <= 0 ? 1.0 : s.Detail, 0.1, 4);
        GenColorSlider.Value = Math.Clamp((s.Detail == 0 && s.Color == 0 && s.React == 0 && s.Symmetry == 0) ? 0.5 : s.Color, 0, 1);
        GenReactSlider.Value = Math.Clamp((s.Detail == 0 && s.Color == 0 && s.React == 0 && s.Symmetry == 0) ? 1.0 : s.React, 0, 2);
        GenSymmetrySlider.Value = Math.Clamp(s.Symmetry <= 0 ? 1 : s.Symmetry, 1, 8);
        GenSpeedVal.Text = $"{s.Speed:F2}";
        GenScaleVal.Text = $"{s.Scale:F2}";
        GenTrailVal.Text = $"{s.Trail:F2}";
        GenSeedVal.Text = s.Seed.ToString();
        GenAlphaVal.Text = $"{s.Alpha:F2}";
        GenDetailVal.Text = $"{GenDetailSlider.Value:F2}";
        GenColorVal.Text = $"{GenColorSlider.Value:F2}";
        GenReactVal.Text = $"{GenReactSlider.Value:F2}";
        GenSymVal.Text = $"{(int)Math.Round(GenSymmetrySlider.Value)}";
        _uiSync = false;
    }

    private void RefreshCinemaPanel()
    {
        var c = _cinema;
        if (c == null) return;
        var cues = c.Settings.Cues;
        var setName = string.IsNullOrWhiteSpace(c.Settings.ActiveSetlist) ? "live" : c.Settings.ActiveSetlist;
        var mtc = c.LastMtcSeconds >= 0 ? $" @{c.LastMtcSeconds:F1}s" : "";
        var ltc = c.LastLtcSeconds >= 0 ? $" LTC {c.LastLtcText}" : "";
        var sync = (c.Settings.ClockSync ? " CLK" : "") + (c.Settings.MtcSync ? $" MTC{mtc}" : "")
            + (c.Settings.LtcSync ? $" LTC{ltc}" : "");
        CinemaInfoText.Text = cues.Count == 0
            ? $"sem cues{sync}"
            : $"{cues.Count} cues | {setName} | {c.Settings.Speed:0.##}x{sync}";
        if (CinemaSetlistText != null)
        {
            if (c.Settings.Setlists.Count > 0)
            {
                var active = c.Settings.ActiveSetlist ?? "";
                var activeEntry = c.Settings.Setlists.FirstOrDefault(s => string.Equals(s.Name, active, StringComparison.OrdinalIgnoreCase));
                var detail = activeEntry != null ? $" '{activeEntry.Name}' ({activeEntry.Cues.Count} cues)" : "";
                CinemaSetlistText.Text = $"{c.Settings.Setlists.Count} setlists{detail}{(c.Settings.AutoNext ? " AUTO" : "")}";
            }
            else CinemaSetlistText.Text = "";
        }
        if (CinemaSetlistCombo != null)
        {
            _uiSync = true;
            var names = c.Settings.Setlists.Select(s => s.Name).ToList();
            var existing = CinemaSetlistCombo.Items.Cast<object>().Select(x => x?.ToString() ?? "").ToList();
            if (!names.SequenceEqual(existing))
            {
                CinemaSetlistCombo.Items.Clear();
                foreach (var n in names) CinemaSetlistCombo.Items.Add(n);
            }
            var active = c.Settings.ActiveSetlist ?? "";
            CinemaSetlistCombo.SelectedItem = names.FirstOrDefault(n => string.Equals(n, active, StringComparison.OrdinalIgnoreCase));
            _uiSync = false;
        }
        if (CinemaSetlistNameBox != null && !CinemaSetlistNameBox.IsKeyboardFocusWithin
            && !string.IsNullOrWhiteSpace(c.Settings.ActiveSetlist))
            CinemaSetlistNameBox.Text = c.Settings.ActiveSetlist;
        var next = c.NextCue();
        CinemaNextText.Text = next != null
            ? $"{next.Action}:{next.Target} @{CinemaModule.FireTime(next):F1}s"
            : "—";
        CinemaPosText.Text = $"{c.Position:F1} / {c.Duration:F1}s";
        var pct = c.Duration > 0 ? Math.Clamp(c.Position / c.Duration, 0, 1) : 0;
        var trackW = (CinemaFill.Parent as FrameworkElement)?.ActualWidth ?? 0;
        CinemaFill.Width = Math.Max(0, trackW * pct);
        if (CinemaSpeedSlider != null)
        {
            _uiSync = true;
            CinemaSpeedSlider.Value = Math.Clamp(c.Settings.Speed <= 0 ? 1.0 : c.Settings.Speed, 0.25, 4);
            if (CinemaSpeedText != null) CinemaSpeedText.Text = $"{(c.Settings.Speed <= 0 ? 1.0 : c.Settings.Speed):0.##}x";
            _uiSync = false;
        }
        var playing = c.Playing;
        CinemaPlayGlyph.Text = playing ? "❚❚" : "▶";
        CinemaPlayBtn.ToolTip = playing ? "Pause [C]" : "Play [C]";
        var on = (Style)FindResource("SegBtnOn");
        var off = (Style)FindResource("SegBtn");
        CueActSceneBtn.Style = _cueAction == "scene.switch" ? on : off;
        CueActLayerBtn.Style = _cueAction == "layer.opacity" ? on : off;
        CueActGenBtn.Style = _cueAction == "generative.mode" ? on : off;
        SyncSelectedCueEditor();
        RefreshCinemaTimeline();
    }

    private void SyncSelectedCueEditor()
    {
        if (_cinema == null) return;
        var cue = _cinemaSelectedCueId == null ? null : _cinema.FindCue(_cinemaSelectedCueId);
        if (cue == null) return;
        if (CueTimeBox != null && !CueTimeBox.IsKeyboardFocusWithin)
            CueTimeBox.Text = cue.Time.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        if (CueTargetBox != null && !CueTargetBox.IsKeyboardFocusWithin)
            CueTargetBox.Text = cue.Target ?? "";
        if (CueValueBox != null && !CueValueBox.IsKeyboardFocusWithin)
            CueValueBox.Text = cue.Value?.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) ?? "";
    }

    // Visual cue editor: markers on a 0..Duration strip. Drag retimes a cue
    // live (resort+dirty on drop), click on empty track seeks the playhead,
    // right-click on a marker deletes it. Rebuilt each UI tick (~8 Hz) —
    // cheap at cue-list sizes and keeps the playhead line honest.
    private void RefreshCinemaTimeline()
    {
        var canvas = CinemaTimeline;
        var c = _cinema;
        if (canvas == null || c == null) return;
        canvas.Children.Clear();
        _cinemaCueRects.Clear();
        var w = canvas.ActualWidth;
        var h = canvas.ActualHeight;
        if (w <= 0 || h <= 0) return;
        var duration = c.Duration;

        double TimeToX(double t) => duration > 0 ? Math.Clamp(t / duration, 0, 1) * w : 0;

        foreach (var cue in c.Settings.Cues)
        {
            var x = TimeToX(cue.Time);
            var key = cue.Action switch
            {
                "scene.switch" => "Acc",
                "layer.opacity" => "Green",
                "generative.mode" => "Muted",
                _ => "Faint"
            };
            var brush = (Brush)(TryFindResource(key) as Brush ?? Brushes.DimGray);
            var selected = cue.Id == _cinemaSelectedCueId;
            var marker = new Border
            {
                Width = selected ? 7 : 5,
                Height = h - 4,
                Background = brush,
                Opacity = selected ? 1.0 : 0.85,
                ToolTip = $"{cue.Action}:{cue.Target} @{cue.Time:F1}s"
            };
            Canvas.SetLeft(marker, x - marker.Width / 2);
            Canvas.SetTop(marker, 2);
            canvas.Children.Add(marker);
            _cinemaCueRects.Add((cue.Id, x - 4, x + 4));
        }

        if (duration > 0)
        {
            var playhead = new Border
            {
                Width = 1,
                Height = h,
                Background = (Brush)(TryFindResource("White") as Brush ?? Brushes.White)
            };
            Canvas.SetLeft(playhead, TimeToX(c.Position) - 0.5);
            canvas.Children.Add(playhead);
        }
    }

    private double CinemaTimelineTime(System.Windows.Input.MouseEventArgs e)
    {
        var canvas = CinemaTimeline;
        var c = _cinema;
        if (canvas == null || c == null) return 0;
        var w = canvas.ActualWidth;
        if (w <= 0 || c.Duration <= 0) return 0;
        var x = e.GetPosition(canvas).X;
        return Math.Clamp(x / w, 0, 1) * c.Duration;
    }

    private void CinemaTimeline_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_cinema == null) return;
        var pos = e.GetPosition(CinemaTimeline);
        var hit = _cinemaCueRects.FirstOrDefault(r => pos.X >= r.X0 && pos.X <= r.X1);
        if (hit.Id != null)
        {
            _cinemaDragCueId = hit.Id;
            _cinemaSelectedCueId = hit.Id;
            CinemaTimeline.CaptureMouse();
            e.Handled = true;
            return;
        }
        if (e.ChangedButton == System.Windows.Input.MouseButton.Left)
        {
            var t = CinemaTimelineTime(e);
            if (System.Windows.Input.Keyboard.Modifiers.HasFlag(System.Windows.Input.ModifierKeys.Shift))
            {
                var target = CueTargetBox?.Text?.Trim() ?? "";
                double? value = null;
                if (_cueAction == "layer.opacity"
                    && double.TryParse(CueValueBox?.Text,
                        System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out var v))
                    value = Math.Clamp(v, 0, 1);
                var cue = _cinema.AddCue(t, _cueAction,
                    string.IsNullOrEmpty(target) ? "0" : target, value);
                _cinemaSelectedCueId = cue.Id;
                StatusText.Text = $"Status: cue {_cueAction}:{cue.Target} @{cue.Time:F1}s";
            }
            else
            {
                _cinema.Seek(t);
            }
            RefreshCinemaPanel();
            e.Handled = true;
        }
    }

    private void CinemaTimeline_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (_cinemaDragCueId == null || _cinema == null || e.LeftButton != System.Windows.Input.MouseButtonState.Pressed) return;
        var cue = _cinema.FindCue(_cinemaDragCueId);
        if (cue == null) { _cinemaDragCueId = null; return; }
        cue.Time = Math.Max(0, CinemaTimelineTime(e));
        RefreshCinemaTimeline();
    }

    private void CinemaTimeline_MouseUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_cinemaDragCueId == null) return;
        _cinemaDragCueId = null;
        CinemaTimeline.ReleaseMouseCapture();
        _cinema?.ResortCues();
        RefreshCinemaPanel();
    }

    private void CinemaTimeline_MouseRightDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_cinema == null) return;
        var pos = e.GetPosition(CinemaTimeline);
        var hit = _cinemaCueRects.FirstOrDefault(r => pos.X >= r.X0 && pos.X <= r.X1);
        if (hit.Id == null) return;
        if (_cinema.RemoveCue(hit.Id))
        {
            if (_cinemaSelectedCueId == hit.Id) _cinemaSelectedCueId = null;
            StatusText.Text = "Status: cue removido";
            RefreshCinemaPanel();
        }
        e.Handled = true;
    }

    private void RefreshAudioPanel()
    {
        var a = _audio;
        if (a == null || !a.Active)
        {
            AudioLed.Fill = (Brush)FindResource("Faint");
            return;
        }
        AudioLed.Fill = (Brush)FindResource(a.Enabled ? "Green" : "Acc");
        SetBand(BandLowFill, BandLowVal, a.LowBand);
        SetBand(BandMidFill, BandMidVal, a.MidBand);
        SetBand(BandHighFill, BandHighVal, a.HighBand);
        AudioBpmText.Text = a.Bpm > 0 ? a.Bpm.ToString("F1") : "-";
        AudioOnsetText.Text = a.OnsetCount.ToString();
        AudioRmsText.Text = a.Rms.ToString("F2");
    }

    private void SetBand(Border fill, TextBlock val, float v)
    {
        var level = Math.Clamp(v * 1.6f, 0f, 1f);
        var w = (fill.Parent as FrameworkElement)?.ActualWidth ?? 0;
        fill.Width = Math.Max(0, w * level);
        val.Text = $"{v * 100:F0}";
    }

    private void RefreshTopReadouts()
    {
        var c = _cinema;
        if (c != null)
        {
            TcText.Text = FmtTc(c.Position);
            var pct = c.Duration > 0 ? Math.Clamp(c.Position / c.Duration * 100, 0, 100) : 0;
            TcPosText.Text = $"{pct:F1}%";
            BpmText.Text = c.Settings.Bpm > 0 ? c.Settings.Bpm.ToString("F1") : "--";
        }
        VpHudText.Text = $"OUT·AUX1  {_lastFpsLog:F0}FPS";
        VpResText.Text = $"{_project?.Current.Settings.OutputWidth ?? 0}x{_project?.Current.Settings.OutputHeight ?? 0}";

        var wall = _output?.WallActive == true;
        WallLed.Background = (Brush)FindResource(wall ? "Green" : "Faint");
        OutInfoText.Text = wall
            ? $"OUT → wall {_output!.WallCells.Count} cells"
            : _output?.IsFullscreen == true
                ? $"OUT → {_output.CurrentScreen} fullscreen"
                : $"OUT → {_output?.CurrentScreen ?? "preview"}";

        LedGl.Fill = (Brush)FindResource(_render?.Health == ModuleHealth.Healthy ? "Green" : "Red");
        LedProj.Fill = (Brush)FindResource(_output?.Health == ModuleHealth.Healthy ? "Green" : "Red");
        LedWall.Fill = WallLed.Background;
        var anyBad = _modules?.Modules.Any(m => m.Health != ModuleHealth.Healthy) == true;
        LedMid.Fill = (Brush)FindResource(anyBad ? "Amber" : "Green");
        StatusLed.Fill = LedMid.Fill;
    }

    private static string FmtTc(double seconds)
    {
        if (seconds < 0 || double.IsNaN(seconds) || double.IsInfinity(seconds)) seconds = 0;
        var t = TimeSpan.FromSeconds(seconds);
        var frames = (int)Math.Round((seconds - t.TotalSeconds) * 25.0);
        if (frames >= 25) { t = t.Add(TimeSpan.FromSeconds(1)); frames -= 25; }
        return $"{(int)t.TotalHours:D2}:{t.Minutes:D2}:{t.Seconds:D2}:{frames:D2}";
    }

    // ---- handlers ----

    private void PrevSceneBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_scenes == null || _project == null) return;
        var n = _project.Current.Scenes.Count;
        if (n == 0) return;
        _scenes.SwitchTo((_scenes.ActiveSceneIndex - 1 + n) % n);
        _sceneSig = ""; _layerSig = "";
    }

    private void CinemaPlayBtn_Click(object sender, RoutedEventArgs e) => _cinema?.TogglePlay();
    private void CinemaStopBtn_Click(object sender, RoutedEventArgs e) => _cinema?.Stop();

    private void CinemaSpeedSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_uiSync || _cinema == null || _project == null) return;
        _cinema.SetSpeed(e.NewValue);
        if (CinemaSpeedText != null) CinemaSpeedText.Text = $"{_cinema.Settings.Speed:0.##}x";
        _project.MarkDirty("ui-cinema-speed");
    }

    // Tap tempo — consenso das referências (UltimateVJ, Mixxx, LMMS, makepad):
    // mínimo 4 toques, janela de 8, gap >2.5s reinicia a série, intervalos
    // <0.12s são ignorados (bounce), mediana dos intervalos → BPM, clamp 20–300.
    private readonly List<DateTimeOffset> _tapTimes = new();
    private const double TapMaxGapSecs = 2.5;
    private const double TapMinIntervalSecs = 0.12;

    private void CinemaTapBtn_Click(object sender, RoutedEventArgs e)
    {
        var now = DateTimeOffset.UtcNow;
        if (_tapTimes.Count > 0 && (now - _tapTimes[^1]).TotalSeconds > TapMaxGapSecs)
            _tapTimes.Clear();
        _tapTimes.Add(now);
        if (_tapTimes.Count > 8) _tapTimes.RemoveAt(0);
        if (_tapTimes.Count < 4) return;

        var intervals = new List<double>(_tapTimes.Count - 1);
        for (var i = 1; i < _tapTimes.Count; i++)
        {
            var d = (_tapTimes[i] - _tapTimes[i - 1]).TotalSeconds;
            if (d >= TapMinIntervalSecs) intervals.Add(d);
        }
        if (intervals.Count < 3) return;
        intervals.Sort();
        var bpm = 60.0 / intervals[intervals.Count / 2];
        if (bpm < 20 || bpm > 300) return;
        _cinema?.SetBpm(Math.Round(bpm * 2) / 2);
        StatusText.Text = $"Status: tap tempo {bpm:F1} BPM";
    }

    private void NextCueBtn_Click(object sender, RoutedEventArgs e)
    {
        var fired = _cinema?.FireNextCue();
        if (fired == null) StatusText.Text = "Status: cinema sem cue pendente";
    }

    private void CinemaLtcBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_cinema == null) return;
        _cinema.ToggleLtcSync();
        StatusText.Text = $"Status: cinema LTC {(_cinema.Settings.LtcSync ? "sync ON (SMPTE audio)" : "off")}";
        RefreshCinemaPanel();
    }

    private void CinemaSetlistCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_uiSync || _cinema == null) return;
        if (CinemaSetlistCombo?.SelectedItem is not string name || string.IsNullOrWhiteSpace(name)) return;
        if (string.Equals(name, _cinema.Settings.ActiveSetlist, StringComparison.OrdinalIgnoreCase)) return;
        if (_cinema.LoadSetlist(name))
        {
            StatusText.Text = $"Status: setlist -> {name} ({_cinema.Settings.Cues.Count} cues)";
            RefreshCinemaPanel();
        }
    }

    private void CinemaSetlistBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_cinema == null || sender is not Button { Tag: string tag }) return;
        switch (tag)
        {
            case "setlist-prev":
            case "setlist-next":
                var dir = tag == "setlist-next" ? 1 : -1;
                var name = _cinema.StepSetlist(dir);
                StatusText.Text = name != null
                    ? $"Status: setlist -> {name} ({_cinema.Settings.Cues.Count} cues)"
                    : "Status: sem setlists salvas";
                break;
            case "setlist-save":
            {
                var typed = CinemaSetlistNameBox?.Text?.Trim();
                var setName = !string.IsNullOrWhiteSpace(typed)
                    ? typed
                    : (!string.IsNullOrWhiteSpace(_cinema.Settings.ActiveSetlist)
                        ? _cinema.Settings.ActiveSetlist
                        : $"song-{_cinema.Settings.Setlists.Count + 1}");
                _cinema.SaveSetlist(setName);
                if (CinemaSetlistNameBox != null) CinemaSetlistNameBox.Text = setName;
                StatusText.Text = $"Status: setlist '{setName}' salva ({_cinema.Settings.Cues.Count} cues)";
                break;
            }
            case "setlist-delete":
            {
                var target = !string.IsNullOrWhiteSpace(CinemaSetlistNameBox?.Text)
                    ? CinemaSetlistNameBox!.Text.Trim()
                    : _cinema.Settings.ActiveSetlist;
                if (string.IsNullOrWhiteSpace(target)) { StatusText.Text = "Status: sem setlist ativa para remover"; break; }
                var removed = _cinema.DeleteSetlist(target);
                StatusText.Text = removed
                    ? $"Status: setlist '{target}' removida"
                    : $"Status: setlist '{target}' nao encontrada";
                if (removed && CinemaSetlistNameBox != null) CinemaSetlistNameBox.Text = _cinema.Settings.ActiveSetlist ?? "";
                break;
            }
            case "setlist-rename":
            {
                var from = _cinema.Settings.ActiveSetlist;
                var to = CinemaSetlistNameBox?.Text?.Trim();
                if (string.IsNullOrWhiteSpace(from)) { StatusText.Text = "Status: sem setlist ativa para renomear"; break; }
                if (string.IsNullOrWhiteSpace(to)) { StatusText.Text = "Status: informe o novo nome da setlist"; break; }
                var ok = _cinema.RenameSetlist(from, to);
                StatusText.Text = ok ? $"Status: setlist '{from}' -> '{to}'" : $"Status: nao foi possivel renomear '{from}'";
                break;
            }
            case "setlist-dup":
            {
                var src = _cinema.Settings.ActiveSetlist;
                var to = CinemaSetlistNameBox?.Text?.Trim();
                if (string.IsNullOrWhiteSpace(src)) { StatusText.Text = "Status: sem setlist ativa para duplicar"; break; }
                if (string.IsNullOrWhiteSpace(to) || string.Equals(to, src, StringComparison.OrdinalIgnoreCase))
                    to = src + "-copy";
                var dup = _cinema.DuplicateSetlist(src, to);
                if (dup != null && CinemaSetlistNameBox != null) CinemaSetlistNameBox.Text = dup.Name;
                StatusText.Text = dup != null ? $"Status: setlist '{src}' duplicada -> '{dup.Name}'" : "Status: nao foi possivel duplicar (nome ja existe?)";
                break;
            }
            case "setlist-auto":
                _cinema.ToggleAutoNext();
                StatusText.Text = $"Status: auto-avanco setlist {(_cinema.Settings.AutoNext ? "ON" : "OFF")}";
                break;
        }
        RefreshCinemaPanel();
    }

    private void CueActionBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string action })
            _cueAction = action;
        RefreshCinemaPanel();
    }

    private void AddCueBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_cinema == null) return;
        var target = CueTargetBox?.Text?.Trim() ?? "";
        double? value = null;
        if (_cueAction == "layer.opacity"
            && double.TryParse(CueValueBox?.Text,
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var v))
            value = Math.Clamp(v, 0, 1);
        var cue = _cinema.AddCue(_cinema.Position, _cueAction,
            string.IsNullOrEmpty(target) ? "0" : target, value);
        _cinemaSelectedCueId = cue.Id;
        StatusText.Text = $"Status: cue + {_cueAction}:{cue.Target} @{cue.Time:F1}s";
        RefreshCinemaPanel();
    }

    private void DeleteCueBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_cinema == null) return;
        var id = _cinemaSelectedCueId ?? _cinema.NextCue()?.Id;
        if (id == null) { StatusText.Text = "Status: sem cue para remover"; return; }
        if (_cinema.RemoveCue(id))
        {
            if (_cinemaSelectedCueId == id) _cinemaSelectedCueId = null;
            StatusText.Text = "Status: cue removido";
            RefreshCinemaPanel();
        }
    }

    private void ApplyCueEditBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_cinema == null) return;
        var id = _cinemaSelectedCueId ?? _cinema.NextCue()?.Id;
        if (id == null) { StatusText.Text = "Status: selecione um cue para editar"; return; }
        var cue = _cinema.FindCue(id);
        if (cue == null) { StatusText.Text = "Status: cue nao encontrado"; return; }

        if (double.TryParse(CueTimeBox?.Text,
            System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var tCue))
            cue.Time = Math.Clamp(tCue, 0, _cinema.Duration);

        var target = CueTargetBox?.Text?.Trim();
        if (!string.IsNullOrEmpty(target)) cue.Target = target;

        cue.Action = _cueAction;
        if (_cueAction == "layer.opacity"
            && double.TryParse(CueValueBox?.Text,
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var v))
            cue.Value = Math.Clamp(v, 0, 1);
        else if (_cueAction != "layer.opacity")
            cue.Value = null;

        _cinemaSelectedCueId = cue.Id;
        _cinema.ResortCues();
        StatusText.Text = $"Status: cue editado {cue.Action}:{cue.Target} @{cue.Time:F1}s";
        RefreshCinemaPanel();
    }

    // ================= PROGRAM OUT (clean feed dedicado) =================

    private ProgramOutWindow? _programOutWindow;
    private bool _syncingProgramOut;
    private string _programOutScreenSig = "";

    private void OnProgramFramesReady(byte[] bgra, int w, int h)
        => _programOutWindow?.SetFrame(bgra, w, h);

    private static (int W, int H) ResolveProgramRes(string? resArg)
        => resArg switch
        {
            "1080p" or "hd" => (1920, 1080),
            "1440p" or "qhd" => (2560, 1440),
            "4k" or "uhd" => (3840, 2160),
            _ => (0, 0),
        };

    /// <summary>Effective program render size: stored 0x0 ("native") resolves
    /// to the target display's own resolution.</summary>
    private (int W, int H) EffectiveProgramRes(int storedW, int storedH, int screenIndex)
    {
        if (storedW > 0 && storedH > 0) return (storedW, storedH);
        try
        {
            var screens = System.Windows.Forms.Screen.AllScreens;
            var idx = screenIndex >= 0 && screenIndex < screens.Length ? screenIndex : 0;
            var b = screens[idx].Bounds;
            return (b.Width, b.Height);
        }
        catch { return (1920, 1080); }
    }

    private void ApplyProgramOutRenderSize()
    {
        var po = _project?.Current.ProgramOut;
        if (po == null || _render == null) return;
        var (w, h) = EffectiveProgramRes(po.Width, po.Height, po.Screen);
        _render.SetProgramOutput(w, h);
    }

    /// <summary>Open (or re-target) the dedicated clean-feed window and push
    /// the program resolution into the renderer.</summary>
    /// <summary>Resolve the program-out target screen index: prefer the
    /// persisted DeviceName (stable across hot-plug index reshuffles), then
    /// the stored index, then the first non-primary display, then primary.</summary>
    private static int ResolveProgramOutScreenIndex(ProgramOutSettings? po, System.Windows.Forms.Screen[] screens)
    {
        if (screens.Length == 0) return -1;
        if (po?.ScreenDevice is { Length: > 0 } dev)
        {
            var byName = Array.FindIndex(screens, s =>
                string.Equals(s.DeviceName, dev, StringComparison.OrdinalIgnoreCase));
            if (byName >= 0) return byName;
            // Dispositivo salvo não existe (projetor/desligado) -> não cair no console.
            return -1;
        }
        if (po != null && po.Screen >= 0 && po.Screen < screens.Length) return po.Screen;
        var nonPrimary = Array.FindIndex(screens, s => !s.Primary);
        return nonPrimary >= 0 ? nonPrimary : -1;
    }

    private void OpenProgramOut(int screenIndex, int width, int height)
    {
        if (_render == null) return;
        System.Windows.Forms.Screen[] screens;
        try { screens = System.Windows.Forms.Screen.AllScreens; }
        catch { StatusText.Text = "Status: program-out sem displays"; return; }
        if (screens.Length == 0) return;

        var idx = screenIndex;
        if (idx < 0 || idx >= screens.Length)
        {
            var poIn = _project?.Current.ProgramOut;
            idx = ResolveProgramOutScreenIndex(poIn, screens);
            if (idx < 0) idx = 0;
        }
        var screen = screens[idx];

        if (_programOutWindow == null)
        {
            _programOutWindow = new ProgramOutWindow();
            _programOutWindow.ClosedExternally += OnProgramOutClosedExternally;
        }
        _programOutWindow.ShowFullscreenOn(screen);

        var po = _project?.Current.ProgramOut;
        if (po != null)
        {
            po.Screen = idx;
            po.ScreenDevice = screen.DeviceName;
            po.Width = width; po.Height = height;
        }
        ApplyProgramOutRenderSize();
        _project?.MarkDirty("program-out");
        _logger?.Info($"[Output] program-out on {screen.DeviceName} {screen.Bounds.Width}x{screen.Bounds.Height} res={width}x{height}");
        StatusText.Text = $"Status: PROGRAM OUT → {screen.DeviceName} ({width}x{height})";
        RefreshProgramOutPanel();
    }

    /// <summary>Display topology changed (hot-plug / resolution / arrangement):
    /// re-resolve the program-out target by DeviceName and re-cover the screen.
    /// If the persisted target display vanished, suspend the window (the feed
    /// must never jump onto the console screen) and re-open automatically when
    /// the display comes back.</summary>
    private void OnDisplayTopologyChanged()
    {
        try
        {
            _logger?.Info("[Output] Display topology changed; re-resolving program-out");
            RefreshProgramOutPanel();
            var po = _project?.Current.ProgramOut;
            if (po == null || _render == null || !po.Enabled) return;

            System.Windows.Forms.Screen[] screens;
            try { screens = System.Windows.Forms.Screen.AllScreens; }
            catch { return; }
            if (screens.Length == 0) return;

            int targetIdx;
            if (po.ScreenDevice is { Length: > 0 } dev)
            {
                // Strict mode: the physical target is gone -> suspend, do NOT
                // fall back to the console/primary screen mid-show.
                targetIdx = Array.FindIndex(screens, s =>
                    string.Equals(s.DeviceName, dev, StringComparison.OrdinalIgnoreCase));
                if (targetIdx < 0)
                {
                    if (_programOutWindow != null)
                    {
                        _logger?.Warn($"[Output] program-out target {dev} disconnected; feed suspended");
                        _programOutWindow.CloseFromOwner();
                        _programOutWindow = null;
                        StatusText.Text = "Status: PROGRAM OUT suspenso (display removido)";
                    }
                    return;
                }
            }
            else
            {
                targetIdx = ResolveProgramOutScreenIndex(po, screens);
                if (targetIdx < 0) return;
            }
            var target = screens[targetIdx];

            if (_programOutWindow == null)
            {
                OpenProgramOut(targetIdx, po.Width, po.Height);
                return;
            }

            // Same device but bounds/resolution may have changed.
            var b = target.Bounds;
            var scale = OutputModule.DpiScaleAt(b.Left + b.Width / 2, b.Top + b.Height / 2);
            var needMove = Math.Abs(_programOutWindow.Left - b.Left / scale) > 0.5
                || Math.Abs(_programOutWindow.Top - b.Top / scale) > 0.5
                || Math.Abs(_programOutWindow.Width - b.Width / scale) > 0.5
                || Math.Abs(_programOutWindow.Height - b.Height / scale) > 0.5;
            var changed = po.Screen != targetIdx
                || !string.Equals(po.ScreenDevice, target.DeviceName, StringComparison.OrdinalIgnoreCase);
            if (!needMove && !changed) return;

            _programOutWindow.ShowFullscreenOn(target);
            po.Screen = targetIdx;
            po.ScreenDevice = target.DeviceName;
            ApplyProgramOutRenderSize(); // native res (0x0) may follow the new display
            if (changed) _project?.MarkDirty("program-out");
            _logger?.Info($"[Output] program-out retargeted -> {target.DeviceName} {b.Width}x{b.Height}");
            StatusText.Text = $"Status: PROGRAM OUT → {target.DeviceName}";
            RefreshProgramOutPanel();
        }
        catch (Exception ex)
        {
            _logger?.Warn($"[Output] display topology handling failed: {ex.Message}");
        }
    }

    private void OnProgramOutClosedExternally()
    {
        // The window refused to close (e.Cancel) — treat as owner close.
        CloseProgramOut();
    }

    private void CloseProgramOut()
    {
        _render?.SetProgramOutput(0, 0);
        if (_programOutWindow != null)
        {
            _programOutWindow.CloseFromOwner();
            _programOutWindow = null;
        }
        if (_project != null)
        {
            _project.Current.ProgramOut.Enabled = false;
            _project.MarkDirty("program-out");
        }
        RefreshProgramOutPanel();
    }

    /// <summary>Apply persisted program_out settings (startup + project load)
    /// and --program-out/--out-screen/--out-res args.</summary>
    private void ApplyProgramOutConfig()
    {
        var po = _project?.Current.ProgramOut;
        if (po == null || _render == null) return;
        if (_programOutRequested)
        {
            po.Enabled = true;
            if (_outScreenArg is { } os) po.Screen = os;
            var (rw, rh) = ResolveProgramRes(_outResArg);
            if (rw > 0) { po.Width = rw; po.Height = rh; }
        }
        if (!po.Enabled)
        {
            if (_programOutWindow != null) CloseProgramOut();
            else _render.SetProgramOutput(0, 0);
            return;
        }
        // Resolve via DeviceName first so a persisted target survives display
        // index reshuffles across reboots/hot-plugs.
        int idx = po.Screen;
        try
        {
            var screens = System.Windows.Forms.Screen.AllScreens;
            idx = ResolveProgramOutScreenIndex(po, screens);
            if (idx < 0)
            {
                // Alvo salvo não está conectado (ex.: projetor desligado). Não abrir
                // no console primário: suspende e reabre sozinho quando o display voltar.
                // (não desativa no projeto: mantém a intenção e reconecta no hot-plug.)
                _render.SetProgramOutput(0, 0);
                if (_programOutWindow != null)
                {
                    _programOutWindow.CloseFromOwner();
                    _programOutWindow = null;
                }
                var dev = po.ScreenDevice is { Length: > 0 } d ? d : $"idx {po.Screen}";
                _logger?.Warn($"[Output] program-out target {dev} ausente; aguardando reconexao (UI no primario)");
                StatusText.Text = $"Status: PROGRAM OUT aguardando display ({dev})";
                RefreshProgramOutPanel();
                return;
            }
        }
        catch { /* fall back to stored index */ }
        OpenProgramOut(idx, po.Width, po.Height);
    }

    private void ProgramOutBtn_Click(object sender, RoutedEventArgs e)
    {
        var po = _project?.Current.ProgramOut;
        if (po == null) return;
        if (_programOutWindow != null) { CloseProgramOut(); return; }
        po.Enabled = true;
        if (po.Screen < 0)
        {
            // default target: first non-primary display
            try
            {
                var screens = System.Windows.Forms.Screen.AllScreens;
                po.Screen = Array.FindIndex(screens, s => !s.Primary) is { } i && i >= 0 ? i : 0;
            }
            catch { po.Screen = 0; }
        }
        OpenProgramOut(po.Screen, po.Width, po.Height);
    }

    private void ProgramOutScreen_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingProgramOut || _project?.Current.ProgramOut is not { } po) return;
        if (ProgramOutScreenCombo.SelectedItem is not ComboBoxItem { Tag: int idx }) return;
        po.Screen = idx;
        _project.MarkDirty("program-out-screen");
        if (_programOutWindow != null) OpenProgramOut(idx, po.Width, po.Height);
        RefreshProgramOutPanel();
    }

    private void ProgramOutRes_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingProgramOut || _project?.Current.ProgramOut is not { } po) return;
        if (ProgramOutResCombo.SelectedItem is not ComboBoxItem { Tag: string tag }) return;
        var parts = tag.Split('x');
        if (parts.Length != 2
            || !int.TryParse(parts[0], out var w) || !int.TryParse(parts[1], out var h)) return;
        po.Width = w;
        po.Height = h;
        _project.MarkDirty("program-out-res");
        if (_programOutWindow != null) ApplyProgramOutRenderSize();
        RefreshProgramOutPanel();
    }

    /// <summary>// PROGRAM OUT inspector row: screen list, resolution and
    /// live status. Runs inside the UI timer like the other panels.</summary>
    private void RefreshProgramOutPanel()
    {
        if (ProgramOutInfoText == null || ProgramOutScreenCombo == null) return;
        var po = _project?.Current.ProgramOut;
        var active = _programOutWindow != null;
        ProgramOutBtnText.Text = active ? "OUT ●" : "OUT";
        ProgramOutBtn.Style = (Style)FindResource(active ? "SegBtnOn" : "SegBtn");

        System.Windows.Forms.Screen[] screens;
        try { screens = System.Windows.Forms.Screen.AllScreens; }
        catch { screens = Array.Empty<System.Windows.Forms.Screen>(); }
        var sig = screens.Length + "|" + string.Join(";", screens.Select(s => s.DeviceName + s.Bounds + s.Primary));
        if (sig != _programOutScreenSig)
        {
            _programOutScreenSig = sig;
            _syncingProgramOut = true;
            try
            {
                ProgramOutScreenCombo.Items.Clear();
                for (var i = 0; i < screens.Length; i++)
                {
                    var s = screens[i];
                    ProgramOutScreenCombo.Items.Add(new ComboBoxItem
                    {
                        Content = $"{i + 1}: {s.DeviceName} {s.Bounds.Width}x{s.Bounds.Height}{(s.Primary ? " (console)" : "")}",
                        Tag = i
                    });
                }
            }
            finally { _syncingProgramOut = false; }
        }

        _syncingProgramOut = true;
        try
        {
            var sel = po?.Screen ?? -1;
            var found = false;
            for (var i = 0; i < ProgramOutScreenCombo.Items.Count; i++)
                if (ProgramOutScreenCombo.Items[i] is ComboBoxItem { Tag: int t } && t == sel)
                { ProgramOutScreenCombo.SelectedIndex = i; found = true; break; }
            if (!found && ProgramOutScreenCombo.Items.Count > 0) ProgramOutScreenCombo.SelectedIndex = 0;

            var tag = po is { Width: > 0, Height: > 0 } ? $"{po.Width}x{po.Height}" : "0x0";
            for (var i = 0; i < ProgramOutResCombo.Items.Count; i++)
                if (ProgramOutResCombo.Items[i] is ComboBoxItem { Tag: string rt } && rt == tag)
                { ProgramOutResCombo.SelectedIndex = i; break; }
        }
        finally { _syncingProgramOut = false; }

        if (active && po != null)
        {
            var (w, h) = EffectiveProgramRes(po.Width, po.Height, po.Screen);
            var name = screens.Length > po.Screen && po.Screen >= 0 ? screens[po.Screen].DeviceName : "?";
            ProgramOutInfoText.Text = $"{name} · {w}x{h}";
        }
        else ProgramOutInfoText.Text = "off";
        if (active && ProgramOutSectionExp is { IsExpanded: false })
            ProgramOutSectionExp.IsExpanded = true;
    }

    private void WallBtn_Click(object sender, RoutedEventArgs e) => ToggleWall();

    private void GoLiveBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_output == null) return;
        if (_output.IsFullscreen)
        {
            _output.Apply(0, false);
            StatusText.Text = "Status: preview no console";
        }
        else
        {
            var target = _output.ScreensCount > 1 ? 1 : 0;
            _output.Apply(target, true);
            StatusText.Text = $"Status: LIVE output screen {target}";
        }
        RefreshGoLiveBtn();
        _logger?.Info($"[Output] go-live toggle fullscreen={_output.IsFullscreen} screen={_output.RequestedScreen}");
    }

    private void RefreshGoLiveBtn()
    {
        if (GoLiveBtn == null || GoLiveText == null) return;
        var live = _output?.IsFullscreen == true && !_output.WallActive;
        // O botão é uma AÇÃO, não um modo: quando a saída está no projetor
        // ele diz VOLTAR. "PREVIEW" aqui fazia o operador pensar que existia
        // uma cena de preview separada da composition.
        GoLiveText.Text = live ? "VOLTAR" : "GO LIVE";
        GoLiveBtn.ToolTip = live
            ? "Voltar: encerra a tela cheia e deixa a COMPOSITION só no console. [F11 alterna]"
            : "GO LIVE: envia a COMPOSITION ao projetor (tela 2 se houver; senão tela 1). O PREVIEW fica no console. [F11 alterna]";
        GoLiveBtn.Style = (Style)FindResource(live ? "SegBtn" : "SegBtnOn");
    }

    private void PanicBtn_Click(object sender, RoutedEventArgs e) => PanicAll();

    private bool _panicActive;

    private void PanicAll()
    {
        // Second press acknowledges: the blackout lifts (live media returns)
        // but the FX kill stays — modules are re-armed individually (G/S...).
        if (_panicActive)
        {
            _panicActive = false;
            if (_render != null) _render.Blackout = false;
            PanicBtn.Background = (Brush)FindResource("Panel");
            if (DeckPanicBtn != null) DeckPanicBtn.Style = (Style)FindResource("SegBtn");
            StatusText.Text = "Status: PANIC reconhecido — saída de volta (FX seguem desligados; G/S religam)";
            return;
        }
        // True emergency blackout: the projector goes dark at once, media
        // included. Project state is untouched; lifting it resumes the show.
        if (_render != null) _render.Blackout = true;
        _shader?.SetEnabled(false);
        _generative?.SetEnabled(false);
        _piano?.SetEnabled(false);
        _cinema?.Pause();
        _advancedOutput?.SetTestCard(false);
        // Panic also drops the editor overlays — a panicked show should not
        // leave mapping wireframes or hint panels over the output.
        if (MappingOverlay.Visibility == Visibility.Visible) ToggleMappingEditor();
        if (AdvancedOutputOverlay.Visibility == Visibility.Visible) CloseAdvancedOutputOverlay();
        _panicActive = true;
        PanicBtn.Background = (Brush)FindResource("Red");
        if (DeckPanicBtn != null) DeckPanicBtn.Style = (Style)FindResource("SegBtnOn");
        _project?.MarkDirty("panic");
        StatusText.Text = "Status: PANIC — saída preta + FX desligados (clique de novo: imagem volta, FX seguem off)";
        _logger?.Warn("[PANIC] blackout on, shader/generative/piano off, cinema paused, test card cleared, editors closed");
    }

    private void VtModeBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string mode } || _scenes == null || _project == null) return;
        var found = FindVideoLayer();
        if (found == null) return;
        var (_, data, _) = found.Value;
        _scenes.SetLayerTransport(found.Value.DataIndex, mode, data.InPoint, data.OutPoint, data.Speed);
        _project.MarkDirty("ui-transport");
        _layerSig = "";
    }

    // SET IN/OUT buttons: same action as the I/O keys (mark the loop region at
    // the current playhead), for operators driving with the mouse.
    // AUDIO do transport: liga/desliga a trilha do clipe na mix da composição
    // (VideoAudioBus segue o PositionSeconds — seek/loop/in-out sincronizam).
    private void VtAudioBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_scenes == null || _project == null) return;
        var found = FindVideoLayer();
        if (found == null)
        {
            StatusText.Text = "Status: sem vídeo para ligar áudio";
            return;
        }
        var (_, data, _) = found.Value;
        data.AudioEnabled = !data.AudioEnabled;
        _project.MarkDirty("ui-layer-audio");
        _layerSig = "";
        RefreshTransport();
        StatusText.Text = data.AudioEnabled
            ? $"Status: áudio do clipe ON — {Path.GetFileName(data.MediaUri)}"
            : "Status: áudio do clipe OFF";
    }

    // EJECT: descarrega o clipe da layer de video ("sair do video") — a
    // layer sobrevive como EMPTY/GEN com rect/shader preservados.
    private void VtEjectBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_scenes == null || _project == null) return;
        var found = FindVideoLayer();
        if (found == null) return;
        var name = Path.GetFileName(found.Value.Data.MediaUri);
        if (!_scenes.EjectLayerMedia(found.Value.Layer)) return;
        _layerSig = "";
        RefreshTransport();
        StatusText.Text = $"Status: clipe ejetado — {name} (layer virou EMPTY/GEN)";
    }

    private void VtInOutBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string which } || _scenes == null || _project == null) return;
        var found = FindVideoLayer();
        if (found == null || found.Value.Layer.Source is not IVideoTransport transport)
        {
            StatusText.Text = "Status: sem vídeo com transporte para marcar IN/OUT";
            return;
        }
        var (di, data, _) = found.Value;
        var pos = transport.PositionSeconds;
        if (string.Equals(which, "in", StringComparison.OrdinalIgnoreCase))
        {
            _scenes.SetLayerTransport(di, data.Loop, pos, data.OutPoint, data.Speed);
            StatusText.Text = $"Status: IN marcado em {FmtTc(pos)}";
        }
        else
        {
            _scenes.SetLayerTransport(di, data.Loop, data.InPoint, pos, data.Speed);
            StatusText.Text = $"Status: OUT marcado em {FmtTc(pos)}";
        }
        _project.MarkDirty("ui-transport");
        RefreshTransport();
    }

    private void VtSpeedSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_uiSync) return;
        VtSpeedText.Text = $"{e.NewValue:F2}x";
        var found = FindVideoLayer();
        if (found == null || _scenes == null || _project == null) return;
        var (_, data, _) = found.Value;
        _scenes.SetLayerTransport(found.Value.DataIndex, data.Loop, data.InPoint, data.OutPoint, e.NewValue);
        _project.MarkDirty("ui-transport");
    }

    // Piano sensitivity (GitHub webcam-piano standard: threshold tuned live to
    // the camera/environment). Slider is LOG scale 0..1 -> threshold
    // 0.002..0.15, so the useful low end gets most of the travel.
    private void PianoThresholdSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_uiSync || _piano == null || _project == null) return;
        var t = 0.002 * Math.Pow(75.0, Math.Clamp(e.NewValue, 0.0, 1.0));
        _piano.Settings.Threshold = t;
        if (PianoThresholdText != null) PianoThresholdText.Text = $"{t:F3}";
        _project.MarkDirty("ui-piano-threshold");
    }

    private static string PianoNoteName(int n)
    {
        string[] names = { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };
        return $"{names[((n % 12) + 12) % 12]}{n / 12 - 1}";
    }

    private void PianoParamSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_uiSync || _piano == null || _project == null) return;
        var s = _piano.Settings;
        var tag = (sender as FrameworkElement)?.Tag as string;
        switch (tag)
        {
            case "decay":
                s.Decay = e.NewValue;
                if (PianoDecayText != null) PianoDecayText.Text = $"{e.NewValue:F2}";
                break;
            case "velocity":
                s.VelocityMult = e.NewValue;
                if (PianoVelocityText != null) PianoVelocityText.Text = $"{e.NewValue:F0}";
                break;
            case "root":
                s.RootNote = (int)Math.Round(e.NewValue);
                if (PianoRootText != null) PianoRootText.Text = $"{s.RootNote} {PianoNoteName(s.RootNote)}";
                break;
            default:
                return;
        }
        _project.MarkDirty("ui-piano-param");
    }

    // Grid square size presets: + bigger squares (fewer pads), - smaller.
    private void PianoGridBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string dir } || _piano == null) return;
        var delta = string.Equals(dir, "plus", StringComparison.OrdinalIgnoreCase) ? 1 : -1;
        if (_piano.CycleGridSize(delta))
        {
            if (PianoGridText != null) PianoGridText.Text = $"{_piano.Settings.GridX}x{_piano.Settings.GridY}";
            StatusText.Text = $"Status: grade do piano {_piano.Settings.GridX}x{_piano.Settings.GridY}";
        }
    }

    private void PianoScaleBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_piano == null) return;
        if (_piano.CycleScale(1))
        {
            if (PianoScaleBtn != null) PianoScaleBtn.Content = $"ESCALA: {_piano.Settings.Scale}";
            StatusText.Text = $"Status: escala do piano {_piano.Settings.Scale}";
        }
    }

    private void GenModeBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string mode } || _generative == null) return;
        if (_generative.Enabled
            && string.Equals(_generative.Mode, mode, StringComparison.OrdinalIgnoreCase))
        {
            _generative.SetEnabled(false);
            StatusText.Text = "Status: generative off";
        }
        else
        {
            _generative.SelectMode(mode);
            StatusText.Text = $"Status: generative {mode}";
        }
    }

    private void VideoOnlyBtn_Click(object sender, RoutedEventArgs e)
    {
        // "Só vídeo" = desligar FX globais (shader/generativo) para ver/registrar
        // apenas a composição de mídia. Coerente com VJ: FX são camadas de cima;
        // desligar = tira as camadas de cima e sobra o vídeo.
        _shader?.SetEnabled(false);
        _generative?.SetEnabled(false);
        RefreshGenerativePanel();
        StatusText.Text = "Status: só vídeo (shader/generativo desligados)";
    }

    private void GenParamSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_uiSync || _generative == null || _project == null) return;
        var s = _generative.Settings;
        var tag = (sender as FrameworkElement)?.Tag as string;
        switch (tag)
        {
            case "speed": s.Speed = e.NewValue; GenSpeedVal.Text = $"{e.NewValue:F2}"; break;
            case "scale": s.Scale = e.NewValue; GenScaleVal.Text = $"{e.NewValue:F2}"; break;
            case "trail": s.Trail = e.NewValue; GenTrailVal.Text = $"{e.NewValue:F2}"; break;
            case "seed": s.Seed = (int)Math.Round(e.NewValue); GenSeedVal.Text = s.Seed.ToString(); break;
            case "alpha": s.Alpha = Math.Clamp(e.NewValue, 0, 1); GenAlphaVal.Text = $"{s.Alpha:F2}"; break;
            case "detail": s.Detail = e.NewValue; GenDetailVal.Text = $"{e.NewValue:F2}"; break;
            case "color": s.Color = e.NewValue; GenColorVal.Text = $"{e.NewValue:F2}"; break;
            case "react": s.React = e.NewValue; GenReactVal.Text = $"{e.NewValue:F2}"; break;
            case "symmetry": s.Symmetry = Math.Round(e.NewValue); GenSymVal.Text = $"{(int)s.Symmetry}"; break;
        }
        _project.MarkDirty("ui-generative");
    }

    // ================= Output transform (scale/pos) =================

    private void ApplyOutputTransform()
    {
        var t = _project?.Current.OutputTransform;
        if (t == null || _render == null) return;
        _render.SetOutputTransform(t.Scale, t.OffsetX, t.OffsetY,
            t.Rotation, t.MirrorX, t.MirrorY,
            t.CropLeft, t.CropTop, t.CropRight, t.CropBottom);
    }

    private void SyncOutputTransformUi()
    {
        var t = _project?.Current.OutputTransform;
        if (t == null) return;
        _uiSync = true;
        try
        {
            OutScaleSlider.Value = Math.Clamp(t.Scale, 0.25, 3.0);
            OutPosXSlider.Value = Math.Clamp(t.OffsetX, -1.0, 1.0);
            OutPosYSlider.Value = Math.Clamp(t.OffsetY, -1.0, 1.0);
            OutRotSlider.Value = Math.Clamp(t.Rotation, -180.0, 180.0);
            OutCropLSlider.Value = Math.Clamp(t.CropLeft, 0.0, 0.45);
            OutCropRSlider.Value = Math.Clamp(t.CropRight, 0.0, 0.45);
            OutCropTSlider.Value = Math.Clamp(t.CropTop, 0.0, 0.45);
            OutCropBSlider.Value = Math.Clamp(t.CropBottom, 0.0, 0.45);
            OutMirrorXBtn.IsChecked = t.MirrorX;
            OutMirrorYBtn.IsChecked = t.MirrorY;
            OutScaleText.Text = $"{t.Scale:F2}";
            OutPosXText.Text = $"{t.OffsetX:+0.00;-0.00;0.00}";
            OutPosYText.Text = $"{t.OffsetY:+0.00;-0.00;0.00}";
            OutRotText.Text = $"{t.Rotation:+0;-0;0}°";
            SyncCropTexts(t);
        }
        finally { _uiSync = false; }
    }

    private void SyncCropTexts(OutputTransformSettings t)
    {
        OutCropLText.Text = $"{t.CropLeft:P0} / {t.CropRight:P0}";
        OutCropTText.Text = $"{t.CropTop:P0} / {t.CropBottom:P0}";
    }

    private void OutRotSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_uiSync || _project == null) return;
        _project.Current.OutputTransform.Rotation = e.NewValue;
        OutRotText.Text = $"{e.NewValue:+0;-0;0}°";
        ApplyOutputTransform();
        _project.MarkDirty("ui-output");
    }

    private void OutMirror_Changed(object sender, RoutedEventArgs e)
    {
        if (_uiSync || _project == null) return;
        _project.Current.OutputTransform.MirrorX = OutMirrorXBtn.IsChecked == true;
        _project.Current.OutputTransform.MirrorY = OutMirrorYBtn.IsChecked == true;
        ApplyOutputTransform();
        _project.MarkDirty("ui-output");
    }

    private void OutCropLSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_uiSync || _project == null) return;
        _project.Current.OutputTransform.CropLeft = e.NewValue;
        SyncCropTexts(_project.Current.OutputTransform);
        ApplyOutputTransform();
        _project.MarkDirty("ui-output");
    }

    private void OutCropRSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_uiSync || _project == null) return;
        _project.Current.OutputTransform.CropRight = e.NewValue;
        SyncCropTexts(_project.Current.OutputTransform);
        ApplyOutputTransform();
        _project.MarkDirty("ui-output");
    }

    private void OutCropTSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_uiSync || _project == null) return;
        _project.Current.OutputTransform.CropTop = e.NewValue;
        SyncCropTexts(_project.Current.OutputTransform);
        ApplyOutputTransform();
        _project.MarkDirty("ui-output");
    }

    private void OutCropBSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_uiSync || _project == null) return;
        _project.Current.OutputTransform.CropBottom = e.NewValue;
        SyncCropTexts(_project.Current.OutputTransform);
        ApplyOutputTransform();
        _project.MarkDirty("ui-output");
    }

    private void OutScaleSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_uiSync || _project == null) return;
        _project.Current.OutputTransform.Scale = e.NewValue;
        OutScaleText.Text = $"{e.NewValue:F2}";
        ApplyOutputTransform();
        _project.MarkDirty("ui-output");
    }

    private void OutPosXSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_uiSync || _project == null) return;
        _project.Current.OutputTransform.OffsetX = e.NewValue;
        OutPosXText.Text = $"{e.NewValue:+0.00;-0.00;0.00}";
        ApplyOutputTransform();
        _project.MarkDirty("ui-output");
    }

    private void OutPosYSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_uiSync || _project == null) return;
        _project.Current.OutputTransform.OffsetY = e.NewValue;
        OutPosYText.Text = $"{e.NewValue:+0.00;-0.00;0.00}";
        ApplyOutputTransform();
        _project.MarkDirty("ui-output");
    }

    private void OutResetBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_project == null) return;
        var t = _project.Current.OutputTransform;
        t.Scale = 1.0;
        t.OffsetX = 0;
        t.OffsetY = 0;
        t.Rotation = 0;
        t.MirrorX = false;
        t.MirrorY = false;
        t.CropLeft = t.CropTop = t.CropRight = t.CropBottom = 0;
        SyncOutputTransformUi();
        ApplyOutputTransform();
        _project.MarkDirty("ui-output");
    }

    /// <summary>
    /// Args de teste (smokes e force-enables) sujam o documento em memória e o
    /// autosave/shutdown save persistia esse estado — surfaces "Smoke",
    /// cinema ligado etc. sobreviviam ao teste. Snapshot do arquivo antes de
    /// rodar e restauração no fechamento; smokes de persistência
    /// (roundtrip/autosave) são excluídos porque testam o save de propósito.
    /// </summary>
    private void CaptureSmokeProjectSnapshot()
    {
        if (_project == null || _smokeProjectRoundtrip || _smokeAutosave) return;
        var ephemeral = _smokeSeconds > 0 || _simulateFailureAt >= 0 || _freezeAtSeconds > 0 || _soakSwitchSeconds > 0 ||
            _smokeCinema || _smokeGenerative || _smokeVideoArt || _smokeShader || _smokeAudio ||
            _smokePiano || _smokeMidi || _smokeRecord || _smokeMedia || _smokeWebcam ||
            _smokeVideo || _smokeOutput || _smokeLatency || _smokeScenes || _smokeMapping ||
            _smokeWall || _smokeTracking || _smokeKinect || _smokeKinectSource ||
            _pianoArg || _audioArg || _shaderArg != null || _generativeArg || _cinemaArg ||
            _uvRemapArg || _wallRequested;
        if (!ephemeral) return;
        try
        {
            var path = _project.ProjectPath;
            _smokeProjectSnapshotPath = path;
            _smokeProjectSnapshot = File.Exists(path) ? File.ReadAllBytes(path) : null;
            _logger?.Info($"[SMOKE] project snapshot armed ({_smokeProjectSnapshot?.Length ?? 0} bytes)");
        }
        catch (Exception ex)
        {
            _logger?.Warn($"[SMOKE] project snapshot failed: {ex.Message}");
        }
    }

    private void RestoreSmokeProjectSnapshot()
    {
        if (_smokeProjectSnapshotPath == null) return;
        try
        {
            if (_smokeProjectSnapshot == null)
            {
                if (File.Exists(_smokeProjectSnapshotPath)) File.Delete(_smokeProjectSnapshotPath);
            }
            else
            {
                File.WriteAllBytes(_smokeProjectSnapshotPath, _smokeProjectSnapshot);
            }
            _logger?.Info("[SMOKE] project file restored to pre-run snapshot");
        }
        catch (Exception ex)
        {
            _logger?.Warn($"[SMOKE] project snapshot restore failed: {ex.Message}");
        }
    }

    private DispatcherTimer? _displaySettleTimer;

    private void OnSystemDisplaySettingsChanged(object? sender, EventArgs e)
    {
        // Coalesce bursts and let the OS settle before touching windows —
        // same rationale as OutputModule's settle timer (real HDMI
        // hot-unplug froze the UI when geometry was touched mid-teardown).
        _displaySettleTimer?.Stop();
        _displaySettleTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(750) };
        _displaySettleTimer.Tick += (_, _) =>
        {
            _displaySettleTimer?.Stop();
            OnDisplayTopologyChanged();
        };
        _displaySettleTimer.Start();
    }

    private void Window_Closed(object sender, EventArgs e)
    {
        try
        {
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnSystemDisplaySettingsChanged;
            _displaySettleTimer?.Stop();
            StopRenderLoop();
            // The program-out window cancels external closes by design —
            // close it through the owner path before the app tears down.
            _programOutWindow?.CloseFromOwner();
            _programOutWindow = null;
            _smokeTimer.Stop();
            _recorder?.Stop();
            _ndiSender?.Dispose();
            if (_fpsSamples > 0) LogSmokeSummary();
            _modules?.ShutdownAll();
            _logger?.Info("=== shutdown clean ===");
        }
        finally
        {
            RestoreSmokeProjectSnapshot();
            _logger?.Dispose();
            _logger = null;
        }
    }
}
