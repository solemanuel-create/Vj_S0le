using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Vj_S0le_0.Generative;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Regressao do modo G precolombian -> Poporo Quimbaya psicodelico
/// fractalizado (2026-12-29, [IA-devin]). Trava o contrato minimo do
/// shader: silhueta do poporo, maquinaria fractal (KIFS + Droste + ecos),
/// todos os parametros/uniforms usados, sem heranca do sapo Moche e bordas
/// de smoothstep sempre crescentes.
/// </summary>
public sealed class PoporoGenerativeTests
{
    private static string Source() => GenerativeModule.SourceForModeName("precolombian") ?? string.Empty;

    [Fact]
    public void PrecolombianModeIsTheQuimbayaPoporoWithFractalMachinery()
    {
        var src = Source();
        Assert.DoesNotContain("frogDist", src);
        Assert.DoesNotContain("chakana(", src);
        Assert.Contains("float poporoDist(vec2 p)", src);
        Assert.Contains("zoom Droste", src);
        Assert.Contains("KIFS", src);
        Assert.Contains("u_bands[i]", src);
        Assert.Contains("u_sig_zone[zi]", src);
        Assert.Contains("gl_FragColor.rgb = applyInputReactivity", src);
    }

    [Theory]
    [InlineData("u_detail")]
    [InlineData("u_color")]
    [InlineData("u_react")]
    [InlineData("u_symmetry")]
    [InlineData("u_scale")]
    [InlineData("u_speed")]
    [InlineData("u_seed")]
    [InlineData("u_trail")]
    [InlineData("u_alpha")]
    [InlineData("u_beat_phase")]
    [InlineData("u_bpm")]
    [InlineData("u_pitch_hz")]
    [InlineData("u_pitch_conf")]
    [InlineData("u_audio_centroid")]
    [InlineData("u_onset")]
    [InlineData("u_sig_energy")]
    [InlineData("u_sig_density")]
    [InlineData("u_sig_speed")]
    [InlineData("u_sig_coherence")]
    [InlineData("u_sig_ambient")]
    [InlineData("u_kinect_cx")]
    [InlineData("u_tracking_cx")]
    [InlineData("u_cam_on")]
    [InlineData("u_video_on")]
    [InlineData("u_depth_on")]
    public void PoporoUsesEveryParameter(string uniform)
    {
        Assert.Contains(uniform, Source());
    }

    [Fact]
    public void PoporoSmoothstepLiteralsAreAscending()
    {
        var rx = new Regex(@"smoothstep\(\s*(-?[0-9]+(?:\.[0-9]+)?)\s*,\s*(-?[0-9]+(?:\.[0-9]+)?)\s*,");
        foreach (Match m in rx.Matches(Source()))
        {
            var a = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            var b = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            Assert.True(a < b, $"smoothstep({a}, {b}, ...) invertido no poporo");
        }
    }

