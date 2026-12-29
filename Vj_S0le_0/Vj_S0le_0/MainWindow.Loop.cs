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
/// I7 fatia 21 — boot/render loop: TryLoadDefaultMedia, GL init, TryInitialize, render loop, audio meters strip, kinect sync, LTC demo, LocalAudioPlayer, video/local audio feed, audio file/play/cal. Extraido de MainWindow.xaml.cs sem mudanca de logica
/// (partial class — I7).
/// </summary>
public partial class MainWindow
{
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
            // --audio-driver precisa rodar DEPOIS do InitializeAll: o
            // ProjectModule so carrega o arquivo do projeto ali dentro —
            // setar antes seria sobrescrito pelo LoadOrCreate.
            if (_audioDriverArg != null)
                _audio?.SetInputDriver(_audioDriverArg == "wasapi" ? "wasapi" : "mme");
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
            RefreshAudioPanel();
            TryLoadDefaultMedia();
            StartRenderLoop();
            _uiTimer.Tick += (_, _) => OnUiTimerTick();
            _uiTimer.Start();
            UpdateRecordUi();
        }
        catch (Exception ex)
        {
            _logger?.Error("Initialization failed", ex);
            StatusText.Text = "Status: falha na inicializacao";
        }
    }

    // Timer-driven render: CompositionTarget.Rendering only fires when DWM
    // actually composes this window — a fully occluded/minimized console (or
    // a flaky second display) throttles it to ~4 fps and kills the program
    // feed with it. Um pacer proprio (waitable timer de alta resolucao,
    // Core/RenderPacer) posta o tick no Dispatcher em prioridade Render
    // independente de DWM/visibilidade — e fora da quantizacao de 15,625ms
    // do WM_TIMER que prendia o loop em ~47ms/tick. O target_fps cap dentro
    // do OpenGLDraw continua limitando os renders reais.
    // Prioridade Render (não Normal): cada WritePixels dos presents invalida
    // bitmap e o WPF posta callbacks de render NA MESMA prioridade — o tick
    // precisa passar na frente dos callbacks.
    private RenderPacer? _renderPacer;

    private void StartRenderLoop()
    {
        if (_renderLoopActive) return;
        _renderPacer = new RenderPacer(Dispatcher, OnRenderTimerTick);
        // Saida direta em lockstep com o vblank daquele monitor (Core/DisplayVBlank):
        // 1 frame por vblank, sem batimento entre o timer 60Hz e o refresh real.
        // Prioridade: janela ProgramOut; depois o fullscreen/wall da janela
        // principal (OutputModule.FullscreenVBlankTarget). Sem saida direta o
        // pacer segue no waitable timer.
        _renderPacer.VBlankTarget = () =>
        {
            var w = _programOutWindow;
            if (w != null)
            {
                var (x, y, tw, th) = w.OutputVBlankTarget;
                if (tw > 0 && th > 0) return (x, y, tw, th);
            }
            return _output?.FullscreenVBlankTarget;
        };
        TimerResolution.Begin();
        _renderLoopActive = true;
        _logger?.Info("Render loop: RenderPacer (waitable timer alta resolucao -> vblank lockstep na saida) -> RenderGlFrame (Manual, WriteableBitmap present)");
    }

    private void StopRenderLoop()
    {
        if (!_renderLoopActive) return;
        _renderPacer?.Dispose();
        _renderPacer = null;
        TimerResolution.End();
        _renderLoopActive = false;
    }

    // Interval ~= frame interval: every RenderGlFrame pays a full-frame
    // GPU->CPU ReadPixels + WritePixels, so ticking faster than the target
    // fps would burn bandwidth/CPU for frames the cap discards anyway.
    // Piso de 33ms (~30Hz): aumentado de 25ms para reduzir contencao do
    // dispatcher WPF — tick_ms estava em ~138ms. Com dispatcher Background
    // a 500ms, espacar mais o render reduz disputa. Re-read cada tick para
    // refletir mudancas de projeto sem reiniciar.
    private void OnRenderTimerTick()
    {
        if (!_renderLoopActive || !_initialized || _modules == null) return;
        var targetFps = _project?.Current.Settings.TargetFps ?? 0;
        var fps = targetFps > 0 ? Math.Clamp(targetFps, 30, 120) : 60;
        // Intervalo segue o target_fps do projeto (default 60), com teto de
        // 60fps (render acima do refresh tipico de saida nao agrega). O pacer
        // de alta resolucao cumpre o intervalo; se o trabalho passar dele o
        // loop vira back-to-back sozinho (sem rajada), entao cenas pesadas
        // continuam se auto-regulando.
        var intervalMs = Math.Max(1000.0 / fps, 1000.0 / 60.0);
        if (_renderPacer != null && Math.Abs(_renderPacer.IntervalMs - intervalMs) > 0.5)
            _renderPacer.IntervalMs = intervalMs;
        var doRenderSw = System.Diagnostics.Stopwatch.StartNew();
        RenderGlFrame();
        doRenderSw.Stop();
        _doRenderMsSum += doRenderSw.Elapsed.TotalMilliseconds;
        _doRenderMsCount++;
        // Gap tick-a-tick: período real do dispatcher vs trabalho medido —
        // a diferença é tempo "invisível" (callbacks WPF, GC, waits nativos).
        var tickNow = Environment.TickCount64;
        if (_lastTickMs != 0)
        {
            var gap = tickNow - _lastTickMs;
            _tickGapSum += gap;
            _tickGapCount++;
            _tickEwmaMs = _tickEwmaMs <= 0 ? gap : _tickEwmaMs * 0.9 + gap * 0.1;
        }
        _lastTickMs = tickNow;
        var now = DateTimeOffset.UtcNow;
        if (_perfLogAt == DateTimeOffset.MinValue) _perfLogAt = now;
        if ((now - _perfLogAt).TotalSeconds >= 10)
        {
            var secs = (now - _perfLogAt).TotalSeconds;
            _logger?.Debug(
                $"[PERF] update_ms {(_updateMsCount > 0 ? _updateMsSum / _updateMsCount : 0):F1}" +
                $" render_ms {(_perfRenderMsCount > 0 ? _perfRenderMsSum / _perfRenderMsCount : 0):F1}/{_perfRenderMsMax:F0}" +
                $" doderender_ms {(_doRenderMsCount > 0 ? _doRenderMsSum / _doRenderMsCount : 0):F1}" +
                $" read_px {(_glReadMsCount > 0 ? _glReadMsSum / _glReadMsCount : 0):F1}/{_glReadMsMax:F0}" +
                $" write_px {(_glWriteMsCount > 0 ? _glWriteMsSum / _glWriteMsCount : 0):F1}/{_glWriteMsMax:F0}" +
                $" pres {_glPresentCount}" +
                $" frames {_doRenderMsCount} in {secs:F0}s" +
                $" tick_ms {(_tickGapCount > 0 ? _tickGapSum / _tickGapCount : 0):F0}" +
                $" heap_mb {(GC.GetTotalMemory(false) / 1048576)}" +
                $" | passes {_render?.ConsumePassStatsWindow()}");
            _updateMsSum = 0; _updateMsCount = 0;
            _perfRenderMsSum = 0; _perfRenderMsCount = 0; _perfRenderMsMax = 0;
            _doRenderMsSum = 0; _doRenderMsCount = 0;
            _glReadMsSum = 0; _glReadMsCount = 0; _glReadMsMax = 0;
            _glWriteMsSum = 0; _glWriteMsCount = 0; _glWriteMsMax = 0; _glPresentCount = 0;
            _tickGapSum = 0; _tickGapCount = 0; _lastTickMs = 0;
            _perfLogAt = now;
        }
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
        // Em show os meters do console nao sao o output — pular o update
        // evita ~5 invalidacoes de layout WPF por segundo na UI thread.
        if (_render?.ProgramOutEnabled == true) return;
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
    private float[]? _ltcDemoChunk;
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
        if (_ltcDemoChunk == null || _ltcDemoChunk.Length < need)
            _ltcDemoChunk = new float[Math.Max(need, _ltcDemoChunk?.Length ?? 0)];
        Array.Copy(_ltcDemoPcm, _ltcDemoPos, _ltcDemoChunk, 0, need);
        _ltcDemoPos += need;
        _audio.InjectExternalPcm(_ltcDemoChunk.AsSpan(0, need), _audio.SampleRate);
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
        // Sem LINQ Concat: evita iterador + enumeradores alocados a cada frame
        // mesmo quando nenhuma camada tem audio de video ativo.
        AddVideoAudioLayers(_scenes.Layers, ref items);
        AddVideoAudioLayers(_scenes.OutgoingLayers, ref items);
        if (items == null) return;
        VideoAudioBus.Feed(dt, _audio, _audioOut, items);
    }

    private void AddVideoAudioLayers(IReadOnlyList<Scenes.SceneLayer> layers,
        ref List<Media.VideoAudioBus.FeedItem>? items)
    {
        for (var i = 0; i < layers.Count; i++)
        {
            var sl = layers[i];
            if (sl.Data?.AudioEnabled != true || sl.Data.MediaUri.Length == 0) continue;
            if (sl.Source is not Media.IVideoTransport tv) continue;
            var uri = sl.Data.MediaUri;
            VideoAudioBus.Ensure(uri);
            (items ??= new List<Media.VideoAudioBus.FeedItem>()).Add(new Media.VideoAudioBus.FeedItem
            {
                Key = sl.Data.Id,
                MediaUri = uri,
                Transport = tv,
                SyncOffsetSec = sl.Data.SyncOffset
            });
        }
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
        if (AudioTrackText != null && AudioTrackText.Text != _player.StatusText)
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

}
