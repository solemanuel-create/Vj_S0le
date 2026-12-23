using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Vj_S0le_0.Project;

public sealed class MidiSettings
{
    /// <summary>Device name match (case-insensitive substring). Empty = first available.</summary>
    [JsonPropertyName("input_device")]
    public string InputDevice { get; set; } = "";

    [JsonPropertyName("output_device")]
    public string OutputDevice { get; set; } = "";

    [JsonPropertyName("mappings")]
    public List<MidiMappingData> Mappings { get; set; } = new();

    /// <summary>
    /// Controle APC cujo preset default já foi semeado neste projeto
    /// ("apc40"/"apc25"/"apcmini"). Vazio = ainda não semeou — permite
    /// re-semear se o usuário trocar de controller, e impede re-seed a
    /// cada abertura (learns/deleções manuais são respeitados).
    /// </summary>
    [JsonPropertyName("apc_preset")]
    public string ApcPreset { get; set; } = "";
}

/// <summary>Motion-to-MIDI instrument (Webcam Piano): frame differencing over a pad grid.</summary>
public sealed class PianoSettings
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; }

    /// <summary>Camera URI ("webcam:0", "webcam:Nome"). Empty = the app default.</summary>
    [JsonPropertyName("webcam")]
    public string Webcam { get; set; } = "";

    [JsonPropertyName("grid_x")]
    public int GridX { get; set; } = 8;

    [JsonPropertyName("grid_y")]
    public int GridY { get; set; } = 6;

    /// <summary>MIDI note for the bottom-left pad.</summary>
    [JsonPropertyName("root_note")]
    public int RootNote { get; set; } = 36;

    [JsonPropertyName("scale")]
    public string Scale { get; set; } = "pentatonic";

    /// <summary>Movement amount that turns a pad on (normalized 0..1).</summary>
    [JsonPropertyName("threshold")]
    public double Threshold { get; set; } = 0.02;

    /// <summary>Per-tick movement retention (0..1); the tutorial uses 0.5.</summary>
    [JsonPropertyName("decay")]
    public double Decay { get; set; } = 0.5;

    [JsonPropertyName("velocity_mult")]
    public double VelocityMult { get; set; } = 20;

    /// <summary>MIDI channel 0-15.</summary>
    [JsonPropertyName("channel")]
    public int Channel { get; set; }

    [JsonPropertyName("flip_horizontal")]
    public bool FlipHorizontal { get; set; } = true;
}

/// <summary>
/// Fase 14 - Videodança (base): tracking opcional de corpo/movimento.
/// OFF = pass-through/neutro (nenhum sinal injetado). Fontes reutilizam
/// infraestrutura existente (Kinect skeleton bridge / webcam motion).
/// </summary>
public sealed class TrackingSettings
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; }

    /// <summary>"kinect_skeleton" (corpo via bridge v1), "webcam_motion"
    /// (movimento por câmera), "kinect_depth" (Fase 17: sinais de
    /// profundidade do stream kinect:* em cena) ou "hand_osc" (Fase 24:
    /// landmarks MediaPipe Hands via OSC /vj/hand/lm — sidecar
    /// tools/handtrack/hand_track_osc.py; requer módulo OSC ligado).</summary>
    [JsonPropertyName("source")]
    public string Source { get; set; } = "kinect_skeleton";

    /// <summary>Camera URI for webcam_motion (empty = app default webcam).</summary>
    [JsonPropertyName("webcam")]
    public string Webcam { get; set; } = "";

    /// <summary>Smoothing 0..0.95 applied to normalized signals.</summary>
    [JsonPropertyName("smoothing")]
    public double Smoothing { get; set; } = 0.35;

    /// <summary>MIDI out channel for tracking CCs (-1 = off; 0-15 = channel).
    /// Emits presence/motion/handL/handR as CC 20-23 so operators can map
    /// body motion to synth/VJ params without touching code.</summary>
    [JsonPropertyName("midi_channel")]
    public int MidiChannel { get; set; } = -1;

    /// <summary>Visual dos emissores de dedo nos shaders .fs (Fase 24.8):
    /// "glow" = halo radial suave (default, comportamento original da Fase 24);
    /// "orb" = orbe/esfera sólida na ponta do indicador (pinch encolhe);
    /// "portal" = vídeo/câmera em tela cheia e o shader dentro da esfera.
    /// Só afeta shaders .fs — o generativo não declara u_finger_*.</summary>
    [JsonPropertyName("finger_mode")]
    public string FingerMode { get; set; } = "glow";
}

