using System.Collections.Generic;
using Vj_S0le_0.Project;

namespace Vj_S0le_0.Generative;

/// <summary>Descriptions for the layer effect picker.</summary>
public static class LayerEffectCatalog
{
    public sealed record Effect(string Mode, string Category, string Description);

    public static string DisplayName(string mode)
    {
        if (LayerEffect.IsShaderMode(mode))
            return "fx: " + mode[LayerEffect.ShaderPrefix.Length..];
        return mode switch
        {
            "noise" => "Ruído",
            "acid" => "Ácido",
            "geometry" => "Geometria",
            "precolombian" => "Poporo Quimbaya",
            "particles" => "Partículas",
            "pointcloud" => "Nuvem procedural",
            "rotoscope" => "Rotoscopia",
            "signals" => "Sinais",
            "feedback" => "Feedback",
            _ => mode
        };
    }

    public static IReadOnlyList<Effect> Effects { get; } = new Effect[]
    {
        new("noise", "Texturas", "Ruído procedural reativo ao áudio"),
        new("acid", "Texturas", "Padrões fluidos e cores reativas"),
        new("geometry", "Geometria", "Formas geométricas reativas"),
        new("precolombian", "Geometria", "Poporo quimbaya psicodélico fractal (pré-colombiano)"),
        new("particles", "Partículas", "Partículas generativas"),
        new("pointcloud", "Partículas", "Nuvem procedural de partículas (não é a nuvem de pontos da câmera)"),
        new("rotoscope", "Tracking", "Contornos e movimento da câmera"),
        new("signals", "Tracking", "Sinais da silhueta"),
        new("feedback", "Temporal", "Feedback disponível apenas no FX global")
    };
}
