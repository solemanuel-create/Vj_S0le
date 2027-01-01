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
    /// <summary>Logger de sessao (logs/session-*.log), criado em Window_Loaded.</summary>
    private FileLogger? _logger;
    /// <summary>Gerenciador do ciclo de vida (Initialize/Update/Render/Shutdown) dos modulos.</summary>
    private ModuleManager? _modules;
    /// <summary>Modulo de render OpenGL (composicao, shaders, Program Out).</summary>
    private RenderModule? _render;
    /// <summary>Modulo de projeto (documento, autosave, carga/salvamento).</summary>
    private ProjectModule? _project;
    /// <summary>Modulo de fontes de midia (webcam, video, NDI, Kinect) e cache.</summary>
    private MediaModule? _media;
    /// <summary>Modulo de saidas (janelas, telas, Program Out).</summary>
    private OutputModule? _output;
    /// <summary>Modulo de cenas/layers (troca, transicoes, estado ao vivo).</summary>
    private SceneModule? _scenes;
    /// <summary>Modulo de mapeamento de superficies (quads/UV).</summary>
    private MappingModule? _mapping;
    /// <summary>Modulo de saida avancada (slices, mesh, mascaras).</summary>
    private AdvancedOutputModule? _advancedOutput;
    /// <summary>Modulo MIDI (entrada/saida, mapeamento de acoes).</summary>
    private MidiModule? _midi;
    /// <summary>Modulo de piano/teclado virtual via webcam.</summary>
    private PianoModule? _piano;
    /// <summary>Enviador NDI de saida do programa.</summary>
    private Media.NdiSender? _ndiSender;
    /// <summary>Modulo de audio (captura, FFT, bandas, BPM, saida monitorada).</summary>
    private AudioModule? _audio;
    /// <summary>Modulo de shaders (biblioteca, selecao, thumbnails, uniformes).</summary>
    private ShaderModule? _shader;
    /// <summary>Modulo generativo (fontes procedurais, incluindo Poporo).</summary>
    private GenerativeModule? _generative;
    /// <summary>Modulo de cinema/cues (playlist e disparo de cenas).</summary>
    private CinemaModule? _cinema;
    /// <summary>Modulo de agendamento (itens por dia/horario).</summary>
    private Scheduler.SchedulerModule? _scheduler;
    /// <summary>Modulo de iluminacao (DMX, Art-Net, sACN, patches, fixtures).</summary>
    private Lighting.LightingModule? _lighting;
    /// <summary>Modulo OSC (entrada/saida de mensagens).</summary>
    private Osc.OscModule? _osc;
    /// <summary>Indice do item selecionado na lista do agendador (-1 = nada).</summary>
    private int _schedulerSelectedIndex = -1;
    /// <summary>Assinatura da ultima lista de agendamento desenhada (evita rebuild).</summary>
    private string _schedulerRowsSignature = "";
    /// <summary>Guards de reentrancia da sincronizacao UI (Console/Audio/Lighting/Osc/ProgramOut/Scheduler).</summary>
    private readonly UiSyncState _uiSyncGuards = new();
    /// <summary>Indica se os botoes de dias do agendador ja foram construidos.</summary>
    private bool _schedulerDaysBuilt;
    /// <summary>--smoke-cinema ligado.</summary>
    private bool _smokeCinema;
    /// <summary>Smoke de cinema concluido.</summary>
    private bool _smokeCinemaDone;
    /// <summary>Resumo textual do smoke de cinema.</summary>
    private string? _smokeCinemaStatus;
    /// <summary>Backup JSON das cenas antes do smoke de cinema.</summary>
    private string _cinemaSmokeOldJson = "";
    /// <summary>--smoke-generative ligado.</summary>
    private bool _smokeGenerative;
    /// <summary>Smoke generativo concluido.</summary>
    private bool _smokeGenerativeDone;
    /// <summary>Resumo textual do smoke generativo.</summary>
    private string? _smokeGenerativeStatus;
    /// <summary>--generative recebido na CLI.</summary>
    private bool _generativeArg;
    /// <summary>--cinema recebido na CLI.</summary>
    private bool _cinemaArg;
    /// <summary>--ltc-demo ligado (sinal LTC sintetico).</summary>
    private bool _ltcDemo;
    /// <summary>Caminho de arquivo PCM/audio passado via CLI.</summary>
    private string? _pcmFileArg;
    /// <summary>--smoke-video-art ligado.</summary>
    private bool _smokeVideoArt;
    /// <summary>Smoke de videoarte concluido.</summary>
    private bool _smokeVideoArtDone;
    /// <summary>Resumo textual do smoke de videoarte.</summary>
    private string? _smokeVideoArtStatus;
    /// <summary>Smoke de videoarte ja iniciou a reproducao.</summary>
    private bool _videoArtSmokeStarted;
    /// <summary>Menor posicao de reproducao observada no smoke de videoarte.</summary>
    private double _videoArtMinPos = double.MaxValue;
    /// <summary>Maior posicao de reproducao observada no smoke de videoarte.</summary>
    private double _videoArtMaxPos;
    /// <summary>Indica se o smoke de videoarte observou reproducao reversa (ping-pong).</summary>
    private bool _videoArtSawReverse;
    /// <summary>Posicao anterior do playback no smoke de videoarte (-1 = sem amostra).</summary>
    private double _videoArtPrevPos = -1;
    /// <summary>Backup JSON das cenas antes do smoke de videoarte.</summary>
    private string _videoArtSmokeOldJson = "";
    /// <summary>Indice da cena criada para o smoke de videoarte (-1 = nenhuma).</summary>
    private int _videoArtSmokeScene = -1;
    /// <summary>--smoke-shader ligado.</summary>
    private bool _smokeShader;
    /// <summary>Smoke de shaders concluido.</summary>
    private bool _smokeShaderDone;
    /// <summary>Estagio atual da maquina de estados do smoke de shader.</summary>
    private int _shaderSmokeStage;
    /// <summary>Prazo limite do estagio atual do smoke de shader.</summary>
    private DateTimeOffset _shaderSmokeDeadline;
    /// <summary>Resumo textual do smoke de shader.</summary>
    private string? _smokeShaderStatus;
    /// <summary>--shader recebido na CLI (modo/arquivo inicial).</summary>
    private string? _shaderArg;
    /// <summary>--shader-dir recebido na CLI (diretorio de shaders).</summary>
    private string? _shaderDirArg;
    /// <summary>Smoke shader: biblioteca carregou.</summary>
    private bool _shaderSmokeLibOk;
    /// <summary>Smoke shader: shader padrao compilou/desenhou.</summary>
    private bool _shaderSmokePassOk;
    /// <summary>Smoke shader: shader ISF compilou/desenhou.</summary>
    private bool _shaderSmokeIsfOk;
    /// <summary>Smoke shader: alias legado resolveu.</summary>
    private bool _shaderSmokeAliasOk;
    /// <summary>Smoke shader: troca a quente funcionou.</summary>
    private bool _shaderSmokeHotOk;
    /// <summary>Smoke shader: falha de compilacao tratada sem crash.</summary>
    private bool _shaderSmokeFailOk;
    /// <summary>Smoke shader: selecao persistiu no projeto.</summary>
    private bool _shaderSmokePersistOk;
    /// <summary>Sonda do shader padrao (valor observado / 'na').</summary>
    private string _shaderSmokeProbe = "na";
    /// <summary>Sonda do shader ISF (valor observado / 'na').</summary>
    private string _shaderSmokeIsfProbe = "na";
    /// <summary>Sonda do alias legado (valor observado / 'na').</summary>
    private string _shaderSmokeAliasProbe = "na";
    /// <summary>Sonda da troca a quente (valor observado / 'na').</summary>
    private string _shaderSmokeHotProbe = "na";
    /// <summary>Backup JSON do projeto/selecao de shader antes do smoke.</summary>
    private string _shaderSmokeOldJson = "";
    /// <summary>--smoke-audio ligado.</summary>
    private bool _smokeAudio;
    /// <summary>Smoke de audio concluido.</summary>
    private bool _smokeAudioDone;
    /// <summary>Resumo textual do smoke de audio.</summary>
    private string? _smokeAudioStatus;
    /// <summary>--audio-in recebido na CLI (especificacao de entrada).</summary>
    private string? _audioInSpec;
    /// <summary>--audio recebido na CLI (ativa processamento de audio).</summary>
    private bool _audioArg;
    /// <summary>--audio-driver recebido na CLI.</summary>
    private string? _audioDriverArg;
    /// <summary>--smoke-piano ligado.</summary>
    private bool _smokePiano;
    /// <summary>Smoke do piano concluido.</summary>
    private bool _smokePianoDone;
    /// <summary>Modulo Kinect (tracking/presenca via bridge).</summary>
    private Vj_S0le_0.Kinect.KinectModule? _kinect;
    /// <summary>Modulo de tracking generico (blobs/presenca).</summary>
    private Vj_S0le_0.Tracking.TrackingModule? _tracking;
    /// <summary>--smoke-kinect ligado.</summary>
    private bool _smokeKinect;
    /// <summary>Smoke do Kinect concluido.</summary>
    private bool _smokeKinectDone;
    /// <summary>Resumo textual do smoke do Kinect.</summary>
    private string? _smokeKinectStatus;
    /// <summary>--smoke-kinect-source ligado.</summary>
    private bool _smokeKinectSource;
    /// <summary>Smoke de fonte Kinect concluido.</summary>
    private bool _smokeKinectSourceDone;
    /// <summary>--smoke-tracking ligado.</summary>
    private bool _smokeTracking;
    /// <summary>Smoke de tracking concluido.</summary>
    private bool _smokeTrackingDone;
    /// <summary>Resumo textual do smoke de tracking.</summary>
    private string? _smokeTrackingStatus;
    /// <summary>--probe ligado (sondas periodicas de desempenho).</summary>
    private bool _probeArg;
    /// <summary>Instante da proxima sonda de desempenho.</summary>
    private DateTimeOffset _probeNextAt = DateTimeOffset.MinValue;
    /// <summary>Modo Kinect pedido na CLI para iniciar a fonte automaticamente.</summary>
    private string? _startupKinectMode;
    /// <summary>Resumo textual do smoke do piano.</summary>
    private string? _smokePianoStatus;
    /// <summary>--piano recebido na CLI.</summary>
    private bool _pianoArg;
    /// <summary>Especificacao de webcam usada pelo modo piano via CLI.</summary>
    private string? _pianoWebcamSpec;
    /// <summary>--smoke-midi ligado.</summary>
    private bool _smokeMidi;
    /// <summary>Smoke MIDI concluido.</summary>
    private bool _smokeMidiDone;
    /// <summary>Estagio atual do smoke MIDI.</summary>
    private int _midiSmokeStage;
    /// <summary>Prazo limite do estagio atual do smoke MIDI.</summary>
    private DateTimeOffset _midiSmokeDeadline;
    /// <summary>Resumo textual do smoke MIDI.</summary>
    private string? _smokeMidiStatus;
    /// <summary>IDs de acoes mapeadas criadas durante o smoke MIDI.</summary>
    private readonly System.Collections.Generic.List<string> _midiSmokeMappingIds = new();
    /// <summary>Opacidade inicial (antes do evento MIDI) no smoke.</summary>
    private double _midiSmokeOpacity0;
    /// <summary>Opacidade apos o evento MIDI no smoke.</summary>
    private double _midiSmokeOpacity1;
    /// <summary>Tick de inicio do disparo MIDI no smoke.</summary>
    private long _midiSmokeDispatchedStart;
    /// <summary>Tick de inicio do learn MIDI no smoke.</summary>
    private long _midiSmokeLearnStart;
    /// <summary>Alcas (elipses) dos cantos dos quads de mapeamento no overlay.</summary>
    private readonly System.Collections.Generic.List<System.Windows.Shapes.Ellipse> _mappingHandles = new();
    /// <summary>Alcas dos pontos de saida avancada no overlay.</summary>
    private readonly System.Collections.Generic.List<System.Windows.Shapes.Ellipse> _advancedOutputHandles = new();
    /// <summary>Alcas de pontos de malha (mesh) no overlay avancado.</summary>
    private readonly System.Collections.Generic.List<System.Windows.Shapes.Ellipse> _advancedMeshHandles = new();
    /// <summary>Alcas de pontos de mascara no overlay avancado.</summary>
    private readonly System.Collections.Generic.List<System.Windows.Shapes.Ellipse> _advancedMaskHandles = new();
    /// <summary>Retangulos das bounding boxes de slices no overlay avancado.</summary>
    private readonly System.Collections.Generic.List<System.Windows.Shapes.Rectangle> _advancedBBoxHandles = new();
    /// <summary>Indica se o overlay de mapeamento ja foi construido.</summary>
    private bool _mappingOverlayBuilt;
    /// <summary>Indica se o overlay de saida avancada ja foi construido.</summary>
    private bool _advancedOutputOverlayBuilt;
    /// <summary>Painel de mapeamento MIDI aberto.</summary>
    private bool _midiMapOpen;
    /// <summary>Indice da acao MIDI selecionada na lista.</summary>
    private int _midiMapSelected;
    /// <summary>Itens (acao, alvo, rotulo) disponiveis para mapeamento MIDI.</summary>
    private readonly System.Collections.Generic.List<(string Action, int Target, string Label)> _midiMapItems = new();
    /// <summary>Canto do quad em arraste (-1 = nenhum).</summary>
    private int _dragCorner = -1;
    /// <summary>Ponto de saida avancada em arraste (-1 = nenhum).</summary>
    private int _advancedDragPoint = -1;
    /// <summary>Ponto de malha em arraste (-1 = nenhum).</summary>
    private int _advancedDragMeshPoint = -1;
    /// <summary>Ponto de mascara em arraste (-1 = nenhum).</summary>
    private int _advancedDragMaskPoint = -1;
    /// <summary>Ponto de mascara selecionado (-1 = nenhum).</summary>
    private int _selectedMaskPoint = -1;
    /// <summary>Chave da bounding box de slice em arraste (null = nenhuma).</summary>
    private string? _advancedDragBBox;
    /// <summary>Slice em arraste no overlay avancado (null = nenhum).</summary>
    private AdvancedSliceData? _advancedDragSlice;
    /// <summary>Offset UV capturado ao iniciar o arraste da bounding box.</summary>
    private System.Windows.Point _advancedBBoxGrabUV;
    /// <summary>Indica se o offset de captura da bbox ja foi inicializado.</summary>
    private bool _advancedBBoxGrabInit;
    /// <summary>Copia dos pontos da malha antes do arraste (para cancelar).</summary>
    private System.Collections.Generic.List<AdvancedPoint>? _advancedMeshSnapshot;
    /// <summary>Overlay avancado em modo pan.</summary>
    private bool _advancedPanning;
    /// <summary>Ponto de inicio do pan do overlay avancado.</summary>
    private System.Windows.Point _advancedPanStart;
    /// <summary>Zoom do overlay avancado (1.0 = 100%).</summary>
    private double _advancedZoom = 1.0;
    /// <summary>Deslocamento atual do pan do overlay avancado.</summary>
    private System.Windows.Point _advancedPan;
    /// <summary>Retangulos de hit-test dos quads de mapeamento no canvas.</summary>
    private readonly System.Collections.Generic.List<System.Windows.Shapes.Rectangle> _mappingHitRects = new();
    /// <summary>Retangulos de hit-test dos elementos do overlay avancado.</summary>
    private readonly System.Collections.Generic.List<System.Windows.Shapes.Rectangle> _advancedHitRects = new();
    /// <summary>Clip X (normalizado) do quad de mapeamento em edicao.; Clip Y (normalizado) do quad de mapeamento em edicao.; Clip X do overlay avancado.; Clip Y do overlay avancado.</summary>
    private double _mappingClipX, _mappingClipY, _advancedClipX, _advancedClipY;
    /// <summary>FrameTimer do loop principal (DeltaTime/FPS por janela de 1 s).</summary>
    private readonly FrameTimer _timer = new(1.0);
    /// <summary>DispatcherTimer de 1 s que dirige estagios, prazos e resumo dos smokes.</summary>
    private readonly DispatcherTimer _smokeTimer = new(DispatcherPriority.Normal) { Interval = TimeSpan.FromSeconds(1) };
    // 120ms -> 300ms -> 500ms: RefreshConsoleUi dispara ~20 refreshers (listas,
    // status, faders) que invalidam a arvore WPF inteira — medido como a
    // maior fatia do "tempo invisivel" entre ticks (~40ms/tick de gap).
    // 2Hz continua responsivo para status; partes quentes (meters,
    // preview, overlays) tem caminho proprio por frame.
    /// <summary>Timer lento (2 Hz) de refresh do console; nao repinta overlays nem preview.</summary>
    private readonly DispatcherTimer _uiTimer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(500) };
    /// <summary>Indica se os botoes de modos generativos ja foram criados.</summary>
    private bool _genModesBuilt;
    /// <summary>Botoes de modos generativos (para realce do selecionado).</summary>
    private readonly List<Button> _genModeButtons = new();
    /// <summary>Assinatura da ultima lista de cenas desenhada.</summary>
    private string _sceneSig = "";
    /// <summary>Assinatura da ultima lista de layers desenhada.</summary>
    private string _layerSig = "";
    /// <summary>Assinatura da ultima matriz de cenas/layers desenhada.</summary>
    private string _matrixSig = "";
    /// <summary>Modo de workspace atual ('live' ou outro layout).</summary>
    private string _workspaceMode = "live";
    /// <summary>Indice do layer selecionado no painel.</summary>
    private int _selectedLayerIndex;
    /// <summary>Estado do arraste de opacidade/track de layer (null = sem arraste).</summary>
    private (SceneLayer Layer, double StartOpacity, double StartX, Border Track, Border Fill, TextBlock Val)? _layerOpDrag;
    /// <summary>ID do cue sendo arrastado no painel de cinema.</summary>
    private string? _cinemaDragCueId;
    /// <summary>ID do cue selecionado no painel de cinema.</summary>
    private string? _cinemaSelectedCueId;
    /// <summary>Acao atribuida a novos cues de cinema.</summary>
    private string _cueAction = "scene.switch";
    /// <summary>Retangulos (id, x0, x1) dos cues desenhados na linha do tempo.</summary>
    private readonly List<(string Id, double X0, double X1)> _cinemaCueRects = new();
    /// <summary>Guard reentrante para atualizacoes programaticas da UI.</summary>
    private bool _uiSync;
    /// <summary>Indica que TryInitialize concluiu a inicializacao pesada.</summary>
    private bool _initialized;
    /// <summary>Loop de render ativo (dispara ticks de render/update).</summary>
    private bool _renderLoopActive;
    /// <summary>Contador de frames do loop principal.</summary>
    private long _frameCount;
    /// <summary>Instante do ultimo log de FPS.</summary>
    private double _lastFpsLog;
    /// <summary>Instante de inicio da sessao (telemetria/resumo).</summary>
    private DateTimeOffset _startedAt;
    /// <summary>Duracao do smoke em segundos (0 = sem smoke).</summary>
    private int _smokeSeconds;
    /// <summary>Segundo em que o smoke simula falha de modulo (-1 = nunca).</summary>
    private int _simulateFailureAt = -1;
    /// <summary>Segundo em que o smoke simula congelamento (0 = nunca).</summary>
    private int _freezeAtSeconds;
    /// <summary>Indica se o congelamento simulado ja disparou.</summary>
    private bool _freezeDone;
    /// <summary>Smoke encerra o app ao final (--smoke-exit).</summary>
    private bool _smokeExit;
    /// <summary>Bytes do arquivo de projeto antes do smoke (restauracao).</summary>
    private byte[]? _smokeProjectSnapshot;
    /// <summary>Caminho do projeto cujo snapshot foi guardado.</summary>
    private string? _smokeProjectSnapshotPath;
    /// <summary>Indica se a falha simulada ja foi injetada.</summary>
    private bool _failureSimulated;
    /// <summary>Menor FPS por janela observado no smoke.</summary>
    private double _fpsMin = double.MaxValue;
    /// <summary>Maior FPS por janela observado no smoke.</summary>
    private double _fpsMax = double.MinValue;
    /// <summary>Soma dos FPS por janela (media do smoke).</summary>
    private double _fpsSum;
    /// <summary>Soma dos tempos de render (ms) no smoke.</summary>
    private double _renderMsSum;
    /// <summary>Pior tempo de render (ms) no smoke.</summary>
    private double _renderMsMax;
    /// <summary>Numero de amostras de tempo de render no smoke.</summary>
    private int _renderMsCount;
    /// <summary>Numero de janelas de FPS coletadas no smoke.</summary>
    private int _fpsSamples;
    /// <summary>Numero de amostras de recursos (handles/threads) no smoke.</summary>
    private int _resourceSamples;
    /// <summary>Handles do processo na primeira amostra (-1 = sem amostra).</summary>
    private long _handleFirst = -1;
    /// <summary>Handles do processo na ultima amostra.</summary>
    private long _handleLast;
    /// <summary>Menor contagem de handles observada.</summary>
    private long _handleMin = long.MaxValue;
    /// <summary>Maior contagem de handles observada.</summary>
    private long _handleMax = long.MinValue;
    /// <summary>Threads do processo na primeira amostra (-1 = sem amostra).</summary>
    private int _threadFirst = -1;
    /// <summary>Threads do processo na ultima amostra.</summary>
    private int _threadLast;
    /// <summary>Menor contagem de threads observada.</summary>
    private int _threadMin = int.MaxValue;
    /// <summary>Maior contagem de threads observada.</summary>
    private int _threadMax = int.MinValue;
    /// <summary>Resumo [SMOKE-SUMMARY] ja logado (evita duplicar).</summary>
    private bool _smokeSummaryLogged;
    /// <summary>--smoke-project-roundtrip ligado.</summary>
    private bool _smokeProjectRoundtrip;
    /// <summary>Smoke de roundtrip do projeto concluido.</summary>
    private bool _smokeProjectRoundtripDone;
    /// <summary>--smoke-record ligado.</summary>
    private bool _smokeRecord;
    /// <summary>Smoke de gravacao concluido.</summary>
    private bool _smokeRecordDone;
    /// <summary>Resumo textual do smoke de gravacao.</summary>
    private string? _smokeRecordStatus;
    /// <summary>Tempo decorrido (s) quando o smoke de gravacao iniciou o arquivo.</summary>
    private int _smokeRecordStartElapsed = -1;
    /// <summary>--record recebido na CLI (arquivo de gravacao).</summary>
    private string? _recordArg;
    /// <summary>Gravacao pedida na CLI ja iniciada.</summary>
    private bool _cliRecordStarted;
    /// <summary>Gravador de video ativo (null = nao gravando).</summary>
    private Vj_S0le_0.Media.VideoRecorder? _recorder;
    /// <summary>--smoke-autosave ligado.</summary>
    private bool _smokeAutosave;
    /// <summary>Smoke de autosave concluido.</summary>
    private bool _smokeAutosaveDone;
    /// <summary>--smoke-media ligado.</summary>
    private bool _smokeMedia;
    /// <summary>Smoke de midia concluido.</summary>
    private bool _smokeMediaDone;
    /// <summary>--smoke-webcam ligado.</summary>
    private bool _smokeWebcam;
    /// <summary>Smoke de webcam concluido.</summary>
    private bool _smokeWebcamDone;
    /// <summary>--smoke-video ligado.</summary>
    private bool _smokeVideo;
    /// <summary>Smoke de video concluido.</summary>
    private bool _smokeVideoDone;
    /// <summary>--smoke-output ligado.</summary>
    private bool _smokeOutput;
    /// <summary>Smoke de saida concluido.</summary>
    private bool _smokeOutputDone;
    /// <summary>Resumo textual do smoke de saida.</summary>
    private string? _smokeOutputStatus;
    /// <summary>--smoke-latency ligado.</summary>
    private bool _smokeLatency;
    /// <summary>Resumo textual do smoke de latencia.</summary>
    private string? _smokeLatencyStatus;
    /// <summary>--smoke-scenes ligado.</summary>
    private bool _smokeScenes;
    /// <summary>Smoke de cenas concluido.</summary>
    private bool _smokeScenesDone;
    /// <summary>Resumo textual do smoke de cenas.</summary>
    private string? _smokeScenesStatus;
    /// <summary>Intervalo (s) de troca de cena no soak (0 = desligado).</summary>
    private int _soakSwitchSeconds;
    /// <summary>Tempo decorrido (s) da proxima troca do soak.</summary>
    private int _nextSoakSwitch;
    /// <summary>--smoke-mapping ligado.</summary>
    private bool _smokeMapping;
    /// <summary>--uv-remap ligado (caminho de remap UV na saida avancada).</summary>
    private bool _uvRemapArg;
    /// <summary>Smoke de mapeamento concluido.</summary>
    private bool _smokeMappingDone;
    /// <summary>Estagio atual do smoke de mapeamento.</summary>
    private int _mappingSmokeStage;
    /// <summary>Prazo limite do estagio atual do smoke de mapeamento.</summary>
    private DateTimeOffset _mappingSmokeDeadline;
    /// <summary>Resumo textual do smoke de mapeamento.</summary>
    private string? _smokeMappingStatus;
    /// <summary>Sonda do smoke de mapeamento (valor observado / 'na').</summary>
    private string _mappingSmokeProbe = "na";
    /// <summary>Indica se a sonda de mapeamento ja foi resetada.</summary>
    private bool _mappingProbeReset;
    /// <summary>Contagem de frames no inicio do smoke de mapeamento.</summary>
    private long _mappingSmokeStartFrames;
    /// <summary>Instante de inicio do smoke de mapeamento.</summary>
    private DateTimeOffset _mappingSmokeStart;
    /// <summary>Prazo limite do estagio atual do smoke de cenas.</summary>
    private DateTimeOffset _scenesSmokeDeadline;
    /// <summary>Estagio atual do smoke de cenas.</summary>
    private int _scenesSmokeStage;
    /// <summary>Resumo textual do smoke de projeto/roundtrip.</summary>
    private string? _smokeProjectStatus;
    /// <summary>Resumo textual do smoke de autosave.</summary>
    private string? _smokeAutosaveStatus;
    /// <summary>Resumo textual do smoke de midia.</summary>
    private string? _smokeMediaStatus;
    /// <summary>Resumo textual do smoke de webcam.</summary>
    private string? _smokeWebcamStatus;
    /// <summary>Resumo textual do smoke de video.</summary>
    private string? _smokeVideoStatus;
    /// <summary>--media recebido na CLI (arquivo de midia inicial).</summary>
    private string? _mediaFile;
    /// <summary>Especificacao de entrada MIDI da CLI.</summary>
    private string? _midiInSpec;
    /// <summary>Especificacao de saida MIDI da CLI.</summary>
    private string? _midiOutSpec;
    /// <summary>URI da webcam em uso (default 'webcam:default').</summary>
    private string _webcamUri = "webcam:default";
    /// <summary>Indica que a webcam foi preparada/estagiada pelo smoke.</summary>
    private bool _webcamStaged;
    /// <summary>Indica que a URI da webcam veio da CLI.</summary>
    private bool _webcamUriFromArgs;
    /// <summary>--list-cameras ligado (lista dispositivos e sai).</summary>
    private bool _listCameras;
    /// <summary>--list-audio ligado (lista dispositivos de audio e sai).</summary>
    private bool _listAudio;
    /// <summary>Fonte de video aberta pelo smoke de video.</summary>
    private Vj_S0le_0.Media.IMediaSource? _smokeVideoSource;
    /// <summary>Prazo para o smoke de video receber frames.</summary>
    private DateTimeOffset _smokeVideoDeadline;
    /// <summary>Fonte de webcam aberta pelo smoke de webcam.</summary>
    private Vj_S0le_0.Media.IMediaSource? _smokeWebcamSource;
    /// <summary>Prazo para o smoke de webcam receber frames.</summary>
    private DateTimeOffset _smokeWebcamDeadline;
    /// <summary>Fonte de video de arquivo do smoke de midia.</summary>
    private Vj_S0le_0.Media.IMediaSource? _smokeMediaVideo;
    /// <summary>Fonte WebM do smoke de midia.</summary>
    private Vj_S0le_0.Media.IMediaSource? _smokeMediaWebmSource;
    /// <summary>Prazo do estagio atual do smoke de midia.</summary>
    private DateTimeOffset _smokeMediaDeadline;
    /// <summary>Smoke de midia: caso de arquivo ausente tratado corretamente.</summary>
    private bool _smokeMediaMissingOk;
    /// <summary>Smoke de midia: PNG de teste carregado.</summary>
    private bool _smokeMediaPngOk;
    /// <summary>Smoke de midia: JPG de teste carregado.</summary>
    private bool _smokeMediaJpgOk;
    /// <summary>Smoke de midia: arquivo UHD de teste carregado.</summary>
    private bool _smokeMediaUhdOk;
    /// <summary>Smoke de webcam: cena estagiada ja exibida.</summary>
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
    /// <summary>JSON das cenas originais antes do smoke de webcam.</summary>
    private string? _smokeWebcamOldScenes;
    /// <summary>Sonda de pixels do smoke de webcam.</summary>
    private string? _smokeWebcamPixelProbe;
    /// <summary>Sonda pontual de pixel do smoke de webcam.</summary>
    private string? _smokeWebcamProbeOne;
    /// <summary>MediaMode original antes do smoke de webcam (para restaurar).</summary>
    private Vj_S0le_0.Render.MediaFillMode? _smokeMediaModeOld;
    /// <summary>Numero de amostras de FPS coletadas no smoke de webcam.</summary>
    private int _smokeWebcamSamples;
    /// <summary>FPS percentil 50 do smoke de webcam.</summary>
    private double _smokeWebcamP50;
    /// <summary>FPS percentil 95 do smoke de webcam.</summary>
    private double _smokeWebcamP95;
    /// <summary>Resultado do teste MP4 no smoke de midia.</summary>
    private string _smokeMediaMp4 = "no-sample";
    /// <summary>Resultado do teste WebM no smoke de midia.</summary>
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
