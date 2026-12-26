using System;
using System.IO;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Contrato de anti-aliasing do modo geometry (Metatron). O usuario reportou
/// "pixelacao ao mexer na escala": tracos e ruido ficavam abaixo de ~1px de
/// tela quando u_scale afastava o zoom. Estes testes fixam no fonte GLSL
/// (embutido em GenerativeModule.cs) as protecoes de footprint de pixel —
/// nao exigem OpenGL no host de testes.
/// </summary>
public class GeometryAntiAliasingContractTests
{
    private static string GeometrySource()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            var candidate = Path.Combine(dir.FullName, "Vj_S0le_0", "Generative", "GenerativeModule.cs");
            if (File.Exists(candidate)) return File.ReadAllText(candidate);
            var slnx = Path.Combine(dir.FullName, "Vj_S0le_0.slnx");
            if (File.Exists(slnx))
                candidate = Path.Combine(dir.FullName, "Vj_S0le_0", "Generative", "GenerativeModule.cs");
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("GenerativeModule.cs not found above " + AppContext.BaseDirectory);
    }

    private static string GeometryBody()
    {
        var src = GeometrySource();
        var start = src.IndexOf("const string GeometrySource = @\"", StringComparison.Ordinal);
        Assert.True(start >= 0, "declaracao de GeometrySource nao encontrada");
        var bodyStart = src.IndexOf('@', start);
        // O fonte e' uma const string verbatim: recorta do literal ate o fechamento ";
        var end = src.IndexOf("\";", bodyStart, StringComparison.Ordinal);
        Assert.True(end > bodyStart, "fim do literal GeometrySource nao encontrado");
        return src.Substring(bodyStart, end - bodyStart);
    }

    [Fact]
    public void Geometry_UsesBandLimitedFbmForNebula()
    {
        var body = GeometryBody();
        // Nebulosa deve usar o FBM limitado por banda (gfbmBand), nao o gfbm cru.
        Assert.Contains("float gfbmBand(vec2 p)", body);
        Assert.Contains("float neb = gfbmBand(", body);
        Assert.Contains("fwidth(p.x) + fwidth(p.y)", body);
    }

    [Fact]
    public void Geometry_LineWidths_HavePixelFloor()
    {
        var body = GeometryBody();
        // Pegada de pixel por espaco de coordenadas + pisos de largura.
        Assert.Contains("float fpx = fwidth(p0.x) + fwidth(p0.y);", body);
        Assert.Contains("float rw = max(ringW, fpxF * 1.5);", body);
        Assert.Contains("float ew = max((0.013 + u_detail * 0.004) * lw, fpx * 1.5);", body);
        Assert.Contains("fwidth(gridD) * 0.75", body);
        Assert.Contains("fwidth(bd) * 0.75", body);
    }

    [Fact]
    public void Geometry_NoHardSteps_OnAntialiasedEdges()
    {
        var body = GeometryBody();
        // O horizonte nao pode voltar a ser um step duro (linha de aliasing).
        Assert.DoesNotContain("float below = step(p0.y, horizon);", body);
        // smoothstep com bordas invertidas e' undefined em GLSL — a forma
        // definida equivalente e' (1.0 - smoothstep(lo, hi, x)).
        Assert.Contains("(1.0 - smoothstep(horizon - fpx * 0.4, horizon + fpx * 0.4, p0.y))", body);
    }
}
