using System;

namespace Vj_S0le_0.Lighting;

/// <summary>Funções puras do LightingModule — testáveis sem módulo.</summary>
public static class LightingMath
{
    /// <summary>
    /// Remap de patch: raw (unidade da fonte, ex.: 0..1) → DMX 0..255 via
    /// janela in_min..in_max e saída out_min..out_max (unidades DMX).
    /// in_max == in_min: degenerate → 1 se raw >= in_min senão 0.
    /// </summary>
    public static int Remap(double raw, double inMin, double inMax, double outMin, double outMax)
    {
        double t;
        if (inMax <= inMin)
            t = raw >= inMin ? 1.0 : 0.0;
        else
            t = (raw - inMin) / (inMax - inMin);
        t = Math.Clamp(t, 0.0, 1.0);
        var v = outMin + t * (outMax - outMin);
        return (int)Math.Clamp(Math.Round(v), 0, 255);
    }
}
