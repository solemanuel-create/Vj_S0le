using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Vj_S0le_0.Project;

public sealed class ProjectDocument
{
    public const int CurrentSchemaVersion = 29;

    [JsonPropertyName("schema_version")]
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    [JsonPropertyName("app_version")]
    public string AppVersion { get; set; } = "0.24.0-ui-workspaces";

    [JsonPropertyName("created_at")]
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    [JsonPropertyName("modified_at")]
    public DateTimeOffset ModifiedAt { get; set; } = DateTimeOffset.UtcNow;

    [JsonPropertyName("name")]
    public string Name { get; set; } = "Untitled";

    [JsonPropertyName("settings")]
    public ProjectSettings Settings { get; set; } = new();

    [JsonPropertyName("scenes")]
    public List<SceneData> Scenes { get; set; } = new();

    [JsonPropertyName("presets")]
    public List<PresetData> Presets { get; set; } = new();

    [JsonPropertyName("surfaces")]
    public List<SurfaceData> Surfaces { get; set; } = new();

    [JsonPropertyName("mapping_routes")]
    public List<MappingRouteData> MappingRoutes { get; set; } = new();

    [JsonPropertyName("midi")]
    public MidiSettings Midi { get; set; } = new();

    [JsonPropertyName("piano")]
    public PianoSettings Piano { get; set; } = new();

    [JsonPropertyName("tracking")]
    public TrackingSettings Tracking { get; set; } = new();

    [JsonPropertyName("kinect")]
    public KinectSettings Kinect { get; set; } = new();

    [JsonPropertyName("audio")]
    public AudioSettings Audio { get; set; } = new();

    [JsonPropertyName("shader")]
    public ShaderSettings Shader { get; set; } = new();

    [JsonPropertyName("generative")]
    public GenerativeSettings Generative { get; set; } = new();

    [JsonPropertyName("cinema")]
    public CinemaSettings Cinema { get; set; } = new();

    [JsonPropertyName("wall")]
    public WallSettings Wall { get; set; } = new();

    [JsonPropertyName("output_transform")]
    public OutputTransformSettings OutputTransform { get; set; } = new();

    /// <summary>Cenas disparadas por horario (Fase 15 — instalacoes).</summary>
    [JsonPropertyName("scheduler")]
    public SchedulerSettings Scheduler { get; set; } = new();

    /// <summary>Iluminacao DMX/Art-Net/sACN (Fase 16).</summary>
    [JsonPropertyName("lighting")]
    public LightingSettings Lighting { get; set; } = new();

    /// <summary>Ponte OSC p/ interoperabilidade (Fase 19).</summary>
    [JsonPropertyName("osc")]
    public OscSettings Osc { get; set; } = new();

    [JsonPropertyName("program_out")]
    public ProgramOutSettings ProgramOut { get; set; } = new();

    /// <summary>Estado de interface persistido — workspaces de layout (I5, schema v24).</summary>
    [JsonPropertyName("ui")]
    public UiSettings Ui { get; set; } = new();

    [JsonPropertyName("advanced_output")]
    public AdvancedOutputSettings AdvancedOutput { get; set; } = new();

    [JsonPropertyName("media_bank")]
    public List<MediaBankEntry> MediaBank { get; set; } = new();

    [JsonPropertyName("metadata")]
    public Dictionary<string, string> Metadata { get; set; } = new();

    public static JsonSerializerOptions JsonOptions { get; } = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    public static ProjectDocument? FromJson(string json)
    {
        return JsonSerializer.Deserialize<ProjectDocument>(json, JsonOptions);
    }

    public ProjectDocument Clone()
    {
        var json = ToJson();
        return FromJson(json) ?? new ProjectDocument();
    }

    /// <summary>
    /// Canonical JSON of everything that defines the project state. Volatile
    /// bookkeeping is excluded: <c>modified_at</c> is stamped with "now" on
    /// every save, so counting it would make an unchanged project look
    /// different after a reopen. This is the save-state-checksum idea from
    /// the community: compare state, not wall-clock noise.
    /// </summary>
    public string StateJson()
    {
        var node = JsonNode.Parse(ToJson());
        if (node is JsonObject obj) obj.Remove("modified_at");
        return node?.ToJsonString() ?? "{}";
    }

    /// <summary>
    /// Short SHA-256 of <see cref="StateJson"/>. Shown in the log/UI so a
    /// human can compare "before close" and "after open" numbers instead of
    /// trusting their eyes. Equal fingerprint = identical state.
    /// </summary>
    public string Fingerprint()
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(StateJson()));
        return Convert.ToHexString(hash)[..12].ToLowerInvariant();
    }

    /// <summary>Full state comparison (order-sensitive canonical JSON).</summary>
    public bool StateEquals(ProjectDocument other) =>
        string.Equals(StateJson(), other.StateJson(), StringComparison.Ordinal);
}

