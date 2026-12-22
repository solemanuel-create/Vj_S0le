using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Vj_S0le_0.Project;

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

