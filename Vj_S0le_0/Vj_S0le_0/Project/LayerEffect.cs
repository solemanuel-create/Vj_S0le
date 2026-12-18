using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;
using Vj_S0le_0.Generative;

namespace Vj_S0le_0.Project;

/// <summary>One procedural overlay in a layer, composited in list order.</summary>
public sealed record LayerEffect
{
    public const int MaximumCount = 4;
    [JsonPropertyName("mode")] public string Mode { get; init; } = "";
    [JsonPropertyName("scale")] public double Scale { get; init; } = 1;
    [JsonPropertyName("opacity")] public double Opacity { get; init; } = .7;
    [JsonPropertyName("blend")] public string Blend { get; init; } = "normal";
    [JsonPropertyName("enabled")] public bool Enabled { get; init; } = true;

    public static LayerEffect[] Normalize(IEnumerable<LayerEffect>? effects)
        => (effects ?? Array.Empty<LayerEffect>())
            .Where(e => e != null && GenerativeModule.IsValidModeName(e.Mode)
                && !GenerativeModule.ModeRequiresFeedback(e.Mode))
            .Take(MaximumCount)
            .Select(e => e with
            {
                Mode = GenerativeModule.NormalizeModeName(e.Mode),
                Scale = double.IsFinite(e.Scale) ? Math.Clamp(e.Scale, .1, 4) : 1,
                Opacity = double.IsFinite(e.Opacity) ? Math.Clamp(e.Opacity, 0, 1) : .7,
                Blend = e.Blend == "add" ? "add" : "normal"
            }).ToArray();

    public static LayerEffect[] FromLegacy(LayerData data)
        => data.Effects != null ? Normalize(data.Effects)
            : Normalize(new[] { new LayerEffect { Mode = data.GenMode ?? "", Scale = data.GenScale, Opacity = data.GenOpacity } });
}
