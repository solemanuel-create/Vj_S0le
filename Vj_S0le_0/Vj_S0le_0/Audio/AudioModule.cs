using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using Vj_S0le_0.Core;
using Vj_S0le_0.Project;

namespace Vj_S0le_0.Audio;

/// <summary>
/// Reactive audio analysis: winmm waveIn capture, radix-2 FFT, three band
/// levels, spectral-flux onsets and a BPM estimate. The callback only copies
/// samples into a lock-protected ring; FFT work happens on the UI thread.
/// </summary>
public sealed class AudioModule : IModule
{
    public const int DefaultSampleRate = 48000;

    /// <summary>
    /// Amostras por buffer de captura. 256 @48 kHz = 5,3 ms de granularidade
    /// (antes 1024 = 21,3 ms): o sinal mais recente chega ~16 ms antes na
    /// analise, sem mexer na janela do FFT (2048) — ou seja, a calibracao de
    /// bandas do artista continua valendo. A comunidade pede >= 3 buffers
    /// (um em captura, um em processamento, um livre).
    /// </summary>
    public const int BufferSamples = 256;

    /// <summary>Buffers em ring (>= 3 conforme pratica comum de audio).</summary>
    private const int BufferCount = 4;

    private const int MaxPending = 32768;
    private const int MinFftSize = 512;
    private const int MaxFftSize = 8192;

    private readonly ProjectModule _project;
    private readonly ILogger _logger;
    private readonly string? _inputMatch;
    private readonly bool _forceEnable;

    private readonly object _sync = new();
    private readonly float[] _pending = new float[MaxPending];
    private int _pendingCount;
    // Blocos reutilizados no caminho quente de Update (UI thread): evita
    // alocar ~2-4 KB por bloco de captura/analise a 20-40 Hz durante shows.
    private float[] _block = Array.Empty<float>();
    private float[] _ltcBlock = Array.Empty<float>();

    private static float[] EnsureBlockCapacity(float[] block, int needed)
        => block.Length >= needed ? block : new float[Math.Max(needed, Math.Max(256, block.Length * 2))];
    // Scratch de 16 bits: mono usa 1 amostra/quadro, stereo usa 2 (L,R).
    private readonly short[] _scratch = new short[BufferSamples * 2];

    /// <summary>Canais realmente abertos (1 = mono, 2 = stereo com downmix).</summary>
    private volatile int _captureChannels = 1;

    /// <summary>Taxas que o device anuncia (diagnostico para comparar com a DAW).</summary>
    private uint _deviceFormats;

    private volatile bool _closing;
    private int _inCallback;
    private long _blocksReceived;
    private IntPtr _handle;
    private IntPtr[] _dataPointers = Array.Empty<IntPtr>();
    private IntPtr[] _headerPointers = Array.Empty<IntPtr>();
    private AudioInterop.WaveInProc? _proc;
    private int _sampleRate = DefaultSampleRate;

    // Backend WASAPI (schema v28, opt-in via audio.input_driver): NAudio
    // WasapiRecorder em shared mode entrega o formato nativo do endpoint —
    // sem a resample forçada do MME. O funil _pending/analise e' o mesmo.
    private WasapiRecorder? _wasapi;
    private double _reopenMs;
    private double _lastNoDeviceWarnMs = -30000;
    private bool _warnedVirtualDefault;

    private int _fftSize = 2048;
    private int _builtFftSize = -1;
    private float[] _window = Array.Empty<float>();
    private float[] _windowed = Array.Empty<float>();
    private float[] _re = Array.Empty<float>();
    private float[] _im = Array.Empty<float>();
    private int[] _bitRev = Array.Empty<int>();
    private float[] _cos = Array.Empty<float>();
    private float[] _sin = Array.Empty<float>();
    private float[] _analysis = Array.Empty<float>();
    private float[] _prevMag = Array.Empty<float>();
    private float[] _spectrum = Array.Empty<float>();

    private readonly float[] _bands = new float[3];
    private readonly float[] _rawBands = new float[3];

    // Auto-range por banda: piso (ruido/quieto) e teto (pico) acompanhados
    // lentamente. Serve para shaders que nao devem depender do nivel
    // absoluto da mesa (o sinal do Studio 24c muda de ganho entre setups).
    // NAO altera as bandas brutas (`u_audio_low/mid/high`) — sao sinais novos.
    private readonly float[] _bandLo = new float[3];
    private readonly float[] _bandHi = new float[3];
    private bool _bandRangeReady;

    // Batida com fase: so vale quando o BPM estimado esta estavel (baixa
    // dispersao dos intervalos entre onsets). Enquanto nao trava, a fase
    // fica em 0 e o shader nao recebe lock (evita pulsar fora do compasso).
    private double _bpmConfidence;
    private float _beatPhase;
    // Log-spaced bands 30 Hz..20 kHz for full-range sources (guitar, mic).
    public const int LogBandCount = 12;
    private readonly float[] _logBands = new float[LogBandCount];
    private readonly float[] _rawLogBands = new float[LogBandCount];
    // Fine spectrum for the RTA-style analyser (~1/3 octave, 30 Hz..20 kHz)
    // + per-band peak hold. Slower decay than the bars (hardware meter look).
    public const int SpectrumBandCount = AudioReactiveUniforms.SpectrumBandCount;
    public const float SpectrumPeakHoldSeconds = 0.6f;
    public const float SpectrumPeakDecayRate = 3.5f;
    private readonly float[] _spectrumBands = new float[SpectrumBandCount];
    private readonly float[] _rawSpectrumBands = new float[SpectrumBandCount];
    private readonly float[] _spectrumPeaks = new float[SpectrumBandCount];
    private readonly float[] _spectrumPeakHold = new float[SpectrumBandCount];
    private float _rms;
    private float _fluxAvg;
    private double _lastOnsetMs = -1;
    private readonly Queue<double> _intervals = new();
    private double _bpm;
    private double _clockMs;
    private double _levelLogMs;
    // Analise estendida: pico, centroide espectral, envelope attack/release,
    // pulso de onset, auto-gain e noise gate calibravel.
    private float _peak;
    private float _centroid;
    private float _envelope;
    private float _onsetPulse;
    private bool _onsetThisBlock;
    private float _agcGain = 1f;
    private float _agcFloor = AudioInputGain.AbsoluteFloor;
    private float _pitchHz;
    private float _pitchConf;
    private int _pitchSkip;
    private bool _calibrating;
    private double _calibClockStart;
    private double _calibSum;
    private int _calibCount;

    private bool _smokeActive;
    private bool _smokeSource;

