using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Vj_S0le_0.Project;

/// <summary>GLSL/ISF generator drawn fullscreen over the scene.</summary>
public sealed class ShaderSettings
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; }

    /// <summary>Per-layer shader chain render scale. 1 is the default; lower values reduce GPU cost.</summary>
    public double LayerFxResolutionScale { get; set; } = 1.0;

    /// <summary>File name inside the shader library.</summary>
    [JsonPropertyName("file")]
    public string File { get; set; } = "";

    /// <summary>Output alpha for blending over the scene (0..1).</summary>
    [JsonPropertyName("alpha")]
    public double Alpha { get; set; } = 1.0;
}

/// <summary>Built-in generative art pass, including rotoscope and signal modes.</summary>
public sealed class GenerativeSettings
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; }

    /// <summary>Per-layer shader chain render scale. 1 is the default; lower values reduce GPU cost.</summary>
    public double LayerFxResolutionScale { get; set; } = 1.0;

    /// <summary>Canonical mode names are exposed by GenerativeModule.Modes.</summary>
    [JsonPropertyName("mode")]
    public string Mode { get; set; } = "noise";

    [JsonPropertyName("speed")]
    public double Speed { get; set; } = 1.0;

    [JsonPropertyName("scale")]
    public double Scale { get; set; } = 1.0;

    [JsonPropertyName("seed")]
    public int Seed { get; set; }

    /// <summary>Feedback decay for the feedback mode (0.80..0.985).</summary>
    [JsonPropertyName("trail")]
    public double Trail { get; set; } = 0.92;

    [JsonPropertyName("alpha")]
    public double Alpha { get; set; } = 1.0;

    /// <summary>Detail/complexity: more layers, fragments, subdivisions (0.1..4).</summary>
    [JsonPropertyName("detail")]
    public double Detail { get; set; } = 1.0;

    /// <summary>Color shift/palette travel (0..1).</summary>
    [JsonPropertyName("color")]
    public double Color { get; set; } = 0.5;

    /// <summary>Audio reactivity amount (0..2). Multiplies band/beat response in shaders.</summary>
    [JsonPropertyName("react")]
    public double React { get; set; } = 1.0;

    /// <summary>Symmetry/kaleidoscope folds (1..8). 1 = no mirror.</summary>
    [JsonPropertyName("symmetry")]
    public double Symmetry { get; set; } = 1.0;
}

/// <summary>Live cinema timeline: transport + ordered cue list.</summary>
public sealed class CinemaSettings
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; }

    /// <summary>Per-layer shader chain render scale. 1 is the default; lower values reduce GPU cost.</summary>
    public double LayerFxResolutionScale { get; set; } = 1.0;

    /// <summary>Transport state persisted so a show resumes where it stopped.</summary>
    [JsonPropertyName("playing")]
    public bool Playing { get; set; }

    /// <summary>Playhead position in seconds.</summary>
    [JsonPropertyName("position")]
    public double Position { get; set; }

    /// <summary>Restart from zero when the last cue fires.</summary>
    [JsonPropertyName("loop")]
    public bool Loop { get; set; }

    /// <summary>Tempo for beat-based cue scheduling; 0 = free-running seconds.</summary>
    [JsonPropertyName("bpm")]
    public double Bpm { get; set; }

    /// <summary>Timeline speed multiplier, clamped 0.25..4 (1 = realtime).</summary>
    [JsonPropertyName("speed")]
    public double Speed { get; set; } = 1.0;

    /// <summary>
    /// When true the playhead follows external MIDI Clock pulses (0xF8, 24
    /// PPQN) instead of the internal deltaTime — the DJ's sequencer becomes
    /// the timecode master.
    /// </summary>
    [JsonPropertyName("clock_sync")]
    public bool ClockSync { get; set; }

    /// <summary>When true the playhead follows incoming MTC quarter frames (absolute time).</summary>
    [JsonPropertyName("mtc_sync")]
    public bool MtcSync { get; set; }

    /// <summary>
    /// When true the playhead follows decoded SMPTE LTC arriving on the
    /// audio bus (AudioModule.LtcFrameReady — waveIn/NDI/kinect mic/smoke).
    /// </summary>
    [JsonPropertyName("ltc_sync")]
    public bool LtcSync { get; set; }

    /// <summary>LTC frame rate override (24/25/30); 0 = decoder heuristic.</summary>
    [JsonPropertyName("ltc_fps")]
    public double LtcFps { get; set; }

    /// <summary>Named cue lists ("songs") the operator can switch between live.</summary>
    [JsonPropertyName("setlists")]
    public List<CinemaSetlistData> Setlists { get; set; } = new();

    /// <summary>Name of the setlist currently loaded into <see cref="Cues"/>.</summary>
    [JsonPropertyName("active_setlist")]
    public string ActiveSetlist { get; set; } = "";

    /// <summary>
    /// When true and a setlist is active, reaching the end of the timeline
    /// auto-loads the next setlist and keeps playing (QLab Playlist Group /
    /// Resolume Autopilot "next" semantics — the operator queues the whole
    /// show, not just one song).
    /// </summary>
    [JsonPropertyName("auto_next")]
    public bool AutoNext { get; set; }

    [JsonPropertyName("cues")]
    public List<CinemaCueData> Cues { get; set; } = new();
}

/// <summary>One named song/setlist section: its own cue list and optional BPM override.</summary>
public sealed class CinemaSetlistData
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    [JsonPropertyName("name")]
    public string Name { get; set; } = "setlist";

    /// <summary>BPM override for this song; 0 = keep the timeline BPM.</summary>
    [JsonPropertyName("bpm")]
    public double Bpm { get; set; }

    [JsonPropertyName("cues")]
    public List<CinemaCueData> Cues { get; set; } = new();
}

/// <summary>One timed action fired by the cinema timeline.</summary>
public sealed class CinemaCueData
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>Trigger time in seconds from timeline start.</summary>
    [JsonPropertyName("time")]
    public double Time { get; set; }

    /// <summary>"scene.switch", "layer.opacity" or "generative.mode".</summary>
    [JsonPropertyName("action")]
    public string Action { get; set; } = "scene.switch";

    /// <summary>Scene index / layer index / generative mode name ("off" disables).</summary>
    [JsonPropertyName("target")]
    public string Target { get; set; } = "0";

    /// <summary>Opacity for layer.opacity cues (0..1).</summary>
    [JsonPropertyName("value")]
    public double? Value { get; set; }

    /// <summary>
    /// Lookahead in seconds: the cue fires this early so the visible result
    /// lands on the beat (LTCue-style lead compensation for our own clock).
    /// </summary>
    [JsonPropertyName("lead")]
    public double Lead { get; set; }
}