    [Fact]
    public void PoporoHeroIsPorcelainOverClayWithReactiveKintsugiFissures()
    {
        var src = Source();
        // Malha Voronoi 3x3 das fissuras (Book of Shaders cap.12 / iq).
        Assert.Contains("vec4 fissureCell(vec2 cp)", src);
        Assert.Contains("return vec4(sqrt(f2) - sqrt(f1), best.x, best.y, ghash(bid + 5.7));", src);
        // Abertura reativa (MID/beat/onset/beatEnv), fecha sem som.
        Assert.Contains("float openDrive = clamp(midF*0.55 + beatD*0.55 + onsetD*0.34", src);
        Assert.Contains("openDrive = clamp(openDrive + lvl*0.22 + peakK*0.20, 0.0, 1.0);", src);
        Assert.Contains("float open = clamp(openDrive + openIdle, 0.0, 1.0);", src);
        Assert.Contains("float crackW = 0.020 + 0.34*open;", src);
        // Cada fragmento desliza para fora revelando o nucleo de barro.
        Assert.Contains("vec2 h = hU - fdir * fmag * fdelay;", src);
        Assert.Contains("float heroD0 = poporoDist(hU) * bScale;", src);
        Assert.Contains("float fillCore = 1.0 - smoothstep(-hEdge, hEdge, heroD0);", src);
        Assert.Contains("float gap = 1.0 - smoothstep(0.0, crackW, edge);", src);
        // Porcelana: corpo celadon->branco + esmalte + cobalto sob o esmalte.
        Assert.Contains("vec3 porc = vec3(1.00, 0.98, 0.92);", src);
        Assert.Contains("vec3 celad = vec3(0.20, 0.30, 0.34);", src);
        Assert.Contains("vec3 cobalt = vec3(0.05, 0.12, 0.52);", src);
        Assert.Contains("vec3 base = mix(celad, porc, glDiff) * (0.55 + 0.45*glDiff);", src);
        // Roll-off suave do hero evita estourar o branco da porcelana no glow.
        Assert.Contains("hero = hero / (1.0 + 0.26*hero) * 1.12;", src);
        Assert.Contains("vec3 inkCol = mix(cobalt, hcol,", src);
        // Craquelure fino do esmalte (segunda malha).
        Assert.Contains("vec4 crc = fissureCell((h + cwarp*0.5) * 14.5);", src);
        Assert.Contains("float crackFine = 1.0 - smoothstep(0.0, 0.030, crc.x);", src);
        // Juntas de ouro kintsugi sobre barro.
        Assert.Contains("float seamLine = 1.0 - smoothstep(0.0, 0.006 + 0.035*open, edge);", src);
        Assert.Contains("float seamHalo = exp(-edge*18.0);", src);
        Assert.Contains("vec3 seamGold = mix(vec3(1.00, 0.62, 0.18), vec3(1.00, 0.92, 0.62),", src);
        Assert.Contains("vec3 clayCol = mix(vec3(0.16, 0.050, 0.030), vec3(0.42, 0.13, 0.055), haze);", src);
        Assert.Contains("hero *= 0.55 + 0.45*smoothstep(0.0, crackW*2.2, edge);", src);
        Assert.Contains("col = mix(col, clayCol, fillCore);", src);
        Assert.Contains("col = mix(col, hero, fill);", src);
        Assert.Contains("col = mix(col, seamGold, clamp(seamLine*(0.52 + 0.34*open), 0.0, 0.94) * bodyMask);", src);
        // O ouro antigo do corpo (difusa dourada + facet) saiu do hero.
        Assert.DoesNotContain("mix(0.34, gold.r, diff)", src);
        Assert.DoesNotContain("float facet = 0.42", src);
    }

    [Fact]
    public void PoporoBackgroundPowBasesAreClampedAgainstNaN()
    {
        // Regressao: pow(0.5+0.5*sin, N) com base levemente negativa por
        // arredondamento vira NaN no GLSL legado e pinta riscos pretos no fundo.
        var src = Source();
        Assert.Contains("float ringLine = pow(clamp(ringPulse, 0.0, 1.0), 14.0);", src);
        Assert.Contains("float spokes = pow(clamp(spokePulse, 0.0, 1.0), 10.0) * exp(-rk*0.9);", src);
        Assert.DoesNotContain("pow(ringPulse, 14.0)", src);
        Assert.DoesNotContain("pow(spokePulse, 10.0)", src);
    }

    [Fact]
    public void PoporoNumericGuardsAvoidUndefinedNormalizeAndAtan()
    {
        // Regressao: normalize() de vetor que pode zerar e atan(0,0) na
        // filigrana da base sao UB no GLSL 120 e entram na mesma familia dos
        // riscos NaN intermitentes do driver (ver DECISIONS.md).
        var src = Source();
        Assert.DoesNotContain("normalize(radDir", src);
        Assert.Contains("vec2 fdir = fdv / max(length(fdv), 1e-3);", src);
        Assert.DoesNotContain("atan(bf.y, bf.x)", src);
        Assert.Contains("float bfD = max(dot(bf, bf), 1e-6);", src);
        Assert.Contains("(1.5707963 - aMid) - spin", src);
        Assert.DoesNotContain("-(aMid - 1.5707963)", src);
    }

    [Fact]
    public void CatalogShowsThePoporoNameAndDescription()
    {
        Assert.Equal("Poporo Quimbaya", LayerEffectCatalog.DisplayName("precolombian"));
        var fx = LayerEffectCatalog.Effects.Single(e => e.Mode == "precolombian");
        Assert.Contains("poporo", fx.Description, System.StringComparison.OrdinalIgnoreCase);
        Assert.Contains("fractal", fx.Description, System.StringComparison.OrdinalIgnoreCase);
    }
}