    // LTC (SMPTE timecode as audio) tap: fed from the same _pending funnel
    // as the FFT path, so waveIn / NDI inject / kinect mic / smoke inject
    // all reach it. Emits LtcFrameReady per decoded 80-bit word.
    private readonly LtcDecoder _ltc = new();
    private long _ltcEmittedSample = -1;
    private double _ltcLoggedSeconds = -1;
    public event Action<LtcSample>? LtcFrameReady;
    public LtcSample? LastLtc => _ltc.LastFrame;

    public string Name => "Audio";
    public ModuleHealth Health { get; private set; } = ModuleHealth.Healthy;
    public string? LastError { get; private set; }

    public bool Enabled => Settings.Enabled;
    public bool Active => Enabled || _smokeActive;
    public bool DeviceOpen => _handle != IntPtr.Zero || _wasapi != null;
    public string SourceState => _smokeActive ? "synthetic" : DeviceOpen ? "device" : "none";
    public string DeviceName { get; private set; } = "";
    public int SampleRate => _sampleRate;
    public int FftSize => _fftSize;
    public float Rms => _rms;
    /// <summary>Peak |sample| do bloco atual (pos-gain).</summary>
    public float Peak => _peak;
    /// <summary>Centroide espectral normalizado 0..1 (brilho percebido).</summary>
    public float Centroid => _centroid;
    /// <summary>Envelope RMS com attack rapido / release lento (0..1).</summary>
    public float Envelope => _envelope;
    /// <summary>Pulso 1.0 no onset decaindo ~8/s — p/ shaders tipo "burst".</summary>
    public float OnsetPulse => _onsetPulse;
    /// <summary>Pitch estimado por autocorrelacao (60..1200 Hz), 0 quando incerto.</summary>
    public float PitchHz => _pitchHz;
    /// <summary>Confianca do pitch 0..1 (claridade do pico de autocorrelacao).</summary>
    public float PitchConfidence => _pitchConf;
    /// <summary>RMS bruto do bloco (pre-envelope) p/ u_audio_rms.</summary>
    public float RawRms => _rms;
    public float AgcGain => _agcGain;
    public float[] Spectrum => _spectrum;
    public float LowBand => _bands[0];
    public float MidBand => _bands[1];
    public float HighBand => _bands[2];

    /// <summary>
    /// LOW normalizado no auto-range da banda (0..1). 0 = no piso medido
    /// (silencio/rumor), 1 = no teto medido. Complementar (e nao
    /// substituto) das bandas brutas — para shaders que precisam reagir de
    /// forma estavel a qualquer nivel de mesa.
    /// </summary>
    public float NormLow => NormalizeBand(0);

    /// <summary>MID normalizado no auto-range da banda (0..1).</summary>
    public float NormMid => NormalizeBand(1);

    /// <summary>HIGH normalizado no auto-range da banda (0..1).</summary>
    public float NormHigh => NormalizeBand(2);

    /// <summary>
    /// Fase dentro do compasso (0..1) quando o BPM travou; 0 enquanto nao
    /// ha lock confiavel. `u_beat` (pulso de onset) continua sendo o
    /// transiente — esta e' a metrica de compasso.
    /// </summary>
    public float BeatPhase => _beatPhase;

    /// <summary>Confianca do lock de BPM (0..1). Acima de 0.6 a fase vale.</summary>
    public float BpmConfidence => (float)_bpmConfidence;

    /// <summary>Canais realmente abertos (1 = mono, 2 = stereo com downmix).</summary>
    public int CaptureChannels => _captureChannels;

    /// <summary>Taxas que o device anuncia ("48k/44.1k" ou "n/d").</summary>
    public string SupportedRatesText => AudioCaptureFormat.DescribeRates(_deviceFormats);
    /// <summary>Log-spaced band energies 30 Hz..20 kHz, smoothed like Low/Mid/High.</summary>
    public float[] LogBands => _logBands;
    /// <summary>Fine log-spectrum (32 bands, ~1/3 octave, 30 Hz..20 kHz) for audio-spectrum.fs.</summary>
    public float[] SpectrumBands => _spectrumBands;
    /// <summary>Per-band peak hold of <see cref="SpectrumBands"/> (white caps on the analyser).</summary>
    public float[] SpectrumPeaks => _spectrumPeaks;
    public long OnsetCount { get; private set; }
    public double Bpm => _bpm;
    public double LastOnsetMs => _lastOnsetMs;

    public AudioSettings Settings => _project.Current.Audio;

    public AudioModule(ProjectModule project, ILogger logger, string? inputMatch, bool forceEnable = false)
    {
        _project = project;
        _logger = logger;
        _inputMatch = inputMatch;
        _forceEnable = forceEnable;
    }

    public void Initialize()
    {
        try
        {
            if (_forceEnable && !Settings.Enabled)
            {
                Settings.Enabled = true;
                _project.MarkDirty("audio-arg");
            }

            EnsureFft();
            _ltc.Reset(_sampleRate);
            if (Settings.Enabled) OpenDevice();
            _logger.Info($"[Audio] Ready ({(Settings.Enabled ? "enabled" : "disabled")}) rate={_sampleRate} fft={_fftSize} dev={DeviceState}");
        }
        catch (Exception ex)
        {
            Health = ModuleHealth.Faulted;
            LastError = ex.Message;
            _logger.Error("[Audio] Initialize failed", ex);
        }
    }