/// <summary>
/// Resolume-style Advanced Output state. It is intentionally additive to the
/// legacy surfaces so existing projects keep loading unchanged.
/// </summary>
public sealed class AdvancedOutputSettings
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; }

    [JsonPropertyName("use_uv_remap")]
    public bool UseUvRemap { get; set; }

    [JsonPropertyName("test_card")]
    public bool TestCard { get; set; }

    [JsonPropertyName("editor_mode")]
    public string EditorMode { get; set; } = "output";

    [JsonPropertyName("snap_distance")]
    public double SnapDistance { get; set; } = 0.015;

    [JsonPropertyName("screens")]
    public List<AdvancedScreenData> Screens { get; set; } = new();
}

public sealed class AdvancedScreenData
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    [JsonPropertyName("name")]
    public string Name { get; set; } = "Screen";

    [JsonPropertyName("monitor_id")]
    public string MonitorId { get; set; } = "";

    [JsonPropertyName("width")]
    public int Width { get; set; } = 1920;

    [JsonPropertyName("height")]
    public int Height { get; set; } = 1080;

    [JsonPropertyName("slices")]
    public List<AdvancedSliceData> Slices { get; set; } = new();
}

public sealed class AdvancedSliceData
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    [JsonPropertyName("name")]
    public string Name { get; set; } = "Slice";

    [JsonPropertyName("visible")]
    public bool Visible { get; set; } = true;

    [JsonPropertyName("opacity")]
    public double Opacity { get; set; } = 1.0;

    [JsonPropertyName("source_surface_id")]
    public string SourceSurfaceId { get; set; } = "";

    /// <summary>"program" = feed do programa da cena (UV remap); "surface" = fonte independente (mapping surface).</summary>
    [JsonPropertyName("source_mode")]
    public string SourceMode { get; set; } = "program";

    [JsonPropertyName("input_rect")]
    public AdvancedRect InputRect { get; set; } = new();

    [JsonPropertyName("input_polygon")]
    public List<AdvancedPoint> InputPolygon { get; set; } = new();

    [JsonPropertyName("output_quad")]
    public List<AdvancedPoint> OutputQuad { get; set; } = AdvancedPoint.UnitSquare();

    [JsonPropertyName("output_mesh")]
    public AdvancedMeshData OutputMesh { get; set; } = new();

    [JsonPropertyName("mask")]
    public AdvancedMaskData Mask { get; set; } = new();

    [JsonPropertyName("color_correction")]
    public AdvancedColorCorrection ColorCorrection { get; set; } = new();
}

public sealed class AdvancedRect
{
    [JsonPropertyName("x")]
    public double X { get; set; }

    [JsonPropertyName("y")]
    public double Y { get; set; }

    [JsonPropertyName("width")]
    public double Width { get; set; } = 1.0;

    [JsonPropertyName("height")]
    public double Height { get; set; } = 1.0;
}

public sealed class AdvancedPoint
{
    [JsonPropertyName("x")]
    public double X { get; set; }

    [JsonPropertyName("y")]
    public double Y { get; set; }

    public static List<AdvancedPoint> UnitSquare() => new()
    {
        new AdvancedPoint { X = 0, Y = 0 },
        new AdvancedPoint { X = 1, Y = 0 },
        new AdvancedPoint { X = 1, Y = 1 },
        new AdvancedPoint { X = 0, Y = 1 }
    };
}

public sealed class AdvancedMeshData
{
    [JsonPropertyName("columns")]
    public int Columns { get; set; } = 2;

    [JsonPropertyName("rows")]
    public int Rows { get; set; } = 2;

    /// <summary>Smooth (Catmull-Rom) surface through the vertices instead of per-cell bilinear patches.</summary>
    [JsonPropertyName("smooth")]
    public bool Smooth { get; set; }

    [JsonPropertyName("vertices")]
    public List<AdvancedPoint> Vertices { get; set; } = new();
}

public sealed class AdvancedMaskData
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; }

    [JsonPropertyName("polygon")]
    public List<AdvancedPoint> Polygon { get; set; } = new();

    [JsonPropertyName("feather")]
    public double Feather { get; set; } = 0.02;
}

public sealed class AdvancedColorCorrection
{
    [JsonPropertyName("brightness")]
    public double Brightness { get; set; } = 1.0;

    [JsonPropertyName("contrast")]
    public double Contrast { get; set; } = 1.0;

    [JsonPropertyName("red")]
    public double Red { get; set; } = 1.0;

    [JsonPropertyName("green")]
    public double Green { get; set; } = 1.0;

    [JsonPropertyName("blue")]
    public double Blue { get; set; } = 1.0;
}

public sealed class ProjectSettings
{
    [JsonPropertyName("target_fps")]
    public int TargetFps { get; set; } = 60;

