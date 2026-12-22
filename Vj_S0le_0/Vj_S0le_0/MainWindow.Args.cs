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
/// I7 — argumentos de linha de comando: campos _*Arg/_smoke*Arg,
/// ParseArgs, ParseIntList e DefaultWallScreens. Extraido de
/// MainWindow.xaml.cs sem mudanca de logica (partial class).
/// </summary>
public partial class MainWindow
{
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

}