    public void Update(double deltaTime)
    {
        if (!Active) return;
        if (Health == ModuleHealth.Degraded) Health = ModuleHealth.Healthy;

        // Reopen retry (2026-12-23): dispositivos USB/audio podem terminar
        // de enumerar DEPOIS do app abrir — boot, replug, driver wake. Sem
        // retry o modulo ficava "unavailable" para sempre (mesmo padrao do
        // KinectModule.TryStart). OpenDevice() e' barato quando nao ha
        // device; o Warn de "no input device" e' throttled la' dentro.
        if (Settings.Enabled && !DeviceOpen && !_smokeSource)
        {
            _reopenMs += Math.Max(0, deltaTime) * 1000.0;
            if (_reopenMs >= 5000)
            {
                _reopenMs = 0;
                OpenDevice();
            }
        }
        else _reopenMs = 0;

        EnsureFft();
        _clockMs += Math.Max(0, deltaTime) * 1000.0;

        float[]? block = null;
        int count = 0;
        lock (_sync)
        {
            if (_pendingCount > 0)
            {
                count = _pendingCount;
                _block = EnsureBlockCapacity(_block, count);
                Array.Copy(_pending, _block, count);
                block = _block;
                _pendingCount = 0;
            }
        }

        if (block != null)
        {
            // Ganho de entrada: mede o bloco CRU (sem realimentar o AGC),
            // estima o piso de ruido e normaliza mesmo instrumentos fracos.
            // Settings.Gain passa a alimentar a analise — antes so afetava
            // o overlay — e o limite por pico evita clipping no FFT.
            float rawRms = 0f;
            float rawPeak = 0f;
            for (var i = 0; i < count; i++)
            {
                var sample = block[i];
                rawRms += sample * sample;
                var abs = Math.Abs(sample);
                if (abs > rawPeak) rawPeak = abs;
            }
            rawRms = count > 0 ? MathF.Sqrt(rawRms / count) : 0f;

            var userGain = Math.Clamp((float)Settings.Gain, 0.1f, 10f);
            float applyGain;
            if (Settings.AutoGain)
            {
                _agcFloor = AudioInputGain.NextNoiseFloor(_agcFloor, rawRms);
                var want = AudioInputGain.DesiredGain(rawRms, rawPeak, _agcFloor, Settings.Gain);
                // Suavização original (0.03 por bloco), preservada: só o
                // piso de ruído foi simplificado para mínimo monotônico.
                _agcGain += (want - _agcGain) * 0.03f;
                applyGain = _agcGain;
            }
            else
            {
                _agcGain = 1f;
                applyGain = userGain;
            }

            // LTC continua vendo o sinal de entrada original: timecode e'
            // referencia de tempo, nao deve ser reforcado pelo AGC visual.
            var ltcBlock = block;
            if (Math.Abs(applyGain - 1f) > 1e-4f)
            {
                _ltcBlock = EnsureBlockCapacity(_ltcBlock, count);
                Array.Copy(block, _ltcBlock, count);
                for (var i = 0; i < count; i++) block[i] *= applyGain;
                ltcBlock = _ltcBlock;
            }

            AppendAnalysis(block, count);
            Analyze();

            // Envelope attack/release: attack ~instantaneo (coef 0.5/bloco
            // ~12ms), release ~2s — base do gate e do u_audio_level.
            var envK = _rms > _envelope ? 0.5f : 0.012f;
            _envelope += (_rms - _envelope) * envK;
            _onsetPulse *= MathF.Exp(-(float)Math.Max(0, deltaTime) * 9f);
            if (_onsetThisBlock) { _onsetPulse = 1f; _onsetThisBlock = false; }
            TickCalibration(deltaTime);
            _ltc.Feed(ltcBlock);
            if (_ltc.LastFrameSample != _ltcEmittedSample && _ltc.LastFrame != null)
            {
                _ltcEmittedSample = _ltc.LastFrameSample;
                try { LtcFrameReady?.Invoke(_ltc.LastFrame); } catch { }
                if (_ltc.LastFrame.TimelineSeconds != _ltcLoggedSeconds)
                {
                    _ltcLoggedSeconds = _ltc.LastFrame.TimelineSeconds;
                    _logger.Debug($"[Audio] LTC {_ltc.LastFrame}");
                }
            }
        }

        var k = (float)Math.Clamp(Settings.Smoothing, 0.0, 0.95);
        for (var i = 0; i < _bands.Length; i++)
            _bands[i] = k * _bands[i] + (1f - k) * _rawBands[i];

        // Noise gate: atenua bandas quando o envelope esta abaixo do piso
        // calibrado — histerese linear entre 0.7x e 1.3x do threshold.
        var gate = (float)Settings.GateThreshold;
        if (gate > 0f && _envelope < gate * 1.4f)
        {
            var g = Math.Clamp((_envelope - gate * 0.7f) / (gate * 0.6f), 0f, 1f);
            for (var i = 0; i < _bands.Length; i++) _bands[i] *= g;
        }

        // Equalização de palco (2026-12-20): trims medidos com a guitarra no
        // Studio 24c. Aplicados depois do gate para não alterar o limiar, e
        // antes do auto-range/Compute para que todos os consumidores vejam a
        // mesma banda calibrada. As curvas de boost ficam intactas.
        for (var i = 0; i < _bands.Length; i++)
            _bands[i] = Math.Clamp(_bands[i] * AudioReactiveUniforms.CalibrationTrim[i], 0f, 1f);

        // Ganho visual por banda (2026-12-23): sliders LOW/MID/HI do painel
        // SAIDA agora escalam o nivel que os visuais veem — a captura e a
        // saida de audio seguem intocadas (o EQ de monitor foi removido).
        // Aplicado depois do trim de palco para que +dB realmente suba a
        // banda acima do calibrado; clamp final evita saturacao dura.
        var au = Settings;
        _bands[0] = Math.Clamp(_bands[0] * AudioReactiveUniforms.DbToGain((float)au.BandLowDb), 0f, 1f);
        _bands[1] = Math.Clamp(_bands[1] * AudioReactiveUniforms.DbToGain((float)au.BandMidDb), 0f, 1f);
        _bands[2] = Math.Clamp(_bands[2] * AudioReactiveUniforms.DbToGain((float)au.BandHighDb), 0f, 1f);

        // Auto-range das bandas (depois do gate: e' o valor que o shader ve)
        // e fase de compasso (so com BPM confiavel).
        UpdateBandRanges();
        UpdateBeatPhase();

        // Diagnostico de nivel a cada ~5s (Debug): rms/bandas/onsets ajudam a
        // distinguir "sem sinal" de "sinal fraco" sem abrir o overlay.
        _levelLogMs += Math.Max(0, deltaTime) * 1000.0;
        if (_levelLogMs >= 5000)
        {
            _levelLogMs = 0;
            _logger.Debug($"[Audio] level rms={_rms:F3} lo={_bands[0]:F3} mid={_bands[1]:F3} hi={_bands[2]:F3} onsets={OnsetCount} bpm={_bpm:F0} agc={_agcGain:F1} floor={_agcFloor:F5}");
        }
        for (var i = 0; i < LogBandCount; i++)
            _logBands[i] = k * _logBands[i] + (1f - k) * _rawLogBands[i];
        var dtPeak = MathF.Max(0f, (float)deltaTime);
        var release = MathF.Exp(-SpectrumPeakDecayRate * dtPeak);
        for (var i = 0; i < SpectrumBandCount; i++)
        {
            var v = k * _spectrumBands[i] + (1f - k) * _rawSpectrumBands[i];
            _spectrumBands[i] = v;
            if (v >= _spectrumPeaks[i])
            {
                _spectrumPeaks[i] = v;
                _spectrumPeakHold[i] = SpectrumPeakHoldSeconds;
            }
            else if (_spectrumPeakHold[i] > 0f)
            {
                _spectrumPeakHold[i] -= dtPeak;
            }
            else
            {
                _spectrumPeaks[i] *= release;
                if (_spectrumPeaks[i] < 1e-4f) _spectrumPeaks[i] = 0f;
            }
        }
    }

    public void Render() { }

    public void Shutdown()
    {
        CloseDevice();
        _logger.Info($"[Audio] Shutdown (onsets={OnsetCount} bpm={_bpm:F1} blocks={System.Threading.Interlocked.Read(ref _blocksReceived)})");
    }