    [JsonPropertyName("output_width")]
    public int OutputWidth { get; set; } = 1920;

    [JsonPropertyName("output_height")]
    public int OutputHeight { get; set; } = 1080;

    [JsonPropertyName("active_scene")]
    public int ActiveScene { get; set; }

    /// <summary>Scene switch transition in ms; 0 = hard cut. Default 200ms crossfade.</summary>
    [JsonPropertyName("transition_ms")]
    public int TransitionMs { get; set; } = 200;

    /// <summary>Transition effect when TransitionMs &gt; 0: "fade" (crossfade) or "wipe" (left-to-right reveal).</summary>
    [JsonPropertyName("transition_kind")]
    public string TransitionKind { get; set; } = "fade";
}

/// <summary>
/// Estado de UI persistido no projeto (schema v24 — workspaces I5):
/// arranjos nomeados de paineis (aba do inspector por modo LIVE/MAP,
/// seções expandidas) que o operador salva e reaplica com 1 clique.
/// </summary>
public sealed class UiSettings
{
    /// <summary>Nome do workspace aplicado por último (preset embutido ou salvo; null = nenhum).</summary>
    [JsonPropertyName("active_workspace")]
    public string? ActiveWorkspace { get; set; }

    /// <summary>Workspaces salvos pelo operador.</summary>
    [JsonPropertyName("workspaces")]
    public List<UiWorkspaceData> Workspaces { get; set; } = new();

    /// <summary>
    /// Painéis do inspector destacados em janelas flutuantes (schema v25 —
    /// I6 fatia 3). Uma entrada por aba flutuante; vazia = tudo docked.
    /// </summary>
    [JsonPropertyName("floating_panels")]
    public List<UiFloatPanelData> FloatingPanels { get; set; } = new();
}

/// <summary>Janela flutuante persistida: aba do inspector + bounds.</summary>
public sealed class UiFloatPanelData
{
    /// <summary>Chave da aba: fontes | mapa | luz | sistema | saida.</summary>
    [JsonPropertyName("tab")]
    public string Tab { get; set; } = "";

    [JsonPropertyName("x")]
    public double X { get; set; }

    [JsonPropertyName("y")]
    public double Y { get; set; }

    [JsonPropertyName("w")]
    public double W { get; set; }

    [JsonPropertyName("h")]
    public double H { get; set; }
}

public sealed class UiWorkspaceData
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    /// <summary>"live" | "mapping" — modo console (AO VIVO / MAP).</summary>
    [JsonPropertyName("mode")]
    public string Mode { get; set; } = "live";

    /// <summary>Aba do inspector lembrada no modo live.</summary>
    [JsonPropertyName("tab_live")]
    public string TabLive { get; set; } = "mapa";

    /// <summary>Aba do inspector lembrada no modo mapping.</summary>
    [JsonPropertyName("tab_mapping")]
    public string TabMapping { get; set; } = "mapa";

    /// <summary>Performance workspace shows the scene/layer clip grid in the live deck.</summary>
    [JsonPropertyName("clip_grid")]
    public bool ClipGrid { get; set; }

    /// <summary>Estado IsExpanded por Expander nomeado (chave = x:Name sem "Exp").</summary>
    [JsonPropertyName("expanders")]
    public Dictionary<string, bool> Expanders { get; set; } = new();
}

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
    public static readonly string[] FitModes = { "fit", "cover", "stretch" };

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

/// <summary>Projection surface: a media quad warped onto four normalized screen corners (TL, TR, BR, BL).</summary>
public sealed class SurfaceData
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    [JsonPropertyName("name")]
    public string Name { get; set; } = "Surface";

    [JsonPropertyName("media_uri")]
    public string MediaUri { get; set; } = "";

    [JsonPropertyName("opacity")]
    public double Opacity { get; set; } = 1.0;

    [JsonPropertyName("visible")]
    public bool Visible { get; set; } = true;

    /// <summary>Normalized screen coordinates (0..1, origin top-left), order TL, TR, BR, BL.</summary>
    [JsonPropertyName("corners")]
    public List<SurfaceCorner> Corners { get; set; } = SurfaceCorner.UnitSquare();

    [JsonPropertyName("mask_mode")]
    public string MaskMode { get; set; } = "none";

    [JsonPropertyName("mask_left")]
    public double MaskLeft { get; set; }

    [JsonPropertyName("mask_top")]
    public double MaskTop { get; set; }

    [JsonPropertyName("mask_right")]
    public double MaskRight { get; set; } = 1.0;

    [JsonPropertyName("mask_bottom")]
    public double MaskBottom { get; set; } = 1.0;

    [JsonPropertyName("mask_feather")]
    public double MaskFeather { get; set; } = 0.05;

    public bool CornersEqual(SurfaceData other, double tolerance = 1e-9)
    {
        if (Corners.Count != other.Corners.Count) return false;
        for (var i = 0; i < Corners.Count; i++)
        {
            if (Math.Abs(Corners[i].X - other.Corners[i].X) > tolerance) return false;
            if (Math.Abs(Corners[i].Y - other.Corners[i].Y) > tolerance) return false;
        }
        return true;
    }
}

