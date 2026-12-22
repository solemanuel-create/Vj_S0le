using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Vj_S0le_0.Project;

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