    public bool Toggle()
    {
        SetEnabled(!Settings.Enabled);
        return Settings.Enabled;
    }

    public void SetEnabled(bool enabled)
    {
        if (Settings.Enabled == enabled) return;
        Settings.Enabled = enabled;
        _project.MarkDirty("audio-toggle");
        if (enabled) OpenDevice();
        else CloseDevice();
    }

    /// <summary>Smoke path: no hardware; samples arrive through InjectSamplesForSmoke.</summary>
    public void EnableForSmoke()
    {
        _smokeActive = true;
        _smokeSource = true;
        EnsureFft();
    }

    public void DisableForSmoke()
    {
        _smokeActive = false;
        _smokeSource = false;
    }

    /// <summary>
    /// External PCM source (NDI audio, tests): mono float -1..1 at srcRate.
    /// Resamples linearly to the module rate when they differ — good enough
    /// for band/onset analysis, not for playback.
    /// </summary>
    public void InjectExternalPcm(float[] samples, int srcRate)
        => InjectExternalPcm((ReadOnlySpan<float>)samples, srcRate);

    /// <summary>Span overload — caminho quente do LocalAudioPlayer (zero alloc).</summary>
    public void InjectExternalPcm(ReadOnlySpan<float> samples, int srcRate)
    {
        if (samples.Length == 0) return;
        if (srcRate > 0 && srcRate != _sampleRate && _sampleRate > 0)
        {
            var need = (int)Math.Round(samples.Length * (double)_sampleRate / srcRate) + 2;
            if (_extResample.Length < need) _extResample = new float[need];
            var n = ResampleLinearInto(samples, srcRate, _sampleRate, _extResample);
            InjectSamplesForSmoke(_extResample.AsSpan(0, n));
            return;
        }
        InjectSamplesForSmoke(samples);
    }
    private float[] _extResample = new float[8192];

    private static int ResampleLinearInto(ReadOnlySpan<float> src, int srcRate, int dstRate, float[] dst)
    {
        var ratio = (double)srcRate / dstRate;
        var outLen = Math.Min(dst.Length, Math.Max(1, (int)Math.Round(src.Length / ratio)));
        for (var i = 0; i < outLen; i++)
        {
            var pos = i * ratio;
            var i0 = (int)pos;
            var i1 = Math.Min(i0 + 1, src.Length - 1);
            var frac = (float)(pos - i0);
            dst[i] = src[i0] * (1f - frac) + src[i1] * frac;
        }
        return outLen;
    }

    public void InjectSamplesForSmoke(float[] samples)
        => InjectSamplesForSmoke((ReadOnlySpan<float>)samples);

    public void InjectSamplesForSmoke(ReadOnlySpan<float> samples)
    {
        if (samples.Length == 0) return;
        lock (_sync)
        {
            var space = MaxPending - _pendingCount;
            var take = Math.Min(samples.Length, space);
            if (take > 0)
            {
                samples.Slice(0, take).CopyTo(_pending.AsSpan(_pendingCount));
                _pendingCount += take;
            }
        }
    }

    public string DeviceState => _smokeSource ? "synthetic" : DeviceOpen ? DeviceName : Health == ModuleHealth.Degraded ? "unavailable" : "closed";

    /// <summary>Capture device names for the devices panel — WASAPI endpoint
    /// names when input_driver=wasapi, MME names otherwise.</summary>
    public IReadOnlyList<string> InputDeviceNames
    {
        get
        {
            try
            {
                if (string.Equals(Settings.InputDriver, "wasapi", StringComparison.OrdinalIgnoreCase))
                    return WasapiInputDeviceNames();
                var names = new List<string>();
                foreach (var d in AudioInterop.ListDevices()) names.Add(d.Name);
                return names;
            }
            catch { return Array.Empty<string>(); }
        }
    }

    /// <summary>Endpoints WASAPI de captura (DataFlow.Capture, ativos).</summary>
    private static List<string> WasapiInputDeviceNames()
    {
        var names = new List<string>();
        using var en = new MMDeviceEnumerator();
        foreach (var d in en.EnumerateAudioEndPoints(DataFlow.Capture, NAudio.CoreAudioApi.DeviceState.Active))
            names.Add(d.FriendlyName);
        return names;
    }

    /// <summary>Troca o backend de captura ("mme"|"wasapi") — reabre o device
    /// na hora se estiver aberto. Default "mme" = caminho validado.</summary>
    public void SetInputDriver(string? driver)
    {
        driver = string.Equals(driver, "wasapi", StringComparison.OrdinalIgnoreCase) ? "wasapi" : "mme";
        if (string.Equals(Settings.InputDriver, driver, StringComparison.Ordinal)) return;
        Settings.InputDriver = driver;
        _project.MarkDirty("audio-input-driver");
        if (DeviceOpen)
        {
            CloseDevice();
            OpenDevice();
        }
        _logger.Info($"[Audio] input driver -> {driver} (open={DeviceOpen} state={DeviceState})");
    }

    /// <summary>Runtime input switch (menu/painel): empty name returns to auto/default.</summary>
    public void SetInputDevice(string? name)
    {
        Settings.InputDevice = name?.Trim() ?? "";
        _project.MarkDirty("audio-input-device");
        if (DeviceOpen)
        {
            CloseDevice();
            OpenDevice();
        }
        _logger.Info($"[Audio] input set to '{Settings.InputDevice}' (open={DeviceOpen} state={DeviceState})");
    }