public sealed class MappingRouteData
{
    [JsonPropertyName("layer_id")]
    public string LayerId { get; set; } = "";

    [JsonPropertyName("surface_id")]
    public string SurfaceId { get; set; } = "";

    [JsonPropertyName("screen_id")]
    public string ScreenId { get; set; } = "";

    [JsonPropertyName("slice_id")]
    public string SliceId { get; set; } = "";
}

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

    /// <summary>Fase 24.3 — espelha o vídeo da webcam dentro dos retângulos
    /// de dedo (u_finger_flip nos shaders/generativo). OFF = imagem direta.</summary>
    [JsonPropertyName("finger_flip")]
    public bool FingerFlip { get; set; }

    /// <summary>Fase 24.7 — inverte a composição do efeito de dedo
    /// (u_finger_invert nos shaders/generativo): OFF = shader em tela
    /// cheia + vídeo da câmera dentro da esfera do dedo (padrão);
    /// ON = câmera em tela cheia + shader dentro da esfera.</summary>
    [JsonPropertyName("finger_invert")]
    public bool FingerInvert { get; set; }

    /// <summary>Fase 24.3 — desenha o esqueleto das mãos (21 landmarks,
    /// linhas GL) por cima do vídeo/shaders quando a fonte é hand_osc.
    /// Útil em modo só-vídeo para ver o que o MediaPipe está vendo.</summary>
    [JsonPropertyName("show_skeleton")]
    public bool ShowSkeleton { get; set; }

    /// <summary>Fase 24.5 — espelha o eixo X de todos os landmarks OSC
    /// (equivale ao selfieMode do MediaPipe): posições, esqueleto,
    /// satélites, pontas de dedo e sinais u_tracking_* espelham juntos,
    /// casando com uma prévia de câmera espelhada. Handedness não troca —
    /// o rótulo continua sendo a mão real do usuário.</summary>
    [JsonPropertyName("mirror")]
    public bool Mirror { get; set; }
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

    /// <summary>EQ 3 bandas da saida em dB (-15..+15): low-shelf 200 Hz,
    /// peaking 1 kHz, high-shelf 4 kHz (biquads RBJ).</summary>
    [JsonPropertyName("eq_low_db")]
    public double EqLowDb { get; set; }
    [JsonPropertyName("eq_mid_db")]
    public double EqMidDb { get; set; }
    [JsonPropertyName("eq_hi_db")]
    public double EqHiDb { get; set; }
}

/// <summary>GLSL/ISF generator drawn fullscreen over the scene.</summary>
public sealed class ShaderSettings
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; }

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

/// <summary>
/// Video wall: the window spans the union of the listed screens and each
/// screen renders one cell mapped to a scene index (parallel to Screens).
/// </summary>
public sealed class WallSettings
{
    public const string NoShader = "@none";
    public const string EmptySource = "@empty";

    /// <summary>Empty source uses the project scene. Other values are media URIs.</summary>
    [JsonPropertyName("sources")]
    public List<string> Sources { get; set; } = new();

    [JsonPropertyName("cell_enabled")]
    public List<bool> CellEnabled { get; set; } = new();

    /// <summary>-1 shows all enabled areas.</summary>
    [JsonPropertyName("solo_cell")]
    public int SoloCell { get; set; } = -1;

    public bool IsCellVisible(int index)
        => index >= 0 && index < 4 && (SoloCell < 0 || SoloCell == index)
            && (CellEnabled == null || index >= CellEnabled.Count || CellEnabled[index]);

    /// <summary>Library file per cell. Empty inherits the global shader.</summary>
    [JsonPropertyName("shaders")]
    public List<string> Shaders { get; set; } = new();