/// <summary>
/// Interruptor mestre do Kinect v1: OFF devolve o sensor ao Windows — o
/// bridge do skeleton nao sobe (sem retry/spam) e fontes kinect:* sao
/// bloqueadas na UI. Independente de tracking.enabled (que so' governa os
/// sinais u_tracking_*).
/// </summary>
public sealed class KinectSettings
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;
}

/// <summary>Reactive audio input: winmm capture + FFT band analysis.</summary>
public sealed class AudioSettings
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; }

    /// <summary>Device name match (case-insensitive substring) or index.</summary>
    [JsonPropertyName("input_device")]
    public string InputDevice { get; set; } = "";

    /// <summary>
    /// Capture backend for reactive audio input (schema v28): "mme" (default,
    /// winmm waveIn — caminho validado em show) or "wasapi" (NAudio
    /// WasapiCapture shared mode — reads the endpoint's native mix format,
    /// no MME resample; opt-in because it is a different capture path).
    /// </summary>
    [JsonPropertyName("input_driver")]
    public string InputDriver { get; set; } = "mme";

    /// <summary>Display gain for spectrum bars.</summary>
    [JsonPropertyName("gain")]
    public double Gain { get; set; } = 1.0;

    /// <summary>Per-frame band smoothing (0 = instant, 0.95 = heavy).</summary>
    [JsonPropertyName("smoothing")]
    public double Smoothing { get; set; } = 0.6;

    /// <summary>Auto-gain: normaliza RMS para ~0.18 antes da analise
    /// ( ganho 0.25x..6x, ataque lento — evita pump em material dinamico ).</summary>
    [JsonPropertyName("auto_gain")]
    public bool AutoGain { get; set; } = true;

    /// <summary>Piso do noise gate em RMS (0 = desligado). Definido por
    /// Calibrate() — histerese linear 0.7x..1.3x atenua as bandas.</summary>
    [JsonPropertyName("gate_threshold")]
    public double GateThreshold { get; set; }

    /// <summary>Nome do ultimo preset aplicado ("" = manual). So informativo —
    /// os valores concretos (smoothing/auto_gain/gate) ja estao persistidos.</summary>
    [JsonPropertyName("preset")]
    public string Preset { get; set; } = "";

    /// <summary>Reatividade global 0..2 (1 = normal) — escala TODOS os
    /// uniforms de energia de audio de uma vez (padrao openVJ/NyrexVJ:
    /// "Reactivity" global, nao por shader). 0 = audio nao move nada.</summary>
    [JsonPropertyName("reactivity")]
    public double Reactivity { get; set; } = 1.0;

    [JsonPropertyName("fft_size")]
    public int FftSize { get; set; } = 2048;

    [JsonPropertyName("show_overlay")]
    public bool ShowOverlay { get; set; } = true;

    /// <summary>Backend do driver de saida: "wasapi" (endpoints MMDevice),
    /// "mme" (waveOut legado, ids "mme:{i}") ou "asio" (drivers ASIO por nome).</summary>
    [JsonPropertyName("output_driver")]
    public string OutputDriver { get; set; } = "wasapi";

    /// <summary>Endpoint do backend escolhido para monitorar o arquivo local —
    /// vazio = dispositivo default do Windows / primeiro driver ASIO.</summary>
    [JsonPropertyName("output_device")]
    public string OutputDevice { get; set; } = "";

    /// <summary>Volume da saida monitorada 0..1.25.</summary>
    [JsonPropertyName("output_volume")]
    public double OutputVolume { get; set; } = 0.8;

    /// <summary>Ganho visual da banda LOW (20-250 Hz) em dB (-15..+15).
    /// Escala o nivel da banda que alimenta os visuais (u_audio_*, medidores)
    /// — NAO toca o audio de saida nem a captura. Substitui o antigo EQ de
    /// monitor (eq_*_db): a saida e' bit-transparent desde 2026-12-23.</summary>
    [JsonPropertyName("band_low_db")]
    public double BandLowDb { get; set; }
    [JsonPropertyName("band_mid_db")]
    public double BandMidDb { get; set; }
    [JsonPropertyName("band_high_db")]
    public double BandHighDb { get; set; }
}