    private void OpenDevice()
    {
        if (_handle != IntPtr.Zero || _wasapi != null) return;
        if (string.Equals(Settings.InputDriver, "wasapi", StringComparison.OrdinalIgnoreCase))
        {
            OpenWasapi();
            return;
        }
        try
        {
            var devices = AudioInterop.ListDevices();
            var index = AudioInterop.FindDeviceIndex(devices, string.IsNullOrWhiteSpace(_inputMatch) ? Settings.InputDevice : _inputMatch);
            if (index < 0)
            {
                Health = ModuleHealth.Degraded;
                // Zero MME devices is ambiguous: no hardware OR the Windows
                // Audio service down. Audiosrv crash-loops were observed on
                // Win11 (audiosrv.dll 0xc0000005) silently killing every
                // capture path — name the real cause when we can see it.
                var svc = AudioInterop.WindowsAudioServiceState();
                LastError = svc is AudioInterop.ServiceState.Stopped or AudioInterop.ServiceState.Other
                    ? $"Windows Audio service {svc.ToString().ToLowerInvariant()} — sem captura (ver KNOWN_ISSUES)"
                    : $"no audio input device (count={devices.Count})";
                // Retry a cada 5s chamaria isso sempre — warn no max 1x/30s.
                if (_clockMs - _lastNoDeviceWarnMs >= 30000)
                {
                    _lastNoDeviceWarnMs = _clockMs;
                    _logger.Warn($"[Audio] No input device (spec='{_inputMatch ?? Settings.InputDevice}', count={devices.Count}, audiosrv={svc})");
                }
                return;
            }

            var caps = devices.Find(d => d.Index == index);
            DeviceName = caps.Name;
            _deviceFormats = caps.Formats;
            _proc ??= OnWaveIn;

            // Negociacao de formato. As capability bits do MME finally make
            // sentido (ver AudioCaptureFormat): a taxa vem do que o device
            // anuncia, nao de um 48000 fixo. Ordem: 48 kHz (padrao) e depois
            // 44,1 kHz; interfaces estéreo tentam stereo primeiro e fazem
            // downmix L+R para também captar sinal ligado ao canal 2. Se o
            // driver não aceitar, mono continua como fallback.
            var rates = AudioCaptureFormat.NegotiateRates(caps.Formats);
            var openError = AudioInterop.MmsyserrNoError;
            var opened = false;
            foreach (var rate in rates)
            {
                foreach (var channels in AudioCaptureFormat.ChannelCandidates(caps.Channels))
                {
                    if (opened) break;
                    opened = TryOpenFormat(index, rate, channels, out openError);
                }
                if (opened) break;
            }

            if (!opened)
            {
                Health = ModuleHealth.Degraded;
                LastError = $"waveInOpen 0x{openError:X}";
                _logger.Warn($"[Audio] waveInOpen failed 0x{openError:X} for '{DeviceName}' (rates={string.Join(",", rates)})");
                return;
            }

            Health = ModuleHealth.Healthy;
            LastError = null;
            _logger.Info($"[Audio] Input open '{DeviceName}' rate={_sampleRate} ch={_captureChannels} buffers={BufferCount}x{BufferSamples} device_rates={SupportedRatesText} caps_channels={caps.Channels}");
            // input_device vazio = "padrão do Windows" — se o padrão for um
            // loopback virtual (Studio 24c Virtual 1/2 etc.) a guitarra física
            // não entra e o visual fica mudo (incidente 2026-12-23). Warn
            // único por sessão apontando a causa e a correção.
            if (!_warnedVirtualDefault && string.IsNullOrWhiteSpace(Settings.InputDevice)
                && DeviceName.Contains("virtual", StringComparison.OrdinalIgnoreCase))
            {
                _warnedVirtualDefault = true;
                _logger.Warn($"[Audio] '{DeviceName}' é loopback virtual — input_device vazio segue o padrão do Windows; se a fonte física não entrar, selecione-a explicitamente no AUDIO INPUT");
            }
            if (rates.Count > 1)
                _logger.Debug($"[Audio] Device anuncia {SupportedRatesText} — aberto em {_sampleRate} Hz. Se a DAW estiver em outra taxa, o driver resampleia (atraso extra + onsets borrados): alinhe a DAW em {_sampleRate} Hz.");
        }
        catch (Exception ex)
        {
            Health = ModuleHealth.Degraded;
            LastError = ex.Message;
            _logger.Error("[Audio] Open failed", ex);
        }
    }