    [JsonPropertyName("calibrations")]
    public List<WallCalibration> Calibrations { get; set; } = new();

    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; }

    /// <summary>Monitor indexes (System.Windows.Forms.Screen.AllScreens order).</summary>
    [JsonPropertyName("screens")]
    public List<int> Screens { get; set; } = new();

    /// <summary>Scene index per cell; falls back to index % scene count.</summary>
    [JsonPropertyName("scenes")]
    public List<int> Scenes { get; set; } = new();

    /// <summary>
    /// Split the current viewport into 4 quadrant cells instead of spanning
    /// physical screens — useful for a single 4K output or preview/testing.
    /// </summary>
    [JsonPropertyName("quadrants")]
    public bool Quadrants { get; set; }

    /// <summary>
    /// Screen index reserved for the console chrome (Resolume-style advanced
    /// output): the window still spans all wall screens and video renders on
    /// every cell, but the UI panels are confined to this screen's rect —
    /// the other screens show clean fullscreen output. -1 = chrome everywhere.
    /// </summary>
    [JsonPropertyName("console_screen")]
    public int ConsoleScreen { get; set; } = -1;

    /// <summary>
    /// Per-cell mode only: every cell renders the ACTIVE scene (single
    /// program mirrored across screens) instead of the per-cell Scenes[]
    /// assignment. Scene switches propagate live to all cells.
    /// </summary>
    [JsonPropertyName("mirror")]
    public bool Mirror { get; set; }
}

/// <summary>
/// Global output transform (Resolume Output Transformation style): scales and
/// repositions the whole composed program inside the viewport — used to fit
/// content to a projector/screen of a different aspect or to push part of the
/// canvas off-edge. Applied to media+generative+shader; mapping surfaces stay
/// in absolute window space.
/// </summary>
public sealed class OutputTransformSettings
{
    /// <summary>Uniform scale of the program, 0.05..8 (1 = fill viewport).</summary>
    [JsonPropertyName("scale")]
    public double Scale { get; set; } = 1.0;

    /// <summary>Horizontal offset as a fraction of viewport width (-1..1).</summary>
    [JsonPropertyName("offset_x")]
    public double OffsetX { get; set; }

    /// <summary>Vertical offset as a fraction of viewport height (-1..1).</summary>
    [JsonPropertyName("offset_y")]
    public double OffsetY { get; set; }

    /// <summary>Rotation in degrees around the output center (-180..180).</summary>
    [JsonPropertyName("rotation")]
    public double Rotation { get; set; }

    /// <summary>Mirror the program horizontally (Resolume-style flip).</summary>
    [JsonPropertyName("mirror_x")]
    public bool MirrorX { get; set; }

    /// <summary>Mirror the program vertically.</summary>
    [JsonPropertyName("mirror_y")]
    public bool MirrorY { get; set; }

    /// <summary>Crop fractions 0..0.45 removed from each edge of the
    /// composition before the transform — crop+scale combined lets the VJ
    /// cut dead space without touching layers.</summary>
    [JsonPropertyName("crop_left")]
    public double CropLeft { get; set; }
    [JsonPropertyName("crop_top")]
    public double CropTop { get; set; }
    [JsonPropertyName("crop_right")]
    public double CropRight { get; set; }
    [JsonPropertyName("crop_bottom")]
    public double CropBottom { get; set; }
}

/// <summary>
/// Dedicated clean-feed output window (Resolume/MadMapper-style program
/// out): a borderless fullscreen window on a chosen display fed every frame
/// by the composition FBO at a fixed program resolution — independent of
/// the UI window size.
/// </summary>
public sealed class ProgramOutSettings
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; }

    /// <summary>Forms.Screen index of the target display; -1 = auto
    /// (first screen that is not the primary/console).</summary>
    [JsonPropertyName("screen")]
    public int Screen { get; set; } = -1;

    /// <summary>Stable display identity (Forms.Screen.DeviceName, e.g.
    /// "\\.\DISPLAY5"). Preferred over the volatile index when re-resolving
    /// the target after hot-plug / display topology changes.</summary>
    [JsonPropertyName("screen_device")]
    public string? ScreenDevice { get; set; }

    /// <summary>Program render resolution in pixels; 0x0 = native
    /// resolution of the target display.</summary>
    [JsonPropertyName("width")]
    public int Width { get; set; }

    [JsonPropertyName("height")]
    public int Height { get; set; }
}

public sealed class MidiMappingData
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>"cc", "note" or "pc".</summary>
    [JsonPropertyName("control")]
    public string Control { get; set; } = "cc";

    [JsonPropertyName("number")]
    public int Number { get; set; }

    /// <summary>0-15, or -1 for any channel.</summary>
    [JsonPropertyName("channel")]
    public int Channel { get; set; } = -1;

    /// <summary>"scene.switch" or "layer.opacity".</summary>
    [JsonPropertyName("action")]
    public string Action { get; set; } = "scene.switch";

    /// <summary>Scene index for scene.switch; layer index for layer.opacity.</summary>
    [JsonPropertyName("target")]
    public string Target { get; set; } = "0";
}

public sealed class SurfaceCorner
{
    [JsonPropertyName("x")]
    public double X { get; set; }

    [JsonPropertyName("y")]
    public double Y { get; set; }

    public static List<SurfaceCorner> UnitSquare() => new()
    {
        new SurfaceCorner { X = 0, Y = 0 },
        new SurfaceCorner { X = 1, Y = 0 },
        new SurfaceCorner { X = 1, Y = 1 },
        new SurfaceCorner { X = 0, Y = 1 }
    };

