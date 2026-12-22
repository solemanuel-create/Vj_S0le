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