    /// <summary>
    /// WASAPI shared-mode capture (NAudio WasapiRecorder): the endpoint's
    /// native mix format — typically IEEE float32 at the device rate — so no
    /// MME-forced 48 kHz resample. Audio flows through the same _pending
    /// funnel as waveIn; analysis/FFT/LTC are untouched.
    /// </summary>
    private void OpenWasapi()
    {
        try
        {
            MMDevice? dev = null;
            var want = string.IsNullOrWhiteSpace(_inputMatch) ? Settings.InputDevice : _inputMatch;
            using (var en = new MMDeviceEnumerator())
            {
                if (want.Length > 0)
                {
                    foreach (var d in en.EnumerateAudioEndPoints(DataFlow.Capture, NAudio.CoreAudioApi.DeviceState.Active))
                        if (d.FriendlyName.Contains(want, StringComparison.OrdinalIgnoreCase)) { dev = d; break; }
                }
                dev ??= en.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Console);
            }
            DeviceName = dev?.FriendlyName ?? "default";

            // NAudio 3.3: WasapiRecorder (substitui o obsoleto WasapiCapture)
            // — shared mode com o formato nativo do endpoint, sem forcar
            // WaveFormat (era exatamente o que precisavamos: taxa nativa).
            var builder = new WasapiRecorderBuilder().WithEventSync();
            if (dev != null) builder = builder.WithDevice(dev);
            var cap = builder.Build();
            _wasapi = cap;
            cap.DataAvailable += OnWasapiData;
            _sampleRate = cap.WaveFormat.SampleRate;
            _captureChannels = cap.WaveFormat.Channels;
            _ltc.Reset(_sampleRate);
            cap.StartRecording();

            Health = ModuleHealth.Healthy;
            LastError = null;
            _logger.Info($"[Audio] Input open (wasapi) '{DeviceName}' rate={_sampleRate} ch={_captureChannels} fmt={cap.WaveFormat.Encoding}/{cap.WaveFormat.BitsPerSample}bit buffers=native device_rates=n/a");
        }
        catch (Exception ex)
        {
            _wasapi = null;
            Health = ModuleHealth.Degraded;
            LastError = $"wasapi capture: {ex.Message}";
            _logger.Error("[Audio] WASAPI open failed", ex);
        }
    }

    /// <summary>NAudio DataAvailable: interleaved native-format PCM -> mono
    /// float -> _pending. Same contract as OnWaveIn (never throws outward).</summary>
    private void OnWasapiData(ReadOnlySpan<byte> buffer, AudioClientBufferFlags flags, long devicePosition, long qpcPosition)
    {
        if (_closing || _wasapi == null) return;
        var fmt = _wasapi.WaveFormat;
        var mono = AudioWasapiDecode.ToMono(buffer, fmt.Encoding, fmt.BitsPerSample,
            Math.Max(1, fmt.Channels), MaxPending);
        if (mono.Length == 0) return;
        var written = mono.Length;

        lock (_sync)
        {
            var space = MaxPending - _pendingCount;
            var copy = Math.Min(written, space);
            if (copy > 0)
            {
                Array.Copy(mono, 0, _pending, _pendingCount, copy);
                _pendingCount += copy;
            }
        }
        if (System.Threading.Interlocked.Increment(ref _blocksReceived) == 1)
            _logger.Info("[Audio] First capture buffer received (wasapi)");
    }

    /// <summary>
    /// Abre o device no formato pedido (taxa + canais) e prepara o ring de
    /// buffers. Devolve false com o codigo MME quando o driver recusa —
    /// quem chama tenta a proxima combinacao (taxa / canais).
    /// </summary>
    private bool TryOpenFormat(int index, int rate, int channels, out uint error)
    {
        error = AudioInterop.MmsyserrNoError;
        var format = new AudioInterop.WaveFormatEx
        {
            WFormatTag = AudioInterop.WaveFormatPcm,
            NChannels = (ushort)channels,
            NSamplesPerSec = (uint)rate,
            NAvgBytesPerSec = (uint)(rate * 2 * channels),
            NBlockAlign = (ushort)(2 * channels),
            WBitsPerSample = 16,
            CbSize = 0
        };

        var result = AudioInterop.waveInOpen(out var handle, (uint)index, ref format, _proc!, IntPtr.Zero, AudioInterop.CallbackFunction);
        if (result != AudioInterop.MmsyserrNoError)
        {
            error = result;
            return false;
        }

        _handle = handle;
        _sampleRate = rate;
        _captureChannels = channels;
        _ltc.Reset(rate);

        var headerSize = (uint)Marshal.SizeOf<AudioInterop.WaveHdr>();
        var dataBytes = BufferSamples * 2 * channels;
        _dataPointers = new IntPtr[BufferCount];
        _headerPointers = new IntPtr[BufferCount];
        for (var i = 0; i < BufferCount; i++)
        {
            _dataPointers[i] = Marshal.AllocHGlobal(dataBytes);
            _headerPointers[i] = Marshal.AllocHGlobal((int)headerSize);
            var header = new AudioInterop.WaveHdr
            {
                LpData = _dataPointers[i],
                DwBufferLength = (uint)dataBytes
            };
            Marshal.StructureToPtr(header, _headerPointers[i], false);
            AudioInterop.waveInPrepareHeader(_handle, _headerPointers[i], headerSize);
            AudioInterop.waveInAddBuffer(_handle, _headerPointers[i], headerSize);
        }

        AudioInterop.waveInStart(_handle);
        return true;
    }

    private void CloseDevice()
    {
        var wasapi = _wasapi;
        if (wasapi != null)
        {
            _wasapi = null;
            try { wasapi.DataAvailable -= OnWasapiData; } catch { }
            try { wasapi.StopRecording(); } catch { }
            try { wasapi.Dispose(); } catch { }
            _closing = true;
            var wdeadline = Environment.TickCount + 200;
            while (System.Threading.Volatile.Read(ref _inCallback) != 0 && Environment.TickCount < wdeadline)
                System.Threading.Thread.Sleep(1);
            _closing = false;
            lock (_sync) { _pendingCount = 0; }
            _captureChannels = 1;
            _logger.Info("[Audio] WASAPI input closed");
        }
        if (_handle == IntPtr.Zero) return;
        try
        {
            // Re-adding a buffer from the callback while reset is running
            // deadlocks inside winmm, so the callback goes quiet and any
            // in-flight call must finish before reset.
            _closing = true;
            var deadline = Environment.TickCount + 200;
            while (System.Threading.Volatile.Read(ref _inCallback) != 0 && Environment.TickCount < deadline)
                System.Threading.Thread.Sleep(1);
            AudioInterop.waveInStop(_handle);
            AudioInterop.waveInReset(_handle);
            var headerSize = (uint)Marshal.SizeOf<AudioInterop.WaveHdr>();
            for (var i = 0; i < _headerPointers.Length; i++)
            {
                if (_headerPointers[i] == IntPtr.Zero) continue;
                AudioInterop.waveInUnprepareHeader(_handle, _headerPointers[i], headerSize);
                Marshal.FreeHGlobal(_headerPointers[i]);
                _headerPointers[i] = IntPtr.Zero;
            }
            for (var i = 0; i < _dataPointers.Length; i++)
            {
                if (_dataPointers[i] == IntPtr.Zero) continue;
                Marshal.FreeHGlobal(_dataPointers[i]);
                _dataPointers[i] = IntPtr.Zero;
            }
            AudioInterop.waveInClose(_handle);
            _handle = IntPtr.Zero;
            _captureChannels = 1;
            lock (_sync) { _pendingCount = 0; }
            _logger.Info("[Audio] Input closed");
        }
        catch (Exception ex)
        {
            _logger.Warn($"[Audio] Close failed: {ex.Message}");
        }
        finally
        {
            _closing = false;
        }
    }

    private void OnWaveIn(IntPtr hwi, uint msg, IntPtr dwInstance, IntPtr dwParam1, IntPtr dwParam2)
    {
        if (msg != AudioInterop.WimData || _closing) return;
        System.Threading.Interlocked.Increment(ref _inCallback);
        try
        {
            if (_closing) return;
            var header = Marshal.PtrToStructure<AudioInterop.WaveHdr>(dwParam1);
            var channels = _captureChannels;
            // Quadros (frames) por canal — no stereo cada quadro traz L e R.
            var frames = (int)(header.DwBytesRecorded / (uint)(2 * channels));
            if (frames > 0)
            {
                var take = Math.Min(frames, _scratch.Length / channels);
                Marshal.Copy(header.LpData, _scratch, 0, take * channels);
                lock (_sync)
                {
                    var space = MaxPending - _pendingCount;
                    var copy = Math.Min(take, space);
                    if (channels == 1)
                    {
                        for (var i = 0; i < copy; i++)
                            _pending[_pendingCount + i] = _scratch[i] / 32768f;
                    }
                    else
                    {
                        // Downmix (L+R)/2 — inclui entradas conectadas em L ou R;
                        // a média mantém o nível quando só um canal tem conteúdo.
                        for (var i = 0; i < copy; i++)
                            _pending[_pendingCount + i] =
                                AudioCaptureFormat.DownMixStereo(_scratch[i * 2], _scratch[i * 2 + 1]);
                    }
                    _pendingCount += copy;
                }
                if (System.Threading.Interlocked.Increment(ref _blocksReceived) == 1)
                    _logger.Info("[Audio] First capture buffer received");
            }
            AudioInterop.waveInAddBuffer(hwi, dwParam1, (uint)Marshal.SizeOf<AudioInterop.WaveHdr>());
        }
        catch
        {
            // Never let an exception escape the winmm callback thread.
        }
        finally
        {
            System.Threading.Interlocked.Decrement(ref _inCallback);
        }
    }

    private void EnsureFft()
    {
        _fftSize = Settings.FftSize < MinFftSize ? MinFftSize : Settings.FftSize > MaxFftSize ? MaxFftSize : Settings.FftSize;
        if ((_fftSize & (_fftSize - 1)) != 0)
            _fftSize = 2048;
        if (_builtFftSize == _fftSize) return;

        _builtFftSize = _fftSize;
        _window = new float[_fftSize];
        for (var i = 0; i < _fftSize; i++)
            _window[i] = 0.5f - 0.5f * MathF.Cos(2f * MathF.PI * i / (_fftSize - 1));
        _windowed = new float[_fftSize];
        _re = new float[_fftSize];
        _im = new float[_fftSize];
        _bitRev = new int[_fftSize];
        _cos = new float[_fftSize / 2];
        _sin = new float[_fftSize / 2];
        for (var i = 0; i < _fftSize / 2; i++)
        {
            _cos[i] = MathF.Cos(-2f * MathF.PI * i / _fftSize);
            _sin[i] = MathF.Sin(-2f * MathF.PI * i / _fftSize);
        }
        var bits = (int)Math.Log2(_fftSize);
        for (var i = 0; i < _fftSize; i++)
        {
            var r = 0;
            for (var b = 0; b < bits; b++)
                if ((i & (1 << b)) != 0) r |= 1 << (bits - 1 - b);
            _bitRev[i] = r;
        }
        _analysis = new float[_fftSize];
        _spectrum = new float[_fftSize / 2];
        _prevMag = new float[_fftSize / 2];
    }

    private void AppendAnalysis(float[] block, int count)
    {
        if (count >= _fftSize)
        {
            Array.Copy(block, count - _fftSize, _analysis, 0, _fftSize);
            return;
        }
        Array.Copy(_analysis, count, _analysis, 0, _fftSize - count);
        Array.Copy(block, 0, _analysis, _fftSize - count, count);
    }

    private void Analyze()
    {
        var n = _fftSize;
        var sumSq = 0f;
        var peak = 0f;
        for (var i = 0; i < n; i++)
        {
            var s = _analysis[i];
            sumSq += s * s;
            var a = MathF.Abs(s);
            if (a > peak) peak = a;
            _windowed[i] = s * _window[i];
        }
        _rms = MathF.Sqrt(sumSq / n);
        _peak = peak;

        for (var i = 0; i < n; i++)
        {
            var j = _bitRev[i];
            _re[i] = _windowed[j];
            _im[i] = 0;
        }

        for (var size = 2; size <= n; size <<= 1)
        {
            var half = size >> 1;
            var step = n / size;
            for (var start = 0; start < n; start += size)
            {
                for (var k = 0; k < half; k++)
                {
                    var tw = k * step;
                    var c = _cos[tw];
                    var s = _sin[tw];
                    var a = start + k;
                    var b = a + half;
                    var tr = _re[b] * c - _im[b] * s;
                    var ti = _re[b] * s + _im[b] * c;
                    _re[b] = _re[a] - tr;
                    _im[b] = _im[a] - ti;
                    _re[a] += tr;
                    _im[a] += ti;
                }
            }
        }

        const float norm = 4f;
        double centroidNum = 0, centroidDen = 0;
        var binHz = (double)_sampleRate / n;
        var nyquist = _sampleRate * 0.5;
        for (var k = 0; k < n / 2; k++)
        {
            var mag = norm * MathF.Sqrt(_re[k] * _re[k] + _im[k] * _im[k]) / n;
            var m = Math.Clamp(mag, 0f, 1f);
            _spectrum[k] = m;
            centroidNum += k * binHz * m;
            centroidDen += m;
        }
        _centroid = centroidDen > 1e-5
            ? (float)Math.Clamp(centroidNum / centroidDen / nyquist, 0.0, 1.0)
            : 0f;

        _rawBands[0] = BandLevel(20, 250);
        _rawBands[1] = BandLevel(250, 2000);
        _rawBands[2] = BandLevel(2000, 8000);

        const double bandLo = 30.0, bandHi = 20000.0;
        for (var i = 0; i < LogBandCount; i++)
        {
            var lo = bandLo * Math.Pow(bandHi / bandLo, i / (double)LogBandCount);
            var hi = bandLo * Math.Pow(bandHi / bandLo, (i + 1) / (double)LogBandCount);
            _rawLogBands[i] = BandLevel(lo, hi);
        }
        for (var i = 0; i < SpectrumBandCount; i++)
        {
            var lo = bandLo * Math.Pow(bandHi / bandLo, i / (double)SpectrumBandCount);
            var hi = bandLo * Math.Pow(bandHi / bandLo, (i + 1) / (double)SpectrumBandCount);
            _rawSpectrumBands[i] = BandLevel(lo, hi);
        }

        var flux = 0f;
        for (var k = 0; k < _spectrum.Length; k++)
        {
            var diff = _spectrum[k] - _prevMag[k];
            if (diff > 0) flux += diff;
            _prevMag[k] = _spectrum[k];
        }
        flux /= _spectrum.Length;
        _fluxAvg = 0.95f * _fluxAvg + 0.05f * flux;

        var threshold = MathF.Max(_fluxAvg * 1.5f, 0.001f);
        if (flux > threshold && (_lastOnsetMs < 0 || _clockMs - _lastOnsetMs > 150))
        {
            if (_lastOnsetMs >= 0)
            {
                _intervals.Enqueue(_clockMs - _lastOnsetMs);
                while (_intervals.Count > 8) _intervals.Dequeue();
                var sorted = _intervals.ToArray();
                Array.Sort(sorted);
                var median = sorted[sorted.Length / 2];
                if (median > 100 && median < 2000)
                    _bpm = 60000.0 / median;

                // Confianca do lock: dispersao relativa dos intervalos
                // (desvio medio absoluto sobre a mediana). Com >= 4 onsets e
                // ritmo estavel a fase de compasso passa a valer; com
                // instrumento solto o valor cai e a fase fica desligada.
                if (sorted.Length >= 4)
                {
                    double mad = 0;
                    foreach (var v in sorted) mad += Math.Abs(v - median);
                    mad /= sorted.Length;
                    _bpmConfidence = Math.Clamp(1.0 - mad / median, 0.0, 1.0);
                }
                else _bpmConfidence = 0;
            }
            _lastOnsetMs = _clockMs;
            OnsetCount++;
            _onsetThisBlock = true;
        }

        // Pitch por autocorrelacao normalizada — a cada 4 blocos para nao
        // competir com o FFT (~800k MACs por passada, ~5ms a 48k/fft2048).
        // Janela = primeiros 1024 samples de _analysis (pos-AGC).
        if (++_pitchSkip >= 4)
        {
            _pitchSkip = 0;
            EstimatePitch();
        }
    }

    private void EstimatePitch()
    {
        const int win = 1024;
        var n = Math.Min(win, _fftSize);
        var minLag = Math.Max(2, _sampleRate / 1200);
        var maxLag = Math.Min(n / 2, _sampleRate / 60);
        if (maxLag <= minLag) { _pitchHz = 0; _pitchConf = 0; return; }

        // Energia do sinal — se muito baixo, nao ha pitch confiavel.
        double energy = 0;
        for (var i = 0; i < n; i++) energy += _analysis[i] * _analysis[i];
        if (energy < 1e-3) { _pitchHz = 0; _pitchConf = 0; return; }

        var bestLag = 0; var bestCorr = 0.0;
        for (var lag = minLag; lag <= maxLag; lag++)
        {
            double corr = 0;
            for (var i = 0; i + lag < n; i++) corr += _analysis[i] * _analysis[i + lag];
            corr /= energy; // correlacao normalizada ~1.0 para sinal periodico
            if (corr > bestCorr) { bestCorr = corr; bestLag = lag; }
        }
        if (bestLag == 0 || bestCorr < 0.30) { _pitchHz = 0; _pitchConf = 0; return; }
        _pitchConf = (float)Math.Clamp((bestCorr - 0.30) / 0.70, 0.0, 1.0);
        _pitchHz = (float)(_sampleRate / (double)bestLag);
    }

    /// <summary>
    /// Presets de reatividade (ajuste fino de smoothing/auto-gain por fonte).
    /// Nomes estaveis — a UI e o --audio-preset argument usam estas chaves.
    /// </summary>
    public static readonly (string Name, double Smoothing, bool AutoGain)[] Presets =
    {
        ("limpa",      0.55, true),   // guitarra limpa: resposta media, sem bombear
        ("distorcida", 0.35, true),   // alta densidade espectral: bandas mais secas
        ("ambiente",   0.85, true),   // pads/texturas: suaviza p/ nao piscar
        ("percussivo", 0.30, true),   // bateria: ataque quase direto
        ("suave",      0.90, true),   // chave/voz suave: quase sem flicker
    };

    /// <summary>Aplica preset pelo nome; retorna false se desconhecido.</summary>
    public bool ApplyPreset(string name)
    {
        foreach (var p in Presets)
            if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                Settings.Smoothing = p.Smoothing;
                Settings.AutoGain = p.AutoGain;
                Settings.Preset = p.Name;
                _project.MarkDirty("audio-preset");
                _logger.Info($"[Audio] preset '{p.Name}' smoothing={p.Smoothing} autoGain={p.AutoGain}");
                return true;
            }
        return false;
    }

    /// <summary>Reatividade global 0..2 — escala as metricas entregues aos
    /// uniforms (openVJ/NyrexVJ "Reactivity"): bandas, nivel, onset, beat.
    /// Centroid/pitch sao posicionais e nao sao escalados.</summary>
    public void SetReactivity(double value)
    {
        Settings.Reactivity = Math.Clamp(value, 0.0, 2.0);
        _project.MarkDirty("audio-reactivity");
    }

    /// <summary>Fator de reatividade efetivo (1 quando audio desligado nao
    /// importa — uniforms ja sao zero sem sinal).</summary>
    public float ReactivityScale => (float)Math.Clamp(Settings.Reactivity, 0.0, 2.0);

    /// <summary>
    /// Calibracao do noise gate: escuta ~1.5s de "silencio" (nao toque nada)
    /// e fixa o piso como GateThreshold = media*3. Chamar com a fonte quieta.
    /// </summary>
    public void Calibrate()
    {
        _calibrating = true;
        _calibClockStart = _clockMs;
        _calibSum = 0;
        _calibCount = 0;
        _logger.Info("[Audio] calibrating noise gate (1.5s de silencio)...");
    }

    private void TickCalibration(double deltaTime)
    {
        if (!_calibrating) return;
        _calibSum += _rms;
        _calibCount++;
        if (_clockMs - _calibClockStart >= 1500 && _calibCount > 0)
        {
            var floor = _calibSum / _calibCount;
            Settings.GateThreshold = Math.Clamp(floor * 3.0, 0.004, 0.35);
            _calibrating = false;
            _project.MarkDirty("audio-gate-calibrate");
            _logger.Info($"[Audio] gate calibrated floor={floor:F4} threshold={Settings.GateThreshold:F4}");
        }
    }

    private float BandLevel(double lowHz, double highHz)
    {
        var binHz = (double)_sampleRate / _fftSize;
        var first = Math.Max(1, (int)(lowHz / binHz));
        var last = Math.Min(_spectrum.Length - 1, (int)(highHz / binHz));
        if (last < first) return 0;
        var sum = 0f;
        for (var k = first; k <= last; k++) sum += _spectrum[k] * _spectrum[k];
        return MathF.Sqrt(sum);
    }

    /// <summary>
    /// Auto-range por banda. Teto: ataque instantaneo, decaimento lento
    /// (~0,5 %/bloco). Piso: queda instantanea, subida lenta — assim o piso
    /// segue o rumor/quieto e o teto segue o pico, sem "cair" no silencio.
    /// </summary>
    private void UpdateBandRanges()
    {
        if (!_bandRangeReady)
        {
            for (var i = 0; i < _bands.Length; i++) { _bandLo[i] = _bands[i]; _bandHi[i] = _bands[i]; }
            _bandRangeReady = true;
            return;
        }
        const float Track = 0.005f;
        for (var i = 0; i < _bands.Length; i++)
        {
            var x = _bands[i];
            _bandHi[i] = x > _bandHi[i] ? x : _bandHi[i] + (x - _bandHi[i]) * Track;
            _bandLo[i] = x < _bandLo[i] ? x : _bandLo[i] + (x - _bandLo[i]) * Track;
        }
    }

    /// <summary>
    /// Normaliza a banda no auto-range. Faixa muito estreita (< 2 %) nao tem
    /// informacao util -> 0 (o shader trata como "sem sinal").
    /// </summary>
    private float NormalizeBand(int index)
    {
        if (!_bandRangeReady) return 0f;
        var lo = _bandLo[index];
        var hi = _bandHi[index];
        var span = hi - lo;
        if (span < 0.02f) return 0f;
        return Math.Clamp((_bands[index] - lo) / span, 0f, 1f);
    }

    /// <summary>
    /// Fase de compasso a partir do BPM estimado. So publica quando o lock e'
    /// confiavel (>= 4 onsets e dispersao baixa) — com instrumento solto o
    /// BPM oscila (100 -> 50 -> 88 -> 66 nos ensaios) e uma fase nesse cenario
    /// faria o visual pulsar fora do compasso. Sem lock -> fase 0.
    /// </summary>
    private void UpdateBeatPhase()
    {
        if (_bpmConfidence < 0.6 || _bpm <= 0 || _lastOnsetMs < 0)
        {
            _beatPhase = 0f;
            return;
        }
        var period = 60000.0 / _bpm;
        if (period <= 1) { _beatPhase = 0f; return; }
        var phase = ((_clockMs - _lastOnsetMs) / period) % 1.0;
        if (phase < 0) phase += 1.0;
        _beatPhase = (float)Math.Clamp(phase, 0.0, 1.0);
    }
}