    public static List<SurfaceCorner> Inset(double left, double top, double right, double bottom) => new()
    {
        new SurfaceCorner { X = left, Y = top },
        new SurfaceCorner { X = right, Y = top },
        new SurfaceCorner { X = right, Y = bottom },
        new SurfaceCorner { X = left, Y = bottom }
    };
}

/// <summary>
/// Agendador de cenas para instalacoes (Fase 15): itens disparam por
/// relogio de parede (nao por frame — licao do vj-show: schedule por
/// show-time). Persistido no projeto; editavel via JSON/args.
/// </summary>
public sealed class SchedulerSettings
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; }

    [JsonPropertyName("items")]
    public List<SchedulerItem> Items { get; set; } = new();
}

public sealed class SchedulerItem
{
    /// <summary>Horario local "HH:mm" (24h).</summary>
    [JsonPropertyName("time")]
    public string Time { get; set; } = "08:00";

    /// <summary>Bitmask de dias: seg=1, ter=2, qua=4, qui=8, sex=16,
    /// sab=32, dom=64. 127 = todos os dias.</summary>
    [JsonPropertyName("days")]
    public int Days { get; set; } = 127;

    /// <summary>"scene" (vai p/ Scene), "next", "prev", "play", "pause",
    /// "stop" (transporte do cinema).</summary>
    [JsonPropertyName("action")]
    public string Action { get; set; } = "scene";

    /// <summary>Indice da cena alvo (action="scene"); -1 = proxima/atual+1
    /// tratado pelo action.</summary>
    [JsonPropertyName("scene")]
    public int Scene { get; set; } = -1;

    /// <summary>Rotulo livre p/ operador (aparece no log/UI).</summary>
    [JsonPropertyName("label")]
    public string Label { get; set; } = "";
}

/// <summary>
/// Iluminacao (Fase 16): o app e' o consolador — mantem ate 4 universos
/// DMX de 512ch em runtime e envia por Art-Net/sACN/serial. Canais sao
/// estado vivo (nao persistem); persistem patches (fonte→canal), outputs
/// e pixel maps. ADR em DECISIONS.md.
/// </summary>
public sealed class LightingSettings
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; }

    /// <summary>Master dimmer global 0..1 aplicado no envio.</summary>
    [JsonPropertyName("master")]
    public double Master { get; set; } = 1.0;

    /// <summary>Suavizacao da saida DMX 0..0.95 (0 = instantaneo, 0.95 =
    /// bem pesado). Attack/release por canal — so afeta a iluminacao,
    /// nunca as fontes de audio/video (regra de isolamento).</summary>
    [JsonPropertyName("smoothing")]
    public double Smoothing { get; set; } = 0.5;

    /// <summary>Fader de sensibilidade reativa 0..4 (1 = neutro). Escala
    /// so as fontes reativas (audio.*/tracking.*) dos patches DMX —
    /// const/manual/scene nao sao afetados. So iluminacao.</summary>
    [JsonPropertyName("sensitivity")]
    public double Sensitivity { get; set; } = 1.0;

    /// <summary>Perfil de interface: sl3000 | lumikit_pro2_rdm | generic_dmx | artnet_node | sacn_node.</summary>
    [JsonPropertyName("interface_profile")]
    public string InterfaceProfile { get; set; } = "sl3000";

    /// <summary>Nome amigavel da interface (exibicao/log).</summary>
    [JsonPropertyName("interface_name")]
    public string InterfaceName { get; set; } = "SL3000";

    [JsonPropertyName("outputs")]
    public List<LightingOutput> Outputs { get; set; } = new();

    [JsonPropertyName("patches")]
    public List<LightingPatch> Patches { get; set; } = new();

    [JsonPropertyName("pixel_maps")]
    public List<LightingPixelMap> PixelMaps { get; set; } = new();

    /// <summary>Fixtures declarados pelo operador (catalogo local do projeto).</summary>
    [JsonPropertyName("fixtures")]
    public List<LightingFixture> Fixtures { get; set; } = new();

    /// <summary>
    /// Entrada DMX de outra mesa (QLC+, GrandMA, Lumikit SHOW): Art-Net
    /// e/ou sACN. Desligado = neutro (a fonte "dmx.in" vale 0).
    /// </summary>
    [JsonPropertyName("dmx_input")]
    public DmxInputSettings DmxInput { get; set; } = new();
}

