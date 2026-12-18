using System;
using System.Text.Json.Serialization;

namespace Vj_S0le_0.Project;

public readonly record struct WallPoint(double X, double Y);

/// <summary>Per-area output calibration in normalized, top-down coordinates.</summary>
public sealed record WallCalibration
{
    [JsonPropertyName("top_left")] public WallPoint TopLeft { get; init; } = new(0, 0);
    [JsonPropertyName("top_right")] public WallPoint TopRight { get; init; } = new(1, 0);
    [JsonPropertyName("bottom_right")] public WallPoint BottomRight { get; init; } = new(1, 1);
    [JsonPropertyName("bottom_left")] public WallPoint BottomLeft { get; init; } = new(0, 1);
    [JsonPropertyName("fade_left")] public double FadeLeft { get; init; }
    [JsonPropertyName("fade_right")] public double FadeRight { get; init; }
    [JsonPropertyName("fade_top")] public double FadeTop { get; init; }
    [JsonPropertyName("fade_bottom")] public double FadeBottom { get; init; }

    [JsonPropertyName("crop_left")] public double CropLeft { get; init; }
    [JsonPropertyName("crop_right")] public double CropRight { get; init; }
    [JsonPropertyName("crop_top")] public double CropTop { get; init; }
    [JsonPropertyName("crop_bottom")] public double CropBottom { get; init; }
    private static readonly WallCalibration Identity = new();
    [JsonIgnore] public bool IsIdentity => this == Identity;

    public WallCalibration Normalize()
    {
        static double C(double v, double fallback, double min, double max)
            => double.IsFinite(v) ? Math.Clamp(v, min, max) : fallback;
        static WallPoint P(WallPoint p, double x, double y)
            => new(C(p.X, x, x == 0 ? 0 : .51, x == 0 ? .49 : 1),
                   C(p.Y, y, y == 0 ? 0 : .51, y == 0 ? .49 : 1));
        var normalized = this with
        {
            TopLeft = P(TopLeft, 0, 0), TopRight = P(TopRight, 1, 0),
            BottomRight = P(BottomRight, 1, 1), BottomLeft = P(BottomLeft, 0, 1),
            FadeLeft = C(FadeLeft, 0, 0, .45), FadeRight = C(FadeRight, 0, 0, .45),
            FadeTop = C(FadeTop, 0, 0, .45), FadeBottom = C(FadeBottom, 0, 0, .45),
            CropLeft = C(CropLeft, 0, 0, .45), CropRight = C(CropRight, 0, 0, .45),
            CropTop = C(CropTop, 0, 0, .45), CropBottom = C(CropBottom, 0, 0, .45)
        };
        return normalized.IsConvex() ? normalized : normalized with
        {
            TopLeft = new(0, 0), TopRight = new(1, 0),
            BottomRight = new(1, 1), BottomLeft = new(0, 1)
        };
    }

    private bool IsConvex()
    {
        var p = new[] { TopLeft, TopRight, BottomRight, BottomLeft };
        for (var i = 0; i < 4; i++)
        {
            var a = p[i]; var b = p[(i+1)%4]; var c = p[(i+2)%4];
            if ((b.X-a.X)*(c.Y-b.Y) - (b.Y-a.Y)*(c.X-b.X) <= .0001) return false;
        }
        return true;
    }

    public WallPoint Map(double u, double v)
    {
        var a = new WallPoint(TopLeft.X * (1-u) + TopRight.X * u, TopLeft.Y * (1-u) + TopRight.Y * u);
        var b = new WallPoint(BottomLeft.X * (1-u) + BottomRight.X * u, BottomLeft.Y * (1-u) + BottomRight.Y * u);
        return new(a.X * (1-v) + b.X * v, a.Y * (1-v) + b.Y * v);
    }

    public WallPoint TexturePoint(double u, double v)
        => new(CropLeft + u * (1-CropLeft-CropRight), CropTop + v * (1-CropTop-CropBottom));

    public WallCalibration WithCrop(int index, double value)
        => (index switch { 0 => this with { CropLeft = value }, 1 => this with { CropRight = value },
            2 => this with { CropTop = value }, 3 => this with { CropBottom = value },
            _ => throw new ArgumentOutOfRangeException(nameof(index)) }).Normalize();

    public double Brightness(double u, double v)
    {
        static double Fade(double distance, double width)
        {
            if (width <= 0) return 1;
            var t = Math.Clamp(distance / width, 0, 1);
            return t * t * (3 - 2*t);
        }
        return Fade(u, FadeLeft) * Fade(1-u, FadeRight) * Fade(v, FadeTop) * Fade(1-v, FadeBottom);
    }

    public WallCalibration WithCorner(int index, bool horizontal, double value)
    {
        var p = index switch { 0 => TopLeft, 1 => TopRight, 2 => BottomRight, 3 => BottomLeft, _ => throw new ArgumentOutOfRangeException(nameof(index)) };
        p = horizontal ? p with { X = value } : p with { Y = value };
        var candidate = index switch { 0 => this with { TopLeft = p }, 1 => this with { TopRight = p },
            2 => this with { BottomRight = p }, _ => this with { BottomLeft = p } };
        return candidate.IsConvex() ? candidate.Normalize() : this;
    }

    public WallCalibration WithFade(int index, double value)
        => (index switch { 0 => this with { FadeLeft = value }, 1 => this with { FadeRight = value },
            2 => this with { FadeTop = value }, 3 => this with { FadeBottom = value },
            _ => throw new ArgumentOutOfRangeException(nameof(index)) }).Normalize();
}
