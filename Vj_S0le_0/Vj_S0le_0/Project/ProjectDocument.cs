using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Vj_S0le_0.Project;

public sealed class ProjectDocument
{
    public const int CurrentSchemaVersion = 4;

    [JsonPropertyName("schema_version")]
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    [JsonPropertyName("app_version")]
    public string AppVersion { get; set; } = "0.7.0-phase7";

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

    [JsonPropertyName("midi")]
    public MidiSettings Midi { get; set; } = new();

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

public sealed class MidiSettings
{
    /// <summary>Device name match (case-insensitive substring). Empty = first available.</summary>
    [JsonPropertyName("input_device")]
    public string InputDevice { get; set; } = "";

    [JsonPropertyName("output_device")]
    public string OutputDevice { get; set; } = "";

    [JsonPropertyName("mappings")]
    public List<MidiMappingData> Mappings { get; set; } = new();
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