/// <summary>
/// Receptor de DMX externo (link de controle com outra mesa).
/// </summary>
public sealed class DmxInputSettings
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; }

    /// <summary>"artnet" | "sacn" | "both".</summary>
    [JsonPropertyName("protocol")]
    public string Protocol { get; set; } = "artnet";

    /// <summary>Porta UDP de escuta Art-Net (padrao 6454).</summary>
    [JsonPropertyName("artnet_port")]
    public int ArtNetPort { get; set; } = 6454;

    /// <summary>Porta UDP de escuta sACN (padrao 5568).</summary>
    [JsonPropertyName("sacn_port")]
    public int SacnPort { get; set; } = 5568;

    /// <summary>Universo aceito (0-based). -1 = todos.</summary>
    [JsonPropertyName("universe")]
    public int Universe { get; set; } = -1;

    /// <summary>
    /// IP de origem esperado (ex.: a maquina da mesa). Vazio = aceita
    /// qualquer origem (util em rede local confiavel).
    /// </summary>
    [JsonPropertyName("target")]
    public string Target { get; set; } = "";
}

/// <summary>Fixture de iluminacao declarado pelo operador.</summary>
public sealed class LightingFixture
{
    [JsonPropertyName("id")] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [JsonPropertyName("name")] public string Name { get; set; } = "Par LED";
    /// <summary>par_rgb | par_dimmer | generic_dmx</summary>
    [JsonPropertyName("type")] public string Type { get; set; } = "par_rgb";
    [JsonPropertyName("universe")] public int Universe { get; set; }
    [JsonPropertyName("start_channel")] public int StartChannel { get; set; } = 1;
    /// <summary>Quantidade de canais usados (3=RGB, 4=DRGB, 1=dimmer).</summary>
    [JsonPropertyName("channels")] public int Channels { get; set; } = 3;
    /// <summary>Modo: RGB, DRGB, Dimmer, RGBA, RGBAW, RGB7, RGB7B, Custom.</summary>
    [JsonPropertyName("mode")] public string Mode { get; set; } = "RGB";
    [JsonPropertyName("enabled")] public bool Enabled { get; set; } = true;
    [JsonPropertyName("note")] public string Note { get; set; } = "";
    /// <summary>Mapa de canais definido pelo operador (modo Custom). Cada item
    /// descreve um canal fisico do aparelho; vazio = usar perfil padrao.</summary>
    [JsonPropertyName("channel_map")] public List<LightingChannelSpec> ChannelMap { get; set; } = new();
}

/// <summary>Um canal de um equipamento (funcao + fonte + faixa de saida).
/// Referencias: QLC+ "Channels/Modes" e GrandMA "Fixture Type/Mode" — o
/// operador precisa trocar a ordem/funcao dos canais sem recompilar.</summary>
public sealed class LightingChannelSpec
{
    /// <summary>Offset 1..Channels dentro do fixture (1 = endereco inicial).</summary>
    [JsonPropertyName("channel")] public int Channel { get; set; } = 1;
    /// <summary>Dim|R|G|B|A|W|Strobe|Macro|Speed|Mode|Unused.</summary>
    [JsonPropertyName("function")] public string Function { get; set; } = "Unused";
    /// <summary>const|manual|audio.low|audio.mid|audio.high|audio.level|...</summary>
    [JsonPropertyName("source")] public string Source { get; set; } = "const";
    [JsonPropertyName("out_min")] public double OutMin { get; set; }
    [JsonPropertyName("out_max")] public double OutMax { get; set; } = 255;
    [JsonPropertyName("label")] public string Label { get; set; } = "";
}

/// <summary>
/// Ponte OSC (Fase 19): envia sinais vivos (audio/tracking/cena/gen/cinema)
/// p/ software externo (TouchDesigner, Ableton, Resolume, Blender) e recebe
/// comandos de controle. UDP — sem conexao; host/portas sao configuracao.
/// </summary>
public sealed class OscSettings
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; }

    /// <summary>Envia os sinais /vj/* para out_host:out_port.</summary>
    [JsonPropertyName("out_enabled")]
    public bool OutEnabled { get; set; } = true;

    /// <summary>Host destino dos sinais (ex.: "127.0.0.1", IP da máquina TD).</summary>
    [JsonPropertyName("out_host")]
    public string OutHost { get; set; } = "127.0.0.1";

    /// <summary>Porta UDP de saída (TD OSC In CHOP default comum: 10000).</summary>
    [JsonPropertyName("out_port")]
    public int OutPort { get; set; } = 9000;

    /// <summary>Porta UDP de entrada p/ comandos (/vj/scene, /vj/gen/mode...). 0 = off.</summary>
    [JsonPropertyName("in_port")]
    public int InPort { get; set; } = 9001;

    /// <summary>
    /// OSC 1.1 timetag (schema v27): quando true, cada tick de saída vai num
    /// #bundle com timetag NTP ~1 s no futuro — TouchDesigner/Ableton
    /// executam no timestamp em vez de no recebimento. Default false mantém
    /// mensagens imediatas (compat com qualquer listener OSC 1.0).
    /// </summary>
    [JsonPropertyName("timetag")]
    public bool Timetag { get; set; }

    /// <summary>Taxa de envio dos sinais (1..60 Hz).</summary>
    [JsonPropertyName("out_hz")]
    public double OutHz { get; set; } = 30.0;
}

