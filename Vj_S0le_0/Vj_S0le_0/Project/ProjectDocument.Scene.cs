using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Vj_S0le_0.Project;

public sealed class SceneData
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    [JsonPropertyName("name")]
    public string Name { get; set; } = "Scene";

    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    /// <summary>Back to front: the last layer is drawn on top.</summary>
    [JsonPropertyName("layers")]
    public List<LayerData> Layers { get; set; } = new();

    /// <summary>
    /// Optional generative mode override for this scene (wall per-cell
    /// visuals). Null/empty = inherit the global generative mode. Only
    /// non-feedback modes are honoured per cell — feedback shares one
    /// global ping-pong FBO and cannot be replicated per cell.
    /// </summary>
    [JsonPropertyName("gen_mode")]
    public string? GenMode { get; set; }
}

public sealed class LayerData
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    [JsonPropertyName("name")]
    public string Name { get; set; } = "Layer";

    [JsonPropertyName("media_uri")]
    public string MediaUri { get; set; } = "";

    [JsonPropertyName("opacity")]
    public double Opacity { get; set; } = 1.0;

    [JsonPropertyName("visible")]
    public bool Visible { get; set; } = true;

    /// <summary>"once", "loop" or "pingpong" (video layers only).</summary>
    [JsonPropertyName("loop")]
    public string Loop { get; set; } = "loop";

    /// <summary>Region start in seconds (0 = file start).</summary>
    [JsonPropertyName("in_point")]
    public double InPoint { get; set; }

    /// <summary>Region end in seconds; <= 0 means end of file.</summary>
    [JsonPropertyName("out_point")]
    public double OutPoint { get; set; } = -1;

    /// <summary>Playback speed multiplier, clamped 0.25..4.</summary>
    [JsonPropertyName("speed")]
    public double Speed { get; set; } = 1.0;

    /// <summary>
    /// Video layers: feed the file's audio track into the composition mix
    /// (VideoAudioBus) — follows the transport position, feeds the reactive
    /// analysis and the WASAPI output. False for silent clips.
    /// </summary>
    [JsonPropertyName("audio_enabled")]
    public bool AudioEnabled { get; set; }

    /// <summary>
    /// Manual A/V sync offset in seconds (schema v26). The clip audio is read
    /// at <c>video_position + sync_offset</c>: positive values make the audio
    /// play from a later file position (audio ahead of the picture), negative
    /// delays it. Range -2..+2 s, persisted per layer.
    /// </summary>
    [JsonPropertyName("sync_offset")]
    public double SyncOffset { get; set; }

    /// <summary>
    /// Generative shader override for this layer (schema v22). Null/empty =
    /// draw <see cref="MediaUri"/> normally. A valid mode name renders the
    /// generative GLSL into a per-layer FBO inside the layer rect, over the
    /// media frame — the media URI is preserved so clearing the mode restores
    /// the clip. Feedback modes require the shared ping-pong FBO pair and are
    /// global only.
    /// </summary>
    [JsonPropertyName("gen_mode")]
    public string? GenMode { get; set; }

    /// <summary>Per-layer scale for its generative shader (0.1..4); 1 keeps the default framing.</summary>
    [JsonPropertyName("gen_scale")]
    public double GenScale { get; set; } = 1.0;

    /// <summary>Opacity/mix of this layer's generated shader over its media (0..1).</summary>
    [JsonPropertyName("gen_opacity")]
    public double GenOpacity { get; set; } = 0.7;

    /// <summary>Null uses the legacy single effect. An empty array explicitly disables layer effects.</summary>
    [JsonPropertyName("effects")]
    public LayerEffect[]? Effects { get; set; }

    /// <summary>
    /// Per-layer aspect mode (schema v23) — Resolume-style clip fit/fill,
    /// but per layer instead of the global <c>RenderModule.MediaMode</c>:
    /// <c>"fit"</c> letterboxes inside the rect (aspect preserved, bars
    /// possible), <c>"cover"</c> fills the rect cropping overflow,
    /// <c>"stretch"</c> ignores aspect entirely. Null/empty = inherit the
    /// global MediaMode (legacy behaviour — old projects unchanged).
    /// </summary>
    [JsonPropertyName("fit_mode")]
    public string? FitMode { get; set; }

    /// <summary>Valid <see cref="FitMode"/> values (lowercase).</summary>
    public static readonly string[] FitModes = { "fit", "cover", "stretch", "native" };

    /// <summary>Normalizes a fit_mode value; returns null for invalid/empty.</summary>
    public static string? NormalizeFitMode(string? mode)
    {
        if (string.IsNullOrWhiteSpace(mode)) return null;
        var m = mode.Trim().ToLowerInvariant();
        return Array.IndexOf(FitModes, m) >= 0 ? m : null;
    }

    /// <summary>
    /// Cor de destaque do clipe no deck (schema v25) — "#RRGGBB" estilo Arena.
    /// Null/vazio = cores de estado padrão (ciano/âmbar por tipo). Só UI:
    /// não afeta render, não é uniform de shader.
    /// </summary>
    [JsonPropertyName("accent_color")]
    public string? AccentColor { get; set; }

    /// <summary>
    /// Folder playlist (schema v29) — Resolume Auto Pilot style: absolute
    /// directory whose video files play sequentially on this layer. When the
    /// current clip finishes its transport region the layer advances to the
    /// next file (sorted by name, wraps around). Empty = single-clip layer.
    /// While set, the transport behaves as "once" per clip regardless of
    /// <see cref="Loop"/> — the playlist IS the loop.
    /// </summary>
    [JsonPropertyName("playlist_dir")]
    public string PlaylistDir { get; set; } = "";

    /// <summary>
    /// Layer rectangle in normalized output space (0..1, origin top-left).
    /// Defaults to the full frame so pre-rect projects render unchanged.
    /// </summary>
    [JsonPropertyName("rect_x")]
    public double RectX { get; set; }

    [JsonPropertyName("rect_y")]
    public double RectY { get; set; }

    [JsonPropertyName("rect_w")]
    public double RectW { get; set; } = 1.0;

    [JsonPropertyName("rect_h")]
    public double RectH { get; set; } = 1.0;

    /// <summary>Transform scale per axis, around the layer rectangle center (0.1..4).</summary>
    [JsonPropertyName("transform_scale_x")]
    public double TransformScaleX { get; set; } = 1.0;
    [JsonPropertyName("transform_scale_y")]
    public double TransformScaleY { get; set; } = 1.0;
    [JsonPropertyName("transform_rotation")]
    public double TransformRotation { get; set; }

    /// <summary>
    /// Shallow copy used by <c>SceneModule</c> for per-layer audition drafts —
    /// the draft clone is mutated privately and only the visual fields are
    /// committed back on TAKE.
    /// </summary>
    public LayerData Clone()
    {
        var copy = (LayerData)MemberwiseClone();
        copy.Effects = Effects == null ? null : (LayerEffect[])Effects.Clone();
        return copy;
    }
}

public sealed class PresetData
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = "Preset";

    [JsonPropertyName("scene_id")]
    public string SceneId { get; set; } = "";

    [JsonPropertyName("layers")]
    public List<PresetLayerData> Layers { get; set; } = new();
}

public sealed class PresetLayerData
{
    [JsonPropertyName("layer_id")]
    public string LayerId { get; set; } = "";

    [JsonPropertyName("opacity")]
    public double Opacity { get; set; } = 1.0;

    [JsonPropertyName("visible")]
    public bool Visible { get; set; } = true;
}

public sealed class MediaBankEntry
{
    [JsonPropertyName("uri")]
    public string Uri { get; set; } = "";

    [JsonPropertyName("name")]
    public string Name { get; set; } = "";
}

