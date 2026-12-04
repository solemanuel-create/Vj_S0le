using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Vj_S0le_0.Project;

public sealed class ProjectDocument
{
    public const int CurrentSchemaVersion = 2;

    [JsonPropertyName("schema_version")]
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    [JsonPropertyName("app_version")]
    public string AppVersion { get; set; } = "0.5.0-phase5";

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
