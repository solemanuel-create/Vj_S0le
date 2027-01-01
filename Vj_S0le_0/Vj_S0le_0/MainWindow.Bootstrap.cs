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

/// <summary>
/// Composition root: construcao e fiacao dos modulos do app.
/// </summary>
public partial class MainWindow : System.Windows.Window
{
    /// <summary>
    /// Composition root do app: cria e liga todos os modulos (projeto, midia, render, audio, shader,
    /// generativo, cinema, tracking, mapping, luz, NDI, OSC) na ordem de dependencia e registra
    /// cada um no ModuleManager. Chamado por Window_Loaded antes de TryInitialize().
    /// </summary>
    private void BootstrapModules(FileLogger logger)
    {
        _logger = logger;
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
        _output = new OutputModule(this, _logger, _ => OnOutputChromeChanged());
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
    }

}