/// <summary>Destino de um universo DMX.</summary>
public sealed class LightingOutput
{
    /// <summary>"artnet" | "sacn" | "serial".</summary>
    [JsonPropertyName("protocol")]
    public string Protocol { get; set; } = "artnet";

    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    /// <summary>IP destino (artnet/sacn) ou porta COM (serial, ex.: "COM3").</summary>
    [JsonPropertyName("target")]
    public string Target { get; set; } = "";

    /// <summary>Universo de origem no app (0..3).</summary>
    [JsonPropertyName("source_universe")]
    public int SourceUniverse { get; set; }

    /// <summary>Endereco destino: Port-Address Art-Net 0..32767
    /// (net&lt;&lt;8|subnet&lt;&lt;4|uni) ou universe sACN 1..63999.</summary>
    [JsonPropertyName("address")]
    public int Address { get; set; }

    /// <summary>sACN: enviar para o grupo multicast derivado do universo
    /// (ignorado no unicast — Target e' o IP do receptor).</summary>
    [JsonPropertyName("multicast")]
    public bool Multicast { get; set; }

    /// <summary>Refresh do universo em Hz (default 40 — fluidez WLED).</summary>
    [JsonPropertyName("fps")]
    public double Fps { get; set; } = 40;
}

/// <summary>Patch: liga uma fonte a um canal DMX com remap in/out.</summary>
public sealed class LightingPatch
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    /// <summary>Universo de destino no app (0..3).</summary>
    [JsonPropertyName("universe")]
    public int Universe { get; set; }

    /// <summary>Canal DMX 1..512.</summary>
    [JsonPropertyName("channel")]
    public int Channel { get; set; } = 1;

    /// <summary>Fonte: const|manual|audio.low|audio.mid|audio.high|
    /// audio.level|audio.slow|audio.onset|audio.peak|tracking.presence|
    /// tracking.motion|tracking.cx|tracking.cy|scene.
    /// audio.slow = nivel geral com attack/release lento (p/ dimmer).</summary>
    [JsonPropertyName("source")]
    public string Source { get; set; } = "const";

    /// <summary>Janela de entrada da fonte (unidades da fonte, tipico 0..1).</summary>
    [JsonPropertyName("in_min")]
    public double InMin { get; set; }
    [JsonPropertyName("in_max")]
    public double InMax { get; set; } = 1.0;

    /// <summary>Saida DMX 0..255.</summary>
    [JsonPropertyName("out_min")]
    public double OutMin { get; set; }
    [JsonPropertyName("out_max")]
    public double OutMax { get; set; } = 255;

    /// <summary>Valor 0..1 das fontes const/manual (manual = fader vivo).</summary>
    [JsonPropertyName("value")]
    public double Value { get; set; } = 0.5;

    /// <summary>Como combina com outros patches no mesmo canal DMX:
    /// "replace" (default — o ultimo patch vence, comportamento historico)
    /// ou "add" (soma a contribuicao sobre a base do frame, clamp 0..255 —
    /// mistura RGB reativa: ex. low+mid+high no mesmo canal de cor).
    /// A soma e' recomputada do zero a cada Update; nunca acumula.</summary>
    [JsonPropertyName("combine")]
    public string Combine { get; set; } = "replace";

    [JsonPropertyName("label")]
    public string Label { get; set; } = "";
}

/// <summary>
/// Pixel map: regiao do program-out → LEDs enderecaveis (ESP32/WLED,
/// modo "Multi RGB": 170px RGB por universo). Escreve nos universos do
/// app a partir de `universe`; precisa de W*H/170 universos contiguos.
/// </summary>
public sealed class LightingPixelMap
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    [JsonPropertyName("label")]
    public string Label { get; set; } = "";

    /// <summary>Universo inicial no app (0..3).</summary>
    [JsonPropertyName("universe")]
    public int Universe { get; set; }

    /// <summary>Resolucao do mapa em pixels (ex.: 32x16 = matriz 512px).</summary>
    [JsonPropertyName("width")]
    public int Width { get; set; } = 32;
    [JsonPropertyName("height")]
    public int Height { get; set; } = 16;

    /// <summary>Taxa de atualizacao do mapa em Hz.</summary>
    [JsonPropertyName("fps")]
    public double Fps { get; set; } = 20;

    /// <summary>BGRA do program-out e' bottom-up: flip p/ top-down
    /// (WLED espera linha 0 no topo).</summary>
    [JsonPropertyName("flip_v")]
    public bool FlipV { get; set; } = true;
}
